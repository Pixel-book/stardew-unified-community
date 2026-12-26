using System.Net;
using System.Net.Http.Headers;
using System.Net.Sockets;
using System.Net.Security;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.Json;
using Unified.Mods;

namespace Unified.Launcher.Shared;

internal sealed record DistributionBlob(long Size, string Sha256)
{
    internal void Validate()
    {
        if (Size is <1 or >2147483648L || Sha256 is not {Length:64} || !Sha256.All(char.IsAsciiHexDigitLower))
            throw new InvalidDataException("文件摘要或长度不正确。");
    }

    internal async Task<bool> Matches(string path, CancellationToken stop)
    {
        Validate();
        if (!File.Exists(path)) return false;
        var info=new FileInfo(path);
        if (info.Length!=Size || info.Attributes.HasFlag(FileAttributes.ReparsePoint)) return false;
        using var f = File.OpenRead(path);
        return Convert.ToHexString(await SHA256.HashDataAsync(f,stop)).Equals(Sha256,StringComparison.OrdinalIgnoreCase);
    }
}

internal sealed class DistributionClient
{
    private const string ReleaseRoot="https://github.com/Pixel-book/stardew-unified-community/releases/";
    private const string PinnedKey="053f7a0d2322ab25a9201590e7d396bf2a8891660dcf03993ab50cb1c95079ea";
    private readonly System.Collections.Concurrent.ConcurrentDictionary<string,string> routes=new();
    private bool community;
    private sealed record Envelope(byte[] Payload, byte[] Signature, byte[] PublicKey);
    private readonly HttpClient[] endpoints;
    private readonly HttpClient[] publicEndpoints;
    private readonly string pin;
    private readonly string? access;

    internal static readonly DistributionClient Default = CreateDefault();
    internal bool Enrolled => community || access!=null;
    internal DistributionClient(HttpClient[] endpoints,string pin,string? access,HttpClient? website=null)
    {
        this.endpoints=endpoints;
        this.pin=pin;
        this.access=access;
        publicEndpoints=website==null?endpoints:[..endpoints,website];
    }

    private static DistributionClient CreateDefault()
    {
        // The public client has no enrollment token or network route override.
        var http=new HttpClient(new SocketsHttpHandler { AllowAutoRedirect=false, UseCookies=false,
            MaxResponseHeadersLength=32, ConnectTimeout=TimeSpan.FromSeconds(10),
            PooledConnectionLifetime=TimeSpan.FromMinutes(3) }) { Timeout=Timeout.InfiniteTimeSpan };
        return new([http],PinnedKey,null) { community=true };
    }

    internal void SelectRelease(AppRelease release)
    {
        if(!community) return;
        if(!Version.TryParse(release.Version,out var v) || v.Build<0 || v.ToString(3)!=release.Version)
            throw new InvalidDataException("Invalid release version.");
        string prefix="download/v"+release.Version+"/";
        routes[release.Full.Sha256]=prefix+"StardewUnified-"+release.Version+"-"+release.Platform+".zip";
        foreach (var patch in release.Patches)
            routes[patch.Patch.Sha256]=prefix+patch.Patch.Sha256+".patch";
    }

