using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using StardewValley;
using VadiPC.Config;
using VadiPC.Services;

namespace VadiPC.UI.Apps;

public sealed class VadiBankView : IOsAppView
{
    private static readonly long[] QuickAmounts = { 1000, 5000, 25000, 100000 };

    private readonly BankService Bank;
    private readonly HotReloadManager HotReload;
    private readonly Action<string, bool> Notify;

    private int ActiveTab; // 0: Mevduat, 1: Krediler, 2: Hesap Hareketleri
    private int ScrollOffset;
    private int MaxScroll;
    private bool DraggingScrollbar;
    private Rectangle ActiveScrollTrack = Rectangle.Empty;

    public string AppId => "bank";
    public string Title => Loc.Get("app.bank.title");
    public int IconIndex => OsThemeRenderer.IconBank;
    public bool IsTextInputFocused => false;

    public VadiBankView(BankService bank, HotReloadManager hotReload, Action<string, bool> notify)
    {
        this.Bank = bank;
        this.HotReload = hotReload;
        this.Notify = notify;
    }

    public void OnOpened()
    {
        this.ScrollOffset = 0;
    }

    public void OnHotReload() { }
    public void ReceiveTextInput(char character) { }
    public void ReceiveKeyPress(Keys key) { }

    public void ReceiveScrollWheel(int direction)
    {
        this.ScrollOffset = Math.Clamp(this.ScrollOffset + (direction > 0 ? -48 : 48), 0, Math.Max(0, this.MaxScroll));
    }

    public void HandleLeftClickHeld(Rectangle area, int x, int y)
    {
        if (this.DraggingScrollbar && this.MaxScroll > 0 && this.ActiveScrollTrack.Height > 0)
            this.ScrollOffset = OsThemeRenderer.ScrollOffsetFromPointerY(this.ActiveScrollTrack, this.MaxScroll, y);
    }

    public void HandleReleaseLeftClick(int x, int y)
    {
        this.DraggingScrollbar = false;
    }

    public void HandleLeftClick(Rectangle area, int x, int y)
    {
        if (this.ActiveTab == 2 && this.MaxScroll > 0 && this.ActiveScrollTrack.Height > 0)
        {
            Rectangle hitTrack = new(this.ActiveScrollTrack.X - 4, this.ActiveScrollTrack.Y, this.ActiveScrollTrack.Width + 8, this.ActiveScrollTrack.Height);
            if (hitTrack.Contains(x, y))
            {
                this.DraggingScrollbar = true;
                this.ScrollOffset = OsThemeRenderer.ScrollOffsetFromPointerY(this.ActiveScrollTrack, this.MaxScroll, y);
                return;
            }
        }
        Rectangle pad = new(area.X + 16, area.Y + 12, area.Width - 32, area.Height - 24);
        int tabY = pad.Y + 98;

        // Sekme butonları
        int[] tabWidths = { 290, 290, 260 };
        int tx = pad.X;
        for (int i = 0; i < 3; i++)
        {
            Rectangle tabRect = new(tx, tabY, tabWidths[i], 36);
            if (tabRect.Contains(x, y))
            {
                this.ActiveTab = i;
                this.ScrollOffset = 0;
                Game1.playSound("smallSelect");
                return;
            }
            tx += tabWidths[i] + 8;
        }

        Rectangle body = new(pad.X, tabY + 46, pad.Width, pad.Bottom - (tabY + 46));
        if (this.ActiveTab == 0)
            this.HandleDepositTabClick(body, x, y);
        else if (this.ActiveTab == 1)
            this.HandleLoanTabClick(body, x, y);
    }

