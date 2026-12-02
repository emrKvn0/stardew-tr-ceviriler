using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using StardewValley;
using VadiPC.Config;
using VadiPC.Services;

namespace VadiPC.UI.Apps;

public sealed class VadiBorsaView : IOsAppView
{
    private static readonly string[] SeasonFilterKeys = { "spring", "summer", "fall", "all" };

    private static string GetSeasonFilterLabel(string key) => key == "all" ? Loc.Get("borsa.crops.all") : Loc.Season(key);

    private static (string Name, string Sector) LocalizeCompany(StockCompanyConfig comp)
    {
        if (!Loc.IsTurkish)
            return (comp.Name, comp.Sector);

        return comp.Symbol switch
        {
            "PRRE" => ("Pierre Tarım & Lojistik", "Tarım"),
            "RBIN" => ("Robin İnşaat & Kereste", "Yapı"),
            "CLNT" => ("Clint Madencilik A.Ş.", "Maden"),
            "WLLY" => ("Willy Denizcilik", "Balıkçılık"),
            "GUSQ" => ("Gus Gıda & Salon", "Gıda"),
            "JOJA" => ("Joja Holding", "Perakende"),
            _ => (comp.Name, comp.Sector)
        };
    }

    private readonly StockMarketService Borsa;
    private readonly CropProfitService CropService;
    private readonly HotReloadManager HotReload;
    private readonly Action<string, bool> Notify;
    private readonly Action<string?, bool> NavigateToMarket;

    private int MainTab; // 0: Hisse Senedi Borsası, 1: Mevsimlik Mahsul Kâr Analizi
    private string SelectedSymbol = "PRRE";

    // Mahsul Kâr Analizi durumu
    private string SeasonFilter = "spring";
    private bool SortByKeg;
    private bool ModdedCropsOnly;
    private int ScrollOffset;
    private int MaxScroll;
    private bool DraggingScrollbar;
    private Rectangle ActiveScrollTrack = Rectangle.Empty;

    public string AppId => "borsa";
    public string Title => Loc.Get("app.borsa.title");
    public int IconIndex => OsThemeRenderer.IconBorsa;
    public bool IsTextInputFocused => false;

    public VadiBorsaView(
        StockMarketService borsa,
        CropProfitService cropService,
        HotReloadManager hotReload,
        Action<string, bool> notify,
        Action<string?, bool> navigateToMarket)
    {
        this.Borsa = borsa;
        this.CropService = cropService;
        this.HotReload = hotReload;
        this.Notify = notify;
        this.NavigateToMarket = navigateToMarket;
    }

    public void OnOpened()
    {
        this.DraggingScrollbar = false;
        this.Borsa.EnsureInitialized();
        this.CropService.RefreshCrops();
        string curSeason = (Game1.currentSeason ?? "spring").ToLowerInvariant();
        this.SeasonFilter = curSeason is "spring" or "summer" or "fall" ? curSeason : "all";

        if (this.Borsa.Companies.Count > 0 && !this.Borsa.Companies.Any(c => c.Symbol == this.SelectedSymbol))
            this.SelectedSymbol = this.Borsa.Companies[0].Symbol;
    }

    public void OnHotReload()
    {
        this.Borsa.EnsureInitialized();
        this.CropService.RefreshCrops();
    }

    public void ReceiveTextInput(char character) { }
    public void ReceiveKeyPress(Keys key) { }

    public void ReceiveScrollWheel(int direction)
    {
        if (this.MainTab == 1)
            this.ScrollOffset = Math.Clamp(this.ScrollOffset + (direction > 0 ? -64 : 64), 0, Math.Max(0, this.MaxScroll));
    }

    public void HandleLeftClickHeld(Rectangle contentArea, int x, int y)
    {
        if (this.DraggingScrollbar && this.MaxScroll > 0 && this.ActiveScrollTrack.Height > 0)
            this.ScrollOffset = OsThemeRenderer.ScrollOffsetFromPointerY(this.ActiveScrollTrack, this.MaxScroll, y);
    }

