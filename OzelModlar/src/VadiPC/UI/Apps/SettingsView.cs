using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using StardewValley;
using VadiPC.Config;

namespace VadiPC.UI.Apps;

public sealed class SettingsView : IOsAppView
{
    private static readonly (string Key, string LabelEn, string LabelTr)[] WallpaperOptions =
    {
        ("midnight_valley", "Midnight Valley", "Gece Vadisi"),
        ("obsidian_grid", "Obsidian Grid", "Obsidyen Izgara"),
        ("retro_teal", "Retro Teal", "Retro Turkuaz")
    };

    private static readonly (string Hex, string LabelEn, string LabelTr)[] AccentOptions =
    {
        ("#38BDF8", "Ice Blue", "Buz Mavi"),
        ("#34D399", "Emerald", "Zümrüt"),
        ("#A78BFA", "Neon Purple", "Mor Neon"),
        ("#FBBF24", "Amber Gold", "Kehribar")
    };

    private static readonly (int W, int H, string LabelEn, string LabelTr)[] SizeOptions =
    {
        (78, 78, "Medium (78%)", "Orta (%78)"),
        (92, 90, "Wide (92%)", "Geniş (%92)"),
        (97, 96, "Fullscreen (97%)", "Tam Ekran (%97)")
    };

    private readonly HotReloadManager HotReload;
    private readonly ModConfig ModConfig;
    private readonly Action<string, bool> Notify;
    private readonly Action DevGiveMoney;
    private readonly Action DevGiveComputers;
    private readonly Action DevSimulateNextDay;

    public string AppId => "settings";
    public string Title => Loc.Get("app.settings.title");
    public int IconIndex => OsThemeRenderer.IconSettings;
    public bool IsTextInputFocused => false;

    public SettingsView(
        HotReloadManager hotReload,
        ModConfig modConfig,
        Action<string, bool> notify,
        Action devGiveMoney,
        Action devGiveComputers,
        Action devSimulateNextDay)
    {
        this.HotReload = hotReload;
        this.ModConfig = modConfig;
        this.Notify = notify;
        this.DevGiveMoney = devGiveMoney;
        this.DevGiveComputers = devGiveComputers;
        this.DevSimulateNextDay = devSimulateNextDay;
    }

    public void OnOpened() { }
    public void OnHotReload() { }
    public void ReceiveTextInput(char character) { }
    public void ReceiveKeyPress(Keys key) { }
    public void ReceiveScrollWheel(int direction) { }
    public void HandleLeftClickHeld(Rectangle contentArea, int x, int y) { }
    public void HandleReleaseLeftClick(int x, int y) { }

