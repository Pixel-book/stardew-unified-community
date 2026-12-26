using System.Diagnostics;

namespace Unified.Desktop;

internal static class DesktopGraphics
{
    // Scope SDL settings to the child. Game + SMAPI remain on their own MonoGame DesktopGL build.
    internal static void ConfigureMac(ProcessStartInfo start,string mode)
    {
        var env=start.Environment;
        env["SDL_VIDEO_MAC_FULLSCREEN_SPACES"]="1";
        env["SDL_MAC_CTRL_CLICK_EMULATE_RIGHT_CLICK"]="1";
        if(mode=="compatible") env["SDL_VIDEO_HIGHDPI_DISABLED"]="1";
        else if(mode=="retina") env["SDL_VIDEO_HIGHDPI_DISABLED"]="0";
        else if(mode!="native") throw new ArgumentOutOfRangeException(nameof(mode));
        // Do not inject Windows DLL search paths, force a GL driver, or override the game's CPU architecture.
    }
}
