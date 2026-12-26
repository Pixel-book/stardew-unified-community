using System.Diagnostics;
using System.Net.NetworkInformation;
using System.Text.Json;
using Unified.Launcher.Shared;
using Unified.Launcher.Windows;

namespace Unified.Desktop;

internal interface IShell
{
    int Run(string page, Action<string> receive, bool check);
    string? Choose(bool folder);
    void Eval(string script);
    void Playing(bool value);
    void Error(string message);
}

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        var check=args is ["--check-ui"];
        if(args.Length>0 && !check)return 2;
#if WINDOWS
        IShell view=new WinShell();
#else
        IShell view=new MacShell();
#endif
        try
        {
            var profile=check ? new Installation(Path.Combine(Path.GetTempPath(),Path.GetRandomFileName()),Path.GetTempPath(),Path.Combine(Path.GetTempPath(),Path.GetRandomFileName()),OperatingSystem.IsMacOS()) : Installation.Default();
            using var instance=new FileStream(Path.Combine(profile.Runtime,"launcher.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);
            var app=new DesktopHost(profile,view);
            if(!check)app.Updates();
            string page=LauncherPage.Render(profile.Platform,profile.LocalMods,profile.Saves)
                .Replace("window.farmData=","window.desktopRenderer="+JsonSerializer.Serialize(profile.Renderer)+";window.farmData=",StringComparison.Ordinal);
            return view.Run(page,app.Receive,check);
        }
        catch(Exception ex)
        {
            if(!check)view.Error(ex.Message);
            else Console.Error.WriteLine(ex.GetType().Name);
            return 1;
        }
    }
}

internal sealed class DesktopHost(Installation profile, IShell shell)
{
    private readonly SemaphoreSlim gate=new(1,1);
    private bool prepared;
    public void Updates() =>
        ClientUpdates.Configure(profile.Target,profile.Runtime,profile.Saves,100,null,()=>NetworkInterface.GetAllNetworkInterfaces()
                .Any(n=>n.NetworkInterfaceType==NetworkInterfaceType.Wireless80211 && n.OperationalStatus==OperationalStatus.Up),
            package=>{ Reveal(package,true); return Task.CompletedTask; });

    private static void Reveal(string path,bool select)
    {
        var command=new ProcessStartInfo(OperatingSystem.IsMacOS()?"/usr/bin/open":
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe")) {UseShellExecute=false};
        if(select && OperatingSystem.IsMacOS())command.ArgumentList.Add("-R");
        command.ArgumentList.Add((select && OperatingSystem.IsWindows()?"/select,":"")+Path.GetFullPath(path));
        using var viewer=Process.Start(command)??throw new IOException("不能显示文件。");
    }
    private void Return(string? message)=>shell.Eval("window.suReturn("+JsonSerializer.Serialize(message??"")+")");

    public async void Receive(string request)
    {
        try
        {
            if(request.Length==0 || request.Length>204800)return;
            await gate.WaitAsync();
            try
            {
                switch(request)
                {
                    case "locate":
                        if(shell.Choose(true) is { } game)
                        {
                            profile.Select(game);
                            Return("已识别 Stardew Valley 1.6.15 和 SMAPI 4.5.2。");
                        }
                        break;
                    case "stardrop":
                        if(shell.Choose(false) is { } file)
                        {
                            var (ids,skipped)=StardropImport.Read(file);
                            shell.Eval("window.suImport("+JsonSerializer.Serialize(ids)+","+skipped+")");
                        }
                        break;
                    case "saves":case "folder":
                        string path=request=="saves"?profile.Saves:profile.LocalMods;
                        Directory.CreateDirectory(path);
                        Reveal(path,false);
                        break;
                    case "render:native":case "render:compatible":case "render:retina":
                        profile.ChangeRenderer(request[7..]);
                        break;
                    case "play":
                        if(!prepared)throw new InvalidDataException("请先选择房间或存档并核对模组。");
                        prepared=false;
                        if(profile.Game==null)
                        {
                            if(shell.Choose(true) is not { } folder){Return("未选择游戏安装目录。");break;}
                            profile.Select(folder);
                        }
                        await Play();
                        break;
                    default:
                        if(!request.StartsWith('{')) break;
                        using(var json=JsonDocument.Parse(request,new JsonDocumentOptions{MaxDepth=24}))
                        {
                            bool prepare=json.RootElement.TryGetProperty("action",out var a) && a.GetString()=="prepare";
                            if(prepare)prepared=false;
                            var answer=await LauncherPage.HandleAsync(profile.Platform,profile.LocalMods,profile.Saves,request);
                            if(prepare) prepared=answer.StartsWith($"window.suReply({json.RootElement.GetProperty("id").GetInt32()},{{\"ok\":true,",StringComparison.Ordinal);
                            shell.Eval(answer);
                        }
                        break;
                }
            }
            finally {gate.Release();}
        }
        catch(Exception ex){Return(ex.Message);}
    }

    private async Task Play()
    {
        string core=OperatingSystem.IsMacOS()?Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"..","Resources","Bridge")):Path.Combine(AppContext.BaseDirectory,"Bridge");
        string plugin=Path.Combine(core,"Unified.LaunchBridge");
        if(!File.Exists(Path.Combine(plugin,"Unified.LaunchBridge.dll"))||!File.Exists(Path.Combine(plugin,"manifest.json")))
            throw new InvalidDataException("缺少联机桥，请重新解压完整客户端。");
        var library=new FarmLibrary(profile.Platform,profile.LocalMods,profile.Saves);
        var mods=await Task.Run(()=>library.Activate(core));
        var command=profile.Command(mods);
        string receipt=Path.Combine(Path.GetDirectoryName(mods)!,"smapi-ready");
        command.Environment["UNIFIED_READY_PATH"]=receipt;
        command.Environment["UNIFIED_READY_NONCE"]=Guid.NewGuid().ToString("N");
        using var child=Process.Start(command)??throw new IOException("SMAPI 未能启动。");
        shell.Playing(true);
        try
        {
            await child.WaitForExitAsync();
            bool verified=File.Exists(receipt)&&new FileInfo(receipt) is {Length:32, LinkTarget:null}
                && File.ReadAllText(receipt)==command.Environment["UNIFIED_READY_NONCE"];
            Return(child.ExitCode!=0?"游戏异常退出，请查看 SMAPI-latest.txt。":
                verified?null:"没有收到 SMAPI 模组就绪记录，请检查游戏日志。");
            await Task.Run(library.PruneVerifiedSessions);
        }
        finally {shell.Playing(false);}
    }
}