    public void HandleReleaseLeftClick(int x, int y) => this.DraggingScrollbar = false;

    public void HandleLeftClick(Rectangle area, int x, int y)
    {
        if (this.MainTab == 1 && this.MaxScroll > 0 && this.ActiveScrollTrack.Height > 0)
        {
            Rectangle hit = new(this.ActiveScrollTrack.X - 4, this.ActiveScrollTrack.Y, this.ActiveScrollTrack.Width + 8, this.ActiveScrollTrack.Height);
            if (hit.Contains(x, y))
            {
                this.DraggingScrollbar = true;
                this.ScrollOffset = OsThemeRenderer.ScrollOffsetFromPointerY(this.ActiveScrollTrack, this.MaxScroll, y);
                return;
            }
        }

        Rectangle pad = new(area.X + 16, area.Y + 10, area.Width - 32, area.Height - 20);

        // Üst ana sekme geçişi
        Rectangle tab0 = new(pad.X, pad.Y, 290, 36);
        Rectangle tab1 = new(tab0.Right + 10, pad.Y, 356, 36);
        if (tab0.Contains(x, y)) { this.MainTab = 0; Game1.playSound("smallSelect"); return; }
        if (tab1.Contains(x, y)) { this.MainTab = 1; this.ScrollOffset = 0; this.CropService.RefreshCrops(); Game1.playSound("smallSelect"); return; }

        Rectangle content = new(pad.X, pad.Y + 46, pad.Width, pad.Height - 46);
        if (this.MainTab == 0)
            this.HandleStockTabClick(content, x, y);
        else
            this.HandleCropTabClick(content, x, y);
    }

    private void HandleStockTabClick(Rectangle pad, int x, int y)
    {
        int bodyY = pad.Y + 162;
        int bodyH = pad.Bottom - bodyY;
        int leftW = Math.Clamp((int)(pad.Width * 0.42f), 360, 480);

        Rectangle leftCol = new(pad.X, bodyY, leftW, bodyH);
        Rectangle rightCol = new(leftCol.Right + 14, bodyY, pad.Width - leftW - 14, bodyH);

        int count = Math.Max(1, this.Borsa.Companies.Count);
        int rowStep = Math.Min(78, Math.Max(68, (leftCol.Height - 12) / count));
        int rowH = rowStep - 6;
        int ry = leftCol.Y + 8;
        foreach (var comp in this.Borsa.Companies)
        {
            Rectangle row = new(leftCol.X + 8, ry, leftCol.Width - 16, rowH);
            if (row.Contains(x, y))
            {
                this.SelectedSymbol = comp.Symbol;
                Game1.playSound("smallSelect");
                return;
            }
            ry += rowStep;
        }

        var selected = this.Borsa.Companies.FirstOrDefault(c => c.Symbol == this.SelectedSymbol) ?? this.Borsa.Companies.FirstOrDefault();
        if (selected is null)
            return;

        int tradeY = rightCol.Bottom - 98;
        int btnW = (rightCol.Width - 52) / 3;

        int[] buyQtys = { 1, 5, 25 };
        for (int i = 0; i < 3; i++)
        {
            Rectangle btn = new(rightCol.X + 16 + i * (btnW + 10), tradeY, btnW, 36);
            if (btn.Contains(x, y))
            {
                var (ok, msg) = this.Borsa.BuyShares(selected, buyQtys[i]);
                this.Notify(msg, ok);
                Game1.playSound(ok ? "purchase" : "cancel");
                return;
            }
        }

        int[] sellQtys = { 1, 5, int.MaxValue };
        for (int i = 0; i < 3; i++)
        {
            Rectangle btn = new(rightCol.X + 16 + i * (btnW + 10), tradeY + 44, btnW, 36);
            if (btn.Contains(x, y))
            {
                var (ok, msg) = this.Borsa.SellShares(selected, sellQtys[i]);
                this.Notify(msg, ok);
                Game1.playSound(ok ? "coin" : "cancel");
                return;
            }
        }
    }

