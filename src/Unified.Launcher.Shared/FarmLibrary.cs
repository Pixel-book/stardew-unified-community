using System.Text.Json;
using System.Security.Cryptography;
using Unified.Mods;

namespace Unified.Launcher.Shared;

// This code runs in the lightweight launcher before the game exists. The selected save stays read-only.
internal sealed partial class FarmLibrary
{
    internal static string? ExternalGamePath { get; set; }
    private readonly string platform, local, saves, root, statePath, pending, smapiVersion;
    private static readonly StringComparer Names = StringComparer.OrdinalIgnoreCase;
    private sealed record Farm(string Id, long Modified);
    private sealed record Bundle(string Id, string Name, string Version, string Source, string? Entry, List<Need> Needs, int? Nexus, string[] Hotkeys);
    private sealed record Need(string Id, string? Minimum, bool Required);
    private sealed record SnapshotConfig(string Key, string Folder, Selection Selection, string[] Mods, string Checksum, string? SourceDigest=null);
    private sealed record LibraryState(string Current, Dictionary<string,Selection> Profiles);
    private sealed record IncludedRoom(string Name, string Host, string Url, string Pin, string RequiredHash, string[] Enabled);
    private sealed record IncludedCatalog(JsonElement[] Mods, IncludedRoom? Room, bool PersonalTesting=false);
    private readonly IncludedCatalog? included;
    private static readonly string[] Reserved = { "Unified.GameMod", "Unified.LaunchBridge" };
    internal FarmLibrary(string platform, string modsDirectory, string savesDirectory)
    {
        this.platform = platform;
        if (platform is "ios" or "android" or "windows")
        {
            using var index = typeof(FarmLibrary).Assembly.GetManifestResourceStream("Launcher.IncludedMods.json");
            if (index != null) included = JsonSerializer.Deserialize<IncludedCatalog>(index, LauncherPage.Json)
                ?? throw new InvalidDataException("随应用提供的模组索引损坏。");
        }
        local = Path.GetFullPath(modsDirectory);
        saves = Path.GetFullPath(savesDirectory);
        smapiVersion = DetectSmapiVersion(platform,Path.GetDirectoryName(Path.TrimEndingDirectorySeparator(local))!);
        root = Path.Combine(Path.GetDirectoryName(Path.TrimEndingDirectorySeparator(local))!, "LauncherData");
        statePath = Path.Combine(root, "library.json");
        pending = Path.Combine(root, "ready.json");
        Directory.CreateDirectory(local);
        Directory.CreateDirectory(root);
        NoLink(local);
        NoLink(root);
    }

    private static void NoLink(string path)
    {
        if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
            throw new InvalidDataException("为避免改动外部文件，请移除模组目录中的快捷链接。");
    }

    private static T Read<T>(string path)
    {
        NoLink(path);
        if (new FileInfo(path).Length > 1024 * 1024) throw new InvalidDataException("配置文件过大。");
        using var stream = File.OpenRead(path);
        return JsonSerializer.Deserialize<T>(stream, LauncherPage.Json)
            ?? throw new InvalidDataException("配置文件无效。");
    }

    private static void Replace<T>(string path, T model)
    {
        var temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
        {
            JsonSerializer.Serialize(stream, model, LauncherPage.Json);
            stream.Flush(true);
        }
        File.Move(temp, path, true);
    }

    private LibraryState State()
    {
        if (!File.Exists(statePath)) return new("menu:",new());
        try
        {
            var state=Read<LibraryState>(statePath);
            if (state.Current!=null && state.Profiles!=null && state.Profiles.All(pair =>
                pair.Value is { Enabled:not null, Kind:not null, Target:not null, Url:not null, Pin:not null, RequiredHash:not null }
                && pair.Key==Key(pair.Value) && pair.Value.Enabled.All(Token))) return AdoptCreatedFarm(state);
        }
        catch (JsonException) { }
        // Preserve the original and avoid an endless crash loop if a previous write was interrupted.
        File.Move(statePath,Path.Combine(root,"library-unreadable-"+NewName()+".json"));
        return new("menu:",new());
    }
    private Farm[] Farms()
    {
        if (!Directory.Exists(saves)) return Array.Empty<Farm>();
        NoLink(saves);
        return Directory.EnumerateDirectories(saves).Where(p =>
            (File.GetAttributes(p) & FileAttributes.ReparsePoint) == 0 && Path.GetFileName(p).Length <= 160 &&
            File.Exists(Path.Combine(p, Path.GetFileName(p))) && File.Exists(Path.Combine(p,"SaveGameInfo")))
            .Select(p => new Farm(Path.GetFileName(p), new DateTimeOffset(File.GetLastWriteTimeUtc(Path.Combine(p,Path.GetFileName(p)))).ToUnixTimeMilliseconds()))
            .OrderByDescending(f => f.Modified).Take(256).ToArray();
    }

