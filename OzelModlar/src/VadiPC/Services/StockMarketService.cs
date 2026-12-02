using StardewValley;
using VadiPC.Config;
using VadiPC.Models;

namespace VadiPC.Services;

public sealed class StockMarketService
{
    private readonly SaveStateService SaveService;
    private readonly HotReloadManager HotReload;

    public StockMarketService(SaveStateService saveService, HotReloadManager hotReload)
    {
        this.SaveService = saveService;
        this.HotReload = hotReload;
    }

    public PcSaveState State => this.SaveService.State;
    public List<StockCompanyConfig> Companies => this.HotReload.Rules.StockCompanies;

    public void EnsureInitialized()
    {
        bool changed = false;
        var rng = new Random((int)(Game1.uniqueIDForThisGame % int.MaxValue) + 42);

        if (string.IsNullOrWhiteSpace(this.State.DailyBorsaNews))
        {
            this.State.DailyBorsaNews = Loc.IsTurkish
                ? "Pelikan Menkul Kıymetler açıldı! Hava, mevsim ve çiftlik hamlelerin fiyatları etkiler."
                : "Pelican Stock Exchange is open! Weather, seasons & your farm actions move the market.";
            changed = true;
        }

        foreach (var comp in this.Companies)
        {
            if (this.State.Stocks.ContainsKey(comp.Symbol))
                continue;

            var hist = new List<int>();
            double price = comp.BasePrice;
            for (int d = 0; d < 12; d++)
            {
                double delta = (rng.NextDouble() * 2.0 - 1.0) * comp.Volatility;
                price = Math.Clamp(price * (1.0 + delta), comp.BasePrice * 0.45, comp.BasePrice * 2.2);
                hist.Add(Math.Max(10, (int)Math.Round(price)));
            }

            int last = hist[^1];
            int prev = hist.Count >= 2 ? hist[^2] : last;

            this.State.Stocks[comp.Symbol] = new StockHoldingState
            {
                Symbol = comp.Symbol,
                CurrentPrice = last,
                PreviousPrice = prev,
                SharesOwned = 0,
                AvgBuyPrice = 0,
                PriceHistory = hist
            };
            changed = true;
        }

        if (changed)
            this.SaveService.Save();
    }

    public StockHoldingState GetOrInitState(StockCompanyConfig comp)
    {
        this.EnsureInitialized();
        return this.State.Stocks[comp.Symbol];
    }

    public long TotalPortfolioValue
    {
        get
        {
            this.EnsureInitialized();
            long total = 0;
            foreach (var st in this.State.Stocks.Values)
                total += (long)st.SharesOwned * st.CurrentPrice;
            return total;
        }
    }

    public long TotalPortfolioCost
    {
        get
        {
            this.EnsureInitialized();
            long cost = 0;
            foreach (var st in this.State.Stocks.Values)
                cost += (long)Math.Round(st.SharesOwned * st.AvgBuyPrice);
            return cost;
        }
    }

    /// <summary>
    /// Yarının hava durumu, festival veya mevsim değişimine göre oyuncuya stratejik yatırım sinyali üretir.
    /// </summary>
    public string GetTomorrowSignal()
    {
        bool tr = Loc.IsTurkish;
        string tomorrowW = (Game1.weatherForTomorrow ?? "sun").ToLowerInvariant();
        if (tomorrowW is "rain" or "storm" or "greenrain")
            return tr ? "Yarın yağmurlu -> WLLY & GUSQ yükselebilir, RBIN yavaşlayabilir!"
                      : "Rain tomorrow -> Watch WLLY & GUSQ rally, RBIN may dip!";

        if (Game1.dayOfMonth == 28 && Game1.currentSeason != "fall")
            return tr ? "Yarın yeni ekim mevsimi! PRRE tohum patlaması bekleniyor!"
                      : "New planting season tomorrow -> PRRE seed rush expected!";

        if (Game1.dayOfMonth == 28 && Game1.currentSeason == "fall")
            return tr ? "Yarın Kış başlıyor! CLNT (Maden) yükselebilir, PRRE gerileyebilir."
                      : "Winter starts tomorrow -> CLNT mining boom, PRRE may cool down.";

        if (Game1.dayOfMonth < 28 && Utility.isFestivalDay(Game1.dayOfMonth + 1, Game1.season))
            return tr ? "Yarın festival günü! GUSQ (Salon & Gıda) prim yapabilir!"
                      : "Festival tomorrow -> GUSQ food & saloon demand rising!";

        var farm = Game1.getFarm();
        if (farm is not null && farm.isThereABuildingUnderConstruction())
            return tr ? "Çiftlikte inşaat sürüyor -> RBIN hisseleri güçlü kalabilir!"
                      : "Farm construction active -> RBIN momentum stays strong!";

        if (Game1.player.daysLeftForToolUpgrade.Value > 0)
            return tr ? "Clint'te alet yükseltmesi aktif -> CLNT pozitif sinyalde!"
                      : "Tool upgrade at Clint -> CLNT shows bullish momentum!";

        return tr ? "Piyasa sakin; hava tahmini ve mevsim dönümlerini takip et."
                  : "Steady outlook; watch weather forecasts & season transitions.";
    }

