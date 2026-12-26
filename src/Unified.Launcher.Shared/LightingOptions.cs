namespace Unified.Launcher.Shared;

// This file is also compiled into the pinned renderer. No paths or mod identities come from the UI.
internal sealed record LightingOptions(
    string Mode = "off", int Water = 55, int Fog = 30, int Rays = 45, int Shadows = 70,
    int Lights = 45, int Bloom = 30, bool Exposure = false, bool AdvancedWater = false)
{
    public bool Valid() => (Mode is "off" or "light" or "balanced" or "quality" or "custom")
        && Water is >=0 and <=100 && Fog is >=0 and <=100 && Rays is >=0 and <=100
        && Shadows is >=0 and <=100 && Lights is >=0 and <=100 && Bloom is >=0 and <=100;

    // Preserve the custom dials while trying a preset or temporarily switching off.
    public LightingOptions Effective() => Mode switch
    {
        "light" => new(Mode, 35, 0, 0, 40, 25, 15, AdvancedWater: AdvancedWater),
        "balanced" => new(Mode, AdvancedWater: AdvancedWater),
        "quality" => new(Mode, 65, 45, 65, 80, 60, 40, AdvancedWater: AdvancedWater),
        _ => this
    };
}
