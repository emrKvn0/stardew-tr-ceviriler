using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using StardewValley;
using StardewValley.Menus;
using VadiPC.Config;
using VadiPC.Services;
using VadiPC.UI.Apps;

namespace VadiPC.UI;

public sealed class VadiOsMenu : MenuWithInventory
{
    private readonly HotReloadManager HotReload;
    private readonly ShopScannerService MarketService;
    private readonly BankService BankService;
    private readonly FarmInventoryService FarmService;
    private readonly StockMarketService BorsaService;
    private readonly CropProfitService CropProfitService;
    private readonly SocialRadarService SocialRadarService;
    private readonly MailNoteService MailNoteService;
    private readonly SaveStateService SaveService;

    private readonly VadiMarketView MarketView;
    private readonly List<(IOsAppView App, string ShortName)> AppEntries = new();
    private readonly HashSet<string> OpenAppIds = new(StringComparer.OrdinalIgnoreCase);
    private string? ActiveAppId;
    private bool StartMenuOpen;

    private string ToastMessage = "";
    private bool ToastPositive = true;
    private double ToastTimerSeconds;

    private Rectangle MonitorRect;
    private Rectangle ScreenRect;
    private Rectangle DesktopRect;
    private Rectangle TaskbarRect;
    private Rectangle WindowRect;
    private Rectangle TitleBarRect;
    private Rectangle WindowContentRect;
    private Rectangle PowerBtnRect;

    public VadiOsMenu(
        HotReloadManager hotReload,
        ModConfig modConfig,
        ShopScannerService marketService,
        BankService bankService,
        FarmInventoryService farmService,
        StockMarketService borsaService,
        CropProfitService cropProfitService,
        SocialRadarService socialRadarService,
        MailNoteService mailNoteService,
        SaveStateService saveService,
        Action devGiveMoney,
        Action devGiveComputers,
        Action devSimulateNextDay)
        : base(okButton: false, trashCan: false)
    {
        this.HotReload = hotReload;
        this.MarketService = marketService;
        this.BankService = bankService;
        this.FarmService = farmService;
        this.BorsaService = borsaService;
        this.CropProfitService = cropProfitService;
        this.SocialRadarService = socialRadarService;
        this.MailNoteService = mailNoteService;
        this.SaveService = saveService;

        this.MarketView = new VadiMarketView(marketService, saveService, hotReload, this.ShowToast);

        this.AppEntries.Add((this.MarketView, "app.market.short"));
        this.AppEntries.Add((new VadiBankView(bankService, hotReload, this.ShowToast), "app.bank.short"));
        this.AppEntries.Add((new FarmMonitorView(farmService, marketService, hotReload, this.ShowToast, this.NavigateToMarket), "app.farm.short"));
        this.AppEntries.Add((new VadiBorsaView(borsaService, cropProfitService, hotReload, this.ShowToast, this.NavigateToMarket), "app.borsa.short"));
        this.AppEntries.Add((new VadiNetView(socialRadarService, hotReload, this.ShowToast), "app.vadinet.short"));
        this.AppEntries.Add((new VadiRadarView(socialRadarService, hotReload, this.ShowToast), "app.radar.short"));
        this.AppEntries.Add((new VadiMailView(mailNoteService, hotReload, this.ShowToast), "app.mail.short"));
        this.AppEntries.Add((new VadiNotView(mailNoteService, farmService, hotReload, this.ShowToast), "app.notes.short"));
        this.AppEntries.Add((new VadiMuzikView(hotReload, this.ShowToast), "app.music.short"));
        this.AppEntries.Add((new VadiArcadeView(saveService, hotReload, this.ShowToast, () => this.exitThisMenu()), "app.arcade.short"));
        this.AppEntries.Add((new SettingsView(hotReload, modConfig, this.ShowToast, devGiveMoney, devGiveComputers, devSimulateNextDay), "app.settings.short"));

        this.HotReload.Reloaded += this.OnHotReloaded;
        if (Game1.game1?.Window is not null)
            Game1.game1.Window.TextInput += this.OnWindowTextInput;

        this.RecalculateLayout();
        this.MarketService.RefreshCatalog();
        this.FarmService.RefreshAll();
        this.BorsaService.EnsureInitialized();
        this.MailNoteService.EnsureWelcomeMail();
        Game1.playSound("bigSelect");
    }

