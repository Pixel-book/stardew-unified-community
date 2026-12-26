using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Unified.Desktop;

// No game or saves. Exercise the real driver, nearest-neighbour sampling and resizing.
if (args.Length == 0)
{
    var modes = OperatingSystem.IsMacOS() ? new[] { "native", "retina", "compatible" } : ["native"];
    foreach (string mode in modes)
    {
        var cmd = new ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = false };
        if (Path.GetFileNameWithoutExtension(cmd.FileName) == "dotnet")
            cmd.ArgumentList.Add(typeof(Checker).Assembly.Location);
        if (OperatingSystem.IsMacOS()) DesktopGraphics.ConfigureMac(cmd, mode);
        cmd.ArgumentList.Add(mode);
        using var process = Process.Start(cmd)!;
        if (!process.WaitForExit(45000))
        {
            process.Kill(true);
            throw new TimeoutException(mode);
        }
        if (process.ExitCode != 0) throw new InvalidOperationException(mode + " renderer exit " + process.ExitCode);
    }
    return 0;
}
using var game = new Checker(args.Single());
game.Run();
return game.Completed ? 0 : 1;

internal sealed class Checker : Game
{
    private readonly GraphicsDeviceManager graphics;
    private readonly string mode;
    private Texture2D tile = null!;
    private SpriteBatch sprites = null!;
    private int frames;
    private readonly Color[] colors = [new(26, 62, 114), new(106, 168, 52), new(243, 171, 52), new(235, 246, 229)];
    public bool Completed { get; private set; }

    internal Checker(string mode)
    {
        this.mode = mode;
        graphics = new GraphicsDeviceManager(this)
        {
            PreferredBackBufferWidth = 640,
            PreferredBackBufferHeight = 360,
            SynchronizeWithVerticalRetrace = true,
            GraphicsProfile = GraphicsProfile.Reach
        };
        IsFixedTimeStep = false;
        Window.Title = "Unified DesktopGL check";
    }

    protected override void LoadContent()
    {
        tile = new Texture2D(GraphicsDevice, 2, 2);
        tile.SetData(colors);
        sprites = new SpriteBatch(GraphicsDevice);
    }

    protected override void Update(GameTime time)
    {
        if (frames == 6)
        {
            graphics.PreferredBackBufferWidth = 800;
            graphics.PreferredBackBufferHeight = 450;
            graphics.ApplyChanges();
        }
    }

    protected override void Draw(GameTime time)
    {
        var p = GraphicsDevice.PresentationParameters;
        int w = p.BackBufferWidth, h = p.BackBufferHeight;
        GraphicsDevice.Clear(Color.Black);
        sprites.Begin(samplerState: SamplerState.PointClamp);
        sprites.Draw(tile, new Rectangle(0,0,w,h), Color.White);
        sprites.End();
        if (frames is 4 or 11)
        {
            var pixels = new Color[w*h];
            GraphicsDevice.GetBackBufferData(pixels);
            if (w != (frames==4 ? 640 : 800) || h != (frames==4 ? 360 : 450))
                throw new InvalidOperationException("Resize was not applied.");
            // Each row and column must be contiguous. Readback origin differs across GL implementations.
            bool flip = pixels[0] == colors[2];
            for (int y=0; y<h; y++)
            for (int x=0; x<w; x++)
            {
                var expected = colors[(x >= w/2 ? 1 : 0) + ((y >= h/2) ^ flip ? 2 : 0)];
                var actual = pixels[y*w+x];
                if (actual.R != expected.R || actual.G != expected.G || actual.B != expected.B)
                    throw new InvalidOperationException($"Readback differed at {x},{y}: {actual} vs {expected}");
            }
            Console.WriteLine($"GL PASS {RuntimeInformation.ProcessArchitecture} {mode} {w}x{h} verified={pixels.Length}");
        }
        if (++frames == 12) { Completed = true; Exit(); }
    }
    protected override void UnloadContent() { tile?.Dispose(); sprites?.Dispose(); }
}
