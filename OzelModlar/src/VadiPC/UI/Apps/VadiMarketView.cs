using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using StardewValley;
using VadiPC.Config;
using VadiPC.Services;

namespace VadiPC.UI.Apps;

public sealed class VadiMarketView : IOsAppView
{
    private static readonly (string Key, string LocKey)[] Categories =
    {
        ("all", "market.cat.all"),
        ("deals", "market.cat.deals"),
        ("seeds", "market.cat.seeds"),
        ("saplings", "market.cat.saplings"),
        ("fertilizer", "market.cat.fertilizer"),
        ("materials", "market.cat.materials"),
        ("food", "market.cat.food"),
        ("other", "market.cat.other")
    };

    // 0: Default (Auto), 1: List (1 col), 2: Grid 3, 3: Grid 4, 4: Grid 5, 5: Grid 6, 6: Grid 7
    private const int ViewModeCount = 7;

    private readonly ShopScannerService Market;
    private readonly SaveStateService SaveService;
    private readonly HotReloadManager HotReload;
    private readonly Action<string, bool> Notify;

    private string ActiveTab = "all"; // all, deals, seeds, ..., __CART__, __CARGO__
    private string SearchQuery = "";
    private bool SearchFocused;
    private int ViewMode; // 0 = Default
    private bool ModdedOnly;
    private int SortMode;
    private bool InstantCourier;
    private int ScrollOffset;
    private int MaxScroll;
    private bool DraggingScrollbar;
    private Rectangle ActiveScrollTrack = Rectangle.Empty;

    // Ürün bazlı özel miktar penceresi (Per-Item Custom Quantity Popup)
    private MarketListing? QtyPopupItem;
    private string QtyPopupText = "10";

    // Hover Tooltip & Lookup Anything (F1) desteği
    private string? HoveredQualifiedItemId;
    private MarketListing? HoveredListing;
    private readonly Dictionary<string, Item?> ItemCache = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, MarketTooltipInfo> TooltipCache = new(StringComparer.OrdinalIgnoreCase);

    private List<MarketListing> Filtered = new();

    private sealed class MarketTooltipInfo
    {
        public string DisplayName { get; set; } = "";
        public string Description { get; set; } = "";
        public string? HarvestHeader { get; set; }
        public string? SellPricesLine { get; set; }
        public string? GrowthLine { get; set; }
        public int? HarvestBaseSellPrice { get; set; }
        public string? SimpleSellLine { get; set; }
        public string? EdibilityLine { get; set; }
    }

    public string AppId => "market";
    public string Title => Loc.Get("app.market.title");
    public int IconIndex => OsThemeRenderer.IconMarket;
    public bool IsTextInputFocused => this.SearchFocused || this.QtyPopupItem is not null;

    private int PopupParsedQty => int.TryParse(this.QtyPopupText, out int v) && v > 0 ? Math.Clamp(v, 1, 999) : 0;

    public VadiMarketView(ShopScannerService market, SaveStateService saveService, HotReloadManager hotReload, Action<string, bool> notify)
    {
        this.Market = market;
        this.SaveService = saveService;
        this.HotReload = hotReload;
        this.Notify = notify;
    }

    public void OnOpened()
    {
        this.SearchFocused = false;
        this.QtyPopupItem = null;
        this.DraggingScrollbar = false;
        this.Market.RefreshCatalog();
        this.RebuildFiltered();
    }

    public void JumpToSearch(string query)
    {
        this.ActiveTab = "all";
        this.ModdedOnly = false;
        this.SearchQuery = query ?? "";
        this.SearchFocused = false;
        this.QtyPopupItem = null;
        this.ScrollOffset = 0;
        this.Market.RefreshCatalog();
        this.RebuildFiltered();
    }

    public void JumpToCart()
    {
        this.ActiveTab = "__CART__";
        this.SearchFocused = false;
        this.QtyPopupItem = null;
        this.ScrollOffset = 0;
        this.Market.RefreshCatalog();
    }

    public void OnHotReload()
    {
        this.ItemCache.Clear();
        this.TooltipCache.Clear();
        this.Market.RefreshCatalog();
        this.RebuildFiltered();
    }

    public Item? GetHoveredItem()
    {
        if (this.QtyPopupItem is not null || string.IsNullOrWhiteSpace(this.HoveredQualifiedItemId))
            return null;
        return this.GetOrCreateItem(this.HoveredQualifiedItemId);
    }

    private Item? GetOrCreateItem(string qid)
    {
        if (this.ItemCache.TryGetValue(qid, out var cached))
            return cached;

        Item? created = null;
        try
        {
            created = ItemRegistry.Create(qid, 1, 0, allowNull: true);
        }
        catch
        {
            created = null;
        }
        this.ItemCache[qid] = created;
        return created;
    }

    private void ConfirmQtyPopup()
    {
        if (this.QtyPopupItem is null)
            return;

        int qty = this.PopupParsedQty;
        if (qty <= 0)
        {
            this.Notify(Loc.IsTurkish ? "Geçerli bir adet girin (1-999)." : "Enter a valid quantity (1-999).", false);
            Game1.playSound("cancel");
            return;
        }

        this.Market.AddToCart(this.QtyPopupItem.QualifiedItemId, qty);
        this.Notify($"+{qty} {this.QtyPopupItem.DisplayName}", true);
        Game1.playSound("coin");
        this.QtyPopupItem = null;
    }

    public void ReceiveTextInput(char character)
    {
        if (this.QtyPopupItem is not null)
        {
            if (character == '\b')
            {
                if (this.QtyPopupText.Length > 0)
                    this.QtyPopupText = this.QtyPopupText[..^1];
                return;
            }
            if (character == '\r' || character == '\n')
            {
                this.ConfirmQtyPopup();
                return;
            }
            if (char.IsDigit(character) && this.QtyPopupText.Length < 3)
                this.QtyPopupText += character;
            return;
        }

        if (!this.SearchFocused)
            return;

        if (character == '\b')
        {
            if (this.SearchQuery.Length > 0)
            {
                this.SearchQuery = this.SearchQuery[..^1];
                this.ScrollOffset = 0;
                this.RebuildFiltered();
            }
            return;
        }
        if (char.IsControl(character))
            return;
        if (this.SearchQuery.Length < 28)
        {
            this.SearchQuery += character;
            this.ScrollOffset = 0;
            this.RebuildFiltered();
        }
    }

    public void ReceiveKeyPress(Keys key)
    {
        if (this.QtyPopupItem is not null)
        {
            if (key == Keys.Escape)
            {
                this.QtyPopupItem = null;
                Game1.playSound("smallSelect");
            }
            else if (key == Keys.Enter)
            {
                this.ConfirmQtyPopup();
            }
            // Backspace sadece ReceiveTextInput('\b') ile işlenir (çift silme bug'ını önler!)
            return;
        }

        if (!this.SearchFocused)
            return;
        if (key == Keys.Escape || key == Keys.Enter)
            this.SearchFocused = false;
    }

    public void ReceiveScrollWheel(int direction)
    {
        if (this.QtyPopupItem is not null)
            return;
        int step = 72;
        this.ScrollOffset = Math.Clamp(this.ScrollOffset + (direction > 0 ? -step : step), 0, Math.Max(0, this.MaxScroll));
    }

    public void HandleLeftClickHeld(Rectangle area, int x, int y)
    {
        if (this.QtyPopupItem is not null)
            return;
        if (this.DraggingScrollbar && this.MaxScroll > 0 && this.ActiveScrollTrack.Height > 0)
            this.ScrollOffset = OsThemeRenderer.ScrollOffsetFromPointerY(this.ActiveScrollTrack, this.MaxScroll, y);
    }

    public void HandleReleaseLeftClick(int x, int y) => this.DraggingScrollbar = false;

    private (int Cols, int CardH, int Gap, bool IsList, bool IsCompactTile) GetGridMetrics(Rectangle gridArea)
    {
        return this.ViewMode switch
        {
            1 => (1, 66, 6, true, false),
            2 => (3, 174, 10, false, true),
            3 => (4, 174, 8, false, true),
            4 => (5, 174, 8, false, true),
            5 => (6, 174, 6, false, true),
            6 => (7, 174, 6, false, true),
            _ => (gridArea.Width >= 1140 ? 3 : (gridArea.Width >= 660 ? 2 : 1), 108, 12, false, false)
        };
    }

    private string GetViewModeLabel()
    {
        return this.ViewMode switch
        {
            1 => Loc.IsTurkish ? "Liste" : "List",
            2 => "Grid 3",
            3 => "Grid 4",
            4 => "Grid 5",
            5 => "Grid 6",
            6 => "Grid 7",
            _ => Loc.IsTurkish ? "Varsayılan" : "Default"
        };
    }

