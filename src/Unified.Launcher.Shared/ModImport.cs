using System.Security.Cryptography;
using System.Text.Json;
using Unified.Mods;

namespace Unified.Launcher.Shared;

internal sealed partial class FarmLibrary
{
    internal sealed record Chunk(string? Ticket,long Offset,long Size,string Data,bool TrustCode=false);
    private string Imports => Path.Combine(root,"imports");

    private IEnumerable<string> LibraryFolders()
    {
        foreach (var dir in Directory.EnumerateDirectories(local)) yield return dir;
        if (!Directory.Exists(Imports)) yield break;
        NoLink(Imports);
        foreach (var collection in Directory.EnumerateDirectories(Imports))
        {
            NoLink(collection);
            foreach (var dir in Directory.EnumerateDirectories(collection)) yield return dir;
        }
    }

    private static int? NexusNumber(JsonElement obj)
    {
        if (obj.ValueKind != JsonValueKind.Object) return null;
        var keys = obj.EnumerateObject().FirstOrDefault(p=>Names.Equals(p.Name,"UpdateKeys")).Value;
        if (keys.ValueKind == JsonValueKind.Array)
            foreach (var k in keys.EnumerateArray())
                if (k.ValueKind == JsonValueKind.String && k.GetString() is {} s && s.StartsWith("Nexus:",StringComparison.OrdinalIgnoreCase)
                    && int.TryParse(s[6..].Split('@')[0],out int id) && id>0) return id;
        return null;
    }

    // One temporary file per picker, strictly sequential. No file or URL supplied by the UI is opened.
    internal async Task<object> ImportChunkAsync(Chunk part)
    {
        if (part.Size is < 1 or > NexusCatalog.ZipLimit || part.Offset<0 || part.Offset>=part.Size ||
            part.Data is not {Length: >0 and <= 196608}) throw new InvalidDataException("请选择 128 MB 以内的 ZIP。");
        string folder=Directory.CreateDirectory(Path.Combine(root,"incoming")).FullName;
        NoLink(folder);
        bool start=string.IsNullOrEmpty(part.Ticket);
        if (start && part.Offset!=0 || !start && !Guid.TryParseExact(part.Ticket,"N",out _))
            throw new InvalidDataException("上传编号无效，请重新选择文件。");
        if (start)
        {
            foreach (string old in Directory.EnumerateFiles(folder,"*.partial"))
            {
                NoLink(old);
                if (Guid.TryParseExact(Path.GetFileNameWithoutExtension(old),"N",out _)) File.Delete(old);
            }
        }
        string ticket=start ? NewName() : part.Ticket!;
        string path=Path.Combine(folder,ticket+".partial");
        if (!start) NoLink(path);
        try
        {
            long length;
            using (var stream=new FileStream(path,start ? FileMode.CreateNew : FileMode.Open,FileAccess.Write,FileShare.None))
            {
                byte[] chunk=Convert.FromBase64String(part.Data);
                if (chunk.Length==0 || stream.Length!=part.Offset || stream.Length+chunk.Length>part.Size)
                    throw new InvalidDataException("ZIP 分段不连续，请重新选择文件。");
                stream.Position=stream.Length;
                await stream.WriteAsync(chunk);
                length=stream.Position;
            }
            if (length<part.Size) return new { ticket, offset=length };
            return await ImportZipAsync(path,part.TrustCode);
        }
        catch
        {
            File.Delete(path);
            throw;
        }
        finally
        {
            if (File.Exists(path) && new FileInfo(path).Length==part.Size) File.Delete(path);
        }
    }

    internal object CancelImport(string? ticket)
    {
        if (Guid.TryParseExact(ticket,"N",out _))
        {
            string folder=Path.Combine(root,"incoming");
            if (Directory.Exists(folder))
            {
                NoLink(folder);
                File.Delete(Path.Combine(folder,ticket+".partial"));
            }
        }
        return new { cancelled=true };
    }

    internal async Task<object> DownloadNexusAsync(int number,int file,string? auth,bool trustCode)
    {
        if (included?.PersonalTesting!=true) throw new InvalidDataException("此版本未开放个人 API 下载。");
        using var stage=new DownloadStage(root);
        var zip=Path.Combine(stage.Folder,"mod.zip");
        await NexusCatalog.DownloadAsync(number,file,auth,zip);
        return await ImportZipAsync(zip,trustCode);
    }