    private void HandleCropTabClick(Rectangle pad, int x, int y)
    {
        int[] sWidths = { 118, 128, 100, 224 };
        int sx = pad.X;
        for (int idx = 0; idx < SeasonFilterKeys.Length; idx++)
        {
            Rectangle btn = new(sx, pad.Y, sWidths[idx], 36);
            if (btn.Contains(x, y))
            {
                this.SeasonFilter = SeasonFilterKeys[idx];
                this.ScrollOffset = 0;
                Game1.playSound("smallSelect");
                return;
            }
            sx += sWidths[idx] + 8;
        }

        Rectangle modBtn = new(pad.Right - 178, pad.Y, 178, 36);
        Rectangle sortBtn = new(modBtn.X - 234, pad.Y, 226, 36);
        if (sortBtn.Contains(x, y))
        {
            this.SortByKeg = !this.SortByKeg;
            this.ScrollOffset = 0;
            Game1.playSound("smallSelect");
            return;
        }
        if (modBtn.Contains(x, y))
        {
            this.ModdedCropsOnly = !this.ModdedCropsOnly;
            this.ScrollOffset = 0;
            Game1.playSound("smallSelect");
            return;
        }

        Rectangle listArea = new(pad.X, pad.Y + 46, pad.Width - 22, pad.Height - 46);
        if (!listArea.Contains(x, y))
            return;

        var crops = this.GetFilteredCrops();
        int rowH = 74;
        for (int i = 0; i < crops.Count; i++)
        {
            int ry = listArea.Y + i * (rowH + 6) - this.ScrollOffset;
            if (ry + rowH < listArea.Y || ry > listArea.Bottom)
                continue;

            Rectangle card = new(listArea.X, ry, listArea.Width, rowH);
            Rectangle marketBtn = new(card.Right - 196, card.Y + 18, 186, 38);
            if (marketBtn.Contains(x, y))
            {
                this.NavigateToMarket(crops[i].SeedName, false);
                return;
            }
        }
    }

    private List<CropProfitEntry> GetFilteredCrops()
    {
        IEnumerable<CropProfitEntry> q = this.CropService.AllCrops;
        if (this.SeasonFilter != "all")
            q = q.Where(c => c.Seasons.Contains(this.SeasonFilter));
        if (this.ModdedCropsOnly)
            q = q.Where(c => c.IsModded);

        q = this.SortByKeg
            ? q.OrderByDescending(c => c.KegGoldPerDay)
            : q.OrderByDescending(c => c.RawGoldPerDay);

        return q.ToList();
    }

    public void Draw(SpriteBatch b, Rectangle area, int mouseX, int mouseY)
    {
        PcThemeConfig theme = this.HotReload.Theme;
        Rectangle pad = new(area.X + 16, area.Y + 10, area.Width - 32, area.Height - 20);
        this.ActiveScrollTrack = Rectangle.Empty;

        Rectangle tab0 = new(pad.X, pad.Y, 290, 36);
        Rectangle tab1 = new(tab0.Right + 10, pad.Y, 356, 36);
        OsThemeRenderer.DrawButton(b, tab0, Loc.Get("borsa.tab.stocks"), this.MainTab == 0 ? theme.Accent * 0.28f : theme.CardBg, theme.CardHover, this.MainTab == 0 ? theme.Accent : theme.WindowBorder, theme.TextPrimary, mouseX, mouseY, 1f, this.MainTab == 0);
        OsThemeRenderer.DrawButton(b, tab1, Loc.Get("borsa.tab.crops"), this.MainTab == 1 ? theme.Success * 0.28f : theme.CardBg, theme.CardHover, this.MainTab == 1 ? theme.Success : theme.WindowBorder, theme.TextPrimary, mouseX, mouseY, 1f, this.MainTab == 1);

        Rectangle content = new(pad.X, pad.Y + 46, pad.Width, pad.Height - 46);
        if (this.MainTab == 0)
            this.DrawStockTab(b, content, mouseX, mouseY, theme);
        else
            this.DrawCropProfitTab(b, content, mouseX, mouseY, theme);
    }