    private (Rectangle SearchBox, Rectangle ViewBtn, Rectangle ModBtn, Rectangle SortBtn) GetToolbarRects(Rectangle main)
    {
        Rectangle sortBtn = new(main.Right - 166, main.Y, 166, 36);
        Rectangle modBtn = new(sortBtn.X - 196, main.Y, 188, 36);
        Rectangle viewBtn = new(modBtn.X - 162, main.Y, 154, 36);
        Rectangle searchBox = new(main.X, main.Y, Math.Max(150, viewBtn.X - main.X - 8), 36);
        return (searchBox, viewBtn, modBtn, sortBtn);
    }

    private Rectangle GetQtyPopupRect(Rectangle area)
    {
        int w = 440;
        int h = 256;
        return new Rectangle(area.Center.X - w / 2, area.Center.Y - h / 2, w, h);
    }

    private void HandleQtyPopupClick(Rectangle area, int x, int y)
    {
        Rectangle pop = this.GetQtyPopupRect(area);
        if (!pop.Contains(x, y))
        {
            this.QtyPopupItem = null;
            Game1.playSound("smallSelect");
            return;
        }

        int[] presets = { 10, 25, 50, 100 };
        int pw = (pop.Width - 52) / 4;
        for (int i = 0; i < presets.Length; i++)
        {
            Rectangle pBtn = new(pop.X + 16 + i * (pw + 6), pop.Y + 132, pw, 32);
            if (pBtn.Contains(x, y))
            {
                this.QtyPopupText = presets[i].ToString();
                Game1.playSound("smallSelect");
                return;
            }
        }

        Rectangle addBtn = new(pop.Right - 186, pop.Bottom - 48, 170, 36);
        Rectangle cancelBtn = new(pop.X + 16, pop.Bottom - 48, 130, 36);
        if (addBtn.Contains(x, y)) { this.ConfirmQtyPopup(); return; }
        if (cancelBtn.Contains(x, y)) { this.QtyPopupItem = null; Game1.playSound("smallSelect"); }
    }

    public void HandleLeftClick(Rectangle area, int x, int y)
    {
        if (this.QtyPopupItem is not null)
        {
            this.HandleQtyPopupClick(area, x, y);
            return;
        }

        int sidebarW = 262;
        Rectangle sidebar = new(area.X, area.Y, sidebarW, area.Height);
        Rectangle main = new(area.X + sidebarW + 12, area.Y + 10, area.Width - sidebarW - 22, area.Height - 20);

        if (this.MaxScroll > 0 && this.ActiveScrollTrack.Height > 0)
        {
            Rectangle hitTrack = new(this.ActiveScrollTrack.X - 4, this.ActiveScrollTrack.Y, this.ActiveScrollTrack.Width + 8, this.ActiveScrollTrack.Height);
            if (hitTrack.Contains(x, y))
            {
                this.DraggingScrollbar = true;
                this.SearchFocused = false;
                this.ScrollOffset = OsThemeRenderer.ScrollOffsetFromPointerY(this.ActiveScrollTrack, this.MaxScroll, y);
                return;
            }
        }

        if (sidebar.Contains(x, y))
        {
            this.SearchFocused = false;
            int cy = sidebar.Y + 10;
            foreach (var (key, _) in Categories)
            {
                Rectangle btn = new(sidebar.X + 10, cy, sidebarW - 20, 34);
                if (btn.Contains(x, y))
                {
                    this.ActiveTab = key;
                    this.ScrollOffset = 0;
                    this.RebuildFiltered();
                    Game1.playSound("smallSelect");
                    return;
                }
                cy += 37;
            }

            cy += 12;
            Rectangle cartBtn = new(sidebar.X + 10, cy, sidebarW - 20, 38);
            if (cartBtn.Contains(x, y)) { this.ActiveTab = "__CART__"; this.ScrollOffset = 0; Game1.playSound("smallSelect"); return; }
            cy += 44;

            Rectangle cargoBtn = new(sidebar.X + 10, cy, sidebarW - 20, 38);
            if (cargoBtn.Contains(x, y)) { this.ActiveTab = "__CARGO__"; this.ScrollOffset = 0; Game1.playSound("smallSelect"); return; }

            Rectangle refreshBtn = new(sidebar.X + 10, sidebar.Bottom - 44, sidebarW - 20, 34);
            if (refreshBtn.Contains(x, y))
            {
                this.Market.RefreshCatalog();
                this.RebuildFiltered();
                this.Notify(Loc.IsTurkish ? $"Katalog yenilendi ({this.Market.CachedListings.Count} ürün)." : $"Catalog refreshed ({this.Market.CachedListings.Count} items).", true);
                Game1.playSound("coin");
            }
            return;
        }

        if (this.ActiveTab == "__CART__") { this.SearchFocused = false; this.HandleCartClick(main, x, y); return; }
        if (this.ActiveTab == "__CARGO__") { this.SearchFocused = false; this.HandleCargoClick(main, x, y); return; }

        var (searchBox, viewBtn, modFilterBtn, sortBtn) = this.GetToolbarRects(main);

        if (searchBox.Contains(x, y)) { this.SearchFocused = true; Game1.playSound("smallSelect"); return; }
        this.SearchFocused = false;

        if (viewBtn.Contains(x, y))
        {
            this.ViewMode = (this.ViewMode + 1) % ViewModeCount;
            this.ScrollOffset = 0;
            this.Notify(Loc.IsTurkish ? $"Görünüm: {this.GetViewModeLabel()}" : $"Layout: {this.GetViewModeLabel()}", true);
            Game1.playSound("smallSelect");
            return;
        }
        if (modFilterBtn.Contains(x, y)) { this.ModdedOnly = !this.ModdedOnly; this.ScrollOffset = 0; this.RebuildFiltered(); Game1.playSound("smallSelect"); return; }
        if (sortBtn.Contains(x, y)) { this.SortMode = (this.SortMode + 1) % 3; this.ScrollOffset = 0; this.RebuildFiltered(); Game1.playSound("smallSelect"); return; }

        Rectangle gridArea = new(main.X, main.Y + 48, main.Width - 22, main.Height - 48);
        if (!gridArea.Contains(x, y))
            return;

        var (cols, cardH, gap, isList, isCompactTile) = this.GetGridMetrics(gridArea);
        int cardW = (gridArea.Width - (cols - 1) * gap) / cols;

        for (int i = 0; i < this.Filtered.Count; i++)
        {
            int row = i / cols;
            int col = i % cols;
            int cx = gridArea.X + col * (cardW + gap);
            int cy = gridArea.Y + row * (cardH + gap) - this.ScrollOffset;
            if (cy + cardH < gridArea.Y || cy > gridArea.Bottom)
                continue;

            Rectangle card = new(cx, cy, cardW, cardH);
            if (!card.Contains(x, y))
                continue;

            var item = this.Filtered[i];

            if (isCompactTile)
            {
                int btnY = card.Bottom - 34;
                int halfW = (card.Width - 14) / 2;
                Rectangle b1 = new(card.X + 5, btnY, halfW, 28);
                Rectangle bCustom = new(b1.Right + 4, btnY, card.Right - (b1.Right + 9), 28);

                if (b1.Contains(x, y)) { this.Market.AddToCart(item.QualifiedItemId, 1); this.Notify($"+1 {item.DisplayName}", true); Game1.playSound("smallSelect"); return; }
                if (bCustom.Contains(x, y)) { this.QtyPopupItem = item; this.QtyPopupText = "10"; Game1.playSound("smallSelect"); return; }
            }
            else if (isList)
            {
                int btnY = card.Y + (card.Height - 30) / 2;
                Rectangle bCustom = new(card.Right - 102, btnY, 94, 30);
                Rectangle b5 = new(bCustom.X - 54, btnY, 48, 30);
                Rectangle b1 = new(b5.X - 54, btnY, 48, 30);

                if (b1.Contains(x, y)) { this.Market.AddToCart(item.QualifiedItemId, 1); this.Notify($"+1 {item.DisplayName}", true); Game1.playSound("smallSelect"); return; }
                if (b5.Contains(x, y)) { this.Market.AddToCart(item.QualifiedItemId, 5); this.Notify($"+5 {item.DisplayName}", true); Game1.playSound("smallSelect"); return; }
                if (bCustom.Contains(x, y)) { this.QtyPopupItem = item; this.QtyPopupText = "10"; Game1.playSound("smallSelect"); return; }
            }
            else
            {
                int btnY = card.Bottom - 36;
                Rectangle bCustom = new(card.Right - 102, btnY, 94, 28);
                Rectangle b5 = new(bCustom.X - 52, btnY, 46, 28);
                Rectangle b1 = new(b5.X - 52, btnY, 46, 28);

                if (b1.Contains(x, y)) { this.Market.AddToCart(item.QualifiedItemId, 1); this.Notify($"+1 {item.DisplayName}", true); Game1.playSound("smallSelect"); return; }
                if (b5.Contains(x, y)) { this.Market.AddToCart(item.QualifiedItemId, 5); this.Notify($"+5 {item.DisplayName}", true); Game1.playSound("smallSelect"); return; }
                if (bCustom.Contains(x, y)) { this.QtyPopupItem = item; this.QtyPopupText = "10"; Game1.playSound("smallSelect"); return; }
            }
        }
    }

