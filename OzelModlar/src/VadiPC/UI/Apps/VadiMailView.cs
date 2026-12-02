using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using StardewValley;
using VadiPC.Config;
using VadiPC.Services;

namespace VadiPC.UI.Apps;

public sealed class VadiMailView : IOsAppView
{
    private readonly MailNoteService MailService;
    private readonly HotReloadManager HotReload;
    private readonly Action<string, bool> Notify;

    private string? SelectedMailId;
    private int ScrollOffset;
    private int MaxScroll;
    private bool DraggingScrollbar;
    private Rectangle ActiveScrollTrack = Rectangle.Empty;

    public string AppId => "mail";
    public string Title => Loc.Get("app.mail.title");
    public int IconIndex => OsThemeRenderer.IconMail;
    public bool IsTextInputFocused => false;

    public VadiMailView(MailNoteService mailService, HotReloadManager hotReload, Action<string, bool> notify)
    {
        this.MailService = mailService;
        this.HotReload = hotReload;
        this.Notify = notify;
    }

    public void OnOpened()
    {
        this.DraggingScrollbar = false;
        this.MailService.EnsureWelcomeMail();
        if (this.SelectedMailId is null && this.MailService.State.Emails.Count > 0)
        {
            this.SelectedMailId = this.MailService.State.Emails[0].Id;
            this.MailService.MarkRead(this.SelectedMailId);
        }
    }

    public void OnHotReload() { }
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
        Rectangle markAllBtn = new(pad.Right - 224, pad.Y, 224, 36);
        if (markAllBtn.Contains(x, y))
        {
            this.MailService.MarkAllRead();
            this.Notify(Loc.IsTurkish ? "Tüm e-postalar okundu işaretlendi." : "All emails marked as read.", true);
            Game1.playSound("smallSelect");
            return;
        }

        int bodyY = pad.Y + 46;
        int bodyH = pad.Bottom - bodyY;
        int leftW = Math.Clamp((int)(pad.Width * 0.40f), 280, 420);
        Rectangle listArea = new(pad.X, bodyY, leftW - 18, bodyH);
        Rectangle readerArea = new(pad.X + leftW + 10, bodyY, pad.Width - leftW - 10, bodyH);

        // Sol e-posta listesi tıklaması
        if (listArea.Contains(x, y))
        {
            var emails = this.MailService.State.Emails;
            int rowH = 66;
            for (int i = 0; i < emails.Count; i++)
            {
                int ry = listArea.Y + i * (rowH + 6) - this.ScrollOffset;
                if (ry + rowH < listArea.Y || ry > listArea.Bottom)
                    continue;
                Rectangle row = new(listArea.X, ry, listArea.Width, rowH);
                if (row.Contains(x, y))
                {
                    this.SelectedMailId = emails[i].Id;
                    this.MailService.MarkRead(this.SelectedMailId);
                    Game1.playSound("smallSelect");
                    return;
                }
            }
        }

