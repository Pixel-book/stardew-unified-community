using System.Reflection;
using System.Xml;
using HarmonyLib;
using StardewValley;
using StardewValley.Locations;
using StardewValley.Network;
using StardewValley.SaveSerialization;
using StardewValley.Util;

namespace Unified.VanillaHost;

/// <summary>
/// One private game process serves one farm. Keep the real farmer, ID and house
/// available to the native join menu. The engine's local peer lives only in RAM.
/// </summary>
internal static class PlayableOwner
{
    private static bool enabled;
    private static long ownerId, localId;
    private static bool dedicated, canHost, ipEnabled, serverEnabled;
    private static string? ownerUser;
    private static Farmer? summary;
    private static HashSet<string> originalMail = [], originalEvents = [], originalTomorrow = [];

    public static void Install()
    {
        var harmony = new Harmony("unified.vanilla.playable-owner");
        harmony.Patch(AccessTools.Method(typeof(NetWorldState), nameof(NetWorldState.TryAssignFarmhandHome)),
            prefix: new HarmonyMethod(typeof(PlayableOwner), nameof(KeepHome)));
        // Patch only the two call sites in the native save iterator. Generic XML
        // serializers are shared with network cloning and must remain untouched.
        var iterator = AccessTools.EnumeratorMoveNext(AccessTools.Method(typeof(SaveGame), nameof(SaveGame.getSaveEnumerator)));
        harmony.Patch(iterator, transpiler: new HarmonyMethod(typeof(PlayableOwner), nameof(AdaptWriters)));
        harmony.Patch(AccessTools.Method(typeof(Farmer), nameof(Farmer.dayupdate)),
            prefix: new HarmonyMethod(typeof(PlayableOwner), nameof(BeforeDay)),
            postfix: new HarmonyMethod(typeof(PlayableOwner), nameof(AdvanceOfflineHomes)));
        enabled = true;
    }

    public static void Load(SaveGame save)
    {
        if (!enabled) return;
        var owner = save.player;
        save.farmhands ??= [];
        if (owner == null || owner.UniqueMultiplayerID is 0 or -1 || !owner.isCustomized.Value ||
            owner.homeLocation.Value != "FarmHouse" || save.lastAppliedSaveFix != 98)
            throw new InvalidDataException("Playable owner requires a current 1.6.15 save with a customized farmhouse owner.");
        var ids = save.farmhands.Select(f => f.UniqueMultiplayerID).ToHashSet();
        if (ids.Count != save.farmhands.Count || !ids.Add(owner.UniqueMultiplayerID))
            throw new InvalidDataException("Ambiguous multiplayer IDs. Restore a known good backup.");
        if (ids.Count > 7)
            throw new InvalidDataException("This farm has no spare native multiplayer slot for a playable owner.");

        ownerId = owner.UniqueMultiplayerID;
        ownerUser = owner.userID.Value;
        canHost = owner.slotCanHost;
        dedicated = save.hasDedicatedHost;
        ipEnabled = save.options?.ipConnectionsEnabled ?? false;
        serverEnabled = save.options?.enableServer ?? false;
        originalMail = new(owner.mailReceived);
        originalEvents = new(owner.eventsSeen);
        originalTomorrow = new(owner.mailForTomorrow);

        // The native master needs the shared wallet and world flags, never the
        // original farmer's personal inventory, equipment or relationships.
        var local = new Farmer
        {
            Name = "Server",
            teamRoot = owner.teamRoot,
            gameVersion = owner.gameVersion,
            difficultyModifier = owner.difficultyModifier,
            whichPetType = owner.whichPetType,
            whichPetBreed = owner.whichPetBreed,
            mostRecentBed = owner.mostRecentBed
        };
        localId = local.UniqueMultiplayerID;
        if (localId is 0 or -1 || ids.Contains(localId))
            throw new InvalidDataException("Local peer ID collision. Please restart.");
        if (owner.useSeparateWallets) local._money = 0;
        local.isCustomized.Value = true;
        local.farmName.Value = owner.farmName.Value;
        local.houseUpgradeLevel.Value = owner.houseUpgradeLevel.Value;
        // The native master owns the map, but never a second copy of Robin's work order.
        local.daysUntilHouseUpgrade.Value = -1;
        local.horseName.Value = owner.horseName.Value;
        local.caveChoice.Value = owner.caveChoice.Value;
        local.stats.DaysPlayed = owner.stats.DaysPlayed;
        foreach (var flag in originalMail) local.mailReceived.Add(flag);
        foreach (var flag in originalEvents) local.eventsSeen.Add(flag);
        foreach (var flag in originalTomorrow) local.mailForTomorrow.Add(flag);
        save.farmhands.Insert(0, owner);
        save.player = local;
    }

