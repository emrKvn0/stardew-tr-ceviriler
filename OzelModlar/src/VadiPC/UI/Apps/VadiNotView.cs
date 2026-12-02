using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using StardewValley;
using VadiPC.Config;
using VadiPC.Services;

namespace VadiPC.UI.Apps;

public sealed class VadiNotView : IOsAppView
{
    private sealed class AssistantCard
    {
        public int Section { get; set; } // 1: Acil, 2: Çiftlik Rutini, 3: Stratejik
        public string Tag { get; set; } = "BİLGİ";
        public string Title { get; set; } = "";
        public string Detail { get; set; } = "";
    }

    private readonly MailNoteService NoteService;
    private readonly FarmInventoryService FarmService;
    private readonly HotReloadManager HotReload;
    private readonly Action<string, bool> Notify;

    private int ActiveTab; // 0: Yapılacaklar & Notlarım, 1: Canlı Asistan
    private int AssistantSectionFilter; // 0: Tümü, 1: Acil, 2: Çiftlik, 3: Stratejik
    private string DraftText = "";
    private bool InputFocused;
    private int ScrollOffset;
    private int MaxScroll;
    private bool DraggingScrollbar;
    private Rectangle ActiveScrollTrack = Rectangle.Empty;

    private List<AssistantCard> AssistantCards = new();

    private bool HasLiveState;

    public string AppId => "notes";
    public string Title => this.HasLiveState
        ? Loc.Get("app.notes.title")
        : (Loc.IsTurkish ? "VadiNot - Yapılacaklar & Not Defteri" : "ValleyNotes - Checklist & Notes");
    public int IconIndex => OsThemeRenderer.IconNotes;
    public bool IsTextInputFocused => this.ActiveTab == 0 && this.InputFocused;

    public VadiNotView(MailNoteService noteService, FarmInventoryService farmService, HotReloadManager hotReload, Action<string, bool> notify)
    {
        this.NoteService = noteService;
        this.FarmService = farmService;
        this.HotReload = hotReload;
        this.Notify = notify;
    }

    public void OnOpened()
    {
        this.InputFocused = false;
        this.DraggingScrollbar = false;
        this.RefreshLiveAssistant();
    }

    public void OnHotReload() => this.RefreshLiveAssistant();

    private void RefreshLiveAssistant()
    {
        var cards = new List<AssistantCard>();
        var (found, _, lines) = this.NoteService.ReadLiveStatePriorities();
        this.HasLiveState = found && lines.Count > 0;
        if (!this.HasLiveState)
        {
            this.ActiveTab = 0;
            this.AssistantCards = cards;
            return;
        }

        if (found && lines.Count > 0)
        {
            int curSection = 1;
            foreach (string raw in lines)
            {
                if (raw.StartsWith("1.")) { curSection = 1; continue; }
                if (raw.StartsWith("2.")) { curSection = 2; continue; }
                if (raw.StartsWith("3.")) { curSection = 3; continue; }

                string clean = raw.TrimStart(' ', '•', '-', '*').Trim();
                if (string.IsNullOrWhiteSpace(clean))
                    continue;

                string title = clean;
                string detail = "";
                int colonIdx = clean.IndexOf(':');
                if (colonIdx > 3 && colonIdx < 48)
                {
                    title = clean[..colonIdx].Trim();
                    detail = clean[(colonIdx + 1)..].Trim();
                }

                cards.Add(new AssistantCard
                {
                    Section = curSection,
                    Tag = DetectTag(clean, curSection),
                    Title = title,
                    Detail = detail
                });
            }
        }
        else
        {
            cards.Add(new AssistantCard
            {
                Section = 1,
                Tag = Loc.IsTurkish ? "STOK" : "STOCK",
                Title = Loc.IsTurkish
                    ? $"Kritik Stok Uyarısı ({this.FarmService.AlertCount} malzeme)"
                    : $"Critical Supply Alert ({this.FarmService.AlertCount} items)",
                Detail = Loc.IsTurkish
                    ? "Çiftlik & Stok uygulamasından eksik makine hammaddelerini tek tıkla sepete atabilirsin."
                    : "Open Farm & Stock to add low machine materials directly to your VadiMarket cart."
            });
            cards.Add(new AssistantCard
            {
                Section = 2,
                Tag = Loc.IsTurkish ? "MAKİNE" : "MACHINES",
                Title = Loc.IsTurkish
                    ? $"Makineler: {this.FarmService.Stats.TotalMachinesReady} Hazır, {this.FarmService.Stats.TotalMachinesIdle} Boş"
                    : $"Machines: {this.FarmService.Stats.TotalMachinesReady} Ready, {this.FarmService.Stats.TotalMachinesIdle} Idle",
                Detail = Loc.IsTurkish
                    ? $"Hasada hazır ekin: {this.FarmService.Stats.ReadyCrops} | Meyve ağacı: {this.FarmService.Stats.ReadyFruitTrees}"
                    : $"Crops ready to harvest: {this.FarmService.Stats.ReadyCrops} | Fruit trees: {this.FarmService.Stats.ReadyFruitTrees}"
            });
            cards.Add(new AssistantCard
            {
                Section = 3,
                Tag = "MOD",
                Title = Loc.IsTurkish ? "LiveStateExporter Otomatik Bağlantı" : "LiveStateExporter Auto-Sync",
                Detail = Loc.IsTurkish
                    ? "LiveStateExporter kuruluysa günlük önceliklerin burada kartlar halinde otomatik görünür."
                    : "When LiveStateExporter is installed, your daily priorities appear automatically here as cards."
            });
        }

        this.AssistantCards = cards;
    }