        // Sağ panelde Sil butonu
        if (this.SelectedMailId is not null)
        {
            Rectangle delBtn = new(readerArea.Right - 110, readerArea.Y + 12, 96, 34);
            if (delBtn.Contains(x, y))
            {
                this.MailService.DeleteMail(this.SelectedMailId);
                this.SelectedMailId = this.MailService.State.Emails.FirstOrDefault()?.Id;
                this.Notify(Loc.IsTurkish ? "E-posta silindi." : "Email deleted.", true);
                Game1.playSound("trashcan");
            }
        }
    }

    public void Draw(SpriteBatch b, Rectangle area, int mouseX, int mouseY)
    {
        PcThemeConfig theme = this.HotReload.Theme;
        Rectangle pad = new(area.X + 16, area.Y + 12, area.Width - 32, area.Height - 24);
        this.ActiveScrollTrack = Rectangle.Empty;

        int unread = this.MailService.UnreadMailCount;
        OsThemeRenderer.DrawText(b, Game1.smallFont, Loc.Get("mail.header", new { total = this.MailService.State.Emails.Count, unread }), new Vector2(pad.X, pad.Y + 4), theme.TextPrimary, 1f);
        OsThemeRenderer.DrawButton(b, new Rectangle(pad.Right - 224, pad.Y, 224, 36), Loc.Get("mail.markall"), theme.CardBg, theme.CardHover, theme.Accent * 0.7f, theme.TextPrimary, mouseX, mouseY, 1f);

        int bodyY = pad.Y + 46;
        int bodyH = pad.Bottom - bodyY;
        int leftW = Math.Clamp((int)(pad.Width * 0.40f), 280, 420);
        Rectangle listArea = new(pad.X, bodyY, leftW - 18, bodyH);
        Rectangle readerArea = new(pad.X + leftW + 10, bodyY, pad.Width - leftW - 10, bodyH);

        // Sol Liste
        var emails = this.MailService.State.Emails;
        int rowH = 66;
        this.MaxScroll = Math.Max(0, emails.Count * (rowH + 6) - listArea.Height);
        this.ScrollOffset = Math.Clamp(this.ScrollOffset, 0, this.MaxScroll);

        Rectangle prevScissor = b.GraphicsDevice.ScissorRectangle;
        b.End();
        b.GraphicsDevice.ScissorRectangle = Rectangle.Intersect(b.GraphicsDevice.Viewport.Bounds, listArea);
        b.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp, null, new RasterizerState { ScissorTestEnable = true });

        for (int i = 0; i < emails.Count; i++)
        {
            int ry = listArea.Y + i * (rowH + 6) - this.ScrollOffset;
            if (ry + rowH < listArea.Y || ry > listArea.Bottom)
                continue;

            var mail = emails[i];
            bool selected = mail.Id == this.SelectedMailId;
            Rectangle row = new(listArea.X, ry, listArea.Width, rowH);
            OsThemeRenderer.DrawPanel(b, row, selected ? theme.CardHover : theme.CardBg, selected ? theme.Accent : theme.WindowBorder, selected ? 2 : 1);

            if (!mail.IsRead)
                OsThemeRenderer.DrawRect(b, new Rectangle(row.X + 8, row.Y + 14, 8, 8), theme.Accent);

            int tx = row.X + (mail.IsRead ? 12 : 22);
            string safeDate = OsThemeRenderer.SanitizeForFont(Game1.smallFont, mail.DateLabel);
            float dateW = Game1.smallFont.MeasureString(safeDate).X;
            OsThemeRenderer.DrawTextTruncated(b, Game1.smallFont, mail.Sender, new Vector2(tx, row.Y + 7), Math.Max(60, row.Width - dateW - 36), mail.IsRead ? theme.TextMuted : theme.Accent, 1f);
            OsThemeRenderer.DrawTextRightAligned(b, Game1.smallFont, mail.DateLabel, row.Right - 10, row.Y + 7, theme.TextMuted, 1f);
            OsThemeRenderer.DrawTextTruncated(b, Game1.smallFont, mail.Subject, new Vector2(tx, row.Y + 34), row.Width - 26, theme.TextPrimary, 1f);
        }

        b.End();
        b.GraphicsDevice.ScissorRectangle = prevScissor;
        b.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp);

        this.ActiveScrollTrack = new Rectangle(listArea.Right + 4, listArea.Y, 12, listArea.Height);
        OsThemeRenderer.DrawScrollbar(b, this.ActiveScrollTrack, this.ScrollOffset, this.MaxScroll, theme, mouseX, mouseY, this.DraggingScrollbar);

        // Sağ Okuyucu
        OsThemeRenderer.DrawPanel(b, readerArea, theme.CardBg, theme.WindowBorder, 1);
        var current = emails.FirstOrDefault(e => e.Id == this.SelectedMailId);
        if (current is null)
        {
            OsThemeRenderer.DrawText(b, Game1.smallFont, Loc.Get("mail.select"), new Vector2(readerArea.X + 20, readerArea.Y + 24), theme.TextMuted, 1f);
            return;
        }

        OsThemeRenderer.DrawTextTruncated(b, Game1.smallFont, current.Subject, new Vector2(readerArea.X + 18, readerArea.Y + 14), readerArea.Width - 140, theme.TextPrimary, 1f);
        OsThemeRenderer.DrawButton(b, new Rectangle(readerArea.Right - 110, readerArea.Y + 12, 96, 34), Loc.Get("mail.delete"), theme.Danger * 0.22f, theme.Danger * 0.45f, theme.Danger, theme.TextPrimary, mouseX, mouseY, 1f);
        string metaLine = Loc.IsTurkish
            ? $"Gönderen: {current.Sender}  |  Kategori: {current.Category}  |  {current.DateLabel}"
            : $"From: {current.Sender}  |  Category: {current.Category}  |  {current.DateLabel}";
        OsThemeRenderer.DrawTextTruncated(b, Game1.smallFont, metaLine, new Vector2(readerArea.X + 18, readerArea.Y + 48), readerArea.Width - 36, theme.Accent, 1f);
        OsThemeRenderer.DrawRect(b, new Rectangle(readerArea.X + 16, readerArea.Y + 78, readerArea.Width - 32, 1), theme.WindowBorder);

        Rectangle bodyBounds = new(readerArea.X + 18, readerArea.Y + 90, readerArea.Width - 36, readerArea.Height - 106);
        OsThemeRenderer.DrawWrappedText(b, Game1.smallFont, current.Body, bodyBounds, theme.TextPrimary, 1f);
    }
}
