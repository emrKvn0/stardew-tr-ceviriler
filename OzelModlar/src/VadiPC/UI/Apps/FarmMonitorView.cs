using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using StardewValley;
using VadiPC.Config;
using VadiPC.Services;

namespace VadiPC.UI.Apps;

public sealed class FarmMonitorView : IOsAppView
{
    private readonly FarmInventoryService FarmService;
    private readonly ShopScannerService MarketService;
    private readonly HotReloadManager HotReload;
    private readonly Action<string, bool> Notify;
    private readonly Action<string?, bool> NavigateToMarket;

    private int ActiveTab; // 0: Acil Tedarik, 1: Makineler & Çiftlik, 2: Sandık & Envanter Ara
    private int SupplyFilterMode; // 0: Tümü, 1: Sadece Acil, 2: Markette Satılanlar
    private string SearchQuery = "";
    private bool SearchFocused;
    private int ScrollOffset;
    private int MaxScroll;
    private bool DraggingScrollbar;
    private Rectangle ActiveScrollTrack = Rectangle.Empty;

    public string AppId => "farm";
    public string Title => Loc.Get("app.farm.title");
    public int IconIndex => OsThemeRenderer.IconFarmStock;
    public bool IsTextInputFocused => this.ActiveTab == 2 && this.SearchFocused;

    public FarmMonitorView(
        FarmInventoryService farmService,
        ShopScannerService marketService,
        HotReloadManager hotReload,
        Action<string, bool> notify,
        Action<string?, bool> navigateToMarket)
    {
        this.FarmService = farmService;
        this.MarketService = marketService;
        this.HotReload = hotReload;
        this.Notify = notify;
        this.NavigateToMarket = navigateToMarket;
    }

    public void OnOpened()
    {
        this.SearchFocused = false;
        this.DraggingScrollbar = false;
        this.FarmService.RefreshAll();
    }

    public void OnHotReload()
    {
        this.FarmService.RefreshAll();
    }

    public void ReceiveTextInput(char character)
    {
        if (!this.IsTextInputFocused)
            return;

        if (character == '\b')
        {
            if (this.SearchQuery.Length > 0)
            {
                this.SearchQuery = this.SearchQuery[..^1];
                this.ScrollOffset = 0;
            }
            return;
        }
        if (char.IsControl(character))
            return;
        if (this.SearchQuery.Length < 28)
        {
            this.SearchQuery += character;
            this.ScrollOffset = 0;
        }
    }

    public void ReceiveKeyPress(Keys key)
    {
        if (!this.IsTextInputFocused)
            return;
        if (key == Keys.Escape || key == Keys.Enter)
            this.SearchFocused = false;
    }

    public void ReceiveScrollWheel(int direction)
    {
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
        if (this.MaxScroll > 0 && this.ActiveScrollTrack.Height > 0)
        {
            Rectangle hit = new(this.ActiveScrollTrack.X - 4, this.ActiveScrollTrack.Y, this.ActiveScrollTrack.Width + 8, this.ActiveScrollTrack.Height);
            if (hit.Contains(x, y))
            {
                this.DraggingScrollbar = true;
                this.SearchFocused = false;
                this.ScrollOffset = OsThemeRenderer.ScrollOffsetFromPointerY(this.ActiveScrollTrack, this.MaxScroll, y);
                return;
            }
        }

        Rectangle pad = new(area.X + 16, area.Y + 12, area.Width - 32, area.Height - 24);
        int tabY = pad.Y + 98;
        int[] tabWidths = { 246, 244, 282 };
        int tx = pad.X;
        for (int i = 0; i < tabWidths.Length; i++)
        {
            Rectangle r = new(tx, tabY, tabWidths[i], 36);
            if (r.Contains(x, y))
            {
                this.ActiveTab = i;
                this.ScrollOffset = 0;
                this.SearchFocused = false;
                Game1.playSound("smallSelect");
                return;
            }
            tx += tabWidths[i] + 8;
        }

        Rectangle refreshBtn = new(pad.Right - 180, tabY, 180, 36);
        if (refreshBtn.Contains(x, y))
        {
            this.FarmService.RefreshAll();
            this.Notify(Loc.IsTurkish ? "Çiftlik ve tüm sandıklar yeniden tarandı." : "Farm and all chests rescanned.", true);
            Game1.playSound("coin");
            return;
        }

        Rectangle body = new(pad.X, tabY + 46, pad.Width, pad.Bottom - (tabY + 46));
        if (this.ActiveTab == 0)
            this.HandleSuppliesClick(body, x, y);
        else if (this.ActiveTab == 2)
            this.HandleSearchClick(body, x, y);
    }

