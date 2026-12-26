using System.Net;
using System.Reflection;
using System.Runtime.InteropServices;
using HarmonyLib;
using Lidgren.Network;
using Microsoft.Xna.Framework;
using StardewValley;
using StardewValley.Audio;
using StardewValley.BellsAndWhistles;
using StardewValley.SDKs;
using GameProgram = StardewValley.Program;

namespace Unified.VanillaHost;

/// <summary>Process-local adapters. The installed game and remote clients stay untouched.</summary>
public static class GameRuntime
{
    private static string state = null!;
    private static int port;

    public static void Configure(string directory, int? backendPort)
    {
        state = directory;
        var harmony = new Harmony("unified.vanilla.host");
        var game = typeof(GameProgram);
        AccessTools.Property(typeof(TitleContainer), "Location").SetValue(null, GameFiles.Root);
        AccessTools.Field(game, "_sdk").SetValue(null, new NullSDKHelper());
        GameProgram.GameTesterMode = true;
        foreach (string method in new[] { "GetAppDataFolder", "GetLocalAppDataFolder" })
            harmony.Patch(AccessTools.Method(game, method), prefix: Hook(nameof(DataDirectory)));
        if (GameProgram.GetSavesFolder() != Path.Combine(state, "Saves"))
            throw new InvalidOperationException("Game save isolation failed.");
        harmony.Patch(AccessTools.Method(typeof(Game1), "InitializeSounds"), prefix: Hook(nameof(NoAudio)));
        if (backendPort.HasValue)
        {
            port = backendPort.Value;
            // Tile data and collision still come from the installed maps. A server never
            // draws a tile, so skip the xTile graphics device's texture uploads only.
            harmony.Patch(AccessTools.Method(typeof(xTile.Display.XnaDisplayDevice), "LoadTileSheet"),
                prefix: Hook(nameof(SkipTileUpload)));
            harmony.Patch(AccessTools.Method(typeof(NetPeer), nameof(NetPeer.Start)), prefix: Hook(nameof(LocalTransport)));
            harmony.Patch(AccessTools.Method(typeof(SaveGame), nameof(SaveGame.TryReadSaveFileWithFallback)),
                postfix: Hook(nameof(EnableHosting)));
        }
        Directory.SetCurrentDirectory(state);
    }

    private static HarmonyMethod Hook(string method) => new(typeof(GameRuntime), method);

    private static bool SkipTileUpload() => false;

    private static bool DataDirectory(string? __0, bool __1, ref string __result)
    {
        string path = __0 is null ? state : Path.GetFullPath(Path.Combine(state, __0));
        if (path != state && !path.StartsWith(Path.TrimEndingDirectorySeparator(state) + Path.DirectorySeparatorChar,
                OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal))
            throw new InvalidDataException("Invalid game data subdirectory.");
        if (__1) Directory.CreateDirectory(path);
        __result = path;
        return false;
    }

    private static void EnableHosting(SaveGame? __result)
    {
        if (__result == null) return;
        PlayableOwner.Load(__result);
        __result.hasDedicatedHost = true;
        if (__result.options != null)
        {
            __result.options.ipConnectionsEnabled = true;
            __result.options.enableServer = true;
        }
    }

    private static void LocalTransport(NetPeer __instance)
    {
        if (__instance is not NetServer) return;
        __instance.Configuration.LocalAddress = IPAddress.Loopback;
        __instance.Configuration.Port = port;
    }

    private static bool NoAudio()
    {
        var type = typeof(Game1).Assembly.GetType("StardewValley.Audio.DummyAudioEngine", true)!;
        Game1.audioEngine = (IAudioEngine)Activator.CreateInstance(type)!;
        Game1.soundBank = new DummySoundBank();
        Game1.musicCategory = Game1.audioEngine.GetCategory("Music");
        Game1.soundCategory = Game1.audioEngine.GetCategory("Sound");
        Game1.ambientCategory = Game1.audioEngine.GetCategory("Ambient");
        Game1.footstepCategory = Game1.audioEngine.GetCategory("Footsteps");
        Game1.wind = Game1.soundBank.GetCue("wind");
        Game1.chargeUpSound = Game1.soundBank.GetCue("toolCharge");
        AmbientLocationSounds.InitShared();
        AccessTools.Field(typeof(Game1), "FinishedFirstInitSounds").SetValue(null, true);
        return false;
    }

    public static void HideWindow(IntPtr handle)
    {
        if (handle == IntPtr.Zero) return;
        string library = OperatingSystem.IsWindows() ? "SDL2.dll" : "libSDL2-2.0.so.0";
        var sdl = NativeLibrary.Load(library, typeof(GameRunner).Assembly, null);
        var hide = NativeLibrary.GetExport(sdl, "SDL_HideWindow");
        Marshal.GetDelegateForFunctionPointer<Hide>(hide)(handle);
    }

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void Hide(IntPtr handle);
}