    private void HandleDepositTabClick(Rectangle body, int x, int y)
    {
        int colW = (body.Width - 16) / 2;
        Rectangle depPanel = new(body.X, body.Y, colW, body.Height);
        Rectangle wdPanel = new(depPanel.Right + 16, body.Y, colW, body.Height);

        int by = depPanel.Y + 86;
        int halfW = (colW - 36) / 2;
        for (int i = 0; i < QuickAmounts.Length; i++)
        {
            int bx = depPanel.X + 14 + (i % 2) * (halfW + 8);
            int rowY = by + (i / 2) * 48;
            Rectangle btn = new(bx, rowY, halfW, 40);
            if (btn.Contains(x, y))
            {
                var (ok, msg) = this.Bank.Deposit(QuickAmounts[i]);
                this.Notify(msg, ok);
                Game1.playSound(ok ? "coin" : "cancel");
                return;
            }
        }

        Rectangle depAll = new(depPanel.X + 14, by + 104, colW - 28, 42);
        if (depAll.Contains(x, y))
        {
            var (ok, msg) = this.Bank.Deposit(Game1.player.Money);
            this.Notify(msg, ok);
            Game1.playSound(ok ? "coin" : "cancel");
            return;
        }

        for (int i = 0; i < QuickAmounts.Length; i++)
        {
            int bx = wdPanel.X + 14 + (i % 2) * (halfW + 8);
            int rowY = by + (i / 2) * 48;
            Rectangle btn = new(bx, rowY, halfW, 40);
            if (btn.Contains(x, y))
            {
                var (ok, msg) = this.Bank.Withdraw(QuickAmounts[i]);
                this.Notify(msg, ok);
                Game1.playSound(ok ? "coin" : "cancel");
                return;
            }
        }

        Rectangle wdAll = new(wdPanel.X + 14, by + 104, colW - 28, 42);
        if (wdAll.Contains(x, y))
        {
            var (ok, msg) = this.Bank.Withdraw(this.Bank.State.BankBalance);
            this.Notify(msg, ok);
            Game1.playSound(ok ? "coin" : "cancel");
        }
    }

    private void HandleLoanTabClick(Rectangle body, int x, int y)
    {
        int colW = (body.Width - 16) / 2;
        Rectangle left = new(body.X, body.Y, colW, body.Height);
        Rectangle right = new(left.Right + 16, body.Y, colW, body.Height);

        var packages = this.HotReload.Rules.LoanPackages;
        int py = left.Y + 44;
        foreach (var pkg in packages)
        {
            Rectangle card = new(left.X + 10, py, left.Width - 20, 96);
            Rectangle takeBtn = new(card.Right - 166, card.Y + 29, 154, 38);
            if (takeBtn.Contains(x, y))
            {
                var (ok, msg) = this.Bank.TakeLoan(pkg);
                this.Notify(msg, ok);
                Game1.playSound(ok ? "purchase" : "cancel");
                return;
            }
            py += 104;
        }

        var loans = this.Bank.State.ActiveLoans;
        int ly = right.Y + 44;
        for (int i = 0; i < loans.Count; i++)
        {
            var loan = loans[i];
            Rectangle card = new(right.X + 10, ly, right.Width - 20, 98);
            Rectangle payBtn = new(card.Right - 202, card.Y + 30, 190, 38);
            if (payBtn.Contains(x, y))
            {
                var (ok, msg) = this.Bank.PayOffLoan(loan.LoanId);
                this.Notify(msg, ok);
                Game1.playSound(ok ? "coin" : "cancel");
                return;
            }
            ly += 106;
        }
    }

