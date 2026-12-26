using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Unified.Launcher.Shared;
using Unified.Mods;

try
{
    switch(args)
    {
        case ["keygen",var path]:
        {
            var options=new FileStreamOptions { Mode=FileMode.CreateNew,Access=FileAccess.Write,Share=FileShare.None };
            if(!OperatingSystem.IsWindows())options.UnixCreateMode=UnixFileMode.UserRead|UnixFileMode.UserWrite;
            var key=ManifestSigning.CreatePrivateKeyPem();
            using(var stream=new FileStream(path,options))stream.Write(Encoding.ASCII.GetBytes(key));
            Console.WriteLine("pin="+ManifestSigning.Fingerprint(ManifestSigning.ExportPublicKey(key)));
            break;
        }
        case ["pack",var keyPath,var input,var output,var platforms]:
            await FarmLibrary.PublishAsync(input,output,ReadKey(keyPath),platforms);
            break;
        case ["release",var signingKey,var zip,var target,var channel,var ver,var build,var notes]:
        {
            if(!Version.TryParse(ver,out var v)||v.Build<0||v.ToString(3)!=ver||
               target is not ("macos-x64" or "macos-arm64" or "windows-x64")||
               Path.GetFileName(zip)!=$"StardewUnified-{ver}-{target}.zip")
                throw new InvalidDataException("Check version, platform and ZIP name.");
            var pem=ReadKey(signingKey);
            using var file=File.OpenRead(zip);
            var digest=Convert.ToHexString(await SHA256.HashDataAsync(file)).ToLowerInvariant();
            var release=new AppRelease(1,"release",target,channel,ver,int.Parse(build),notes,new(file.Length,digest),[]);
            release.Validate(target,channel);
            var payload=JsonSerializer.SerializeToUtf8Bytes(release,LauncherPage.Json);
            var signature=ManifestSigning.Sign(payload,pem);
            var publicKey=ManifestSigning.ExportPublicKey(pem);
            var signed=JsonSerializer.SerializeToUtf8Bytes(new { payload,signature,publicKey },LauncherPage.Json);
            var verify=new DistributionClient([],ManifestSigning.Fingerprint(publicKey),null);
            verify.Verify<AppRelease>(signed).Validate(target,channel);
            var destination=Path.Combine(Path.GetDirectoryName(Path.GetFullPath(zip))!,target+"-"+channel+".json");
            using(var f=new FileStream(destination,FileMode.CreateNew,FileAccess.Write))f.Write(signed);
            Console.WriteLine(Path.GetFileName(destination)+" "+digest);
            break;
        }
        default:
            Console.Error.WriteLine("""
                Unified.Publisher keygen PRIVATE_KEY
                Unified.Publisher pack PRIVATE_KEY CLEAN_MODS NEW_DIRECTORY windows,macos
                Unified.Publisher release RELEASE_KEY ZIP PLATFORM CHANNEL VERSION BUILD NOTES
                Keep private keys outside the game, source tree, hosted files and sync folders.
                """);
            return 2;
    }
    return 0;
}
catch(Exception e)
{
    Console.Error.WriteLine("Stopped: "+e.Message);
    return 1;
}

static string ReadKey(string path)
{
    var key=new FileInfo(path);
    if(!key.Exists||key.Length is <1 or >16384 || key.LinkTarget!=null)throw new InvalidDataException("Check private key file.");
    if(!OperatingSystem.IsWindows() && (key.UnixFileMode & (UnixFileMode.GroupRead|UnixFileMode.OtherRead|UnixFileMode.GroupWrite|UnixFileMode.OtherWrite))!=0)
        throw new InvalidDataException("Restrict key permissions to the owner.");
    return File.ReadAllText(path);
}
