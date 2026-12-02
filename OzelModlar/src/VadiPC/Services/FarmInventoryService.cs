using StardewValley;
using StardewValley.Buildings;
using StardewValley.GameData.Machines;
using StardewValley.Locations;
using StardewValley.Objects;
using StardewValley.TerrainFeatures;
using VadiPC.Config;
using SObject = StardewValley.Object;

namespace VadiPC.Services;

public enum SupplyUrgency
{
    Critical = 0, // < %50 eşik
    Low = 1,      // < eşik
    Healthy = 2   // >= eşik
}

public sealed class CriticalSupplyStatus
{
    public string QualifiedItemId { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public string MachineContext { get; set; } = "";
    public int CurrentCount { get; set; }
    public int MinThreshold { get; set; }
    public int TargetStock { get; set; }
    public int MissingToTarget => Math.Max(0, this.TargetStock - this.CurrentCount);
    public SupplyUrgency Urgency { get; set; }
    public bool CanBuyInMarket { get; set; }
    public int MarketUnitPrice { get; set; }
    public string MarketSource { get; set; } = "";
    public string SourceHint { get; set; } = "";
}

public sealed class MachineGroupStatus
{
    public string MachineName { get; set; } = "";
    public string SampleQualifiedId { get; set; } = "";
    public int ReadyCount { get; set; }
    public int WorkingCount { get; set; }
    public int IdleCount { get; set; }
    public int Total => this.ReadyCount + this.WorkingCount + this.IdleCount;
}

public sealed class StoredItemEntry
{
    public string QualifiedItemId { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public int TotalCount { get; set; }
    public List<string> Locations { get; set; } = new();
}

public sealed class FarmOverviewStats
{
    public int ReadyCrops { get; set; }
    public int ReadyFruitTrees { get; set; }
    public int TotalAnimals { get; set; }
    public int UnpettedAnimals { get; set; }
    public int SiloHay { get; set; }
    public int SiloCapacity { get; set; }
    public int TotalMachinesReady { get; set; }
    public int TotalMachinesIdle { get; set; }
}

public sealed class FarmInventoryService
{
    private readonly HotReloadManager HotReload;
    private readonly ShopScannerService MarketService;

    public List<CriticalSupplyStatus> SupplyStatuses { get; private set; } = new();
    public List<MachineGroupStatus> MachineGroups { get; private set; } = new();
    public List<StoredItemEntry> AllStoredItems { get; private set; } = new();
    public FarmOverviewStats Stats { get; private set; } = new();

    public int AlertCount => this.SupplyStatuses.Count(s => s.Urgency != SupplyUrgency.Healthy);

    public FarmInventoryService(HotReloadManager hotReload, ShopScannerService marketService)
    {
        this.HotReload = hotReload;
        this.MarketService = marketService;
    }