    private void HandleCartClick(Rectangle main, int x, int y)
    {
        int footerH = 158;
        Rectangle listArea = new(main.X, main.Y + 36, main.Width - 22, main.Height - footerH - 44);
        Rectangle footer = new(main.X, main.Bottom - footerH, main.Width, footerH);

        Rectangle nextDayToggle = new(footer.X + 12, footer.Y + 10, 330, 36);
        Rectangle instantToggle = new(nextDayToggle.Right + 10, footer.Y + 10, 330, 36);
        Rectangle checkoutBtn = new(footer.Right - 210, footer.Bottom - 46, 198, 36);
        Rectangle clearBtn = new(checkoutBtn.X - 136, footer.Bottom - 46, 126, 36);

        if (nextDayToggle.Contains(x, y)) { this.InstantCourier = false; Game1.playSound("smallSelect"); return; }
        if (instantToggle.Contains(x, y) && this.HotReload.Rules.EnableInstantCourier) { this.InstantCourier = true; Game1.playSound("smallSelect"); return; }
        if (clearBtn.Contains(x, y) && this.Market.Cart.Count > 0)
        {
            this.Market.ClearCart();
            this.Notify(Loc.IsTurkish ? "Sepet temizlendi." : "Cart cleared.", true);
            Game1.playSound("trashcan");
            return;
        }
        if (checkoutBtn.Contains(x, y))
        {
            var (ok, msg) = this.Market.Checkout(this.InstantCourier);
            this.Notify(msg, ok);
            Game1.playSound(ok ? "purchase" : "cancel");
            this.RebuildFiltered();
            return;
        }

        if (!listArea.Contains(x, y))
            return;

        var entries = this.Market.Cart.ToList();
        int rowH = 68;
        for (int i = 0; i < entries.Count; i++)
        {
            int ry = listArea.Y + i * (rowH + 6) - this.ScrollOffset;
            if (ry + rowH < listArea.Y || ry > listArea.Bottom)
                continue;

            Rectangle rowRect = new(listArea.X, ry, listArea.Width, rowH);
            if (!rowRect.Contains(x, y))
                continue;

            string qid = entries[i].Key;
            int qty = entries[i].Value;

            Rectangle removeBtn = new(rowRect.Right - 46, ry + 18, 36, 32);
            Rectangle plus5 = new(removeBtn.X - 60, ry + 18, 54, 32);
            Rectangle plus1 = new(plus5.X - 52, ry + 18, 46, 32);
            Rectangle minus1 = new(plus1.X - 52, ry + 18, 46, 32);
            Rectangle minus5 = new(minus1.X - 58, ry + 18, 52, 32);

            if (removeBtn.Contains(x, y))
            {
                this.Market.UpdateCartQuantity(qid, -qty);
                this.Notify(Loc.IsTurkish ? "Ürün sepetten kaldırıldı." : "Item removed from cart.", true);
                Game1.playSound("trashcan");
                return;
            }
            if (minus5.Contains(x, y)) { this.Market.UpdateCartQuantity(qid, -5); Game1.playSound("smallSelect"); return; }
            if (minus1.Contains(x, y)) { this.Market.UpdateCartQuantity(qid, -1); Game1.playSound("smallSelect"); return; }
            if (plus1.Contains(x, y)) { this.Market.UpdateCartQuantity(qid, 1); Game1.playSound("smallSelect"); return; }
            if (plus5.Contains(x, y)) { this.Market.UpdateCartQuantity(qid, 5); Game1.playSound("smallSelect"); return; }
        }
    }

    private void HandleCargoClick(Rectangle main, int x, int y)
    {
        Rectangle claimBtn = new(main.Right - 260, main.Y + 4, 260, 38);
        if (claimBtn.Contains(x, y))
        {
            if (this.Market.ClaimableTotalCount == 0)
            {
                this.Notify(Loc.IsTurkish ? "Teslim alınacak kargo yok." : "No cargo to claim.", false);
                Game1.playSound("cancel");
                return;
            }
            var (claimed, rem) = this.Market.ClaimAllCargo();
            if (claimed > 0)
            {
                this.Notify(Loc.IsTurkish
                    ? (rem > 0 ? $"{claimed} ürün alındı ({rem} adet yer açılınca alınabilir)." : $"{claimed} kargo ürünü envantere alındı!")
                    : (rem > 0 ? $"Claimed {claimed} items ({rem} waiting for bag space)." : $"Claimed {claimed} items into inventory!"), true);
                Game1.playSound("coin");
            }
            else
            {
                this.Notify(Loc.IsTurkish ? "Envanteriniz dolu!" : "Inventory is full!", false);
                Game1.playSound("cancel");
            }
        }
    }

    private int CountForCategory(string key)
    {
        if (key == "all") return this.Market.CachedListings.Count;
        if (key == "deals") return this.Market.CachedListings.Count(x => x.IsFlashDeal);
        return this.Market.CachedListings.Count(x => x.CategoryKey.Equals(key, StringComparison.OrdinalIgnoreCase));
    }

    private static void DrawPriceWithStrike(SpriteBatch b, MarketListing item, int x, int y, int maxWidth, PcThemeConfig theme)
    {
        bool discounted = item.OriginalPrice > item.BasePrice;
        if (!discounted)
        {
            OsThemeRenderer.DrawTextTruncated(b, Game1.smallFont, Loc.FormatGold(item.BasePrice), new Vector2(x, y), maxWidth, theme.Warning, 1f);
            return;
        }

        string oldStr = Loc.FormatGold(item.OriginalPrice);
        string newStr = Loc.FormatGold(item.BasePrice);
        float oldW = Game1.smallFont.MeasureString(OsThemeRenderer.SanitizeForFont(Game1.smallFont, oldStr)).X;
        float newW = Game1.smallFont.MeasureString(OsThemeRenderer.SanitizeForFont(Game1.smallFont, newStr)).X;

        if (oldW + 10 + newW <= maxWidth)
        {
            OsThemeRenderer.DrawText(b, Game1.smallFont, oldStr, new Vector2(x, y), theme.TextMuted * 0.85f, 1f);
            OsThemeRenderer.DrawRect(b, new Rectangle(x - 1, y + 13, (int)oldW + 2, 2), theme.Danger);
            OsThemeRenderer.DrawText(b, Game1.smallFont, newStr, new Vector2(x + (int)oldW + 10, y), theme.Success, 1f);
        }
        else
        {
            OsThemeRenderer.DrawTextTruncated(b, Game1.smallFont, newStr, new Vector2(x, y), maxWidth, theme.Success, 1f);
        }
    }