    public object Snapshot()
    {
        var list = new List<object>();
        if (included != null) list.AddRange(included.Mods.Cast<object>());
        foreach (var directory in LibraryFolders().Take(512))
        {
            try
            {
                var b = Inspect(directory);
                list.Add(new { b.Id, b.Name, b.Version, b.Nexus, b.Hotkeys, farmMap=FarmMap(b), farmTypes=MapChoices(b),
                    translatable=File.Exists(Path.Combine(directory,"i18n","default.json")), chineseLocale = ChineseLocale(directory), requires = b.Needs.Where(n => n.Required).Select(n => n.Id).ToArray(), code = b.Entry != null });
            }
            catch (Exception e) when (e is JsonException or IOException or InvalidDataException or UnauthorizedAccessException or InvalidOperationException)
            {
                list.Add(new { name = Path.GetFileName(directory), problem = "无法识别，请检查 manifest.json 及入口文件。" });
            }
        }
        var settings = State();
        var preferences=PlayerSettings();
        var bindings=settings.Profiles.Values.Where(p=>p.Kind=="lan" && RoomAddress.IsValid(p.Target))
            .ToDictionary(p=>p.Target,p=>BoundFarmer(preferences.Player,p.Target));
        return new { platform, preferences, bindings, panel=ReadPanel(), lighting=LocalLighting.Read(root), updates=ClientUpdates.Active?.Command("status"), saves = Farms(), mods = list, personalTesting=included?.PersonalTesting==true, room = included?.Room, settings.Current, settings.Profiles };
    }

    internal LocalLighting.State ChangeLighting(LightingOptions options) => LocalLighting.Save(root,options);

    private static bool Token(string? s) => s is {Length: >0 and <=128} && char.IsAsciiLetterOrDigit(s[0])
        && s.All(c=>char.IsAsciiLetterOrDigit(c) || c is '.' or '_' or '-');

    private void Check(Selection item)
    {
        if (item.Target == null || item.Enabled == null || item.Enabled.Length > 512 || !item.Enabled.All(Token) ||
            item.Url == null || item.Pin == null || item.RequiredHash == null)
            throw new InvalidDataException("启动参数不完整。");
        if (item.Hotkeys!=null) NormalizeKeys(item.Hotkeys,true);
        if (item.Locales is { } locales)
        {
            if (locales.Count>512 || !locales.Keys.All(Token)) throw new InvalidDataException("汉化记录无效，请重新预览。");
            foreach (string digest in locales.Values) _=LocalePath(digest);
        }
        switch (item.Kind)
        {
            case "menu" when item.Target.Length == 0: break;
            case "create" when item.Target.Length==0 && (item.MapPack==null || Token(item.MapPack)): break;
            case "save" when Farms().Any(f=> f.Id == item.Target): break;
            case "lan" when RoomAddress.IsValid(item.Target): break;
            default: throw new InvalidDataException("请重新选择现有存档，或输入正确的局域网地址。");
        }
        if (item.Url.Length == 0 && item.Pin.Length == 0 && item.RequiredHash.Length == 0) return;
        if (item.Url.Length > 1800 || !Uri.TryCreate(item.Url, UriKind.Absolute, out var url) ||
            !(url.Scheme == "https" || url.IsLoopback && url.Scheme == "http") || url.UserInfo.Length != 0 ||
            !url.AbsolutePath.EndsWith('/') || url.Query.Length != 0 || url.Fragment.Length != 0 ||
            item.Pin.Length != 64 || !item.Pin.All(Uri.IsHexDigit) ||
            item.RequiredHash.Length != 0 && (item.RequiredHash.Length != 64 || !item.RequiredHash.All(Uri.IsHexDigit)))
            throw new InvalidDataException("请填写以 / 结尾的 HTTPS 地址及 64 位签名公钥指纹。清单摘要可留空。");
    }

    // Discovery only. SMAPI selects the active language; the launcher never edits a mod or its hashes.
    private static string ChineseLocale(string dir)
    {
        var localeDir = Path.Combine(dir, "i18n");
        var path = Path.Combine(localeDir, "zh.json");
        try
        {
            if (!Directory.Exists(localeDir)) return "missing";
            NoLink(localeDir);
            if (!File.Exists(path)) return "missing";
            NoLink(path);
            if (new FileInfo(path).Length > 1048576) return "unverified";
            using var doc = JsonDocument.Parse(File.ReadAllText(path), new()
            { AllowTrailingCommas=true, CommentHandling=JsonCommentHandling.Skip, MaxDepth=16 });
            return doc.RootElement.ValueKind==JsonValueKind.Object &&
                doc.RootElement.EnumerateObject().Any() &&
                doc.RootElement.EnumerateObject().All(x => x.Value.ValueKind==JsonValueKind.String)
                ? "present" : "unverified";
        }
        catch (Exception e) when (e is JsonException or IOException or InvalidDataException or UnauthorizedAccessException)
        {
            return "unverified";
        }
    }

