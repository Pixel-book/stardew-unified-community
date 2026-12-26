using System.Diagnostics;
using System.Net;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Netcode;
using StardewValley;
using StardewValley.Events;
using StardewValley.Menus;
using StardewValley.Network;

namespace Unified.VanillaHost;

internal sealed class FarmRunner(HostOptions options, WorldDirectory world) : GameRunner
{
    private readonly Stopwatch clock = Stopwatch.StartNew();
    private readonly HarvestPack? harvest = HarvestPack.FromEnvironment();
    private TimeSpan lastBusy;
    private TimeSpan report;
    private TimeSpan bootReport;
    private TimeSpan retryBackup;
    private long frameDeadline;
    private long previousFramePeriod;
    private int lastBackupDay = -1;
    private bool started;
    private bool ready;
    private bool visited;
    private volatile bool stopRequested;
    private volatile bool extendIdle;
    private bool idleRequested;
    public bool Managed { get; } = Environment.GetEnvironmentVariable("UNIFIED_EDGE_CONTROL") == "1" && Console.IsInputRedirected;
    private int peers = -1;
    private int farmers = -1;
    private int day = -1;
    private string? overnightEvent;

    public void RequestStop() => stopRequested = true;
    public void ExtendIdle() => extendIdle = true;

    protected override void Initialize()
    {
        base.Initialize();
        GameRuntime.HideWindow(Window.Handle);
        InactiveSleepTime = TimeSpan.Zero;
        Game1.graphics.SynchronizeWithVerticalRetrace = false;
        Console.WriteLine($"engine version={Game1.version} build={Game1.versionBuildNumber} protocol={Multiplayer.protocolVersion}");
    }

    protected override void Draw(GameTime gameTime) { }