    private void HandleSuppliesClick(Rectangle body, int x, int y)
    {
        Rectangle filterBtn = new(body.X, body.Y, 260, 36);
        Rectangle addAllBtn = new(filterBtn.Right + 10, body.Y, 376, 36);
        Rectangle goCartBtn = new(body.Right - 216, body.Y, 216, 36);

        if (filterBtn.Contains(x, y))
        {
            this.SupplyFilterMode = (this.SupplyFilterMode + 1) % 3;
            this.ScrollOffset = 0;
            int cnt = this.GetVisibleSupplies().Count;
            string modeTxt = this.SupplyFilterMode switch
            {
                1 => Loc.IsTurkish ? $"Sadece Acil ({cnt} ürün)" : $"Urgent Only ({cnt} items)",
                2 => Loc.IsTurkish ? $"Markette Satılanlar ({cnt} ürün)" : $"In Market ({cnt} items)",
                _ => Loc.IsTurkish ? $"Tüm Kritik Stoklar ({cnt} ürün)" : $"All Supplies ({cnt} items)"
            };
            this.Notify(Loc.IsTurkish ? $"Filtre: {modeTxt}" : $"Filter: {modeTxt}", true);
            Game1.playSound("smallSelect");
            return;
        }

        if (addAllBtn.Contains(x, y))
        {
            int addedTypes = 0;
            foreach (var sup in this.FarmService.SupplyStatuses.Where(s => s.Urgency != SupplyUrgency.Healthy && s.CanBuyInMarket))
            {
                int qty = Math.Max(1, sup.MissingToTarget);
                this.MarketService.AddToCart(sup.QualifiedItemId, qty);
                addedTypes++;
            }

            if (addedTypes > 0)
            {
                this.Notify(Loc.IsTurkish
                    ? $"{addedTypes} acil malzemenin eksikleri VadiMarket sepetine eklendi!"
                    : $"Added {addedTypes} urgent missing supplies to ValleyMarket cart!", true);
                Game1.playSound("coin");
            }
            else
            {
                this.Notify(Loc.IsTurkish
                    ? "Markette satın alınabilecek acil eksik malzeme yok."
                    : "No buyable urgent missing supplies right now.", false);
                Game1.playSound("cancel");
            }
            return;
        }

        if (goCartBtn.Contains(x, y))
        {
            this.NavigateToMarket(null, true);
            return;
        }

        Rectangle listArea = new(body.X, body.Y + 46, body.Width - 22, body.Height - 46);
        if (!listArea.Contains(x, y))
            return;

        var items = this.GetVisibleSupplies();
        int rowH = 114;
        for (int i = 0; i < items.Count; i++)
        {
            int ry = listArea.Y + i * (rowH + 8) - this.ScrollOffset;
            if (ry + rowH < listArea.Y || ry > listArea.Bottom)
                continue;

            Rectangle card = new(listArea.X, ry, listArea.Width, rowH);
            if (!card.Contains(x, y))
                continue;

            var sup = items[i];
            if (!sup.CanBuyInMarket)
                return;

            Rectangle goMarketBtn = new(card.Right - 196, card.Y + 38, 186, 38);
            Rectangle addCartBtn = new(goMarketBtn.X - 166, card.Y + 38, 158, 38);

            if (addCartBtn.Contains(x, y))
            {
                int qty = sup.MissingToTarget > 0 ? sup.MissingToTarget : 25;
                this.MarketService.AddToCart(sup.QualifiedItemId, qty);
                this.Notify(Loc.IsTurkish ? $"+{qty} {sup.DisplayName} sepete eklendi!" : $"Added +{qty} {sup.DisplayName} to cart!", true);
                Game1.playSound("smallSelect");
                return;
            }
            if (goMarketBtn.Contains(x, y))
            {
                this.NavigateToMarket(sup.DisplayName, false);
                return;
            }
        }
    }

