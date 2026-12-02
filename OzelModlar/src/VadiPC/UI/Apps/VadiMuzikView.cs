using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using StardewValley;
using VadiPC.Config;

namespace VadiPC.UI.Apps;

public sealed class VadiMuzikView : IOsAppView
{
    private static readonly (string CueId, string TitleEn, string TitleTr, string MoodEn, string MoodTr)[] CuratedTracks =
    {
        ("spring1", "Spring - It's a Big World Outside", "Bahar - It's a Big World Outside", "Spring", "Bahar"),
        ("spring2", "Spring - The Valley Comes Alive", "Bahar - The Valley Comes Alive", "Spring", "Bahar"),
        ("spring3", "Spring - Wild Horseradish Jam", "Bahar - Wild Horseradish Jam", "Spring", "Bahar"),
        ("summer1", "Summer - Nature's Crescendo", "Yaz - Nature's Crescendo", "Summer", "Yaz"),
        ("summer2", "Summer - The Sun Can Bend an Orange Sky", "Yaz - The Sun Can Bend an Orange Sky", "Summer", "Yaz"),
        ("summer3", "Summer - Tropicala", "Yaz - Tropicala", "Summer", "Yaz"),
        ("fall1", "Fall - The Smell of Mushroom", "Güz - The Smell of Mushroom", "Fall", "Güz"),
        ("fall2", "Fall - Ghost Synth", "Güz - Ghost Synth", "Fall", "Güz"),
        ("fall3", "Fall - Raven's Descent", "Güz - Raven's Descent", "Fall", "Güz"),
        ("winter1", "Winter - Nocturne of Ice", "Kış - Nocturne of Ice", "Winter", "Kış"),
        ("winter2", "Winter - The Wind Can Be Still", "Kış - The Wind Can Be Still", "Winter", "Kış"),
        ("winter3", "Winter - Ancient", "Kış - Ancient", "Winter", "Kış"),
        ("saloon", "Stardrop Saloon", "Yıldızçiyi Salonu", "Town", "Kasaba"),
        ("jaunty", "Pelican Town (Jaunty)", "Pelikan Kasabası (Neşeli)", "Town", "Kasaba"),
        ("SettlingIn", "Settling In", "Çiftliğe Yerleşmek", "Cozy", "Huzurlu"),
        ("playful", "Playful Day", "Eğlenceli Gün", "Upbeat", "Neşeli"),
        ("night_market", "Night Market", "Gece Pazarı", "Night", "Gece"),
        ("WizardSong", "Wizard's Tower", "Büyücü Kulesi", "Mystic", "Gizemli"),
        ("communityCenter", "Community Center Theme", "Halkevi Teması", "Warm", "Sıcak"),
        ("calico_desert", "Calico Desert", "Calico Çölü", "Desert", "Macera"),
        ("junimoKart", "Junimo Kart (Chiptune)", "Junimo Kart (Chiptune)", "Arcade", "Arcade"),
        ("Cowboy_OVERWORLD", "Prairie King (8-Bit)", "Prairie King (8-Bit)", "Arcade", "Arcade"),
        ("VolcanoMines", "Volcano Dungeon", "Volkan Zindanı", "Action", "Aksiyon"),
        ("grandpas_theme", "Grandpa's Theme", "Dedenin Teması", "Classic", "Nostalji")
    };

    private readonly HotReloadManager HotReload;
    private readonly Action<string, bool> Notify;

    private List<(string CueId, string Title, string Mood)> Tracks = new();
    private string CurrentTrackId = "";
    private string CurrentTrackTitle = "";
    private int ScrollOffset;
    private int MaxScroll;
    private bool DraggingScrollbar;
    private Rectangle ActiveScrollTrack = Rectangle.Empty;

    public string AppId => "music";
    public string Title => Loc.Get("app.music.title");
    public int IconIndex => OsThemeRenderer.IconMusic;
    public bool IsTextInputFocused => false;

    public VadiMuzikView(HotReloadManager hotReload, Action<string, bool> notify)
    {
        this.HotReload = hotReload;
        this.Notify = notify;
    }

    public void OnOpened()
    {
        this.DraggingScrollbar = false;
        this.BuildTrackList();
    }

    public void OnHotReload() => this.BuildTrackList();
    public void ReceiveTextInput(char character) { }
    public void ReceiveKeyPress(Keys key) { }

    public void ReceiveScrollWheel(int direction)
    {
        this.ScrollOffset = Math.Clamp(this.ScrollOffset + (direction > 0 ? -56 : 56), 0, Math.Max(0, this.MaxScroll));
    }

