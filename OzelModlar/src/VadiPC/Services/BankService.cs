using StardewValley;
using VadiPC.Config;
using VadiPC.Models;

namespace VadiPC.Services;

public sealed class BankService
{
    private readonly SaveStateService SaveService;
    private readonly HotReloadManager HotReload;

    public BankService(SaveStateService saveService, HotReloadManager hotReload)
    {
        this.SaveService = saveService;
        this.HotReload = hotReload;
    }

    public PcSaveState State => this.SaveService.State;
    public PcRulesConfig Rules => this.HotReload.Rules;

    public long TotalLoanDebt => this.State.ActiveLoans.Sum(l => l.RemainingAmount);

    public static string LocalizeLoanName(string packageId, string fallback)
    {
        if (!Loc.IsTurkish)
            return packageId switch
            {
                "small" => "Starter Farm Loan",
                "medium" => "Expansion & Barn Loan",
                "large" => "Grand Estate Loan",
                _ => fallback
            };

        return packageId switch
        {
            "small" => "Başlangıç Çiftlik Kredisi",
            "medium" => "Gelişim & Ahır Kredisi",
            "large" => "Büyük Yatırım Kredisi",
            _ => fallback
        };
    }

    public (bool ok, string message) Deposit(long amount)
    {
        if (amount <= 0)
            return (false, Loc.IsTurkish ? "Geçerli bir tutar girin." : "Enter a valid amount.");

        if (Game1.player.Money < amount)
            return (false, Loc.IsTurkish ? "Cüzdanınızda yeterli altın yok." : "Not enough gold in your wallet.");

        Game1.player.Money -= (int)Math.Min(amount, int.MaxValue);
        this.State.BankBalance += amount;
        this.SaveService.AddTransaction(
            Loc.IsTurkish ? "Yatırma" : "Deposit",
            Loc.IsTurkish ? "Cüzdandan mevduata aktarım" : "Transfer from wallet to bank",
            amount);
        this.SaveService.Save();
        return (true, Loc.IsTurkish
            ? $"{Loc.FormatGold(amount)} mevduata yatırıldı."
            : $"Deposited {Loc.FormatGold(amount)} into savings.");
    }

    public (bool ok, string message) Withdraw(long amount)
    {
        if (amount <= 0)
            return (false, Loc.IsTurkish ? "Geçerli bir tutar girin." : "Enter a valid amount.");

        if (this.State.BankBalance < amount)
            return (false, Loc.IsTurkish ? "Banka hesabınızda yeterli bakiye yok." : "Not enough balance in your bank account.");

        long safeTransfer = Math.Min(amount, int.MaxValue - Game1.player.Money);
        if (safeTransfer <= 0)
            return (false, Loc.IsTurkish ? "Cüzdan altın sınırına ulaşıldı." : "Wallet gold limit reached.");

        this.State.BankBalance -= safeTransfer;
        Game1.player.Money += (int)safeTransfer;
        this.SaveService.AddTransaction(
            Loc.IsTurkish ? "Çekme" : "Withdraw",
            Loc.IsTurkish ? "Mevduattan cüzdana aktarım" : "Transfer from bank to wallet",
            -safeTransfer);
        this.SaveService.Save();
        return (true, Loc.IsTurkish
            ? $"{Loc.FormatGold(safeTransfer)} cüzdana çekildi."
            : $"Withdrew {Loc.FormatGold(safeTransfer)} to wallet.");
    }

    public (bool ok, string message) TakeLoan(LoanPackageConfig package)
    {
        if (this.State.ActiveLoans.Count >= this.Rules.MaxActiveLoans)
            return (false, Loc.IsTurkish
                ? $"En fazla {this.Rules.MaxActiveLoans} aktif krediniz olabilir."
                : $"You can have at most {this.Rules.MaxActiveLoans} active loans.");

        if (package.MinTotalEarningsRequired > 0 && Game1.player.totalMoneyEarned < (uint)package.MinTotalEarningsRequired)
            return (false, Loc.IsTurkish
                ? $"Bu kredi için toplam {Loc.FormatGold(package.MinTotalEarningsRequired)} kazanca ulaşmalısın."
                : $"Requires {Loc.FormatGold(package.MinTotalEarningsRequired)} total earnings to unlock this loan.");

        long totalRepay = (long)Math.Ceiling(package.Principal * (1.0 + package.TotalInterestPercent / 100.0));
        int days = Math.Max(1, package.Days);
        long dailyInstallment = (long)Math.Ceiling((double)totalRepay / days);
        string loanName = LocalizeLoanName(package.Id, package.Name);

        var loan = new ActiveLoan
        {
            PackageId = package.Id,
            Name = loanName,
            Principal = package.Principal,
            TotalOwedInitial = totalRepay,
            RemainingAmount = totalRepay,
            DailyInstallment = dailyInstallment,
            DaysLeft = days,
            MissedDays = 0
        };

        this.State.ActiveLoans.Add(loan);
        Game1.player.Money += (int)Math.Min(package.Principal, int.MaxValue - Game1.player.Money);
        this.SaveService.AddTransaction(
            Loc.IsTurkish ? "Kredi" : "Loan",
            Loc.IsTurkish ? $"{loanName} onaylandı (Cüzdana yattı)" : $"{loanName} approved (Paid to wallet)",
            package.Principal);
        this.SaveService.Save();

        return (true, Loc.IsTurkish
            ? $"{Loc.FormatGold(package.Principal)} kredi cüzdanınıza yatırıldı!"
            : $"Loan of {Loc.FormatGold(package.Principal)} deposited to your wallet!");
    }

