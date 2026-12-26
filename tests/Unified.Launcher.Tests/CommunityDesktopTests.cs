using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;
using Unified.Desktop;
using Unified.Launcher.Shared;
using Unified.Mods;
using Xunit;

public sealed class CommunityDesktopTests : IDisposable
{
    private readonly string temp=Directory.CreateTempSubdirectory("community-").FullName;
    private readonly string key=ManifestSigning.CreatePrivateKeyPem();
    private string Source => Path.Combine(temp,"input");
    private string Feed => Path.Combine(temp,"feed");

    [Theory]
    [InlineData("native",null)]
    [InlineData("compatible","1")]
    [InlineData("retina","0")]
    public void MacHintsAreChildScoped(string mode,string? hint)
    {
        var before=Environment.GetEnvironmentVariable("SDL_VIDEO_HIGHDPI_DISABLED");
        var cmd=new ProcessStartInfo();
        cmd.Environment.Remove("SDL_VIDEO_HIGHDPI_DISABLED");
        DesktopGraphics.ConfigureMac(cmd,mode);
        cmd.Environment.TryGetValue("SDL_VIDEO_HIGHDPI_DISABLED",out var actual);
        Assert.Equal(hint,actual);
        Assert.Equal("1",cmd.Environment["SDL_VIDEO_MAC_FULLSCREEN_SPACES"]);
        Assert.Equal("1",cmd.Environment["SDL_MAC_CTRL_CLICK_EMULATE_RIGHT_CLICK"]);
        Assert.Equal(before,Environment.GetEnvironmentVariable("SDL_VIDEO_HIGHDPI_DISABLED"));
        Assert.Throws<ArgumentOutOfRangeException>(()=>DesktopGraphics.ConfigureMac(new(),"unknown"));
    }

    [Theory]
    [InlineData("windows-x64","macos-x64")]
    [InlineData("macos-x64","macos-arm64")]
    [InlineData("macos-arm64","windows-x64")]
    public void ReleaseIsBoundToCpuChannelAndKey(string target,string other)
    {
        var client=new DistributionClient([],ManifestSigning.Fingerprint(ManifestSigning.ExportPublicKey(key)),null);
        var release=new AppRelease(1,"release",target,"stable","0.1.0",100,"notes",new(15,new string('a',64)),[]);
        var payload=JsonSerializer.SerializeToUtf8Bytes(release,LauncherPage.Json);
        byte[] Envelope(string pem) => JsonSerializer.SerializeToUtf8Bytes(new {payload,signature=ManifestSigning.Sign(payload,pem),
            publicKey=ManifestSigning.ExportPublicKey(pem)},LauncherPage.Json);
        var decoded=client.Verify<AppRelease>(Envelope(key));
        Assert.Equal(100,decoded.Validate(target,"stable").Build);
        Assert.Throws<InvalidDataException>(()=>decoded.Validate(other,"stable"));
        Assert.Throws<InvalidDataException>(()=>decoded.Validate(target,"preview"));
        Assert.Throws<CryptographicException>(()=>client.Verify<AppRelease>(Envelope(ManifestSigning.CreatePrivateKeyPem())));
        var settings=new ClientUpdates(target,temp,temp,99,null,()=>false,null,client).Command("status").Options;
        Assert.Equal("stable",settings.Channel);
        Assert.True(settings.AutoCheck && settings.AutoDownload);
    }

    [Theory]
    [InlineData("https://farm.local:8462/api/client-packs/River_2/",true)]
    [InlineData("https://farm.local:8462/api/client-packs/",false)]
    [InlineData("https://farm.local:8462/api/client-packs/../session/",false)]
    [InlineData("https://farm.local:8462/api/client-packs/One/Two/",false)]
    [InlineData("https://farm.local:8462/api/client-packs/%2f/",false)]
    [InlineData("https://farm.local:8462/api/client-packs/Pack/?token=test",false)]
    [InlineData("https://other.example:8462/api/client-packs/River_2/",false)]
    [InlineData("https://farm.local/api/client-packs/River_2/",false)]
    [InlineData("http://farm.local:8462/api/client-packs/River_2/",false)]
    public void PanelCredentialsAreRestrictedToOneLocalPack(string address,bool allowed)
    {
        Assert.Equal(allowed,FarmLibrary.PanelPackTransport.Accepts(new Uri("https://farm.local:8462/api/"),new Uri(address)));
    }

