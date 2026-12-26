using System.Net;
using System.Security.Cryptography;
using System.Text.Json;

namespace Unified.Launcher.Shared;

internal sealed record UpdateOptions(bool AutoCheck=true,bool AutoDownload=true,bool WifiOnly=true,string Channel="preview");

internal sealed class ClientUpdates
{
    internal sealed record View(UpdateOptions Options,int Current,string State,bool Busy=false,string? Version=null,
        int Build=0,string? Notes=null,long Bytes=0,long Size=0,long FullSize=0);
    private sealed record Preferences(UpdateOptions Options,int Skip=0,int Preview=0,int Stable=0);
    private readonly string platform,runtime,saves,dir,cache;
    private readonly int current;
    private readonly string? installed;
    private readonly Func<bool> wifi;
    private readonly Func<string,Task>? install;
    private readonly Action? checkInstallPermission;
    private readonly DistributionClient client;
    private readonly object sync=new();
    private CancellationTokenSource? operation;
    private Preferences preferences;
    private View view;
    private AppRelease? offer;
    private byte[]? signed;
    private bool autoChecked;
    internal static ClientUpdates? Active { get; private set; }
    internal static void Configure(string platform,string runtime,string saves,int build,string? installed,
        Func<bool> wifi,Func<string,Task>? install=null,Action? checkInstallPermission=null)
    {
        if ((Active?.runtime==runtime && Active.platform==platform) || !DistributionClient.Default.Enrolled) return;
        Active=new(platform,runtime,saves,build,installed,wifi,install,DistributionClient.Default,checkInstallPermission);
    }

