using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Unified.Launcher.Shared;
using Unified.Launcher.Windows;
using Unified.Mods;
using Xunit;

public sealed class LauncherTests : IDisposable
{
    private readonly string root = Directory.CreateTempSubdirectory("unified-launch-test-").FullName;
    private string Mods => Path.Combine(root,"LocalMods");
    private string Saves => Path.Combine(root,"Saves");
    private string Data => Path.Combine(root,"LauncherData");
    private FarmLibrary Library(string platform="windows") => new(platform,Mods,Saves);
    private static Selection Menu(params string[] mods) => new("menu","",mods);

    [Theory]
    [InlineData("farm.local", true)]
    [InlineData("farm.local:24643", true)]
    [InlineData("127.0.0.1:65535", true)]
    [InlineData("farm:0", false)]
    [InlineData("farm:65536", false)]
    [InlineData("farm:12:34", false)]
    [InlineData("farm:+1", false)]
    [InlineData("https://farm", false)]
    [InlineData("farm: 42", false)]
    public void RoomPortIsValidated(string address, bool expected)
        => Assert.Equal(expected, RoomAddress.IsValid(address));

    [Theory]
    [InlineData("example.org","https://example.org:8462/api/")]
    [InlineData("https://farm.local:443/","https://farm.local/api/")]
    [InlineData("192.168.2.4:9029","https://192.168.2.4:9029/api/")]
    public void HostPanelKeepsTheAddressAndFixedApiRoot(string value,string expected) =>
        Assert.Equal(expected,FarmLibrary.PanelAddress(value).AbsoluteUri);

    [Theory]
    [InlineData("http://farm.local")]
    [InlineData("https://name@farm.example")]
    [InlineData("farm:0")]
    [InlineData("farm.local/subdir")]
    [InlineData("farm.local?admin")]
    [InlineData("farm.local#admin")]
    public void HostPanelRejectsCredentialsRedirectsAndCleartext(string input) =>
        Assert.Throws<InvalidDataException>(()=>FarmLibrary.PanelAddress(input));

    [Fact]
    public async Task StoredPanelCorruptionCannotResetTrustOrPreventOfflinePlay()
    {
        var app=Library();
        Directory.CreateDirectory(Data);
        string saved=Path.Combine(Data,"panel-default.json");
        File.WriteAllText(saved,"{bad");
        Assert.NotNull(app.Snapshot());
        await app.PrepareAsync(Menu(),false);
        await Assert.ThrowsAsync<InvalidDataException>(()=>app.PanelAsync("probe",new("127.0.0.1"),null));
        Assert.Equal("{bad",File.ReadAllText(saved));
    }

    [Fact]
    public async Task PanelFarmCannotLaunchFromAnUntrustedRecentProfile()
    {
        var app=Library();
        var choice=new Selection("lan","farm.local:24642",[]) {PanelFarm=new string('b',24)};
        await Assert.ThrowsAsync<InvalidDataException>(()=>app.PrepareAsync(choice,true));
        Assert.False(File.Exists(Path.Combine(Data,"ready.json")));
    }

    [Fact]
    public async Task IosKeepsTwoPortsSeparate()
    {
        var app = Library("ios");
        Assert.Contains("maximum-scale=1,user-scalable=no", LauncherPage.Render("ios", Mods, Saves));
        Assert.DoesNotContain("user-scalable=no", LauncherPage.Render("windows", Mods, Saves));
        await app.PrepareAsync(new Selection("lan", "farm.local:24642", []), false);
        await app.PrepareAsync(new Selection("lan", "farm.local:24643", []), true);
        _ = app.Activate(null);
        Assert.Equal("farm.local:24643", Environment.GetEnvironmentVariable("UNIFIED_LAUNCH_LAN"));
        var profiles = JsonDocument.Parse(File.ReadAllText(Path.Combine(Data,"library.json"))).RootElement.GetProperty("profiles");
        Assert.Equal(2, profiles.EnumerateObject().Count());
    }

    [Fact]
    public void JournalSeparatesOwnerAndRemoteAndPreservesLongIdsAndLocalProgress()
    {
        var save=Farm("Sunny_457035972");
        string file=Path.Combine(Path.GetDirectoryName(save)!,"SaveGameInfo");
        const string xml="<Farmer><name>Sunny</name><farmName>River</farmName><UniqueMultiplayerID>-4893292785402288673</UniqueMultiplayerID><achievements><int>4</int><int>4</int><int>6</int></achievements></Farmer>";
        File.WriteAllText(file,xml);
        var folder=Directory.CreateDirectory(Path.Combine(Data,"achievements")).FullName;
        foreach(var mode in new[]{"save","dedicated"})
            File.WriteAllText(Path.Combine(folder,mode+".json"),JsonSerializer.Serialize(new {
                world="457035972", farmer="-4893292785402288673", name="Sunny", farm="River", mode,
                badges=new[]{new {id=4,name="收获",description="测试"}}
            }));
        Farm("Broken_10");
        File.WriteAllText(Path.Combine(Saves,"Broken_10","SaveGameInfo"),"<!DOCTYPE Farmer [<!ENTITY x 'bad'>]><Farmer>&x;</Farmer>");
        var data=JsonSerializer.SerializeToElement(Library().Journals(),LauncherPage.Json);
        var rows=data.GetProperty("rows").EnumerateArray().ToArray();
        Assert.Equal(2,rows.Length);
        Assert.Equal(1,data.GetProperty("skipped").GetInt32());
        var local=rows.Single(r=>r.GetProperty("mode").GetString()=="save");
        Assert.Equal("-4893292785402288673",local.GetProperty("farmer").GetString());
        Assert.Equal(2,local.GetProperty("badges").GetArrayLength());
        Assert.Equal("收获",local.GetProperty("badges")[0].GetProperty("name").GetString());
        Assert.Equal(1,rows.Single(r=>r.GetProperty("mode").GetString()=="dedicated").GetProperty("badges").GetArrayLength());
        Assert.Equal(xml,File.ReadAllText(file));
        Assert.Equal("original save",File.ReadAllText(save));
    }

    [Fact]
    public void GameOptionsOnlyWriteSupportedOverrides()
    {
        var lib=Library();
        Assert.Empty(lib.GameOptions());
        lib.GameOptions(new(){[1]=0,[21]=100,[11]=1,[34]=0});
        foreach(var bad in new Dictionary<int,int>[] {new(){[1]=101},new(){[20]=-1},new(){[11]=2},new(){[30]=1}})
            Assert.Throws<InvalidDataException>(()=>lib.GameOptions(bad));
        Assert.Equal(4,Library().GameOptions().Count);
        lib.GameOptions(new());
        Assert.Empty(Library().GameOptions());
    }

