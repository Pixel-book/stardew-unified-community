using System.Text.Json;
using Unified.Launcher.Shared;
using Xunit;

public sealed class LocaleSafetyTests : IDisposable
{
    private readonly string root=Directory.CreateTempSubdirectory("locale-safety-").FullName;
    private string Mods=>Path.Combine(root,"Mods");
    private string Data=>Path.Combine(root,"LauncherData");
    private string Locale=>Path.Combine(Mods,"Example","i18n");
    private FarmLibrary Library()=>new("windows",Mods,Path.Combine(root,"Saves"));

    private void Mod(string source)
    {
        var dir=Directory.CreateDirectory(Locale).Parent!.FullName;
        File.WriteAllText(Path.Combine(dir,"manifest.json"),"""{"Name":"Example","UniqueID":"Example","Version":"1.0.0","EntryDll":"test.dll"}""");
        File.WriteAllText(Path.Combine(dir,"test.dll"),"fixture");
        File.WriteAllText(Path.Combine(Locale,"default.json"),source);
    }

    private static string Text(string value)=>JsonSerializer.Serialize(new Dictionary<string,string>{{"message",value}});
    private static string Digest(object preview)=>JsonSerializer.SerializeToElement(preview).GetProperty("digest").GetString()!;

    [Fact]
    public void LocaleAllowsReorderedNamedAndIndexedSubstitutions()
    {
        Mod(Text("{{player}} has {0} and {1}; %1$s %2$d"));
        var lib=Library();
        var translated=Text("%2$d %1$s：{1}、{0}，{{player}}");
        string digest=Digest(lib.PreviewLocale("Example","1.0.0",translated,null));
        lib.PreviewLocale("Example","1.0.0",translated,digest);
        Assert.Single(Directory.GetFiles(Data,"locale-*.json"));
        Assert.False(File.Exists(Path.Combine(Locale,"zh.json")));
    }

    [Theory]
    [InlineData("Hi {{name}}", "你好 {{other}}")]
    [InlineData("Hi {{name}}", "你好 {{name}} {{name}}")]
    [InlineData("Hi %s, %d", "你好 %d，%s")]
    [InlineData("Hi @!#$b#Next.$h", "你好 @！#$h#继续。$b")]
    [InlineData("$q 42/43 fallback#Question?", "$q 42/44 fallback#问题？")]
    [InlineData("${lad^lass}$", "${男^女^其他}$")]
    [InlineData("Hi %adj %noun", "你好 %adj %name")]
    [InlineData("First\nSecond", "第一第二")]
    public void LocaleRejectsChangedControlCodes(string source,string translated)
    {
        Mod(Text(source));
        var lib=Library();
        Assert.Throws<InvalidDataException>(()=>lib.PreviewLocale("Example","1.0.0",Text(translated),null));
        Assert.Empty(Directory.GetFiles(Data,"locale-*.json"));
    }

    [Fact]
    public void LocaleBindsExactSourceVersionAndKeySpelling()
    {
        Mod(Text("Hello {{name}}"));
        var lib=Library();
        string translated=Text("你好 {{name}}");
        string digest=Digest(lib.PreviewLocale("Example","1.0.0",translated,null));
        Assert.Throws<InvalidDataException>(()=>lib.PreviewLocale("Example","2.0.0",translated,digest));
        Assert.Throws<InvalidDataException>(()=>lib.PreviewLocale("Example","1.0.0",translated.Replace("message","Message"),null));
        Assert.Throws<InvalidDataException>(()=>lib.PreviewLocale("Example","1.0.0",translated+" ",digest));
        File.WriteAllText(Path.Combine(Locale,"default.json"),Text("Greetings {{name}}"));
        Assert.Throws<InvalidDataException>(()=>lib.PreviewLocale("Example","1.0.0",translated,digest));
        Assert.Empty(Directory.GetFiles(Data,"locale-*.json"));
    }

    [Fact]
    public async Task LocaleApplicationRejectsTamperedCacheAndPreservesBundledChinese()
    {
        Mod(Text("Hello {{name}}"));
        var lib=Library();
        string translated=Text("你好 {{name}}");
        string digest=Digest(lib.PreviewLocale("Example","1.0.0",translated,null));
        lib.PreviewLocale("Example","1.0.0",translated,digest);
        var save=Directory.CreateDirectory(Path.Combine(root,"Saves","Farm_1")).FullName;
        File.WriteAllText(Path.Combine(save,"SaveGameInfo"),"fixture");
        File.WriteAllText(Path.Combine(save,"Farm_1"),"fixture");
        var choice=new Selection("save","Farm_1",["Example"]){Locales=new(){{"Example",digest}}};
        string cache=Path.Combine(Data,"locale-"+digest+".json");
        string original=File.ReadAllText(cache);
        using (var doc=JsonDocument.Parse(original))
        {
            var node=System.Text.Json.Nodes.JsonNode.Parse(original)!;
            node["json"]=Text("篡改 {{name}}");
            File.WriteAllText(cache,node.ToJsonString());
        }
        await Assert.ThrowsAsync<InvalidDataException>(()=>lib.PrepareAsync(choice,true));
        File.WriteAllText(cache,original);
        string bundled=Text("自带中文 {{name}}");
        File.WriteAllText(Path.Combine(Locale,"zh.json"),bundled);
        Assert.Throws<InvalidDataException>(()=>lib.PreviewLocale("Example","1.0.0",translated,null));
        await lib.PrepareAsync(choice,true);
        Assert.Equal(bundled,File.ReadAllText(Path.Combine(lib.Activate(null),"Example","i18n","zh.json")));
        Assert.Equal(bundled,File.ReadAllText(Path.Combine(Locale,"zh.json")));
    }

    public void Dispose()=>Directory.Delete(root,true);
}