    private void DrawStockTab(SpriteBatch b, Rectangle pad, int mouseX, int mouseY, PcThemeConfig theme)
    {
        Rectangle newsBar = new(pad.X, pad.Y, pad.Width, 38);
        OsThemeRenderer.DrawPanel(b, newsBar, theme.TitleBar, theme.Accent * 0.65f, 1);
        OsThemeRenderer.DrawBadge(b, new Rectangle(newsBar.X + 8, newsBar.Y + 5, 160, 28), Loc.Get("borsa.news.badge"), theme.Accent * 0.25f, theme.Accent, 1f);
        OsThemeRenderer.DrawTextTruncated(b, Game1.smallFont, this.Borsa.State.DailyBorsaNews, new Vector2(newsBar.X + 178, newsBar.Y + 6), newsBar.Width - 190, theme.TextPrimary, 1f);

        // Yarın Sinyali şeridi (gerçek hava/mevsim/festival ipucu!)
        Rectangle signalBar = new(pad.X, newsBar.Bottom + 4, pad.Width, 30);
        OsThemeRenderer.DrawPanel(b, signalBar, theme.Sidebar, theme.Warning * 0.45f, 1);
        OsThemeRenderer.DrawTextTruncated(b, Game1.smallFont, $"{Loc.Get("borsa.signal.prefix")} {this.Borsa.GetTomorrowSignal()}", new Vector2(signalBar.X + 12, signalBar.Y + 2), signalBar.Width - 24, theme.Warning, 1f);

        long portVal = this.Borsa.TotalPortfolioValue;
        long portCost = this.Borsa.TotalPortfolioCost;
        long pnl = portVal - portCost;
        double pnlPct = portCost > 0 ? (pnl * 100.0 / portCost) : 0.0;
        string pnlText = (pnl >= 0 ? "+" : "-") + Loc.FormatGold(Math.Abs(pnl)) + (portCost > 0 ? $" ({(pnlPct >= 0 ? "+" : "")}{pnlPct:0.0}%)" : "");

        int gap = 12;
        int kpiW = (pad.Width - gap * 2) / 3;
        int kpiY = signalBar.Bottom + 8;
        this.DrawKpi(b, new Rectangle(pad.X, kpiY, kpiW, 72), Loc.Get("borsa.kpi.wallet"), Loc.FormatGold(Game1.player.Money), theme.Warning, theme);
        this.DrawKpi(b, new Rectangle(pad.X + kpiW + gap, kpiY, kpiW, 72), Loc.Get("borsa.kpi.portfolio"), Loc.FormatGold(portVal), theme.Accent, theme);
        this.DrawKpi(b, new Rectangle(pad.X + (kpiW + gap) * 2, kpiY, kpiW, 72), Loc.Get("borsa.kpi.pnl"), pnlText, pnl >= 0 ? theme.Success : theme.Danger, theme);

        int bodyY = pad.Y + 162;
        int bodyH = pad.Bottom - bodyY;
        int leftW = Math.Clamp((int)(pad.Width * 0.42f), 360, 480);
        Rectangle leftCol = new(pad.X, bodyY, leftW, bodyH);
        Rectangle rightCol = new(leftCol.Right + 14, bodyY, pad.Width - leftW - 14, bodyH);

        OsThemeRenderer.DrawPanel(b, leftCol, theme.Sidebar, theme.WindowBorder, 1);

        int count = Math.Max(1, this.Borsa.Companies.Count);
        int rowStep = Math.Min(78, Math.Max(68, (leftCol.Height - 12) / count));
        int rowH = rowStep - 6;
        int ry = leftCol.Y + 8;
        foreach (var comp in this.Borsa.Companies)
        {
            var st = this.Borsa.GetOrInitState(comp);
            bool sel = comp.Symbol == this.SelectedSymbol;
            double chg = st.PreviousPrice > 0 ? (st.CurrentPrice - st.PreviousPrice) * 100.0 / st.PreviousPrice : 0.0;
            Color chgCol = chg >= 0 ? theme.Success : theme.Danger;

            Rectangle row = new(leftCol.X + 8, ry, leftCol.Width - 16, rowH);
            bool hov = row.Contains(mouseX, mouseY);
            OsThemeRenderer.DrawPanel(b, row, sel ? theme.CardHover : (hov ? theme.CardBg : theme.CardBg * 0.85f), sel ? theme.Accent : theme.WindowBorder, sel ? 2 : 1);

            var (compName, compSector) = LocalizeCompany(comp);
            OsThemeRenderer.DrawBadge(b, new Rectangle(row.X + 8, row.Y + 7, 82, 26), comp.Symbol, theme.Accent * 0.20f, theme.Accent, 1f);
            OsThemeRenderer.DrawTextTruncated(b, Game1.smallFont, compName, new Vector2(row.X + 98, row.Y + 7), Math.Max(80, row.Width - 216), theme.TextPrimary, 1f);
            OsThemeRenderer.DrawTextTruncated(b, Game1.smallFont, compSector + (st.SharesOwned > 0 ? $" | {Loc.Get("borsa.held", new { count = st.SharesOwned })}" : ""), new Vector2(row.X + 10, row.Bottom - 30), Math.Max(80, row.Width - 130), st.SharesOwned > 0 ? theme.Warning : theme.TextMuted, 1f);

            OsThemeRenderer.DrawTextRightAligned(b, Game1.smallFont, Loc.FormatGold(st.CurrentPrice), row.Right - 10, row.Y + 7, theme.TextPrimary, 1f);
            OsThemeRenderer.DrawTextRightAligned(b, Game1.smallFont, $"{(chg >= 0 ? "+" : "")}{chg:0.0}%", row.Right - 10, row.Bottom - 30, chgCol, 1f);

            ry += rowStep;
        }

        OsThemeRenderer.DrawPanel(b, rightCol, theme.CardBg, theme.WindowBorder, 1);
        var selected = this.Borsa.Companies.FirstOrDefault(c => c.Symbol == this.SelectedSymbol) ?? this.Borsa.Companies.FirstOrDefault();
        if (selected is null)
            return;

        var (selName, _) = LocalizeCompany(selected);
        var selSt = this.Borsa.GetOrInitState(selected);
        double selChg = selSt.PreviousPrice > 0 ? (selSt.CurrentPrice - selSt.PreviousPrice) * 100.0 / selSt.PreviousPrice : 0.0;
        Color selCol = selChg >= 0 ? theme.Success : theme.Danger;

        OsThemeRenderer.DrawTextTruncated(b, Game1.smallFont, $"{selected.Symbol} - {selName}", new Vector2(rightCol.X + 16, rightCol.Y + 12), rightCol.Width - 32, theme.TextPrimary, 1f);
        OsThemeRenderer.DrawTextTruncated(b, Game1.smallFont, $"{Loc.Get("borsa.price", new { val = Loc.FormatGold(selSt.CurrentPrice) })}  ({(selChg >= 0 ? "+" : "")}{selChg:0.0}%)", new Vector2(rightCol.X + 16, rightCol.Y + 40), rightCol.Width - 32, selCol, 1f);

        string holdingLine = selSt.SharesOwned > 0
            ? Loc.Get("borsa.holding.info", new { count = selSt.SharesOwned, avg = Loc.FormatGold((long)Math.Round(selSt.AvgBuyPrice)) })
            : Loc.Get("borsa.holding.none");
        OsThemeRenderer.DrawTextTruncated(b, Game1.smallFont, holdingLine, new Vector2(rightCol.X + 16, rightCol.Y + 66), rightCol.Width - 32, theme.TextMuted, 1f);

        Rectangle chartRect = new(rightCol.X + 16, rightCol.Y + 96, rightCol.Width - 32, Math.Max(110, rightCol.Height - 206));
        this.DrawSparklineChart(b, chartRect, selSt.PriceHistory, selCol, theme);

        int tradeY = rightCol.Bottom - 98;
        int btnW = (rightCol.Width - 52) / 3;
        int[] buyQtys = { 1, 5, 25 };
        for (int i = 0; i < 3; i++)
        {
            Rectangle btn = new(rightCol.X + 16 + i * (btnW + 10), tradeY, btnW, 36);
            OsThemeRenderer.DrawButton(b, btn, Loc.Get("borsa.buy", new { qty = buyQtys[i], cost = Loc.FormatGold((long)selSt.CurrentPrice * buyQtys[i]) }), theme.Success * 0.24f, theme.Success * 0.44f, theme.Success, theme.TextPrimary, mouseX, mouseY, 1f);
        }

        string[] sellLabels =
        {
            Loc.Get("borsa.sell", new { qty = 1 }),
            Loc.Get("borsa.sell", new { qty = 5 }),
            Loc.Get("borsa.sell.all", new { qty = selSt.SharesOwned })
        };
        for (int i = 0; i < 3; i++)
        {
            Rectangle btn = new(rightCol.X + 16 + i * (btnW + 10), tradeY + 44, btnW, 36);
            OsThemeRenderer.DrawButton(b, btn, sellLabels[i], theme.Danger * 0.22f, theme.Danger * 0.44f, theme.Danger, theme.TextPrimary, mouseX, mouseY, 1f);
        }
    }

