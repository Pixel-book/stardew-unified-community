using Microsoft.Xna.Framework;
using StardewValley;
using StardewValley.Locations;

namespace Unified.VanillaHost;

internal static class GuestCabins
{
    public static void EnsureMinimum(int minimum, bool relocateDebris)
    {
        var farm = Game1.getFarm();
        int count = farm.buildings.Count(b => b.isCabin);
        var state = Game1.netWorldState.Value;
        if (state.farmhandData.Values.Any(f => f.isCustomized.Value && !string.IsNullOrEmpty(f.farmName.Value)
            && f.farmName.Value != Game1.MasterPlayer.farmName.Value))
            Console.Error.WriteLine("HOST_CHECK Farm names disagree. Verify the main farmer and shared funds before saving.");
        var missing = state.farmhandData.Values.Where(f => f.isCustomized.Value && !PlayableOwner.IsOwner(f) &&
            Game1.getLocationFromName(f.homeLocation.Value) is not Cabin).ToList();
        if (minimum == 0)
        {
            if ((count == 0 && !state.farmhandData.Values.Any(PlayableOwner.IsOwner)) || missing.Count != 0)
                Console.Error.WriteLine($"CABINS_CHECK buildings={count} missing_home={missing.Count} consider --min-cabins");
            return;
        }

        // isBuildable reads the active map. Scope just that map lookup to the farm,
        // on the game thread before admission, without warping or firing an event.
        var original = Game1.game1.instanceGameLocation;
        try
        {
            Game1.game1.instanceGameLocation = farm;
            while (count++ < minimum)
            {
                if (!TryPlace(farm, relocateDebris))
                    throw new InvalidDataException("No unobstructed, accessible cabin site. Free space on a copy or lower --min-cabins.");
            }
            // Assign on a stable list before the game enumerates joinable farmers.
            // The game's method only takes an unclaimed cabin and keeps the existing farmer.
            foreach (var farmer in missing)
            {
                if (!state.TryAssignFarmhandHome(farmer))
                    throw new InvalidDataException("A saved farmhand still has no home. Increase --min-cabins.");
                Console.WriteLine("CABIN_REASSIGNED pending_overnight_save=true");
            }
        }
        finally { Game1.game1.instanceGameLocation = original; }
    }

    private static bool TryPlace(Farm farm, bool relocateDebris)
    {
        var data = Game1.buildingData["Cabin"];
        Point home = farm.GetMainFarmHouseEntry();
        // Some buildings include a walkable porch within the footprint. Start and
        // finish the outdoor path check on the first row beyond each building.
        if (farm.GetMainFarmHouse() is { } house)
            home.Y = Math.Max(home.Y, house.tileY.Value + house.tilesHigh.Value);
        var map = farm.Map.Layers[0];
        int w = data.Size.X, h = data.Size.Y;
        int doorRow = Math.Max(data.HumanDoor.Y + 1, h);
        var candidates = from y in Enumerable.Range(1, map.LayerHeight - h - 2)
                         from x in Enumerable.Range(1, map.LayerWidth - w - 1)
                         let door = new Point(x + data.HumanDoor.X, y + doorRow)
                         orderby Math.Abs(door.X - home.X) + Math.Abs(door.Y - home.Y)
                         select new Point(x, y);
        var sites = new List<(Rectangle Area, List<Vector2> Move)>();
        foreach (Point site in candidates)
        {
            var area = new Rectangle(site.X, site.Y, w, h);
            var margin = area;
            margin.Inflate(1, 1);
            if (margin.Contains(home) || farm.buildings.Any(b => margin.Intersects(
                new Rectangle(b.tileX.Value, b.tileY.Value, b.tilesWide.Value, b.tilesHigh.Value)))) continue;
            bool clear = true;
            var move = new List<Vector2>();
            for (int y = area.Top; clear && y < area.Bottom; y++)
            for (int x = area.Left; clear && x < area.Right; x++)
            {
                var tile = new Vector2(x, y);
                // Vanilla accepts some flooring/artifact spots, but never replace them here.
                if (farm.terrainFeatures.ContainsKey(tile)) clear = false;
                else if (!farm.objects.TryGetValue(tile, out var item)) clear = farm.isBuildable(tile);
                else if (relocateDebris && item.heldObject.Value == null && !item.bigCraftable.Value &&
                         (item.IsWeeds() || item.IsTwig() || (item.IsBreakableStone() && item.ItemId is "343" or "450")))
                    move.Add(tile);
                else clear = false;
            }
            if (clear) sites.Add((area, move));
        }
        int reachable = 0;
        foreach (var (area, move) in sites.OrderBy(x => x.Move.Count))
        {
            var exit = new Point(area.X + data.HumanDoor.X, area.Y + doorRow);
            if (!farm.isBuildable(new Vector2(exit.X, exit.Y), onlyNeedsToBePassable: true)) continue;
            if (!CanWalkHome(farm, exit, home, area)) continue;
            reachable++;
            int before = Game1.netWorldState.Value.farmhandData.Count();
            if (before >= 7) throw new InvalidDataException("No remaining native farmhand slots.");
            var targets = Destinations(farm, home, area).Take(move.Count).ToList();
            if (targets.Count != move.Count) continue;
            for (int i = 0; i < move.Count; i++) Move(farm, move[i], targets[i]);
            if (!CanWalkHome(farm, exit, home, area) ||
                !farm.buildStructure("Cabin", data, new Vector2(area.X, area.Y), Game1.player, out var cabin))
            {
                for (int i = 0; i < move.Count; i++) Move(farm, targets[i], move[i]);
                continue;
            }
            if (cabin.GetIndoors() is not Cabin { HasOwner: true } || Game1.netWorldState.Value.farmhandData.Count() != before + 1)
                throw new InvalidDataException("The native engine did not register a new farmhand.");
            Console.WriteLine($"CABIN_ADDED x={area.X} y={area.Y} moved={move.Count} pending_overnight_save=true");
            return true;
        }
        Console.Error.WriteLine($"CABIN_SITES candidates={sites.Count} reachable={reachable} size={w}x{h} home={home} buildable={farm.IsBuildableLocation()}");
        return false;
    }

