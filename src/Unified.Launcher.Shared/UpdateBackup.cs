using System.IO.Compression;
using System.Security.Cryptography;

namespace Unified.Launcher.Shared;

internal static class UpdateBackup
{
    internal static string Create(string runtime,string saves,string destination)
    {
        var folder=Directory.CreateDirectory(destination);
        if (folder.Attributes.HasFlag(FileAttributes.ReparsePoint)) throw new IOException("备份目录包含链接。");
        string name=Path.Combine(folder.FullName,
            "farm-"+DateTime.UtcNow.ToString("yyyyMMdd-HHmmss")+"-"+Guid.NewGuid().ToString("N")[..8]+".zip");
        var roots=new[]{(saves,"Saves"),(Path.Combine(runtime,"LauncherData"),"LauncherData"),
            (Path.Combine(runtime,"Profiles"),"Profiles"),(Path.Combine(runtime,"LocalMods"),"LocalMods")};
        var expected=new Dictionary<string,string>(StringComparer.Ordinal);
        try
        {
            using (var zip=ZipFile.Open(name+".tmp",ZipArchiveMode.Create))
            {
                foreach(var (path,prefix) in roots)
                {
                    if (!Directory.Exists(path)) continue;
                    if (File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint)) throw new IOException("备份路径包含链接。");
                    foreach(var file in Files(path,prefix))
                    {
                        using var data=File.OpenRead(file);
                        string relative=prefix+"/"+Path.GetRelativePath(path,file).Replace('\\','/');
                        expected.Add(relative,Convert.ToHexString(SHA256.HashData(data)));
                        data.Position=0;
                        using var entry=zip.CreateEntry(relative,CompressionLevel.Fastest).Open();
                        data.CopyTo(entry);
                    }
                }
            }
            using(var check=ZipFile.OpenRead(name+".tmp"))
            {
                foreach(var entry in check.Entries)
                {
                    using var data=entry.Open();
                    if (!expected.Remove(entry.FullName,out string? hash) || hash!=Convert.ToHexString(SHA256.HashData(data)))
                        throw new IOException("备份校验失败。");
                }
                if (expected.Count!=0) throw new IOException("备份文件缺失。");
            }
            File.Move(name+".tmp",name);
            return name;
        }
        finally { File.Delete(name+".tmp"); }
    }

    private static IEnumerable<string> Files(string dir,string kind,int depth=0)
    {
        if (depth>64) throw new IOException("备份目录层级过深。");
        foreach(var entry in new DirectoryInfo(dir).EnumerateFileSystemInfos())
        {
            if (entry.Attributes.HasFlag(FileAttributes.ReparsePoint)) throw new IOException("备份目录包含链接。");
            if (entry is DirectoryInfo sub)
            {
                if (kind=="LauncherData" && depth==0 && sub.Name is "updates" or "downloads" or "cache") continue;
                if (kind=="Profiles" && depth==0 && sub.Name is "downloads" or "cache") continue;
                string subKind = (kind is "LauncherData" or "Profiles") && sub.Name=="sessions" ? "configs" : kind;
                foreach(var file in Files(sub.FullName,subKind,depth+1)) yield return file;
            }
            else if (kind=="Saves" || kind=="LauncherData" ||
                     entry.Extension.ToLowerInvariant() is ".json" or ".toml" or ".ini" or ".yaml" or ".yml" or ".xml" or ".cfg")
                yield return entry.FullName;
        }
    }
}
