using System.Globalization;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Loader;

namespace Unified.VanillaHost;

internal static class Program
{
    public static int Main(string[] args)
    {
        if (Console.IsOutputRedirected) Console.OutputEncoding = new System.Text.UTF8Encoding(false);
        try
        {
            if (args.FirstOrDefault() == "--export")
            {
                if (args is not ["--export", "--state", var state, "--output", var zip]
                    || string.IsNullOrWhiteSpace(state) || string.IsNullOrWhiteSpace(zip))
                    throw new ArgumentException("Use --export --state <offline farm> --output <new archive.zip>.");
                WorldDirectory.Export(Path.GetFullPath(state), Path.GetFullPath(zip));
                return 0;
            }
            bool prepare = args.FirstOrDefault() == "--prepare";
            var settings = HostOptions.Parse(prepare ? args[1..] : args, prepare);
            if (!prepare) GameFiles.Use(settings.Game);
            using var world = WorldDirectory.Open(settings);
            if (prepare)
            {
                Console.WriteLine($"PREPARED slot={world.Slot}");
                return 0;
            }
            return Run(settings, world);
        }
        catch (Exception error)
        {
            Console.Error.WriteLine(error);
            return 1;
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static int Run(HostOptions options, WorldDirectory world)
    {
        GameRuntime.Configure(options.State, options.Port);
        if (options.PlayableOwner) PlayableOwner.Install();
        using var runner = new FarmRunner(options, world);
        StardewValley.GameRunner.instance = runner;
        if (runner.Managed)
            _ = Task.Run(() =>
            {
                try { while (Console.ReadLine() is string message) if (message == "EXTEND") runner.ExtendIdle(); }
                finally { runner.RequestStop(); }
            });
        Console.CancelKeyPress += (_, args) => { args.Cancel = true; runner.RequestStop(); };
        runner.Run();
        return 0;
    }
}

public static class GameFiles
{
    internal static string Root { get; private set; } = null!;

    public static void Use(string path)
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
        var location = Path.Combine(path, "Stardew Valley.dll");
        var version = AssemblyName.GetAssemblyName(location).Version;
        if (version != new Version(1, 6, 15, 24356))
            throw new InvalidOperationException($"Expected game 1.6.15.24356, found {version}.");
        if (!Directory.Exists(Path.Combine(path, "Content")))
            throw new DirectoryNotFoundException("The local game installation has no Content directory.");
        Root = path;
        AssemblyLoadContext.Default.Resolving += (context, name) =>
        {
            if (name.Name is null || Path.GetFileName(name.Name) != name.Name) return null;
            var file = Path.Combine(path, name.Name + ".dll");
            if (!File.Exists(file)) return null;
            // Some game installs ship an older Linux SDL next to MonoGame. Loading this
            // assembly from its stream lets the offscreen backend use the system SDL.
            if (OperatingSystem.IsLinux() && name.Name == "MonoGame.Framework")
            {
                using var stream = File.OpenRead(file);
                return context.LoadFromStream(stream);
            }
            return context.LoadFromAssemblyPath(file);
        };
    }
}

internal enum FarmLayout { Standard, Riverland, Forest, Hilltop, Wilderness, FourCorners, Beach, Meadowlands }

internal sealed record HostOptions(string Game, string State, int Port, string? Import, string? NewFarm, FarmLayout Layout,
    int Cabins, int IdleExit, string EmptyMode, string? ImportSlot, bool Previous, bool RebuildInfo, int MinimumCabins,
    bool RelocateDebris, bool PlayableOwner, string? RecoverFrom)
{
    public static HostOptions Parse(string[] args, bool prepare)
    {
        if (args.Length % 2 != 0) throw new ArgumentException("Expected --option value pairs.");
        var options = new Dictionary<string, string>();
        for (int i = 0; i < args.Length; i += 2)
        {
            if (args[i] is not ("--game" or "--state" or "--port" or "--import" or "--new-farm" or "--cabins" or "--idle-exit" or "--empty-mode"
                or "--import-slot" or "--import-day" or "--rebuild-info" or "--min-cabins" or "--farm-type" or "--relocate-debris"
                or "--playable-owner" or "--recover-from"))
                throw new ArgumentException("Unknown option " + args[i]);
            ArgumentException.ThrowIfNullOrWhiteSpace(args[i + 1]);
            options.Add(args[i], args[i + 1]);
        }
        string Required(string key) => options.GetValueOrDefault(key) ?? throw new ArgumentException("Missing " + key);
        int Numeric(string key, int fallback, int min, int max)
        {
            if (!options.TryGetValue(key, out var raw)) return fallback;
            if (!int.TryParse(raw, out var n) || n < min || n > max)
                throw new ArgumentException($"{key} must be in [{min}, {max}].");
            return n;
        }
        string? source = options.TryGetValue("--import", out var src) ? Path.GetFullPath(src) : null;
        string? recover = options.TryGetValue("--recover-from", out var oldState) ? Path.GetFullPath(oldState) : null;
        if (recover != null && (!prepare || source != null || options.ContainsKey("--new-farm")))
            throw new ArgumentException("Use --prepare --recover-from with a new --state, without --import or --new-farm.");
        if (prepare && source == null && recover == null) throw new ArgumentException("--prepare requires --import or --recover-from.");
        if (source == null && (options.ContainsKey("--import-slot") || options.ContainsKey("--import-day") || options.ContainsKey("--rebuild-info")))
            throw new ArgumentException("Save selection requires --import.");
        string importDay = options.GetValueOrDefault("--import-day", "current");
        if (importDay is not ("current" or "previous")) throw new ArgumentException("Use --import-day current or previous.");
        if (!bool.TryParse(options.GetValueOrDefault("--rebuild-info", "false"), out bool rebuild))
            throw new ArgumentException("Use --rebuild-info true or false.");
        string? farm = options.GetValueOrDefault("--new-farm");
        if (!bool.TryParse(options.GetValueOrDefault("--playable-owner", "false"), out bool playableOwner))
            throw new ArgumentException("Use --playable-owner true or false.");
        if (playableOwner && farm != null)
            throw new ArgumentException("--playable-owner requires an imported or existing farm.");
        if (source != null && farm != null) throw new ArgumentException("Use one of --import or --new-farm.");
        if (farm != null && (farm.Length > 12 || !farm.All(char.IsLetterOrDigit)))
            throw new ArgumentException("New farm name must be 1–12 letters or digits.");
        var layout = options.GetValueOrDefault("--farm-type", "Standard");
        if (!Enum.GetNames<FarmLayout>().Contains(layout, StringComparer.OrdinalIgnoreCase))
            throw new ArgumentException("Unknown vanilla farm type.");
        if (farm == null && options.ContainsKey("--farm-type"))
            throw new ArgumentException("--farm-type only applies to --new-farm.");
        int cabins = Numeric("--cabins", 2, 0, 7);
        int minimum = Numeric("--min-cabins", 0, 0, 7);
        if (playableOwner && minimum > 6)
            throw new ArgumentException("A playable owner leaves room for at most six guest cabins.");
        if (!bool.TryParse(options.GetValueOrDefault("--relocate-debris", "false"), out bool relocate) || (relocate && minimum == 0))
            throw new ArgumentException("--relocate-debris true requires --min-cabins greater than zero.");
        if (cabins == 0 && minimum == 0)
            throw new ArgumentException("A farm without starter cabins requires --min-cabins.");
        var empty = options.GetValueOrDefault("--empty-mode", "pause");
        if (empty is not ("pause" or "last-save"))
            throw new ArgumentException("--empty-mode must be pause or last-save.");
        return new HostOptions(prepare ? "" : Path.GetFullPath(Required("--game")), Path.GetFullPath(Required("--state")),
            Numeric("--port", 24643, 1024, 65535), source, farm, Enum.Parse<FarmLayout>(layout, true), cabins,
            Numeric("--idle-exit", 300, 0, 86400), empty, options.GetValueOrDefault("--import-slot"),
            importDay == "previous", rebuild, minimum, relocate, playableOwner, recover);
    }
}
