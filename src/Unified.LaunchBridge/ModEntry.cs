using System.Reflection;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewValley;
using StardewValley.Menus;
using StardewValley.Network;

namespace Unified.LaunchBridge;

public sealed partial class ModEntry : Mod
{
    private string? slot, room;
    private int ticks;

    public override void Entry(IModHelper helper)
    {
#if UNIFIED_MOBILE_TYPOGRAPHY
        var typography = new Unified.GameMod.PixelTypography(Monitor);
        helper.Events.GameLoop.UpdateTicked += (_, _) => typography.Update();
        if (AppDomain.CurrentDomain.GetData("Unified.ShowLauncher") is Action)
            helper.Events.Display.MenuChanged += (_, e) =>
            {
                if (Context.ScreenId != 0 || e.NewMenu is not GameMenu gameMenu) return;
                foreach (var page in gameMenu.pages.OfType<ExitPage>())
                {
                    // Use the game's normal ExitToTitle path. "Quit to desktop" terminates the mobile game loop.
                    page.exitToDesktop.visible = false;
                    var back = page.exitToTitle;
                    back.downNeighborID = -1;
                    back.label = LocalizedContentManager.CurrentLanguageCode switch {
                        LocalizedContentManager.LanguageCode.zh => "返回启动器",
                        LocalizedContentManager.LanguageCode.ja => "ランチャーに戻る",
                        _ => "Return to launcher"
                    };
                    int center = back.bounds.Center.X;
                    back.bounds.Width = (int)Math.Ceiling(Game1.dialogueFont.MeasureString(back.label).X) + 64;
                    back.bounds.X = center - back.bounds.Width / 2;
                }
            };
#endif
        if (Environment.GetEnvironmentVariable("UNIFIED_LAUNCH_MODE") != "dedicated")
            LauncherCompanion.Install(helper, Monitor);
        if (AppDomain.CurrentDomain.GetData("Unified.ShowLauncher") is Action)
            AppDomain.CurrentDomain.SetData("Unified.ResumeTitle", (Action)BeginSelection);
        helper.Events.GameLoop.SaveCreated += (_,_) => RecordNewFarm();
        helper.Events.GameLoop.Saved += (_,_) => RecordNewFarm();
        helper.Events.GameLoop.OneSecondUpdateTicked += (_,_) => RememberFarmhand();
        BeginSelection();
    }

    private void BeginSelection()
    {
        ticks = 0;
        Helper.Events.GameLoop.UpdateTicked -= WatchCancel;
        Helper.Events.GameLoop.UpdateTicked -= AfterStart;
        slot = Environment.GetEnvironmentVariable("UNIFIED_LAUNCH_SAVE");
        room = Environment.GetEnvironmentVariable("UNIFIED_LAUNCH_LAN");
        map = Environment.GetEnvironmentVariable("UNIFIED_LAUNCH_MODE")=="create"
            ? Environment.GetEnvironmentVariable("UNIFIED_LAUNCH_FARM_TYPE")??"Standard" : null;
        presented=false;
        recorded=false;
        if (map==null && string.IsNullOrEmpty(slot) && string.IsNullOrEmpty(room)) return;
        Helper.Events.GameLoop.UpdateTicked += AfterStart;
    }

    // A cancelled creation or farmer picker never enters a world, so ReturnedToTitle won't fire.
    // Wait for the actual native back transition. Confirming a new farmer also clears subMenu.
    private void WatchCancel(object? sender, UpdateTickedEventArgs args)
    {
        if (Context.IsWorldReady || Game1.activeClickableMenu is not TitleMenu title || title.transitioningCharacterCreationMenu)
        {
            Helper.Events.GameLoop.UpdateTicked -= WatchCancel;
            return;
        }
        bool backingOut=TitleMenu.subMenu==null && title.isTransitioningButtons && title.buttonsDX<0;
        if (!backingOut && !(room!=null && TitleMenu.subMenu is CoopMenu)) return;
        Helper.Events.GameLoop.UpdateTicked -= WatchCancel;
        Helper.Events.GameLoop.UpdateTicked -= AfterStart;
        // Don't resume the stale co-op list when iOS reuses its game process.
        if (TitleMenu.subMenu is CoopMenu) TitleMenu.ReturnToMainTitleScreen();
        Monitor.Log("Returned to the launcher from native character selection.",LogLevel.Info);
        LauncherCompanion.ReturnToLauncher();
    }