    protected override void Update(GameTime time)
    {
        long frameStart = clock.Elapsed.Ticks;
        SuppressDraw();
        // SaveGameMenu gates its first update on Draw, including when no screen is visible.
        if (Game1.activeClickableMenu is SaveGameMenu save) save.hasDrawn = true;
        base.Update(time);
        harvest?.ApplyIfLoaded();
        var activeEvent = Game1.farmEvent;
        string? currentNight = activeEvent?.GetType().Name;
        if (overnightEvent != currentNight)
        {
            if (overnightEvent != null) Console.WriteLine($"NIGHT_EVENT_END type={overnightEvent}");
            if (currentNight != null) Console.WriteLine($"NIGHT_EVENT_START type={currentNight}");
            overnightEvent = currentNight;
        }
        if (activeEvent is QiPlaneEvent plane)
        {
            // In 1.6.15 the plane moves in tickUpdate but its text and ending
            // fade clocks only advance in draw. Drive just this native overlay
            // offscreen. No swap, map rendering, client skips or flag edits.
            var batch = Game1.spriteBatch;
            batch.Begin();
            try { plane.draw(batch); }
            finally { batch.End(); }
        }
        bool stable = !SaveGame.IsProcessing && !Game1.game1.IsSaving && !Game1.newDay && !Game1.showingEndOfNightStuff
            && !Game1.newDaySync.hasInstance() && Game1.activeClickableMenu is not SaveGameMenu;
        if (Game1.gameMode == 9) throw new InvalidDataException("The game could not load or save the farm.");
        if (ready && Game1.activeClickableMenu is TitleMenu)
            throw new InvalidOperationException("The loaded farm returned to the title screen. Check the last completed save before restarting.");
        if (ready && stable && Game1.gameMode == 3 && lastBackupDay != Game1.dayOfMonth &&
            (stopRequested || clock.Elapsed >= retryBackup))
        {
            PlayableOwner.AfterSave();
            try
            {
                world.Snapshot();
                lastBackupDay = Game1.dayOfMonth;
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or System.Xml.XmlException or InvalidDataException)
            {
                Console.Error.WriteLine($"BACKUP_FAILED {error.Message}");
                if (stopRequested)
                    throw new IOException("Final backup failed. Inspect the native save pair before restoring any earlier backup.", error);
                retryBackup = clock.Elapsed + TimeSpan.FromSeconds(30);
            }
        }
        if (stopRequested && stable)
        {
            Game1.server?.stopServer();
            Environment.Exit(0);
        }
        if (!started && Game1.activeClickableMenu is TitleMenu title)
        {
            GameRuntime.HideWindow(Window.Handle);
            started = true;
            Game1.multiplayerMode = 2;
            Game1.options.enableServer = true;
            Game1.options.ipConnectionsEnabled = true;
            if (world.Slot is string slot)
            {
                Console.WriteLine("loading existing farm");
                SaveGame.Load(slot);
                Game1.exitActiveMenu();
            }
            else
            {
                Console.WriteLine($"creating new farm cabins={options.Cabins}");
                Game1.player.Name = "Server";
                Game1.player.farmName.Value = options.NewFarm;
                Game1.player.favoriteThing.Value = "Farm";
                Game1.player.isCustomized.Value = true;
                Game1.startingCabins = options.Cabins;
                Game1.whichFarm = (int)options.Layout;
                Game1.whichModFarm = options.Layout == FarmLayout.Meadowlands
                    ? DataLoader.AdditionalFarms(Game1.content).Single(f => f.Id == "MeadowlandsFarm") : null;
                Game1.spawnMonstersAtNight = Game1.whichModFarm?.SpawnMonstersByDefault ?? options.Layout == FarmLayout.Wilderness;
                title.createdNewCharacter(skipIntro: true);
            }
            return;
        }
        if (!ready && clock.Elapsed >= bootReport)
        {
            Console.WriteLine($"boot ms={clock.ElapsedMilliseconds} mode={Game1.gameMode} day={Game1.dayOfMonth} dayChange={Game1.newDay} menu={Game1.activeClickableMenu?.GetType().Name ?? "-"}");
            bootReport = clock.Elapsed + TimeSpan.FromSeconds(5);
        }
        if (!ready && clock.Elapsed.TotalSeconds > 120) throw new TimeoutException("World did not initialize in 120 seconds.");
        if (Game1.gameMode != 3 || Game1.serverHost == null || Game1.server is not GameServer server) return;
        if (!ready && world.Slot == null && !Game1.IsDedicatedHost)
        {
            // Enabling empty-host pause on day zero prevents the game's initial fade and first save.
            if (Game1.dayOfMonth == 0 || Game1.newDay || Game1.newDaySync.hasInstance()) return;
            ((NetBool)AccessTools.Field(typeof(FarmerTeam), "hasDedicatedHost").GetValue(Game1.player.team)!).Value = true;
        }
        if (!Game1.IsDedicatedHost) throw new InvalidOperationException("Native dedicated mode inactive.");
        if (!ready)
        {
            if (!server.isGameAvailable() || Game1.dayOfMonth < 1 || Game1.game1.IsSaving) return;
            if (!stable) return;
            if (world.Slot == null) world.Snapshot();
            lastBackupDay = Game1.dayOfMonth;
            GuestCabins.EnsureMinimum(options.MinimumCabins, options.RelocateDebris);
            if (options.PlayableOwner) PlayableOwner.CheckReady();
            var endpoint = (IPEndPoint)server.GetServer<LidgrenServer>().server.Socket.LocalEndPoint!;
            if (!endpoint.Address.Equals(IPAddress.Loopback) || endpoint.Port != options.Port)
                throw new InvalidOperationException("Backend must be bound to the configured loopback socket.");
            // Release the transient XML and map loading allocations before admitting players.
            // Never force collections during gameplay.
            GC.Collect(GC.MaxGeneration, GCCollectionMode.Aggressive, blocking: true, compacting: true);
            ready = true;
            lastBusy = clock.Elapsed;
            Console.WriteLine($"READY {endpoint} elapsed_ms={clock.ElapsedMilliseconds} cabins={Game1.getFarm().buildings.Count(b => b.isCabin)} layout={Game1.GetFarmTypeKey()}");
        }
        int n = server.connectionsCount;
        int players = Game1.getOnlineFarmers().Count - 1;
        bool idle = n == 0 && players == 0 && Game1.netWorldState.Value.IsPaused && stable
            && Game1.CurrentEvent == null && Game1.activeClickableMenu == null;
        if (!idle || extendIdle)
        {
            extendIdle = false;
            idleRequested = false;
            lastBusy = clock.Elapsed;
        }
        if (players > 0) visited = true;
        if (n != peers || players != farmers || day != Game1.dayOfMonth || report <= clock.Elapsed)
        {
            peers = n;
            farmers = players;
            day = Game1.dayOfMonth;
            report = clock.Elapsed + TimeSpan.FromSeconds(30);
            using var process = Process.GetCurrentProcess();
            Console.WriteLine($"world peers={n} players={players} day={day} time={Game1.timeOfDay} paused={Game1.netWorldState.Value.IsPaused} menu={Game1.activeClickableMenu?.GetType().Name ?? "-"} rss_kib={process.WorkingSet64 / 1024} cpu_ms={process.TotalProcessorTime.TotalMilliseconds:F0}");
        }
        // Reduce idle work without advancing the paused world's clock.
        TargetElapsedTime = idle ? TimeSpan.FromMilliseconds(250) : TimeSpan.FromTicks(166667);
        if (idle && !idleRequested && (!visited || options.EmptyMode == "last-save") && options.IdleExit > 0
            && (clock.Elapsed - lastBusy).TotalSeconds >= options.IdleExit)
        {
            idleRequested = true;
            if (Managed) Console.WriteLine("IDLE_REQUEST");
            else RequestStop();
        }
        // Also avoid spinning through a long idle frame on Windows. Sleep
        // to a monotonic deadline, keeping the game's own
        // fixed timestep, clocks, networking and catch-up logic intact.
        if ((idle || OperatingSystem.IsLinux()) && !stopRequested && (idle || !time.IsRunningSlowly))
        {
            long period = TargetElapsedTime.Ticks;
            if (previousFramePeriod != period || Math.Abs(frameStart - frameDeadline) > 2 * period)
                frameDeadline = frameStart;
            previousFramePeriod = period;
            frameDeadline += period;
            int delay = (int)((frameDeadline - clock.Elapsed.Ticks) / TimeSpan.TicksPerMillisecond);
            if (delay > 0) Thread.Sleep(delay);
        }
    }
}