    public void HandleLeftClickHeld(Rectangle contentArea, int x, int y)
    {
        if (this.DraggingScrollbar && this.MaxScroll > 0 && this.ActiveScrollTrack.Height > 0)
            this.ScrollOffset = OsThemeRenderer.ScrollOffsetFromPointerY(this.ActiveScrollTrack, this.MaxScroll, y);
    }

    public void HandleReleaseLeftClick(int x, int y) => this.DraggingScrollbar = false;

    private void BuildTrackList()
    {
        var list = new List<(string CueId, string Title, string Mood)>();
        foreach (var t in CuratedTracks)
            list.Add((t.CueId, Loc.IsTurkish ? t.TitleTr : t.TitleEn, Loc.IsTurkish ? t.MoodTr : t.MoodEn));

        var seen = new HashSet<string>(CuratedTracks.Select(t => t.CueId), StringComparer.OrdinalIgnoreCase);

        if (Game1.player?.songsHeard is not null)
        {
            foreach (string song in Game1.player.songsHeard)
            {
                if (string.IsNullOrWhiteSpace(song) || song == "none" || song == "title_day" || seen.Contains(song))
                    continue;
                seen.Add(song);
                list.Add((song, song.Replace('_', ' '), Loc.IsTurkish ? "Keşfedilen" : "Heard"));
            }
        }

        if (string.IsNullOrEmpty(this.CurrentTrackTitle))
            this.CurrentTrackTitle = Loc.IsTurkish ? "Normal Oyun Müziği" : "Default Game Music";

        this.Tracks = list;
    }

    private void PlayTrack(string cueId, string title)
    {
        try
        {
            Game1.changeMusicTrack(cueId);
            this.CurrentTrackId = cueId;
            this.CurrentTrackTitle = title;
            this.Notify(Loc.IsTurkish ? $"Çalıyor: {title}" : $"Now playing: {title}", true);
        }
        catch
        {
            this.Notify(Loc.IsTurkish ? $"Şarkı başlatılamadı: {cueId}" : $"Could not play track: {cueId}", false);
        }
    }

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
        Rectangle playerBar = new(pad.X, pad.Y, pad.Width, 84);

        Rectangle shuffleBtn = new(playerBar.Right - 394, playerBar.Y + 23, 166, 38);
        Rectangle stopBtn = new(playerBar.Right - 218, playerBar.Y + 23, 204, 38);

        if (shuffleBtn.Contains(x, y) && this.Tracks.Count > 0)
        {
            var pick = this.Tracks[Random.Shared.Next(this.Tracks.Count)];
            this.PlayTrack(pick.CueId, pick.Title);
            return;
        }

        if (stopBtn.Contains(x, y))
        {
            Game1.changeMusicTrack("none");
            this.CurrentTrackId = "";
            this.CurrentTrackTitle = Loc.IsTurkish ? "Sessiz / Normal Müzik" : "Stopped / Default Music";
            this.Notify(Loc.IsTurkish ? "Müzik durduruldu." : "Music stopped.", true);
            Game1.playSound("smallSelect");
            return;
        }

        Rectangle listArea = new(pad.X, playerBar.Bottom + 12, pad.Width - 22, pad.Bottom - (playerBar.Bottom + 12));
        if (!listArea.Contains(x, y))
            return;

        int cols = listArea.Width >= 820 ? 2 : 1;
        int gap = 10;
        int cardW = (listArea.Width - (cols - 1) * gap) / cols;
        int cardH = 54;