    public void ProcessNewDay(int currentTotalDays, bool forceSim = false)
    {
        this.EnsureInitialized();
        if (!forceSim && this.State.LastStockUpdateTotalDays >= currentTotalDays)
            return;

        int seed = forceSim
            ? Environment.TickCount
            : (int)(Game1.uniqueIDForThisGame % 100000UL) + currentTotalDays * 7919;
        var rng = new Random(seed);

        bool tr = Loc.IsTurkish;
        var boosts = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        var headlines = new List<string>();

        void AddBoost(string sym, double val)
        {
            boosts[sym] = boosts.TryGetValue(sym, out double cur) ? cur + val : val;
        }

        // 1. GERÇEK HAVA DURUMU ETKİSİ
        if (Game1.isRaining || Game1.isLightning || Game1.isGreenRain)
        {
            AddBoost("WLLY", 0.10);
            AddBoost("GUSQ", 0.07);
            AddBoost("RBIN", -0.04);
            headlines.Add(tr
                ? "Yağmurlu hava: Willy Denizcilik (+WLLY) ve Gus Salon (+GUSQ) yükselişte!"
                : "Rainy weather boosts Willy Fisheries (+WLLY) & Gus Saloon (+GUSQ)!");
        }

        // 2. MEVSİM & FESTİVAL DÖNGÜSÜ (dengeli katalizörler)
        string season = (Game1.currentSeason ?? "spring").ToLowerInvariant();
        if (season != "winter" && Game1.dayOfMonth <= 4)
        {
            AddBoost("PRRE", 0.065);
            headlines.Add(tr
                ? "Yeni mevsim ekim patlaması! Pierre Tarım (+PRRE) liderliği aldı!"
                : "New season planting boom! Pierre Agri-Logistics (+PRRE) rallies!");
        }
        else if (season == "winter")
        {
            AddBoost("PRRE", -0.04);
            AddBoost("CLNT", 0.05);
            headlines.Add(tr
                ? "Kış madencilik sezonu: Clint Madencilik (+CLNT) yükselişte, tarım sakin."
                : "Winter mining season lifts Clint Mining (+CLNT) while crops cool.");
        }

        if (Utility.isFestivalDay(Game1.dayOfMonth, Game1.season))
        {
            AddBoost("GUSQ", 0.075);
            headlines.Add(tr
                ? "Kasabada festival coşkusu! Gus Gıda (+GUSQ) rekor ciro yaptı!"
                : "Festival celebrations drive Gus Food & Saloon (+GUSQ) to record sales!");
        }

        // 3. OYUNCU & HİKÂYE ETKİLERİ
        if (Game1.MasterPlayer.hasCompletedCommunityCenter())
        {
            AddBoost("JOJA", -0.055);
            AddBoost("PRRE", 0.04);
            if (headlines.Count == 0)
                headlines.Add(tr
                    ? "Halkevi sonrası yerel esnaf güçlendi: PRRE yükseliyor, JOJA baskı altında."
                    : "Post-Community Center boom: PRRE climbs while JOJA faces pressure.");
        }

        var farm = Game1.getFarm();
        if (farm is not null && farm.isThereABuildingUnderConstruction())
        {
            AddBoost("RBIN", 0.06);
            headlines.Add(tr
                ? "Çiftlik inşaat siparişi Robin Kereste (+RBIN) hisselerini artırdı!"
                : "Farm construction contract drives Robin Timber (+RBIN) higher!");
        }

        if (Game1.player.daysLeftForToolUpgrade.Value > 0)
        {
            AddBoost("CLNT", 0.055);
            headlines.Add(tr
                ? "Demircide alet yükseltme yoğunluğu Clint Madencilik (+CLNT) hisselerini artırdı!"
                : "Blacksmith upgrade orders lift Clint Mining (+CLNT)!");
        }

        if (this.State.YesterdaySeedSpend >= 3000)
        {
            AddBoost("PRRE", 0.05);
            headlines.Add(tr
                ? "VadiMarket büyük tohum siparişleri Pierre Tarım (+PRRE) kârını artırdı!"
                : "Heavy ValleyMarket seed orders boost Pierre Agri-Logistics (+PRRE)!");
        }
        this.State.YesterdaySeedSpend = 0;

        // Eğer özel bir olay yoksa rastgele 1 mikro-haber ekle
        if (headlines.Count == 0)
        {
            var pick = this.Companies[rng.Next(this.Companies.Count)];
            bool positive = rng.NextDouble() >= 0.45;
            AddBoost(pick.Symbol, positive ? 0.06 : -0.055);
            headlines.Add(tr
                ? (positive
                    ? $"{pick.Name} yeni tedarik anlaşması duyurdu! (+{pick.Symbol})"
                    : $"{pick.Name} çeyrek raporunda hafif gerileme yaşadı. (-{pick.Symbol})")
                : (positive
                    ? $"{pick.Name} announced a new supply deal! (+{pick.Symbol})"
                    : $"{pick.Name} posted softer quarterly numbers. (-{pick.Symbol})"));
        }

        this.State.DailyBorsaNews = headlines[0];

        foreach (var comp in this.Companies)
        {
            var st = this.GetOrInitState(comp);
            st.PreviousPrice = st.CurrentPrice;

            double pullToBase = (comp.BasePrice - st.CurrentPrice) / (double)Math.Max(1, comp.BasePrice) * 0.16;
            double noise = (rng.NextDouble() * 2.0 - 1.0) * (comp.Volatility * 0.72);
            double eventBoost = boosts.TryGetValue(comp.Symbol, out double bVal) ? Math.Clamp(bVal, -0.10, 0.10) : 0.0;

            double nextPrice = st.CurrentPrice * (1.0 + pullToBase + noise + eventBoost);
            int clamped = (int)Math.Clamp(Math.Round(nextPrice), Math.Max(10, comp.BasePrice * 0.40), comp.BasePrice * 2.25);

            st.CurrentPrice = clamped;
            st.PriceHistory.Add(clamped);
            if (st.PriceHistory.Count > 16)
                st.PriceHistory.RemoveAt(0);
        }

        if (!forceSim)
            this.State.LastStockUpdateTotalDays = currentTotalDays;

        this.SaveService.Save();
    }