    private void NavigateToMarket(string? searchQuery, bool openCart)
    {
        this.StartMenuOpen = false;
        this.OpenAppIds.Add(this.MarketView.AppId);
        this.ActiveAppId = this.MarketView.AppId;

        if (openCart)
            this.MarketView.JumpToCart();
        else if (!string.IsNullOrWhiteSpace(searchQuery))
            this.MarketView.JumpToSearch(searchQuery);
        else
            this.MarketView.OnOpened();

        Game1.playSound("smallSelect");
    }

    private void RecalculateLayout()
    {
        int vw = Game1.uiViewport.Width;
        int vh = Game1.uiViewport.Height;

        float wRatio = Math.Clamp(this.HotReload.Theme.ScreenWidthPercent, 65, 98) / 100f;
        float hRatio = Math.Clamp(this.HotReload.Theme.ScreenHeightPercent, 65, 98) / 100f;

        int monW = Math.Clamp((int)(vw * wRatio), 860, vw - 24);
        int monH = Math.Clamp((int)(vh * hRatio), 560, vh - 20);

        this.xPositionOnScreen = (vw - monW) / 2;
        this.yPositionOnScreen = (vh - monH) / 2;
        this.width = monW;
        this.height = monH;

        this.MonitorRect = new Rectangle(this.xPositionOnScreen, this.yPositionOnScreen, monW, monH);

        int bezelSide = 16;
        int bezelTop = 16;
        int bezelChin = 42;
        this.ScreenRect = new Rectangle(
            this.MonitorRect.X + bezelSide,
            this.MonitorRect.Y + bezelTop,
            this.MonitorRect.Width - bezelSide * 2,
            this.MonitorRect.Height - bezelTop - bezelChin);

        int tbH = Math.Clamp(this.HotReload.Theme.TaskbarHeight, 48, 60);
        this.TaskbarRect = new Rectangle(this.ScreenRect.X, this.ScreenRect.Bottom - tbH, this.ScreenRect.Width, tbH);
        this.DesktopRect = new Rectangle(this.ScreenRect.X, this.ScreenRect.Y, this.ScreenRect.Width, this.ScreenRect.Height - tbH);

        // Sol 2 sütunlu ferah masaüstü uygulama şeridi (EN/TR tam uygulama adları kesilmeden sığar)
        int railWidth = 368;
        int winX = this.DesktopRect.X + railWidth;
        int winY = this.DesktopRect.Y + 12;
        int winW = this.DesktopRect.Width - railWidth - 14;
        int winH = this.DesktopRect.Height - 24;
        this.WindowRect = new Rectangle(winX, winY, winW, winH);
        this.TitleBarRect = new Rectangle(winX, winY, winW, 40);
        this.WindowContentRect = new Rectangle(winX, winY + 40, winW, winH - 40);

        this.PowerBtnRect = new Rectangle(this.MonitorRect.Right - 48, this.ScreenRect.Bottom + 7, 28, 28);
    }

    public override void gameWindowSizeChanged(Rectangle oldBounds, Rectangle newBounds)
    {
        this.RecalculateLayout();
    }

    private void OnHotReloaded()
    {
        this.RecalculateLayout();
        foreach (var (app, _) in this.AppEntries)
            app.OnHotReload();
    }

    private void OnWindowTextInput(object? sender, TextInputEventArgs e)
    {
        var active = this.GetActiveApp();
        if (active is not null && active.IsTextInputFocused)
            active.ReceiveTextInput(e.Character);
    }

    protected override void cleanupBeforeExit()
    {
        base.cleanupBeforeExit();
        this.HotReload.Reloaded -= this.OnHotReloaded;
        if (Game1.game1?.Window is not null)
            Game1.game1.Window.TextInput -= this.OnWindowTextInput;
    }

    public void ShowToast(string message, bool positive)
    {
        this.ToastMessage = message;
        this.ToastPositive = positive;
        this.ToastTimerSeconds = 3.5;
    }

    private IOsAppView? GetActiveApp()
    {
        if (string.IsNullOrEmpty(this.ActiveAppId))
            return null;
        return this.AppEntries.FirstOrDefault(a => a.App.AppId.Equals(this.ActiveAppId, StringComparison.OrdinalIgnoreCase)).App;
    }