    public void Draw(SpriteBatch b, Rectangle area, int mouseX, int mouseY)
    {
        PcThemeConfig theme = this.HotReload.Theme;
        Rectangle pad = new(area.X + 16, area.Y + 12, area.Width - 32, area.Height - 24);

        // Üst 3 KPI Kartı (88px)
        int cardGap = 12;
        int kpiW = (pad.Width - cardGap * 2) / 3;
        Rectangle kpi1 = new(pad.X, pad.Y, kpiW, 88);
        Rectangle kpi2 = new(kpi1.Right + cardGap, pad.Y, kpiW, 88);
        Rectangle kpi3 = new(kpi2.Right + cardGap, pad.Y, kpiW, 88);

        this.DrawKpiCard(b, kpi1, Loc.Get("bank.kpi.wallet"), Loc.FormatGold(Game1.player.Money), Loc.Get("bank.kpi.wallet.sub"), theme.Warning, theme);
        this.DrawKpiCard(b, kpi2, Loc.Get("bank.kpi.deposit"), Loc.FormatGold(this.Bank.State.BankBalance), Loc.Get("bank.kpi.deposit.sub", new { rate = this.HotReload.Rules.DailyInterestRatePercent.ToString("0.#") }), theme.Success, theme);
        this.DrawKpiCard(b, kpi3, Loc.Get("bank.kpi.debt"), Loc.FormatGold(this.Bank.TotalLoanDebt), Loc.Get("bank.kpi.debt.sub", new { cur = this.Bank.State.ActiveLoans.Count, max = this.HotReload.Rules.MaxActiveLoans }), this.Bank.TotalLoanDebt > 0 ? theme.Danger : theme.TextMuted, theme);

        // Sekmeler
        int tabY = pad.Y + 98;
        string[] tabs = { Loc.Get("bank.tab.deposit"), Loc.Get("bank.tab.loans"), Loc.Get("bank.tab.history") };
        int[] tabWidths = { 290, 290, 260 };
        int tx = pad.X;
        for (int i = 0; i < tabs.Length; i++)
        {
            bool active = this.ActiveTab == i;
            Rectangle tabRect = new(tx, tabY, tabWidths[i], 36);
            OsThemeRenderer.DrawButton(b, tabRect, tabs[i], active ? theme.Accent * 0.28f : theme.CardBg, theme.CardHover, active ? theme.Accent : theme.WindowBorder, active ? theme.TextPrimary : theme.TextMuted, mouseX, mouseY, 1f, active);
            tx += tabWidths[i] + 8;
        }

        Rectangle body = new(pad.X, tabY + 46, pad.Width, pad.Bottom - (tabY + 46));
        if (this.ActiveTab == 0)
            this.DrawDepositTab(b, body, mouseX, mouseY, theme);
        else if (this.ActiveTab == 1)
            this.DrawLoanTab(b, body, mouseX, mouseY, theme);
        else
            this.DrawTransactionsTab(b, body, theme);
    }

    private void DrawKpiCard(SpriteBatch b, Rectangle rect, string label, string value, string sub, Color valueColor, PcThemeConfig theme)
    {
        OsThemeRenderer.DrawPanel(b, rect, theme.CardBg, theme.WindowBorder, 1);
        OsThemeRenderer.DrawRect(b, new Rectangle(rect.X, rect.Y, 4, rect.Height), valueColor);
        OsThemeRenderer.DrawTextTruncated(b, Game1.smallFont, label, new Vector2(rect.X + 14, rect.Y + 6), rect.Width - 22, theme.TextMuted, 1f);
        OsThemeRenderer.DrawTextTruncated(b, Game1.smallFont, value, new Vector2(rect.X + 14, rect.Y + 32), rect.Width - 22, valueColor, 1f);
        OsThemeRenderer.DrawTextTruncated(b, Game1.smallFont, sub, new Vector2(rect.X + 14, rect.Y + 58), rect.Width - 22, theme.TextMuted, 1f);
    }