    private async Task<HttpResponseMessage> ReadAsset(HttpClient http, string route, long offset, CancellationToken stop)
    {
        string tail=route.StartsWith("files/",StringComparison.Ordinal)
            ? routes.TryGetValue(route[6..], out var file) ? file : throw new InvalidDataException("Unknown release artifact.")
            : "latest/download/"+route;
        var uri=new Uri(ReleaseRoot+tail);
        for(int i=0;i<4;i++)
        {
            if(uri.Scheme!="https" || !uri.IsDefaultPort || uri.UserInfo!="" ||
                !(uri.AbsoluteUri.StartsWith(ReleaseRoot,StringComparison.Ordinal) ||
                  uri.Host=="release-assets.githubusercontent.com" || uri.Host=="objects.githubusercontent.com"))
                throw new InvalidDataException("Untrusted release host.");
            using var req=new HttpRequestMessage(HttpMethod.Get,uri);
            req.Headers.UserAgent.ParseAdd("StardewUnified-Community/0.1");
            if(offset>0) req.Headers.Range=new RangeHeaderValue(offset,null);
            var res=await http.SendAsync(req,HttpCompletionOption.ResponseHeadersRead,stop).ConfigureAwait(false);
            if(res.StatusCode is HttpStatusCode.OK or HttpStatusCode.PartialContent) return res;
            using(res)
            {
                if ((int)res.StatusCode is not (301 or 302 or 303 or 307 or 308) || res.Headers.Location is not {} next)
                    throw new HttpRequestException("Release unavailable",null,res.StatusCode);
                uri=new Uri(uri,next);
            }
        }
        throw new HttpRequestException("Too many redirects");
    }

    private async Task<HttpResponseMessage> Request(string route,bool authenticated,long offset,CancellationToken stop)
    {
        if (authenticated && !Enrolled) throw new InvalidDataException("此客户端尚未加入内部更新渠道。");
        if (!route.All(c=>char.IsAsciiLetterOrDigit(c) || c is '-' or '.' or '/') || route.Contains("..") || route.StartsWith('/'))
            throw new InvalidDataException("无效资源路径。");
        var targets=authenticated?endpoints:publicEndpoints;
        for (int i=0;i<targets.Length;i++)
        {
            using var request=new HttpRequestMessage(HttpMethod.Get,"https://tests.invalid/stardew-unified/"+(authenticated?"private/":"mods/")+route);
            if (authenticated) request.Headers.Authorization=new AuthenticationHeaderValue("Bearer",access);
            if (offset>0) request.Headers.Range=new RangeHeaderValue(offset,null);
            using var timeout=CancellationTokenSource.CreateLinkedTokenSource(stop);
            timeout.CancelAfter(TimeSpan.FromSeconds(i==0 && targets.Length>1?4:20));
            try
            {
                var response=community ? await ReadAsset(targets[i],route,offset,timeout.Token) : await targets[i].SendAsync(request,HttpCompletionOption.ResponseHeadersRead,timeout.Token).ConfigureAwait(false);
                if (response.StatusCode is HttpStatusCode.OK or HttpStatusCode.PartialContent) return response;
                var status=response.StatusCode;
                response.Dispose();
                if ((int)status<500 || i+1==targets.Length) throw new HttpRequestException("更新源不可用。",null,status);
            }
            catch(Exception ex) when (i+1<targets.Length && !stop.IsCancellationRequested &&
                                            ex is HttpRequestException { StatusCode:null } or OperationCanceledException or IOException) { }
        }
        throw new HttpRequestException("更新源不可用。");
    }

    internal T Verify<T>(byte[] raw) where T:class
    {
        var envelope=JsonSerializer.Deserialize<Envelope>(raw,LauncherPage.Json);
        if (envelope?.Payload is not {Length:>0} || envelope.Signature is not {Length:64} ||
            envelope.PublicKey is not {Length:>0 and <512}) throw new CryptographicException();
        ManifestSigning.Verify(envelope.Payload,envelope.Signature,envelope.PublicKey,pin);
        return JsonSerializer.Deserialize<T>(envelope.Payload,LauncherPage.Json) ?? throw new InvalidDataException("清单损坏。");
    }

