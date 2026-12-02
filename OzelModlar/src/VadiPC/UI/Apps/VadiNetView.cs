using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using StardewValley;
using VadiPC.Config;
using VadiPC.Services;

namespace VadiPC.UI.Apps;

public sealed class VadiNetView : IOsAppView
{
    private readonly SocialRadarService Social;
    private readonly HotReloadManager HotReload;
    private readonly Action<string, bool> Notify;

    private int ActiveTab; // 0: Köylüler & Doğum Günleri, 1: Görevler & İlan Panoları
    private int FilterMode; // 0: Tümü, 1: Doğum Günü Yakın (14g), 2: Modlu NPC'ler
    private string SearchQuery = "";
    private bool SearchFocused;
    private int ScrollOffset;
    private int MaxScroll;
    private bool DraggingScrollbar;
    private Rectangle ActiveScrollTrack = Rectangle.Empty;

    public string AppId => "vadinet";
    public string Title => Loc.Get("app.vadinet.title");
    public int IconIndex => OsThemeRenderer.IconSocial;
    public bool IsTextInputFocused => this.ActiveTab == 0 && this.SearchFocused;

    public VadiNetView(SocialRadarService social, HotReloadManager hotReload, Action<string, bool> notify)
    {
        this.Social = social;
        this.HotReload = hotReload;
        this.Notify = notify;
    }

    public void OnOpened()
    {
        this.SearchFocused = false;
        this.DraggingScrollbar = false;
        this.Social.RefreshSocial();
    }

    public void OnHotReload() => this.Social.RefreshSocial();

