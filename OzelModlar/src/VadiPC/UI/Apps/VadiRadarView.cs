using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using StardewValley;
using VadiPC.Config;
using VadiPC.Services;

namespace VadiPC.UI.Apps;

public sealed class VadiRadarView : IOsAppView
{
    private readonly SocialRadarService RadarService;
    private readonly HotReloadManager HotReload;
    private readonly Action<string, bool> Notify;

    private int ActiveTab; // 0: Canlı Balık Radarı, 1: Müze & Koleksiyon
    private bool MissingFishOnly = true;
    private int ScrollOffset;
    private int MaxScroll;
    private bool DraggingScrollbar;
    private Rectangle ActiveScrollTrack = Rectangle.Empty;

    public string AppId => "radar";
    public string Title => Loc.Get("app.radar.title");
    public int IconIndex => OsThemeRenderer.IconRadar;
    public bool IsTextInputFocused => false;

    public VadiRadarView(SocialRadarService radarService, HotReloadManager hotReload, Action<string, bool> notify)
    {
        this.RadarService = radarService;
        this.HotReload = hotReload;
        this.Notify = notify;
    }

    public void OnOpened()
    {
        this.DraggingScrollbar = false;
        this.RadarService.RefreshRadar();
    }

    public void OnHotReload() => this.RadarService.RefreshRadar();
    public void ReceiveTextInput(char character) { }
    public void ReceiveKeyPress(Keys key) { }