    private static string DetectTag(string text, int section)
    {
        string low = text.ToLowerInvariant();
        if (low.Contains("doğum günü") || low.Contains("dogum gunu") || low.Contains("birthday")) return Loc.IsTurkish ? "DOĞUM GÜNÜ" : "BIRTHDAY";
        if (low.Contains("gezgin tüccar") || low.Contains("tuccar") || low.Contains("traveling cart")) return Loc.IsTurkish ? "TÜCCAR" : "CART";
        if (low.Contains("halkevi") || low.Contains("yığın") || low.Contains("sera") || low.Contains("bundle")) return Loc.IsTurkish ? "HALKEVİ" : "BUNDLE";
        if (low.Contains("etkinlik") || low.Contains("hikaye") || low.Contains("kalp") || low.Contains("event")) return Loc.IsTurkish ? "ETKİNLİK" : "EVENT";
        if (low.Contains("görev") || low.Contains("pano") || low.Contains("sipariş") || low.Contains("quest")) return Loc.IsTurkish ? "GÖREV" : "QUEST";
        if (low.Contains("makine") || low.Contains("fıçı") || low.Contains("kavanoz") || low.Contains("fırın") || low.Contains("machine")) return Loc.IsTurkish ? "MAKİNE" : "MACHINE";
        if (low.Contains("ekin") || low.Contains("hasat") || low.Contains("meyve") || low.Contains("crop")) return Loc.IsTurkish ? "ÇİFTLİK" : "FARM";
        if (low.Contains("kilit") || low.Contains("büyücü") || low.Contains("yıldıztohumu") || low.Contains("qi")) return Loc.IsTurkish ? "HEDEF" : "GOAL";
        return section switch
        {
            1 => Loc.IsTurkish ? "ACİL" : "URGENT",
            2 => Loc.IsTurkish ? "RUTİN" : "ROUTINE",
            _ => Loc.IsTurkish ? "FIRSAT" : "TIP"
        };
    }

    public void ReceiveTextInput(char character)
    {
        if (!this.IsTextInputFocused)
            return;
        if (character == '\b')
        {
            if (this.DraftText.Length > 0) this.DraftText = this.DraftText[..^1];
            return;
        }
        if (character == '\r' || character == '\n') { this.SubmitDraft(); return; }
        if (char.IsControl(character)) return;
        if (this.DraftText.Length < 72) this.DraftText += character;
    }