    private void OpenOrFocusApp(string appId)
    {
        this.StartMenuOpen = false;
        this.OpenAppIds.Add(appId);
        this.ActiveAppId = appId;
        this.GetActiveApp()?.OnOpened();
        Game1.playSound("smallSelect");
    }

    private void CloseApp(string appId)
    {
        this.OpenAppIds.Remove(appId);
        if (this.ActiveAppId == appId)
            this.ActiveAppId = this.OpenAppIds.LastOrDefault();
        Game1.playSound("bigDeSelect");
    }

    public override void performHoverAction(int x, int y)
    {
        var active = this.GetActiveApp();
        this.hoveredItem = (!this.StartMenuOpen && active is not null && this.WindowContentRect.Contains(x, y))
            ? active.GetHoveredItem()
            : null;
    }

    public override void update(GameTime time)
    {
        if (this.ToastTimerSeconds > 0)
            this.ToastTimerSeconds = Math.Max(0, this.ToastTimerSeconds - time.ElapsedGameTime.TotalSeconds);

        this.GetActiveApp()?.Update(time);
    }

    public override void receiveKeyPress(Keys key)
    {
        var active = this.GetActiveApp();
        if (active is not null && active.IsTextInputFocused)
        {
            if (key == Keys.Escape || key == Keys.Enter || key == Keys.Back)
                active.ReceiveKeyPress(key);
            return;
        }

        if (key == Keys.Escape)
        {
            if (this.StartMenuOpen)
            {
                this.StartMenuOpen = false;
                return;
            }
            this.exitThisMenu();
            return;
        }

        active?.ReceiveKeyPress(key);
    }

    public override void receiveScrollWheelAction(int direction)
    {
        this.GetActiveApp()?.ReceiveScrollWheel(direction);
    }

    public override void leftClickHeld(int x, int y)
    {
        this.GetActiveApp()?.HandleLeftClickHeld(this.WindowContentRect, x, y);
    }

    public override void releaseLeftClick(int x, int y)
    {
        this.GetActiveApp()?.HandleReleaseLeftClick(x, y);
    }

    public override void receiveRightClick(int x, int y, bool playSound = true)
    {
        var active = this.GetActiveApp();
        if (active is not null && this.WindowContentRect.Contains(x, y))
            active.HandleRightClick(this.WindowContentRect, x, y);
    }

    public override void receiveLeftClick(int x, int y, bool playSound = true)
    {
        if (this.PowerBtnRect.Contains(x, y))
        {
            this.exitThisMenu();
            return;
        }

        if (this.StartMenuOpen)
        {
            Rectangle startPopup = this.GetStartMenuRect();
            if (startPopup.Contains(x, y))
            {
                this.HandleStartMenuClick(startPopup, x, y);
                return;
            }
            this.StartMenuOpen = false;
        }

        if (this.TaskbarRect.Contains(x, y))
        {
            this.HandleTaskbarClick(x, y);
            return;
        }

        for (int i = 0; i < this.AppEntries.Count; i++)
        {
            Rectangle iconRect = this.GetDesktopShortcutRect(i);
            if (iconRect.Contains(x, y))
            {
                this.OpenOrFocusApp(this.AppEntries[i].App.AppId);
                return;
            }
        }

        var active = this.GetActiveApp();
        if (active is not null && this.WindowRect.Contains(x, y))
        {
            Rectangle closeBtn = new(this.TitleBarRect.Right - 36, this.TitleBarRect.Y + 6, 28, 26);
            Rectangle minBtn = new(closeBtn.X - 34, this.TitleBarRect.Y + 6, 28, 26);

            if (closeBtn.Contains(x, y))
            {
                this.CloseApp(active.AppId);
                return;
            }
            if (minBtn.Contains(x, y))
            {
                this.ActiveAppId = null;
                Game1.playSound("smallSelect");
                return;
            }

            if (this.WindowContentRect.Contains(x, y))
                active.HandleLeftClick(this.WindowContentRect, x, y);
        }
    }

