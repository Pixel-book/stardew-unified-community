using System.IO.Compression;
using System.Net;
using System.Security.Cryptography;
using System.Text.Json;
using Unified.Launcher.Shared;
using Unified.Mods;
using Xunit;
using static Unified.Launcher.Shared.FarmLibrary;

public sealed class CatalogTests : IDisposable
{
    private readonly string root=Directory.CreateTempSubdirectory("su-catalog-").FullName;
    private readonly string key=ManifestSigning.CreatePrivateKeyPem();
    private readonly Dictionary<string,byte[]> files=new();
    private readonly List<string> requests=[];
    private string Data=>Path.Combine(root,"LauncherData");
    private string State=>Path.Combine(Data,"library.json");
    private FarmLibrary Library=>new("windows",Path.Combine(root,"LocalMods"),Path.Combine(root,"Saves"));
    private readonly Selection draft=new("create","",[]);
    private const string cp="Test.Patcher", seed="Test.Seed", harvest="Test.Harvest", version="1.0.0";
    private sealed class Server(Func<string,byte[]> get):HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage req,CancellationToken ct)
        {
            Assert.Null(req.Headers.Authorization);
            Assert.Contains("/mods/",req.RequestUri!.AbsolutePath);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                {Content=new ByteArrayContent(get(req.RequestUri.Segments.Last()))});
        }
    }
    private DistributionClient Client=>new([new HttpClient(new Server(name=>{
        requests.Add(name);
        return files.TryGetValue(name,out var bytes)?bytes:throw new HttpRequestException();
    }))],ManifestSigning.Fingerprint(ManifestSigning.ExportPublicKey(key)),"private-access");
    public void Dispose()=>Directory.Delete(root,true);
    private void Local()
    {
        var dir=Directory.CreateDirectory(Path.Combine(root,"LocalMods",cp)).FullName;
        File.WriteAllBytes(Path.Combine(dir,"test.dll"),[]);
        File.WriteAllText(Path.Combine(dir,"manifest.json"),JsonSerializer.Serialize(new { Name=cp,UniqueID=cp,Version=version,EntryDll="test.dll" }));
    }
    private CatalogPack Package(string id,string? dependency=null,string? wrongId=null,bool dll=false)
    {
        using var memory=new MemoryStream();
        var needs=new List<Requirement>{new(cp,version)};
        if(dependency!=null) needs.Add(new(dependency,version));
        using(var archive=new ZipArchive(memory,ZipArchiveMode.Create,true))
        {
            using(var stream=archive.CreateEntry(id+"/manifest.json").Open())
                JsonSerializer.Serialize(stream,new { Name=id,UniqueID=wrongId??id,Version=version,
                    ContentPackFor=new {UniqueID=cp, MinimumVersion=version},
                    Dependencies=needs.Skip(1).Select(n=>new { UniqueID=n.Id,MinimumVersion=n.Minimum }) });
            if(dll) archive.CreateEntry(id+"/assets/test.DLL");
        }
        string hash=Convert.ToHexString(SHA256.HashData(memory.ToArray())).ToLowerInvariant();
        files[hash]=memory.ToArray();
        return new(id,version,id,"test","test",id,id,"test",[],["windows"],needs.ToArray(),[],new(memory.Length,hash));
    }
    private void Publish(int build,params CatalogPack[] packs)
    {
        var item=new Listing(1,null,"Sample","示例","测试",[],"test","https://www.nexusmods.com/stardewvalley/mods/1","official-only",null,null);
        byte[] payload=JsonSerializer.SerializeToUtf8Bytes(new CatalogIndex(1,"catalog",build,"1.6.15",[item],packs),LauncherPage.Json);
        files["index.json"]=JsonSerializer.SerializeToUtf8Bytes(new { payload,publicKey=ManifestSigning.ExportPublicKey(key),
            signature=ManifestSigning.Sign(payload,key) });
    }

    [Fact]
    public async Task OfflineFirstRunHasEmbeddedSearchAndNoUnverifiedDownloads()
    {
        var result=JsonSerializer.SerializeToElement(await Library.CatalogAsync(false,Client),LauncherPage.Json);
        Assert.True(result.GetProperty("offline").GetBoolean());
        var items=result.GetProperty("items").EnumerateArray().ToArray();
        Assert.Equal(100,items.Select(x=>x.GetProperty("nexusId").GetInt32()).Distinct().Count());
        Assert.All(items,x=>Assert.Equal("official-only",x.GetProperty("distribution").GetString()));
        Assert.Empty(result.GetProperty("packages").EnumerateArray());
    }

    [Fact]
    public async Task DownloadsClosureButDoesNotActivateInAnotherSave()
    {
        Local();
        var lib=Library;
        foreach(string name in new[]{"A_1","B_2"})
        {
            var dir=Directory.CreateDirectory(Path.Combine(root,"Saves",name)).FullName;
            File.WriteAllText(Path.Combine(dir,name),"data");
            File.WriteAllText(Path.Combine(dir,"SaveGameInfo"),"data");
        }
        Publish(1,Package(seed),Package(harvest,seed));
        await lib.CatalogAsync(true,Client);
        await lib.InstallCatalogAsync(draft,harvest,version,1,Client);
        Assert.False(File.Exists(State));
        Assert.Equal(3,requests.Count);
        await lib.PrepareAsync(new Selection("save","A_1",[harvest]),false);
        await lib.PrepareAsync(new Selection("save","B_2",[]),false);
        using var state=JsonDocument.Parse(File.ReadAllBytes(State));
        var profiles=state.RootElement.GetProperty("profiles");
        Assert.Equal(new[]{cp,seed,harvest},profiles.GetProperty("save:A_1").GetProperty("resolved").Deserialize<string[]>());
        Assert.Empty(profiles.GetProperty("save:B_2").GetProperty("resolved").EnumerateArray());
        Assert.Equal(3,requests.Count);
    }

    [Theory]
    [InlineData("cycle")]
    [InlineData("conflict")]
    [InlineData("requires")]
    [InlineData("platform")]
    [InlineData("lan")]
    [InlineData("official-only")]
    [InlineData("version")]
    [InlineData("build")]
    public async Task InvalidSelectionNeverStartsADownload(string issue)
    {
        if(issue!="requires") Local();
        var lib=Library;
        var first=Package(seed,issue=="cycle"?harvest:null);
        var second=Package(harvest,seed);
        if(issue=="conflict") first=first with {Conflicts=[harvest]};
        if(issue=="platform") second=second with {Platforms=["android"]};
        Publish(1,first,second);
        await lib.CatalogAsync(true,Client);
        var choice=issue=="lan"?new Selection("lan","localhost",[]):draft;
        await Assert.ThrowsAsync<InvalidDataException>(()=>lib.InstallCatalogAsync(choice,issue=="official-only"?"Sample":harvest,
            issue=="version"?"2.0.0":version,issue=="build"?2:1,Client));
        Assert.Single(requests);
        Assert.False(File.Exists(State));
    }

    [Theory]
    [InlineData("hash")]
    [InlineData("identity")]
    [InlineData("code")]
    [InlineData("deps")]
    public async Task BrokenSecondFileLeavesLibraryAndProfilesIntact(string issue)
    {
        Local();
        var lib=Library;
        await lib.PrepareAsync(draft,false);
        var before=File.ReadAllBytes(State);
        var first=Package(seed);
        var second=Package(harvest,seed,issue=="identity"?"Test.Other":null,issue=="code");
        if(issue=="hash") files[second.File.Sha256][1]^=1;
        if(issue=="deps") second=second with {Requires=[new(cp,version),new(seed,"0.9.9")]};
        Publish(1,first,second);
        await lib.CatalogAsync(true,Client);
        Task Attempt()=>lib.InstallCatalogAsync(draft,harvest,version,1,Client);
        if(issue=="hash") await Assert.ThrowsAsync<CryptographicException>(Attempt);
        else await Assert.ThrowsAsync<InvalidDataException>(Attempt);
        Assert.Equal(3,requests.Count);
        Assert.Equal(before,File.ReadAllBytes(State));
        var imports=Path.Combine(Data,"imports");
        Assert.False(Directory.Exists(imports) && Directory.EnumerateDirectories(imports).Any());
        Assert.True(File.Exists(Path.Combine(Data,"cache","catalog",first.File.Sha256)));
    }

    [Fact]
    public async Task RejectsEquivocationAndRollbackAndUsesCachedVersionOffline()
    {
        var lib=Library;
        Publish(3,Package(seed));
        await lib.CatalogAsync(true,Client);
        Publish(3,Package(harvest));
        await Assert.ThrowsAsync<InvalidDataException>(()=>lib.CatalogAsync(true,Client));
        Publish(2,Package(harvest));
        await Assert.ThrowsAsync<InvalidDataException>(()=>lib.CatalogAsync(true,Client));
        files.Clear();
        var result=JsonSerializer.SerializeToElement(await lib.CatalogAsync(true,Client),LauncherPage.Json);
        Assert.True(result.GetProperty("offline").GetBoolean());
        Assert.Equal(3,result.GetProperty("build").GetInt32());
        Assert.Equal(seed,result.GetProperty("packages")[0].GetProperty("id").GetString());
    }
}