    public void Draw(SpriteBatch b, Rectangle area, int mouseX, int mouseY)
    {
        this.HoveredQualifiedItemId = null;
        this.HoveredListing = null;
        PcThemeConfig theme = this.HotReload.Theme;
        int sidebarW = 262;
        Rectangle sidebar = new(area.X, area.Y, sidebarW, area.Height);
        Rectangle main = new(area.X + sidebarW + 12, area.Y + 10, area.Width - sidebarW - 22, area.Height - 20);
        this.ActiveScrollTrack = Rectangle.Empty;

        OsThemeRenderer.DrawRect(b, sidebar, theme.Sidebar);
        OsThemeRenderer.DrawRect(b, new Rectangle(sidebar.Right - 1, sidebar.Y, 1, sidebar.Height), theme.WindowBorder);

        int cy = sidebar.Y + 10;
        foreach (var (key, locKey) in Categories)
        {
            bool active = this.ActiveTab == key;
            bool isDeals = key == "deals";
            int cnt = this.CountForCategory(key);
            Rectangle btn = new(sidebar.X + 10, cy, sidebarW - 20, 34);
            Color hi = isDeals ? theme.Warning : theme.Accent;
            OsThemeRenderer.DrawButton(
                b, btn, $"{Loc.Get(locKey)} ({cnt})",
                active ? hi * 0.25f : Color.Transparent,
                theme.CardHover,
                active ? hi : (isDeals && cnt > 0 ? theme.Warning * 0.6f : Color.Transparent),
                active ? theme.TextPrimary : (isDeals && cnt > 0 ? theme.Warning : (cnt > 0 ? theme.TextMuted : theme.TextMuted * 0.55f)),
                mouseX, mouseY, 1f, active);
            cy += 37;
        }

        OsThemeRenderer.DrawRect(b, new Rectangle(sidebar.X + 12, cy + 4, sidebarW - 24, 1), theme.WindowBorder);
        cy += 12;

        int cartQty = this.Market.CartTotalItems;
        bool cartActive = this.ActiveTab == "__CART__";
        Rectangle cartBtn = new(sidebar.X + 10, cy, sidebarW - 20, 38);
        OsThemeRenderer.DrawButton(b, cartBtn, cartQty > 0 ? $"{Loc.Get("market.cart")} ({cartQty})" : Loc.Get("market.cart"), cartActive ? theme.Accent * 0.30f : theme.CardBg, theme.CardHover, cartQty > 0 ? theme.Accent : theme.WindowBorder, cartQty > 0 ? theme.TextPrimary : theme.TextMuted, mouseX, mouseY, 1f, cartActive);
        cy += 44;

        int claimQty = this.Market.ClaimableTotalCount;
        int pendingQty = this.Market.PendingTotalCount;
        bool cargoActive = this.ActiveTab == "__CARGO__";
        Rectangle cargoBtn = new(sidebar.X + 10, cy, sidebarW - 20, 38);
        string cargoText = claimQty > 0 ? $"{Loc.Get("market.cargo")} ({claimQty}!)" : (pendingQty > 0 ? $"{Loc.Get("market.cargo")} ({pendingQty})" : Loc.Get("market.cargo"));
        OsThemeRenderer.DrawButton(b, cargoBtn, cargoText, cargoActive ? theme.Success * 0.26f : theme.CardBg, theme.CardHover, claimQty > 0 ? theme.Success : theme.WindowBorder, claimQty > 0 ? theme.Success : theme.TextMuted, mouseX, mouseY, 1f, cargoActive);
        cy += 48;

        if (cy + 62 < sidebar.Bottom - 50)
        {
            Rectangle vipBox = new(sidebar.X + 10, cy, sidebarW - 20, 58);
            bool vip = this.Market.IsVadiPlusUnlocked;
            OsThemeRenderer.DrawPanel(b, vipBox, theme.CardBg, vip ? theme.Success : theme.Accent * 0.55f, 1);
            string vipTitle = Loc.IsTurkish ? (vip ? "VadiPlus VIP AKTİF" : "VadiPlus Kargo") : (vip ? "ValleyPlus VIP ON" : "ValleyPlus Cargo");
            string vipSub = vip
                ? (Loc.IsTurkish ? "Ücretsiz Kargo (%0)" : "FREE Shipping (0%)")
                : $"{Loc.FormatGold(this.SaveService.State.TotalMarketSpent)}/{Loc.FormatGold(this.HotReload.Rules.VadiPlusThresholdGold)}";
            OsThemeRenderer.DrawTextTruncated(b, Game1.smallFont, vipTitle, new Vector2(vipBox.X + 8, vipBox.Y + 4), vipBox.Width - 16, vip ? theme.Success : theme.Warning, 1f);
            OsThemeRenderer.DrawTextTruncated(b, Game1.smallFont, vipSub, new Vector2(vipBox.X + 8, vipBox.Y + 30), vipBox.Width - 16, theme.TextMuted, 1f);
        }

        Rectangle refreshBtn = new(sidebar.X + 10, sidebar.Bottom - 44, sidebarW - 20, 34);
        OsThemeRenderer.DrawButton(b, refreshBtn, Loc.Get("market.refresh"), theme.CardBg, theme.CardHover, theme.WindowBorder, theme.TextMuted, mouseX, mouseY, 1f);

        if (this.ActiveTab == "__CART__") this.DrawCartView(b, main, mouseX, mouseY, theme);
        else if (this.ActiveTab == "__CARGO__") this.DrawCargoView(b, main, mouseX, mouseY, theme);
        else this.DrawCatalogView(b, main, mouseX, mouseY, theme);

        // Ürün bazlı Özel Adet Penceresi (en üstte çizilir)
        if (this.QtyPopupItem is not null)
            this.DrawQtyPopup(b, area, mouseX, mouseY, theme);
    }

    private void DrawQtyPopup(SpriteBatch b, Rectangle area, int mouseX, int mouseY, PcThemeConfig theme)
    {
        var item = this.QtyPopupItem!;
        OsThemeRenderer.DrawRect(b, area, Color.Black * 0.55f);

        Rectangle pop = this.GetQtyPopupRect(area);
        OsThemeRenderer.DrawPanel(b, pop, theme.WindowBg, theme.Accent, 2, shadow: true);

        OsThemeRenderer.DrawGameItemIcon(b, item.QualifiedItemId, new Rectangle(pop.X + 16, pop.Y + 14, 44, 44));
        OsThemeRenderer.DrawTextTruncated(b, Game1.smallFont, item.DisplayName, new Vector2(pop.X + 70, pop.Y + 12), pop.Width - 86, theme.TextPrimary, 1f);
        DrawPriceWithStrike(b, item, pop.X + 70, pop.Y + 40, pop.Width - 86, theme);

        // Sayı giriş kutusu
        Rectangle inputBox = new(pop.X + 16, pop.Y + 76, pop.Width - 32, 42);
        OsThemeRenderer.DrawPanel(b, inputBox, theme.Sidebar, theme.Success, 2);
        string prompt = Loc.IsTurkish ? "Adet:" : "Quantity:";
        string caret = (Game1.currentGameTime.TotalGameTime.Milliseconds / 450) % 2 == 0 ? "|" : "";
        OsThemeRenderer.DrawText(b, Game1.smallFont, $"{prompt}  {this.QtyPopupText}{caret}", new Vector2(inputBox.X + 12, inputBox.Y + 8), theme.TextPrimary, 1f);

        int parsed = this.PopupParsedQty;
        long total = (long)item.BasePrice * parsed;
        OsThemeRenderer.DrawTextRightAligned(b, Game1.smallFont, Loc.FormatGold(total), inputBox.Right - 12, inputBox.Y + 8, theme.Warning, 1f);

        // Hızlı adet butonları
        int[] presets = { 10, 25, 50, 100 };
        int pw = (pop.Width - 52) / 4;
        for (int i = 0; i < presets.Length; i++)
        {
            Rectangle pBtn = new(pop.X + 16 + i * (pw + 6), pop.Y + 132, pw, 32);
            OsThemeRenderer.DrawButton(b, pBtn, presets[i].ToString(), theme.CardBg, theme.Accent * 0.35f, theme.WindowBorder, theme.TextPrimary, mouseX, mouseY, 1f);
        }

        string hint = Loc.IsTurkish ? "Sayı yazıp Enter'a basabilirsin." : "Type any number and press Enter.";
        OsThemeRenderer.DrawText(b, Game1.smallFont, hint, new Vector2(pop.X + 16, pop.Y + 174), theme.TextMuted, 1f);

        Rectangle cancelBtn = new(pop.X + 16, pop.Bottom - 48, 130, 36);
        Rectangle addBtn = new(pop.Right - 186, pop.Bottom - 48, 170, 36);
        OsThemeRenderer.DrawButton(b, cancelBtn, Loc.IsTurkish ? "İptal" : "Cancel", theme.CardBg, theme.Danger * 0.35f, theme.WindowBorder, theme.TextMuted, mouseX, mouseY, 1f);
        OsThemeRenderer.DrawButton(b, addBtn, Loc.IsTurkish ? "Sepete Ekle" : "Add to Cart", theme.Success * 0.30f, theme.Success * 0.50f, theme.Success, theme.TextPrimary, mouseX, mouseY, 1f);
    }

