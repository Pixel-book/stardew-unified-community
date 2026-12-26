using System.IO.Compression;
using System.Text.Json;
using Unified.Launcher.Shared;
using Xunit;

public sealed class LightingTests : IDisposable
{
    private readonly string root=Directory.CreateTempSubdirectory("unified-light-").FullName;
    private string Data => Path.Combine(root,"LauncherData");
    private string Mods => Path.Combine(root,"LocalMods");
    private string Saves => Path.Combine(root,"Saves");
    public void Dispose() => Directory.Delete(root,true);

    [Theory]
    [InlineData("off",true)]
    [InlineData("light",true)]
    [InlineData("balanced",true)]
    [InlineData("quality",true)]
    [InlineData("custom",true)]
    [InlineData("../Mods",false)]
    public void ModesAndRanges(string mode,bool valid)
    {
        var settings=new LightingOptions(mode,Exposure:true);
        Assert.Equal(valid,settings.Valid());
        Assert.False(settings.Effective().AdvancedWater);
        Assert.True((settings with {AdvancedWater=true}).Effective().AdvancedWater);
        Assert.False((settings with {Water=-1}).Valid());
        Assert.False((settings with {Rays=101}).Valid());
        Assert.Equal(mode=="custom" || mode=="off" || !valid,settings.Effective().Exposure);
        if(mode=="light") Assert.Equal(0,settings.Effective().Fog+settings.Effective().Rays);
    }

    [Fact]
    public void RejectIncompleteArchiveBeforeWriting()
    {
        using var bytes=new MemoryStream();
        using (var zip=new ZipArchive(bytes,ZipArchiveMode.Create,true)) zip.CreateEntry("../bad");
        bytes.Position=0;
        Assert.Throws<InvalidDataException>(()=>LocalLighting.Extract(bytes,Path.Combine(root,"stage")));
        Assert.Empty(Directory.GetFileSystemEntries(root));
    }

    [Fact]
    public async Task NoBundleMustFailClosedAndBadGuiInputNeverPersists()
    {
        string result=await LauncherPage.HandleAsync("android",Mods,Saves,
            """{"id":1,"action":"lighting","lighting":{"mode":"custom","fog":200}}""");
        Assert.Contains("\"ok\":false",result);
        Assert.False(File.Exists(Path.Combine(Data,"lighting.json")));
        var state=LocalLighting.Read(Data);
        Assert.Equal("off",state.Options.Mode);
        if (!state.Available)
            Assert.Throws<InvalidDataException>(()=>LocalLighting.Save(Data,new("quality")));
    }

#if TEST_RADIANCE
    [Theory]
    [InlineData("ios")]
    [InlineData("android")]
    public async Task RealBundleIndependentOfFarmAndLan(string platform)
    {
        var lib=new FarmLibrary(platform,Mods,Saves);
        var builtins=Directory.CreateDirectory(Path.Combine(root,"BuiltIns")).FullName;
        var prefs=lib.ChangeLighting(new("custom",Water:75,Exposure:true));
        Assert.True(prefs.Available);
        var document=Path.Combine(Data,"lighting.json");
        var original=File.ReadAllBytes(document);
        var marker=Path.Combine(Data,"lighting.pending");
        await lib.PrepareAsync(new Selection("lan","farm.local:24642",[]),true);
        var mods=lib.Activate(builtins);
        string lighting=Path.Combine(mods,LocalLighting.Id);
        Assert.True(File.Exists(Path.Combine(lighting,"SDV-Radiance.dll")));
        Assert.Equal(20,Directory.GetFiles(Path.Combine(lighting,"assets"),"*.mgfxo").Length);
        Assert.True(File.Exists(Path.Combine(lighting,"i18n","zh.json")));
        Assert.Equal(File.ReadAllText(marker),File.ReadAllText(Path.Combine(lighting,"session.txt")));
        Assert.DoesNotContain(LocalLighting.Id,File.ReadAllText(Path.Combine(Data,"library.json")));
        Assert.Empty(Directory.EnumerateFileSystemEntries(Mods));
        Assert.Equal("interrupted",LocalLighting.Read(Data).Warning);
        Assert.Equal("off",LocalLighting.Read(Data).Options.Mode);
        var farm=Directory.CreateDirectory(Path.Combine(Saves,"A_1"));
        File.WriteAllText(Path.Combine(farm.FullName,"A_1"),"fixture");
        File.WriteAllText(Path.Combine(farm.FullName,"SaveGameInfo"),"fixture");
        await lib.PrepareAsync(new("save","A_1",[]),true);
        Assert.False(Directory.Exists(Path.Combine(lib.Activate(builtins),LocalLighting.Id)));
        Assert.Equal(original,File.ReadAllBytes(document));
        lib.ChangeLighting(prefs.Options);
        Assert.False(File.Exists(marker));
        foreach (var conflict in new[]{"ameisen.SpriteMaster","AURPINE.clearglasses",LocalLighting.Id})
            Assert.False(LocalLighting.Mount(Data,mods,new[]{conflict}));
        Assert.Equal("conflict",LocalLighting.Read(Data).Warning);
        Assert.Equal(original,File.ReadAllBytes(document));
        lib.ChangeLighting(prefs.Options with { Mode="off" });
        Assert.Equal(75,LocalLighting.Read(Data).Options.Water);
        Assert.Equal("fixture",File.ReadAllText(Path.Combine(farm.FullName,"A_1")));
    }
#endif
}