    private static IEnumerable<Vector2> Destinations(Farm farm, Point home, Rectangle site)
    {
        var map = farm.Map.Layers[0];
        site.Inflate(3, 3);
        for (int y = 4; y < map.LayerHeight - 4; y++)
        for (int x = 4; x < map.LayerWidth - 4; x++)
        {
            if (site.Contains(x, y) || Math.Abs(x - home.X) + Math.Abs(y - home.Y) < 12) continue;
            var tile = new Vector2(x, y);
            if (farm.objects.ContainsKey(tile) || farm.terrainFeatures.ContainsKey(tile) || !farm.isBuildable(tile)) continue;
            var buffer = new Rectangle(x - 3, y - 3, 7, 7);
            if (farm.buildings.Any(b => buffer.Intersects(new Rectangle(b.tileX.Value, b.tileY.Value, b.tilesWide.Value, b.tilesHigh.Value)))) continue;
            if (farm.warps.Any(w => buffer.Contains(w.X, w.Y))) continue;
            yield return tile;
        }
    }

    private static void Move(Farm farm, Vector2 from, Vector2 to)
    {
        var item = farm.objects[from];
        farm.objects.Remove(from);
        farm.objects.Add(to, item);
        if (item.TileLocation != to || !ReferenceEquals(farm.objects[to], item))
            throw new InvalidDataException("The engine could not move debris intact.");
    }

    private static bool CanWalkHome(Farm farm, Point start, Point home, Rectangle footprint)
    {
        var seen = new HashSet<Point>();
        var queue = new Queue<Point>();
        queue.Enqueue(start);
        while (queue.TryDequeue(out Point p))
        {
            if (!seen.Add(p) || footprint.Contains(p) || !farm.isTileOnMap(p)) continue;
            var tile = new Vector2(p.X, p.Y);
            if (!farm.isTilePassable(tile) || farm.IsTileOccupiedBy(tile,
                CollisionMask.All & ~(CollisionMask.Characters | CollisionMask.Farmers), CollisionMask.All)) continue;
            if (p == home) return true;
            queue.Enqueue(new Point(p.X - 1, p.Y));
            queue.Enqueue(new Point(p.X + 1, p.Y));
            queue.Enqueue(new Point(p.X, p.Y - 1));
            queue.Enqueue(new Point(p.X, p.Y + 1));
        }
        return false;
    }
}