        for (int i = 0; i < this.Tracks.Count; i++)
        {
            int r = i / cols;
            int c = i % cols;
            int cx = listArea.X + c * (cardW + gap);
            int cy = listArea.Y + r * (cardH + gap) - this.ScrollOffset;
            if (cy + cardH < listArea.Y || cy > listArea.Bottom)
                continue;

            Rectangle card = new(cx, cy, cardW, cardH);
            if (card.Contains(x, y))
            {
                this.PlayTrack(this.Tracks[i].CueId, this.Tracks[i].Title);
                return;
            }
        }
    }

    public void Draw(SpriteBatch b, Rectangle area, int mouseX, int mouseY)
    {
        PcThemeConfig theme = this.HotReload.Theme;
        Rectangle pad = new(area.X + 16, area.Y + 12, area.Width - 32, area.Height - 24);
        this.ActiveScrollTrack = Rectangle.Empty;

        // Üst Çalar Kontrol Barı + Canlı Ekolayzır
        Rectangle playerBar = new(pad.X, pad.Y, pad.Width, 84);
        OsThemeRenderer.DrawPanel(b, playerBar, theme.TitleBar, theme.Accent * 0.7f, 1);

        // Mini animasyonlu ekolayzır çubukları
        bool playing = !string.IsNullOrEmpty(this.CurrentTrackId);
        double t = Game1.currentGameTime.TotalGameTime.TotalSeconds;
        for (int bar = 0; bar < 6; bar++)
        {
            int bh = playing ? 10 + (int)((Math.Sin(t * 7.0 + bar * 1.3) * 0.5 + 0.5) * 34) : 8;
            OsThemeRenderer.DrawRect(b, new Rectangle(playerBar.X + 18 + bar * 9, playerBar.Bottom - 18 - bh, 6, bh), playing ? theme.Accent : theme.TextMuted * 0.4f);
        }

        OsThemeRenderer.DrawText(b, Game1.smallFont, playing ? Loc.Get("music.playing") : Loc.Get("music.ready"), new Vector2(playerBar.X + 86, playerBar.Y + 12), playing ? theme.Success : theme.TextMuted, 1f);
        OsThemeRenderer.DrawTextTruncated(b, Game1.smallFont, this.CurrentTrackTitle, new Vector2(playerBar.X + 86, playerBar.Y + 42), playerBar.Width - 496, theme.TextPrimary, 1f);

        OsThemeRenderer.DrawButton(b, new Rectangle(playerBar.Right - 394, playerBar.Y + 23, 166, 38), Loc.Get("music.shuffle"), theme.Accent * 0.25f, theme.Accent * 0.45f, theme.Accent, theme.TextPrimary, mouseX, mouseY, 1f);
        OsThemeRenderer.DrawButton(b, new Rectangle(playerBar.Right - 218, playerBar.Y + 23, 204, 38), Loc.Get("music.stop"), theme.Danger * 0.22f, theme.Danger * 0.44f, theme.Danger, theme.TextPrimary, mouseX, mouseY, 1f);

        // Şarkı Listesi
        Rectangle listArea = new(pad.X, playerBar.Bottom + 12, pad.Width - 22, pad.Bottom - (playerBar.Bottom + 12));
        int cols = listArea.Width >= 820 ? 2 : 1;
        int gap = 10;
        int cardW = (listArea.Width - (cols - 1) * gap) / cols;
        int cardH = 54;
        int rows = (this.Tracks.Count + cols - 1) / cols;
        this.MaxScroll = Math.Max(0, rows * (cardH + gap) - listArea.Height);
        this.ScrollOffset = Math.Clamp(this.ScrollOffset, 0, this.MaxScroll);

        Rectangle prevScissor = b.GraphicsDevice.ScissorRectangle;
        b.End();
        b.GraphicsDevice.ScissorRectangle = Rectangle.Intersect(b.GraphicsDevice.Viewport.Bounds, listArea);
        b.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp, null, new RasterizerState { ScissorTestEnable = true });

        for (int i = 0; i < this.Tracks.Count; i++)
        {
            int r = i / cols;
            int c = i % cols;
            int cx = listArea.X + c * (cardW + gap);
            int cy = listArea.Y + r * (cardH + gap) - this.ScrollOffset;
            if (cy + cardH < listArea.Y || cy > listArea.Bottom)
                continue;

            var tr = this.Tracks[i];
            bool active = tr.CueId.Equals(this.CurrentTrackId, StringComparison.OrdinalIgnoreCase);
            Rectangle card = new(cx, cy, cardW, cardH);
            bool hov = card.Contains(mouseX, mouseY);
            OsThemeRenderer.DrawPanel(b, card, active ? theme.Accent * 0.24f : (hov ? theme.CardHover : theme.CardBg), active ? theme.Accent : theme.WindowBorder, active ? 2 : 1);

            string statusText = active ? Loc.Get("music.status.playing") : Loc.Get("music.status.play");
            float statusW = Game1.smallFont.MeasureString(OsThemeRenderer.SanitizeForFont(Game1.smallFont, statusText)).X;
            OsThemeRenderer.DrawBadge(b, new Rectangle(card.X + 10, card.Y + 13, 94, 28), tr.Mood, theme.Sidebar, active ? theme.Accent : theme.TextMuted, 1f);
            OsThemeRenderer.DrawTextTruncated(b, Game1.smallFont, tr.Title, new Vector2(card.X + 114, card.Y + 13), Math.Max(80, card.Width - 132 - statusW), theme.TextPrimary, 1f);
            OsThemeRenderer.DrawTextRightAligned(b, Game1.smallFont, statusText, card.Right - 12, card.Y + 13, active ? theme.Success : theme.Accent, 1f);
        }

        b.End();
        b.GraphicsDevice.ScissorRectangle = prevScissor;
        b.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp);

        this.ActiveScrollTrack = new Rectangle(listArea.Right + 6, listArea.Y, 14, listArea.Height);
        OsThemeRenderer.DrawScrollbar(b, this.ActiveScrollTrack, this.ScrollOffset, this.MaxScroll, theme, mouseX, mouseY, this.DraggingScrollbar);
    }
}
