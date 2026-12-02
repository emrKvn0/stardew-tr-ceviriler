using StardewValley;
using StardewValley.GameData.Crops;
using StardewValley.GameData.Objects;
using SObject = StardewValley.Object;

namespace VadiPC.Services;

public sealed class CropProfitEntry
{
    public string SeedQualifiedId { get; set; } = "";
    public string SeedName { get; set; } = "";
    public string HarvestQualifiedId { get; set; } = "";
    public string HarvestName { get; set; } = "";
    public List<string> Seasons { get; set; } = new();
    public int SeedCost { get; set; }
    public int GrowDays { get; set; }
    public int RegrowDays { get; set; }
    public int HarvestPrice { get; set; }
    public double AvgHarvestQty { get; set; } = 1.0;
    public double RawGoldPerDay { get; set; }
    public int KegPrice { get; set; }
    public int JarPrice { get; set; }
    public double KegGoldPerDay { get; set; }
    public bool IsModded { get; set; }
}

public sealed class CropProfitService
{
    private readonly ShopScannerService MarketService;
    public List<CropProfitEntry> AllCrops { get; private set; } = new();

    public CropProfitService(ShopScannerService marketService)
    {
        this.MarketService = marketService;
    }

    public void RefreshCrops()
    {
        if (!StardewModdingAPI.Context.IsWorldReady)
            return;

        if (this.MarketService.CachedListings.Count == 0)
            this.MarketService.RefreshCatalog();

        var shopPriceMap = this.MarketService.CachedListings
            .ToDictionary(x => x.QualifiedItemId, x => x.BasePrice, StringComparer.OrdinalIgnoreCase);

        Dictionary<string, CropData>? crops;
        Dictionary<string, ObjectData>? objects;
        try
        {
            crops = DataLoader.Crops(Game1.content);
            objects = DataLoader.Objects(Game1.content);
        }
        catch
        {
            this.AllCrops = new();
            return;
        }

        var list = new List<CropProfitEntry>();
        foreach (var (seedRawId, crop) in crops)
        {
            if (crop is null || string.IsNullOrWhiteSpace(crop.HarvestItemId) || crop.DaysInPhase is null || crop.DaysInPhase.Count == 0)
                continue;

            int growDays = crop.DaysInPhase.Sum();
            if (growDays <= 0)
                continue;

            string seedQid = seedRawId.StartsWith("(") ? seedRawId : $"(O){seedRawId}";
            string harvestQid = crop.HarvestItemId.StartsWith("(") ? crop.HarvestItemId : $"(O){crop.HarvestItemId}";
            string harvestRaw = harvestQid.StartsWith("(O)") ? harvestQid[3..] : harvestQid;

            var seedData = ItemRegistry.GetData(seedQid);
            var harvestData = ItemRegistry.GetData(harvestQid);
            if (seedData is null || harvestData is null)
                continue;

            int harvestPrice = 0;
            int harvestCategory = 0;
            if (objects.TryGetValue(harvestRaw, out var hObj))
            {
                harvestPrice = hObj.Price;
                harvestCategory = hObj.Category;
            }
            if (harvestPrice <= 0)
                continue;

            int seedCost = shopPriceMap.TryGetValue(seedQid, out int sp)
                ? sp
                : (objects.TryGetValue(seedRawId, out var sObj) && sObj.Price > 0 ? sObj.Price * 2 : 50);

            int regrow = crop.RegrowDays;
            double avgQty = Math.Max(1.0, (crop.HarvestMinStack + Math.Max(crop.HarvestMinStack, crop.HarvestMaxStack)) / 2.0);
            if (crop.ExtraHarvestChance > 0)
                avgQty += crop.ExtraHarvestChance;

            // 28 günlük tek mevsimde kaç hasat alınır ve günlük net kâr nedir?
            double rawGpd;
            double kegGpd;

            // Fıçı (Meyve -> 3x Şarap, Sebze -> 2.25x Meyve Suyu) ve Kavanoz (2x + 50)
            bool isFruit = harvestCategory == SObject.FruitsCategory;
            int kegPrice = isFruit ? harvestPrice * 3 : (int)Math.Round(harvestPrice * 2.25);
            int jarPrice = harvestPrice * 2 + 50;

            if (regrow > 0)
            {
                int harvestsInSeason = 1 + Math.Max(0, (27 - growDays) / regrow);
                int activeDays = Math.Max(1, growDays + (harvestsInSeason - 1) * regrow);
                double rawNet = harvestsInSeason * avgQty * harvestPrice - seedCost;
                double kegNet = harvestsInSeason * avgQty * kegPrice - seedCost;
                rawGpd = rawNet / activeDays;
                kegGpd = kegNet / activeDays;
            }
            else
            {
                double rawNet = avgQty * harvestPrice - seedCost;
                double kegNet = avgQty * kegPrice - seedCost;
                rawGpd = rawNet / growDays;
                kegGpd = kegNet / growDays;
            }

            var seasons = crop.Seasons?.Select(s => s.ToString().ToLowerInvariant()).ToList() ?? new();
            bool isModded = seedRawId.Contains('_') || seedRawId.Contains('.') || harvestRaw.Contains('_') || harvestRaw.Contains('.');

            list.Add(new CropProfitEntry
            {
                SeedQualifiedId = seedQid,
                SeedName = seedData.DisplayName ?? seedRawId,
                HarvestQualifiedId = harvestQid,
                HarvestName = harvestData.DisplayName ?? harvestRaw,
                Seasons = seasons,
                SeedCost = seedCost,
                GrowDays = growDays,
                RegrowDays = regrow,
                HarvestPrice = harvestPrice,
                AvgHarvestQty = avgQty,
                RawGoldPerDay = Math.Round(rawGpd, 1),
                KegPrice = kegPrice,
                JarPrice = jarPrice,
                KegGoldPerDay = Math.Round(kegGpd, 1),
                IsModded = isModded
            });
        }

        this.AllCrops = list
            .OrderByDescending(c => c.RawGoldPerDay)
            .ToList();
    }
}