    internal async Task<object> DownloadRoomAsync()
    {
        var room=included?.Room ?? throw new InvalidDataException("当前版本没有内置服务器。");
        using var stage = new DownloadStage(root);
        using var client = new ModSyncClient(direct:true);
        var sync = await client.SyncAsync(new Uri(room.Url),stage.Folder,platform,room.Pin,
            new ModSyncOptions { ExpectedManifestSha256=room.RequiredHash,PackageCacheDirectory=Path.Combine(root,"archives") });
        var signed=ManifestValidation.Parse(File.ReadAllBytes(Path.Combine(Directory.GetParent(sync.ModsDirectory)!.FullName,"manifest.json")));
        var dirs = new List<string>();
        foreach (var item in signed.Mods)
        {
            var path=Path.Combine(sync.ModsDirectory,item.Id);
            var bundle=Inspect(path);
            if (item.Id!=bundle.Id || item.Version!=bundle.Version) throw new InvalidDataException("下载内容与服务器清单不一致。");
            dirs.Add(path);
        }
        return Install(stage,dirs,false,room.RequiredHash);
    }

    internal async Task<object> ImportZipAsync(string path,bool trustCode)
    {
        NoLink(path);
        if (new FileInfo(path).Length is <1 or > NexusCatalog.ZipLimit) throw new InvalidDataException("请选择 128 MB 以内的 ZIP。");
        using var stage=new DownloadStage(root);
        string unpacked=Path.Combine(stage.Folder,"zip");
        using var timeout=new CancellationTokenSource(TimeSpan.FromMinutes(3));
        await ModPackageBuilder.ExtractForImportAsync(path,unpacked,timeout.Token);
        var dirs = Directory.EnumerateFiles(unpacked,"manifest.json",SearchOption.AllDirectories)
            .Select(f=>Path.GetDirectoryName(f)!).Where(d=>!Path.GetRelativePath(unpacked,d).Split(Path.DirectorySeparatorChar).Contains("__MACOSX"))
            .OrderBy(d=>d.Length).ToArray();
        using var input=File.OpenRead(path);
        string hash=Convert.ToHexString(await SHA256.HashDataAsync(input,timeout.Token)).ToLowerInvariant();
        return Install(stage,dirs,trustCode,hash);
    }

    private object Install(DownloadStage stage,IEnumerable<string> folders,bool trustCode,string hash)
    {
        var candidates=folders.Select(Inspect).ToArray();
        if (candidates.Length is 0 or > 64) throw new InvalidDataException("一个 ZIP 需要包含 1 到 64 份 SMAPI 模组清单。");
        var ids = new HashSet<string>(Names);
        foreach (var b in candidates)
        {
            if (!ids.Add(b.Id) || candidates.Any(o=>o!=b && b.Source.StartsWith(o.Source+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase)))
                throw new InvalidDataException("压缩包内模组重复或互相嵌套，请分别导入。");
            if (b.Entry!=null || Directory.EnumerateFiles(b.Source,"*",SearchOption.AllDirectories)
                .Any(f=>Path.GetExtension(f).ToLowerInvariant() is ".dll" or ".exe" or ".so" or ".dylib"))
            {
                if (platform=="ios") throw new InvalidDataException(b.Name+" 含代码，iOS 需要随应用构建。请改选纯内容包。");
                if (!trustCode) throw new InvalidDataException("文件含可执行代码。仅在信任作者和来源时，勾选允许代码后重新导入。");
            }
            if (included?.Mods.Any(x=>Names.Equals(x.GetProperty("id").GetString(),b.Id))==true)
                throw new InvalidDataException(b.Name+" 已随应用提供，请在模组库启用。");
        }
        Directory.CreateDirectory(Imports);
        NoLink(Imports);
        var target=Path.Combine(Imports,hash);
        var existing=LibraryFolders().Take(513).ToArray();
        var result=new { added=candidates.Select(b=>b.Id).ToArray(), sha256=hash };
        if (Directory.Exists(target))
        {
            NoLink(target);
            if (candidates.All(b=>Directory.Exists(Path.Combine(target,b.Id)) && HashTree(b.Source)==HashTree(Path.Combine(target,b.Id))))
                return result;
            throw new InvalidDataException("同名导入内容已被修改，未覆盖原件。");
        }
        if (existing.Length+candidates.Length>512) throw new InvalidDataException("模组库已满。");
        foreach (var dir in existing)
        {
            Bundle old;
            try { old=Inspect(dir); }
            catch(Exception e) when (e is IOException or InvalidDataException or JsonException or InvalidOperationException) { continue; }
            if (ids.Contains(old.Id)) throw new InvalidDataException(old.Name+" 已经在模组库里，未覆盖原版本。");
        }
        var collection=Directory.CreateDirectory(Path.Combine(stage.Folder,"ready")).FullName;
        foreach (var bundle in candidates) Directory.Move(bundle.Source,Path.Combine(collection,bundle.Id));
        Directory.Move(collection,target);
        return result;
    }
}
