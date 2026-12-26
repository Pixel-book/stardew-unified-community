using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.Json;
using Unified.Launcher.Shared;

namespace Unified.Desktop;

// Never move or patch the game, its Mods folder, or the user's saves.
internal sealed class Installation
{
    private readonly string home;
    private readonly bool mac;
    private readonly string preferences;
    internal string? Game { get; private set; }
    internal string Runtime { get; }
    internal string Saves { get; }
    internal string LocalMods => Path.Combine(Runtime,"LocalMods");
    internal string Platform => mac ? "macos" : "windows";
    internal string Target => mac ? (RuntimeInformation.ProcessArchitecture==Architecture.Arm64 ? "macos-arm64" : "macos-x64") : "windows-x64";
    internal string Renderer {get; private set;}="native";
    private sealed record Options(string? Game, string? Renderer);

    public Installation(string root,string userHome,string saves,bool macOS)
    {
        home=userHome; mac=macOS; Runtime=root; Saves=saves;
        Directory.CreateDirectory(root);
        preferences=Path.Combine(root,"desktop.json");
        var user=Read();
        if(user?.Renderer is "compatible" or "retina") Renderer=user.Renderer;
        Game=Find(user?.Game)??Candidates().Select(Find).FirstOrDefault(x=>x!=null);
        FarmLibrary.ExternalGamePath=Game;
    }

    internal static Installation Default()
    {
        var home=Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var mac=OperatingSystem.IsMacOS();
        string app=mac?Path.Combine(home,"Library","Application Support"):Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        string player=mac?Path.Combine(home,".config"):Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        return new(Path.Combine(app,"Stardew Unified Community"),home,Path.Combine(player,"StardewValley","Saves"),mac);
    }
    private Options? Read()
    {
        if(!File.Exists(preferences))return null;
        var file=new FileInfo(preferences);
        if(file.Length>16384 || file.LinkTarget!=null) throw new InvalidDataException("Invalid desktop preferences.");
        return JsonSerializer.Deserialize<Options>(File.ReadAllBytes(preferences),LauncherPage.Json);
    }
    internal void Select(string input)
    {
        string next=Find(input)??throw new InvalidDataException("请选择已安装 SMAPI 4.5.2 的 1.6.15 游戏目录。");
        Write(new(next,Renderer));
        FarmLibrary.ExternalGamePath=Game=next;
    }
    internal void ChangeRenderer(string value)
    {
        if(!mac || value is not ("compatible" or "native" or "retina")) throw new InvalidDataException();
        Write(new(Game,value));
        Renderer=value;
    }
    private void Write(Options next)
    {
        string temp=preferences+"."+Guid.NewGuid().ToString("N");
        try {File.WriteAllBytes(temp,JsonSerializer.SerializeToUtf8Bytes(next,LauncherPage.Json)); File.Move(temp,preferences,true);}
        finally {File.Delete(temp);}
    }
    private IEnumerable<string> Candidates()
    {
        if(mac)
        {
            yield return Path.Combine(home,"Library","Application Support","Steam","steamapps","common","Stardew Valley");
            yield return "/Applications/Stardew Valley.app";
            yield return Path.Combine(home,"Applications","Stardew Valley.app");
            yield return "/Applications/Stardew Valley";
        }
        else
        {
            yield return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),"Steam","steamapps","common","Stardew Valley");
            yield return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"GOG Galaxy","Games","Stardew Valley");
        }
    }

    internal string? Find(string? input)
    {
        if(string.IsNullOrWhiteSpace(input)|| !Path.IsPathFullyQualified(input)||input.StartsWith(@"\\") ||input.StartsWith("//"))return null;
        string parent=Path.GetFullPath(input);
        string[] suffixes=mac?["","Contents/MacOS","Stardew Valley.app/Contents/MacOS","StardewValley.app/Contents/MacOS","StardewValley/Contents/MacOS","Stardew Valley/Contents/MacOS","Contents/Resources","Stardew Valley.app/Contents/Resources"]:[""];
        foreach(var suffix in suffixes)
        {
            string folder=Path.GetFullPath(Path.Combine(parent,suffix));
            bool hasContent=Directory.Exists(Path.Combine(folder,"Content")) || (mac && new[]{"../Resources/Content","../../Resources/Content"}.Any(rel=>Directory.Exists(Path.Combine(folder,rel))));
            if(!File.Exists(Executable(folder)) || !File.Exists(Path.Combine(folder,"smapi-internal","config.json")) ||
               !hasContent || !File.Exists(Path.Combine(folder,"MonoGame.Framework.dll")))continue;
            try
            {
                var game=AssemblyName.GetAssemblyName(Path.Combine(folder,"Stardew Valley.dll"));
                var api=AssemblyName.GetAssemblyName(Path.Combine(folder,"StardewModdingAPI.dll"));
                if (game.Name=="Stardew Valley" && game.Version is {Major:1,Minor:6,Build:15} &&
                    api.Name=="StardewModdingAPI" && api.Version is {Major:4,Minor:5,Build:2}) return folder;
            }
            catch(Exception ex) when(ex is BadImageFormatException or IOException or UnauthorizedAccessException){ }
        }
        return null;
    }
    private string Executable(string folder)=>Path.Combine(folder,mac?"StardewModdingAPI":"StardewModdingAPI.exe");
    internal ProcessStartInfo Command(string mods)
    {
        var game=Find(Game)??throw new InvalidDataException("请先在设置里选择游戏安装位置。");
        var info=new ProcessStartInfo(Executable(game)) { WorkingDirectory=game, UseShellExecute=false, CreateNoWindow=true };
        info.ArgumentList.Add("--mods-path");
        info.ArgumentList.Add(Path.GetFullPath(mods));
        info.ArgumentList.Add("--no-terminal");
        info.Environment["SMAPI_MODS_PATH"]=Path.GetFullPath(mods);
        info.Environment["UNIFIED_RETURN_TO_LAUNCHER"]="1";
        foreach(var name in info.Environment.Keys.Where(k=>k.StartsWith("DOTNET_ROOT",StringComparison.OrdinalIgnoreCase)).ToArray())
            info.Environment.Remove(name);
        if (mac) ConfigureMac(info,Renderer);
        return info;
    }

    // Scope SDL settings to the child. Game + SMAPI remain on their own MonoGame DesktopGL build.
    internal static void ConfigureMac(ProcessStartInfo start,string mode)
    {
        var env=start.Environment;
        env["SDL_VIDEO_MAC_FULLSCREEN_SPACES"]="1";
        env["SDL_MAC_CTRL_CLICK_EMULATE_RIGHT_CLICK"]="1";
        if(mode=="compatible") env["SDL_VIDEO_HIGHDPI_DISABLED"]="1";
        else if(mode=="retina") env["SDL_VIDEO_HIGHDPI_DISABLED"]="0";
        else if(mode!="native") throw new ArgumentOutOfRangeException(nameof(mode));
        // Do not inject Windows DLL search paths, force a GL driver, or override the game's CPU architecture.
    }
}