    private void HandleSearchClick(Rectangle body, int x, int y)
    {
        Rectangle searchBox = new(body.X, body.Y, Math.Min(440, body.Width - 140), 36);
        Rectangle clearBtn = new(searchBox.Right + 10, body.Y, 96, 36);
        if (searchBox.Contains(x, y))
        {
            this.SearchFocused = true;
            Game1.playSound("smallSelect");
            return;
        }
        this.SearchFocused = false;
        if (clearBtn.Contains(x, y))
        {
            this.SearchQuery = "";
            this.ScrollOffset = 0;
            Game1.playSound("smallSelect");
        }
    }

    private List<CriticalSupplyStatus> GetVisibleSupplies()
    {
        return this.SupplyFilterMode switch
        {
            1 => this.FarmService.SupplyStatuses.Where(s => s.Urgency != SupplyUrgency.Healthy).ToList(),
            2 => this.FarmService.SupplyStatuses.Where(s => s.CanBuyInMarket).ToList(),
            _ => this.FarmService.SupplyStatuses
        };
    }

    public void Draw(SpriteBatch b, Rectangle area, int mouseX, int mouseY)
    {
        PcThemeConfig theme = this.HotReload.Theme;
        Rectangle pad = new(area.X + 16, area.Y + 12, area.Width - 32, area.Height - 24);
        this.ActiveScrollTrack = Rectangle.Empty;

        // Üst 4 KPI Kartı (88px yükseklik: 3 satır 1.0x keskin fontla hiç taşmaz)
        var st = this.FarmService.Stats;
        int gap = 10;
        int kpiW = (pad.Width - gap * 3) / 4;
        int alerts = this.FarmService.AlertCount;

        this.DrawKpi(b, new Rectangle(pad.X, pad.Y, kpiW, 88), Loc.Get("farm.kpi.alerts"), alerts > 0 ? Loc.Get("farm.kpi.alerts.bad", new { count = alerts }) : Loc.Get("farm.kpi.alerts.ok"), Loc.Get("farm.kpi.alerts.sub"), alerts > 0 ? theme.Danger : theme.Success, theme);
        this.DrawKpi(b, new Rectangle(pad.X + (kpiW + gap), pad.Y, kpiW, 88), Loc.Get("farm.kpi.machines"), Loc.Get("farm.kpi.machines.ready", new { count = st.TotalMachinesReady }), Loc.Get("farm.kpi.machines.sub", new { count = st.TotalMachinesIdle }), st.TotalMachinesReady > 0 ? theme.Success : theme.Accent, theme);
        this.DrawKpi(b, new Rectangle(pad.X + (kpiW + gap) * 2, pad.Y, kpiW, 88), Loc.Get("farm.kpi.harvest"), Loc.Get("farm.kpi.harvest.val", new { crops = st.ReadyCrops, trees = st.ReadyFruitTrees }), Loc.Get("farm.kpi.harvest.sub"), st.ReadyCrops + st.ReadyFruitTrees > 0 ? theme.Warning : theme.TextMuted, theme);
        this.DrawKpi(b, new Rectangle(pad.X + (kpiW + gap) * 3, pad.Y, kpiW, 88), Loc.Get("farm.kpi.silo"), Loc.Get("farm.kpi.silo.val", new { hay = st.SiloHay, cap = st.SiloCapacity }), Loc.Get("farm.kpi.silo.sub", new { total = st.TotalAnimals, unpet = st.UnpettedAnimals }), theme.Accent, theme);

        // Sekmeler
        int tabY = pad.Y + 98;
        string[] tabs = { Loc.Get("farm.tab.supplies", new { count = alerts }), Loc.Get("farm.tab.machines"), Loc.Get("farm.tab.search") };
        int[] tabWidths = { 246, 244, 282 };
        int tabX = pad.X;
        for (int i = 0; i < tabs.Length; i++)
        {
            bool active = this.ActiveTab == i;
            Rectangle r = new(tabX, tabY, tabWidths[i], 36);
            OsThemeRenderer.DrawButton(b, r, tabs[i], active ? theme.Accent * 0.28f : theme.CardBg, theme.CardHover, active ? theme.Accent : theme.WindowBorder, active ? theme.TextPrimary : theme.TextMuted, mouseX, mouseY, 1f, active);
            tabX += tabWidths[i] + 8;
        }
        OsThemeRenderer.DrawButton(b, new Rectangle(pad.Right - 180, tabY, 180, 36), Loc.Get("farm.rescan"), theme.CardBg, theme.CardHover, theme.WindowBorder, theme.TextPrimary, mouseX, mouseY, 1f);

        Rectangle body = new(pad.X, tabY + 46, pad.Width, pad.Bottom - (tabY + 46));
        if (this.ActiveTab == 0)
            this.DrawSuppliesTab(b, body, mouseX, mouseY, theme);
        else if (this.ActiveTab == 1)
            this.DrawMachinesTab(b, body, mouseX, mouseY, theme);
        else
            this.DrawSearchTab(b, body, mouseX, mouseY, theme);
    }