    public static bool IsOwner(Farmer farmer) => enabled && ownerId != 0 && farmer.UniqueMultiplayerID == ownerId;

    private static bool KeepHome(Farmer __0, ref bool __result)
    {
        if (!IsOwner(__0)) return true;
        __result = __0.homeLocation.Value == "FarmHouse" && Game1.getLocationFromName("FarmHouse") is FarmHouse;
        return false;
    }

    public static void CheckReady()
    {
        var state = Game1.netWorldState.Value;
        if (Game1.player.UniqueMultiplayerID != localId || !state.farmhandData.TryGetValue(ownerId, out var owner)
            || !state.TryAssignFarmhandHome(owner) || !owner.isCustomized.Value)
            throw new InvalidDataException("Could not expose the original owner in the farmhouse.");
        Console.WriteLine("OWNER_READY home=FarmHouse persistence=original");
    }

    private static int lastUpgradeDay = -1;
    private static void BeforeDay(Farmer __instance)
    {
        if (enabled && __instance.UniqueMultiplayerID == localId && ReferenceEquals(__instance, Game1.player))
            __instance.daysUntilHouseUpgrade.Value = -1;
    }

    // Vanilla runs Farmer.dayupdate only on each connected player's machine.
    // Advance just the paid construction of absent players, never their entire daily routine.
    private static void AdvanceOfflineHomes(Farmer __instance)
    {
        if (!enabled || __instance.UniqueMultiplayerID != localId || !ReferenceEquals(__instance, Game1.player)
            || !Game1.IsMasterGame || !Game1.newDay || lastUpgradeDay == Game1.Date.TotalDays) return;
        lastUpgradeDay = Game1.Date.TotalDays;
        foreach (var farmer in Game1.netWorldState.Value.farmhandData.Values.ToArray())
        {
            if (farmer.daysUntilHouseUpgrade.Value <= 0 || Game1.otherFarmers.ContainsKey(farmer.UniqueMultiplayerID)) continue;
            int level = farmer.houseUpgradeLevel.Value;
            var home = Utility.getHomeOfFarmer(farmer);
            bool main = IsOwner(farmer);
            if (level is < 0 or >= 3 || home.upgradeLevel != level ||
                (main ? home is Cabin || home.NameOrUniqueName != "FarmHouse"
                      : home is not Cabin || home.OwnerId != farmer.UniqueMultiplayerID))
                throw new InvalidDataException("House upgrade owner or level mismatch. Keeping the last completed night.");
            if (--farmer.daysUntilHouseUpgrade.Value == 0)
            {
                home.moveObjectsForHouseUpgrade(level + 1);
                farmer.houseUpgradeLevel.Value = level + 1;
                farmer.daysUntilHouseUpgrade.Value = -1;
                home.setMapForUpgradeLevel(level + 1);
                if (level + 1 == 3) farmer.craftingRecipes.TryAdd("Cask", 0);
                farmer.autoGenerateActiveDialogueEvent("houseUpgrade_" + (level + 1));
            }
            Console.WriteLine($"HOUSE_PROGRESS main={main} level={farmer.houseUpgradeLevel.Value} days={farmer.daysUntilHouseUpgrade.Value}");
        }
    }

    private static void MergeProgress(Farmer owner, Farmer local)
    {
        owner.caveChoice.Value = local.caveChoice.Value;
        foreach (var flag in local.mailReceived.Except(originalMail)) owner.mailReceived.Add(flag);
        foreach (var flag in local.eventsSeen.Except(originalEvents)) owner.eventsSeen.Add(flag);
        // The offline farmer did not run the morning delivery loop. A queued
        // no-letter upgrade left in their save would play again after a restart.
        // Only consume confirmed deliveries, and leave ordinary letters unread.
        foreach (var queued in owner.mailForTomorrow.ToArray())
        {
            if (local.mailForTomorrow.Contains(queued)) continue;
            if (queued.Contains("%&NL&%", StringComparison.Ordinal))
            {
                var flag = queued.Replace("%&NL&%", "");
                if (!local.mailReceived.Contains(flag)) continue;
                owner.mailReceived.Add(flag);
            }
            else
            {
                if (!originalTomorrow.Contains(queued) || !local.mailbox.Contains(queued)) continue;
                if (!owner.mailbox.Contains(queued)) owner.mailbox.Add(queued);
            }
            owner.mailForTomorrow.Remove(queued);
        }
        foreach (var flag in local.mailForTomorrow.Except(originalTomorrow))
            if (!owner.hasOrWillReceiveMail(flag.Replace("%&NL&%", ""))) owner.mailForTomorrow.Add(flag);
    }