    public void HandleLeftClick(Rectangle area, int x, int y)
    {
        Rectangle pad = new(area.X + 20, area.Y + 16, area.Width - 40, area.Height - 32);

        // Duvar kağıdı seçimi
        int wpY = pad.Y + 34;
        int wpW = (pad.Width - 24) / 3;
        for (int i = 0; i < WallpaperOptions.Length; i++)
        {
            Rectangle card = new(pad.X + i * (wpW + 12), wpY, wpW, 96);
            if (card.Contains(x, y))
            {
                this.HotReload.Theme.Wallpaper = WallpaperOptions[i].Key;
                this.HotReload.SaveTheme();
                string lbl = Loc.IsTurkish ? WallpaperOptions[i].LabelTr : WallpaperOptions[i].LabelEn;
                this.Notify(Loc.IsTurkish ? $"Duvar kağıdı değişti: {lbl}" : $"Wallpaper changed: {lbl}", true);
                Game1.playSound("smallSelect");
                return;
            }
        }

        // Vurgu rengi seçimi
        int accY = wpY + 140;
        int accW = (pad.Width - 36) / 4;
        for (int i = 0; i < AccentOptions.Length; i++)
        {
            Rectangle pill = new(pad.X + i * (accW + 12), accY, accW, 38);
            if (pill.Contains(x, y))
            {
                this.HotReload.Theme.AccentHex = AccentOptions[i].Hex;
                this.HotReload.SaveTheme();
                string lbl = Loc.IsTurkish ? AccentOptions[i].LabelTr : AccentOptions[i].LabelEn;
                this.Notify(Loc.IsTurkish ? $"Tema rengi güncellendi: {lbl}" : $"Accent color updated: {lbl}", true);
                Game1.playSound("smallSelect");
                return;
            }
        }

        // Monitör Boyutu seçimi
        int szY = accY + 72;
        int szW = (pad.Width - 24) / 3;
        for (int i = 0; i < SizeOptions.Length; i++)
        {
            Rectangle pill = new(pad.X + i * (szW + 12), szY, szW, 38);
            if (pill.Contains(x, y))
            {
                this.HotReload.Theme.ScreenWidthPercent = SizeOptions[i].W;
                this.HotReload.Theme.ScreenHeightPercent = SizeOptions[i].H;
                this.HotReload.SaveTheme();
                string lbl = Loc.IsTurkish ? SizeOptions[i].LabelTr : SizeOptions[i].LabelEn;
                this.Notify(Loc.IsTurkish ? $"Ekran boyutu: {lbl}" : $"Screen size: {lbl}", true);
                Game1.playSound("smallSelect");
                return;
            }
        }

        // Hot-Reload butonu
        int hrY = szY + 72;
        Rectangle reloadBtn = new(pad.X, hrY, 420, 40);
        if (reloadBtn.Contains(x, y))
        {
            this.HotReload.ReloadAll(notifyUser: true);
            this.Notify(Loc.IsTurkish ? "JSON ayarları ve PNG görselleri anında yenilendi!" : "JSON rules and PNG assets reloaded!", true);
            Game1.playSound("coin");
            return;
        }

        // Dev Test Araçları
        if (this.ModConfig.DevMode)
        {
            int devY = hrY + 84;
            int btnW = (pad.Width - 24) / 3;
            Rectangle bMoney = new(pad.X, devY, btnW, 40);
            Rectangle bPc = new(bMoney.Right + 12, devY, btnW, 40);
            Rectangle bDay = new(bPc.Right + 12, devY, btnW, 40);

            if (bMoney.Contains(x, y))
            {
                this.DevGiveMoney();
                Game1.playSound("coin");
                return;
            }
            if (bPc.Contains(x, y))
            {
                this.DevGiveComputers();
                Game1.playSound("pickUpItem");
                return;
            }
            if (bDay.Contains(x, y))
            {
                this.DevSimulateNextDay();
                Game1.playSound("newRecord");
            }
        }
    }