    public void ReceiveTextInput(char character)
    {
        if (!this.IsTextInputFocused)
            return;
        if (character == '\b')
        {
            if (this.SearchQuery.Length > 0) { this.SearchQuery = this.SearchQuery[..^1]; this.ScrollOffset = 0; }
            return;
        }
        if (char.IsControl(character))
            return;
        if (this.SearchQuery.Length < 24)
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
                this.SearchFocused = false;
                this.ScrollOffset = OsThemeRenderer.ScrollOffsetFromPointerY(this.ActiveScrollTrack, this.MaxScroll, y);
                return;
            }
        }

        Rectangle pad = new(area.X + 16, area.Y + 12, area.Width - 32, area.Height - 24);
        Rectangle t0 = new(pad.X, pad.Y, 224, 36);
        Rectangle t1 = new(t0.Right + 10, pad.Y, 296, 36);

        if (t0.Contains(x, y)) { this.ActiveTab = 0; this.ScrollOffset = 0; this.SearchFocused = false; Game1.playSound("smallSelect"); return; }
        if (t1.Contains(x, y)) { this.ActiveTab = 1; this.ScrollOffset = 0; this.SearchFocused = false; Game1.playSound("smallSelect"); return; }

        if (this.ActiveTab == 0)
        {
            int barY = pad.Y + 46;
            int filtersTotalW = 152 + 8 + 220 + 8 + 160 + 10;
            Rectangle searchBox = new(pad.X, barY, Math.Max(180, pad.Width - filtersTotalW), 36);
            Rectangle f0 = new(searchBox.Right + 10, barY, 152, 36);
            Rectangle f1 = new(f0.Right + 8, barY, 220, 36);
            Rectangle f2 = new(f1.Right + 8, barY, 160, 36);

            if (searchBox.Contains(x, y)) { this.SearchFocused = true; Game1.playSound("smallSelect"); return; }
            this.SearchFocused = false;

            if (f0.Contains(x, y))
            {
                this.FilterMode = 0; this.ScrollOffset = 0;
                this.Notify(Loc.IsTurkish ? $"Tüm köylüler listeleniyor ({this.Social.Villagers.Count})." : $"Showing all villagers ({this.Social.Villagers.Count}).", true);
                Game1.playSound("smallSelect");
            }
            else if (f1.Contains(x, y))
            {
                this.FilterMode = 1; this.ScrollOffset = 0;
                int cnt = this.Social.Villagers.Count(v => v.DaysUntilBirthday <= 14);
                this.Notify(Loc.IsTurkish ? $"Önümüzdeki 14 günde doğum günü olanlar: {cnt} köylü." : $"Birthdays in next 14 days: {cnt} villagers.", true);
                Game1.playSound("smallSelect");
            }
            else if (f2.Contains(x, y))
            {
                this.FilterMode = 2; this.ScrollOffset = 0;
                int cnt = this.Social.Villagers.Count(v => v.IsModded);
                this.Notify(Loc.IsTurkish ? $"Modlu köylüler: {cnt} kişi." : $"Modded villagers: {cnt}.", true);
                Game1.playSound("smallSelect");
            }
        }
    }

    public void Draw(SpriteBatch b, Rectangle area, int mouseX, int mouseY)
    {
        PcThemeConfig theme = this.HotReload.Theme;
        Rectangle pad = new(area.X + 16, area.Y + 12, area.Width - 32, area.Height - 24);
        this.ActiveScrollTrack = Rectangle.Empty;

        Rectangle t0 = new(pad.X, pad.Y, 224, 36);
        Rectangle t1 = new(t0.Right + 10, pad.Y, 296, 36);
        OsThemeRenderer.DrawButton(b, t0, Loc.Get("net.tab.villagers", new { count = this.Social.Villagers.Count }), this.ActiveTab == 0 ? theme.Accent * 0.28f : theme.CardBg, theme.CardHover, this.ActiveTab == 0 ? theme.Accent : theme.WindowBorder, theme.TextPrimary, mouseX, mouseY, 1f, this.ActiveTab == 0);
        OsThemeRenderer.DrawButton(b, t1, Loc.Get("net.tab.quests", new { count = this.Social.Quests.Count }), this.ActiveTab == 1 ? theme.Accent * 0.28f : theme.CardBg, theme.CardHover, this.ActiveTab == 1 ? theme.Accent : theme.WindowBorder, theme.TextPrimary, mouseX, mouseY, 1f, this.ActiveTab == 1);

        if (this.ActiveTab == 0)
            this.DrawVillagersTab(b, pad, mouseX, mouseY, theme);
        else
            this.DrawQuestsTab(b, pad, mouseX, mouseY, theme);
    }

    private void DrawVillagersTab(SpriteBatch b, Rectangle pad, int mouseX, int mouseY, PcThemeConfig theme)
    {
        int barY = pad.Y + 46;
        int bdayCnt = this.Social.Villagers.Count(v => v.DaysUntilBirthday <= 14);
        int modCnt = this.Social.Villagers.Count(v => v.IsModded);

        int filtersTotalW = 152 + 8 + 220 + 8 + 160 + 10;
        Rectangle searchBox = new(pad.X, barY, Math.Max(180, pad.Width - filtersTotalW), 36);
        OsThemeRenderer.DrawPanel(b, searchBox, theme.Sidebar, this.SearchFocused ? theme.Accent : theme.WindowBorder, this.SearchFocused ? 2 : 1);
        string txt = string.IsNullOrEmpty(this.SearchQuery) && !this.SearchFocused
            ? Loc.Get("net.search.hint")
            : this.SearchQuery + (this.SearchFocused && (Game1.currentGameTime.TotalGameTime.Milliseconds / 450) % 2 == 0 ? "|" : "");
        OsThemeRenderer.DrawTextTruncated(b, Game1.smallFont, txt, new Vector2(searchBox.X + 10, searchBox.Y + 6), searchBox.Width - 20, string.IsNullOrEmpty(this.SearchQuery) && !this.SearchFocused ? theme.TextMuted : theme.TextPrimary, 1f);

        Rectangle f0 = new(searchBox.Right + 10, barY, 152, 36);
        Rectangle f1 = new(f0.Right + 8, barY, 220, 36);
        Rectangle f2 = new(f1.Right + 8, barY, 160, 36);
        OsThemeRenderer.DrawButton(b, f0, Loc.Get("net.filter.all", new { count = this.Social.Villagers.Count }), this.FilterMode == 0 ? theme.Accent * 0.28f : theme.CardBg, theme.CardHover, this.FilterMode == 0 ? theme.Accent : theme.WindowBorder, theme.TextPrimary, mouseX, mouseY, 1f, this.FilterMode == 0);
        OsThemeRenderer.DrawButton(b, f1, Loc.Get("net.filter.bday", new { count = bdayCnt }), this.FilterMode == 1 ? theme.Warning * 0.28f : theme.CardBg, theme.CardHover, this.FilterMode == 1 ? theme.Warning : theme.WindowBorder, theme.TextPrimary, mouseX, mouseY, 1f, this.FilterMode == 1);
        OsThemeRenderer.DrawButton(b, f2, Loc.Get("net.filter.mod", new { count = modCnt }), this.FilterMode == 2 ? theme.Accent * 0.28f : theme.CardBg, theme.CardHover, this.FilterMode == 2 ? theme.Accent : theme.WindowBorder, theme.TextPrimary, mouseX, mouseY, 1f, this.FilterMode == 2);

        IEnumerable<VillagerStatus> query = this.Social.Villagers;
        if (this.FilterMode == 1) query = query.Where(v => v.DaysUntilBirthday <= 14);
        else if (this.FilterMode == 2) query = query.Where(v => v.IsModded);

        if (!string.IsNullOrWhiteSpace(this.SearchQuery))
        {
            string s = this.SearchQuery.Trim();
            query = query.Where(v => v.DisplayName.Contains(s, StringComparison.OrdinalIgnoreCase) || v.CurrentLocationName.Contains(s, StringComparison.OrdinalIgnoreCase));
        }

        var list = query.ToList();
        Rectangle grid = new(pad.X, barY + 46, pad.Width - 22, pad.Bottom - (barY + 46));
        int cols = grid.Width >= 1360 ? 3 : 2;
        int gap = 12;
        int cardW = (grid.Width - (cols - 1) * gap) / cols;
        int cardH = 128;
        int rows = (list.Count + cols - 1) / cols;
        this.MaxScroll = Math.Max(0, rows * (cardH + gap) - grid.Height);
        this.ScrollOffset = Math.Clamp(this.ScrollOffset, 0, this.MaxScroll);

        if (list.Count == 0)
        {
            OsThemeRenderer.DrawPanel(b, new Rectangle(grid.X, grid.Y, grid.Width, 64), theme.CardBg, theme.WindowBorder, 1);
            OsThemeRenderer.DrawText(b, Game1.smallFont, Loc.IsTurkish ? "Bu filtrede eşleşen köylü bulunamadı." : "No matching villagers found.", new Vector2(grid.X + 16, grid.Y + 18), theme.TextMuted, 1f);
            return;
        }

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

            var v = list[i];
            bool bdayToday = v.DaysUntilBirthday == 0;
            Rectangle card = new(cx, cy, cardW, cardH);
            OsThemeRenderer.DrawPanel(b, card, theme.CardBg, bdayToday ? theme.Warning : theme.WindowBorder, bdayToday ? 2 : 1);

            Rectangle portraitRect = new(card.X + 12, card.Y + 24, 78, 78);
            OsThemeRenderer.DrawNpcPortrait(b, v.InternalName, portraitRect, theme.Sidebar, bdayToday ? theme.Warning : theme.Accent * 0.65f);

            int tx = portraitRect.Right + 12;
            int textW = card.Width - (tx - card.X) - 12;

            string heartTxt = Loc.Get("net.hearts", new { cur = v.Hearts, max = v.MaxHearts });
            float heartW = Game1.smallFont.MeasureString(OsThemeRenderer.SanitizeForFont(Game1.smallFont, heartTxt)).X;
            OsThemeRenderer.DrawTextTruncated(b, Game1.smallFont, v.DisplayName, new Vector2(tx, card.Y + 8), Math.Max(60, textW - heartW - 10), theme.TextPrimary, 1f);
            OsThemeRenderer.DrawTextRightAligned(b, Game1.smallFont, heartTxt, card.Right - 12, card.Y + 8, new Color(244, 114, 182), 1f);

            string bdayPrefix = Loc.IsTurkish ? "DG" : "Bday";
            string dUnit = Loc.IsTurkish ? "g" : "d";
            string bdayStr = bdayToday ? Loc.Get("net.bday.today") : (v.DaysUntilBirthday <= 14 ? $"{bdayPrefix}: {v.BirthdayLabel} ({v.DaysUntilBirthday}{dUnit})" : $"{bdayPrefix}: {v.BirthdayLabel}");
            OsThemeRenderer.DrawTextTruncated(b, Game1.smallFont, bdayStr, new Vector2(tx, card.Y + 36), textW, bdayToday ? theme.Warning : theme.Accent, 1f);
            OsThemeRenderer.DrawTextTruncated(b, Game1.smallFont, $"{(Loc.IsTurkish ? "Yer" : "Loc")}: {v.CurrentLocationName}", new Vector2(tx, card.Y + 64), textW, theme.TextMuted, 1f);

            int py = card.Bottom - 32;
            OsThemeRenderer.DrawBadge(b, new Rectangle(tx, py, 128, 26), v.TalkedToday ? Loc.Get("net.talked") : Loc.Get("net.waiting"), v.TalkedToday ? theme.Success * 0.85f : theme.Sidebar, v.TalkedToday ? Color.Black : theme.TextMuted, 1f);
            OsThemeRenderer.DrawBadge(b, new Rectangle(tx + 136, py, 134, 26), Loc.Get("net.gifts", new { count = v.GiftsThisWeek }), v.GiftsThisWeek >= 2 ? theme.Accent * 0.25f : theme.Sidebar, v.GiftsThisWeek >= 2 ? theme.Accent : theme.TextMuted, 1f);
            if (v.IsModded)
                OsThemeRenderer.DrawBadge(b, new Rectangle(card.Right - 66, py, 56, 26), "MOD", theme.Accent * 0.25f, theme.Accent, 1f);
        }

        b.End();
        b.GraphicsDevice.ScissorRectangle = prevScissor;
        b.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp);

        this.ActiveScrollTrack = new Rectangle(grid.Right + 6, grid.Y, 14, grid.Height);
        OsThemeRenderer.DrawScrollbar(b, this.ActiveScrollTrack, this.ScrollOffset, this.MaxScroll, theme, mouseX, mouseY, this.DraggingScrollbar);
    }

    private void DrawQuestsTab(SpriteBatch b, Rectangle pad, int mouseX, int mouseY, PcThemeConfig theme)
    {
        Rectangle listArea = new(pad.X, pad.Y + 46, pad.Width - 22, pad.Bottom - (pad.Y + 46));
        var quests = this.Social.Quests;
        if (quests.Count == 0)
        {
            OsThemeRenderer.DrawPanel(b, new Rectangle(listArea.X, listArea.Y, listArea.Width, 68), theme.CardBg, theme.WindowBorder, 1);
            string noQ = Loc.IsTurkish ? "Şu an aktif görev veya açık ilan panosu görevi bulunmuyor." : "No active quests or Help Wanted postings right now.";
            OsThemeRenderer.DrawText(b, Game1.smallFont, noQ, new Vector2(listArea.X + 16, listArea.Y + 20), theme.TextMuted, 1f);
            return;
        }

        int rowH = 88;
        this.MaxScroll = Math.Max(0, quests.Count * (rowH + 8) - listArea.Height);
        this.ScrollOffset = Math.Clamp(this.ScrollOffset, 0, this.MaxScroll);

        for (int i = 0; i < quests.Count; i++)
        {
            int ry = listArea.Y + i * (rowH + 8) - this.ScrollOffset;
            if (ry + rowH < listArea.Y || ry > listArea.Bottom)
                continue;

            var q = quests[i];
            Color badgeCol = (q.Kind is "Özel Sipariş" or "Special Order") ? theme.Warning : ((q.Kind is "Pierre Panosu" or "Help Wanted") ? theme.Success : theme.Accent);
            Rectangle card = new(listArea.X, ry, listArea.Width, rowH);
            OsThemeRenderer.DrawPanel(b, card, theme.CardBg, badgeCol * 0.55f, 1);
            OsThemeRenderer.DrawBadge(b, new Rectangle(card.X + 12, card.Y + 10, 174, 28), q.Kind, badgeCol * 0.25f, badgeCol, 1f);
            OsThemeRenderer.DrawTextTruncated(b, Game1.smallFont, q.Title, new Vector2(card.X + 196, card.Y + 10), card.Width - 360, theme.TextPrimary, 1f);
            OsThemeRenderer.DrawTextRightAligned(b, Game1.smallFont, q.TimeLeft, card.Right - 14, card.Y + 10, theme.Warning, 1f);
            OsThemeRenderer.DrawTextTruncated(b, Game1.smallFont, q.Details, new Vector2(card.X + 14, card.Y + 48), card.Width - 28, theme.TextMuted, 1f);
        }

        this.ActiveScrollTrack = new Rectangle(listArea.Right + 6, listArea.Y, 14, listArea.Height);
        OsThemeRenderer.DrawScrollbar(b, this.ActiveScrollTrack, this.ScrollOffset, this.MaxScroll, theme, mouseX, mouseY, this.DraggingScrollbar);
    }
}
