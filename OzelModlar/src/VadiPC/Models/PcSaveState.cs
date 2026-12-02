namespace VadiPC.Models;

public sealed class PcSaveState
{
    public long BankBalance { get; set; }
    public int LastProcessedTotalDays { get; set; } = -1;
    public List<ActiveLoan> ActiveLoans { get; set; } = new();
    public List<BankTransaction> Transactions { get; set; } = new();
    public List<PendingCargoItem> PendingCargo { get; set; } = new();
    public List<ClaimableCargoItem> ClaimableCargo { get; set; } = new();

    // VadiMarket sadakat & günlük flaş fırsatlar
    public long TotalMarketSpent { get; set; }
    public long YesterdaySeedSpend { get; set; }
    public int LastFlashDealTotalDays { get; set; } = -1;
    public Dictionary<string, int> DailyFlashDeals { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    // VadiBorsa durumu
    public int LastStockUpdateTotalDays { get; set; } = -1;
    public string DailyBorsaNews { get; set; } = "";
    public Dictionary<string, StockHoldingState> Stocks { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    // VadiMail
    public bool WelcomeMailSent { get; set; }
    public int LastDailyMailTotalDays { get; set; } = -1;
    public List<VadiEmail> Emails { get; set; } = new();

    // VadiNot
    public List<TodoNoteItem> Notes { get; set; } = new();

    // VadiArcade rekorları
    public int SnakeHighScore { get; set; }
    public int MinesweeperWins { get; set; }
}

public sealed class VadiEmail
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..8];
    public string Sender { get; set; } = "";
    public string Category { get; set; } = "Sistem";
    public string Subject { get; set; } = "";
    public string Body { get; set; } = "";
    public string DateLabel { get; set; } = "";
    public bool IsRead { get; set; }
}

public sealed class TodoNoteItem
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..8];
    public string Text { get; set; } = "";
    public bool IsDone { get; set; }
    public string CreatedDate { get; set; } = "";
}

public sealed class StockHoldingState
{
    public string Symbol { get; set; } = "";
    public int CurrentPrice { get; set; }
    public int PreviousPrice { get; set; }
    public int SharesOwned { get; set; }
    public double AvgBuyPrice { get; set; }
    public List<int> PriceHistory { get; set; } = new();
}

public sealed class ActiveLoan
{
    public string LoanId { get; set; } = Guid.NewGuid().ToString("N")[..8];
    public string PackageId { get; set; } = "";
    public string Name { get; set; } = "";
    public long Principal { get; set; }
    public long TotalOwedInitial { get; set; }
    public long RemainingAmount { get; set; }
    public long DailyInstallment { get; set; }
    public int DaysLeft { get; set; }
    public int MissedDays { get; set; }
}

public sealed class BankTransaction
{
    public string DateLabel { get; set; } = "";
    public string Category { get; set; } = "";
    public string Description { get; set; } = "";
    public long AmountDelta { get; set; }
    public long BalanceAfter { get; set; }
}

public sealed class PendingCargoItem
{
    public string QualifiedItemId { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public int Quantity { get; set; }
    public int DeliveryTotalDays { get; set; }
}

public sealed class ClaimableCargoItem
{
    public string QualifiedItemId { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public int Quantity { get; set; }
}