    internal ClientUpdates(string platform,string runtime,string saves,int build,string? installed,
        Func<bool> wifi,Func<string,Task>? install,DistributionClient client,Action? checkInstallPermission=null)
    {
        this.platform=platform;
        this.runtime=runtime;
        this.saves=saves;
        current=build;
        this.installed=installed;
        this.wifi=wifi;
        this.install=install;
        this.checkInstallPermission=checkInstallPermission;
        this.client=client;
        dir=Path.Combine(runtime,"LauncherData","updates");
        cache=Path.Combine(dir,"files");
        preferences=new(new(WifiOnly:platform is "ios" or "android",Channel:platform.Contains('-')?"stable":"preview"));
        try
        {
            string file=Path.Combine(dir,"preferences.json");
            if(File.Exists(file) && new FileInfo(file).Length<=4096 &&
                JsonSerializer.Deserialize<Preferences>(File.ReadAllBytes(file),LauncherPage.Json) is {Options.Channel:"stable" or "preview"} saved)
                preferences=saved;
        }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or JsonException) { }
        view=new(preferences.Options,current,"idle");
    }

    private void Save(Preferences updated)
    {
        DistributionClient.SafeFolder(Path.GetDirectoryName(dir)!);
        DistributionClient.SafeFolder(dir);
        string temp=Path.Combine(dir,Guid.NewGuid().ToString("N")+".tmp");
        try
        {
            File.WriteAllBytes(temp,JsonSerializer.SerializeToUtf8Bytes(updated,LauncherPage.Json));
            File.Move(temp,Path.Combine(dir,"preferences.json"),true);
            preferences=updated;
            view=view with {Options=updated.Options};
        }
        finally { File.Delete(temp); }
    }

    internal View Command(string action,UpdateOptions? options=null)
    {
        lock(sync)
        {
            if (action=="status") return view;
            if (action=="pause")
            {
                if (view.State!="installing") operation?.Cancel();
                return view;
            }
            if (operation!=null) return view;
            if (action=="settings" && options?.Channel is "preview" or "stable")
            {
                if (options.Channel!=preferences.Options.Channel)
                {
                    Save(preferences with {Options=options,Skip=0});
                    offer=null;
                    signed=null;
                    view=new(options,current,"idle");
                }
                else Save(preferences with {Options=options});
                return view;
            }
            if (action=="skip" && offer!=null)
            {
                Save(preferences with {Skip=offer.Build});
                return view=view with {State="skipped"};
            }
            if (action=="auto")
            {
                if(autoChecked || !preferences.Options.AutoCheck) return view;
                autoChecked=true;
            }
            else if(action=="install")
            {
                if (view.State is not ("ready" or "exported" or "permission" or "install-error" or "requested") || offer==null) return view;
            }
            else if(action!="check" && action!="download") throw new InvalidDataException("不支持的更新操作。");
            operation=new();
            var token=operation.Token;
            view=view with {Busy=true,State=action=="install"?"installing":"checking"};
            _=Task.Run(()=>Run(action,token));
            return view;
        }
    }

    private void State(string state)
    {
        lock(sync) view=view with {State=state};
    }

    private async Task Run(string action,CancellationToken stop)
    {
        try
        {
            if(action=="install") { await Install(); return; }
            var options=preferences.Options;
            if(options.WifiOnly && !wifi()) throw new WifiRequiredException();
            byte[] raw=await client.GetEnvelope(platform+"-"+options.Channel+".json",true,stop);
            var release=client.Verify<AppRelease>(raw).Validate(platform,options.Channel);
            client.SelectRelease(release);
            var preview=options.Channel=="preview";
            int highest=preview?preferences.Preview:preferences.Stable;
            if (release.Build<highest) throw new CryptographicException();
            lock(sync)
            {
                stop.ThrowIfCancellationRequested();
                if(release.Build>highest)
                    Save(preview?preferences with {Preview=release.Build}:preferences with {Stable=release.Build});
                offer=release.Build>current?release:null;
                signed=raw;
                if(offer==null) { view=new(options,current,"current",true); return; }
                view=new(options,current,"available",true,release.Version,release.Build,release.Notes,
                    Size:release.Full.Size,FullSize:release.Full.Size);
                if (action=="auto" && release.Build==preferences.Skip) { State("skipped"); return; }
            }
            DistributionClient.SafeFolder(Path.GetDirectoryName(dir)!);
            DistributionClient.SafeFolder(dir);
            DistributionClient.SafeFolder(cache);
            if(await release.Full.Matches(Path.Combine(cache,release.Full.Sha256),stop))
            {
                State("ready");
                return;
            }
            var delta=await release.FindPatch(cache,installed,stop);
            var download=delta?.Patch.Patch??release.Full;
            lock(sync) view=view with {Size=download.Size};
            if(action=="check" || action=="auto" && !options.AutoDownload) return;
            State("downloading");
            var path=await client.Download(download,cache,true,(n,total)=>
            {
                lock(sync) view=view with {Bytes=n,Size=total};
            },options.WifiOnly?wifi:null,stop);
            if(delta is {} match)
            {
                State("merging");
                await release.Rebuild(match.Patch,match.Basis,path,cache,stop);
                File.Delete(path);
            }
            State("ready");
        }
        catch(WifiRequiredException) { State("wifi"); }
        catch(InstallPermissionRequiredException) { State("permission"); }
        catch(OperationCanceledException) { State(stop.IsCancellationRequested?"paused":"network"); }
        catch(HttpRequestException ex) when (ex.StatusCode==HttpStatusCode.NotFound)
        { State("unavailable"); }
        catch(Exception ex) when(ex is InvalidDataException or JsonException or CryptographicException)
        { State("invalid"); }
        catch(Exception ex) when(ex is HttpRequestException or EndOfStreamException) { State("network"); }
        catch(Exception) { State(action=="install"?"install-error":"failed"); }
        finally
        {
            lock(sync)
            {
                view=view with {Busy=false};
                operation?.Dispose();
                operation=null;
            }
        }
    }

    private async Task Install()
    {
        var release=client.Verify<AppRelease>(signed!).Validate(platform,preferences.Options.Channel);
        string file=Path.Combine(cache,release.Full.Sha256);
        if(release.Build!=offer?.Build || release.Build<=current) throw new CryptographicException();
        if(platform=="android") checkInstallPermission?.Invoke();
        if(!await release.Full.Matches(file,CancellationToken.None)) throw new CryptographicException();
        if(platform is "ios" or "android") UpdateBackup.Create(runtime,saves,Path.Combine(runtime,"Backups"));
        if(platform=="android")
        {
            await install!(file);
            State("requested");
            return;
        }
        // Keep the original, verified package as a basis for the next delta.
        string target=platform=="ios"?DistributionClient.SafeFolder(Path.Combine(runtime,"Updates")):dir;
        string name=platform.Contains('-')?$"StardewUnified-{release.Version}-{platform}.zip":"StardewUnified-"+release.Version+"-"+release.Build+(platform=="ios"?"-unsigned.ipa":".exe");
        string dest=Path.Combine(target,name);
        if(!await release.Full.Matches(dest,CancellationToken.None))
        {
            if(File.Exists(dest)) throw new IOException("目标文件已被修改。");
            string temp=dest+"."+Guid.NewGuid().ToString("N")+".tmp";
            try
            {
                File.Copy(file,temp);
                if(!await release.Full.Matches(temp,CancellationToken.None)) throw new CryptographicException();
                File.Move(temp,dest);
            }
            finally { File.Delete(temp); }
        }
        if(platform=="ios") State("exported");
        else { await install!(dest); State("requested"); }
    }
}

internal sealed class InstallPermissionRequiredException : Exception { }
