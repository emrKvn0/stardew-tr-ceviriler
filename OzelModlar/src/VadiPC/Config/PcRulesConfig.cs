namespace VadiPC.Config;

public sealed class LoanPackageConfig
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public long Principal { get; set; }
    public double TotalInterestPercent { get; set; } = 15.0;
    public int Days { get; set; } = 10;
    public long MinTotalEarningsRequired { get; set; } = 0;
}

public sealed class CriticalSupplyRule
{
    public string QualifiedItemId { get; set; } = "";
    public string Label { get; set; } = "";
    public string MachineContext { get; set; } = "";
    public int MinThreshold { get; set; } = 25;
    public int TargetStock { get; set; } = 75;
    public int DynamicAnimalDays { get; set; } = 0;
    public string SourceHint { get; set; } = "";
}

public sealed class StockCompanyConfig
{
    public string Symbol { get; set; } = "";
    public string Name { get; set; } = "";
    public string Sector { get; set; } = "";
    public int BasePrice { get; set; } = 100;
    public double Volatility { get; set; } = 0.12;
}

public sealed class PcRulesConfig
{
    public int NextDayShippingFeePercent { get; set; } = 10;
    public int InstantCourierFeePercent { get; set; } = 25;
    public bool EnableInstantCourier { get; set; } = true;

    // VadiMarket Indirim & Sadakat Mekanikleri (Hot-Reload)
    public int FriendDiscountHearts { get; set; } = 6;
    public int FriendDiscountPercent { get; set; } = 10;
    public int BestFriendHearts { get; set; } = 10;
    public int BestFriendDiscountPercent { get; set; } = 15;
    public int FlashDealCount { get; set; } = 4;
    public int FlashDealMinPercent { get; set; } = 20;
    public int FlashDealMaxPercent { get; set; } = 35;
    public int BulkTier1Qty { get; set; } = 25;
    public int BulkTier1Percent { get; set; } = 5;
    public int BulkTier2Qty { get; set; } = 100;
    public int BulkTier2Percent { get; set; } = 12;
    public long VadiPlusThresholdGold { get; set; } = 50000;
    public int VadiPlusInstantCourierPercent { get; set; } = 15;

    // Anti-hile / Gerçekçi Denge Ayarları (Hot-Reload destekli)
    public bool EnforceProgressionLocks { get; set; } = true;
    public bool AllowFurnitureInMarket { get; set; } = false;
    public bool AllowClothingAndHats { get; set; } = false;
    public List<string> BlockedShopKeywords { get; set; } = new()
    {
        "Catalogue", "Catalog", "Festival", "Prize", "Recovery", "Bookseller",
        "Movie", "PetAdoption", "Raccoon", "HatMouse", "Box", "Casino",
        "QiGem", "Trash", "Resort", "Traveler"
    };

    // Dengeli Ekonomi: Günlük %0.35 faiz (~mevsimlik %10.3), günlük max 5.000g tavan
    public double DailyInterestRatePercent { get; set; } = 0.35;
    public long DailyInterestCap { get; set; } = 5000;
    public double LatePenaltyPercent { get; set; } = 5.0;
    public int MaxActiveLoans { get; set; } = 2;

    // Dengeli Borsa: %2 alım/satım komisyonu + şirket başı max 500 hisse (sömürü önleyici)
    public double StockBrokerageFeePercent { get; set; } = 2.0;
    public int MaxSharesPerCompany { get; set; } = 500;

    public List<LoanPackageConfig> LoanPackages { get; set; } = new()
    {
        new LoanPackageConfig { Id = "small", Name = "Starter Farm Loan", Principal = 5000, TotalInterestPercent = 15.0, Days = 10, MinTotalEarningsRequired = 0 },
        new LoanPackageConfig { Id = "medium", Name = "Expansion & Barn Loan", Principal = 25000, TotalInterestPercent = 15.0, Days = 10, MinTotalEarningsRequired = 50000 },
        new LoanPackageConfig { Id = "large", Name = "Grand Estate Loan", Principal = 100000, TotalInterestPercent = 15.0, Days = 10, MinTotalEarningsRequired = 250000 }
    };