    public (bool ok, string message) BuyShares(StockCompanyConfig comp, int quantity)
    {
        if (quantity <= 0)
            return (false, Loc.IsTurkish ? "Geçersiz hisse adedi." : "Invalid share quantity.");

        var st = this.GetOrInitState(comp);
        int maxShares = Math.Max(1, this.HotReload.Rules.MaxSharesPerCompany);
        if (st.SharesOwned + quantity > maxShares)
            return (false, Loc.IsTurkish
                ? $"Şirket başı en fazla {maxShares} hisse tutabilirsin (Elde: {st.SharesOwned})."
                : $"Max {maxShares} shares per company (Owned: {st.SharesOwned}).");

        long gross = (long)st.CurrentPrice * quantity;
        double feePct = Math.Max(0, this.HotReload.Rules.StockBrokerageFeePercent);
        long fee = (long)Math.Ceiling(gross * (feePct / 100.0));
        long totalCost = gross + fee;

        if (Game1.player.Money < totalCost)
            return (false, Loc.IsTurkish
                ? $"Yetersiz altın! Gerekli: {Loc.FormatGold(totalCost)} (%{feePct:0.#} komisyon dahil)"
                : $"Insufficient gold! Needed: {Loc.FormatGold(totalCost)} (incl. {feePct:0.#}% fee)");

        Game1.player.Money -= (int)Math.Min(totalCost, int.MaxValue);
        double totalPrevCost = st.SharesOwned * st.AvgBuyPrice;
        st.SharesOwned += quantity;
        st.AvgBuyPrice = (totalPrevCost + totalCost) / st.SharesOwned;

        this.SaveService.AddTransaction(Loc.IsTurkish ? "VadiBorsa" : "ValleyStocks", $"{quantity}x {comp.Symbol} (@{Loc.FormatGold(st.CurrentPrice)})", -totalCost);
        this.SaveService.Save();
        return (true, Loc.IsTurkish
            ? $"{quantity} adet {comp.Symbol} alındı ({Loc.FormatGold(totalCost)}, komisyon: {Loc.FormatGold(fee)})."
            : $"Bought {quantity}x {comp.Symbol} ({Loc.FormatGold(totalCost)}, fee: {Loc.FormatGold(fee)}).");
    }

    public (bool ok, string message) SellShares(StockCompanyConfig comp, int quantity)
    {
        var st = this.GetOrInitState(comp);
        if (st.SharesOwned <= 0)
            return (false, Loc.IsTurkish ? $"Elinizde {comp.Symbol} hissesi yok." : $"You own no {comp.Symbol} shares.");

        int sellQty = Math.Min(quantity, st.SharesOwned);
        long gross = (long)st.CurrentPrice * sellQty;
        double feePct = Math.Max(0, this.HotReload.Rules.StockBrokerageFeePercent);
        long fee = (long)Math.Ceiling(gross * (feePct / 100.0));
        long netRevenue = Math.Max(0, gross - fee);
        long profit = netRevenue - (long)Math.Round(st.AvgBuyPrice * sellQty);

        st.SharesOwned -= sellQty;
        if (st.SharesOwned == 0)
            st.AvgBuyPrice = 0;

        Game1.player.Money = (int)Math.Min((long)Game1.player.Money + netRevenue, 999_999_999L);

        string pnlText = profit >= 0 ? $"+{Loc.FormatGold(profit)}" : $"-{Loc.FormatGold(Math.Abs(profit))}";
        this.SaveService.AddTransaction(Loc.IsTurkish ? "VadiBorsa" : "ValleyStocks", $"{sellQty}x {comp.Symbol} ({pnlText})", netRevenue);
        this.SaveService.Save();
        return (true, Loc.IsTurkish
            ? $"{sellQty}x {comp.Symbol} satıldı: {Loc.FormatGold(netRevenue)} ({pnlText})"
            : $"Sold {sellQty}x {comp.Symbol}: {Loc.FormatGold(netRevenue)} ({pnlText})");
    }
}