    public void RefreshAll()
    {
        if (!StardewModdingAPI.Context.IsWorldReady)
            return;

        if (this.MarketService.CachedListings.Count == 0)
            this.MarketService.RefreshCatalog();

        var itemTotals = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var itemLocations = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        var itemNames = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        void RecordItems(IEnumerable<Item?> items, string locLabel)
        {
            var localSum = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (var item in items)
            {
                if (item is null || string.IsNullOrEmpty(item.QualifiedItemId))
                    continue;
                string qid = item.QualifiedItemId;
                localSum[qid] = localSum.TryGetValue(qid, out int c) ? c + item.Stack : item.Stack;
                if (!itemNames.ContainsKey(qid))
                    itemNames[qid] = item.DisplayName ?? item.Name ?? qid;
            }

            foreach (var (qid, qty) in localSum)
            {
                itemTotals[qid] = itemTotals.TryGetValue(qid, out int t) ? t + qty : qty;
                if (!itemLocations.TryGetValue(qid, out var list))
                {
                    list = new List<string>();
                    itemLocations[qid] = list;
                }
                list.Add($"{locLabel}: {qty}");
            }
        }

        // 1. Oyuncu envanteri
        if (Game1.player?.Items is not null)
            RecordItems(Game1.player.Items, Loc.IsTurkish ? "Envanter" : "Inventory");

        // 2. Makineler, Sandıklar, Ekinler, Meyve Ağaçları, Hayvanlar
        var stats = new FarmOverviewStats();
        var machineMap = new Dictionary<string, MachineGroupStatus>(StringComparer.OrdinalIgnoreCase);
        Dictionary<string, MachineData>? machineData = null;
        try { machineData = DataLoader.Machines(Game1.content); } catch { }

        Utility.ForEachLocation(location =>
        {
            string locName = FriendlyLocationName(location);

            // Hayvanlar
            foreach (var animal in location.animals.Values)
            {
                stats.TotalAnimals++;
                if (!animal.wasPet.Value && !animal.wasAutoPet.Value)
                    stats.UnpettedAnimals++;
            }

            // Ekinler & Meyve Ağaçları
            foreach (var tf in location.terrainFeatures.Values)
            {
                if (tf is HoeDirt dirt && dirt.crop is not null && !dirt.crop.dead.Value && dirt.readyForHarvest())
                    stats.ReadyCrops++;
                else if (tf is FruitTree ft && ft.fruit.Count > 0)
                    stats.ReadyFruitTrees++;
            }

            // Objeler: Sandıklar ve Makineler
            foreach (var (tile, obj) in location.Objects.Pairs)
            {
                if (obj is Chest chest && chest.playerChest.Value)
                {
                    RecordItems(chest.Items, $"{locName} @({(int)tile.X},{(int)tile.Y})");
                    continue;
                }

                if (obj is SObject sobj && sobj.bigCraftable.Value)
                {
                    // Kırılabilir maden fıçıları/sandıkları (BreakableContainer), tabelalar, korkuluklar hariç
                    if (sobj is BreakableContainer || sobj is Sign || sobj is Fence ||
                        sobj.Name.Contains("Scarecrow", StringComparison.OrdinalIgnoreCase) ||
                        sobj.Name.Contains("Barrel", StringComparison.OrdinalIgnoreCase))
                        continue;

                    // Yalnızca oyuncunun erişebildiği kendi çiftlik/bina alanları veya oyuncunun bizzat yerleştirdiği makineler!
                    bool isPlayerArea = IsPlayerFarmArea(location);
                    long myId = Game1.player?.UniqueMultiplayerID ?? 0;
                    bool isPlayerPlaced = myId != 0 && sobj.owner.Value == myId;
                    if (!isPlayerArea && !isPlayerPlaced)
                        continue;

                    bool isMachine = (machineData is not null && machineData.ContainsKey(sobj.QualifiedItemId))
                        || sobj.heldObject.Value is not null
                        || sobj.MinutesUntilReady > 0;

                    if (!isMachine)
                        continue;

                    string mName = sobj.DisplayName ?? sobj.Name ?? sobj.QualifiedItemId;
                    if (!machineMap.TryGetValue(mName, out var grp))
                    {
                        grp = new MachineGroupStatus
                        {
                            MachineName = mName,
                            SampleQualifiedId = sobj.QualifiedItemId
                        };
                        machineMap[mName] = grp;
                    }

                    if (sobj.readyForHarvest.Value)
                    {
                        grp.ReadyCount++;
                        stats.TotalMachinesReady++;
                    }
                    else if (sobj.heldObject.Value is not null || sobj.MinutesUntilReady > 0)
                    {
                        grp.WorkingCount++;
                    }
                    else
                    {
                        grp.IdleCount++;
                        stats.TotalMachinesIdle++;
                    }
                }
            }

            return true;
        });

        // Silo Samanı ekle
        var farm = Game1.getFarm();
        if (farm is not null)
        {
            stats.SiloHay = farm.piecesOfHay.Value;
            stats.SiloCapacity = farm.GetHayCapacity();
            if (stats.SiloHay > 0)
            {
                string hayId = "(O)178";
                itemTotals[hayId] = itemTotals.TryGetValue(hayId, out int h) ? h + stats.SiloHay : stats.SiloHay;
                if (!itemLocations.TryGetValue(hayId, out var list))
                {
                    list = new List<string>();
                    itemLocations[hayId] = list;
                }
                list.Insert(0, $"Silo: {stats.SiloHay}");
                if (!itemNames.ContainsKey(hayId))
                    itemNames[hayId] = ItemRegistry.GetDataOrErrorItem(hayId).DisplayName;
            }
        }

        this.Stats = stats;
        this.MachineGroups = machineMap.Values
            .OrderByDescending(m => m.ReadyCount)
            .ThenByDescending(m => m.IdleCount)
            .ThenBy(m => m.MachineName)
            .ToList();

        // 3. Kritik Tedarik & Makine Malzemeleri Değerlendirmesi
        var marketById = this.MarketService.CachedListings.ToDictionary(x => x.QualifiedItemId, StringComparer.OrdinalIgnoreCase);
        var supplies = new List<CriticalSupplyStatus>();

        foreach (var rule in this.HotReload.Rules.CriticalSupplies)
        {
            if (string.IsNullOrWhiteSpace(rule.QualifiedItemId))
                continue;

            int current = itemTotals.TryGetValue(rule.QualifiedItemId, out int cur) ? cur : 0;
            int minThr = rule.MinThreshold;
            int target = Math.Max(rule.TargetStock, minThr);

            // Hayvan sayısına göre dinamik Saman eşiği
            if (rule.DynamicAnimalDays > 0 && stats.TotalAnimals > 0)
            {
                minThr = Math.Max(minThr, stats.TotalAnimals * rule.DynamicAnimalDays);
                target = Math.Max(target, minThr * 2);
            }

            SupplyUrgency urgency = current < minThr * 0.5
                ? SupplyUrgency.Critical
                : (current < minThr ? SupplyUrgency.Low : SupplyUrgency.Healthy);

            string displayName = rule.Label;
            try
            {
                var pdata = ItemRegistry.GetData(rule.QualifiedItemId);
                if (pdata is not null && !string.IsNullOrWhiteSpace(pdata.DisplayName))
                    displayName = pdata.DisplayName;
            }
            catch { }

            bool inMarket = marketById.TryGetValue(rule.QualifiedItemId, out var listing);
            var (locCtx, locHint) = LocalizeSupplyMeta(rule.QualifiedItemId, rule.MachineContext, rule.SourceHint);

            supplies.Add(new CriticalSupplyStatus
            {
                QualifiedItemId = rule.QualifiedItemId,
                DisplayName = displayName,
                MachineContext = locCtx,
                CurrentCount = current,
                MinThreshold = minThr,
                TargetStock = target,
                Urgency = urgency,
                CanBuyInMarket = inMarket,
                MarketUnitPrice = listing?.BasePrice ?? 0,
                MarketSource = listing?.ShopSource ?? "",
                SourceHint = locHint
            });
        }

        this.SupplyStatuses = supplies
            .OrderBy(s => (int)s.Urgency)
            .ThenBy(s => s.CurrentCount / (double)Math.Max(1, s.MinThreshold))
            .ToList();

        // 4. Global Sandık + Envanter Arama Listesi
        this.AllStoredItems = itemTotals
            .Select(kv => new StoredItemEntry
            {
                QualifiedItemId = kv.Key,
                DisplayName = itemNames.TryGetValue(kv.Key, out var n) ? n : kv.Key,
                TotalCount = kv.Value,
                Locations = itemLocations.TryGetValue(kv.Key, out var locs) ? locs : new()
            })
            .OrderByDescending(x => x.TotalCount)
            .ThenBy(x => x.DisplayName, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    private static bool IsPlayerFarmArea(GameLocation loc)
    {
        if (loc is Farm || loc is FarmHouse || loc.IsFarm)
            return true;
        if (loc is Cellar)
            return Game1.player.HouseUpgradeLevel >= 3;
        if (loc.Name.Equals("Greenhouse", StringComparison.OrdinalIgnoreCase))
            return Game1.MasterPlayer.hasOrWillReceiveMail("ccPantry") || Game1.MasterPlayer.hasOrWillReceiveMail("jojaPantry");
        if (loc.Name.Contains("FarmCave", StringComparison.OrdinalIgnoreCase))
            return true;
        if (loc.isStructure.Value)
            return true;
        if (loc.Name.Equals("IslandWest", StringComparison.OrdinalIgnoreCase) ||
            loc.Name.Equals("IslandFarmHouse", StringComparison.OrdinalIgnoreCase))
            return Game1.MasterPlayer.hasOrWillReceiveMail("willyBoatFixed");

        // Popüler büyük modların oyuncu çiftlik alanları (SVE, Frontier Farm, Ridgeside Village vb. — Vanilla'da zararsızdır)
        if (loc.Name.Contains("FrontierFarm", StringComparison.OrdinalIgnoreCase) ||
            loc.Name.Contains("GrandpasShed", StringComparison.OrdinalIgnoreCase) ||
            loc.Name.Contains("SummitFarm", StringComparison.OrdinalIgnoreCase) ||
            loc.Name.Contains("GrampletonFields", StringComparison.OrdinalIgnoreCase) ||
            loc.Name.Contains("AuroraVineyard", StringComparison.OrdinalIgnoreCase))
            return true;

        return false;
    }

    private static (string Context, string Hint) LocalizeSupplyMeta(string qid, string fallbackCtx, string fallbackHint)
    {
        if (!Loc.IsTurkish)
        {
            return qid switch
            {
                "(O)382" => ("Furnace & Preserves Jar", "Buy from Clint or Charcoal Kiln"),
                "(O)388" => ("Kegs, Jars & Construction", "Buy from Robin or chop trees"),
                "(O)390" => ("Jars, Furnaces & Buildings", "Buy from Robin or mine rocks"),
                "(O)178" => ("Barn & Coop (Incl. Silo)", "Buy from Marnie or scythe grass"),
                "(O)378" => ("Furnace / Bar Smelting", "Clint or Mines (Floors 1-39)"),
                "(O)380" => ("Furnace / Kegs & Sprinklers", "Clint or Mines (Floors 40-79)"),
                "(O)384" => ("Furnace / Quality Sprinklers", "Clint or Mines (Floors 80+)"),
                "(O)685" => ("Crab Pots & Fishing Rod", "Buy from Willy or Worm Bin"),
                "(O)725" => ("Keg Crafting (Critical)", "Place Tappers on Oak trees"),
                "(O)709" => ("Cheese Press, Oil Maker & Builds", "Secret Woods stumps or Mahogany"),
                "(O)787" => ("Iridium Sprinkler & Crystalarium", "Lightning Rod in storms or Solar Panel"),
                _ => (fallbackCtx, fallbackHint)
            };
        }

        return qid switch
        {
            "(O)382" => ("Fırın & Kavanoz Üretimi", "Clint'ten alınır veya Kömür Fırını"),
            "(O)388" => ("Fıçı, Kavanoz & İnşaat", "Robin'den alınır veya ağaç kesimi"),
            "(O)390" => ("Kavanoz, Fırın & Yapı", "Robin'den alınır veya maden"),
            "(O)178" => ("Ahır & Kümes (Silo Dahil)", "Marnie'den alınır veya çim biçme"),
            "(O)378" => ("Fırın / Külçe Eritme", "Clint veya Maden (Kat 1-39)"),
            "(O)380" => ("Fırın / Fıçı & Fıskiye", "Clint veya Maden (Kat 40-79)"),
            "(O)384" => ("Fırın / Kaliteli Fıskiye", "Clint veya Maden (Kat 80+)"),
            "(O)685" => ("Yengeç Çömleği & Olta", "Willy'den alınır veya Solucan Kutusu"),
            "(O)725" => ("Fıçı Üretimi (Kritik)", "Meşe ağaçlarına Akıtıcı tak"),
            "(O)709" => ("Peynir Presi, Yağ Makinesi & Yapı", "Gizli Orman kütükleri veya Maun ağacı"),
            "(O)787" => ("İridyum Fıskiye & Kristalaryum", "Fırtınada Paratoner veya Güneş Paneli"),
            _ => (fallbackCtx, fallbackHint)
        };
    }

    private static string FriendlyLocationName(GameLocation loc)
    {
        if (!Loc.IsTurkish)
        {
            if (loc is Farm) return "Farm";
            if (loc is FarmHouse) return "Farmhouse";
            if (loc.Name.Equals("Greenhouse", StringComparison.OrdinalIgnoreCase)) return "Greenhouse";
            if (loc.Name.Equals("Cellar", StringComparison.OrdinalIgnoreCase)) return "Cellar";
            if (loc.Name.Contains("Shed", StringComparison.OrdinalIgnoreCase)) return "Shed";
            if (loc.Name.Contains("Barn", StringComparison.OrdinalIgnoreCase)) return "Barn";
            if (loc.Name.Contains("Coop", StringComparison.OrdinalIgnoreCase)) return "Coop";
            if (loc.Name.Contains("IslandWest", StringComparison.OrdinalIgnoreCase)) return "Ginger Island";
            return loc.DisplayName ?? loc.Name;
        }

        if (loc is Farm) return "Çiftlik";
        if (loc is FarmHouse) return "Ev";
        if (loc.Name.Equals("Greenhouse", StringComparison.OrdinalIgnoreCase)) return "Sera";
        if (loc.Name.Equals("Cellar", StringComparison.OrdinalIgnoreCase)) return "Mahzen";
        if (loc.Name.Contains("Shed", StringComparison.OrdinalIgnoreCase)) return "Baraka";
        if (loc.Name.Contains("Barn", StringComparison.OrdinalIgnoreCase)) return "Ahır";
        if (loc.Name.Contains("Coop", StringComparison.OrdinalIgnoreCase)) return "Kümes";
        if (loc.Name.Contains("IslandWest", StringComparison.OrdinalIgnoreCase)) return "Zencefil Adası";
        return loc.DisplayName ?? loc.Name;
    }
}