    public void ReceiveKeyPress(Keys key)
    {
        if (!this.IsTextInputFocused)
            return;
        if (key == Keys.Escape) this.InputFocused = false;
        else if (key == Keys.Enter) this.SubmitDraft();
    }

    private void SubmitDraft()
    {
        if (string.IsNullOrWhiteSpace(this.DraftText))
            return;
        this.NoteService.AddNote(this.DraftText);
        this.DraftText = "";
        this.Notify(Loc.IsTurkish ? "Not eklendi!" : "Task added!", true);
        Game1.playSound("smallSelect");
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

    private List<AssistantCard> GetVisibleCards()
    {
        return this.AssistantSectionFilter == 0
            ? this.AssistantCards
            : this.AssistantCards.Where(c => c.Section == this.AssistantSectionFilter).ToList();
    }

    public void HandleLeftClick(Rectangle area, int x, int y)
    {
        if (this.MaxScroll > 0 && this.ActiveScrollTrack.Height > 0)
        {
            Rectangle hit = new(this.ActiveScrollTrack.X - 4, this.ActiveScrollTrack.Y, this.ActiveScrollTrack.Width + 8, this.ActiveScrollTrack.Height);
            if (hit.Contains(x, y))
            {
                this.DraggingScrollbar = true;
                this.InputFocused = false;
                this.ScrollOffset = OsThemeRenderer.ScrollOffsetFromPointerY(this.ActiveScrollTrack, this.MaxScroll, y);
                return;
            }
        }

        Rectangle pad = new(area.X + 16, area.Y + 12, area.Width - 32, area.Height - 24);
        Rectangle t0 = new(pad.X, pad.Y, 260, 36);
        Rectangle t1 = new(t0.Right + 10, pad.Y, 310, 36);
        if (t0.Contains(x, y)) { this.ActiveTab = 0; this.ScrollOffset = 0; Game1.playSound("smallSelect"); return; }
        if (this.HasLiveState && t1.Contains(x, y)) { this.ActiveTab = 1; this.ScrollOffset = 0; this.InputFocused = false; this.RefreshLiveAssistant(); Game1.playSound("smallSelect"); return; }

        if (this.ActiveTab == 1)
        {
            Rectangle refBtn = new(pad.Right - 180, pad.Y, 180, 36);
            if (refBtn.Contains(x, y))
            {
                this.RefreshLiveAssistant();
                this.Notify(Loc.IsTurkish ? "Canlı Asistan kartları yenilendi." : "Live Assistant cards refreshed.", true);
                Game1.playSound("coin");
                return;
            }

            // Bölüm filtre butonları
            int fy = pad.Y + 46;
            int[] fWidths = { 130, 150, 170, 170 };
            int fx = pad.X;
            for (int i = 0; i < 4; i++)
            {
                Rectangle fBtn = new(fx, fy, fWidths[i], 34);
                if (fBtn.Contains(x, y))
                {
                    this.AssistantSectionFilter = i;
                    this.ScrollOffset = 0;
                    Game1.playSound("smallSelect");
                    return;
                }
                fx += fWidths[i] + 8;
            }

            // Kart üzerindeki "+ Not Al" butonu tıklaması
            Rectangle listArea = new(pad.X, fy + 44, pad.Width - 22, pad.Bottom - (fy + 44));
            if (!listArea.Contains(x, y))
                return;

            var cards = this.GetVisibleCards();
            int curY = listArea.Y - this.ScrollOffset;
            foreach (var c in cards)
            {
                int ch = this.ComputeCardHeight(c, listArea.Width);
                Rectangle cardRect = new(listArea.X, curY, listArea.Width, ch);
                if (cardRect.Bottom >= listArea.Y && cardRect.Y <= listArea.Bottom)
                {
                    Rectangle pinBtn = new(cardRect.Right - 134, cardRect.Y + 10, 122, 32);
                    if (pinBtn.Contains(x, y))
                    {
                        string noteTxt = string.IsNullOrEmpty(c.Detail) ? c.Title : $"{c.Title}: {c.Detail}";
                        if (noteTxt.Length > 72) noteTxt = noteTxt[..69] + "...";
                        this.NoteService.AddNote(noteTxt);
                        this.Notify(Loc.IsTurkish ? "Yapılacaklara eklendi!" : "Pinned to checklist!", true);
                        Game1.playSound("coin");
                        return;
                    }
                }
                curY += ch + 10;
            }
            return;
        }

        // Tab 0: Not girişi + liste
        int barY = pad.Y + 48;
        Rectangle inputBox = new(pad.X, barY, pad.Width - 310, 38);
        Rectangle addBtn = new(inputBox.Right + 10, barY, 114, 38);
        Rectangle clearDoneBtn = new(addBtn.Right + 8, barY, 178, 38);

        if (inputBox.Contains(x, y)) { this.InputFocused = true; Game1.playSound("smallSelect"); return; }
        this.InputFocused = false;

        if (addBtn.Contains(x, y)) { this.SubmitDraft(); return; }
        if (clearDoneBtn.Contains(x, y))
        {
            this.NoteService.ClearCompletedNotes();
            this.Notify(Loc.IsTurkish ? "Tamamlanan notlar temizlendi." : "Completed tasks cleared.", true);
            Game1.playSound("trashcan");
            return;
        }

        Rectangle notesList = new(pad.X, barY + 50, pad.Width - 22, pad.Bottom - (barY + 50));
        if (!notesList.Contains(x, y))
            return;

        var notes = this.NoteService.State.Notes;
        int rowH = 52;
        for (int i = 0; i < notes.Count; i++)
        {
            int ry = notesList.Y + i * (rowH + 6) - this.ScrollOffset;
            if (ry + rowH < notesList.Y || ry > notesList.Bottom)
                continue;
            Rectangle row = new(notesList.X, ry, notesList.Width, rowH);
            if (!row.Contains(x, y))
                continue;

            Rectangle delBtn = new(row.Right - 98, ry + 10, 88, 32);
            if (delBtn.Contains(x, y))
            {
                this.NoteService.DeleteNote(notes[i].Id);
                Game1.playSound("trashcan");
                return;
            }
            this.NoteService.ToggleNote(notes[i].Id);
            Game1.playSound("smallSelect");
            return;
        }
    }

    private int ComputeCardHeight(AssistantCard c, int cardWidth)
    {
        int tagW = Math.Max(104, (int)Game1.smallFont.MeasureString(OsThemeRenderer.SanitizeForFont(Game1.smallFont, c.Tag)).X + 22);
        int titleMaxW = Math.Max(140, cardWidth - tagW - 166);
        var titleLines = OsThemeRenderer.WrapLines(Game1.smallFont, c.Title, titleMaxW, 1f);
        int titleH = Math.Max(1, titleLines.Count) * 28;

        int detailH = 0;
        if (!string.IsNullOrWhiteSpace(c.Detail))
        {
            var wrapped = OsThemeRenderer.WrapLines(Game1.smallFont, c.Detail, cardWidth - 36, 1f);
            detailH = wrapped.Count * 26 + 8;
        }

        return Math.Max(64, 16 + titleH + detailH + 10);
    }

    public void Draw(SpriteBatch b, Rectangle area, int mouseX, int mouseY)
    {
        PcThemeConfig theme = this.HotReload.Theme;
        Rectangle pad = new(area.X + 16, area.Y + 12, area.Width - 32, area.Height - 24);
        this.ActiveScrollTrack = Rectangle.Empty;

        Rectangle t0 = new(pad.X, pad.Y, 260, 36);
        Rectangle t1 = new(t0.Right + 10, pad.Y, 310, 36);
        OsThemeRenderer.DrawButton(b, t0, Loc.Get("notes.tab.todo", new { count = this.NoteService.State.Notes.Count }), this.ActiveTab == 0 ? theme.Accent * 0.28f : theme.CardBg, theme.CardHover, this.ActiveTab == 0 ? theme.Accent : theme.WindowBorder, theme.TextPrimary, mouseX, mouseY, 1f, this.ActiveTab == 0);
        if (this.HasLiveState)
            OsThemeRenderer.DrawButton(b, t1, Loc.Get("notes.tab.live"), this.ActiveTab == 1 ? theme.Success * 0.28f : theme.CardBg, theme.CardHover, this.ActiveTab == 1 ? theme.Success : theme.WindowBorder, theme.TextPrimary, mouseX, mouseY, 1f, this.ActiveTab == 1);

        if (this.ActiveTab == 0 || !this.HasLiveState)
            this.DrawNotesTab(b, pad, mouseX, mouseY, theme);
        else
            this.DrawLiveAssistantTab(b, pad, mouseX, mouseY, theme);
    }

    private void DrawNotesTab(SpriteBatch b, Rectangle pad, int mouseX, int mouseY, PcThemeConfig theme)
    {
        int barY = pad.Y + 48;
        Rectangle inputBox = new(pad.X, barY, pad.Width - 310, 38);
        OsThemeRenderer.DrawPanel(b, inputBox, theme.Sidebar, this.InputFocused ? theme.Accent : theme.WindowBorder, this.InputFocused ? 2 : 1);
        string txt = string.IsNullOrEmpty(this.DraftText) && !this.InputFocused
            ? Loc.Get("notes.input.hint")
            : this.DraftText + (this.InputFocused && (Game1.currentGameTime.TotalGameTime.Milliseconds / 450) % 2 == 0 ? "|" : "");
        OsThemeRenderer.DrawTextTruncated(b, Game1.smallFont, txt, new Vector2(inputBox.X + 10, inputBox.Y + 6), inputBox.Width - 20, string.IsNullOrEmpty(this.DraftText) && !this.InputFocused ? theme.TextMuted : theme.TextPrimary, 1f);

        OsThemeRenderer.DrawButton(b, new Rectangle(inputBox.Right + 10, barY, 114, 38), Loc.Get("notes.add"), theme.Success * 0.28f, theme.Success * 0.48f, theme.Success, theme.TextPrimary, mouseX, mouseY, 1f);
        OsThemeRenderer.DrawButton(b, new Rectangle(inputBox.Right + 132, barY, 178, 38), Loc.Get("notes.cleardone"), theme.CardBg, theme.Danger * 0.35f, theme.WindowBorder, theme.TextMuted, mouseX, mouseY, 1f);

        Rectangle listArea = new(pad.X, barY + 50, pad.Width - 22, pad.Bottom - (barY + 50));
        var notes = this.NoteService.State.Notes;
        if (notes.Count == 0)
        {
            OsThemeRenderer.DrawPanel(b, new Rectangle(listArea.X, listArea.Y, listArea.Width, 68), theme.CardBg, theme.WindowBorder, 1);
            string emptyNote = Loc.IsTurkish
                ? (this.HasLiveState ? "Henüz not eklemedin. Yukarıya yazıp Enter'a bas veya Canlı Asistan'dan '+ Not Al' de!" : "Henüz not eklemedin. Yukarıya yapılacak bir şey yazıp Enter'a bas!")
                : (this.HasLiveState ? "No tasks yet. Type above and press Enter, or click '+ Pin Note' from Live Assistant!" : "No tasks yet. Type a task above and press Enter!");
            OsThemeRenderer.DrawText(b, Game1.smallFont, emptyNote, new Vector2(listArea.X + 16, listArea.Y + 20), theme.TextMuted, 1f);
            return;
        }

        int rowH = 52;
        this.MaxScroll = Math.Max(0, notes.Count * (rowH + 6) - listArea.Height);
        this.ScrollOffset = Math.Clamp(this.ScrollOffset, 0, this.MaxScroll);

        Rectangle prevScissor = b.GraphicsDevice.ScissorRectangle;
        b.End();
        b.GraphicsDevice.ScissorRectangle = Rectangle.Intersect(b.GraphicsDevice.Viewport.Bounds, listArea);
        b.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp, null, new RasterizerState { ScissorTestEnable = true });

        for (int i = 0; i < notes.Count; i++)
        {
            int ry = listArea.Y + i * (rowH + 6) - this.ScrollOffset;
            if (ry + rowH < listArea.Y || ry > listArea.Bottom)
                continue;

            var n = notes[i];
            Rectangle row = new(listArea.X, ry, listArea.Width, rowH);
            OsThemeRenderer.DrawPanel(b, row, n.IsDone ? theme.Sidebar : theme.CardBg, n.IsDone ? theme.Success * 0.45f : theme.WindowBorder, 1);

            Rectangle cb = new(row.X + 12, ry + 14, 24, 24);
            OsThemeRenderer.DrawPanel(b, cb, n.IsDone ? theme.Success : theme.Sidebar, n.IsDone ? theme.Success : theme.Accent, 1);
            if (n.IsDone)
                OsThemeRenderer.DrawText(b, Game1.smallFont, "v", new Vector2(cb.X + 5, cb.Y - 2), Color.Black, 1f, shadow: false);

            OsThemeRenderer.DrawTextTruncated(b, Game1.smallFont, n.Text, new Vector2(cb.Right + 12, ry + 12), row.Width - 294, n.IsDone ? theme.TextMuted : theme.TextPrimary, 1f);
            OsThemeRenderer.DrawTextRightAligned(b, Game1.smallFont, n.CreatedDate, row.Right - 112, ry + 12, theme.TextMuted * 0.8f, 1f);
            OsThemeRenderer.DrawButton(b, new Rectangle(row.Right - 98, ry + 10, 88, 32), Loc.Get("mail.delete"), theme.Sidebar, theme.Danger * 0.4f, theme.Danger * 0.6f, theme.TextPrimary, mouseX, mouseY, 1f);
        }

        b.End();
        b.GraphicsDevice.ScissorRectangle = prevScissor;
        b.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp);