    private void DrawDepositTab(SpriteBatch b, Rectangle body, int mouseX, int mouseY, PcThemeConfig theme)
    {
        int colW = (body.Width - 16) / 2;
        int halfW = (colW - 36) / 2;
        Rectangle depPanel = new(body.X, body.Y, colW, body.Height);
        Rectangle wdPanel = new(depPanel.Right + 16, body.Y, colW, body.Height);

        // Yatırma Paneli
        OsThemeRenderer.DrawPanel(b, depPanel, theme.CardBg, theme.Success * 0.45f, 1);
        OsThemeRenderer.DrawTextTruncated(b, Game1.smallFont, Loc.Get("bank.deposit.title"), new Vector2(depPanel.X + 14, depPanel.Y + 12), colW - 28, theme.Success, 1f);
        long estInterest = (long)Math.Floor(this.Bank.State.BankBalance * (this.HotReload.Rules.DailyInterestRatePercent / 100.0));
        if (this.HotReload.Rules.DailyInterestCap > 0)
            estInterest = Math.Min(estInterest, this.HotReload.Rules.DailyInterestCap);
        OsThemeRenderer.DrawTextTruncated(b, Game1.smallFont, Loc.Get("bank.deposit.est", new { val = Loc.FormatGold(estInterest) }), new Vector2(depPanel.X + 14, depPanel.Y + 44), colW - 28, theme.TextMuted, 1f);

        int by = depPanel.Y + 86;
        for (int i = 0; i < QuickAmounts.Length; i++)
        {
            int bx = depPanel.X + 14 + (i % 2) * (halfW + 8);
            int rowY = by + (i / 2) * 48;
            Rectangle btn = new(bx, rowY, halfW, 40);
            OsThemeRenderer.DrawButton(b, btn, $"+{Loc.FormatGold(QuickAmounts[i])}", theme.Sidebar, theme.Success * 0.35f, theme.Success * 0.65f, theme.TextPrimary, mouseX, mouseY, 1f);
        }
        OsThemeRenderer.DrawButton(b, new Rectangle(depPanel.X + 14, by + 104, colW - 28, 42), Loc.Get("bank.deposit.all"), theme.Success * 0.25f, theme.Success * 0.45f, theme.Success, theme.TextPrimary, mouseX, mouseY, 1f);

        // Çekme Paneli
        OsThemeRenderer.DrawPanel(b, wdPanel, theme.CardBg, theme.Accent * 0.45f, 1);
        OsThemeRenderer.DrawTextTruncated(b, Game1.smallFont, Loc.Get("bank.withdraw.title"), new Vector2(wdPanel.X + 14, wdPanel.Y + 12), colW - 28, theme.Accent, 1f);
        OsThemeRenderer.DrawTextTruncated(b, Game1.smallFont, Loc.Get("bank.withdraw.avail", new { val = Loc.FormatGold(this.Bank.State.BankBalance) }), new Vector2(wdPanel.X + 14, wdPanel.Y + 44), colW - 28, theme.TextMuted, 1f);

        for (int i = 0; i < QuickAmounts.Length; i++)
        {
            int bx = wdPanel.X + 14 + (i % 2) * (halfW + 8);
            int rowY = by + (i / 2) * 48;
            Rectangle btn = new(bx, rowY, halfW, 40);
            OsThemeRenderer.DrawButton(b, btn, $"-{Loc.FormatGold(QuickAmounts[i])}", theme.Sidebar, theme.Accent * 0.35f, theme.Accent * 0.65f, theme.TextPrimary, mouseX, mouseY, 1f);
        }
        OsThemeRenderer.DrawButton(b, new Rectangle(wdPanel.X + 14, by + 104, colW - 28, 42), Loc.Get("bank.withdraw.all"), theme.Accent * 0.25f, theme.Accent * 0.45f, theme.Accent, theme.TextPrimary, mouseX, mouseY, 1f);
    }