    [Fact]
    public async Task IosReturnReusesOnlyAnIdenticalProfileWithoutStartingAnotherHost()
    {
        Farm("A_1");Farm("B_2");
        var builtIns=Directory.CreateDirectory(Path.Combine(root,"Mods")).FullName;
        string folder=Mod("Options",need:"Provider",pack:true);
        Mod("Provider",parent:builtIns);
        var lib=Library("ios");
        var a=new Selection("save","A_1",["Options"]);
        try
        {
            AppDomain.CurrentDomain.SetData("Unified.ShowLauncher",(Action)(()=>{}));
            await lib.PrepareAsync(a,true);
            lib.Activate(builtIns);
            await lib.PrepareAsync(a,true);
            Assert.Equal("A_1",Environment.GetEnvironmentVariable("UNIFIED_LAUNCH_SAVE"));
            Assert.False(File.Exists(Path.Combine(Data,"ready.json")));
            await Assert.ThrowsAsync<InvalidDataException>(()=>lib.PrepareAsync(a with {Target="B_2"},true));
            File.WriteAllText(Path.Combine(folder,"content.json"),"{}");
            await Assert.ThrowsAsync<InvalidDataException>(()=>lib.PrepareAsync(a,true));
        }
        finally
        {
            AppDomain.CurrentDomain.SetData("Unified.ActiveProfile",null);
            AppDomain.CurrentDomain.SetData("Unified.ShowLauncher",null);
        }
    }

    [Fact]
    public async Task PreviewBindsLocalChineseToExactSourceAndOnlyWritesTheSession()
    {
        var dir=Mod("Example");
        var locale=Directory.CreateDirectory(Path.Combine(dir,"i18n")).FullName;
        File.WriteAllText(Path.Combine(locale,"default.json"),"""{"key":"Greeting {{name}} {0} %s"}""");
        const string text="""{"key":"你好 {0} {{name}} %s"}""";
        var lib=Library();
        object Preview(string json,string version="1.0.0",string? ticket=null)=>lib.PreviewLocale("Example",version,json,ticket);
        foreach (string bad in new[]{text.Replace("name","other"),text.Replace(" %s",""),text.Replace("key","Key"),text.Replace("{0}","{0} {0}"),"""{"key":"a","key":"b"}"""})
            Assert.Throws<InvalidDataException>(()=>Preview(bad));
        Assert.Throws<InvalidDataException>(()=>Preview(text,"2.0.0"));
        var preview=JsonSerializer.SerializeToElement(Preview(text));
        var digest=preview.GetProperty("digest").GetString();
        Assert.Throws<InvalidDataException>(()=>Preview(text+" ",ticket:digest));
        Assert.Empty(Directory.GetFiles(Data,"locale-*"));
        Preview(text,ticket:digest);
        Farm("A_1"); Farm("B_2");
        var translated=new Selection("save","A_1",["Example"]){Locales=new(){{"Example",digest!}}};
        await lib.PrepareAsync(translated,true);
        string path=Path.Combine(lib.Activate(null),"Example","i18n","zh.json");
        Assert.Equal("你好 {0} {{name}} %s",JsonDocument.Parse(File.ReadAllBytes(path)).RootElement.GetProperty("key").GetString());
        Assert.False(File.Exists(Path.Combine(locale,"zh.json")));
        await lib.PrepareAsync(new("save","B_2",["Example"]),true);
        Assert.False(File.Exists(Path.Combine(lib.Activate(null),"Example","i18n","zh.json")));
        var profiles=JsonSerializer.SerializeToElement(lib.Snapshot(),LauncherPage.Json).GetProperty("profiles");
        Assert.Equal(digest,profiles.GetProperty("save:A_1").GetProperty("locales").GetProperty("Example").GetString());
        await Assert.ThrowsAsync<InvalidDataException>(()=>lib.PrepareAsync(translated with {Locales=new(){{"Example","../bad"}}},true));
        File.WriteAllText(Path.Combine(locale,"zh.json"),"""{"key":"自带中文"}""");
        Assert.Throws<InvalidDataException>(()=>Preview(text));
        await lib.PrepareAsync(translated,true);
        Assert.Contains("自带中文",File.ReadAllText(Path.Combine(lib.Activate(null),"Example","i18n","zh.json")));
    }

    [Fact]
    public async Task RecognizedFarmMapIncludesInstalledContentPatcher()
    {
        Mod("Pathoschild.ContentPatcher");
        string dir=Mod("River.Map","Pathoschild.ContentPatcher",pack:true);
        File.WriteAllText(Path.Combine(dir,"content.json"),"""{"Changes":[{"Action":"EditData","Target":"Data/AdditionalFarms"}]}""");
        var lib=Library();
        var snapshot=JsonSerializer.SerializeToElement(lib.Snapshot(),LauncherPage.Json);
        Assert.Single(snapshot.GetProperty("mods").EnumerateArray(),m=>m.GetProperty("farmMap").GetBoolean());
        await lib.PrepareAsync(Menu("River.Map"),true);
        var session=lib.Activate(null);
        Assert.True(Directory.Exists(Path.Combine(session,"Pathoschild.ContentPatcher")));
        Assert.True(Directory.Exists(Path.Combine(session,"River.Map")));
    }

    private string Farm(string id)
    {
        var folder=Directory.CreateDirectory(Path.Combine(Saves,id));
        File.WriteAllText(Path.Combine(folder.FullName,"SaveGameInfo"),"summary");
        string path=Path.Combine(folder.FullName,id);
        File.WriteAllText(path,"original save");
        return path;
    }

    private string Mod(string id, string? need=null, string version="1.0.0", string? folder=null,
        string? minimum=null, bool pack=false, string api="4.0.0",string? parent=null)
    {
        string path=Directory.CreateDirectory(Path.Combine(parent??Mods,folder??id)).FullName;
        var item = new { UniqueID=id, Version=version, MinimumApiVersion=api, Name=id,
            EntryDll=pack?null:"test.dll",
            ContentPackFor=pack ? new { UniqueID=need, MinimumVersion=minimum } : null,
            Dependencies=need==null||pack ? null : new[] { new {UniqueID=need, MinimumVersion=minimum} } };
        File.WriteAllText(Path.Combine(path,"manifest.json"),JsonSerializer.Serialize(item));
        File.WriteAllText(Path.Combine(path,pack?"content.json":"test.dll"),"synthetic fixture, never executed");
        return path;
    }