    private void AfterStart(object? sender, UpdateTickedEventArgs args)
    {
        if (Context.IsWorldReady || ++ticks > 1800)
        {
            Helper.Events.GameLoop.UpdateTicked -= AfterStart;
            if (!Context.IsWorldReady && !presented)
            {
                Monitor.Log("The launcher did not reach a usable title menu.", LogLevel.Error);
                if (AppDomain.CurrentDomain.GetData("Unified.ShowLauncher") is Action) LauncherCompanion.ReturnToLauncher();
            }
            return;
        }
        if (Game1.activeClickableMenu is not TitleMenu title) return;
        try
        {
            if (presented)
            {
                if (TitleMenu.subMenu is CharacterCustomization creation && map!=null)
                {
                    Helper.Events.GameLoop.UpdateTicked -= AfterStart;
                    SelectLayout(creation,map);
                    Helper.Events.GameLoop.UpdateTicked += WatchCancel;
                }
                else if (TitleMenu.subMenu is FarmhandMenu list && list.MenuSlots.Count>0)
                {
                    Helper.Events.GameLoop.UpdateTicked -= AfterStart;
                    PreferFarmhand(list);
                }
                return;
            }
            if (ticks<3 || TitleMenu.subMenu!=null) return;
            var language=Environment.GetEnvironmentVariable("UNIFIED_LANGUAGE");
            if (language is "zh" or "en" or "ja")
                LocalizedContentManager.CurrentLanguageCode=Enum.Parse<LocalizedContentManager.LanguageCode>(language);
            string? requested = Environment.GetEnvironmentVariable("UNIFIED_LAUNCH_REQUIRE");
            foreach (var id in (requested ?? "").Split(',',StringSplitOptions.RemoveEmptyEntries))
                if (!Helper.ModRegistry.IsLoaded(id))
                    throw new InvalidOperationException("Missing required MOD " + id);
            // Leave a per-launch receipt only after the SMAPI registry check succeeds.
            if (Environment.GetEnvironmentVariable("UNIFIED_READY_PATH") is { } proof &&
                Environment.GetEnvironmentVariable("UNIFIED_READY_NONCE") is { } nonce &&
                Guid.TryParseExact(nonce,"N",out _) && Path.GetFileName(proof)=="smapi-ready")
            {
                using var writer = new FileStream(proof,FileMode.CreateNew,FileAccess.Write,FileShare.Read);
                writer.Write(System.Text.Encoding.ASCII.GetBytes(nonce));
                var device = Game1.game1.GraphicsDevice;
                Monitor.Log($"Unified ready. Required mods: {requested}. Graphics: {device.GraphicsProfile}, viewport: {device.Viewport.Width}x{device.Viewport.Height}.",LogLevel.Info);
            }
            if (map!=null)
            {
                title.skipToTitleButtons();
                presented=true;
                title.performButtonAction("New");
            }
            else if (!string.IsNullOrEmpty(slot) && slot is not "." and not ".." &&
                slot.IndexOfAny(new[]{'/','\\',':'}) < 0 && Path.GetFileName(slot) == slot)
            {
                Helper.Events.GameLoop.UpdateTicked -= AfterStart;
                title.skipToTitleButtons();
                SaveGame.Load(slot);
                Game1.exitActiveMenu();
                Monitor.Log("Opening the selected farm after SMAPI initialization.", LogLevel.Info);
            }
            else if (Unified.Launcher.Shared.RoomAddress.IsValid(room))
            {
                title.skipToTitleButtons();
                var multiplayer = typeof(Game1).GetField("multiplayer", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public)?.GetValue(null) as Multiplayer
                    ?? throw new InvalidOperationException("Missing multiplayer service.");
                presented=true;
                TitleMenu.subMenu = new FarmhandMenu(multiplayer.InitClient(new LidgrenClient(room!)));
                Helper.Events.GameLoop.UpdateTicked += WatchCancel;
                Monitor.Log("Opening the original LAN character selection.", LogLevel.Info);
            }
        }
        catch (Exception e)
        {
            Helper.Events.GameLoop.UpdateTicked -= AfterStart;
            Monitor.Log($"Launcher selection failed: {e.Message}", LogLevel.Error);
            if (AppDomain.CurrentDomain.GetData("Unified.SelectionFailed") is Action<string> fail)
            {
                fail(e.Message);
                return;
            }
            Game1.activeClickableMenu = new DialogueBox(LocalizedContentManager.CurrentLanguageCode switch {
                LocalizedContentManager.LanguageCode.en => "Unable to start. Check the farm map and required mods.",
                LocalizedContentManager.LanguageCode.ja => "起動できません。牧場マップと必須 MOD を確認してください。",
                _ => "启动未完成，请检查地图和必需模组。"
            });
        }
    }
}
