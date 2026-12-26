using System.Security.Cryptography;
using Unified.Mods;

namespace Unified.Launcher.Shared;

// The pack builder and the client read the same SMAPI metadata and minimum versions.
internal sealed partial class FarmLibrary
{
    internal static async Task PublishAsync(string input, string output, string pem, string csv)
    {
        var platforms=csv.Split(',',StringSplitOptions.TrimEntries).Distinct().ToArray();
        if (platforms.Any(p=>p is not ("windows" or "macos")))
            throw new InvalidDataException("Choose windows, macos, or windows,macos.");
        input=Path.TrimEndingDirectorySeparator(Path.GetFullPath(input));
        output=Path.TrimEndingDirectorySeparator(Path.GetFullPath(output));
        NoLink(input);
        if (File.Exists(output)||Directory.Exists(output)||output.Equals(input,StringComparison.OrdinalIgnoreCase)
            ||output.StartsWith(input+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))
            throw new IOException("Use a new output folder outside the source tree.");
        if (Directory.EnumerateFiles(input).Any())
            throw new InvalidDataException("Only clean mod folders may be in the input directory.");
        var mods=new Dictionary<string,Bundle>(Names);
        foreach(var dir in Directory.EnumerateDirectories(input).OrderBy(x=>x,StringComparer.Ordinal))
        {
            InspectTree(dir,0);
            var item=Inspect(dir,"4.5.2");
            if(Names.Equals(item.Id,LocalLighting.Id) || !mods.TryAdd(item.Id,item))
                throw new InvalidDataException("Duplicate or personal graphics mod: "+item.Id);
        }
        if(mods.Count is <1 or >1000) throw new InvalidDataException("Expected 1–1000 mods.");
        string staging=output+".tmp-"+Guid.NewGuid().ToString("N");
        Directory.CreateDirectory(staging);
        try
        {
            var packages=new List<ModPackage>();
            foreach(var mod in mods.Values)
            {
                var needs=new Dictionary<string,string>(Names);
                foreach(var dep in mod.Needs)
                {
                    if(!mods.TryGetValue(dep.Id,out var found))
                    {
                        if(!dep.Required) continue;
                        throw new InvalidDataException(mod.Id+" requires "+dep.Id);
                    }
                    if(!Meets(found.Version,dep.Minimum)) throw new InvalidDataException(mod.Id+" needs "+dep.Id+" >= "+dep.Minimum);
                    if(dep.Required)needs[found.Id]=found.Version;
                }
                var path="mod-"+(packages.Count+1).ToString("D4")+".zip";
                var zip=Path.Combine(staging,path);
                var digest=await ModPackageBuilder.CreateZipAsync(mod.Source,zip);
                if(digest.Size>256L*1024*1024)throw new InvalidDataException("Package exceeds 256 MiB.");
                packages.Add(new(mod.Id,mod.Version,needs,platforms,path,digest.Sha256,digest.Size));
            }
            if(packages.Sum(v=>v.Size)>1024L*1024*1024)throw new InvalidDataException("Pack exceeds 1 GiB.");
            await ManifestSigning.WriteSignedManifestAsync(new(1,packages),pem,staging);
            var manifest=await File.ReadAllBytesAsync(Path.Combine(staging,"manifest.json"));
            if(manifest.Length>1024*1024)throw new InvalidDataException("Manifest is too large.");
            Directory.Move(staging,output);
            Console.WriteLine("mods="+packages.Count);
            Console.WriteLine("pin="+ManifestSigning.Fingerprint(ManifestSigning.ExportPublicKey(pem)));
            Console.WriteLine("requiredHash="+Convert.ToHexString(SHA256.HashData(manifest)).ToLowerInvariant());
        }
        finally { if(Directory.Exists(staging))Directory.Delete(staging,true); }
    }

    private static void InspectTree(string dir,int depth)
    {
        NoLink(dir);
        if(depth>32)throw new InvalidDataException("Mod tree too deep.");
        foreach(var p in Directory.EnumerateFileSystemEntries(dir))
        {
            NoLink(p);
            var name=Path.GetFileName(p).ToLowerInvariant();
            if(name.StartsWith('.') || name is "config.json" or "saves" or "backups" or "playerdata" or "accounts.json"
                || Path.GetExtension(name) is ".pem" or ".key" or ".pfx" or ".p12" or ".log" or ".bak" or ".pdb" or ".env"
                || depth>0 && name=="manifest.json")
                throw new InvalidDataException("Use a clean, single mod per folder. Refusing "+name);
            if(Directory.Exists(p))InspectTree(p,depth+1);
        }
    }
}
