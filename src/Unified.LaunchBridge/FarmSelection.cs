using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Menus;

namespace Unified.LaunchBridge;

public sealed partial class ModEntry
{
    private string? map;
    private bool presented,recorded;

    private void SelectLayout(CharacterCustomization creation,string name)
    {
        if (name=="Custom") return; // A conditional content pack owns its own map picker.
        for (int page=0;page<64;page++)
        {
            var entry=creation.farmTypeButtons.FirstOrDefault(b=>b.name==name);
            if (entry!=null)
            {
                creation.receiveLeftClick(entry.bounds.Center.X,entry.bounds.Center.Y);
                if (name.StartsWith("ModFarm_",StringComparison.Ordinal) && Game1.whichModFarm?.Id!=name[8..])
                    throw new InvalidDataException("Map selection was rejected: "+name);
                Monitor.Log("Launcher selected farm map "+name+" (game index "+Game1.whichFarm+").",LogLevel.Info);
                return;
            }
            if (creation.farmTypeNextPageButton is not { } next) break;
            creation.receiveLeftClick(next.bounds.Center.X,next.bounds.Center.Y);
        }
        throw new InvalidDataException("Map not registered by the loaded content packs: "+name);
    }

    private static string? LocalRoot()
    {
        var path=Environment.GetEnvironmentVariable("UNIFIED_LAUNCHER_DATA");
        return path!=null && Path.IsPathFullyQualified(path) && Directory.Exists(path)
            && (File.GetAttributes(path)&FileAttributes.ReparsePoint)==0 ? path : null;
    }

    private static void Write(string path,object item)
    {
        string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        using(var file=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
        {
            JsonSerializer.Serialize(file,item);
            file.Flush(true);
        }
        File.Move(temp,path,true);
    }

    private void RecordNewFarm()
    {
        if (map==null || recorded || !Context.IsMainPlayer || Context.ScreenId!=0) return;
        try
        {
            if (LocalRoot() is not string root || !Guid.TryParseExact(Environment.GetEnvironmentVariable("UNIFIED_LAUNCH_INSTANCE"),"N",out var instance))
                return;
            string? slot=Constants.SaveFolderName;
            if (string.IsNullOrEmpty(slot) || Path.GetFileName(slot)!=slot || slot is "." or "..") return;
            Write(Path.Combine(root,"created-"+instance.ToString("N")+".json"),slot);
            recorded=true;
            Monitor.Log("First save confirmed for the new farm instance.",LogLevel.Info);
        }
        catch (Exception ex) { Monitor.Log("Unable to record farm instance: "+ex.Message,LogLevel.Warn); }
    }

    private string? FarmerFile()
    {
        string? profile=Environment.GetEnvironmentVariable("UNIFIED_PLAYER_PROFILE");
        if (string.IsNullOrEmpty(room) || LocalRoot() is not string root ||
            profile!="default" && !Guid.TryParseExact(profile,"N",out _)) return null;
        string digest=Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(profile+"\n"+room.Trim().ToLowerInvariant())));
        return Path.Combine(root,"farmer-"+digest.ToLowerInvariant()+".json");
    }

    private void PreferFarmhand(FarmhandMenu menu)
    {
        // Only change the order of offers from the server. Never bypass the original confirmation.
        try
        {
            var path=FarmerFile();
            if (path==null || !File.Exists(path) || new FileInfo(path).Length>4096 ||
                (File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0) return;
            using var json=JsonDocument.Parse(File.ReadAllBytes(path));
            if (!long.TryParse(json.RootElement.GetProperty("id").GetString(),NumberStyles.Integer,CultureInfo.InvariantCulture,out var id)) return;
            var offered=menu.MenuSlots.OfType<FarmhandMenu.FarmhandSlot>().SingleOrDefault(x=>
                !x.BelongsToAnotherPlayer() && x.Farmer?.UniqueMultiplayerID==id && x.Farmer.isCustomized.Value);
            if (offered==null) return;
            menu.MenuSlots.Remove(offered);
            menu.MenuSlots.Insert(0,offered);
            menu.currentItemIndex=0;
            Monitor.Log("Preferred an available farmhand for this local profile.",LogLevel.Info);
        }
        catch (Exception ex) { Monitor.Log("Farmer preference unavailable: "+ex.Message,LogLevel.Warn); }
    }

    private void RememberFarmhand()
    {
        if (recorded || string.IsNullOrEmpty(room) || !Context.IsWorldReady || Context.ScreenId!=0 ||
            !Game1.IsClient || Game1.player is not { } farmer || !farmer.isCustomized.Value) return;
        recorded=true;
        try
        {
            if (FarmerFile() is not string path) return;
            Write(path,new {id=farmer.UniqueMultiplayerID.ToString(CultureInfo.InvariantCulture),
                name=farmer.Name, farm=farmer.farmName.Value,world=Game1.uniqueIDForThisGame.ToString(CultureInfo.InvariantCulture)});
        }
        catch(Exception ex) { Monitor.Log("Farmer preference not saved: "+ex.Message,LogLevel.Warn); }
    }
}