    private void HandleTaskbarClick(int x, int y)
    {
        Rectangle startBtn = new(this.TaskbarRect.X + 8, this.TaskbarRect.Y + 6, 168, this.TaskbarRect.Height - 12);
        if (startBtn.Contains(x, y))
        {
            this.StartMenuOpen = !this.StartMenuOpen;
            Game1.playSound("smallSelect");
            return;
        }

        int tx = startBtn.Right + 10;
        int maxTabRight = this.TaskbarRect.Right - 360;
        foreach (var (app, _) in this.AppEntries)
        {
            if (!this.OpenAppIds.Contains(app.AppId))
                continue;
            if (tx + 128 > maxTabRight)
                break;

            Rectangle tab = new(tx, this.TaskbarRect.Y + 6, 184, this.TaskbarRect.Height - 12);
            if (tab.Contains(x, y))
            {
                if (this.ActiveAppId == app.AppId)
                    this.ActiveAppId = null;
                else
                    this.OpenOrFocusApp(app.AppId);
                return;
            }
            tx += 190;
        }
    }

    private void HandleStartMenuClick(Rectangle popup, int x, int y)
    {
        int colW = (popup.Width - 28) / 2;
        for (int i = 0; i < this.AppEntries.Count; i++)
        {
            Rectangle btn = new(popup.X + 10 + (i % 2) * (colW + 8), popup.Y + 46 + (i / 2) * 42, colW, 36);
            if (btn.Contains(x, y))
            {
                this.OpenOrFocusApp(this.AppEntries[i].App.AppId);
                return;
            }
        }

        Rectangle reloadBtn = new(popup.X + 10, popup.Bottom - 44, colW, 34);
        Rectangle shutBtn = new(reloadBtn.Right + 8, popup.Bottom - 44, colW, 34);
        if (reloadBtn.Contains(x, y))
        {
            this.StartMenuOpen = false;
            this.HotReload.ReloadAll(notifyUser: true);
            this.ShowToast("Hot-Reload tamamlandı!", true);
            Game1.playSound("coin");
            return;
        }
        if (shutBtn.Contains(x, y))
            this.exitThisMenu();
    }

    private Rectangle GetDesktopShortcutRect(int index)
    {
        int rowsPerCol = 6;
        int col = index / rowsPerCol;
        int row = index % rowsPerCol;
        int slotH = Math.Min(90, (this.DesktopRect.Height - 16) / rowsPerCol);
        return new Rectangle(this.DesktopRect.X + 8 + col * 178, this.DesktopRect.Y + 8 + row * slotH, 174, slotH - 4);
    }

    private Rectangle GetStartMenuRect()
    {
        int rows = (this.AppEntries.Count + 1) / 2;
        int h = 48 + rows * 42 + 56;
        return new Rectangle(this.TaskbarRect.X + 8, this.TaskbarRect.Y - h - 6, 412, h);
    }