    public void ReceiveScrollWheel(int direction)
    {
        this.ScrollOffset = Math.Clamp(this.ScrollOffset + (direction > 0 ? -70 : 70), 0, Math.Max(0, this.MaxScroll));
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
                this.ScrollOffset = OsThemeRenderer.ScrollOffsetFromPointerY(this.ActiveScrollTrack, this.MaxScroll, y);
                return;
            }
        }

        Rectangle pad = new(area.X + 16, area.Y + 12, area.Width - 32, area.Height - 24);
        int tabY = pad.Y + 98;
        Rectangle t0 = new(pad.X, tabY, 376, 36);
        Rectangle t1 = new(t0.Right + 10, tabY, 274, 36);
        Rectangle filterBtn = new(pad.Right - 300, tabY, 300, 36);

        if (t0.Contains(x, y)) { this.ActiveTab = 0; this.ScrollOffset = 0; Game1.playSound("smallSelect"); return; }
        if (t1.Contains(x, y)) { this.ActiveTab = 1; this.ScrollOffset = 0; Game1.playSound("smallSelect"); return; }
        if (this.ActiveTab == 0 && filterBtn.Contains(x, y))
        {
            this.MissingFishOnly = !this.MissingFishOnly;
            this.ScrollOffset = 0;
            this.RadarService.RefreshRadar();
            int total = this.RadarService.Radar.CatchableFishNow.Count;
            int missing = this.RadarService.Radar.CatchableFishNow.Count(f => !f.AlreadyCaught);
            int caught = total - missing;

            if (this.MissingFishOnly)
                this.Notify(Loc.IsTurkish
                    ? (caught == 0 ? $"Sadece Eksikler ({missing}/{total}) - henüz yakalanmış balık yok." : $"Sadece Eksikler gösteriliyor ({missing}/{total}).")
                    : (caught == 0 ? $"Missing Only ({missing}/{total}) - no caught fish yet." : $"Showing missing fish only ({missing}/{total})."), true);
            else
                this.Notify(Loc.IsTurkish
                    ? $"Tüm aktif balıklar gösteriliyor ({total} balık, {caught} yakalanmış)."
                    : $"Showing all active fish ({total} fish, {caught} caught).", true);

            Game1.playSound("smallSelect");
        }
    }

    public void Draw(SpriteBatch b, Rectangle area, int mouseX, int mouseY)
    {
        PcThemeConfig theme = this.HotReload.Theme;
        var snap = this.RadarService.Radar;
        Rectangle pad = new(area.X + 16, area.Y + 12, area.Width - 32, area.Height - 24);
        this.ActiveScrollTrack = Rectangle.Empty;

        int gap = 10;
        int kpiW = (pad.Width - gap * 3) / 4;
        this.DrawCard(b, new Rectangle(pad.X, pad.Y, kpiW, 88), Loc.Get("radar.kpi.today"), snap.TodayWeather, Loc.DateLabel(), theme.Accent, theme);
        this.DrawCard(b, new Rectangle(pad.X + (kpiW + gap), pad.Y, kpiW, 88), Loc.Get("radar.kpi.tomorrow"), snap.TomorrowWeather, Loc.Get("radar.kpi.tomorrow.sub"), theme.Warning, theme);
        Color luckCol = snap.DailyLuck >= 0.02 ? theme.Success : (snap.DailyLuck <= -0.02 ? theme.Danger : theme.Warning);
        this.DrawCard(b, new Rectangle(pad.X + (kpiW + gap) * 2, pad.Y, kpiW, 88), Loc.Get("radar.kpi.luck"), $"{snap.DailyLuck:+0.000;-0.000}", snap.LuckLabel, luckCol, theme);
        this.DrawCard(b, new Rectangle(pad.X + (kpiW + gap) * 3, pad.Y, kpiW, 88), Loc.Get("radar.kpi.cart"), snap.TravelingCartOpen ? Loc.Get("radar.kpi.cart.open") : Loc.Get("radar.kpi.cart.closed"), Loc.Get("radar.kpi.cart.sub"), snap.TravelingCartOpen ? theme.Success : theme.TextMuted, theme);

        int tabY = pad.Y + 98;
        int totalCount = snap.CatchableFishNow.Count;
        int missingCount = snap.CatchableFishNow.Count(f => !f.AlreadyCaught);
        Rectangle t0 = new(pad.X, tabY, 376, 36);
        Rectangle t1 = new(t0.Right + 10, tabY, 274, 36);
        OsThemeRenderer.DrawButton(b, t0, Loc.Get("radar.tab.fish", new { count = missingCount }), this.ActiveTab == 0 ? theme.Accent * 0.28f : theme.CardBg, theme.CardHover, this.ActiveTab == 0 ? theme.Accent : theme.WindowBorder, theme.TextPrimary, mouseX, mouseY, 1f, this.ActiveTab == 0);
        OsThemeRenderer.DrawButton(b, t1, Loc.Get("radar.tab.museum", new { count = snap.MuseumReadyToDonate.Count }), this.ActiveTab == 1 ? theme.Success * 0.28f : theme.CardBg, theme.CardHover, this.ActiveTab == 1 ? theme.Success : theme.WindowBorder, theme.TextPrimary, mouseX, mouseY, 1f, this.ActiveTab == 1);

        if (this.ActiveTab == 0)
        {
            Rectangle filterBtn = new(pad.Right - 300, tabY, 300, 36);
            string fLabel = this.MissingFishOnly
                ? Loc.Get("radar.filter.missing", new { cur = missingCount, total = totalCount })
                : Loc.Get("radar.filter.all", new { total = totalCount });
            OsThemeRenderer.DrawButton(b, filterBtn, fLabel, this.MissingFishOnly ? theme.Warning * 0.25f : theme.Accent * 0.22f, theme.CardHover, this.MissingFishOnly ? theme.Warning : theme.Accent, theme.TextPrimary, mouseX, mouseY, 1f, this.MissingFishOnly);
            this.DrawFishTab(b, new Rectangle(pad.X, tabY + 46, pad.Width, pad.Bottom - (tabY + 46)), mouseX, mouseY, theme);
        }
        else
        {
            this.DrawMuseumTab(b, new Rectangle(pad.X, tabY + 48, pad.Width, pad.Bottom - (tabY + 48)), theme);
        }
    }

    private void DrawCard(SpriteBatch b, Rectangle r, string label, string val, string sub, Color col, PcThemeConfig theme)
    {
        OsThemeRenderer.DrawPanel(b, r, theme.CardBg, theme.WindowBorder, 1);
        OsThemeRenderer.DrawRect(b, new Rectangle(r.X, r.Y, 4, r.Height), col);
        OsThemeRenderer.DrawTextTruncated(b, Game1.smallFont, label, new Vector2(r.X + 12, r.Y + 6), r.Width - 18, theme.TextMuted, 1f);
        OsThemeRenderer.DrawTextTruncated(b, Game1.smallFont, val, new Vector2(r.X + 12, r.Y + 32), r.Width - 18, col, 1f);
        OsThemeRenderer.DrawTextTruncated(b, Game1.smallFont, sub, new Vector2(r.X + 12, r.Y + 58), r.Width - 18, theme.TextMuted, 1f);
    }

    private void DrawFishTab(SpriteBatch b, Rectangle body, int mouseX, int mouseY, PcThemeConfig theme)
    {
        // Koleksiyon açıklaması şeridi (neyin eksik olduğunu net belirtir)
        Rectangle hintBar = new(body.X, body.Y, body.Width, 30);
        OsThemeRenderer.DrawPanel(b, hintBar, theme.Sidebar, theme.Accent * 0.4f, 1);
        OsThemeRenderer.DrawTextTruncated(b, Game1.smallFont, Loc.Get("radar.fish.hint"), new Vector2(hintBar.X + 10, hintBar.Y + 2), hintBar.Width - 20, theme.TextMuted, 1f);

        var list = this.MissingFishOnly
            ? this.RadarService.Radar.CatchableFishNow.Where(f => !f.AlreadyCaught).ToList()
            : this.RadarService.Radar.CatchableFishNow;

        Rectangle grid = new(body.X, hintBar.Bottom + 8, body.Width - 22, body.Height - 38);
        if (list.Count == 0)
        {
            OsThemeRenderer.DrawPanel(b, new Rectangle(grid.X, grid.Y, grid.Width, 68), theme.CardBg, theme.Success * 0.5f, 1);
            string emptyFish = Loc.IsTurkish
                ? "Bu saatte ve hava durumunda eksik yakalanabilir balık görünmüyor."
                : "No missing catchable fish available at this hour and weather.";
            OsThemeRenderer.DrawText(b, Game1.smallFont, emptyFish, new Vector2(grid.X + 16, grid.Y + 20), theme.Success, 1f);
            return;
        }

        int cols = grid.Width >= 1320 ? 3 : 2;
        int gap = 12;
        int cardW = (grid.Width - (cols - 1) * gap) / cols;
        int cardH = 128;
        int rows = (list.Count + cols - 1) / cols;
        this.MaxScroll = Math.Max(0, rows * (cardH + gap) - grid.Height);
        this.ScrollOffset = Math.Clamp(this.ScrollOffset, 0, this.MaxScroll);

        Rectangle prevScissor = b.GraphicsDevice.ScissorRectangle;
        b.End();
        b.GraphicsDevice.ScissorRectangle = Rectangle.Intersect(b.GraphicsDevice.Viewport.Bounds, grid);
        b.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp, null, new RasterizerState { ScissorTestEnable = true });

        for (int i = 0; i < list.Count; i++)
        {
            int r = i / cols;
            int c = i % cols;
            int cx = grid.X + c * (cardW + gap);
            int cy = grid.Y + r * (cardH + gap) - this.ScrollOffset;
            if (cy + cardH < grid.Y || cy > grid.Bottom)
                continue;

            var f = list[i];
            Rectangle card = new(cx, cy, cardW, cardH);
            Color col = f.AlreadyCaught ? theme.Success : theme.Warning;
            OsThemeRenderer.DrawPanel(b, card, theme.CardBg, col * 0.55f, 1);
            OsThemeRenderer.DrawGameItemIcon(b, f.QualifiedItemId, new Rectangle(card.X + 12, card.Y + 34, 52, 52));

            OsThemeRenderer.DrawTextTruncated(b, Game1.smallFont, f.DisplayName, new Vector2(card.X + 74, card.Y + 10), Math.Max(60, card.Width - 250), theme.TextPrimary, 1f);
            OsThemeRenderer.DrawBadge(b, new Rectangle(card.Right - 168, card.Y + 8, 158, 28), f.AlreadyCaught ? Loc.Get("radar.fish.done") : Loc.Get("radar.fish.missing"), col * 0.25f, col, 1f);

            // Balık konumları 2 satıra kadar ferahça sarılır (kesilmez!)
            string locFull = $"{(Loc.IsTurkish ? "Yer" : "Loc")}: {f.LocationsText}";
            var locLines = OsThemeRenderer.WrapLines(Game1.smallFont, locFull, card.Width - 86, 1f);
            for (int li = 0; li < Math.Min(2, locLines.Count); li++)
                OsThemeRenderer.DrawTextTruncated(b, Game1.smallFont, locLines[li], new Vector2(card.X + 74, card.Y + 42 + li * 26), card.Width - 84, theme.Accent, 1f);

            OsThemeRenderer.DrawTextTruncated(b, Game1.smallFont, $"{f.TimeWindow}  |  {f.WeatherRule}", new Vector2(card.X + 74, card.Bottom - 30), card.Width - 84, theme.TextMuted, 1f);
        }

        b.End();
        b.GraphicsDevice.ScissorRectangle = prevScissor;
        b.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp);

        this.ActiveScrollTrack = new Rectangle(grid.Right + 6, grid.Y, 14, grid.Height);
        OsThemeRenderer.DrawScrollbar(b, this.ActiveScrollTrack, this.ScrollOffset, this.MaxScroll, theme, mouseX, mouseY, this.DraggingScrollbar);
    }

    private void DrawMuseumTab(SpriteBatch b, Rectangle body, PcThemeConfig theme)
    {
        var snap = this.RadarService.Radar;
        OsThemeRenderer.DrawPanel(b, body, theme.CardBg, theme.WindowBorder, 1);
        string prog = Loc.IsTurkish
            ? $"Müze İlerlemesi: {snap.MuseumDonatedCount} bağış yapıldı"
            : $"Museum Progress: {snap.MuseumDonatedCount} items donated";
        OsThemeRenderer.DrawText(b, Game1.smallFont, prog, new Vector2(body.X + 18, body.Y + 14), theme.Accent, 1f);

        if (snap.MuseumReadyToDonate.Count == 0)
        {
            string noM = Loc.IsTurkish
                ? "Envanter veya sandıklarınızda müzeye bağışlanmayı bekleyen yeni eser/mineral yok."
                : "No new artifacts or minerals waiting to be donated in your inventory or chests.";
            OsThemeRenderer.DrawWrappedText(b, Game1.smallFont, noM, new Rectangle(body.X + 18, body.Y + 56, body.Width - 36, 80), theme.TextMuted, 1f);
            return;
        }

        string readyHdr = Loc.IsTurkish
            ? "Müzeye Bağışlanmaya Hazır Eşyalarınız (Envanter + Sandıklar):"
            : "Ready to Donate to Museum (Inventory + Chests):";
        OsThemeRenderer.DrawTextTruncated(b, Game1.smallFont, readyHdr, new Vector2(body.X + 18, body.Y + 52), body.Width - 36, theme.Success, 1f);

        Rectangle listArea = new(body.X + 16, body.Y + 92, body.Width - 50, body.Height - 108);
        int cols = listArea.Width >= 760 ? 2 : 1;
        int gap = 10;
        int cardW = (listArea.Width - (cols - 1) * gap) / cols;
        int cardH = 48;
        int rows = (snap.MuseumReadyToDonate.Count + cols - 1) / cols;
        this.MaxScroll = Math.Max(0, rows * (cardH + gap) - listArea.Height);
        this.ScrollOffset = Math.Clamp(this.ScrollOffset, 0, this.MaxScroll);

        Rectangle prevScissor = b.GraphicsDevice.ScissorRectangle;
        b.End();
        b.GraphicsDevice.ScissorRectangle = Rectangle.Intersect(b.GraphicsDevice.Viewport.Bounds, listArea);
        b.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp, null, new RasterizerState { ScissorTestEnable = true });

        for (int i = 0; i < snap.MuseumReadyToDonate.Count; i++)
        {
            int r = i / cols;
            int c = i % cols;
            int cx = listArea.X + c * (cardW + gap);
            int cy = listArea.Y + r * (cardH + gap) - this.ScrollOffset;
            if (cy + cardH < listArea.Y || cy > listArea.Bottom)
                continue;

            Rectangle card = new(cx, cy, cardW, cardH);
            OsThemeRenderer.DrawPanel(b, card, theme.Sidebar, theme.Success * 0.45f, 1);
            OsThemeRenderer.DrawTextTruncated(b, Game1.smallFont, $"- {snap.MuseumReadyToDonate[i]}", new Vector2(card.X + 12, card.Y + 10), card.Width - 24, theme.TextPrimary, 1f);
        }

        b.End();
        b.GraphicsDevice.ScissorRectangle = prevScissor;
        b.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp);

        this.ActiveScrollTrack = new Rectangle(listArea.Right + 6, listArea.Y, 14, listArea.Height);
        OsThemeRenderer.DrawScrollbar(b, this.ActiveScrollTrack, this.ScrollOffset, this.MaxScroll, theme, Game1.getMouseX(), Game1.getMouseY(), this.DraggingScrollbar);
    }
}