    private void Mod(string name,object manifest)
    {
        var dir=Directory.CreateDirectory(Path.Combine(Source,name)).FullName;
        File.WriteAllBytes(Path.Combine(dir,"manifest.json"),JsonSerializer.SerializeToUtf8Bytes(manifest));
    }

    private void Base()
    {
        Mod("base",new{UniqueID="Example.Framework",Version="2.0.0",EntryDll="example.dll",MinimumApiVersion="4.5.2"});
        File.WriteAllBytes(Path.Combine(Source,"base","example.dll"),[1,2,3]);
    }

    [Fact]
    public async Task PublishChecksDependencyGraphAndRefusesToOverwrite()
    {
        Mod("a",new{UniqueID="Example.Farm",Version="1.0.0",ContentPackFor=new{UniqueID="example.framework",MinimumVersion="1.5.0"}});
        await Assert.ThrowsAsync<InvalidDataException>(()=>FarmLibrary.PublishAsync(Source,Feed,key,"macos"));
        Assert.False(Directory.Exists(Feed));
        Base();
        await FarmLibrary.PublishAsync(Source,Feed,key,"windows,macos");
        byte[] Read(string name)=>File.ReadAllBytes(Path.Combine(Feed,"manifest."+name));
        ManifestSigning.Verify(Read("json"),Read("sig"),Read("pub"),ManifestSigning.Fingerprint(ManifestSigning.ExportPublicKey(key)));
        var manifest=ManifestValidation.Parse(Read("json"));
        foreach(string target in new[]{"windows","macos"})
        {
            var items=ManifestValidation.Validate(manifest,target);
            Assert.Equal("Example.Framework",items[0].Id);
            Assert.Equal("2.0.0",items[1].Dependencies[items[0].Id]);
            foreach(var p in items)
                Assert.Equal(p.Sha256,Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(Path.Combine(Feed,p.PackagePath)))).ToLowerInvariant());
        }
        await Assert.ThrowsAsync<IOException>(()=>FarmLibrary.PublishAsync(Source,Feed,key,"macos"));
    }

    [Theory]
    [InlineData("config.json")]
    [InlineData("folder/secret.pem")]
    [InlineData(".env")]
    [InlineData("logs/debug.log")]
    [InlineData("sub/manifest.json")]
    public async Task PublishRejectsLocalState(string artifact)
    {
        Base();
        var path=Path.Combine(Source,"base",artifact);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path,"synthetic");
        await Assert.ThrowsAsync<InvalidDataException>(()=>FarmLibrary.PublishAsync(Source,Feed,key,"windows"));
        Assert.False(Directory.Exists(Feed));
    }

    [Fact]
    public async Task PersonalEffectsAndUnknownTargetsAreRejected()
    {
        Mod("style",new{UniqueID=LocalLighting.Id,Version="1.0.0",EntryDll="style.dll"});
        File.WriteAllBytes(Path.Combine(Source,"style","style.dll"),[1,2,3]);
        await Assert.ThrowsAsync<InvalidDataException>(()=>FarmLibrary.PublishAsync(Source,Feed,key,"windows"));
        await Assert.ThrowsAsync<InvalidDataException>(()=>FarmLibrary.PublishAsync(Source,Feed,key,"unknown"));
        Assert.Empty(Directory.EnumerateDirectories(temp,"feed*"));
    }

    public void Dispose() => Directory.Delete(temp,true);
}