    [Theory]
    [InlineData(null, "missing")]
    [InlineData("{\"label\":\"中文\"}", "present")]
    [InlineData("{\"label\":[]}", "unverified")]
    public void SnapshotReportsLocalChineseLocaleWithoutChangingFiles(string? json, string state)
    {
        var mod = Mod("Example.Locale");
        var locales = Directory.CreateDirectory(Path.Combine(mod,"i18n"));
        var zh = Path.Combine(locales.FullName,"zh.json");
        if (json != null) File.WriteAllText(zh,json);
        var result = JsonSerializer.SerializeToElement(Library().Snapshot()).GetProperty("mods");
        var item = Assert.Single(result.EnumerateArray(), m => m.TryGetProperty("Id",out var id) && id.GetString()=="Example.Locale");
        Assert.Equal(state,item.GetProperty("chineseLocale").GetString());
        if (json != null) Assert.Equal(json,File.ReadAllText(zh)); else Assert.False(File.Exists(zh));
    }

    [Fact]
    public void DesktopCompatibilityUsesActualInstalledSmapiAssembly()
    {
        var runtime = Directory.CreateDirectory(Path.Combine(root,"Game"));
        Mod("Requires452",api:"4.5.2");
        static bool IsSelectable(FarmLibrary library) => JsonSerializer
            .SerializeToElement(library.Snapshot(),LauncherPage.Json).GetProperty("mods")
            .EnumerateArray().Any(mod=>mod.TryGetProperty("id",out var id) && id.GetString()=="Requires452");
        Assert.False(IsSelectable(Library()));
        string? loader=Environment.GetEnvironmentVariable("UNIFIED_TEST_SMAPI_452_DLL");
        if (string.IsNullOrEmpty(loader)) return;
        File.Copy(loader,Path.Combine(runtime.FullName,"StardewModdingAPI.dll"));
        Assert.Equal("4.5.2",FarmLibrary.DetectSmapiVersion("windows",root));
        Assert.True(IsSelectable(Library()));
        Assert.False(IsSelectable(Library("android")));
        Assert.False(IsSelectable(Library("ios")));
    }

    [Fact]
    public async Task LauncherMusicMigratesExistingSettingsAndRetainsVolumeAcrossPlayers()
    {
        Directory.CreateDirectory(Data);
        string path=Path.Combine(Data,"preferences.json");
        File.WriteAllText(path,"""{"language":"ja","theme":"night","player":"default","players":[{"id":"default","name":"Ivy"}]}""");
        JsonElement Settings()=>JsonSerializer.SerializeToElement(Library().Snapshot(),LauncherPage.Json).GetProperty("preferences");
        Assert.Equal(35,Settings().GetProperty("musicVolume").GetInt32());
        Assert.False(Settings().GetProperty("musicMuted").GetBoolean());
        string response=await LauncherPage.HandleAsync("windows",Mods,Saves,
            """{"id":3,"action":"launcher-music","query":"20"}""");
        Assert.StartsWith("""window.suReply(3,{"ok":true""",response);
        Assert.Equal(20,Settings().GetProperty("musicVolume").GetInt32());
        Library().SetLauncherMusic("mute");
        Library().UpdatePlayer("new-player","Jun",null);
        Assert.True(Settings().GetProperty("musicMuted").GetBoolean());
        var prefs=Library().SetLauncherMusic("unmute");
        Assert.False(prefs.MusicMuted);
        Assert.Equal(20,prefs.MusicVolume);
        Assert.Equal("Ivy",prefs.Players[0].Name);
        Assert.Equal("night",prefs.Theme);
        Assert.Equal("ja",prefs.Language);
        byte[] saved=File.ReadAllBytes(path);
        foreach(string value in new[]{"","0","-1","101","5.0","14","file:/track.mp3"})
            Assert.Throws<InvalidDataException>(()=>Library().SetLauncherMusic(value));
        Assert.Equal(saved,File.ReadAllBytes(path));
    }

    [Fact]
    public async Task OpenAndRememberDoNotPrepareOrLaunchGame()
    {
        string slot=Farm("Seed_1");
        Mod("Base");
        string page=LauncherPage.Render("windows",Mods,Saves);
        Assert.Contains("Seed_1",page);
        Assert.Contains("id=\"orchard-track\"",page);
        Assert.Contains("window.createOrchardMusic",page);
        Assert.Contains("default-src 'none'",page);
        Assert.Contains("Content-Security-Policy",page);
        Assert.DoesNotContain("<script src=",page);
        string result=await LauncherPage.HandleAsync("windows",Mods,Saves,
            JsonSerializer.Serialize(new {id=7,action="remember",selection=Menu("Base")}));
        Assert.StartsWith("window.suReply(7,{\"ok\":true",result);
        var profiles=JsonSerializer.SerializeToElement(Library().Snapshot(),LauncherPage.Json).GetProperty("profiles");
        Assert.True(profiles.TryGetProperty("create:",out _));
        Assert.False(profiles.TryGetProperty("menu:",out _));
        Assert.False(File.Exists(Path.Combine(Data,"ready.json")));
        Assert.False(Directory.Exists(Path.Combine(Data,"sessions")));
        Assert.Equal("original save",File.ReadAllText(slot));
    }

    [Fact]
    public async Task FarmIsolationDependencyClosureAndOneUseHandoff()
    {
        string farmA=Farm("A_1"),farmB=Farm("B_2");
        Mod("Provider",version:"1.0");
        Mod("Pack","Provider",minimum:"1.0.0",pack:true);
        var lib=Library();
        await lib.PrepareAsync(new Selection("save","A_1",["Pack"]),true);
        string mods=lib.Activate(null);
        Assert.Equal("A_1",Environment.GetEnvironmentVariable("UNIFIED_LAUNCH_SAVE"));
        Assert.Equal("Provider,Pack",Environment.GetEnvironmentVariable("UNIFIED_LAUNCH_REQUIRE"));
        Assert.True(File.Exists(Path.Combine(mods,"Pack","content.json")));
        Assert.Throws<InvalidDataException>(()=>lib.Activate(null));
        await lib.PrepareAsync(new Selection("save","B_2",[]),true);
        Assert.Empty(Directory.GetDirectories(lib.Activate(null)));
        var state=JsonSerializer.SerializeToElement(Library().Snapshot(),LauncherPage.Json).GetProperty("profiles");
        Assert.Equal("Pack",state.GetProperty("save:A_1").GetProperty("enabled")[0].GetString());
        Assert.Equal(0,state.GetProperty("save:B_2").GetProperty("enabled").GetArrayLength());
        Assert.Equal(File.ReadAllText(farmA),File.ReadAllText(farmB));
        Assert.Equal("original save",File.ReadAllText(farmB));
    }