    internal static string DetectSmapiVersion(string platform,string runtimeDirectory)
    {
        // Inspect the native host's reference without loading the game or SMAPI in the launcher.
        if (platform=="ios" && typeof(FarmLibrary).Assembly.GetReferencedAssemblies()
                .FirstOrDefault(name=>name.Name=="StardewModdingAPI")?.Version is {Major:4, Minor:5, Build:2, Revision:0})
            return "4.5.2";
        if (platform is not ("windows" or "macos")) return "4.5.1";
        var path = Path.Combine(ExternalGamePath??Path.Combine(runtimeDirectory,"Game"),"StardewModdingAPI.dll");
        // Preserve detached launcher tooling and previews with no installed runtime.
        if (!File.Exists(path)) return "4.5.1";
        NoLink(Path.GetDirectoryName(path)!);
        NoLink(path);
        var assembly = System.Reflection.AssemblyName.GetAssemblyName(path);
        if (assembly.Name!="StardewModdingAPI" || assembly.Version is not {Major:4, Minor:5, Revision:0} v ||
            v.Build is not (1 or 2))
            throw new InvalidDataException("无法识别当前桌面预览版的 SMAPI；请检查安装内容。");
        return v.ToString(3);
    }

    private Bundle Inspect(string dir) => Inspect(dir, smapiVersion);

    private static Bundle Inspect(string dir, string smapiVersion)
    {
        NoLink(dir);
        string path = Path.Combine(dir, "manifest.json");
        NoLink(path);
        if (new FileInfo(path).Length > 131072) throw new InvalidDataException("模组清单过大。");
        using var doc = JsonDocument.Parse(File.ReadAllText(path), new() { AllowTrailingCommas=true, CommentHandling=JsonCommentHandling.Skip, MaxDepth=32 });
        static JsonElement Value(JsonElement node, string key) => node.EnumerateObject().SingleOrDefault(x => Names.Equals(x.Name,key)).Value;
        static string? Text(JsonElement node, string key) => Value(node,key) is {ValueKind:JsonValueKind.String} item ? item.GetString() : null;
        var obj = doc.RootElement;
        string id=Text(obj,"UniqueID") ?? "", version=Text(obj,"Version") ?? "", label=Text(obj,"Name") ?? id;
        if (!Token(id) || version.Length is <1 or >128 || Reserved.Contains(id,Names))
            throw new InvalidDataException("模组标识不合法或与内置组件冲突。");
        ManifestValidation.ValidateIdentifier(id);
        var api = Text(obj,"MinimumApiVersion");
        if (!Meets(smapiVersion,api))
            throw new InvalidDataException(label+" 需要 SMAPI "+api+"，当前版本为 "+smapiVersion+"。");
        var needs = new List<Need>();
        var deps=Value(obj,"Dependencies");
        if (deps.ValueKind==JsonValueKind.Array)
            foreach (var dep in deps.EnumerateArray())
                needs.Add(new(Text(dep,"UniqueID") ?? "", Text(dep,"MinimumVersion"), Value(dep,"IsRequired").ValueKind!=JsonValueKind.False));
        else if (deps.ValueKind is not (JsonValueKind.Undefined or JsonValueKind.Null)) throw new InvalidDataException(label+" 的前置列表格式无效。");
        var pack = Value(obj,"ContentPackFor");
        var entry = Text(obj,"EntryDll");
        if (entry != null && pack.ValueKind==JsonValueKind.Object)
            throw new InvalidDataException(label+" 不能同时声明代码入口和内容包目标。");
        if (entry != null)
        {
            if (!entry.EndsWith(".dll",StringComparison.OrdinalIgnoreCase) || entry.IndexOfAny(new[]{'/', '\\', ':'})>=0 ||
                !File.Exists(Path.Combine(dir,entry))) throw new InvalidDataException(label+" 缺少入口 DLL。");
            NoLink(Path.Combine(dir,entry));
        }
        else if (pack.ValueKind==JsonValueKind.Object) needs.Add(new(Text(pack,"UniqueID") ?? "",Text(pack,"MinimumVersion"),true));
        else throw new InvalidDataException(label+" 缺少入口或内容包目标。");
        if (needs.Any(d => !Token(d.Id))) throw new InvalidDataException(label+" 的前置标识无效。");
        return new(id,label,version,dir,entry,needs,NexusNumber(obj),DeclaredKeys(id,obj));
    }

    private static bool Meets(string version, string? minimum)
    {
        if (string.IsNullOrEmpty(minimum) || version==minimum) return true;
        static Version? Core(string value)
        {
            if (!Version.TryParse(value.Split('-', '+')[0],out var v)) return null;
            return new Version(v.Major,v.Minor,Math.Max(0,v.Build),Math.Max(0,v.Revision));
        }
        var v=Core(version);
        var m=Core(minimum);
        if (v==null || m==null) return false;
        if (v!=m) return v>m;
        var left=version.Split('+')[0];
        var right=minimum.Split('+')[0];
        // Only accept a prerelease at the same core when the exact prerelease was requested.
        return !left.Contains('-') || left==right;
    }

