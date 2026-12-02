using StardewModdingAPI;
using StardewValley;
using VadiPC.Models;

namespace VadiPC.Services;

public sealed class SaveStateService
{
    private const string SaveKey = "Local.VadiPC.State";
    private readonly IModHelper Helper;
    private readonly IMonitor Monitor;

    public PcSaveState State { get; private set; } = new();

    public SaveStateService(IModHelper helper, IMonitor monitor)
    {
        this.Helper = helper;
        this.Monitor = monitor;
    }

    public void Load()
    {
        if (!Context.IsWorldReady)
            return;

        try
        {
            var loaded = this.Helper.Data.ReadSaveData<PcSaveState>(SaveKey);
            this.State = loaded ?? new PcSaveState
            {
                LastProcessedTotalDays = Game1.Date.TotalDays
            };
        }
        catch (Exception ex)
        {
            this.Monitor.Log($"VadiPC save verisi okunamadı, temiz durum başlatılıyor: {ex.Message}", LogLevel.Warn);
            this.State = new PcSaveState { LastProcessedTotalDays = Game1.Date.TotalDays };
        }
    }

    public void Save()
    {
        if (!Context.IsWorldReady)
            return;

        try
        {
            if (this.State.Transactions.Count > 60)
                this.State.Transactions.RemoveRange(60, this.State.Transactions.Count - 60);

            this.Helper.Data.WriteSaveData(SaveKey, this.State);
        }
        catch (Exception ex)
        {
            this.Monitor.Log($"VadiPC save verisi yazılamadı: {ex.Message}", LogLevel.Error);
        }
    }

    public static string GetTurkishDateLabel() => Loc.DateLabel();

    public static string FormatGold(long amount) => Loc.FormatGold(amount);

    public void AddTransaction(string category, string description, long delta)
    {
        this.State.Transactions.Insert(0, new BankTransaction
        {
            DateLabel = GetTurkishDateLabel(),
            Category = category,
            Description = description,
            AmountDelta = delta,
            BalanceAfter = this.State.BankBalance
        });

        if (this.State.Transactions.Count > 60)
            this.State.Transactions.RemoveRange(60, this.State.Transactions.Count - 60);
    }
}
