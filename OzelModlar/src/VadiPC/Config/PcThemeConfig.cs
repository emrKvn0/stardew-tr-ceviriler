using Microsoft.Xna.Framework;

namespace VadiPC.Config;

public sealed class PcThemeConfig
{
    public string Wallpaper { get; set; } = "midnight_valley";
    public string AccentHex { get; set; } = "#38BDF8";
    public string BezelHex { get; set; } = "#181D27";
    public string BezelBorderHex { get; set; } = "#2D3748";
    public string WindowBgHex { get; set; } = "#131924";
    public string WindowBorderHex { get; set; } = "#2B3750";
    public string TitleBarHex { get; set; } = "#1C2538";
    public string SidebarHex { get; set; } = "#0F1520";
    public string CardBgHex { get; set; } = "#1A2233";
    public string CardHoverHex { get; set; } = "#24314A";
    public string TaskbarHex { get; set; } = "#0D121C";
    public string TextPrimaryHex { get; set; } = "#F1F5F9";
    public string TextMutedHex { get; set; } = "#94A3B8";
    public string SuccessHex { get; set; } = "#34D399";
    public string WarningHex { get; set; } = "#FBBF24";
    public string DangerHex { get; set; } = "#F87171";
    public int TaskbarHeight { get; set; } = 50;
    public int ScreenWidthPercent { get; set; } = 92;
    public int ScreenHeightPercent { get; set; } = 90;

    public Color Accent => ParseHex(this.AccentHex, new Color(56, 189, 248));
    public Color Bezel => ParseHex(this.BezelHex, new Color(24, 29, 39));
    public Color BezelBorder => ParseHex(this.BezelBorderHex, new Color(45, 55, 72));
    public Color WindowBg => ParseHex(this.WindowBgHex, new Color(19, 25, 36));
    public Color WindowBorder => ParseHex(this.WindowBorderHex, new Color(43, 55, 80));
    public Color TitleBar => ParseHex(this.TitleBarHex, new Color(28, 37, 56));
    public Color Sidebar => ParseHex(this.SidebarHex, new Color(15, 21, 32));
    public Color CardBg => ParseHex(this.CardBgHex, new Color(26, 34, 51));
    public Color CardHover => ParseHex(this.CardHoverHex, new Color(36, 49, 74));
    public Color Taskbar => ParseHex(this.TaskbarHex, new Color(13, 18, 28));
    public Color TextPrimary => ParseHex(this.TextPrimaryHex, new Color(241, 245, 249));
    public Color TextMuted => ParseHex(this.TextMutedHex, new Color(148, 163, 184));
    public Color Success => ParseHex(this.SuccessHex, new Color(52, 211, 153));
    public Color Warning => ParseHex(this.WarningHex, new Color(251, 191, 36));
    public Color Danger => ParseHex(this.DangerHex, new Color(248, 113, 113));

    public static Color ParseHex(string hex, Color fallback)
    {
        if (string.IsNullOrWhiteSpace(hex))
            return fallback;

        string clean = hex.Trim().TrimStart('#');
        if (clean.Length == 6 &&
            int.TryParse(clean.Substring(0, 2), System.Globalization.NumberStyles.HexNumber, null, out int r) &&
            int.TryParse(clean.Substring(2, 2), System.Globalization.NumberStyles.HexNumber, null, out int g) &&
            int.TryParse(clean.Substring(4, 2), System.Globalization.NumberStyles.HexNumber, null, out int b))
        {
            return new Color(r, g, b);
        }

        if (clean.Length == 8 &&
            int.TryParse(clean.Substring(0, 2), System.Globalization.NumberStyles.HexNumber, null, out int r8) &&
            int.TryParse(clean.Substring(2, 2), System.Globalization.NumberStyles.HexNumber, null, out int g8) &&
            int.TryParse(clean.Substring(4, 2), System.Globalization.NumberStyles.HexNumber, null, out int b8) &&
            int.TryParse(clean.Substring(6, 2), System.Globalization.NumberStyles.HexNumber, null, out int a8))
        {
            return new Color(r8, g8, b8, a8);
        }

        return fallback;
    }
}