    public override void draw(SpriteBatch b)
    {
        PcThemeConfig theme = this.HotReload.Theme;
        int mx = Game1.getMouseX();
        int my = Game1.getMouseY();

        OsThemeRenderer.DrawRect(b, new Rectangle(0, 0, Game1.uiViewport.Width, Game1.uiViewport.Height), Color.Black * 0.64f);

        // 1. Fiziksel Monitör Kasası (Bezel)
        OsThemeRenderer.DrawPanel(b, this.MonitorRect, theme.Bezel, theme.BezelBorder, 3, shadow: true);
        OsThemeRenderer.DrawBorder(b, new Rectangle(this.ScreenRect.X - 2, this.ScreenRect.Y - 2, this.ScreenRect.Width + 4, this.ScreenRect.Height + 4), Color.Black * 0.85f, 2);

        string brand = Loc.Get("os.bezel");
        Vector2 brandSize = Game1.smallFont.MeasureString(OsThemeRenderer.SanitizeForFont(Game1.smallFont, brand));
        OsThemeRenderer.DrawText(b, Game1.smallFont, brand, new Vector2(this.MonitorRect.Center.X - brandSize.X / 2f, this.ScreenRect.Bottom + 8), theme.TextMuted * 0.9f, 1f);

        OsThemeRenderer.DrawRect(b, new Rectangle(this.PowerBtnRect.X - 18, this.PowerBtnRect.Y + 10, 8, 8), theme.Success);
        OsThemeRenderer.DrawBorder(b, new Rectangle(this.PowerBtnRect.X - 19, this.PowerBtnRect.Y + 9, 10, 10), theme.Success * 0.4f, 1);

        bool pHover = this.PowerBtnRect.Contains(mx, my);
        OsThemeRenderer.DrawPanel(b, this.PowerBtnRect, pHover ? theme.Danger * 0.35f : theme.Sidebar, pHover ? theme.Danger : theme.BezelBorder, 1);
        OsThemeRenderer.DrawIcon(b, this.HotReload.IconsTexture, OsThemeRenderer.IconPower, new Rectangle(this.PowerBtnRect.X + 4, this.PowerBtnRect.Y + 4, 20, 20));

        // 2. Masaüstü Duvar Kağıdı
        Texture2D? wp = this.HotReload.GetActiveWallpaper();
        if (wp is not null)
            b.Draw(wp, this.ScreenRect, Color.White);
        else
            OsThemeRenderer.DrawRect(b, this.ScreenRect, new Color(16, 24, 42));

        OsThemeRenderer.DrawRect(b, this.DesktopRect, Color.Black * 0.14f);

        // 3. Masaüstü Kısayol İkonları (11 Uygulama, 2 Sütun)
        for (int i = 0; i < this.AppEntries.Count; i++)
        {
            var (app, shortName) = this.AppEntries[i];
            Rectangle slot = this.GetDesktopShortcutRect(i);
            bool hovered = slot.Contains(mx, my);
            bool active = this.ActiveAppId == app.AppId;

            if (hovered || active)
                OsThemeRenderer.DrawPanel(b, slot, (active ? theme.Accent : Color.White) * 0.18f, active ? theme.Accent * 0.85f : Color.White * 0.35f, 1);

            int icSz = slot.Height < 74 ? 38 : 44;
            Rectangle iconRect = new(slot.Center.X - icSz / 2, slot.Y + 4, icSz, icSz);
            OsThemeRenderer.DrawIcon(b, this.HotReload.IconsTexture, app.IconIndex, iconRect);

            if (app.AppId == "market" && this.MarketService.ClaimableTotalCount > 0)
                OsThemeRenderer.DrawBadge(b, new Rectangle(iconRect.Right - 14, iconRect.Y - 2, 22, 18), this.MarketService.ClaimableTotalCount.ToString(), theme.Success, Color.Black, 0.56f);
            else if (app.AppId == "farm" && this.FarmService.AlertCount > 0)
                OsThemeRenderer.DrawBadge(b, new Rectangle(iconRect.Right - 14, iconRect.Y - 2, 22, 18), this.FarmService.AlertCount.ToString(), theme.Danger, Color.White, 0.56f);
            else if (app.AppId == "mail" && this.MailNoteService.UnreadMailCount > 0)
                OsThemeRenderer.DrawBadge(b, new Rectangle(iconRect.Right - 14, iconRect.Y - 2, 22, 18), this.MailNoteService.UnreadMailCount.ToString(), theme.Accent, Color.Black, 0.56f);

            string safeLbl = OsThemeRenderer.SanitizeForFont(Game1.smallFont, Loc.Get(shortName));
            float lblEff = OsThemeRenderer.NormalizeTextScale(0.58f);
            float lw = Game1.smallFont.MeasureString(safeLbl).X * lblEff;
            if (lw > slot.Width - 2)
                OsThemeRenderer.DrawTextTruncated(b, Game1.smallFont, safeLbl, new Vector2(slot.X + 2, iconRect.Bottom + 2), slot.Width - 4, Color.White, 0.58f, shadow: true);
            else
                OsThemeRenderer.DrawText(b, Game1.smallFont, safeLbl, new Vector2(slot.Center.X - lw / 2f, iconRect.Bottom + 2), Color.White, 0.58f, shadow: true);
        }

        var activeApp = this.GetActiveApp();
        if (activeApp is null)
        {
            this.DrawDesktopWelcomeWidget(b, theme);
        }
        else
        {
            // 4. Açık Uygulama Penceresi
            OsThemeRenderer.DrawPanel(b, this.WindowRect, theme.WindowBg, theme.WindowBorder, 2, shadow: true);

            OsThemeRenderer.DrawRect(b, this.TitleBarRect, theme.TitleBar);
            OsThemeRenderer.DrawRect(b, new Rectangle(this.TitleBarRect.X, this.TitleBarRect.Bottom - 1, this.TitleBarRect.Width, 1), theme.WindowBorder);
            OsThemeRenderer.DrawIcon(b, this.HotReload.IconsTexture, activeApp.IconIndex, new Rectangle(this.TitleBarRect.X + 8, this.TitleBarRect.Y + 6, 26, 26));
            OsThemeRenderer.DrawText(b, Game1.smallFont, activeApp.Title, new Vector2(this.TitleBarRect.X + 42, this.TitleBarRect.Y + 9), theme.TextPrimary, 0.80f);

            Rectangle closeBtn = new(this.TitleBarRect.Right - 36, this.TitleBarRect.Y + 6, 28, 26);
            Rectangle minBtn = new(closeBtn.X - 34, this.TitleBarRect.Y + 6, 28, 26);
            OsThemeRenderer.DrawButton(b, minBtn, "-", theme.CardBg, theme.CardHover, theme.WindowBorder, theme.TextPrimary, mx, my, 0.82f);
            OsThemeRenderer.DrawButton(b, closeBtn, "X", theme.CardBg, theme.Danger * 0.65f, theme.Danger * 0.65f, theme.TextPrimary, mx, my, 0.72f);

            activeApp.Draw(b, this.WindowContentRect, mx, my);
        }

        this.DrawTaskbar(b, mx, my, theme);

        if (this.StartMenuOpen)
            this.DrawStartMenu(b, mx, my, theme);

        if (this.ToastTimerSeconds > 0 && !string.IsNullOrEmpty(this.ToastMessage))
        {
            Color border = this.ToastPositive ? theme.Success : theme.Danger;
            string safeToast = OsThemeRenderer.SanitizeForFont(Game1.smallFont, this.ToastMessage);
            int maxToastW = Math.Max(360, this.ScreenRect.Width - 60);
            float measuredW = Game1.smallFont.MeasureString(safeToast).X;
            int toastW = Math.Clamp((int)Math.Ceiling(measuredW) + 34, 320, maxToastW);
            var lines = OsThemeRenderer.WrapLines(Game1.smallFont, safeToast, toastW - 28, 1f);
            int lineCount = Math.Clamp(lines.Count, 1, 3);
            int toastH = 18 + lineCount * 28;
            Rectangle toastRect = new(this.ScreenRect.Right - toastW - 16, this.TaskbarRect.Y - toastH - 12, toastW, toastH);
            OsThemeRenderer.DrawPanel(b, toastRect, theme.TitleBar * 0.96f, border, 2, shadow: true);
            OsThemeRenderer.DrawRect(b, new Rectangle(toastRect.X, toastRect.Y, 5, toastRect.Height), border);
            for (int li = 0; li < lineCount; li++)
                OsThemeRenderer.DrawText(b, Game1.smallFont, lines[li], new Vector2(toastRect.X + 14, toastRect.Y + 8 + li * 28), theme.TextPrimary, 1f);
        }

        // Lookup Anything (F1) & UI Info Suite 2 uyumluluğu: MenuWithInventory.hoveredItem güncel tutulur
        this.hoveredItem = (!this.StartMenuOpen && activeApp is not null && this.WindowContentRect.Contains(mx, my))
            ? activeApp.GetHoveredItem()
            : null;

        if (!this.StartMenuOpen && activeApp is not null)
            activeApp.DrawOverlay(b, this.WindowContentRect, mx, my);

        this.drawMouse(b);
    }

