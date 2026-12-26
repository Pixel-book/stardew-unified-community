using System.Security.Cryptography;

namespace Unified.Launcher.Shared;

internal sealed record PackagePatch(DistributionBlob Basis, DistributionBlob Patch);
internal sealed record AppRelease(int Schema,string Purpose,string Platform,string Channel,string Version,int Build,
    string Notes,DistributionBlob Full,PackagePatch[] Patches)
{
    internal AppRelease Validate(string platform,string channel)
    {
        if (Schema!=1 || Purpose!="release" || Platform!=platform || Platform is not ("windows" or "android" or "ios" or "macos-x64" or "macos-arm64" or "windows-x64")
            || Channel!=channel || Channel is not ("preview" or "stable") || Build<1 || Notes is not {Length:<=4096}
            || Version is not {Length:>0 and <=64} || !Version.All(c=>char.IsAsciiLetterOrDigit(c) || c is '.' or '-')
            || Full==null || Patches is not {Length:<=5})
            throw new InvalidDataException("更新清单与此设备不匹配。");
        Full.Validate();
        foreach (var p in Patches)
        {
            if (p?.Basis==null || p.Patch==null || p.Patch.Size>=Full.Size || p.Basis==Full)
                throw new InvalidDataException("增量包信息有误。");
            p.Basis.Validate();
            p.Patch.Validate();
        }
        return this;
    }

    // A basis must match byte-for-byte. Never use an arbitrary user-selected path or a version label.
    internal async Task<(PackagePatch Patch,string Basis)?> FindPatch(string cache,string? installed,CancellationToken stop)
    {
        foreach (var candidate in Patches.OrderBy(p=>p.Patch.Size))
        {
            foreach (var path in new[]{installed,Path.Combine(cache,candidate.Basis.Sha256)})
                if (path!=null && await candidate.Basis.Matches(path,stop)) return (candidate,path);
        }
        return null;
    }

    // SUD1: little-endian (offset, count) records, offset -1 followed by literal bytes.
    // Always reconstruct into a fresh file, then check the full signed digest before making it visible.
    internal async Task<string> Rebuild(PackagePatch diff,string basis,string patch,string cache,CancellationToken stop)
    {
        if (!Patches.Contains(diff) || !await diff.Patch.Matches(patch,stop) || !await diff.Basis.Matches(basis,stop))
            throw new CryptographicException("增量包或原始文件已更改。");
        string dest=Path.Combine(DistributionClient.SafeFolder(cache),Full.Sha256);
        string temp=dest+"."+Guid.NewGuid().ToString("N")+".assembling";
        try
        {
            using var old=File.OpenRead(basis);
            using var input=new BinaryReader(File.OpenRead(patch));
            if (!input.ReadBytes(4).AsSpan().SequenceEqual("SUD1"u8)) throw new InvalidDataException("不支持的增量包。");
            using (var output=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None,131072))
            {
                byte[] buffer=new byte[131072];
                int count=0;
                while(input.BaseStream.Position<input.BaseStream.Length)
                {
                    long offset=input.ReadInt64();
                    int n=input.ReadInt32();
                    if (++count>262144 || n is <1 or >2097152 || n>Full.Size-output.Length ||
                        offset< -1 || offset!=-1 && offset>old.Length-n)
                        throw new InvalidDataException("增量包数据范围错误。");
                    Stream src=offset==-1?input.BaseStream:old;
                    if (offset!=-1) old.Position=offset;
                    while(n>0)
                    {
                        stop.ThrowIfCancellationRequested();
                        int bytes=Math.Min(n,buffer.Length);
                        src.ReadExactly(buffer.AsSpan(0,bytes));
                        output.Write(buffer,0,bytes);
                        n-=bytes;
                    }
                }
            }
            if (!await Full.Matches(temp,stop)) throw new CryptographicException("合并后的更新包校验失败。");
            File.Move(temp,dest,true);
            return dest;
        }
        finally { File.Delete(temp); }
    }
}
