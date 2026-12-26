using System.Globalization;
using System.Text.Json;
using StardewModdingAPI;
using StardewValley;

namespace Unified.LaunchBridge;

internal static class LauncherCompanion
{
    // Also linked into the signed Windows private-server mod, which runs without LaunchBridge.
    internal static void Install(IModHelper helper, IMonitor monitor)
    {
        string? root=Environment.GetEnvironmentVariable("UNIFIED_LAUNCHER_DATA");
        if (string.IsNullOrWhiteSpace(root) || !Path.IsPathFullyQualified(root)) return;
        string folder=Path.Combine(root,"achievements");
        bool entered=false, failed=false;
        int lastCount=-1;
        string? lastKey=null;
        void EnterWorld()
        {
            if (entered || Context.ScreenId != 0) return;
            entered=true;
            try { ApplyOptions(Path.Combine(root,"game-options.json")); }
            catch (Exception ex) { monitor.Log("Launcher options skipped: "+ex.Message,LogLevel.Warn); }
        }
        // An immediate exit can occur before the first one-second journal update.
        helper.Events.GameLoop.SaveLoaded += (_,_) => EnterWorld();
        helper.Events.GameLoop.OneSecondUpdateTicked += (_,_) =>
        {
            if (!Context.IsWorldReady || Game1.player == null || Context.ScreenId != 0) return;
            EnterWorld();
            if (failed) return;
            try
            {
                string mode=Environment.GetEnvironmentVariable("UNIFIED_LAUNCH_MODE") switch { "dedicated" => "dedicated", "lan" => "lan", _ => "save" };
                var player=Game1.player;
                string world=Game1.uniqueIDForThisGame.ToString(CultureInfo.InvariantCulture);
                string farmer=player.UniqueMultiplayerID.ToString(CultureInfo.InvariantCulture);
                string key=mode+"-"+world+"-"+farmer;
                if (key==lastKey && player.achievements.Count==lastCount) return;
                var badges=player.achievements.OrderBy(i=>i).Select(id=>{
                    var text=Game1.achievements.TryGetValue(id,out var data) ? data.Split('^') : Array.Empty<string>();
                    return new { id, name=text.ElementAtOrDefault(0) ?? "#"+id, description=text.ElementAtOrDefault(1) ?? "" };
                }).ToArray();
                var record=new { world, farmer, name=player.Name, farm=player.farmName.Value, mode, badges };
                Directory.CreateDirectory(folder);
                if ((File.GetAttributes(folder)&FileAttributes.ReparsePoint)!=0) throw new IOException("Linked journal folder.");
                string path=Path.Combine(folder,key+".json");
                string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
                File.WriteAllBytes(temp,JsonSerializer.SerializeToUtf8Bytes(record));
                File.Move(temp,path,true);
                lastCount=badges.Length;
                lastKey=key;
                monitor.Log($"Launcher journal synced ({lastCount} achievements).",LogLevel.Trace);
            }
            catch (Exception ex) { failed=true; monitor.Log("Launcher journal unavailable: "+ex.Message,LogLevel.Warn); }
        };
        helper.Events.GameLoop.ReturnedToTitle += (_,_) =>
        {
            if (Context.ScreenId != 0 || (!entered && AppDomain.CurrentDomain.GetData("Unified.ShowLauncher") is not Action)) return;
            entered=false;
            lastKey=null;
            failed=false;
            ReturnToLauncher();
        };
    }

    internal static void ReturnToLauncher()
    {
        if ((OperatingSystem.IsWindows() || OperatingSystem.IsMacOS()) && Environment.GetEnvironmentVariable("UNIFIED_RETURN_TO_LAUNCHER")=="1")
            GameRunner.instance.Exit();
        else if (AppDomain.CurrentDomain.GetData("Unified.ShowLauncher") is Action show) show();
    }

    private static void ApplyOptions(string file)
    {
        if (!File.Exists(file) || new FileInfo(file).Length>4096 || (File.GetAttributes(file)&FileAttributes.ReparsePoint)!=0) return;
        var settings=JsonSerializer.Deserialize<Dictionary<int,int>>(File.ReadAllBytes(file));
        if (settings==null) return;
        foreach (var pair in settings)
        {
            int key=pair.Key, value=pair.Value;
            if (key is 1 or 2 or 20 or 21 && value is >= 0 and <= 100)
                Game1.options.changeSliderOption(key,value);
            else if (key is 0 or 3 or 7 or 8 or 9 or 10 or 11 or 12 or 15 or 24 or 34 or 35 && value is 0 or 1)
                Game1.options.changeCheckBoxOption(key,value==1);
        }
    }
}