    private void DrawCatalogView(SpriteBatch b, Rectangle main, int mouseX, int mouseY, PcThemeConfig theme)
    {
        var (searchBox, viewBtn, modFilterBtn, sortBtn) = this.GetToolbarRects(main);

        OsThemeRenderer.DrawPanel(b, searchBox, theme.Sidebar, this.SearchFocused ? theme.Accent : theme.WindowBorder, this.SearchFocused ? 2 : 1);
        string displaySearch = string.IsNullOrEmpty(this.SearchQuery) && !this.SearchFocused
            ? Loc.Get("market.search.hint")
            : this.SearchQuery + (this.SearchFocused && (Game1.currentGameTime.TotalGameTime.Milliseconds / 450) % 2 == 0 ? "|" : "");
        OsThemeRenderer.DrawTextTruncated(b, Game1.smallFont, displaySearch, new Vector2(searchBox.X + 10, searchBox.Y + 6), searchBox.Width - 20, string.IsNullOrEmpty(this.SearchQuery) && !this.SearchFocused ? theme.TextMuted : theme.TextPrimary, 1f);

        OsThemeRenderer.DrawButton(b, viewBtn, this.GetViewModeLabel(), this.ViewMode > 0 ? theme.Accent * 0.22f : theme.CardBg, theme.CardHover, this.ViewMode > 0 ? theme.Accent : theme.WindowBorder, theme.TextPrimary, mouseX, mouseY, 1f, this.ViewMode > 0);
        OsThemeRenderer.DrawButton(b, modFilterBtn, this.ModdedOnly ? Loc.Get("market.modded.on") : Loc.Get("market.modded.off"), this.ModdedOnly ? theme.Accent * 0.25f : theme.CardBg, theme.CardHover, this.ModdedOnly ? theme.Accent : theme.WindowBorder, this.ModdedOnly ? theme.Accent : theme.TextMuted, mouseX, mouseY, 1f, this.ModdedOnly);

        string sortLabel = this.SortMode switch { 1 => Loc.Get("market.sort.asc"), 2 => Loc.Get("market.sort.desc"), _ => Loc.Get("market.sort.az") };
        OsThemeRenderer.DrawButton(b, sortBtn, sortLabel, theme.CardBg, theme.CardHover, theme.WindowBorder, theme.TextPrimary, mouseX, mouseY, 1f);

        Rectangle gridArea = new(main.X, main.Y + 48, main.Width - 22, main.Height - 48);
        var (cols, cardH, gap, isList, isCompactTile) = this.GetGridMetrics(gridArea);
        int cardW = (gridArea.Width - (cols - 1) * gap) / cols;

        int totalRows = (this.Filtered.Count + cols - 1) / cols;
        this.MaxScroll = Math.Max(0, totalRows * (cardH + gap) - gridArea.Height);
        this.ScrollOffset = Math.Clamp(this.ScrollOffset, 0, this.MaxScroll);

        if (this.Filtered.Count == 0)
        {
            string emptyMsg = this.ActiveTab == "fertilizer" && string.IsNullOrWhiteSpace(this.SearchQuery)
                ? Loc.Get("market.empty.fert")
                : Loc.Get("market.empty.default");
            OsThemeRenderer.DrawPanel(b, new Rectangle(gridArea.X, gridArea.Y, gridArea.Width, 72), theme.CardBg * 0.7f, theme.WindowBorder, 1);
            OsThemeRenderer.DrawTextTruncated(b, Game1.smallFont, emptyMsg, new Vector2(gridArea.X + 16, gridArea.Y + 22), gridArea.Width - 32, theme.TextMuted, 1f);
            return;
        }

        Rectangle prevScissor = b.GraphicsDevice.ScissorRectangle;
        b.End();
        b.GraphicsDevice.ScissorRectangle = Rectangle.Intersect(b.GraphicsDevice.Viewport.Bounds, gridArea);
        b.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp, null, new RasterizerState { ScissorTestEnable = true });

        string customBtnLbl = Loc.IsTurkish ? "+Adet" : "+Qty";

        for (int i = 0; i < this.Filtered.Count; i++)
        {
            int row = i / cols;
            int col = i % cols;
            int cx = gridArea.X + col * (cardW + gap);
            int cy = gridArea.Y + row * (cardH + gap) - this.ScrollOffset;
            if (cy + cardH < gridArea.Y || cy > gridArea.Bottom)
                continue;

            var item = this.Filtered[i];
            Rectangle card = new(cx, cy, cardW, cardH);
            bool hovered = this.QtyPopupItem is null && gridArea.Contains(mouseX, mouseY) && card.Contains(mouseX, mouseY);
            if (hovered)
            {
                this.HoveredQualifiedItemId = item.QualifiedItemId;
                this.HoveredListing = item;
            }
            Color border = item.IsFlashDeal ? theme.Warning * 0.85f : (hovered ? theme.Accent * 0.65f : theme.WindowBorder);
            OsThemeRenderer.DrawPanel(b, card, hovered ? theme.CardHover : theme.CardBg, border, item.IsFlashDeal ? 2 : 1);

            if (isCompactTile)
            {
                // Grid 3-7: 174px ferah dikey kart (yazı ve fiyat asla üst üste binmez!)
                int icSz = 42;
                Rectangle iconBg = new(card.X + 8, card.Y + 8, icSz, icSz);
                OsThemeRenderer.DrawPanel(b, iconBg, theme.Sidebar, theme.WindowBorder, 1);
                OsThemeRenderer.DrawGameItemIcon(b, item.QualifiedItemId, new Rectangle(iconBg.X + 3, iconBg.Y + 3, icSz - 6, icSz - 6));

                // İndirim rozeti (% işareti tam sığar: 76px)
                if (item.IsFlashDeal)
                    OsThemeRenderer.DrawBadge(b, new Rectangle(card.Right - 80, card.Y + 10, 74, 26), $"-{item.FlashDealPercent}%", theme.Warning * 0.30f, theme.Warning, 1f);
                else if (item.FriendDiscountPercent > 0)
                    OsThemeRenderer.DrawBadge(b, new Rectangle(card.Right - 80, card.Y + 10, 74, 26), $"-{item.FriendDiscountPercent}%", theme.Success * 0.25f, theme.Success, 1f);

                // Ürün adı (y: +56)
                OsThemeRenderer.DrawTextTruncated(b, Game1.smallFont, item.DisplayName, new Vector2(card.X + 8, card.Y + 56), card.Width - 16, theme.TextPrimary, 1f);

                // Fiyat (y: +86, indirimliyse üstü çizili eski + yeni)
                DrawPriceWithStrike(b, item, card.X + 8, card.Y + 88, card.Width - 16, theme);

                // Alt butonlar (y: +140..+168)
                int btnY = card.Bottom - 34;
                int halfW = (card.Width - 14) / 2;
                Rectangle b1 = new(card.X + 5, btnY, halfW, 28);
                Rectangle bCustom = new(b1.Right + 4, btnY, card.Right - (b1.Right + 9), 28);
                OsThemeRenderer.DrawButton(b, b1, "+1", theme.Sidebar, theme.Accent * 0.35f, theme.Accent * 0.7f, theme.TextPrimary, mouseX, mouseY, 1f);
                OsThemeRenderer.DrawButton(b, bCustom, bCustom.Width >= 88 ? customBtnLbl : "+...", theme.Sidebar, theme.Success * 0.35f, theme.Success * 0.7f, theme.TextPrimary, mouseX, mouseY, 1f);
            }
            else if (isList)
            {
                Rectangle iconBg = new(card.X + 8, card.Y + 10, 46, 46);
                OsThemeRenderer.DrawPanel(b, iconBg, theme.Sidebar, theme.WindowBorder, 1);
                OsThemeRenderer.DrawGameItemIcon(b, item.QualifiedItemId, new Rectangle(iconBg.X + 4, iconBg.Y + 4, 38, 38));

                int btnY = card.Y + (card.Height - 30) / 2;
                Rectangle bCustom = new(card.Right - 102, btnY, 94, 30);
                Rectangle b5 = new(bCustom.X - 54, btnY, 48, 30);
                Rectangle b1 = new(b5.X - 54, btnY, 48, 30);

                int priceX = b1.X - 220;
                int tx = iconBg.Right + 12;
                int nameMaxW = Math.Max(120, priceX - tx - 12);

                OsThemeRenderer.DrawTextTruncated(b, Game1.smallFont, item.DisplayName, new Vector2(tx, card.Y + 6), nameMaxW, theme.TextPrimary, 1f);
                string sub = $"{item.ShopSource} | {Loc.Get("market.stock", new { count = item.OwnedCount })}";
                OsThemeRenderer.DrawTextTruncated(b, Game1.smallFont, sub, new Vector2(tx, card.Y + 34), nameMaxW, theme.TextMuted, 1f);

                if (item.IsFlashDeal)
                    OsThemeRenderer.DrawBadge(b, new Rectangle(priceX, card.Y + 5, 78, 24), $"-{item.FlashDealPercent}%", theme.Warning * 0.28f, theme.Warning, 1f);
                else if (item.FriendDiscountPercent > 0)
                    OsThemeRenderer.DrawBadge(b, new Rectangle(priceX, card.Y + 5, 78, 24), $"-{item.FriendDiscountPercent}%", theme.Success * 0.25f, theme.Success, 1f);

                DrawPriceWithStrike(b, item, priceX, card.Y + 33, 210, theme);

                OsThemeRenderer.DrawButton(b, b1, "+1", theme.Sidebar, theme.Accent * 0.35f, theme.Accent * 0.7f, theme.TextPrimary, mouseX, mouseY, 1f);
                OsThemeRenderer.DrawButton(b, b5, "+5", theme.Sidebar, theme.Accent * 0.35f, theme.Accent * 0.7f, theme.TextPrimary, mouseX, mouseY, 1f);
                OsThemeRenderer.DrawButton(b, bCustom, customBtnLbl, theme.Sidebar, theme.Success * 0.35f, theme.Success * 0.7f, theme.TextPrimary, mouseX, mouseY, 1f);
            }
            else
            {
                Rectangle iconBg = new(card.X + 10, card.Y + 26, 56, 56);
                OsThemeRenderer.DrawPanel(b, iconBg, theme.Sidebar, theme.WindowBorder, 1);
                OsThemeRenderer.DrawGameItemIcon(b, item.QualifiedItemId, new Rectangle(iconBg.X + 5, iconBg.Y + 5, 46, 46));

                int tx = iconBg.Right + 10;
                int titleRightPad = 12;
                if (item.IsFlashDeal)
                {
                    OsThemeRenderer.DrawBadge(b, new Rectangle(card.Right - 86, card.Y + 7, 78, 26), $"-{item.FlashDealPercent}%", theme.Warning * 0.28f, theme.Warning, 1f);
                    titleRightPad = 94;
                }
                else if (item.FriendDiscountPercent > 0)
                {
                    OsThemeRenderer.DrawBadge(b, new Rectangle(card.Right - 86, card.Y + 7, 78, 26), $"-{item.FriendDiscountPercent}%", theme.Success * 0.25f, theme.Success, 1f);
                    titleRightPad = 94;
                }

                OsThemeRenderer.DrawTextTruncated(b, Game1.smallFont, item.DisplayName, new Vector2(tx, card.Y + 7), Math.Max(60, card.Width - (tx - card.X) - titleRightPad), theme.TextPrimary, 1f);

                string sub = $"{item.ShopSource} | {Loc.Get("market.stock", new { count = item.OwnedCount })}";
                OsThemeRenderer.DrawTextTruncated(b, Game1.smallFont, sub, new Vector2(tx, card.Y + 36), card.Width - (tx - card.X) - 10, theme.TextMuted, 1f);

                int btnY = card.Bottom - 36;
                Rectangle bCustom = new(card.Right - 102, btnY, 94, 28);
                Rectangle b5 = new(bCustom.X - 52, btnY, 46, 28);
                Rectangle b1 = new(b5.X - 52, btnY, 46, 28);

                DrawPriceWithStrike(b, item, tx, card.Bottom - 35, Math.Max(60, b1.X - tx - 6), theme);

                OsThemeRenderer.DrawButton(b, b1, "+1", theme.Sidebar, theme.Accent * 0.35f, theme.Accent * 0.7f, theme.TextPrimary, mouseX, mouseY, 1f);
                OsThemeRenderer.DrawButton(b, b5, "+5", theme.Sidebar, theme.Accent * 0.35f, theme.Accent * 0.7f, theme.TextPrimary, mouseX, mouseY, 1f);
                OsThemeRenderer.DrawButton(b, bCustom, customBtnLbl, theme.Sidebar, theme.Success * 0.35f, theme.Success * 0.7f, theme.TextPrimary, mouseX, mouseY, 1f);
            }
        }