    private void DrawKpi(SpriteBatch b, Rectangle r, string label, string val, string sub, Color col, PcThemeConfig theme)
    {
        OsThemeRenderer.DrawPanel(b, r, theme.CardBg, theme.WindowBorder, 1);
        OsThemeRenderer.DrawRect(b, new Rectangle(r.X, r.Y, 4, r.Height), col);
        OsThemeRenderer.DrawTextTruncated(b, Game1.smallFont, label, new Vector2(r.X + 12, r.Y + 6), r.Width - 18, theme.TextMuted, 1f);
        OsThemeRenderer.DrawTextTruncated(b, Game1.smallFont, val, new Vector2(r.X + 12, r.Y + 32), r.Width - 18, col, 1f);
        OsThemeRenderer.DrawTextTruncated(b, Game1.smallFont, sub, new Vector2(r.X + 12, r.Y + 58), r.Width - 18, theme.TextMuted, 1f);
    }

    private void DrawSuppliesTab(SpriteBatch b, Rectangle body, int mouseX, int mouseY, PcThemeConfig theme)
    {
        Rectangle filterBtn = new(body.X, body.Y, 260, 36);
        Rectangle addAllBtn = new(filterBtn.Right + 10, body.Y, 376, 36);
        Rectangle goCartBtn = new(body.Right - 216, body.Y, 216, 36);

        int totalCnt = this.FarmService.SupplyStatuses.Count;
        int urgentCnt = this.FarmService.AlertCount;
        int buyableCnt = this.FarmService.SupplyStatuses.Count(s => s.CanBuyInMarket);

        string filterLabel = this.SupplyFilterMode switch
        {
            1 => Loc.IsTurkish ? $"Filtre: Acil ({urgentCnt}/{totalCnt})" : $"Filter: Urgent ({urgentCnt}/{totalCnt})",
            2 => Loc.IsTurkish ? $"Filtre: Market ({buyableCnt}/{totalCnt})" : $"Filter: Market ({buyableCnt}/{totalCnt})",
            _ => Loc.IsTurkish ? $"Filtre: Tümü ({totalCnt})" : $"Filter: All ({totalCnt})"
        };
        Color filterAccent = this.SupplyFilterMode == 1 ? theme.Danger : (this.SupplyFilterMode == 2 ? theme.Accent : theme.WindowBorder);
        OsThemeRenderer.DrawButton(b, filterBtn, filterLabel, this.SupplyFilterMode > 0 ? filterAccent * 0.25f : theme.CardBg, theme.CardHover, filterAccent, theme.TextPrimary, mouseX, mouseY, 1f, this.SupplyFilterMode > 0);
        OsThemeRenderer.DrawButton(b, addAllBtn, Loc.Get("farm.addall"), theme.Warning * 0.25f, theme.Warning * 0.45f, theme.Warning, theme.TextPrimary, mouseX, mouseY, 1f);
        OsThemeRenderer.DrawButton(b, goCartBtn, Loc.Get("farm.gocart", new { count = this.MarketService.CartTotalItems }), theme.Success * 0.25f, theme.Success * 0.45f, theme.Success, theme.TextPrimary, mouseX, mouseY, 1f);

        Rectangle listArea = new(body.X, body.Y + 46, body.Width - 22, body.Height - 46);
        var items = this.GetVisibleSupplies();
        int rowH = 114;
        this.MaxScroll = Math.Max(0, items.Count * (rowH + 8) - listArea.Height);
        this.ScrollOffset = Math.Clamp(this.ScrollOffset, 0, this.MaxScroll);

        if (items.Count == 0)
        {
            OsThemeRenderer.DrawPanel(b, new Rectangle(listArea.X, listArea.Y, listArea.Width, 64), theme.CardBg, theme.Success * 0.5f, 1);
            string okMsg = Loc.IsTurkish ? "Harika! Kritik seviyenin altında acil malzemeniz bulunmuyor." : "Great! All tracked supplies are above critical levels.";
            OsThemeRenderer.DrawText(b, Game1.smallFont, okMsg, new Vector2(listArea.X + 16, listArea.Y + 20), theme.Success, 1f);
            return;
        }

        Rectangle prevScissor = b.GraphicsDevice.ScissorRectangle;
        b.End();
        b.GraphicsDevice.ScissorRectangle = Rectangle.Intersect(b.GraphicsDevice.Viewport.Bounds, listArea);
        b.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp, null, new RasterizerState { ScissorTestEnable = true });