    private void DrawCropProfitTab(SpriteBatch b, Rectangle pad, int mouseX, int mouseY, PcThemeConfig theme)
    {
        int[] sWidths = { 118, 128, 100, 224 };
        int sx = pad.X;
        for (int idx = 0; idx < SeasonFilterKeys.Length; idx++)
        {
            string key = SeasonFilterKeys[idx];
            bool active = this.SeasonFilter == key;
            Rectangle btn = new(sx, pad.Y, sWidths[idx], 36);
            OsThemeRenderer.DrawButton(b, btn, GetSeasonFilterLabel(key), active ? theme.Accent * 0.28f : theme.CardBg, theme.CardHover, active ? theme.Accent : theme.WindowBorder, theme.TextPrimary, mouseX, mouseY, 1f, active);
            sx += sWidths[idx] + 8;
        }

        Rectangle modBtn = new(pad.Right - 178, pad.Y, 178, 36);
        Rectangle sortBtn = new(modBtn.X - 234, pad.Y, 226, 36);
        OsThemeRenderer.DrawButton(b, sortBtn, this.SortByKeg ? Loc.Get("borsa.crops.sort.keg") : Loc.Get("borsa.crops.sort.raw"), this.SortByKeg ? theme.Warning * 0.25f : theme.CardBg, theme.CardHover, this.SortByKeg ? theme.Warning : theme.WindowBorder, theme.TextPrimary, mouseX, mouseY, 1f, this.SortByKeg);
        OsThemeRenderer.DrawButton(b, modBtn, this.ModdedCropsOnly ? Loc.Get("market.modded.on") : Loc.Get("market.modded.off"), this.ModdedCropsOnly ? theme.Accent * 0.25f : theme.CardBg, theme.CardHover, this.ModdedCropsOnly ? theme.Accent : theme.WindowBorder, theme.TextPrimary, mouseX, mouseY, 1f, this.ModdedCropsOnly);

        Rectangle listArea = new(pad.X, pad.Y + 46, pad.Width - 22, pad.Height - 46);
        var crops = this.GetFilteredCrops();
        int rowH = 74;
        this.MaxScroll = Math.Max(0, crops.Count * (rowH + 6) - listArea.Height);
        this.ScrollOffset = Math.Clamp(this.ScrollOffset, 0, this.MaxScroll);

        if (crops.Count == 0)
        {
            string emptyCrop = Loc.IsTurkish ? "Bu filtrede mahsul bulunamadı." : "No crops found matching this filter.";
            OsThemeRenderer.DrawText(b, Game1.smallFont, emptyCrop, new Vector2(listArea.X + 14, listArea.Y + 18), theme.TextMuted, 1f);
            return;
        }

        Rectangle prevScissor = b.GraphicsDevice.ScissorRectangle;
        b.End();
        b.GraphicsDevice.ScissorRectangle = Rectangle.Intersect(b.GraphicsDevice.Viewport.Bounds, listArea);
        b.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp, null, new RasterizerState { ScissorTestEnable = true });