    private void DrawDesktopWelcomeWidget(SpriteBatch b, PcThemeConfig theme)
    {
        Rectangle card = new(this.DesktopRect.Right - 460, this.DesktopRect.Y + 20, 440, 266);
        OsThemeRenderer.DrawPanel(b, card, theme.Taskbar * 0.90f, theme.Accent * 0.60f, 1, shadow: true);
        OsThemeRenderer.DrawRect(b, new Rectangle(card.X, card.Y, card.Width, 3), theme.Accent);

        int maxW = card.Width - 28;
        OsThemeRenderer.DrawTextTruncated(b, Game1.smallFont, Loc.Get("os.welcome.title"), new Vector2(card.X + 14, card.Y + 12), maxW, theme.TextPrimary, 1f);
        OsThemeRenderer.DrawTextTruncated(b, Game1.smallFont, Loc.DateLabel(), new Vector2(card.X + 14, card.Y + 42), maxW, theme.Accent, 1f);
        OsThemeRenderer.DrawTextTruncated(b, Game1.smallFont, Loc.Get("os.wallet", new { val = Loc.FormatGold(Game1.player.Money) }), new Vector2(card.X + 14, card.Y + 72), maxW, theme.Warning, 1f);
        OsThemeRenderer.DrawTextTruncated(b, Game1.smallFont, Loc.Get("os.deposit", new { val = Loc.FormatGold(this.BankService.State.BankBalance) }), new Vector2(card.X + 14, card.Y + 100), maxW, theme.Success, 1f);
        OsThemeRenderer.DrawTextTruncated(b, Game1.smallFont, Loc.Get("os.portfolio", new { val = Loc.FormatGold(this.BorsaService.TotalPortfolioValue) }), new Vector2(card.X + 14, card.Y + 128), maxW, theme.Accent, 1f);

        int alerts = this.FarmService.AlertCount;
        OsThemeRenderer.DrawTextTruncated(b, Game1.smallFont, alerts > 0 ? Loc.Get("os.alerts.urgent", new { count = alerts }) : Loc.Get("os.alerts.ok"), new Vector2(card.X + 14, card.Y + 162), maxW, alerts > 0 ? theme.Danger : theme.Success, 1f);

        int unread = this.MailNoteService.UnreadMailCount;
        OsThemeRenderer.DrawTextTruncated(b, Game1.smallFont, unread > 0 ? Loc.Get("os.mail.unread", new { count = unread }) : Loc.Get("os.mail.none"), new Vector2(card.X + 14, card.Y + 192), maxW, unread > 0 ? theme.Accent : theme.TextMuted, 1f);

        string cargoInfo = this.MarketService.ClaimableTotalCount > 0
            ? Loc.Get("os.cargo.ready", new { count = this.MarketService.ClaimableTotalCount })
            : Loc.Get("os.status.line", new { ready = this.FarmService.Stats.TotalMachinesReady, tasks = this.MailNoteService.State.Notes.Count(n => !n.IsDone) });
        OsThemeRenderer.DrawTextTruncated(b, Game1.smallFont, cargoInfo, new Vector2(card.X + 14, card.Y + 224), maxW, this.MarketService.ClaimableTotalCount > 0 ? theme.Success : theme.TextMuted, 1f);
    }