    // Apply the same completed night on the game thread for a warm handoff.
    // Never mutate an online client's farmer from the save worker.
    public static void AfterSave()
    {
        if (enabled && !Game1.otherFarmers.ContainsKey(ownerId) &&
            Game1.netWorldState.Value.farmhandData.TryGetValue(ownerId, out var owner))
            MergeProgress(owner, Game1.player);
    }

    private static IEnumerable<CodeInstruction> AdaptWriters(IEnumerable<CodeInstruction> instructions)
    {
        int world = 0, info = 0;
        foreach (var instruction in instructions)
        {
            if (instruction.operand is MethodInfo method && method.DeclaringType == typeof(SaveSerializer)
                && method.Name == nameof(SaveSerializer.Serialize) && method.IsGenericMethod)
            {
                var type = method.GetGenericArguments().Single();
                if (type == typeof(SaveGame))
                {
                    instruction.operand = AccessTools.Method(typeof(PlayableOwner), nameof(WriteWorld));
                    world++;
                }
                else if (type == typeof(Farmer))
                {
                    instruction.operand = AccessTools.Method(typeof(PlayableOwner), nameof(WriteInfo));
                    info++;
                }
            }
            yield return instruction;
        }
        if (world != 1 || info != 1)
            throw new InvalidOperationException("Unrecognized save writer. Playable owner disabled.");
    }

    private static void WriteWorld(XmlWriter writer, SaveGame save)
    {
        var local = save.player;
        var remote = save.farmhands.Single(IsOwner);
        if (local.UniqueMultiplayerID != localId || !remote.isCustomized.Value || remote.homeLocation.Value != "FarmHouse"
            || save.farmhands.Any(f => f.UniqueMultiplayerID == localId))
            throw new InvalidDataException("Owner mapping changed. Refusing to replace the last save.");

        // Work on a detached copy. The online player and the native farmhand
        // registry remain live after this save and must keep their network state.
        using var buffer = new MemoryStream();
        SaveSerializer.GetSerializer(typeof(Farmer)).Serialize(buffer, remote);
        buffer.Position = 0;
        var owner = SaveSerializer.Deserialize<Farmer>(buffer);
        owner.teamRoot = local.teamRoot;
        owner.userID.Value = ownerUser;
        owner.slotCanHost = canHost;
        owner.gameVersion = local.gameVersion;
        owner.gameVersionLabel = local.gameVersionLabel;
        owner.difficultyModifier = local.difficultyModifier;
        owner.dayOfMonthForSaveGame = save.dayOfMonth;
        owner.seasonForSaveGame = local.seasonForSaveGame;
        owner.yearForSaveGame = save.year;
        owner.stats.DaysPlayed = local.stats.DaysPlayed;
        // Native dedicated events can be completed by a visitor while this
        // farmer is offline. The cave choice is made on the engine's master.
        MergeProgress(owner, local);
        save.farmhands.Remove(remote);
        save.player = owner;
        save.hasDedicatedHost = dedicated;
        save.farmerFriendships = save.farmerFriendships.Where(p => !p.Key.Contains(localId)).ToArray();
        save.cellarAssignments = save.cellarAssignments.Where(p => p.Key != 1 && p.Value != ownerId && p.Value != localId)
            .Prepend(new SaveablePair<int, long>(1, ownerId)).ToArray();
        bool runtimeIp = save.options.ipConnectionsEnabled;
        bool runtimeServer = save.options.enableServer;
        try
        {
            save.options.ipConnectionsEnabled = ipEnabled;
            save.options.enableServer = serverEnabled;
            SaveSerializer.Serialize(writer, save);
            summary = owner;
        }
        finally
        {
            save.options.ipConnectionsEnabled = runtimeIp;
            save.options.enableServer = runtimeServer;
        }
    }

    private static void WriteInfo(XmlWriter writer, Farmer local)
    {
        if (summary == null || !IsOwner(summary) || local.UniqueMultiplayerID != localId)
            throw new InvalidDataException("Missing matching owner for SaveGameInfo.");
        summary.saveTime = local.saveTime;
        SaveSerializer.Serialize(writer, summary);
        summary = null;
        Console.WriteLine("OWNER_SERIALIZED home=FarmHouse summary=matched");
    }
}