    public void Draw(SpriteBatch b, Rectangle area, int mouseX, int mouseY)
    {
        PcThemeConfig theme = this.HotReload.Theme;
        Rectangle pad = new(area.X + 20, area.Y + 16, area.Width - 40, area.Height - 32);

        // 1. Duvar Kağıtları
        OsThemeRenderer.DrawText(b, Game1.smallFont, Loc.Get("settings.wallpaper"), new Vector2(pad.X, pad.Y), theme.TextPrimary, 1f);
        int wpY = pad.Y + 34;
        int wpW = (pad.Width - 24) / 3;
        for (int i = 0; i < WallpaperOptions.Length; i++)
        {
            var opt = WallpaperOptions[i];
            bool selected = theme.Wallpaper.Equals(opt.Key, StringComparison.OrdinalIgnoreCase);
            Rectangle card = new(pad.X + i * (wpW + 12), wpY, wpW, 96);
            OsThemeRenderer.DrawPanel(b, card, theme.CardBg, selected ? theme.Accent : theme.WindowBorder, selected ? 2 : 1);

            Rectangle preview = new(card.X + 6, card.Y + 6, card.Width - 12, 58);
            if (this.HotReload.Wallpapers.TryGetValue(opt.Key, out var wpTex))
                b.Draw(wpTex, preview, Color.White);
            else
                OsThemeRenderer.DrawRect(b, preview, theme.Sidebar);

            OsThemeRenderer.DrawTextTruncated(b, Game1.smallFont, Loc.IsTurkish ? opt.LabelTr : opt.LabelEn, new Vector2(card.X + 10, preview.Bottom + 4), card.Width - 20, selected ? theme.Accent : theme.TextPrimary, 1f);
        }

        // 2. Vurgu Renkleri
        int accY = wpY + 110;
        OsThemeRenderer.DrawText(b, Game1.smallFont, Loc.Get("settings.accent"), new Vector2(pad.X, accY), theme.TextPrimary, 1f);
        accY += 30;
        int accW = (pad.Width - 36) / 4;
        for (int i = 0; i < AccentOptions.Length; i++)
        {
            var opt = AccentOptions[i];
            Color swatch = PcThemeConfig.ParseHex(opt.Hex, Color.Cyan);
            bool selected = theme.AccentHex.Equals(opt.Hex, StringComparison.OrdinalIgnoreCase);
            Rectangle pill = new(pad.X + i * (accW + 12), accY, accW, 38);
            OsThemeRenderer.DrawPanel(b, pill, selected ? swatch * 0.28f : theme.CardBg, selected ? swatch : theme.WindowBorder, selected ? 2 : 1);
            OsThemeRenderer.DrawRect(b, new Rectangle(pill.X + 10, pill.Y + 11, 16, 16), swatch);
            OsThemeRenderer.DrawTextTruncated(b, Game1.smallFont, Loc.IsTurkish ? opt.LabelTr : opt.LabelEn, new Vector2(pill.X + 34, pill.Y + 6), pill.Width - 42, theme.TextPrimary, 1f);
        }

        // 3. Monitör Ekran Boyutu
        int szLabelY = accY + 46;
        OsThemeRenderer.DrawText(b, Game1.smallFont, Loc.Get("settings.size"), new Vector2(pad.X, szLabelY), theme.TextPrimary, 1f);
        int szY = accY + 72;
        int szW = (pad.Width - 24) / 3;
        for (int i = 0; i < SizeOptions.Length; i++)
        {
            var opt = SizeOptions[i];
            bool selected = theme.ScreenWidthPercent == opt.W;
            Rectangle pill = new(pad.X + i * (szW + 12), szY, szW, 38);
            OsThemeRenderer.DrawButton(b, pill, Loc.IsTurkish ? opt.LabelTr : opt.LabelEn, selected ? theme.Accent * 0.28f : theme.CardBg, theme.CardHover, selected ? theme.Accent : theme.WindowBorder, selected ? theme.TextPrimary : theme.TextMuted, mouseX, mouseY, 1f, selected);
        }

        // 4. Hot-Reload Kontrolü
        int hrLabelY = szY + 46;
        OsThemeRenderer.DrawText(b, Game1.smallFont, Loc.Get("settings.hotreload"), new Vector2(pad.X, hrLabelY), theme.TextPrimary, 1f);
        int hrY = szY + 72;
        Rectangle reloadBtn = new(pad.X, hrY, 420, 40);
        OsThemeRenderer.DrawButton(b, reloadBtn, Loc.Get("settings.hotreload.btn"), theme.Success * 0.25f, theme.Success * 0.45f, theme.Success, theme.TextPrimary, mouseX, mouseY, 1f);
        OsThemeRenderer.DrawTextTruncated(b, Game1.smallFont, Loc.Get("settings.hotreload.hint"), new Vector2(reloadBtn.Right + 14, reloadBtn.Y + 8), pad.Right - (reloadBtn.Right + 14), theme.TextMuted, 1f);

        // 5. Dev Test Araçları
        if (this.ModConfig.DevMode)
        {
            int devY = hrY + 84;
            OsThemeRenderer.DrawText(b, Game1.smallFont, Loc.Get("settings.dev.title"), new Vector2(pad.X, devY - 28), theme.Warning, 1f);
            int btnW = (pad.Width - 24) / 3;
            OsThemeRenderer.DrawButton(b, new Rectangle(pad.X, devY, btnW, 40), Loc.Get("settings.dev.money"), theme.Warning * 0.22f, theme.Warning * 0.42f, theme.Warning, theme.TextPrimary, mouseX, mouseY, 1f);
            OsThemeRenderer.DrawButton(b, new Rectangle(pad.X + btnW + 12, devY, btnW, 40), Loc.Get("settings.dev.pcs"), theme.Accent * 0.22f, theme.Accent * 0.42f, theme.Accent, theme.TextPrimary, mouseX, mouseY, 1f);
            OsThemeRenderer.DrawButton(b, new Rectangle(pad.X + (btnW + 12) * 2, devY, btnW, 40), Loc.Get("settings.dev.nextday"), theme.Success * 0.22f, theme.Success * 0.42f, theme.Success, theme.TextPrimary, mouseX, mouseY, 1f);
        }
    }
}