    private void DrawTaskbar(SpriteBatch b, int mx, int my, PcThemeConfig theme)
    {
        OsThemeRenderer.DrawRect(b, this.TaskbarRect, theme.Taskbar * 0.95f);
        OsThemeRenderer.DrawRect(b, new Rectangle(this.TaskbarRect.X, this.TaskbarRect.Y, this.TaskbarRect.Width, 1), theme.Accent * 0.55f);

        Rectangle startBtn = new(this.TaskbarRect.X + 8, this.TaskbarRect.Y + 6, 168, this.TaskbarRect.Height - 12);
        bool startHover = startBtn.Contains(mx, my) || this.StartMenuOpen;
        OsThemeRenderer.DrawPanel(b, startBtn, startHover ? theme.Accent * 0.28f : theme.CardBg, startHover ? theme.Accent : theme.WindowBorder, 1);
        OsThemeRenderer.DrawIcon(b, this.HotReload.IconsTexture, OsThemeRenderer.IconLogo, new Rectangle(startBtn.X + 8, startBtn.Y + (startBtn.Height - 24) / 2, 24, 24));
        OsThemeRenderer.DrawText(b, Game1.smallFont, Loc.Get("os.start.btn"), new Vector2(startBtn.X + 40, startBtn.Y + (startBtn.Height - 26) / 2), theme.TextPrimary, 1f);

        int tx = startBtn.Right + 10;
        int maxTabRight = this.TaskbarRect.Right - 360;
        foreach (var (app, shortName) in this.AppEntries)
        {
            if (!this.OpenAppIds.Contains(app.AppId))
                continue;
            if (tx + 128 > maxTabRight)
                break;

            bool isActive = this.ActiveAppId == app.AppId;
            Rectangle tab = new(tx, this.TaskbarRect.Y + 6, 184, this.TaskbarRect.Height - 12);
            bool th = tab.Contains(mx, my);
            OsThemeRenderer.DrawPanel(b, tab, isActive ? theme.CardHover : (th ? theme.CardBg : theme.Sidebar), isActive ? theme.Accent : theme.WindowBorder, 1);
            if (isActive)
                OsThemeRenderer.DrawRect(b, new Rectangle(tab.X + 2, tab.Bottom - 3, tab.Width - 4, 3), theme.Accent);

            OsThemeRenderer.DrawIcon(b, this.HotReload.IconsTexture, app.IconIndex, new Rectangle(tab.X + 6, tab.Y + (tab.Height - 24) / 2, 24, 24));
            OsThemeRenderer.DrawTextTruncated(b, Game1.smallFont, Loc.Get(shortName), new Vector2(tab.X + 36, tab.Y + (tab.Height - 26) / 2), tab.Width - 42, theme.TextPrimary, 1f);
            tx += 190;
        }

        int hours = Game1.timeOfDay / 100;
        int mins = Game1.timeOfDay % 100;
        string clockText = $"{hours:00}:{mins:00}";
        string walletText = Loc.FormatGold(Game1.player.Money);
        Color luckColor = Game1.player.DailyLuck >= 0.04 ? theme.Success : (Game1.player.DailyLuck <= -0.04 ? theme.Danger : theme.Warning);

        Rectangle tray = new(this.TaskbarRect.Right - 356, this.TaskbarRect.Y + 6, 348, this.TaskbarRect.Height - 12);
        OsThemeRenderer.DrawPanel(b, tray, theme.Sidebar, theme.WindowBorder, 1);

        int textY = tray.Y + (tray.Height - 26) / 2;
        OsThemeRenderer.DrawRect(b, new Rectangle(tray.X + 10, tray.Y + (tray.Height - 10) / 2, 10, 10), luckColor);
        OsThemeRenderer.DrawText(b, Game1.smallFont, walletText, new Vector2(tray.X + 28, textY), theme.Warning, 1f);
        OsThemeRenderer.DrawRect(b, new Rectangle(tray.Right - 142, tray.Y + 6, 1, tray.Height - 12), theme.WindowBorder);
        OsThemeRenderer.DrawText(b, Game1.smallFont, clockText, new Vector2(tray.Right - 132, textY), theme.TextPrimary, 1f);
        OsThemeRenderer.DrawTextRightAligned(b, Game1.smallFont, Loc.Get("date.shortday", new { day = Game1.dayOfMonth }), tray.Right - 10, textY, theme.Accent, 1f);
    }