    private void DrawLoanTab(SpriteBatch b, Rectangle body, int mouseX, int mouseY, PcThemeConfig theme)
    {
        int colW = (body.Width - 16) / 2;
        Rectangle left = new(body.X, body.Y, colW, body.Height);
        Rectangle right = new(left.Right + 16, body.Y, colW, body.Height);

        OsThemeRenderer.DrawPanel(b, left, theme.CardBg, theme.WindowBorder, 1);
        OsThemeRenderer.DrawText(b, Game1.smallFont, Loc.Get("bank.loans.packages"), new Vector2(left.X + 12, left.Y + 10), theme.Accent, 1f);

        int py = left.Y + 44;
        foreach (var pkg in this.HotReload.Rules.LoanPackages)
        {
            long totalRepay = (long)Math.Ceiling(pkg.Principal * (1.0 + pkg.TotalInterestPercent / 100.0));
            long daily = (long)Math.Ceiling((double)totalRepay / Math.Max(1, pkg.Days));
            string pkgName = BankService.LocalizeLoanName(pkg.Id, pkg.Name);

            Rectangle card = new(left.X + 10, py, left.Width - 20, 96);
            OsThemeRenderer.DrawPanel(b, card, theme.Sidebar, theme.WindowBorder, 1);
            OsThemeRenderer.DrawTextTruncated(b, Game1.smallFont, pkgName, new Vector2(card.X + 12, card.Y + 8), card.Width - 186, theme.TextPrimary, 1f);
            string prinLine = Loc.IsTurkish ? $"Anapara: {Loc.FormatGold(pkg.Principal)}" : $"Principal: {Loc.FormatGold(pkg.Principal)}";
            string termLine = Loc.IsTurkish ? $"{pkg.Days} gün x {Loc.FormatGold(daily)}/gün" : $"{pkg.Days} days x {Loc.FormatGold(daily)}/day";
            OsThemeRenderer.DrawTextTruncated(b, Game1.smallFont, prinLine, new Vector2(card.X + 12, card.Y + 36), card.Width - 186, theme.Warning, 1f);
            OsThemeRenderer.DrawTextTruncated(b, Game1.smallFont, termLine, new Vector2(card.X + 12, card.Y + 64), card.Width - 186, theme.TextMuted, 1f);

            OsThemeRenderer.DrawButton(b, new Rectangle(card.Right - 166, card.Y + 29, 154, 38), Loc.Get("bank.loans.take"), theme.Accent * 0.28f, theme.Accent * 0.48f, theme.Accent, theme.TextPrimary, mouseX, mouseY, 1f);
            py += 104;
        }

        // Aktif Krediler
        OsThemeRenderer.DrawPanel(b, right, theme.CardBg, theme.WindowBorder, 1);
        OsThemeRenderer.DrawText(b, Game1.smallFont, Loc.Get("bank.loans.active", new { cur = this.Bank.State.ActiveLoans.Count, max = this.HotReload.Rules.MaxActiveLoans }), new Vector2(right.X + 12, right.Y + 10), theme.Warning, 1f);

        if (this.Bank.State.ActiveLoans.Count == 0)
        {
            OsThemeRenderer.DrawText(b, Game1.smallFont, Loc.Get("bank.loans.none"), new Vector2(right.X + 14, right.Y + 48), theme.TextMuted, 1f);
            return;
        }

        int ly = right.Y + 44;
        foreach (var loan in this.Bank.State.ActiveLoans)
        {
            string loanName = BankService.LocalizeLoanName(loan.PackageId, loan.Name);
            Rectangle card = new(right.X + 10, ly, right.Width - 20, 98);
            OsThemeRenderer.DrawPanel(b, card, theme.Sidebar, theme.Warning * 0.55f, 1);
            OsThemeRenderer.DrawTextTruncated(b, Game1.smallFont, loanName, new Vector2(card.X + 12, card.Y + 8), card.Width - 220, theme.TextPrimary, 1f);
            string remLine = Loc.IsTurkish ? $"Kalan Borç: {Loc.FormatGold(loan.RemainingAmount)}" : $"Remaining: {Loc.FormatGold(loan.RemainingAmount)}";
            string instLine = Loc.IsTurkish ? $"Taksit: {Loc.FormatGold(loan.DailyInstallment)} ({loan.DaysLeft} gün)" : $"Daily: {Loc.FormatGold(loan.DailyInstallment)} ({loan.DaysLeft}d left)";
            OsThemeRenderer.DrawTextTruncated(b, Game1.smallFont, remLine, new Vector2(card.X + 12, card.Y + 36), card.Width - 220, theme.Danger, 1f);
            OsThemeRenderer.DrawTextTruncated(b, Game1.smallFont, instLine, new Vector2(card.X + 12, card.Y + 64), card.Width - 220, theme.TextMuted, 1f);

            OsThemeRenderer.DrawButton(b, new Rectangle(card.Right - 202, card.Y + 30, 190, 38), Loc.Get("bank.loans.payoff"), theme.Success * 0.26f, theme.Success * 0.46f, theme.Success, theme.TextPrimary, mouseX, mouseY, 1f);
            ly += 106;
        }
    }