        this.ActiveScrollTrack = new Rectangle(listArea.Right + 6, listArea.Y, 14, listArea.Height);
        OsThemeRenderer.DrawScrollbar(b, this.ActiveScrollTrack, this.ScrollOffset, this.MaxScroll, theme, mouseX, mouseY, this.DraggingScrollbar);
    }

    private void DrawLiveAssistantTab(SpriteBatch b, Rectangle pad, int mouseX, int mouseY, PcThemeConfig theme)
    {
        OsThemeRenderer.DrawButton(b, new Rectangle(pad.Right - 180, pad.Y, 180, 36), Loc.Get("notes.refresh"), theme.CardBg, theme.CardHover, theme.Success * 0.7f, theme.TextPrimary, mouseX, mouseY, 1f);

        int fy = pad.Y + 46;
        int cAll = this.AssistantCards.Count;
        int c1 = this.AssistantCards.Count(c => c.Section == 1);
        int c2 = this.AssistantCards.Count(c => c.Section == 2);
        int c3 = this.AssistantCards.Count(c => c.Section == 3);

        string[] fLabels = Loc.IsTurkish
            ? new[] { $"Tümü ({cAll})", $"Acil ({c1})", $"Çiftlik ({c2})", $"Stratejik ({c3})" }
            : new[] { $"All ({cAll})", $"Urgent ({c1})", $"Farm ({c2})", $"Strategy ({c3})" };
        int[] fWidths = { 130, 150, 170, 170 };
        Color[] fCols = { theme.Accent, theme.Danger, theme.Success, theme.Warning };
        int fx = pad.X;
        for (int i = 0; i < 4; i++)
        {
            bool act = this.AssistantSectionFilter == i;
            Rectangle fBtn = new(fx, fy, fWidths[i], 34);
            OsThemeRenderer.DrawButton(b, fBtn, fLabels[i], act ? fCols[i] * 0.25f : theme.CardBg, theme.CardHover, act ? fCols[i] : theme.WindowBorder, act ? theme.TextPrimary : theme.TextMuted, mouseX, mouseY, 1f, act);
            fx += fWidths[i] + 8;
        }

        Rectangle listArea = new(pad.X, fy + 44, pad.Width - 22, pad.Bottom - (fy + 44));
        var cards = this.GetVisibleCards();

        int totalH = 0;
        foreach (var c in cards)
            totalH += this.ComputeCardHeight(c, listArea.Width) + 10;

        this.MaxScroll = Math.Max(0, totalH - listArea.Height);
        this.ScrollOffset = Math.Clamp(this.ScrollOffset, 0, this.MaxScroll);

        Rectangle prevScissor = b.GraphicsDevice.ScissorRectangle;
        b.End();
        b.GraphicsDevice.ScissorRectangle = Rectangle.Intersect(b.GraphicsDevice.Viewport.Bounds, listArea);
        b.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp, null, new RasterizerState { ScissorTestEnable = true });

        int curY = listArea.Y - this.ScrollOffset;
        foreach (var c in cards)
        {
            int ch = this.ComputeCardHeight(c, listArea.Width);
            Rectangle cardRect = new(listArea.X, curY, listArea.Width, ch);
            if (cardRect.Bottom >= listArea.Y && cardRect.Y <= listArea.Bottom)
            {
                Color accent = c.Section == 1 ? theme.Danger : (c.Section == 2 ? theme.Success : theme.Accent);
                OsThemeRenderer.DrawPanel(b, cardRect, theme.CardBg, accent * 0.55f, 1);
                OsThemeRenderer.DrawRect(b, new Rectangle(cardRect.X, cardRect.Y, 5, cardRect.Height), accent);

                int tagW = Math.Max(104, (int)Game1.smallFont.MeasureString(OsThemeRenderer.SanitizeForFont(Game1.smallFont, c.Tag)).X + 22);
                OsThemeRenderer.DrawBadge(b, new Rectangle(cardRect.X + 14, cardRect.Y + 12, tagW, 28), c.Tag, accent * 0.22f, accent, 1f);

                int titleMaxW = Math.Max(140, cardRect.Width - tagW - 178);
                var titleLines = OsThemeRenderer.WrapLines(Game1.smallFont, c.Title, titleMaxW, 1f);
                int ty = cardRect.Y + 12;
                foreach (string tLine in titleLines)
                {
                    OsThemeRenderer.DrawText(b, Game1.smallFont, tLine, new Vector2(cardRect.X + 24 + tagW, ty), theme.TextPrimary, 1f);
                    ty += 28;
                }

                Rectangle pinBtn = new(cardRect.Right - 134, cardRect.Y + 10, 122, 32);
                OsThemeRenderer.DrawButton(b, pinBtn, Loc.Get("notes.pin"), theme.Sidebar, theme.Success * 0.35f, theme.Success * 0.7f, theme.Success, mouseX, mouseY, 1f);

                // Açıklama (yumuşak gri kontrastlı, alt satıra sarılı)
                if (!string.IsNullOrWhiteSpace(c.Detail))
                {
                    var wrapped = OsThemeRenderer.WrapLines(Game1.smallFont, c.Detail, cardRect.Width - 36, 1f);
                    int dy = Math.Max(cardRect.Y + 48, ty + 4);
                    foreach (string line in wrapped)
                    {
                        OsThemeRenderer.DrawText(b, Game1.smallFont, line, new Vector2(cardRect.X + 16, dy), theme.TextMuted, 1f);
                        dy += 26;
                    }
                }
            }
            curY += ch + 10;
        }

        b.End();
        b.GraphicsDevice.ScissorRectangle = prevScissor;
        b.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp);

        this.ActiveScrollTrack = new Rectangle(listArea.Right + 6, listArea.Y, 14, listArea.Height);
        OsThemeRenderer.DrawScrollbar(b, this.ActiveScrollTrack, this.ScrollOffset, this.MaxScroll, theme, mouseX, mouseY, this.DraggingScrollbar);
    }
}