    [Theory]
    [InlineData("cycle")]
    [InlineData("missing")]
    [InlineData("old")]
    [InlineData("duplicate")]
    [InlineData("api")]
    [InlineData("prerelease")]
    [InlineData("missingfile")]
    public async Task FailedResolutionDoesNotCommit(string reason)
    {
        var lib=Library();
        await lib.PrepareAsync(Menu(),false);
        string state=Path.Combine(Data,"library.json");
        var before=File.ReadAllBytes(state);
        var path=Mod("A","B",api:reason=="api"?"12.0.0":"4.5.1",minimum:"1.0.0");
        if (reason!="missing") Mod("B",reason=="cycle"?"A":null,reason switch
        {
            "old"=>"0.9.9","prerelease"=>"1.0.0-beta",_=>"1.0.0"
        });
        if (reason=="duplicate") Mod("B",folder:"Other");
        if (reason=="missingfile") File.Delete(Path.Combine(path,"test.dll"));
        await Assert.ThrowsAsync<InvalidDataException>(()=>lib.PrepareAsync(Menu("A"),true));
        Assert.Equal(before,File.ReadAllBytes(state));
        Assert.False(File.Exists(Path.Combine(Data,"ready.json")));
    }

    [Fact]
    public async Task DisposableCopyCleanupPreservesEditedFilesAndMalformedLibrary()
    {
        string source=Mod("Local");
        var lib=Library();
        var state=Path.Combine(Data,"library.json");
        File.WriteAllText(state,"{invalid");
        await lib.PrepareAsync(Menu("Local"),true);
        Assert.Equal("{invalid",File.ReadAllText(Directory.GetFiles(Data,"library-unreadable-*.json").Single()));
        string active=lib.Activate(null);
        lib.ReleaseDesktop(active);
        Assert.False(Directory.Exists(active));
        Assert.True(Directory.Exists(source));
        await lib.PrepareAsync(Menu("Local"),true);
        string edited=lib.Activate(null);
        File.WriteAllText(Path.Combine(edited,"user.txt"),"keep this");
        lib.ReleaseDesktop(edited);
        Assert.Equal("keep this",File.ReadAllText(Path.Combine(edited,"user.txt")));
    }