    private void DrawTransactionsTab(SpriteBatch b, Rectangle body, PcThemeConfig theme)
    {
        OsThemeRenderer.DrawPanel(b, body, theme.CardBg, theme.WindowBorder, 1);
        var list = this.Bank.State.Transactions;
        if (list.Count == 0)
        {
            OsThemeRenderer.DrawText(b, Game1.smallFont, Loc.Get("bank.hist.empty"), new Vector2(body.X + 16, body.Y + 20), theme.TextMuted, 1f);
            return;
        }

        // Sütun başlık şeridi
        Rectangle header = new(body.X + 10, body.Y + 8, body.Width - 32, 32);
        OsThemeRenderer.DrawRect(b, header, theme.TitleBar);
        OsThemeRenderer.DrawText(b, Game1.smallFont, Loc.Get("bank.hist.date"), new Vector2(header.X + 10, header.Y + 4), theme.TextMuted, 1f);
        OsThemeRenderer.DrawText(b, Game1.smallFont, Loc.Get("bank.hist.cat"), new Vector2(header.X + 195, header.Y + 4), theme.TextMuted, 1f);
        OsThemeRenderer.DrawText(b, Game1.smallFont, Loc.Get("bank.hist.desc"), new Vector2(header.X + 360, header.Y + 4), theme.TextMuted, 1f);
        OsThemeRenderer.DrawTextRightAligned(b, Game1.smallFont, Loc.Get("bank.hist.amount"), header.Right - 12, header.Y + 4, theme.TextMuted, 1f);

        Rectangle inner = new(body.X + 10, header.Bottom + 4, body.Width - 32, body.Height - 54);
        int rowH = 38;
        this.MaxScroll = Math.Max(0, list.Count * rowH - inner.Height);
        this.ScrollOffset = Math.Clamp(this.ScrollOffset, 0, this.MaxScroll);

        Rectangle prevScissor = b.GraphicsDevice.ScissorRectangle;
        b.End();
        b.GraphicsDevice.ScissorRectangle = Rectangle.Intersect(b.GraphicsDevice.Viewport.Bounds, inner);
        b.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp, null, new RasterizerState { ScissorTestEnable = true });

        for (int i = 0; i < list.Count; i++)
        {
            int ry = inner.Y + i * rowH - this.ScrollOffset;
            if (ry + rowH < inner.Y || ry > inner.Bottom)
                continue;

            var tx = list[i];
            if (i % 2 == 0)
                OsThemeRenderer.DrawRect(b, new Rectangle(inner.X, ry, inner.Width, rowH - 2), theme.Sidebar * 0.55f);

            string amountText = tx.AmountDelta >= 0
                ? $"+{SaveStateService.FormatGold(tx.AmountDelta)}"
                : $"-{SaveStateService.FormatGold(Math.Abs(tx.AmountDelta))}";
            Color amtColor = tx.AmountDelta >= 0 ? theme.Success : theme.Danger;
            float amtW = Game1.smallFont.MeasureString(OsThemeRenderer.SanitizeForFont(Game1.smallFont, amountText)).X;

            OsThemeRenderer.DrawTextTruncated(b, Game1.smallFont, tx.DateLabel, new Vector2(inner.X + 10, ry + 6), 178, theme.TextMuted, 1f);
            OsThemeRenderer.DrawTextTruncated(b, Game1.smallFont, tx.Category, new Vector2(inner.X + 195, ry + 6), 156, theme.Accent, 1f);
            OsThemeRenderer.DrawTextTruncated(b, Game1.smallFont, tx.Description, new Vector2(inner.X + 360, ry + 6), Math.Max(100, inner.Width - 376 - amtW), theme.TextPrimary, 1f);
            OsThemeRenderer.DrawTextRightAligned(b, Game1.smallFont, amountText, inner.Right - 12, ry + 6, amtColor, 1f);
        }

        b.End();
        b.GraphicsDevice.ScissorRectangle = prevScissor;
        b.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp);

        this.ActiveScrollTrack = new Rectangle(inner.Right + 6, inner.Y, 14, inner.Height);
        OsThemeRenderer.DrawScrollbar(b, this.ActiveScrollTrack, this.ScrollOffset, this.MaxScroll, theme, Game1.getMouseX(), Game1.getMouseY(), this.DraggingScrollbar);
    }
}