    private static string Key(Selection selection) => selection.Kind + ":" + selection.Target;
    private static string NewName() => Guid.NewGuid().ToString("N");
    private static string HashTree(string directory)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        void Walk(string path)
        {
            NoLink(path);
            foreach (var entry in Directory.GetFileSystemEntries(path).Order(StringComparer.Ordinal))
            {
                NoLink(entry);
                if (Directory.Exists(entry)) { Walk(entry); continue; }
                hash.AppendData(System.Text.Encoding.UTF8.GetBytes(Path.GetRelativePath(directory,entry).Replace('\\','/') + "\0"));
                using var stream=File.OpenRead(entry);
                hash.AppendData(SHA256.HashData(stream));
            }
        }
        Walk(directory);
        return Convert.ToHexString(hash.GetHashAndReset());
    }

    private static void Copy(string from,string into,int depth=0)
    {
        if (depth>40) throw new InvalidDataException("模组目录层次过深。");
        NoLink(from);
        Directory.CreateDirectory(into);
        foreach (string file in Directory.EnumerateFileSystemEntries(from))
        {
            NoLink(file);
            string to=Path.Combine(into,Path.GetFileName(file));
            if (Directory.Exists(file)) Copy(file,to,depth+1);
            else File.Copy(file,to,false);
        }
    }

    // Downloads are disposable. Only signed, content-addressed archives survive between launches.
    private sealed class DownloadStage : IDisposable
    {
        public readonly string Folder;
        public DownloadStage(string root)
        {
            var parent = Directory.CreateDirectory(Path.Combine(root,"downloads")).FullName;
            NoLink(parent);
            Folder = Path.Combine(parent,NewName());
            if (Directory.Exists(Folder)) throw new IOException("下载暂存目录已经存在。");
            Directory.CreateDirectory(Folder);
            NoLink(Folder);
        }
        public void Dispose()
        {
            try
            {
                if (!Directory.Exists(Folder)) return;
                NoLink(Folder);
                Directory.Delete(Folder,recursive:true);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException) { }
        }
    }

    // Only remember activated copies. Never promote files from unverified staging, or
    // change a server package, the mod library, or the user's save to retain preferences.
    private string ConfigPointer(string key,string id)
        => Path.Combine(root,"settings-"+Convert.ToHexString(SHA256.HashData(
            System.Text.Encoding.UTF8.GetBytes(key+"\0"+id)))+".json");

    private void RestoreConfig(string key,Bundle mod,string destination)
    {
        try
        {
            string pointer=ConfigPointer(key,mod.Id);
            if (!File.Exists(pointer)) return;
            var id=Read<string>(pointer);
            if (!Guid.TryParseExact(id,"N",out _)) return;
            string folder=Path.Combine(root,"sessions",id);
            NoLink(folder);
            var prior=Read<SnapshotConfig>(Path.Combine(folder,"launch.json"));
            if (prior.Folder!=id || prior.Selection?.Required==null || Scope(prior.Selection)!=key ||
                prior.Selection.Required.Contains(mod.Id,Names) || prior.Mods?.Contains(mod.Id,Names)!=true) return;
            var mods=Path.Combine(folder,"Mods");
            NoLink(mods);
            var previous=Inspect(Path.Combine(mods,mod.Id));
            if (previous.Id!=mod.Id || previous.Version!=mod.Version || previous.Entry!=mod.Entry) return;
            var path=Path.Combine(previous.Source,"config.json");
            if (!File.Exists(path)) return;
            var config=Read<JsonElement>(path);
            if (config.ValueKind==JsonValueKind.Object)
                Replace(Path.Combine(destination,"config.json"),config);
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or JsonException or InvalidOperationException)
        { /* Optional, missing or broken preferences leave the clean package defaults intact. */ }
    }

    internal async Task<object> PrepareAsync(Selection choice, bool launch)
    {
        var room = included?.Room;
        PanelSession? hostSession=null;
        PanelFarm? hosted=null;
        if (choice.Kind=="lan")
        {
            // A room is authoritative for the pack. Never inherit a local farm's mods or key overrides.
            if (choice.PanelFarm!=null)
            {
                var requestedFeed=choice;
                (hostSession,hosted)=await CheckHosted(choice);
                choice=choice with {Enabled=[],Url="",Pin="",RequiredHash=""};
                if (hosted.Pack is { } feed)
                {
                    if (feed.Pin is not {Length:64} || feed.RequiredHash is not {Length:64} ||
                        feed.Url?.StartsWith("https://",StringComparison.Ordinal)!=true)
                        throw new InvalidDataException("服务器未提供完整的模组签名信息。");
                    if (requestedFeed.Url!=feed.Url || requestedFeed.Pin!=feed.Pin || requestedFeed.RequiredHash!=feed.RequiredHash)
                        throw new InvalidDataException("服务器模组已变更，请刷新后核对指纹。");
                    choice=choice with {Url=feed.Url, Pin=feed.Pin, RequiredHash=feed.RequiredHash};
                }
                else if (!string.IsNullOrEmpty(hosted.Harvest))
                    throw new InvalidDataException("请管理员配置已签名的服务器模组包。");
            }
            else if (room!=null && string.Equals(choice.Target,room.Host,StringComparison.OrdinalIgnoreCase))
                choice=choice with {Target=room.Host,Url=room.Url,Pin=room.Pin,RequiredHash=room.RequiredHash,Enabled=room.Enabled};
            else choice=choice with {Enabled=[]};
            choice=choice with {Hotkeys=null,MapPack=null,FarmType=null,Locales=null};
        }
        Check(choice);
        var state=State();
        state.Profiles.TryGetValue(Key(choice),out var previous);
        choice=choice with { Instance=previous?.Instance };
        if (choice.Kind=="create")
        {
            choice=choice with {Instance=previous?.Instance??NewName(), FarmType=choice.FarmType??"Standard"};
            if (choice.MapPack!=null) choice=choice with { Enabled=choice.Enabled.Append(choice.MapPack).Distinct(Names).ToArray() };
        }
        else if (choice.Kind=="save")
        {
            choice=choice with {MapPack=previous?.MapPack,FarmType=previous?.FarmType};
            if (choice.MapPack is string requiredMap && !choice.Enabled.Contains(requiredMap,Names))
                choice=choice with {Enabled=[..choice.Enabled,requiredMap]};
        }
        var bundles = new Dictionary<string,Bundle>(Names);
        var duplicate = new HashSet<string>(Names);
        foreach (string directory in LibraryFolders().Take(512))
        {
            try
            {
                var b=Inspect(directory);
                if (!bundles.TryAdd(b.Id,b)) duplicate.Add(b.Id);
            }
            catch (Exception e) when (e is JsonException or IOException or InvalidDataException or UnauthorizedAccessException or InvalidOperationException)
            { /* Bad local items are visible in Snapshot, never silently selected. */ }
        }
        var resolved = new List<Bundle>();
        var ready = new HashSet<string>(Names);
        var active = new HashSet<string>(Names);
        var mandatory = new List<string>();
        var preinstalled = new HashSet<string>(Names);
        var packaged = new HashSet<string>(Names);
        // Only code from the signed application can join this set. The archive
        // is opened fresh for each selection. A local directory never substitutes for it.
        using var includedStage = included != null && (choice.Enabled.Length != 0 || choice.Url.Length != 0)
            ? new DownloadStage(root) : null;
        if (includedStage != null)
        {
            using var archive = typeof(FarmLibrary).Assembly.GetManifestResourceStream("Launcher.IncludedMods.zip")
                ?? throw new InvalidDataException("随应用提供的模组文件缺失。");
            System.IO.Compression.ZipFile.ExtractToDirectory(archive, includedStage.Folder);
            foreach (var directory in Directory.EnumerateDirectories(includedStage.Folder))
            {
                var b = Inspect(directory);
                if (!bundles.TryAdd(b.Id, b)) duplicate.Add(b.Id);
                packaged.Add(b.Id);
            }
        }
        if (platform=="ios" && Directory.Exists(Path.Combine(root,"..","Mods")))
        {
            var builtIns=Path.GetFullPath(Path.Combine(root,"..","Mods"));
            NoLink(builtIns);
            foreach (var dir in Directory.EnumerateDirectories(builtIns).Take(512))
            {
                if (!File.Exists(Path.Combine(dir,"manifest.json"))) continue;
                string name=Path.GetFileName(dir);
                if (Reserved.Contains(name,Names)) continue;
                var installed=Inspect(dir);
                if (!bundles.TryAdd(installed.Id,installed)) duplicate.Add(installed.Id);
                preinstalled.Add(installed.Id);
            }
        }
        using var stage=choice.Url.Length==0 ? null : new DownloadStage(root);
        if (stage != null)
        {
            var uri = new Uri(choice.Url);
            using var client = hostSession!=null && PanelPackTransport.Accepts(hostSession.Http.BaseAddress!,uri)
                ? new ModSyncClient(new PanelPackTransport(hostSession.Http,uri))
                : new ModSyncClient(direct: room != null && choice.Url == room.Url);
            var sync = await client.SyncAsync(uri, stage.Folder,
                platform, choice.Pin, new ModSyncOptions { AllowHttpLoopback = uri.IsLoopback,
                    ExpectedManifestSha256 = choice.RequiredHash.Length==0 ? null : choice.RequiredHash,
                    PackageCacheDirectory = Path.Combine(root,"archives") });
            var signed = ManifestValidation.Parse(File.ReadAllBytes(Path.Combine(Directory.GetParent(sync.ModsDirectory)!.FullName,"manifest.json")));
            if (signed.Mods.Count==0) throw new InvalidDataException("签名整合包为空，未应用。");
            foreach (var file in signed.Mods)
            {
                if (Names.Equals(file.Id,LocalLighting.Id)) throw new InvalidDataException(LocalLighting.SignedConflict);
                if (preinstalled.Contains(file.Id) || packaged.Contains(file.Id)) throw new InvalidDataException("不能用下载包覆盖内置模组。");
                if (Reserved.Contains(file.Id, Names))
                    throw new InvalidDataException("此地址是包含游戏核心的专用服发布。请在游戏中用专用服连接文件加入。");
                var b=Inspect(Path.Combine(sync.ModsDirectory,file.Id));
                if (b.Id!=file.Id || b.Version!=file.Version)
                    throw new InvalidDataException("模组清单与签名不一致。");
                bundles[b.Id]=b;
                duplicate.Remove(b.Id);
                mandatory.Add(b.Id);
            }
        }
        void Add(string id)
        {
            if (ready.Contains(id)) return;
            if (!active.Add(id)) throw new InvalidDataException("模组之间存在循环依赖：" + id);
            if (duplicate.Contains(id)) throw new InvalidDataException("模组存在多个版本，请保留一个：" + id);
            if (!bundles.TryGetValue(id,out var b)) throw new InvalidDataException("缺少前置或模组：" + id);
            foreach (var dep in b.Needs.Where(n=>n.Required))
            {
                Add(dep.Id);
                if (!Meets(bundles[dep.Id].Version,dep.Minimum)) throw new InvalidDataException(id+" 需要 "+dep.Id+" "+dep.Minimum+" 或更高版本。");
                if (mandatory.Contains(id,Names) && !mandatory.Contains(dep.Id,Names) && !preinstalled.Contains(dep.Id) && !packaged.Contains(dep.Id))
                    throw new InvalidDataException("服务器提供的包缺少签名的前置：" + dep.Id);
            }
            if (platform=="ios" && !preinstalled.Contains(id) && !packaged.Contains(id) && (b.Entry!=null ||
                Directory.EnumerateFiles(b.Source,"*",new EnumerationOptions { RecurseSubdirectories=true,
                    AttributesToSkip=FileAttributes.ReparsePoint, IgnoreInaccessible=false })
                .Any(f=>f.EndsWith(".dll",StringComparison.OrdinalIgnoreCase))))
                throw new InvalidDataException("iOS 预览版只接收数据内容包，代码模组需随应用构建。");
            active.Remove(id); ready.Add(id); resolved.Add(b);
        }
        if (choice.Kind=="create")
        {
            if (choice.Enabled.Any(id=>!Names.Equals(id,choice.MapPack) &&
                    bundles.TryGetValue(id,out var extra) && FarmMap(extra)))
                throw new InvalidDataException("请在新建农场中选择一张地图。");
            if (choice.MapPack is string map)
            {
                if (!bundles.TryGetValue(map,out var selected) || !FarmMap(selected)) throw new InvalidDataException("所选地图包不可用。");
                var options=MapChoices(selected);
                if (options.Length==0 ? choice.FarmType!="Custom" : !options.Contains(choice.FarmType))
                    throw new InvalidDataException("地图包已变化，请重新选择。");
            }
            else if (!NativeFarms.Contains(choice.FarmType)) throw new InvalidDataException("未知的农场类型。");
        }
        foreach(var id in mandatory.Concat(choice.Enabled)) Add(id);
        if(choice.Kind is "save" or "create" && choice.Url.Length==0 && ready.Count>1 &&
           CachedIndex(DistributionClient.Default) is {} catalog)
            CheckCatalogConflicts(catalog,ready);
        foreach(var b in resolved)
            foreach(var n in b.Needs.Where(n=>!n.Required && ready.Contains(n.Id)))
                if (!Meets(bundles[n.Id].Version,n.Minimum)) throw new InvalidDataException("可选前置版本过低：" + n.Id);
        string key=Key(choice);
        string[] ids=resolved.Select(b=>b.Id).ToArray();
        var keys = choice.Hotkeys==null ? NormalizeKeys(resolved.SelectMany(b=>b.Hotkeys),false) : NormalizeKeys(choice.Hotkeys,true);
        if(hosted!=null && launch) await GrantHosted(hostSession!,hosted,bundles);
        choice = choice with {Resolved=ids,Required=mandatory.ToArray(),ResolvedKeys=keys};
        state.Profiles[key]=choice;
        if (JsonSerializer.SerializeToUtf8Bytes(state,LauncherPage.Json).Length > 1024 * 1024 - 1024)
            throw new InvalidDataException("配置库已达到容量上限。请先备份或整理本地配置。");
        string? sourceDigest = null;
        if (launch && platform=="ios")
        {
            // SMAPI stays alive under UIKit. Reuse only the exact code and configuration already loaded.
            sourceDigest=LauncherPage.Digest(JsonSerializer.Serialize(new {
                scope=ids.Length==0 ? "" : Scope(choice), keys, choice.RequiredHash, choice.Pin,
                lighting=LocalLighting.Read(root).Options.Effective(),
                mods=resolved.Select(b=>new { b.Id, b.Version, overlay=choice.Locales?.GetValueOrDefault(b.Id), hash=HashTree(b.Source) })
            },LauncherPage.Json));
            if (AppDomain.CurrentDomain.GetData("Unified.ActiveProfile") is string running)
            {
                if (sourceDigest!=running)
                    throw new InvalidDataException("这套模组或快捷键与当前游戏不同。请彻底关闭并重新打开应用，再选择农场。");
                Replace(statePath,state with {Current=key});
                SetLaunchEnvironment(choice,ids,LocalLighting.Read(root).Options.Mode!="off");
                return new { enabled=ids, required=mandatory, hotkeys=keys, added=ids.Except(choice.Enabled,Names).ToArray(), launching=true };
            }
        }
        if (launch)
        {
            var name=NewName();
            var folder=Path.Combine(root,"sessions",name);
            NoLink(Directory.CreateDirectory(Path.Combine(root,"sessions")).FullName);
            Directory.CreateDirectory(folder);
            string mods=Path.Combine(folder,"Mods");
            Directory.CreateDirectory(mods);
            foreach (var b in resolved.Where(b=>!preinstalled.Contains(b.Id)))
            {
                string destination=Path.Combine(mods,b.Id);
                Copy(b.Source,destination);
                if (!mandatory.Contains(b.Id,Names) && !packaged.Contains(b.Id)) ApplyLocale(b,destination,choice.Locales?.GetValueOrDefault(b.Id));
                if (!mandatory.Contains(b.Id,Names))
                {
                    RestoreConfig(Scope(choice),b,destination);
                    // The desktop minimap defaults to (12,12), underneath the mobile inventory.
                    string config=Path.Combine(destination,"config.json");
                    if (platform is "android" or "ios" && packaged.Contains(b.Id) && Names.Equals(b.Id,"Bouhm.NPCMapLocations") && !File.Exists(config))
                        Replace(config,new Dictionary<string,int> { ["MinimapX"]=344, ["MinimapY"]=28 });
                }
            }
            Replace(pending,new SnapshotConfig(key,name,choice,ids,HashTree(mods),sourceDigest));
        }
        Replace(statePath,state with {Current=key});
        return new { enabled=ids, required=mandatory, hotkeys=keys, added=ids.Except(choice.Enabled,Names).ToArray(), launching=launch, profile=choice };
    }

    internal string Activate(string? builtIns)
    {
        foreach (var name in new[] { "UNIFIED_LAUNCH_SAVE","UNIFIED_LAUNCH_LAN","UNIFIED_LAUNCH_REQUIRE","UNIFIED_MOBILE_KEYS","UNIFIED_LAUNCH_FARM_TYPE","UNIFIED_LAUNCH_INSTANCE","UNIFIED_PLAYER_PROFILE" })
            Environment.SetEnvironmentVariable(name,null);
        if (!File.Exists(pending)) return builtIns ?? throw new InvalidDataException("请先在启动器确认配置。");
        var launch=Read<SnapshotConfig>(pending);
        Check(launch.Selection);
        if (launch.Key!=Key(launch.Selection) || !Guid.TryParseExact(launch.Folder,"N",out _))
            throw new InvalidDataException("启动配置已变化，请重新选择。");
        NoLink(Path.Combine(root,"sessions"));
        string folder=Path.Combine(root,"sessions",launch.Folder);
        NoLink(folder);
        var mods=Path.Combine(folder,"Mods");
        if (HashTree(mods)!=launch.Checksum) throw new InvalidDataException("模组准备后发生变化，请重新校验。");
        if (builtIns!=null)
        {
            // Older Android builds may have left optional DLLs in Mods. Never use that directory
            // as a live profile, even when the selected farm has no mods.
            NoLink(builtIns);
            foreach (string item in Directory.EnumerateDirectories(builtIns))
            {
                string name=Path.GetFileName(item);
                if (!Reserved.Contains(name,Names))
                {
                    if (platform!="ios" || !File.Exists(Path.Combine(item,"manifest.json"))) continue;
                    var source=Inspect(item);
                    if (!launch.Mods.Contains(source.Id,Names)) continue;
                    name=source.Id;
                }
                var destination=Path.Combine(mods,name);
                if (Directory.Exists(destination)) throw new InvalidDataException("个人模组与内置组件重名。");
                Copy(item,destination);
            }
        }
        bool lighting=builtIns!=null && LocalLighting.Mount(root,mods,launch.Mods);
        SetLaunchEnvironment(launch.Selection,launch.Mods,lighting);
        if (platform=="ios" && AppDomain.CurrentDomain.GetData("Unified.ShowLauncher") is Action)
            AppDomain.CurrentDomain.SetData("Unified.ActiveProfile",launch.SourceDigest);
        if (builtIns!=null && platform is ("windows" or "macos"))
            Replace(pending,launch with {Checksum=HashTree(mods)});
        File.Move(pending,Path.Combine(folder,"launch.json"));
        if (platform is "android" or "ios" or "windows" or "macos")
            foreach (string id in launch.Mods.Except(launch.Selection.Required??[],Names))
                if (Token(id) && Directory.Exists(Path.Combine(mods,id)))
                    Replace(ConfigPointer(Scope(launch.Selection),id),launch.Folder);
        return mods;
    }

    private void SetLaunchEnvironment(Selection selection,string[] mods,bool lighting=false)
    {
        var keys=NormalizeKeys(selection.ResolvedKeys??[],true);
        if (lighting && (platform is "android" or "ios") && selection.Hotkeys==null)
            keys=NormalizeKeys(keys.Concat(new[]{"F7","F6"}),false);
        Environment.SetEnvironmentVariable("UNIFIED_LAUNCHER_DATA",root);
        Environment.SetEnvironmentVariable("UNIFIED_LAUNCH_MODE",selection.Kind is "lan" or "create" ?selection.Kind:"save");
        var prefs=PlayerSettings();
        Environment.SetEnvironmentVariable("UNIFIED_LANGUAGE",prefs.Language);
        Environment.SetEnvironmentVariable("UNIFIED_LAUNCH_FARM_TYPE",selection.Kind=="create"?selection.FarmType:null);
        Environment.SetEnvironmentVariable("UNIFIED_LAUNCH_INSTANCE",selection.Instance);
        Environment.SetEnvironmentVariable("UNIFIED_PLAYER_PROFILE",prefs.Player);
        Environment.SetEnvironmentVariable("UNIFIED_MOBILE_KEYS",string.Join(",",keys));
        Environment.SetEnvironmentVariable("UNIFIED_LAUNCH_REQUIRE",string.Join(",",mods));
        Environment.SetEnvironmentVariable("UNIFIED_LAUNCH_SAVE",selection.Kind=="save"?selection.Target:null);
        Environment.SetEnvironmentVariable("UNIFIED_LAUNCH_LAN",selection.Kind=="lan"?selection.Target:null);
    }

    // Keep changed sessions and every profile's live config pointer. Only reclaim unmodified
    // staging copies with our own launch receipt and no other files after the game has exited.
    internal void PruneVerifiedSessions()
    {
        var parent=Path.Combine(root,"sessions");
        try
        {
            if(!Directory.Exists(parent)) return;
            NoLink(parent);
            var keep=new HashSet<string>(Names);
            foreach(var file in Directory.EnumerateFiles(root,"settings-*.json")) keep.Add(Read<string>(file));
            if(File.Exists(pending)) keep.Add(Read<SnapshotConfig>(pending).Folder);
            foreach(var dir in new DirectoryInfo(parent).GetDirectories()
                .Where(x=>Guid.TryParseExact(x.Name,"N",out _) && x.LinkTarget==null)
                .OrderByDescending(x=>x.LastWriteTimeUtc).Skip(2).Where(x=>!keep.Contains(x.Name)).Take(16))
            {
                if(!File.Exists(Path.Combine(dir.FullName,"launch.json")) ||
                    dir.EnumerateFileSystemInfos().Any(x=>x.LinkTarget!=null || x.Name is not ("launch.json" or "smapi-ready" or "Mods")))continue;
                var mods=Path.Combine(dir.FullName,"Mods");
                if(!Directory.Exists(mods))continue;
                ReleaseDesktop(mods);
                if(Directory.Exists(mods) || !Directory.Exists(dir.FullName))continue;
                var receipt=Path.Combine(dir.FullName,"smapi-ready");
                if(File.Exists(receipt) && Guid.TryParseExact(File.ReadAllText(receipt),"N",out _)) File.Delete(receipt);
                if(!Directory.EnumerateFileSystemEntries(dir.FullName).Any())Directory.Delete(dir.FullName);
            }
        }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or JsonException or InvalidDataException) { }
    }

    internal void ReleaseDesktop(string mods)
    {
        // The desktop supervisor copies the input into its own SMAPI session. Drop only our
        // unchanged staging copy; personal mods, game-generated settings and saves are separate.
        string folder=Path.GetDirectoryName(Path.GetFullPath(mods))!;
        var id=Path.GetFileName(folder);
        if (!Guid.TryParseExact(id,"N",out _) || folder!=Path.Combine(root,"sessions",id)
            || mods!=Path.Combine(folder,"Mods")) return;
        NoLink(Path.Combine(root,"sessions"));
        NoLink(folder);
        var receipt=Path.Combine(folder,"launch.json");
        var session=Read<SnapshotConfig>(receipt);
        if (session.Folder!=id || session.Checksum!=HashTree(mods)) return;
        Directory.Delete(mods,true);
        File.Delete(receipt);
        if (!Directory.EnumerateFileSystemEntries(folder).Any()) Directory.Delete(folder);
    }
}
