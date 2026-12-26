using System.Security.Cryptography;
using System.Text.Json;
using Unified.Mods;

namespace Unified.Launcher.Shared;

internal sealed partial class FarmLibrary
{
    internal sealed record Listing(int NexusId,string? UniqueId,string Name,string TitleZh,string SummaryZh,
        string[] Aliases,string Category,string Source,string Distribution,string? SourceVersion,string? VersionSource);
    internal sealed record Requirement(string Id,string Minimum);
    internal sealed record CatalogPack(string Id,string Version,string Name,string Author,string Description,string TitleZh,
        string SummaryZh,string Category,string[] Aliases,string[] Platforms,Requirement[] Requires,string[] Conflicts,DistributionBlob File);
    internal sealed record CatalogIndex(int Schema,string Purpose,int Build,string Game,Listing[] Items,CatalogPack[] Packages);

    private string IndexPath=>Path.Combine(root,"catalog-v1.json");
    private static CatalogIndex VerifyIndex(byte[] bytes,DistributionClient client)
    {
        var index=client.Verify<CatalogIndex>(bytes);
        if (index.Schema!=1 || index.Purpose!="catalog" || index.Build<1 || index.Game!="1.6.15" ||
            index.Items is not {Length:>0 and <=1024} || index.Packages is not {Length:<=512})
            throw new InvalidDataException("目录版本不适用于当前游戏。");
        var numbers=new HashSet<int>();
        foreach(var item in index.Items)
        {
            if(item==null || item.NexusId<=0 || !numbers.Add(item.NexusId) || item.Distribution!="official-only" ||
               item.Source!="https://www.nexusmods.com/stardewvalley/mods/"+item.NexusId || item.Aliases==null)
                throw new InvalidDataException("模组资料来源不符。");
        }
        var ids=new HashSet<string>(Names);
        foreach(var p in index.Packages)
        {
            if(p==null || !Token(p.Id) || !Token(p.Version) || !ids.Add(p.Id) || Reserved.Contains(p.Id,Names) ||
               Names.Equals(p.Id,LocalLighting.Id) || p.Platforms is not {Length:>0 and <=4} ||
               p.Platforms.Any(x=>x is not ("windows" or "ios" or "android" or "macos")) ||
               p.Aliases==null || p.Conflicts==null || !p.Conflicts.All(Token) || p.Requires is not {Length:<=64} ||
               p.Requires.Any(d=>d==null || !Token(d.Id) || !Token(d.Minimum)) ||
               p.Requires.Select(d=>d.Id).Distinct(Names).Count()!=p.Requires.Length ||
               p.File==null || p.File.Size>NexusCatalog.ZipLimit)
                throw new InvalidDataException("签名模组资料不完整。");
            p.File.Validate();
        }
        return index;
    }

    private CatalogIndex? CachedIndex(DistributionClient client)
    {
        if(!File.Exists(IndexPath)) return null;
        NoLink(IndexPath);
        if(new FileInfo(IndexPath).Length>2097152) return null;
        try { return VerifyIndex(File.ReadAllBytes(IndexPath),client); }
        catch(Exception e) when(e is InvalidDataException or JsonException or CryptographicException) { return null; }
    }