    public (bool ok, string message) PayOffLoan(string loanId)
    {
        var loan = this.State.ActiveLoans.FirstOrDefault(l => l.LoanId == loanId);
        if (loan is null)
            return (false, Loc.IsTurkish ? "Kredi bulunamadı." : "Loan not found.");

        string loanName = LocalizeLoanName(loan.PackageId, loan.Name);
        long remaining = loan.RemainingAmount;
        long totalAvailable = (long)Game1.player.Money + this.State.BankBalance;
        if (totalAvailable < remaining)
            return (false, Loc.IsTurkish
                ? $"Kapatmak için {Loc.FormatGold(remaining)} gerekli."
                : $"Need {Loc.FormatGold(remaining)} to pay off this loan.");

        long fromWallet = Math.Min(Game1.player.Money, remaining);
        long fromBank = remaining - fromWallet;
        Game1.player.Money -= (int)fromWallet;
        this.State.BankBalance -= fromBank;

        this.State.ActiveLoans.Remove(loan);
        this.SaveService.AddTransaction(
            Loc.IsTurkish ? "Kredi Kapatma" : "Loan Payoff",
            Loc.IsTurkish ? $"{loanName} erken kapatıldı" : $"{loanName} paid off early",
            -remaining);
        this.SaveService.Save();

        return (true, Loc.IsTurkish ? $"{loanName} tamamen kapatıldı!" : $"{loanName} fully paid off!");
    }

    public List<string> ProcessNewDay(int currentTotalDays, bool forceSim = false)
    {
        var summaryNotes = new List<string>();
        if (!forceSim && this.State.LastProcessedTotalDays >= currentTotalDays)
            return summaryNotes;

        // 1. Günlük mevduat faizi
        if (this.State.BankBalance > 0 && this.Rules.DailyInterestRatePercent > 0)
        {
            long interest = (long)Math.Floor(this.State.BankBalance * (this.Rules.DailyInterestRatePercent / 100.0));
            if (this.Rules.DailyInterestCap > 0)
                interest = Math.Min(interest, this.Rules.DailyInterestCap);

            if (interest > 0)
            {
                this.State.BankBalance += interest;
                this.SaveService.AddTransaction(
                    Loc.IsTurkish ? "Faiz" : "Interest",
                    Loc.IsTurkish
                        ? $"Günlük mevduat faizi (%{this.Rules.DailyInterestRatePercent:0.#})"
                        : $"Daily savings interest ({this.Rules.DailyInterestRatePercent:0.#}%)",
                    interest);
                summaryNotes.Add(Loc.IsTurkish
                    ? $"VadiBank faiz geliri: +{Loc.FormatGold(interest)}"
                    : $"ValleyBank interest earned: +{Loc.FormatGold(interest)}");
            }
        }

        // 2. Aktif kredi taksit tahsilatı
        for (int i = this.State.ActiveLoans.Count - 1; i >= 0; i--)
        {
            var loan = this.State.ActiveLoans[i];
            string loanName = LocalizeLoanName(loan.PackageId, loan.Name);
            long due = Math.Min(loan.DailyInstallment, loan.RemainingAmount);
            long paid = 0;

            if (Game1.player.Money >= due)
            {
                Game1.player.Money -= (int)due;
                paid = due;
            }
            else
            {
                long walletPart = Game1.player.Money;
                long neededFromBank = due - walletPart;
                if (this.State.BankBalance >= neededFromBank)
                {
                    Game1.player.Money -= (int)walletPart;
                    this.State.BankBalance -= neededFromBank;
                    paid = due;
                }
            }

            if (paid >= due)
            {
                loan.RemainingAmount -= paid;
                loan.DaysLeft = Math.Max(0, loan.DaysLeft - 1);
                this.SaveService.AddTransaction(
                    Loc.IsTurkish ? "Taksit" : "Installment",
                    Loc.IsTurkish ? $"{loanName} günlük taksit" : $"{loanName} daily installment",
                    -paid);

                if (loan.RemainingAmount <= 0)
                {
                    this.State.ActiveLoans.RemoveAt(i);
                    summaryNotes.Add(Loc.IsTurkish
                        ? $"VadiBank: {loanName} borcu bitti!"
                        : $"ValleyBank: {loanName} paid off!");
                }
            }
            else
            {
                loan.MissedDays++;
                long penalty = (long)Math.Ceiling(due * (this.Rules.LatePenaltyPercent / 100.0));
                loan.RemainingAmount += penalty;
                this.SaveService.AddTransaction(
                    Loc.IsTurkish ? "Gecikme" : "Late Fee",
                    Loc.IsTurkish
                        ? $"{loanName} taksit ödenemedi (+{Loc.FormatGold(penalty)} ceza)"
                        : $"{loanName} missed payment (+{Loc.FormatGold(penalty)} fee)",
                    0);
                summaryNotes.Add(Loc.IsTurkish
                    ? $"VadiBank: {loanName} taksiti ödenemedi!"
                    : $"ValleyBank: Missed {loanName} installment!");
            }
        }

        if (!forceSim)
            this.State.LastProcessedTotalDays = currentTotalDays;

        this.SaveService.Save();
        return summaryNotes;
    }
}