        for (int i = 0; i < crops.Count; i++)
        {
            int ry = listArea.Y + i * (rowH + 6) - this.ScrollOffset;
            if (ry + rowH < listArea.Y || ry > listArea.Bottom)
                continue;

            var c = crops[i];
            Rectangle card = new(listArea.X, ry, listArea.Width, rowH);
            bool top3 = i < 3;
            OsThemeRenderer.DrawPanel(b, card, theme.CardBg, top3 ? theme.Warning * 0.75f : theme.WindowBorder, 1);

            OsThemeRenderer.DrawBadge(b, new Rectangle(card.X + 10, card.Y + 22, 46, 28), $"#{i + 1}", top3 ? theme.Warning * 0.28f : theme.Sidebar, top3 ? theme.Warning : theme.TextMuted, 1f);
            OsThemeRenderer.DrawGameItemIcon(b, c.HarvestQualifiedId, new Rectangle(card.X + 64, card.Y + 14, 44, 44));

            Rectangle marketBtn = new(card.Right - 196, card.Y + 18, 186, 38);
            int statX = card.X + 468;
            int statMaxW = Math.Max(140, marketBtn.X - statX - 12);

            OsThemeRenderer.DrawTextTruncated(b, Game1.smallFont, c.HarvestName + (c.IsModded ? " [MOD]" : ""), new Vector2(card.X + 116, card.Y + 8), Math.Max(140, statX - (card.X + 124)), theme.TextPrimary, 1f);
            string growTxt = Loc.IsTurkish
                ? (c.RegrowDays > 0 ? $"{c.GrowDays}g (+{c.RegrowDays}g)" : $"{c.GrowDays} gün")
                : (c.RegrowDays > 0 ? $"{c.GrowDays}d (+{c.RegrowDays}d)" : $"{c.GrowDays} days");
            string seedInfo = Loc.IsTurkish
                ? $"Tohum: {c.SeedCost}g | {growTxt} | Ham: {c.HarvestPrice}g"
                : $"Seed: {c.SeedCost}g | {growTxt} | Raw: {c.HarvestPrice}g";
            OsThemeRenderer.DrawTextTruncated(b, Game1.smallFont, seedInfo, new Vector2(card.X + 116, card.Y + 38), Math.Max(140, statX - (card.X + 124)), theme.TextMuted, 1f);

            string rawLine = Loc.IsTurkish ? $"Ham: {c.RawGoldPerDay:0.0}g/gün" : $"Raw: {c.RawGoldPerDay:0.0}g/day";
            string kegLine = Loc.IsTurkish ? $"Fıçı: {c.KegPrice}g ({c.KegGoldPerDay:0.0}g/g) | Kav: {c.JarPrice}g" : $"Keg: {c.KegPrice}g ({c.KegGoldPerDay:0.0}g/d) | Jar: {c.JarPrice}g";
            OsThemeRenderer.DrawTextTruncated(b, Game1.smallFont, rawLine, new Vector2(statX, card.Y + 8), statMaxW, theme.Success, 1f);
            OsThemeRenderer.DrawTextTruncated(b, Game1.smallFont, kegLine, new Vector2(statX, card.Y + 38), statMaxW, theme.Warning, 1f);

            OsThemeRenderer.DrawButton(b, marketBtn, Loc.Get("borsa.crops.viewmarket"), theme.Accent * 0.24f, theme.Accent * 0.44f, theme.Accent, theme.TextPrimary, mouseX, mouseY, 1f);
        }