    private void DrawStartMenu(SpriteBatch b, int mx, int my, PcThemeConfig theme)
    {
        Rectangle popup = this.GetStartMenuRect();
        OsThemeRenderer.DrawPanel(b, popup, theme.TitleBar, theme.Accent * 0.75f, 2, shadow: true);
        OsThemeRenderer.DrawText(b, Game1.smallFont, Loc.Get("os.start.title"), new Vector2(popup.X + 12, popup.Y + 10), theme.Accent, 1f);
        OsThemeRenderer.DrawRect(b, new Rectangle(popup.X + 10, popup.Y + 38, popup.Width - 20, 1), theme.WindowBorder);

        int colW = (popup.Width - 28) / 2;
        for (int i = 0; i < this.AppEntries.Count; i++)
        {
            var (app, shortName) = this.AppEntries[i];
            int col = i % 2;
            int row = i / 2;
            Rectangle btn = new(popup.X + 10 + col * (colW + 8), popup.Y + 46 + row * 42, colW, 36);
            bool hov = btn.Contains(mx, my);
            OsThemeRenderer.DrawPanel(b, btn, hov ? theme.CardHover : theme.CardBg, hov ? theme.Accent : Color.Transparent, 1);
            OsThemeRenderer.DrawIcon(b, this.HotReload.IconsTexture, app.IconIndex, new Rectangle(btn.X + 6, btn.Y + 5, 26, 26));
            OsThemeRenderer.DrawTextTruncated(b, Game1.smallFont, Loc.Get(shortName), new Vector2(btn.X + 38, btn.Y + 5), btn.Width - 44, theme.TextPrimary, 1f);
        }

        Rectangle reloadBtn = new(popup.X + 10, popup.Bottom - 44, colW, 34);
        Rectangle shutBtn = new(reloadBtn.Right + 8, popup.Bottom - 44, colW, 34);
        OsThemeRenderer.DrawButton(b, reloadBtn, Loc.Get("os.start.reload"), theme.Success * 0.22f, theme.Success * 0.42f, theme.Success, theme.TextPrimary, mx, my, 1f);
        OsThemeRenderer.DrawButton(b, shutBtn, Loc.Get("os.start.shutdown"), theme.Danger * 0.24f, theme.Danger * 0.45f, theme.Danger, theme.TextPrimary, mx, my, 1f);
    }
}
