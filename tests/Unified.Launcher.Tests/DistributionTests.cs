using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text.Json;
using Unified.Launcher.Shared;
using Unified.Mods;
using Xunit;

public sealed class DistributionTests : IDisposable
{
    private readonly string home=Directory.CreateTempSubdirectory("su-release-").FullName;
    private readonly string signing=ManifestSigning.CreatePrivateKeyPem();
    private readonly byte[] body=RandomNumberGenerator.GetBytes(256*1024);
    private static DistributionBlob Blob(byte[] data)=>new(data.Length,Convert.ToHexString(SHA256.HashData(data)).ToLowerInvariant());
    private AppRelease Release=>new(1,"release","ios","preview","0.5.6",50601,"Release notes",Blob(body),[]);
    private sealed class Response(Func<HttpRequestMessage,HttpResponseMessage> respond):HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage message,CancellationToken stop)
            => Task.FromResult(respond(message));
    }
    private static HttpResponseMessage Bytes(byte[] data)=>new(HttpStatusCode.OK){Content=new ByteArrayContent(data)};
    private byte[] Sign(AppRelease offer)
    {
        byte[] payload=JsonSerializer.SerializeToUtf8Bytes(offer,LauncherPage.Json);
        return JsonSerializer.SerializeToUtf8Bytes(new{payload,publicKey=ManifestSigning.ExportPublicKey(signing),
            signature=ManifestSigning.Sign(payload,signing)});
    }
    private DistributionClient Client(params Func<HttpRequestMessage,HttpResponseMessage>[] responses)=>
        new(responses.Select(r=>new HttpClient(new Response(r))).ToArray(),ManifestSigning.Fingerprint(ManifestSigning.ExportPublicKey(signing)),"owner-read");
    private async Task<ClientUpdates.View> Complete(ClientUpdates app,string command)
    {
        var state=app.Command(command);
        using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(15));
        while(state.Busy) { await Task.Delay(5,timeout.Token); state=app.Command("status"); }
        return state;
    }
    public void Dispose() => Directory.Delete(home,true);

    [Fact]
    public void PinnedReleaseRejectsBadSignatureOtherChannelAndWrongPlatform()
    {
        var client=Client();
        var envelope=Sign(Release);
        var parsed=client.Verify<AppRelease>(envelope);
        Assert.Equal(Release.Full,parsed.Validate("ios","preview").Full);
        Assert.Throws<InvalidDataException>(()=>parsed.Validate("android","preview"));
        Assert.Throws<InvalidDataException>(()=>parsed.Validate("ios","stable"));
        Assert.Throws<InvalidDataException>(()=>(parsed with {Purpose="catalog"}).Validate("ios","preview"));
        var fields=JsonSerializer.Deserialize<Dictionary<string,byte[]>>(envelope)!;
        fields["payload"][4]^=1;
        Assert.Throws<CryptographicException>(()=>client.Verify<AppRelease>(JsonSerializer.SerializeToUtf8Bytes(fields)));
        Assert.Throws<CryptographicException>(()=>new DistributionClient([],new string('0',64),null).Verify<AppRelease>(envelope));
    }

    [Fact]
    public async Task InterruptedPublicDownloadResumesWithoutPrivateHeaderOrRedownloading()
    {
        int requests=0;
        var client=Client(r=>
        {
            Assert.Null(r.Headers.Authorization);
            Assert.Equal("/stardew-unified/mods/files/"+Release.Full.Sha256,r.RequestUri!.AbsolutePath);
            if (++requests==1)
            {
                var first=Bytes(body[..12345]);
                first.Content.Headers.ContentLength=body.Length;
                return first;
            }
            Assert.Equal(12345,r.Headers.Range!.Ranges.Single().From);
            var rest=Bytes(body[12345..]);
            rest.StatusCode=HttpStatusCode.PartialContent;
            rest.Content.Headers.ContentRange=new ContentRangeHeaderValue(12345,body.Length-1,body.Length);
            return rest;
        });
        Task<string> Get()=>client.Download(Release.Full,home,false,null,null,default);
        await Assert.ThrowsAsync<EndOfStreamException>(Get);
        Assert.Equal(12345,new FileInfo(Path.Combine(home,Release.Full.Sha256+".part")).Length);
        string file=await Get();
        Assert.Equal(body,File.ReadAllBytes(file));
        Assert.Equal(file,await Get());
        Assert.Equal(2,requests);
    }

    [Fact]
    public async Task RejectMalformedResumeAndCorruptFullResponse()
    {
        string dest=Path.Combine(home,Release.Full.Sha256);
        File.WriteAllBytes(dest+".part",body[..5]);
        var client=Client(_=>new(HttpStatusCode.PartialContent){Content=new ByteArrayContent(body)});
        await Assert.ThrowsAsync<InvalidDataException>(()=>client.Download(Release.Full,home,true,null,null,default));
        Assert.Equal(5,new FileInfo(dest+".part").Length);
        var tampered=Client(_=>Bytes(new byte[body.Length]));
        await Assert.ThrowsAsync<CryptographicException>(()=>tampered.Download(Release.Full,home,true,null,null,default));
        Assert.False(File.Exists(dest));
        Assert.False(File.Exists(dest+".part"));
    }

    [Fact]
    public async Task EmptyChannelDoesNotRetryThroughAnUnreachableRelay()
    {
        int contacts=0;
        var client=Client(_=>new(HttpStatusCode.NotFound),_=>{contacts++;throw new HttpRequestException();});
        var app=new ClientUpdates("windows",home,home,50501,null,()=>true,null,client);
        Assert.Equal("unavailable",(await Complete(app,"check")).State);
        Assert.Equal(0,contacts);
    }

    [Fact]
    public async Task AndroidPermissionRetryOnlyBacksUpAndRequestsInstallOnce()
    {
        bool allowed=false;
        int installed=0;
        var manifest=Sign(Release with {Platform="android"});
        var client=Client(r=>Bytes(r.RequestUri!.AbsolutePath.EndsWith(".json")?manifest:body));
        var app=new ClientUpdates("android",home,Path.Combine(home,"Saves"),15,null,()=>true,
            _=>{installed++;return Task.CompletedTask;},client,()=>{if(!allowed) throw new InstallPermissionRequiredException();});
        Assert.Equal("ready",(await Complete(app,"download")).State);
        Assert.Equal("permission",(await Complete(app,"install")).State);
        Assert.False(Directory.Exists(Path.Combine(home,"Backups")));
        Assert.Equal(0,installed);
        allowed=true;
        Assert.Equal("requested",(await Complete(app,"install")).State);
        Assert.Equal(1,installed);
        Assert.Single(Directory.GetFiles(Path.Combine(home,"Backups"),"*.zip"));
    }

    [Fact]
    public async Task WifiGateSignedFallbackAndSeparateIosExport()
    {
        bool wifi=false;
        var manifest=Sign(Release);
        int visits=0;
        var client=Client(_=>throw new HttpRequestException(),r=>
        {
            visits++;
            Assert.Equal("Bearer owner-read",r.Headers.Authorization?.ToString());
            return Bytes(r.RequestUri!.AbsolutePath.EndsWith("ios-preview.json")?manifest:body);
        });
        var app=new ClientUpdates("ios",home,Path.Combine(home,"Saves"),50502,null,()=>wifi,null,client);
        Assert.Equal("wifi",(await Complete(app,"auto")).State);
        Assert.Equal(0,visits);
        wifi=true;
        Assert.Equal("ready",(await Complete(app,"download")).State);
        Assert.Equal(2,visits);
        Assert.False(Directory.Exists(Path.Combine(home,"Updates")));
        Assert.Equal("exported",(await Complete(app,"install")).State);
        var export=Directory.GetFiles(Path.Combine(home,"Updates"),"*-unsigned.ipa").Single();
        Assert.Equal(body,File.ReadAllBytes(export));
        Assert.Single(Directory.GetFiles(Path.Combine(home,"Backups"),"*.zip"));
    }

    [Fact]
    public async Task RecheckFileOnInstallSkipPersistAndRejectOlderOffer()
    {
        int visits=0,installed=0;
        var offer=Release with {Platform="windows"};
        var client=Client(r=>{visits++;return Bytes(r.RequestUri!.AbsolutePath.EndsWith(".json")?Sign(offer):body);});
        ClientUpdates Restart()=>new("windows",home,home,50501,null,()=>false,_=>{installed++;return Task.CompletedTask;},client);
        var app=Restart();
        app.Command("settings",new(AutoDownload:false,WifiOnly:false));
        Assert.Equal("available",(await Complete(app,"auto")).State);
        Assert.Equal(1,visits);
        app.Command("skip");
        app=Restart();
        Assert.Equal("skipped",(await Complete(app,"auto")).State);
        Assert.Equal("ready",(await Complete(app,"download")).State);
        File.WriteAllText(Path.Combine(home,"LauncherData","updates","files",offer.Full.Sha256),"altered");
        Assert.Equal("invalid",(await Complete(app,"install")).State);
        Assert.Equal(0,installed);
        offer=offer with {Build=50502};
        Assert.Equal("invalid",(await Complete(Restart(),"check")).State);
    }

    [Fact]
    public async Task DeltaRebuildUsesVerifiedBasisAndChecksBoundsAndFullDigest()
    {
        byte[] before=body[..^5];
        string source=Path.Combine(home,"base");
        File.WriteAllBytes(source,before);
        async Task<string> Rebuild(long offset,byte[] tail)
        {
            using var buf=new MemoryStream();
            using(var w=new BinaryWriter(buf,System.Text.Encoding.UTF8,true))
            {
                w.Write("SUD1"u8);
                w.Write(offset);w.Write(before.Length);
                w.Write(-1L);w.Write(tail.Length);w.Write(tail);
            }
            var patch=new PackagePatch(Blob(before),Blob(buf.ToArray()));
            string input=Path.Combine(home,patch.Patch.Sha256);
            File.WriteAllBytes(input,buf.ToArray());
            var offer=(Release with {Patches=[patch]}).Validate("ios","preview");
            Assert.Equal(source,(await offer.FindPatch(home,source,default))!.Value.Basis);
            return await offer.Rebuild(patch,source,input,home,default);
        }
        await Assert.ThrowsAsync<InvalidDataException>(()=>Rebuild(long.MaxValue,body[^5..]));
        await Assert.ThrowsAsync<CryptographicException>(()=>Rebuild(0,new byte[5]));
        Assert.False(File.Exists(Path.Combine(home,Release.Full.Sha256)));
        Assert.Equal(body,File.ReadAllBytes(await Rebuild(0,body[^5..])));
        Assert.Empty(Directory.GetFiles(home,"*.assembling"));
    }
}