        for (int i = 0; i < items.Count; i++)
        {
            int ry = listArea.Y + i * (rowH + 8) - this.ScrollOffset;
            if (ry + rowH < listArea.Y || ry > listArea.Bottom)
                continue;

            var sup = items[i];
            Color statusCol = sup.Urgency == SupplyUrgency.Critical ? theme.Danger : (sup.Urgency == SupplyUrgency.Low ? theme.Warning : theme.Success);
            string badgeTxt = sup.Urgency == SupplyUrgency.Critical ? Loc.Get("farm.badge.critical") : (sup.Urgency == SupplyUrgency.Low ? Loc.Get("farm.badge.low") : Loc.Get("farm.badge.ok"));

            Rectangle card = new(listArea.X, ry, listArea.Width, rowH);
            OsThemeRenderer.DrawPanel(b, card, theme.CardBg, statusCol * 0.55f, 1);
            OsThemeRenderer.DrawRect(b, new Rectangle(card.X, card.Y, 5, card.Height), statusCol);

            OsThemeRenderer.DrawGameItemIcon(b, sup.QualifiedItemId, new Rectangle(card.X + 14, card.Y + 32, 48, 48));
            OsThemeRenderer.DrawTextTruncated(b, Game1.smallFont, sup.DisplayName, new Vector2(card.X + 72, card.Y + 12), 168, theme.TextPrimary, 1f);
            OsThemeRenderer.DrawBadge(b, new Rectangle(card.X + 244, card.Y + 12, 136, 28), badgeTxt, statusCol * 0.25f, statusCol, 1f);
            OsThemeRenderer.DrawWrappedText(b, Game1.smallFont, sup.MachineContext, new Rectangle(card.X + 72, card.Y + 48, 312, 60), theme.TextMuted, 1f);

            int barX = card.X + 392;
            int rightReserve = 376;
            int barW = Math.Max(110, card.Width - 392 - rightReserve);
            string stockLine = Loc.IsTurkish
                ? $"Stok: {sup.CurrentCount} / Eşik: {sup.MinThreshold} (Hedef: {sup.TargetStock})"
                : $"Stock: {sup.CurrentCount} / Min: {sup.MinThreshold} (Goal: {sup.TargetStock})";
            OsThemeRenderer.DrawTextTruncated(b, Game1.smallFont, stockLine, new Vector2(barX, card.Y + 20), barW + 10, theme.TextPrimary, 1f);
            Rectangle barBg = new(barX, card.Y + 58, barW, 20);
            OsThemeRenderer.DrawPanel(b, barBg, theme.Sidebar, theme.WindowBorder, 1);
            float fillRatio = Math.Clamp(sup.CurrentCount / (float)Math.Max(1, sup.TargetStock), 0f, 1f);
            OsThemeRenderer.DrawRect(b, new Rectangle(barBg.X + 1, barBg.Y + 1, (int)((barBg.Width - 2) * fillRatio), barBg.Height - 2), statusCol);

            if (sup.CanBuyInMarket)
            {
                Rectangle goMarketBtn = new(card.Right - 196, card.Y + 38, 186, 38);
                Rectangle addCartBtn = new(goMarketBtn.X - 166, card.Y + 38, 158, 38);
                int addQty = sup.MissingToTarget > 0 ? sup.MissingToTarget : 25;
                OsThemeRenderer.DrawButton(b, addCartBtn, Loc.Get("farm.add", new { qty = addQty }), theme.Success * 0.25f, theme.Success * 0.45f, theme.Success, theme.TextPrimary, mouseX, mouseY, 1f);
                OsThemeRenderer.DrawButton(b, goMarketBtn, Loc.Get("borsa.crops.viewmarket"), theme.Accent * 0.24f, theme.Accent * 0.44f, theme.Accent, theme.TextPrimary, mouseX, mouseY, 1f);
            }
            else
            {
                Rectangle hintBox = new(card.Right - 356, card.Y + 18, 344, 78);
                OsThemeRenderer.DrawWrappedText(b, Game1.smallFont, sup.SourceHint, hintBox, theme.TextMuted, 1f);
            }
        }