    internal async Task<object> CatalogAsync(bool refresh,DistributionClient? source=null)
    {
        var client=source??DistributionClient.Default;
        CatalogIndex? cached=CachedIndex(client);
        bool offline=false;
        if(refresh || cached==null)
        {
            try
            {
                using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(18));
                var raw=await client.GetEnvelope("index.json",false,timeout.Token);
                var remote=VerifyIndex(raw,client);
                if(cached?.Build>remote.Build) throw new InvalidDataException("已保留较新的签名目录。");
                if(cached?.Build==remote.Build && JsonSerializer.Serialize(cached,LauncherPage.Json)!=JsonSerializer.Serialize(remote,LauncherPage.Json))
                    throw new InvalidDataException("同一版本的目录内容发生变化，已保留本地版本。");
                if(cached?.Build!=remote.Build)
                {
                    string temp=IndexPath+"."+NewName()+".tmp";
                    try
                    {
                        File.WriteAllBytes(temp,raw);
                        File.Move(temp,IndexPath,true);
                    }
                    finally { File.Delete(temp); }
                }
                cached=remote;
            }
            catch(Exception e) when(e is IOException or HttpRequestException or OperationCanceledException)
            { offline=true; }
        }
        if(cached==null)
        {
            using var file=typeof(FarmLibrary).Assembly.GetManifestResourceStream("Launcher.mods.zh.json")
                ?? throw new InvalidDataException("缺少本地模组资料。");
            var items=JsonSerializer.Deserialize<Listing[]>(file,LauncherPage.Json);
            return new {build=0,offline=true,items,packages=Array.Empty<CatalogPack>()};
        }
        return new {cached.Build,offline,cached.Items,packages=cached.Packages.Where(p=>p.Platforms.Contains(platform))};
    }

    private static void CheckCatalogConflicts(CatalogIndex index,HashSet<string> selected)
    {
        foreach(var entry in index.Packages.Where(p=>selected.Contains(p.Id)))
            if(entry.Conflicts.FirstOrDefault(selected.Contains) is string other)
                throw new InvalidDataException(entry.Name+" 与 "+other+" 冲突。");
    }

    internal async Task<object> InstallCatalogAsync(Selection choice,string id,string version,int build,DistributionClient? source=null)
    {
        Check(choice);
        if(choice.Kind is not ("save" or "create") || choice.Url.Length!=0)
            throw new InvalidDataException("联机整合包由服务器统一管理。");
        var client=source??DistributionClient.Default;
        var index=CachedIndex(client);
        if(index==null || index.Build!=build) throw new InvalidDataException("请刷新模组目录后重试。");
        var packs=index.Packages.ToDictionary(p=>p.Id,Names);
        if(!packs.TryGetValue(id,out var requested) || requested.Version!=version)
            throw new InvalidDataException("没有此版本的签名下载。");

        var localVersions=new Dictionary<string,string>(Names);
        void Add(string key,string value)
        {
            if(!localVersions.TryAdd(key,value)) localVersions[key]="";
        }
        foreach (var item in included?.Mods??[])
            Add(item.GetProperty("id").GetString()!,item.GetProperty("version").GetString()!);
        foreach (var dir in LibraryFolders().Take(513))
        {
            try { var b=Inspect(dir); Add(b.Id,b.Version); }
            catch(Exception e) when(e is IOException or InvalidDataException or JsonException or InvalidOperationException) { }
        }
        var selected=new HashSet<string>(choice.Enabled,Names);
        var seen=new HashSet<string>(Names);
        var resolving=new HashSet<string>(Names);
        var pendingPacks=new List<CatalogPack>();
        void Visit(string key,string minimum)
        {
            selected.Add(key);
            if(localVersions.TryGetValue(key,out var current))
            {
                if(current=="" || !Meets(current,minimum) || Names.Equals(key,id) && current!=version)
                    throw new InvalidDataException(key+" 的本地版本冲突，未覆盖本地文件。");
                return;
            }
            if(!packs.TryGetValue(key,out var pack) || !pack.Platforms.Contains(platform) || !Meets(pack.Version,minimum))
                throw new InvalidDataException("请先导入兼容的前置模组 "+key+" "+minimum);
            if(seen.Contains(key)) return;
            if(!resolving.Add(key)) throw new InvalidDataException("模组依赖形成循环。");
            foreach(var dep in pack.Requires) Visit(dep.Id,dep.Minimum);
            resolving.Remove(key);
            seen.Add(key);
            pendingPacks.Add(pack);
        }
        Visit(id,version);
        CheckCatalogConflicts(index,selected);
        if(pendingPacks.Count is 0 or >64 || pendingPacks.Sum(p=>p.File.Size)>NexusCatalog.ZipLimit)
            throw new InvalidDataException("已经安装此版本或本次下载超出限制。");

        // All dependencies share one staging directory. No import becomes visible until the final rename.
        using var stage=new DownloadStage(root);
        using var timeout=new CancellationTokenSource(TimeSpan.FromMinutes(3));
        string cache=DistributionClient.SafeFolder(Path.Combine(root,"cache"));
        var folders=new List<string>();
        long total=0;
        foreach(var pack in pendingPacks)
        {
            string archive=await client.Download(pack.File,Path.Combine(cache,"catalog"),false,null,null,timeout.Token);
            string unpacked=Path.Combine(stage.Folder,NewName());
            total+=await ModPackageBuilder.ExtractForImportAsync(archive,unpacked,timeout.Token);
            if(total>256L*1024*1024) throw new InvalidDataException("解压后文件过大。");
            string folder=Path.Combine(unpacked,pack.Id);
            if(Directory.EnumerateFileSystemEntries(unpacked).Count()!=1 || !Directory.Exists(folder) ||
               Directory.EnumerateFiles(folder,"manifest.json",SearchOption.AllDirectories).Count()!=1)
                throw new InvalidDataException("内容包的目录结构不正确。");
            Bundle candidate=Inspect(folder);
            var deps=candidate.Needs.Where(d=>d.Required).ToArray();
            if(candidate.Id!=pack.Id || candidate.Version!=pack.Version || candidate.Entry!=null ||
               deps.Length!=pack.Requires.Length || pack.Requires.Any(d=>!deps.Any(x=>Names.Equals(x.Id,d.Id) && x.Minimum==d.Minimum)))
                throw new InvalidDataException("内容包或依赖与签名目录不一致。");
            folders.Add(folder);
        }
        string group=LauncherPage.Digest(string.Join("\n",pendingPacks.Select(p=>p.File.Sha256).Order(StringComparer.Ordinal)));
        Install(stage,folders,false,group);
        return new {added=pendingPacks.Select(p=>p.Id).ToArray(),selected=requested.Id};
    }
}