        b.End();
        b.GraphicsDevice.ScissorRectangle = prevScissor;
        b.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp);

        this.ActiveScrollTrack = new Rectangle(gridArea.Right + 6, gridArea.Y, 14, gridArea.Height);
        OsThemeRenderer.DrawScrollbar(b, this.ActiveScrollTrack, this.ScrollOffset, this.MaxScroll, theme, mouseX, mouseY, this.DraggingScrollbar);
    }

    private void DrawCartView(SpriteBatch b, Rectangle main, int mouseX, int mouseY, PcThemeConfig theme)
    {
        OsThemeRenderer.DrawText(b, Game1.smallFont, Loc.Get("market.cart.title"), new Vector2(main.X, main.Y + 2), theme.TextPrimary, 1f);

        int footerH = 158;
        Rectangle listArea = new(main.X, main.Y + 36, main.Width - 22, main.Height - footerH - 44);
        Rectangle footer = new(main.X, main.Bottom - footerH, main.Width, footerH);

        var map = this.Market.CachedListings.ToDictionary(x => x.QualifiedItemId, StringComparer.OrdinalIgnoreCase);
        var entries = this.Market.Cart.ToList();
        int rowH = 68;
        this.MaxScroll = Math.Max(0, entries.Count * (rowH + 6) - listArea.Height);
        this.ScrollOffset = Math.Clamp(this.ScrollOffset, 0, this.MaxScroll);

        if (entries.Count == 0)
        {
            OsThemeRenderer.DrawPanel(b, listArea, theme.CardBg * 0.5f, theme.WindowBorder, 1);
            OsThemeRenderer.DrawText(b, Game1.smallFont, Loc.Get("market.cart.empty"), new Vector2(listArea.X + 20, listArea.Y + 26), theme.TextMuted, 1f);
        }
        else
        {
            Rectangle prevScissor = b.GraphicsDevice.ScissorRectangle;
            b.End();
            b.GraphicsDevice.ScissorRectangle = Rectangle.Intersect(b.GraphicsDevice.Viewport.Bounds, listArea);
            b.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp, null, new RasterizerState { ScissorTestEnable = true });

            for (int i = 0; i < entries.Count; i++)
            {
                int ry = listArea.Y + i * (rowH + 6) - this.ScrollOffset;
                if (ry + rowH < listArea.Y || ry > listArea.Bottom)
                    continue;

                string qid = entries[i].Key;
                int qty = entries[i].Value;
                map.TryGetValue(qid, out var item);
                string name = item?.DisplayName ?? qid;
                long linePrice = (long)(item?.BasePrice ?? 0) * qty;

                Rectangle rowRect = new(listArea.X, ry, listArea.Width, rowH);
                if (this.QtyPopupItem is null && listArea.Contains(mouseX, mouseY) && rowRect.Contains(mouseX, mouseY))
                {
                    this.HoveredQualifiedItemId = qid;
                    this.HoveredListing = item;
                }
                OsThemeRenderer.DrawPanel(b, rowRect, theme.CardBg, theme.WindowBorder, 1);
                OsThemeRenderer.DrawGameItemIcon(b, qid, new Rectangle(rowRect.X + 12, ry + 12, 44, 44));

                Rectangle removeBtn = new(rowRect.Right - 46, ry + 18, 36, 32);
                Rectangle plus5 = new(removeBtn.X - 60, ry + 18, 54, 32);
                Rectangle plus1 = new(plus5.X - 52, ry + 18, 46, 32);
                Rectangle minus1 = new(plus1.X - 52, ry + 18, 46, 32);
                Rectangle minus5 = new(minus1.X - 58, ry + 18, 52, 32);

                int textMaxW = Math.Max(120, minus5.X - (rowRect.X + 76));
                OsThemeRenderer.DrawTextTruncated(b, Game1.smallFont, $"{name}  x{qty}", new Vector2(rowRect.X + 66, ry + 8), textMaxW, theme.TextPrimary, 1f);
                OsThemeRenderer.DrawText(b, Game1.smallFont, Loc.FormatGold(linePrice), new Vector2(rowRect.X + 66, ry + 36), theme.Warning, 1f);

                OsThemeRenderer.DrawButton(b, minus5, "-5", theme.Sidebar, theme.Danger * 0.35f, theme.WindowBorder, theme.TextPrimary, mouseX, mouseY, 1f);
                OsThemeRenderer.DrawButton(b, minus1, "-1", theme.Sidebar, theme.Danger * 0.35f, theme.WindowBorder, theme.TextPrimary, mouseX, mouseY, 1f);
                OsThemeRenderer.DrawButton(b, plus1, "+1", theme.Sidebar, theme.Success * 0.35f, theme.WindowBorder, theme.TextPrimary, mouseX, mouseY, 1f);
                OsThemeRenderer.DrawButton(b, plus5, "+5", theme.Sidebar, theme.Success * 0.35f, theme.WindowBorder, theme.TextPrimary, mouseX, mouseY, 1f);
                OsThemeRenderer.DrawButton(b, removeBtn, "X", theme.Danger * 0.25f, theme.Danger * 0.55f, theme.Danger, theme.TextPrimary, mouseX, mouseY, 1f);
            }

            b.End();
            b.GraphicsDevice.ScissorRectangle = prevScissor;
            b.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp);

            this.ActiveScrollTrack = new Rectangle(listArea.Right + 6, listArea.Y, 14, listArea.Height);
            OsThemeRenderer.DrawScrollbar(b, this.ActiveScrollTrack, this.ScrollOffset, this.MaxScroll, theme, mouseX, mouseY, this.DraggingScrollbar);
        }

        OsThemeRenderer.DrawPanel(b, footer, theme.Sidebar, theme.WindowBorder, 1);

        int nextPct = this.Market.GetEffectiveShippingPercent(false);
        int instPct = this.Market.GetEffectiveShippingPercent(true);
        string nextLbl = nextPct == 0 ? Loc.Get("market.cart.nextday.free") : Loc.Get("market.cart.nextday", new { pct = nextPct });
        string instLbl = Loc.Get("market.cart.instant", new { pct = instPct });

        Rectangle nextDayToggle = new(footer.X + 12, footer.Y + 10, 330, 36);
        OsThemeRenderer.DrawButton(b, nextDayToggle, nextLbl, !this.InstantCourier ? theme.Accent * 0.3f : theme.CardBg, theme.CardHover, !this.InstantCourier ? theme.Accent : theme.WindowBorder, theme.TextPrimary, mouseX, mouseY, 1f, !this.InstantCourier);

        Rectangle instantToggle = new(nextDayToggle.Right + 10, footer.Y + 10, 330, 36);
        OsThemeRenderer.DrawButton(b, instantToggle, instLbl, this.InstantCourier ? theme.Warning * 0.3f : theme.CardBg, theme.CardHover, this.InstantCourier ? theme.Warning : theme.WindowBorder, theme.TextPrimary, mouseX, mouseY, 1f, this.InstantCourier);

        string vipLine = this.Market.IsVadiPlusUnlocked
            ? Loc.Get("market.cart.vip.unlocked")
            : Loc.Get("market.cart.vip.progress", new { cur = Loc.FormatGold(this.SaveService.State.TotalMarketSpent), goal = Loc.FormatGold(this.HotReload.Rules.VadiPlusThresholdGold) });
        OsThemeRenderer.DrawTextTruncated(b, Game1.smallFont, vipLine, new Vector2(footer.X + 14, footer.Y + 54), footer.Width - 28, this.Market.IsVadiPlusUnlocked ? theme.Success : theme.Accent, 1f);

        var (subtotal, bulkSavings, fee, total) = this.Market.CalculateCartTotals(this.InstantCourier);
        string summary = Loc.Get("market.cart.summary", new { sub = Loc.FormatGold(subtotal), bulk = Loc.FormatGold(bulkSavings), fee = Loc.FormatGold(fee) });
        OsThemeRenderer.DrawTextTruncated(b, Game1.smallFont, summary, new Vector2(footer.X + 14, footer.Y + 84), footer.Width - 360, bulkSavings > 0 ? theme.Success : theme.TextMuted, 1f);
        OsThemeRenderer.DrawText(b, Game1.smallFont, Loc.Get("market.cart.total", new { total = Loc.FormatGold(total) }), new Vector2(footer.X + 14, footer.Y + 116), theme.Warning, 1f);

        Rectangle checkoutBtn = new(footer.Right - 210, footer.Bottom - 46, 198, 36);
        Rectangle clearBtn = new(checkoutBtn.X - 136, footer.Bottom - 46, 126, 36);
        OsThemeRenderer.DrawButton(b, clearBtn, Loc.Get("market.cart.clear"), theme.CardBg, theme.Danger * 0.35f, theme.Danger * 0.7f, theme.TextPrimary, mouseX, mouseY, 1f);
        OsThemeRenderer.DrawButton(b, checkoutBtn, Loc.Get("market.cart.checkout"), theme.Success * 0.30f, theme.Success * 0.50f, theme.Success, theme.TextPrimary, mouseX, mouseY, 1f);
    }

    private void DrawCargoView(SpriteBatch b, Rectangle main, int mouseX, int mouseY, PcThemeConfig theme)
    {
        OsThemeRenderer.DrawText(b, Game1.smallFont, Loc.Get("market.cargo.title"), new Vector2(main.X, main.Y + 6), theme.TextPrimary, 1f);

        Rectangle claimBtn = new(main.Right - 260, main.Y + 4, 260, 38);
        OsThemeRenderer.DrawButton(b, claimBtn, Loc.Get("market.cargo.claim"), theme.Success * 0.3f, theme.Success * 0.5f, theme.Success, theme.TextPrimary, mouseX, mouseY, 1f);

        int halfH = (main.Height - 68) / 2;
        Rectangle readyPanel = new(main.X, main.Y + 50, main.Width, halfH);
        Rectangle pendingPanel = new(main.X, readyPanel.Bottom + 12, main.Width, halfH);

        OsThemeRenderer.DrawPanel(b, readyPanel, theme.CardBg, theme.Success * 0.55f, 1);
        OsThemeRenderer.DrawText(b, Game1.smallFont, Loc.Get("market.cargo.ready.title", new { count = this.Market.ClaimableTotalCount }), new Vector2(readyPanel.X + 14, readyPanel.Y + 10), theme.Success, 1f);

        var claimable = this.SaveService.State.ClaimableCargo;
        if (claimable.Count == 0)
            OsThemeRenderer.DrawText(b, Game1.smallFont, Loc.Get("market.cargo.ready.empty"), new Vector2(readyPanel.X + 14, readyPanel.Y + 46), theme.TextMuted, 1f);
        else
        {
            int y = readyPanel.Y + 44;
            int maxShow = Math.Max(3, (readyPanel.Height - 52) / 36);
            foreach (var item in claimable.Take(maxShow))
            {
                Rectangle rowHit = new(readyPanel.X + 10, y - 2, readyPanel.Width - 20, 34);
                if (this.QtyPopupItem is null && rowHit.Contains(mouseX, mouseY))
                    this.HoveredQualifiedItemId = item.QualifiedItemId;
                OsThemeRenderer.DrawGameItemIcon(b, item.QualifiedItemId, new Rectangle(readyPanel.X + 14, y, 30, 30));
                OsThemeRenderer.DrawText(b, Game1.smallFont, $"{item.DisplayName}  x{item.Quantity}", new Vector2(readyPanel.X + 54, y + 2), theme.TextPrimary, 1f);
                y += 36;
            }
        }

        OsThemeRenderer.DrawPanel(b, pendingPanel, theme.CardBg, theme.WindowBorder, 1);
        OsThemeRenderer.DrawText(b, Game1.smallFont, Loc.Get("market.cargo.pending.title", new { count = this.Market.PendingTotalCount }), new Vector2(pendingPanel.X + 14, pendingPanel.Y + 10), theme.Accent, 1f);

        var pending = this.SaveService.State.PendingCargo;
        if (pending.Count == 0)
            OsThemeRenderer.DrawText(b, Game1.smallFont, Loc.Get("market.cargo.pending.empty"), new Vector2(pendingPanel.X + 14, pendingPanel.Y + 46), theme.TextMuted, 1f);
        else
        {
            int y = pendingPanel.Y + 44;
            int maxShow = Math.Max(3, (pendingPanel.Height - 52) / 36);
            foreach (var item in pending.Take(maxShow))
            {
                Rectangle rowHit = new(pendingPanel.X + 10, y - 2, pendingPanel.Width - 20, 34);
                if (this.QtyPopupItem is null && rowHit.Contains(mouseX, mouseY))
                    this.HoveredQualifiedItemId = item.QualifiedItemId;
                OsThemeRenderer.DrawGameItemIcon(b, item.QualifiedItemId, new Rectangle(pendingPanel.X + 14, y, 30, 30));
                OsThemeRenderer.DrawText(b, Game1.smallFont, $"{item.DisplayName}  x{item.Quantity} {Loc.Get("market.cargo.tomorrow")}", new Vector2(pendingPanel.X + 54, y + 2), theme.TextPrimary, 1f);
                y += 36;
            }
        }
    }

    public void DrawOverlay(SpriteBatch b, Rectangle contentArea, int mouseX, int mouseY)
    {
        if (this.QtyPopupItem is not null || string.IsNullOrWhiteSpace(this.HoveredQualifiedItemId))
            return;

        MarketTooltipInfo info = this.GetOrBuildTooltip(this.HoveredQualifiedItemId);
        PcThemeConfig theme = this.HotReload.Theme;
        bool tr = Loc.IsTurkish;

        int tipW = 460;
        int innerW = tipW - 28;
        int lineH = 26;

        List<(string Text, Color Color)> rows = new();

        if (!string.IsNullOrWhiteSpace(info.Description))
        {
            foreach (string dl in OsThemeRenderer.WrapLines(Game1.smallFont, info.Description, innerW, 1f).Take(5))
                rows.Add((dl, theme.TextMuted));
        }

        if (!string.IsNullOrWhiteSpace(info.HarvestHeader))
        {
            rows.Add(("---", theme.WindowBorder));
            rows.Add((info.HarvestHeader, theme.Success));
            if (!string.IsNullOrWhiteSpace(info.GrowthLine))
                rows.Add((info.GrowthLine, theme.Accent));
            if (!string.IsNullOrWhiteSpace(info.SellPricesLine))
                rows.Add((info.SellPricesLine, theme.Warning));

            if (info.HarvestBaseSellPrice.HasValue && this.HoveredListing is not null && this.HoveredListing.BasePrice > 0)
            {
                int diff = info.HarvestBaseSellPrice.Value - this.HoveredListing.BasePrice;
                string sign = diff >= 0 ? "+" : "";
                string profitLbl = tr
                    ? $"İlk Hasat Net Kar: {sign}{Loc.FormatGold(diff)}"
                    : $"1st Harvest Net: {sign}{Loc.FormatGold(diff)}";
                rows.Add((profitLbl, diff >= 0 ? theme.Success : theme.Warning));
            }
        }
        else if (!string.IsNullOrWhiteSpace(info.SimpleSellLine) || !string.IsNullOrWhiteSpace(info.EdibilityLine))
        {
            rows.Add(("---", theme.WindowBorder));
            if (!string.IsNullOrWhiteSpace(info.SimpleSellLine))
                rows.Add((info.SimpleSellLine, theme.Warning));
            if (!string.IsNullOrWhiteSpace(info.EdibilityLine))
                rows.Add((info.EdibilityLine, theme.Success));
        }

        string footerHint = tr ? "F1: Lookup Anything ile detay" : "F1: Lookup Anything details";
        rows.Add(("---", theme.WindowBorder));
        rows.Add((footerHint, theme.TextMuted * 0.85f));

        int headerH = 56;
        int bodyH = 0;
        foreach (var (txt, _) in rows)
            bodyH += txt == "---" ? 10 : lineH;

        int tipH = headerH + bodyH + 14;
        int tx = mouseX + 22;
        int ty = mouseY + 18;

        int vw = Game1.uiViewport.Width;
        int vh = Game1.uiViewport.Height;
        if (tx + tipW > vw - 12)
            tx = mouseX - tipW - 16;
        if (tx < 12)
            tx = 12;
        if (ty + tipH > vh - 12)
            ty = vh - tipH - 12;
        if (ty < 12)
            ty = 12;

        Rectangle box = new(tx, ty, tipW, tipH);
        OsThemeRenderer.DrawPanel(b, box, theme.TitleBar * 0.97f, theme.Accent * 0.85f, 2, shadow: true);
        OsThemeRenderer.DrawRect(b, new Rectangle(box.X, box.Y, box.Width, 3), theme.Accent);

        // Header: icon + item name + shop source
        OsThemeRenderer.DrawGameItemIcon(b, this.HoveredQualifiedItemId, new Rectangle(box.X + 12, box.Y + 12, 36, 36));
        OsThemeRenderer.DrawTextTruncated(b, Game1.smallFont, info.DisplayName, new Vector2(box.X + 56, box.Y + 10), tipW - 70, theme.TextPrimary, 1f);
        if (this.HoveredListing is not null)
        {
            string shopSub = $"{this.HoveredListing.ShopSource}  |  {Loc.FormatGold(this.HoveredListing.BasePrice)}";
            OsThemeRenderer.DrawTextTruncated(b, Game1.smallFont, shopSub, new Vector2(box.X + 56, box.Y + 34), tipW - 70, theme.Warning, 1f);
        }

        int ry = box.Y + headerH + 6;
        foreach (var (txt, col) in rows)
        {
            if (txt == "---")
            {
                OsThemeRenderer.DrawRect(b, new Rectangle(box.X + 14, ry + 4, innerW, 1), col * 0.7f);
                ry += 10;
                continue;
            }
            OsThemeRenderer.DrawTextTruncated(b, Game1.smallFont, txt, new Vector2(box.X + 14, ry), innerW, col, 1f);
            ry += lineH;
        }
    }

    private MarketTooltipInfo GetOrBuildTooltip(string qid)
    {
        if (this.TooltipCache.TryGetValue(qid, out var cached))
            return cached;

        bool tr = Loc.IsTurkish;
        var info = new MarketTooltipInfo();
        Item? item = this.GetOrCreateItem(qid);

        if (item is null)
        {
            info.DisplayName = this.HoveredListing?.DisplayName ?? qid;
            this.TooltipCache[qid] = info;
            return info;
        }

        info.DisplayName = item.DisplayName;
        try
        {
            string desc = item.getDescription() ?? "";
            info.Description = desc.Replace("\r", " ").Replace("\n", " ").Trim();
        }
        catch
        {
            info.Description = "";
        }

        string rawId = item.ItemId;

        // 1. Tohum kontrolü (Vanilla & Modlu ekinler: Game1.cropData)
        if (!string.IsNullOrEmpty(rawId) && Game1.cropData is not null && Game1.cropData.TryGetValue(rawId, out var cropData) && cropData is not null)
        {
            int totalDays = cropData.DaysInPhase?.Sum() ?? 0;
            int regrow = cropData.RegrowDays;
            Item? harvest = null;
            if (!string.IsNullOrWhiteSpace(cropData.HarvestItemId))
            {
                try { harvest = ItemRegistry.Create(cropData.HarvestItemId, 1, 0, allowNull: true); }
                catch { harvest = null; }
            }

            if (harvest is not null)
            {
                int baseSell = Math.Max(0, harvest.sellToStorePrice());
                int silverSell = (int)(baseSell * 1.25f);
                int goldSell = (int)(baseSell * 1.50f);

                info.HarvestHeader = tr ? $"Hasat: {harvest.DisplayName}" : $"Harvest: {harvest.DisplayName}";
                info.HarvestBaseSellPrice = baseSell;
                info.SellPricesLine = tr
                    ? $"Satış: {baseSell}g | Gümüş: {silverSell}g | Altın: {goldSell}g"
                    : $"Sell: {baseSell}g | Silver: {silverSell}g | Gold: {goldSell}g";
            }

            if (totalDays > 0)
            {
                info.GrowthLine = regrow > 0
                    ? (tr ? $"Büyüme: {totalDays} gün (Her {regrow} günde tekrar)" : $"Growth: {totalDays} days (Regrows every {regrow}d)")
                    : (tr ? $"Büyüme: {totalDays} gün" : $"Growth: {totalDays} days");
            }
        }
        // 2. Meyve ağacı fidanı kontrolü (Vanilla & Modlu ağaçlar: Game1.fruitTreeData)
        else if (!string.IsNullOrEmpty(rawId) && Game1.fruitTreeData is not null && Game1.fruitTreeData.TryGetValue(rawId, out var treeData) && treeData?.Fruit is { Count: > 0 })
        {
            string? fruitId = treeData.Fruit[0]?.ItemId;
            Item? fruit = null;
            if (!string.IsNullOrWhiteSpace(fruitId))
            {
                try { fruit = ItemRegistry.Create(fruitId, 1, 0, allowNull: true); }
                catch { fruit = null; }
            }

            if (fruit is not null)
            {
                int baseSell = Math.Max(0, fruit.sellToStorePrice());
                int silverSell = (int)(baseSell * 1.25f);
                int goldSell = (int)(baseSell * 1.50f);

                info.HarvestHeader = tr ? $"Meyve: {fruit.DisplayName}" : $"Fruit: {fruit.DisplayName}";
                info.SellPricesLine = tr
                    ? $"Satış: {baseSell}g | Gümüş: {silverSell}g | Altın: {goldSell}g"
                    : $"Sell: {baseSell}g | Silver: {silverSell}g | Gold: {goldSell}g";
                info.GrowthLine = tr ? "Büyüme: 28 gün (Her gün meyve verir)" : "Growth: 28 days (Produces daily in season)";
            }
        }
        else
        {
            int sellVal = item.sellToStorePrice();
            if (sellVal > 0)
                info.SimpleSellLine = tr ? $"Satış Değeri: {Loc.FormatGold(sellVal)}" : $"Sell Value: {Loc.FormatGold(sellVal)}";

            if (item is StardewValley.Object obj && obj.Edibility > 0)
            {
                int energy = obj.staminaRecoveredOnConsumption();
                int health = obj.healthRecoveredOnConsumption();
                info.EdibilityLine = tr
                    ? $"Enerji: +{energy}  |  Can: +{health}"
                    : $"Energy: +{energy}  |  Health: +{health}";
            }
        }

        this.TooltipCache[qid] = info;
        return info;
    }

    private void RebuildFiltered()
    {
        IEnumerable<MarketListing> query = this.Market.CachedListings;

        if (this.ActiveTab == "deals")
            query = query.Where(x => x.IsFlashDeal);
        else if (this.ActiveTab != "all" && !this.ActiveTab.StartsWith("__"))
            query = query.Where(x => x.CategoryKey.Equals(this.ActiveTab, StringComparison.OrdinalIgnoreCase));

        if (this.ModdedOnly)
            query = query.Where(x => x.IsModded);

        if (!string.IsNullOrWhiteSpace(this.SearchQuery))
        {
            string s = this.SearchQuery.Trim();
            query = query.Where(x =>
                x.DisplayName.Contains(s, StringComparison.OrdinalIgnoreCase) ||
                x.ShopSource.Contains(s, StringComparison.OrdinalIgnoreCase));
        }

        query = this.SortMode switch
        {
            1 => query.OrderBy(x => x.BasePrice).ThenBy(x => x.DisplayName),
            2 => query.OrderByDescending(x => x.BasePrice).ThenBy(x => x.DisplayName),
            _ => query.OrderByDescending(x => x.IsFlashDeal).ThenBy(x => x.DisplayName, StringComparer.CurrentCultureIgnoreCase)
        };

        this.Filtered = query.ToList();
    }
}