        b.End();
        b.GraphicsDevice.ScissorRectangle = prevScissor;
        b.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp);

        this.ActiveScrollTrack = new Rectangle(listArea.Right + 6, listArea.Y, 14, listArea.Height);
        OsThemeRenderer.DrawScrollbar(b, this.ActiveScrollTrack, this.ScrollOffset, this.MaxScroll, theme, mouseX, mouseY, this.DraggingScrollbar);
    }

    private void DrawKpi(SpriteBatch b, Rectangle r, string label, string val, Color col, PcThemeConfig theme)
    {
        OsThemeRenderer.DrawPanel(b, r, theme.CardBg, theme.WindowBorder, 1);
        OsThemeRenderer.DrawRect(b, new Rectangle(r.X, r.Y, 4, r.Height), col);
        OsThemeRenderer.DrawTextTruncated(b, Game1.smallFont, label, new Vector2(r.X + 12, r.Y + 8), r.Width - 20, theme.TextMuted, 1f);
        OsThemeRenderer.DrawTextTruncated(b, Game1.smallFont, val, new Vector2(r.X + 12, r.Y + 38), r.Width - 20, col, 1f);
    }

    private void DrawSparklineChart(SpriteBatch b, Rectangle rect, List<int> hist, Color lineColor, PcThemeConfig theme)
    {
        OsThemeRenderer.DrawPanel(b, rect, theme.Sidebar, theme.WindowBorder, 1);
        if (hist.Count < 2)
            return;

        int minP = Math.Max(0, hist.Min() - 10);
        int maxP = Math.Max(minP + 20, hist.Max() + 10);

        for (int g = 1; g <= 3; g++)
        {
            int gy = rect.Y + rect.Height * g / 4;
            OsThemeRenderer.DrawRect(b, new Rectangle(rect.X + 4, gy, rect.Width - 8, 1), theme.WindowBorder * 0.45f);
        }

        int padX = 20;
        int padY = 22;
        int plotW = rect.Width - padX * 2;
        int plotH = rect.Height - padY * 2;

        Vector2[] pts = new Vector2[hist.Count];
        for (int i = 0; i < hist.Count; i++)
        {
            float px = rect.X + padX + (plotW * i / (float)(hist.Count - 1));
            float norm = (hist[i] - minP) / (float)(maxP - minP);
            float py = rect.Bottom - padY - norm * plotH;
            pts[i] = new Vector2(px, py);
        }

        for (int i = 0; i < pts.Length - 1; i++)
            OsThemeRenderer.DrawLine(b, pts[i], pts[i + 1], lineColor, 3f);

        for (int i = 0; i < pts.Length; i++)
        {
            int sz = i == pts.Length - 1 ? 8 : 5;
            OsThemeRenderer.DrawRect(b, new Rectangle((int)pts[i].X - sz / 2, (int)pts[i].Y - sz / 2, sz, sz), i == pts.Length - 1 ? Color.White : lineColor);
        }

        OsThemeRenderer.DrawText(b, Game1.smallFont, Loc.Get("borsa.high", new { val = Loc.FormatGold(hist.Max()) }), new Vector2(rect.X + 10, rect.Y + 6), theme.TextMuted, 1f);
        OsThemeRenderer.DrawText(b, Game1.smallFont, Loc.Get("borsa.low", new { val = Loc.FormatGold(hist.Min()) }), new Vector2(rect.X + 10, rect.Bottom - 32), theme.TextMuted, 1f);
    }
}
