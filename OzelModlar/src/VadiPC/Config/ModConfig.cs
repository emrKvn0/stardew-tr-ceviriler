using StardewModdingAPI;

namespace VadiPC.Config;

public sealed class ModConfig
{
    public SButton OpenPcKey { get; set; } = SButton.F8;
    public SButton HotReloadKey { get; set; } = SButton.F6;
    public bool DevMode { get; set; } = false;
    public bool SkipIntroInDevMode { get; set; } = false;
    public bool AutoHotReloadFiles { get; set; } = false;
}
