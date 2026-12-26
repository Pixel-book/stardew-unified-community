using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using StardewValley;

namespace Unified.VanillaHost;

/// <summary>Opt-in server support for the two EditData operations supported by the host.
/// Never interpret arbitrary patches or execute code supplied by players.</summary>
internal sealed class HarvestPack
{
    private sealed record Pack(string Format, Edit[] Changes);
    private sealed record Edit(string Action, string Target, Dictionary<string, JsonElement> Fields);
    private sealed record PriceEdit(int Price);
    private sealed record CropEdit(int[] DaysInPhase, string[] Seasons);
    private static readonly JsonSerializerOptions Json = new() { UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow };
    private readonly Dictionary<string, int> prices = new(StringComparer.Ordinal);
    private readonly Dictionary<string, int[]> phases = new(StringComparer.Ordinal);
    private object? lastObjects, lastCrops;

    internal static HarvestPack? FromEnvironment()
    {
        string? path = Environment.GetEnvironmentVariable("UNIFIED_HARVEST_CONTENT");
        if (string.IsNullOrWhiteSpace(path)) return null;
        string? expected = Environment.GetEnvironmentVariable("UNIFIED_HARVEST_SHA256");
        if (!Path.IsPathFullyQualified(path) || new FileInfo(path).Length > 262144)
            throw new InvalidDataException("Expected a local, bounded harvest content file.");
        byte[] bytes = File.ReadAllBytes(path);
        if (!string.Equals(Convert.ToHexString(SHA256.HashData(bytes)), expected, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("The installed farm content differs from the pinned pack.");
        return new HarvestPack(bytes);
    }

    private HarvestPack(byte[] bytes)
    {
        var pack = JsonSerializer.Deserialize<Pack>(bytes, Json);
        if (pack?.Format != "2.4.0" || pack.Changes is not { Length: 2 })
            throw new InvalidDataException("Unsupported farm pack.");
        foreach (var edit in pack.Changes)
        {
            if (edit.Action != "EditData" || edit.Fields is not { Count: > 0 and <= 512 })
                throw new InvalidDataException("Expected bounded EditData changes.");
            foreach (var (id, fields) in edit.Fields)
            {
                switch (edit.Target)
                {
                    case "Data/Objects":
                        var price = fields.Deserialize<PriceEdit>(Json);
                        if (price is not { Price: > 0 and <= 100000 })
                            throw new InvalidDataException("Invalid object price.");
                        prices.Add(id, price.Price);
                        break;
                    case "Data/Crops":
                        var crop = fields.Deserialize<CropEdit>(Json);
                        if (crop?.DaysInPhase is not { Length: > 0 and <= 20 } || crop.DaysInPhase.Any(n => n is < 1 or > 28)
                            || crop.Seasons is not ["Spring", "Summer", "Fall", "Winter"])
                            throw new InvalidDataException("Invalid four-season crop.");
                        phases.Add(id, crop.DaysInPhase);
                        break;
                    default: throw new InvalidDataException("Unsupported asset.");
                }
            }
        }
        if (prices.Count == 0 || phases.Count == 0) throw new InvalidDataException("The farm pack must declare both assets.");
    }

    public void ApplyIfLoaded()
    {
        var objects = Game1.objectData;
        var crops = Game1.cropData;
        if (objects is null || crops is null || (ReferenceEquals(lastObjects, objects) && ReferenceEquals(lastCrops, crops))) return;
        if (prices.Keys.Any(id => !objects.ContainsKey(id)) ||
            phases.Any(p => !crops.TryGetValue(p.Key, out var crop) || crop.DaysInPhase.Count != p.Value.Length))
            throw new InvalidDataException("Harvest pack does not match the installed game's object or crop data.");

        foreach (var (id, price) in prices) objects[id].Price = price;
        foreach (var (id, days) in phases)
        {
            crops[id].DaysInPhase = [.. days];
            crops[id].Seasons = [Season.Spring, Season.Summer, Season.Fall, Season.Winter];
        }
        lastObjects = objects;
        lastCrops = crops;
        Console.WriteLine($"HARVEST applied prices={prices.Count} crops={phases.Count}");
    }
}