    internal async Task<byte[]> GetEnvelope(string name,bool authenticated,CancellationToken stop)
    {
        int limit=authenticated?65536:2097152;
        using var timeout=CancellationTokenSource.CreateLinkedTokenSource(stop);
        timeout.CancelAfter(TimeSpan.FromSeconds(30));
        using var response=await Request(name,authenticated,0,timeout.Token);
        if (response.StatusCode!=HttpStatusCode.OK || response.Content.Headers.ContentLength>limit)
            throw new InvalidDataException("清单长度异常。");
        using var data=new MemoryStream();
        using var s=await response.Content.ReadAsStreamAsync(timeout.Token);
        byte[] buf=new byte[32768];
        int read;
        while ((read=await s.ReadAsync(buf,timeout.Token))!=0)
        {
            if (data.Length+read>limit) throw new InvalidDataException("清单长度异常。");
            data.Write(buf,0,read);
        }
        return data.ToArray();
    }

    internal static string SafeFolder(string path)
    {
        var folder=Directory.CreateDirectory(path);
        if (folder.Attributes.HasFlag(FileAttributes.ReparsePoint)) throw new InvalidDataException("不能使用链接目录。");
        return folder.FullName;
    }

    internal async Task<string> Download(DistributionBlob blob,string folder,bool authenticated,Action<long,long>? progress,
        Func<bool>? canContinue,CancellationToken stop)
    {
        blob.Validate();
        string file=Path.Combine(SafeFolder(folder),blob.Sha256);
        if (await blob.Matches(file,stop)) { progress?.Invoke(blob.Size,blob.Size); return file; }
        string part=file+".part";
        long offset=0;
        if (File.Exists(part))
        {
            var info=new FileInfo(part);
            if (info.Attributes.HasFlag(FileAttributes.ReparsePoint)) throw new InvalidDataException("下载路径不可用。");
            offset=info.Length;
            if (offset>=blob.Size)
            {
                if (offset==blob.Size && await blob.Matches(part,stop)) { File.Move(part,file,true); return file; }
                File.Delete(part);
                offset=0;
            }
        }
        void Wifi() { if (canContinue!=null && !canContinue()) throw new WifiRequiredException(); }
        Wifi();
        using var response=await Request("files/"+blob.Sha256,authenticated,offset,stop);
        if (response.StatusCode==HttpStatusCode.OK)
        {
            // The server may have ignored Range. Discard the old partial without
            // opening its target for truncation, including a dangling symlink.
            if (File.Exists(part)) File.Delete(part);
            offset=0;
        }
        else if (response.Content.Headers.ContentRange is not { Unit:"bytes" } range ||
                 range.From!=offset || range.To!=blob.Size-1 || range.Length!=blob.Size)
            throw new InvalidDataException("服务器返回的续传范围有误。");
        if (response.Content.Headers.ContentLength is long size && size!=blob.Size-offset)
            throw new InvalidDataException("下载长度不符。");
        using (var data=await response.Content.ReadAsStreamAsync(stop))
        using (var dest=new FileStream(part,offset==0?FileMode.CreateNew:FileMode.Open,FileAccess.Write,FileShare.None,131072,true))
        using (var wait=CancellationTokenSource.CreateLinkedTokenSource(stop))
        {
            if (dest.Length!=offset) throw new IOException("续传文件已变更。");
            dest.Position=offset;
            var buf=new byte[131072];
            var nextCheck=Environment.TickCount64;
            progress?.Invoke(offset,blob.Size);
            while (true)
            {
                if (Environment.TickCount64>=nextCheck) { Wifi(); nextCheck=Environment.TickCount64+750; }
                wait.CancelAfter(TimeSpan.FromSeconds(30));
                int n=await data.ReadAsync(buf,wait.Token);
                if (n==0) break;
                if (offset+n>blob.Size) throw new InvalidDataException("下载数据超长。");
                await dest.WriteAsync(buf.AsMemory(0,n),stop);
                offset+=n;
                progress?.Invoke(offset,blob.Size);
            }
        }
        if (offset!=blob.Size) throw new EndOfStreamException("未下载完毕。");
        if (!await blob.Matches(part,stop))
        {
            File.Delete(part);
            throw new CryptographicException("文件校验失败。");
        }
        File.Move(part,file,true);
        return file;
    }
}

internal sealed class WifiRequiredException : IOException { }