    [Fact]
    public async Task RefuseChangedSessionBeforeLoading()
    {
        Mod("A");
        var lib=Library();
        await lib.PrepareAsync(Menu("A"),true);
        var dll=Directory.GetFiles(Path.Combine(Data,"sessions"),"test.dll",SearchOption.AllDirectories).Single();
        File.AppendAllText(dll,"changed");
        Assert.Throws<InvalidDataException>(()=>lib.Activate(null));
        Assert.Null(Environment.GetEnvironmentVariable("UNIFIED_LAUNCH_REQUIRE"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AndroidNeverRunsLeftoversFromTheSharedModsFolder(bool custom)
    {
        Farm("Stream_33");
        string builtIns=Path.Combine(root,"Mods");
        string old=Mod("Unified.MobileExample",parent:builtIns);
        Mod("Unified.LaunchBridge",parent:builtIns);
        Mod("Calendar");
        var app=Library("android");
        await app.PrepareAsync(new("save","Stream_33",custom?["Calendar"]:[]),true);
        var selected=app.Activate(builtIns);
        Assert.NotEqual(builtIns,selected);
        Assert.True(Directory.Exists(Path.Combine(selected,"Unified.LaunchBridge")));
        Assert.Equal(custom,Directory.Exists(Path.Combine(selected,"Calendar")));
        Assert.False(Directory.Exists(Path.Combine(selected,"Unified.MobileExample")));
        Assert.True(Directory.Exists(old));
    }

    [Fact]
    public async Task IosDataNeedsPreinstalledProviderAndRejectsImportedCode()
    {
        var lib=Library("ios");
        Mod("Data","Provider",pack:true);
        await Assert.ThrowsAsync<InvalidDataException>(()=>lib.PrepareAsync(Menu("Data"),true));
        string builtIns=Path.Combine(root,"Mods");
        Mod("Provider",parent:builtIns);
        Mod("ExternalCode");
        await Assert.ThrowsAsync<InvalidDataException>(()=>lib.PrepareAsync(Menu("ExternalCode"),true));
        await lib.PrepareAsync(Menu("Data"),true);
        Assert.Equal(2,Directory.GetDirectories(lib.Activate(builtIns)).Length);
    }

    [Fact]
    public void StardropKeepsOnlyUnambiguousLooseEntries()
    {
        string fixture=Path.Combine(root,"profile.json");
        File.WriteAllText(fixture,"""{"EnabledModIds":["A",{"UniqueId":"B","SourceId":"external"},"C","c",{"UniqueId":"D"}]}""");
        var (ids,skipped)=StardropImport.Read(fixture);
        Assert.Equal(["A","D"],ids.Order().ToArray());
        Assert.Equal(2,skipped);
    }

    [Fact]
    public async Task LanDiscoveryDeduplicatesAndFiltersReplies()
    {
        using var socket=new UdpClient(new IPEndPoint(IPAddress.Loopback,0));
        var pending=LauncherPage.DiscoverAsync((IPEndPoint)socket.Client.LocalEndPoint!);
        var request=await socket.ReceiveAsync().WaitAsync(TimeSpan.FromSeconds(4));
        Assert.Equal(new byte[]{0x88,0,0,0,0},request.Buffer);
        foreach(string name in new[]{"Other","StardewValley","Stardew Unified Vanilla Gateway"})
        {
            using var stream=new MemoryStream();
            using var writer=new BinaryWriter(stream);
            writer.Write(new byte[]{0x89,0,0,0,0});
            writer.Write("1.6"); writer.Write(name);
            byte[] packet=stream.ToArray();
            packet[3]=(byte)((packet.Length-5)*8);
            packet[4]=(byte)((packet.Length-5)>>5);
            Assert.Equal(name!="Other",LauncherPage.IsStardew(packet));
            Assert.False(LauncherPage.IsStardew(packet[..^1]));
            await socket.SendAsync(packet,request.RemoteEndPoint);
        }
        Assert.Equal(new[]{"127.0.0.1"},await pending);
        var lib=Library();
        await lib.PrepareAsync(new Selection("lan","127.0.0.1",[]),true);
        lib.Activate(null);
        Assert.Equal("127.0.0.1",Environment.GetEnvironmentVariable("UNIFIED_LAUNCH_LAN"));
        Assert.Null(Environment.GetEnvironmentVariable("UNIFIED_LAUNCH_SAVE"));
    }

    [Theory]
    [InlineData("windows")]
    [InlineData("android")]
    public async Task SignedServerHonoursPinsRepairsCacheAndRequiresFreshManifest(string platform)
    {
        string release=Directory.CreateDirectory(Path.Combine(root,"release")).FullName;
        string publisher=Path.Combine(root,"publisher");
        string key=ManifestSigning.CreatePrivateKeyPem();
        string pin=ManifestSigning.Fingerprint(ManifestSigning.ExportPublicKey(key));
        var packages=new List<ModPackage>();
        foreach(string id in new[]{"Provider","Pack"})
        {
            bool pack=id=="Pack";
            string path=Mod(id,pack?"Provider":null,pack:pack,parent:publisher);
            var zip=await ModPackageBuilder.CreateZipAsync(path,Path.Combine(release,id+".zip"));
            var requires=new Dictionary<string,string>();
            if(pack) requires.Add("Provider","1.0.0");
            packages.Add(new ModPackage(id,"1.0.0",requires,[platform],id+".zip",zip.Sha256,zip.Size));
        }
        await ManifestSigning.WriteSignedManifestAsync(new ModManifest(1,packages),key,release);
        var digest=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(Path.Combine(release,"manifest.json"))));
        var builder=WebApplication.CreateBuilder();
        builder.Logging.ClearProviders();
        await using var server=builder.Build();
        int count=0;
        bool fail=false;
        server.MapGet("/{file}",(string file)=>{
            if (file.EndsWith(".zip"))
            {
                Interlocked.Increment(ref count);
                if(fail) return Results.StatusCode(503);
            }
            return Results.File(Path.Combine(release,Path.GetFileName(file)),"application/octet-stream");
        });
        server.Urls.Add("http://127.0.0.1:0");
        await server.StartAsync();
        var choice=new Selection("lan","localhost",[],server.Urls.Single()+"/",pin,digest);
        var lib=Library(platform);
        await Assert.ThrowsAsync<InvalidDataException>(()=>lib.PrepareAsync(choice with {RequiredHash=new string('0',64)},true));
        await Assert.ThrowsAsync<CryptographicException>(()=>lib.PrepareAsync(choice with {Pin=new string('0',64)},true));
        Assert.Equal(0,count);
        await lib.PrepareAsync(choice,false);
        Assert.Equal(2,count);
        await lib.PrepareAsync(choice,true);
        Assert.Equal(2,count);
        var active=lib.Activate(null);
        Assert.True(File.Exists(Path.Combine(active,"Pack","content.json")));
        Assert.True(File.Exists(Path.Combine(active,"Provider","manifest.json")));
        Assert.True(File.Exists(Path.Combine(Path.GetDirectoryName(active)!,"launch.json")));
        Assert.Equal("Provider,Pack",Environment.GetEnvironmentVariable("UNIFIED_LAUNCH_REQUIRE"));
        File.WriteAllText(Path.Combine(active,"Pack","config.json"),"""{"Map":true}""");
        string cached=Directory.GetFiles(Path.Combine(Data,"archives"),"*.zip").First();
        var bytes=File.ReadAllBytes(cached);
        bytes[1]^=1;
        File.WriteAllBytes(cached,bytes);
        fail=true;
        await Assert.ThrowsAsync<HttpRequestException>(()=>lib.PrepareAsync(choice,true));
        Assert.False(File.Exists(Path.Combine(Data,"ready.json")));
        fail=false;
        await lib.PrepareAsync(choice,true);
        Assert.Equal(4,count);
        Assert.NotEqual(bytes,File.ReadAllBytes(cached));
        Assert.Empty(Directory.GetFileSystemEntries(Path.Combine(Data,"downloads")));
        Assert.False(File.Exists(Path.Combine(lib.Activate(null),"Pack","config.json")));
        await File.AppendAllTextAsync(Path.Combine(release,"manifest.json")," ");
        await Assert.ThrowsAsync<CryptographicException>(()=>lib.PrepareAsync(choice,true));
        Assert.False(File.Exists(Path.Combine(Data,"ready.json")));
        await server.StopAsync();
    }

    [Fact]
    public async Task MobileDeclarationsAreBoundToTheSelectedSaveAndCanBeHidden()
    {
        Farm("A_1");Farm("B_2");
        string path=Mod("My.Test");
        File.WriteAllText(Path.Combine(path,"manifest.json"),"""
            { "Name":"Test", "UniqueID":"My.Test", "Version":"1.0", "EntryDll":"test.dll",
              "UnifiedMobileKeys":["Shift+Q","Ctrl+F2","F2","Escape","F2",42],"UpdateKeys":["Nexus:239@New"] }
            """);
        var lib=Library("android");
        var item=JsonSerializer.SerializeToElement(lib.Snapshot(),LauncherPage.Json).GetProperty("mods")[0];
        Assert.Equal(239,item.GetProperty("nexus").GetInt32());
        var a=new Selection("save","A_1",["My.Test"]);
        await lib.PrepareAsync(a,true);
        lib.Activate(null);
        Assert.Equal("LeftShift+Q,LeftControl+F2,F2",Environment.GetEnvironmentVariable("UNIFIED_MOBILE_KEYS"));
        await lib.PrepareAsync(new Selection("save","B_2",[]),true);
        lib.Activate(null);
        Assert.True(string.IsNullOrEmpty(Environment.GetEnvironmentVariable("UNIFIED_MOBILE_KEYS")));
        await lib.PrepareAsync(a with { Hotkeys=["Ctrl+5","Tab"] },true);
        lib.Activate(null);
        Assert.Equal("LeftControl+D5,TAB",Environment.GetEnvironmentVariable("UNIFIED_MOBILE_KEYS"));
        await lib.PrepareAsync(a with { Hotkeys=[] },true);
        lib.Activate(null);
        Assert.True(string.IsNullOrEmpty(Environment.GetEnvironmentVariable("UNIFIED_MOBILE_KEYS")));
        await Assert.ThrowsAsync<InvalidDataException>(()=>lib.PrepareAsync(a with { Hotkeys=["Ctrl+Shift+F1"] },true));
        Assert.False(File.Exists(Path.Combine(Data,"ready.json")));
    }

    [Theory]
    [InlineData("android",false)]
    [InlineData("android",true)]
    [InlineData("ios",false)]
    [InlineData("ios",true)]
    public async Task OnlyActivatedMobileSettingsFollowTheSameFarmAndVersion(string platform,bool bom)
    {
        Farm("A_1"); Farm("B_2");
        var builtIns=platform=="ios"?Path.Combine(root,"Mods"):null;
        Mod("Provider",parent:builtIns);
        string source=Mod("Options","Provider",pack:true);
        var lib=Library(platform);
        var a=new Selection("save","A_1",["Options"]);
        async Task<string> Start(Selection which)
        {
            await lib.PrepareAsync(which,true);
            return Path.Combine(lib.Activate(builtIns),"Options","config.json");
        }
        var original=await Start(a);
        File.WriteAllText(original,"{\"Map\":true}",new System.Text.UTF8Encoding(bom));
        Assert.False(File.Exists(await Start(a with {Target="B_2"})));
        await lib.PrepareAsync(a,true); // not activated, never becomes a source
        await Start(a with {Enabled=[]});
        var restored=await Start(a);
        Assert.True(JsonDocument.Parse(File.ReadAllText(restored)).RootElement.GetProperty("Map").GetBoolean());
        Assert.False(File.Exists(Path.Combine(source,"config.json")));
        File.WriteAllText(restored,"bad");
        Assert.False(File.Exists(await Start(a)));
        var current=await Start(a);
        File.WriteAllText(current,"{\"Map\":true}");
        var manifest=Path.Combine(source,"manifest.json");
        File.WriteAllText(manifest,File.ReadAllText(manifest).Replace("1.0.0","2.0.0"));
        Assert.False(File.Exists(await Start(a)));
    }

    [Fact]
    public async Task NpcMapCanUseItsOwnMapAndMinimapKeys()
    {
        Mod("Bouhm.NPCMapLocations");
        var lib=Library("android");
        var selection=Menu("Bouhm.NPCMapLocations");
        await lib.PrepareAsync(selection,true);
        lib.Activate(null);
        Assert.Equal("TAB",Environment.GetEnvironmentVariable("UNIFIED_MOBILE_KEYS"));
        await lib.PrepareAsync(selection with { Hotkeys=["Tab","OemPipe"] },true);
        lib.Activate(null);
        Assert.Equal("TAB,OEMPIPE",Environment.GetEnvironmentVariable("UNIFIED_MOBILE_KEYS"));
    }

    [Fact]
    public async Task LookupIsSuggestedOnlyWhenActiveAndUiCannotForgeResolvedKeys()
    {
        Mod("Pathoschild.LookupAnything");
        var lib=Library("android");
        await lib.PrepareAsync(Menu("Pathoschild.LookupAnything") with { ResolvedKeys=["F12"] },true);
        lib.Activate(null);
        Assert.Equal("F1",Environment.GetEnvironmentVariable("UNIFIED_MOBILE_KEYS"));
        await lib.PrepareAsync(Menu(),true);
        lib.Activate(null);
        Assert.True(string.IsNullOrEmpty(Environment.GetEnvironmentVariable("UNIFIED_MOBILE_KEYS")));
    }

    private string Archive(string folder)
    {
        string file=Path.Combine(root,Guid.NewGuid()+".zip");
        System.IO.Compression.ZipFile.CreateFromDirectory(folder,file);
        return file;
    }

    [Fact]
    public async Task MobileArchiveSupportsSingleFolderMultiplePacksAndInterruptedTransfer()
    {
        var lib=Library("ios");
        var saved=Farm("A_1");
        Mod("Base","Missing",pack:true,parent:Path.Combine(root,"src"));
        Mod("Another","Base",pack:true,parent:Path.Combine(root,"src"));
        var file=Archive(Path.Combine(root,"src"));
        var bytes=File.ReadAllBytes(file);
        var start=new FarmLibrary.Chunk(null,0,bytes.Length,Convert.ToBase64String(bytes[..19]));
        var reply=JsonSerializer.SerializeToElement(await lib.ImportChunkAsync(start));
        var ticket=reply.GetProperty("ticket").GetString();
        Assert.Empty(JsonSerializer.SerializeToElement(lib.Snapshot()).GetProperty("mods").EnumerateArray());
        await Assert.ThrowsAsync<InvalidDataException>(()=>lib.ImportChunkAsync(start with {Ticket=ticket,Offset=15}));
        Assert.Empty(Directory.GetFiles(Path.Combine(Data,"incoming")));
        ticket=JsonSerializer.SerializeToElement(await lib.ImportChunkAsync(start)).GetProperty("ticket").GetString();
        await lib.ImportChunkAsync(new(ticket,19,bytes.Length,Convert.ToBase64String(bytes[19..])));
        await lib.ImportZipAsync(file,false);
        Assert.Equal(2,JsonSerializer.SerializeToElement(lib.Snapshot()).GetProperty("mods").GetArrayLength());
        await Assert.ThrowsAsync<InvalidDataException>(()=>lib.PrepareAsync(Menu("Another"),true));
        var deps=Path.Combine(root,"dependency");
        var missing=Mod("Missing","Provider",pack:true,parent:deps);
        await lib.ImportZipAsync(Archive(missing),false);
        var core=Path.Combine(Data,"..","Mods");
        Mod("Provider",parent:core);
        await lib.PrepareAsync(Menu("Another"),true);
        var active=lib.Activate(core);
        Assert.Equal("Provider,Missing,Base,Another",Environment.GetEnvironmentVariable("UNIFIED_LAUNCH_REQUIRE"));
        Assert.True(File.Exists(Path.Combine(active,"Another","content.json")));
        Assert.Equal("original save",File.ReadAllText(saved));
    }

    [Fact]
    public async Task ZipIsAtomicAndRequiresPlatformSpecificCodeConsent()
    {
        string dir=Path.Combine(root,"src");
        Mod("One","Provider",pack:true,parent:dir);
        Mod("Two",parent:dir);
        var zip=Archive(dir);
        await Assert.ThrowsAsync<InvalidDataException>(()=>Library("ios").ImportZipAsync(zip,true));
        await Assert.ThrowsAsync<InvalidDataException>(()=>Library("android").ImportZipAsync(zip,false));
        Assert.False(Directory.Exists(Path.Combine(Data,"imports")));
        var lib=Library("android");
        Mod("Provider");
        await lib.ImportZipAsync(zip,true);
        var collision=Mod("Two",version:"2.0",parent:Path.Combine(root,"collision"));
        await Assert.ThrowsAsync<InvalidDataException>(()=>lib.ImportZipAsync(Archive(collision),true));
        Assert.Single(Directory.GetDirectories(Path.Combine(Data,"imports")));
        Assert.Empty(Directory.GetDirectories(Path.Combine(Data,"downloads")));
    }

    [Fact]
    public async Task ArchiveFailureDoesNotReplaceAnyProfile()
    {
        var lib=Library("ios");
        await lib.PrepareAsync(Menu(),false);
        var baseline=File.ReadAllBytes(Path.Combine(Data,"library.json"));
        var zip=Path.Combine(root,"corrupt.zip");
        using (var stream=System.IO.Compression.ZipFile.Open(zip,System.IO.Compression.ZipArchiveMode.Create))
            stream.CreateEntry("../not-a-mod.txt");
        await Assert.ThrowsAsync<InvalidDataException>(()=>lib.ImportZipAsync(zip,false));
        Assert.Equal(baseline,File.ReadAllBytes(Path.Combine(Data,"library.json")));
        Assert.False(File.Exists(Path.Combine(Data,"ready.json")));
        Assert.Empty(Directory.GetFiles(Mods));
    }

    private sealed class Responses(Func<HttpRequestMessage,Task<HttpResponseMessage>> send) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage message,CancellationToken cancel) => send(message);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task NexusAccountValidationReturnsTierOnlyAndDeniesUnreviewedDownload(bool premium)
    {
        const string key = "synthetic_key_for_account_validation";
        using var client = new HttpClient(new Responses(message =>
        {
            Assert.Equal(HttpMethod.Get,message.Method);
            Assert.Equal("https://api.nexusmods.com/v1/users/validate",message.RequestUri!.AbsoluteUri);
            Assert.Equal(key,message.Headers.GetValues("apikey").Single());
            return Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.OK) { Content=new StringContent(
                "{\"is_premium\":"+ (premium?"true":"false")+",\"name\":\"ignored\",\"key\":\"ignored\",\"email\":\"ignored\"}") });
        }));
        var account=JsonSerializer.SerializeToElement(await NexusCatalog.ValidateAccountAsync(key,client));
        Assert.Equal(premium,account.GetProperty("premium").GetBoolean());
        Assert.Single(account.EnumerateObject());
        string reply=await LauncherPage.HandleAsync("windows",Mods,Saves,
            JsonSerializer.Serialize(new {id=5,action="nexus",number=239,file=77,auth=key,trustCode=true}));
        Assert.Contains("\"ok\":false",reply);
        Assert.DoesNotContain(key,reply);
        Assert.Empty(Directory.GetFileSystemEntries(Mods));
    }

    [Fact]
    public async Task NexusAccountDoesNotExposeRejectedResponseBody()
    {
        const string sensitive = "synthetic_secret_in_provider_response";
        using var client = new HttpClient(new Responses(_ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.Unauthorized)
            { Content=new StringContent(sensitive) })));
        var error=await Assert.ThrowsAsync<InvalidDataException>(()=>NexusCatalog.ValidateAccountAsync("synthetic_REJECTED_key",client));
        Assert.DoesNotContain(sensitive,error.Message);
        Assert.DoesNotContain("synthetic_REJECTED_key",error.Message);
    }

    [Fact]
    public async Task NexusSearchIsAnonymousAndDownloadKeepsAuthorizationOffCdn()
    {
        var file=Path.Combine(root,"result.zip");
        int calls=0;
        using var client = new HttpClient(new Responses(async message=>
        {
            calls++;
            Assert.Equal("https",message.RequestUri!.Scheme);
            bool apiKey=message.Headers.Contains("apikey");
            static HttpResponseMessage Reply(string s)=>new(HttpStatusCode.OK) { Content = new StringContent(s) };
            if (message.RequestUri.AbsolutePath.EndsWith("download_link.json"))
            {
                Assert.True(apiKey);
                Assert.Equal("api.nexusmods.com",message.RequestUri.Host);
                return Reply("""[{"URI":"https://unrelated.invalid/archive"},{"URI":"https://cdn.nexusmods.com/file.zip"}]""");
            }
            Assert.False(apiKey);
            if (message.RequestUri.Host=="cdn.nexusmods.com") return Reply("synthetic archive");
            var q=await message.Content!.ReadAsStringAsync();
            if(q.Contains("UnifiedFiles"))return Reply("""
                {"data":{"modFiles":[{"modId":239,"fileId":77,"categoryId":1,"name":"Test","version":"1","size":12,"manager":1,
                    "detectedFileExtension":"zip","scannedV2":"VERIFIED","primary":1}]}}
                """);
            using var doc=JsonDocument.Parse(q);
            var filter=doc.RootElement.GetProperty("variables").GetProperty("filter");
            Assert.Equal("1303",filter.GetProperty("gameId")[0].GetProperty("value").GetString());
            Assert.Equal("239",filter.GetProperty("modId")[0].GetProperty("value").GetString());
            Assert.Contains("summary",doc.RootElement.GetProperty("query").GetString());
            return Reply("""{"data":{"mods":{"nodes":[{"modId":239,"name":"Test","version":"1.0","author":"A","summary":"  Summary <b>literal</b>  ","game":{"domainName":"stardewvalley"}}],"totalCount":1}}}""");
        }));
        var result = JsonSerializer.SerializeToElement(await NexusCatalog.SearchAsync("Nexus:239",client));
        Assert.Equal("Summary <b>literal</b>", result.GetProperty("matches")[0].GetProperty("summary").GetString());
        await NexusCatalog.DownloadAsync(239,77,new string('x',28),file,client);
        Assert.Equal(4,calls);
        Assert.Equal("synthetic archive",File.ReadAllText(file));
    }

    [Theory]
    [InlineData("Standard")]
    [InlineData("Riverland")]
    [InlineData("Forest")]
    [InlineData("Hills")]
    [InlineData("Wilderness")]
    [InlineData("Four Corners")]
    [InlineData("Beach")]
    [InlineData("ModFarm_MeadowlandsFarm")]
    public async Task FirstSaveTakesOverOnlyItsOwnCreationInstance(string farmType)
    {
        var lib=Library("android");
        var other=Farm("Other_2");
        Mod("Weather");
        var draft=new Selection("create","",["Weather"]) {FarmType=farmType, Instance=new string('a',32)};
        await lib.PrepareAsync(draft,true);
        var dir=lib.Activate(null);
        string instance=Environment.GetEnvironmentVariable("UNIFIED_LAUNCH_INSTANCE")!;
        Assert.True(Guid.TryParseExact(instance,"N",out _));
        Assert.NotEqual(draft.Instance,instance);
        Assert.Equal(farmType,Environment.GetEnvironmentVariable("UNIFIED_LAUNCH_FARM_TYPE"));
        File.WriteAllText(Path.Combine(dir,"Weather","config.json"),"""{"rain":true}""");
        JsonElement State()=>JsonSerializer.SerializeToElement(lib.Snapshot(),LauncherPage.Json);
        Assert.Equal("create:",State().GetProperty("current").GetString());
        string receipt=Path.Combine(Data,"created-"+instance+".json");
        File.WriteAllText(receipt,JsonSerializer.Serialize("Clover_1"));
        Assert.Equal("create:",State().GetProperty("current").GetString());
        Farm("Clover_1");
        var snapshot=State();
        Assert.Equal("save:Clover_1",snapshot.GetProperty("current").GetString());
        Assert.False(File.Exists(receipt));
        Assert.False(snapshot.GetProperty("profiles").TryGetProperty("create:",out _));
        var owned=snapshot.GetProperty("profiles").GetProperty("save:Clover_1").Deserialize<Selection>(LauncherPage.Json)!;
        Assert.Equal(instance,owned.Instance);
        Assert.Equal(farmType,owned.FarmType);
        await lib.PrepareAsync(owned with {Target="Other_2"},true);
        Assert.False(File.Exists(Path.Combine(lib.Activate(null),"Weather","config.json")));
        await lib.PrepareAsync(owned,true);
        Assert.True(File.Exists(Path.Combine(lib.Activate(null),"Weather","config.json")));
        Assert.Equal("original save",File.ReadAllText(other));
        await lib.PrepareAsync(draft,true);
        lib.Activate(null);
        Assert.NotEqual(instance,Environment.GetEnvironmentVariable("UNIFIED_LAUNCH_INSTANCE"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ExpandedMapsResolveTheirDeclaredIdsAndDependencies(bool bom)
    {
        Mod("Pathoschild.ContentPatcher");
        var folder=Mod("River.Map","Pathoschild.ContentPatcher",pack:true);
        File.WriteAllText(Path.Combine(folder,"content.json"),
            """{"Changes":[{"Action":"EditData","Target":"Data/AdditionalFarms","Entries":{"{{ModId}}.Lake":{"Id":"{{ModId}}.Lake"},"Stone":{"Id":"Stone"}}}]}""",new System.Text.UTF8Encoding(bom));
        var lib=Library();
        var draft=new Selection("create","",[]){MapPack="River.Map",FarmType="ModFarm_River.Map.Lake"};
        await lib.PrepareAsync(draft,true);
        var path=lib.Activate(null);
        Assert.True(Directory.Exists(Path.Combine(path,"River.Map")));
        Assert.True(Directory.Exists(Path.Combine(path,"Pathoschild.ContentPatcher")));
        await Assert.ThrowsAsync<InvalidDataException>(()=>lib.PrepareAsync(draft with {FarmType="ModFarm_Other"},true));
        await Assert.ThrowsAsync<InvalidDataException>(()=>lib.PrepareAsync(draft with {MapPack=null},true));
        Assert.False(File.Exists(Path.Combine(Data,"ready.json")));
    }

    [Fact]
    public async Task AReplacementFarmIsLockedToItsSaveAndDoesNotConflictWithAnOverlay()
    {
        Mod("Pathoschild.ContentPatcher");
        var replacement=Mod("Winter.Map","Pathoschild.ContentPatcher",pack:true);
        File.WriteAllText(Path.Combine(replacement,"content.json"),"""{"Changes":[{"Action":"Load","Target":"maps/farm"}]}""");
        var overlay=Mod("Snow","Pathoschild.ContentPatcher",pack:true);
        File.WriteAllText(Path.Combine(overlay,"content.json"),"""{"Changes":[{"Action":"EditMap","Target":"Maps/Farm"}]}""");
        var app=Library();
        var draft=new Selection("create","",["Snow"]){FarmType="Standard",MapPack="Winter.Map"};
        await Assert.ThrowsAsync<InvalidDataException>(()=>app.PrepareAsync(draft with {Enabled=["Winter.Map"],MapPack=null},true));
        await app.PrepareAsync(draft,true);
        app.Activate(null);
        string receipt=Path.Combine(Data,"created-"+Environment.GetEnvironmentVariable("UNIFIED_LAUNCH_INSTANCE")+".json");
        Farm("Clover_77");
        File.WriteAllText(receipt,JsonSerializer.Serialize("Clover_77"));
        await app.PrepareAsync(new("save","Clover_77",[]),true);
        var mods=app.Activate(null);
        Assert.True(Directory.Exists(Path.Combine(mods,"Winter.Map")));
        Assert.True(Directory.Exists(Path.Combine(mods,"Pathoschild.ContentPatcher")));
        Assert.False(Directory.Exists(Path.Combine(mods,"Snow")));
    }

    [Fact]
    public async Task BrokenReceiptsAndFarmerHintsCannotResetTheLibrary()
    {
        var app=Library();
        const string host="localhost:24123";
        await app.PrepareAsync(new("lan",host,[]),false);
        await app.PrepareAsync(new("create","",[]),true);
        app.Activate(null);
        var receipt=Path.Combine(Data,"created-"+Environment.GetEnvironmentVariable("UNIFIED_LAUNCH_INSTANCE")+".json");
        File.WriteAllText(receipt,"{");
        File.WriteAllText(Path.Combine(Data,"farmer-"+LauncherPage.Digest("default\n"+host)+".json"),"{");
        var state=JsonSerializer.SerializeToElement(app.Snapshot(),LauncherPage.Json);
        Assert.Equal("create:",state.GetProperty("current").GetString());
        Assert.Equal(2,state.GetProperty("profiles").EnumerateObject().Count());
        Assert.True(File.Exists(receipt));
        Assert.Empty(Directory.GetFiles(Data,"library-unreadable-*"));
    }

    [Fact]
    public async Task LanSelectionIgnoresLocalPicksAndSeparatesPlayerPreferences()
    {
        const string host="friends.local:24642";
        var lib=Library();
        var join=new Selection("lan",host,["Not.A.Server.Mod"]){Hotkeys=["F4"]};
        await lib.PrepareAsync(join,true);
        Assert.Empty(Directory.GetDirectories(lib.Activate(null)));
        Assert.True(string.IsNullOrEmpty(Environment.GetEnvironmentVariable("UNIFIED_MOBILE_KEYS")));
        string path=Path.Combine(Data,"farmer-"+LauncherPage.Digest("default\n"+host)+".json");
        File.WriteAllText(path,"""{"id":"-22","name":"Oak","world":"851","farm":"Hill"}""");
        JsonElement State()=>JsonSerializer.SerializeToElement(lib.Snapshot(),LauncherPage.Json);
        Assert.Equal("Oak",State().GetProperty("bindings").GetProperty(host).GetProperty("name").GetString());
        lib.UpdatePlayer("new-player","Jun",null);
        lib.UpdatePlayer("theme","winter",null);
        lib.UpdatePlayer("language","ja",null);
        Assert.Equal(JsonValueKind.Null,State().GetProperty("bindings").GetProperty(host).ValueKind);
        Assert.Equal("winter",State().GetProperty("preferences").GetProperty("theme").GetString());
        Assert.Throws<InvalidDataException>(()=>lib.UpdatePlayer("player","../../",null));
        Assert.Throws<InvalidDataException>(()=>lib.UpdatePlayer("new-player","jun",null));
        lib.UpdatePlayer("player","default",null);
        lib.UpdatePlayer("forget",null,host);
        Assert.False(File.Exists(path));
    }

    public void Dispose()
    {
        foreach(string key in new[]{"UNIFIED_LAUNCH_SAVE","UNIFIED_LAUNCH_LAN","UNIFIED_LAUNCH_REQUIRE","UNIFIED_MOBILE_KEYS","UNIFIED_LAUNCH_INSTANCE","UNIFIED_LAUNCH_FARM_TYPE","UNIFIED_PLAYER_PROFILE","UNIFIED_LAUNCH_MODE","UNIFIED_LANGUAGE"})
            Environment.SetEnvironmentVariable(key,null);
        Directory.Delete(root,true);
    }
}