    // Critical Machine & Farm Supply Tracking Rules (Hot-Reload customizable)
    public List<CriticalSupplyRule> CriticalSupplies { get; set; } = new()
    {
        new CriticalSupplyRule { QualifiedItemId = "(O)382", Label = "Coal", MachineContext = "Furnace & Preserves Jar", MinThreshold = 30, TargetStock = 80, SourceHint = "Buy from Clint or Charcoal Kiln" },
        new CriticalSupplyRule { QualifiedItemId = "(O)388", Label = "Wood", MachineContext = "Kegs, Jars & Construction", MinThreshold = 150, TargetStock = 350, SourceHint = "Buy from Robin or chop trees" },
        new CriticalSupplyRule { QualifiedItemId = "(O)390", Label = "Stone", MachineContext = "Jars, Furnaces & Buildings", MinThreshold = 100, TargetStock = 250, SourceHint = "Buy from Robin or mine rocks" },
        new CriticalSupplyRule { QualifiedItemId = "(O)178", Label = "Hay", MachineContext = "Barn & Coop (Incl. Silo)", MinThreshold = 40, TargetStock = 120, DynamicAnimalDays = 7, SourceHint = "Buy from Marnie or scythe grass" },
        new CriticalSupplyRule { QualifiedItemId = "(O)378", Label = "Copper Ore", MachineContext = "Furnace / Bar Smelting", MinThreshold = 25, TargetStock = 75, SourceHint = "Clint or Mines (Floors 1-39)" },
        new CriticalSupplyRule { QualifiedItemId = "(O)380", Label = "Iron Ore", MachineContext = "Furnace / Kegs & Sprinklers", MinThreshold = 25, TargetStock = 75, SourceHint = "Clint or Mines (Floors 40-79)" },
        new CriticalSupplyRule { QualifiedItemId = "(O)384", Label = "Gold Ore", MachineContext = "Furnace / Quality Sprinklers", MinThreshold = 20, TargetStock = 60, SourceHint = "Clint or Mines (Floors 80+)" },
        new CriticalSupplyRule { QualifiedItemId = "(O)685", Label = "Bait", MachineContext = "Crab Pots & Fishing Rod", MinThreshold = 30, TargetStock = 100, SourceHint = "Buy from Willy or Worm Bin" },
        new CriticalSupplyRule { QualifiedItemId = "(O)725", Label = "Oak Resin", MachineContext = "Keg Crafting (Critical)", MinThreshold = 10, TargetStock = 30, SourceHint = "Place Tappers on Oak trees" },
        new CriticalSupplyRule { QualifiedItemId = "(O)709", Label = "Hardwood", MachineContext = "Cheese Press, Oil Maker & Builds", MinThreshold = 30, TargetStock = 80, SourceHint = "Secret Woods stumps or Mahogany" },
        new CriticalSupplyRule { QualifiedItemId = "(O)787", Label = "Battery Pack", MachineContext = "Iridium Sprinkler & Crystalarium", MinThreshold = 5, TargetStock = 20, SourceHint = "Lightning Rod in storms or Solar Panel" }
    };

    // Valley Stock Exchange Companies (Hot-Reload customizable)
    public List<StockCompanyConfig> StockCompanies { get; set; } = new()
    {
        new StockCompanyConfig { Symbol = "PRRE", Name = "Pierre Agri & Logistics", Sector = "Farming", BasePrice = 120, Volatility = 0.11 },
        new StockCompanyConfig { Symbol = "RBIN", Name = "Robin Timber & Build", Sector = "Timber", BasePrice = 165, Volatility = 0.10 },
        new StockCompanyConfig { Symbol = "CLNT", Name = "Clint Mining Corp.", Sector = "Mining", BasePrice = 210, Volatility = 0.15 },
        new StockCompanyConfig { Symbol = "WLLY", Name = "Willy Maritime", Sector = "Fishing", BasePrice = 95, Volatility = 0.14 },
        new StockCompanyConfig { Symbol = "GUSQ", Name = "Gus Food & Saloon", Sector = "Food", BasePrice = 140, Volatility = 0.09 },
        new StockCompanyConfig { Symbol = "JOJA", Name = "Joja Holdings", Sector = "Retail", BasePrice = 260, Volatility = 0.18 }
    };
}