        b.End();
        b.GraphicsDevice.ScissorRectangle = prevScissor;
        b.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp);

        this.ActiveScrollTrack = new Rectangle(listArea.Right + 6, listArea.Y, 14, listArea.Height);
        OsThemeRenderer.DrawScrollbar(b, this.ActiveScrollTrack, this.ScrollOffset, this.MaxScroll, theme, mouseX, mouseY, this.DraggingScrollbar);
    }

    private void DrawMachinesTab(SpriteBatch b, Rectangle body, int mouseX, int mouseY, PcThemeConfig theme)
    {
        Rectangle listArea = new(body.X, body.Y, body.Width - 22, body.Height);
        var groups = this.FarmService.MachineGroups;
        if (groups.Count == 0)
        {
            OsThemeRenderer.DrawPanel(b, new Rectangle(listArea.X, listArea.Y, listArea.Width, 72), theme.CardBg, theme.WindowBorder, 1);
            string noMac = Loc.IsTurkish
                ? "Çiftlikte veya binalarda yerleştirilmiş makine henüz yok (Fırın, Fıçı, Kavanoz vb.)."
                : "No placed machines found on your farm or buildings yet (Furnaces, Kegs, Jars, etc.).";
            OsThemeRenderer.DrawText(b, Game1.smallFont, noMac, new Vector2(listArea.X + 16, listArea.Y + 22), theme.TextMuted, 1f);
            return;
        }

        int cols = listArea.Width >= 900 ? 3 : 2;
        int gap = 10;
        int cardW = (listArea.Width - (cols - 1) * gap) / cols;
        int cardH = 86;
        int rows = (groups.Count + cols - 1) / cols;
        this.MaxScroll = Math.Max(0, rows * (cardH + gap) - listArea.Height);
        this.ScrollOffset = Math.Clamp(this.ScrollOffset, 0, this.MaxScroll);

        for (int i = 0; i < groups.Count; i++)
        {
            int r = i / cols;
            int c = i % cols;
            int cx = listArea.X + c * (cardW + gap);
            int cy = listArea.Y + r * (cardH + gap) - this.ScrollOffset;
            if (cy + cardH < listArea.Y || cy > listArea.Bottom)
                continue;

            var g = groups[i];
            Rectangle card = new(cx, cy, cardW, cardH);
            OsThemeRenderer.DrawPanel(b, card, theme.CardBg, g.ReadyCount > 0 ? theme.Success * 0.7f : theme.WindowBorder, 1);
            OsThemeRenderer.DrawGameItemIcon(b, g.SampleQualifiedId, new Rectangle(card.X + 10, card.Y + 18, 48, 48));
            OsThemeRenderer.DrawTextTruncated(b, Game1.smallFont, $"{g.MachineName} ({g.Total})", new Vector2(card.X + 66, card.Y + 10), card.Width - 76, theme.TextPrimary, 1f);

            int py = card.Y + 46;
            string rLbl = Loc.IsTurkish ? $"Hazır:{g.ReadyCount}" : $"Rdy:{g.ReadyCount}";
            string wLbl = Loc.IsTurkish ? $"Aktif:{g.WorkingCount}" : $"Run:{g.WorkingCount}";
            string iLbl = Loc.IsTurkish ? $"Boş:{g.IdleCount}" : $"Idle:{g.IdleCount}";
            int bw = (card.Width - 88) / 3;
            OsThemeRenderer.DrawBadge(b, new Rectangle(card.X + 66, py, bw, 28), rLbl, theme.Success * 0.22f, theme.Success, 1f);
            OsThemeRenderer.DrawBadge(b, new Rectangle(card.X + 66 + bw + 6, py, bw, 28), wLbl, theme.Accent * 0.22f, theme.Accent, 1f);
            OsThemeRenderer.DrawBadge(b, new Rectangle(card.X + 66 + (bw + 6) * 2, py, bw, 28), iLbl, theme.Warning * 0.22f, theme.Warning, 1f);
        }

        this.ActiveScrollTrack = new Rectangle(listArea.Right + 6, listArea.Y, 14, listArea.Height);
        OsThemeRenderer.DrawScrollbar(b, this.ActiveScrollTrack, this.ScrollOffset, this.MaxScroll, theme, mouseX, mouseY, this.DraggingScrollbar);
    }

    private void DrawSearchTab(SpriteBatch b, Rectangle body, int mouseX, int mouseY, PcThemeConfig theme)
    {
        Rectangle searchBox = new(body.X, body.Y, Math.Min(440, body.Width - 140), 36);
        OsThemeRenderer.DrawPanel(b, searchBox, theme.Sidebar, this.SearchFocused ? theme.Accent : theme.WindowBorder, this.SearchFocused ? 2 : 1);
        string txt = string.IsNullOrEmpty(this.SearchQuery) && !this.SearchFocused
            ? Loc.Get("farm.search.hint")
            : this.SearchQuery + (this.SearchFocused && (Game1.currentGameTime.TotalGameTime.Milliseconds / 450) % 2 == 0 ? "|" : "");
        OsThemeRenderer.DrawTextTruncated(b, Game1.smallFont, txt, new Vector2(searchBox.X + 10, searchBox.Y + 6), searchBox.Width - 20, string.IsNullOrEmpty(this.SearchQuery) && !this.SearchFocused ? theme.TextMuted : theme.TextPrimary, 1f);
        OsThemeRenderer.DrawButton(b, new Rectangle(searchBox.Right + 10, body.Y, 104, 36), Loc.Get("farm.clear"), theme.CardBg, theme.CardHover, theme.WindowBorder, theme.TextMuted, mouseX, mouseY, 1f);

        Rectangle listArea = new(body.X, body.Y + 46, body.Width - 22, body.Height - 46);
        var filtered = string.IsNullOrWhiteSpace(this.SearchQuery)
            ? this.FarmService.AllStoredItems
            : this.FarmService.AllStoredItems.Where(x => x.DisplayName.Contains(this.SearchQuery.Trim(), StringComparison.OrdinalIgnoreCase)).ToList();

        int rowH = 62;
        this.MaxScroll = Math.Max(0, filtered.Count * (rowH + 6) - listArea.Height);
        this.ScrollOffset = Math.Clamp(this.ScrollOffset, 0, this.MaxScroll);

        Rectangle prevScissor = b.GraphicsDevice.ScissorRectangle;
        b.End();
        b.GraphicsDevice.ScissorRectangle = Rectangle.Intersect(b.GraphicsDevice.Viewport.Bounds, listArea);
        b.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp, null, new RasterizerState { ScissorTestEnable = true });

        for (int i = 0; i < filtered.Count; i++)
        {
            int ry = listArea.Y + i * (rowH + 6) - this.ScrollOffset;
            if (ry + rowH < listArea.Y || ry > listArea.Bottom)
                continue;

            var entry = filtered[i];
            Rectangle row = new(listArea.X, ry, listArea.Width, rowH);
            OsThemeRenderer.DrawPanel(b, row, theme.CardBg, theme.WindowBorder, 1);
            OsThemeRenderer.DrawGameItemIcon(b, entry.QualifiedItemId, new Rectangle(row.X + 10, ry + 11, 38, 38));
            string totLbl = Loc.IsTurkish ? $"{entry.DisplayName}  (Toplam: {entry.TotalCount})" : $"{entry.DisplayName}  (Total: {entry.TotalCount})";
            OsThemeRenderer.DrawTextTruncated(b, Game1.smallFont, totLbl, new Vector2(row.X + 58, ry + 6), row.Width - 76, theme.TextPrimary, 1f);
            OsThemeRenderer.DrawTextTruncated(b, Game1.smallFont, string.Join("  |  ", entry.Locations), new Vector2(row.X + 58, ry + 32), row.Width - 76, theme.TextMuted, 1f);
        }

        b.End();
        b.GraphicsDevice.ScissorRectangle = prevScissor;
        b.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp);

        this.ActiveScrollTrack = new Rectangle(listArea.Right + 6, listArea.Y, 14, listArea.Height);
        OsThemeRenderer.DrawScrollbar(b, this.ActiveScrollTrack, this.ScrollOffset, this.MaxScroll, theme, mouseX, mouseY, this.DraggingScrollbar);
    }
}
