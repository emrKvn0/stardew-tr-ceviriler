using StardewModdingAPI;
using StardewValley;
using StardewValley.GameData.Shops;
using StardewValley.Internal;
using StardewValley.Objects;
using VadiPC.Config;
using VadiPC.Models;
using SObject = StardewValley.Object;

namespace VadiPC.Services;

public sealed class MarketListing
{
    public string QualifiedItemId { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public string ShopId { get; set; } = "";
    public string ShopSource { get; set; } = "";
    public string CategoryKey { get; set; } = "other"; // seeds, saplings, fertilizer, materials, food, other
    public int OriginalPrice { get; set; }
    public int BasePrice { get; set; } // Indirimler uygulandiktan sonraki efektif birim fiyat
    public int FriendDiscountPercent { get; set; }
    public int FlashDealPercent { get; set; }
    public int OwnedCount { get; set; }
    public bool IsModded { get; set; }
    public bool IsFlashDeal => this.FlashDealPercent > 0;
}

public sealed class ShopScannerService
{
    private readonly SaveStateService SaveService;
    private readonly HotReloadManager HotReload;
    private readonly IMonitor Monitor;

    public List<MarketListing> CachedListings { get; private set; } = new();
    public Dictionary<string, int> Cart { get; } = new(StringComparer.OrdinalIgnoreCase);

    public ShopScannerService(SaveStateService saveService, HotReloadManager hotReload, IMonitor monitor)
    {
        this.SaveService = saveService;
        this.HotReload = hotReload;
        this.Monitor = monitor;
    }

    public int ClaimableTotalCount => this.SaveService.State.ClaimableCargo.Sum(c => c.Quantity);
    public int PendingTotalCount => this.SaveService.State.PendingCargo.Sum(c => c.Quantity);
    public int CartTotalItems => this.Cart.Values.Sum();
    public bool IsVadiPlusUnlocked => this.SaveService.State.TotalMarketSpent >= this.HotReload.Rules.VadiPlusThresholdGold;

    public void RefreshCatalog()
    {
        var ownedCounts = this.CountAllOwnedItems();
        var bestByItem = new Dictionary<string, MarketListing>(StringComparer.OrdinalIgnoreCase);
        PcRulesConfig rules = this.HotReload.Rules;

        Dictionary<string, ShopData> shops;
        try
        {
            shops = DataLoader.Shops(Game1.content);
        }
        catch (Exception ex)
        {
            this.Monitor.Log($"Data/Shops could not be read: {ex.Message}", LogLevel.Warn);
            this.CachedListings = new();
            return;
        }

        foreach (var (shopId, shopData) in shops)
        {
            if (shopData is null || shopData.Currency != 0)
                continue;
            if (this.IsBlockedShop(shopId, rules))
                continue;
            if (rules.EnforceProgressionLocks && !this.IsShopUnlocked(shopId))
                continue;

            Dictionary<ISalable, ItemStockInformation> stock;
            try
            {
                stock = ShopBuilder.GetShopStock(shopId, shopData);
            }
            catch
            {
                continue;
            }

            string sourceLabel = FriendlyShopName(shopId);
            int friendPct = this.GetShopkeeperFriendDiscount(shopId, rules);

            foreach (var (salable, info) in stock)
            {
                if (salable is not Item item)
                    continue;
                if (!string.IsNullOrEmpty(info.TradeItem) || info.Price <= 0)
                    continue;

                string qid = item.QualifiedItemId;
                if (string.IsNullOrWhiteSpace(qid) || qid.Contains("VadiPC_", StringComparison.OrdinalIgnoreCase))
                    continue;
                if (item is Tool || item.isRecipe.Value)
                    continue;
                if (!rules.AllowFurnitureInMarket && (item is Furniture || item is Wallpaper))
                    continue;
                if (!rules.AllowClothingAndHats && (item is Hat || item is Clothing || item is Boots || item is Ring))
                    continue;
                if (item.Name is not null && item.Name.Contains("Catalogue", StringComparison.OrdinalIgnoreCase))
                    continue;

                int rawPrice = info.Price;
                if (bestByItem.TryGetValue(qid, out var existing) && existing.OriginalPrice <= rawPrice)
                    continue;

                bestByItem[qid] = new MarketListing
                {
                    QualifiedItemId = qid,
                    DisplayName = item.DisplayName ?? item.Name ?? qid,
                    ShopId = shopId,
                    ShopSource = sourceLabel,
                    CategoryKey = ClassifyItemKey(item),
                    OriginalPrice = rawPrice,
                    BasePrice = rawPrice,
                    FriendDiscountPercent = friendPct,
                    OwnedCount = ownedCounts.TryGetValue(qid, out int count) ? count : 0,
                    IsModded = IsModdedItem(qid, shopId)
                };
            }
        }

        var list = bestByItem.Values.ToList();
        this.EnsureDailyFlashDeals(list, Game1.Date.TotalDays, forceNew: false);

        // Efektif fiyatları (Dostluk + Günün Flaş Fırsatı) uygula
        foreach (var item in list)
        {
            int flashPct = this.SaveService.State.DailyFlashDeals.TryGetValue(item.QualifiedItemId, out int fp) ? fp : 0;
            item.FlashDealPercent = flashPct;
            int totalDiscountPct = Math.Min(50, item.FriendDiscountPercent + flashPct);
            item.BasePrice = Math.Max(1, (int)Math.Round(item.OriginalPrice * (1.0 - totalDiscountPct / 100.0)));
        }

        this.CachedListings = list
            .OrderByDescending(x => x.IsFlashDeal)
            .ThenBy(x => x.DisplayName, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    public List<string> RollNewDailyFlashDeals(int currentTotalDays, bool forceNew = false)
    {
        this.RefreshCatalog();
        this.EnsureDailyFlashDeals(this.CachedListings, currentTotalDays, forceNew);

        // Yeni fırsatları fiyatlara yansıt
        foreach (var item in this.CachedListings)
        {
            int flashPct = this.SaveService.State.DailyFlashDeals.TryGetValue(item.QualifiedItemId, out int fp) ? fp : 0;
            item.FlashDealPercent = flashPct;
            int totalDiscountPct = Math.Min(50, item.FriendDiscountPercent + flashPct);
            item.BasePrice = Math.Max(1, (int)Math.Round(item.OriginalPrice * (1.0 - totalDiscountPct / 100.0)));
        }

        return this.CachedListings
            .Where(x => x.IsFlashDeal)
            .Select(x => $"{x.DisplayName}: -{x.FlashDealPercent}% ({Loc.FormatGold(x.BasePrice)})")
            .ToList();
    }

    private void EnsureDailyFlashDeals(List<MarketListing> pool, int currentTotalDays, bool forceNew)
    {
        if (pool.Count == 0)
            return;
        if (!forceNew && this.SaveService.State.LastFlashDealTotalDays == currentTotalDays && this.SaveService.State.DailyFlashDeals.Count > 0)
            return;

        PcRulesConfig rules = this.HotReload.Rules;
        int seed = forceNew
            ? Environment.TickCount
            : (int)(Game1.uniqueIDForThisGame % 100000UL) + currentTotalDays * 3571;
        var rng = new Random(seed);

        var picked = pool.OrderBy(_ => rng.Next()).Take(Math.Max(1, rules.FlashDealCount)).ToList();
        this.SaveService.State.DailyFlashDeals.Clear();
        foreach (var item in picked)
        {
            int minP = Math.Clamp(rules.FlashDealMinPercent, 5, 45);
            int maxP = Math.Clamp(rules.FlashDealMaxPercent, minP, 50);
            int pct = rng.Next(minP, maxP + 1);
            this.SaveService.State.DailyFlashDeals[item.QualifiedItemId] = pct;
        }

        if (!forceNew)
            this.SaveService.State.LastFlashDealTotalDays = currentTotalDays;
        this.SaveService.Save();
    }

    private int GetShopkeeperFriendDiscount(string shopId, PcRulesConfig rules)
    {
        string? npcName = shopId switch
        {
            "SeedShop" => "Pierre",
            "Carpenter" => "Robin",
            "Blacksmith" => "Clint",
            "FishShop" => "Willy",
            "AnimalShop" => "Marnie",
            "Saloon" => "Gus",
            "Hospital" => "Harvey",
            "Sandy" => "Sandy",
            "ShadowShop" => "Krobus",
            "Dwarf" => "Dwarf",
            _ => null
        };

        if (string.IsNullOrEmpty(npcName) || Game1.player is null)
            return 0;

        int hearts = Game1.player.getFriendshipHeartLevelForNPC(npcName);
        if (hearts >= rules.BestFriendHearts)
            return rules.BestFriendDiscountPercent;
        if (hearts >= rules.FriendDiscountHearts)
            return rules.FriendDiscountPercent;
        return 0;
    }

    private bool IsBlockedShop(string shopId, PcRulesConfig rules)
    {
        if (string.IsNullOrWhiteSpace(shopId))
            return true;
        foreach (string kw in rules.BlockedShopKeywords)
        {
            if (!string.IsNullOrWhiteSpace(kw) && shopId.Contains(kw, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    private bool IsShopUnlocked(string shopId)
    {
        var player = Game1.player;
        if (player is null)
            return true;

        if (shopId.Equals("Joja", StringComparison.OrdinalIgnoreCase))
            return !Game1.MasterPlayer.hasCompletedCommunityCenter();
        if (shopId.Equals("Sandy", StringComparison.OrdinalIgnoreCase) || shopId.Contains("Desert", StringComparison.OrdinalIgnoreCase))
            return Game1.MasterPlayer.mailReceived.Contains("ccVault") || Game1.MasterPlayer.mailReceived.Contains("jojaVault");
        if (shopId.Equals("ShadowShop", StringComparison.OrdinalIgnoreCase))
            return player.hasRustyKey;
        if (shopId.Equals("Dwarf", StringComparison.OrdinalIgnoreCase))
            return player.canUnderstandDwarves;
        if (shopId.Equals("AdventureShop", StringComparison.OrdinalIgnoreCase))
            return player.mailReceived.Contains("guildMember");
        if (shopId.Contains("Volcano", StringComparison.OrdinalIgnoreCase) || shopId.Contains("Island", StringComparison.OrdinalIgnoreCase))
            return Game1.MasterPlayer.mailReceived.Contains("willyBoatFixed");

        return true;
    }

    public void AddToCart(string qualifiedItemId, int amount)
    {
        if (amount <= 0)
            return;
        this.Cart[qualifiedItemId] = this.Cart.TryGetValue(qualifiedItemId, out int cur) ? cur + amount : amount;
    }

    public void UpdateCartQuantity(string qualifiedItemId, int delta)
    {
        if (!this.Cart.TryGetValue(qualifiedItemId, out int cur))
            return;
        int next = cur + delta;
        if (next <= 0)
            this.Cart.Remove(qualifiedItemId);
        else
            this.Cart[qualifiedItemId] = next;
    }

    public void ClearCart() => this.Cart.Clear();

    public int GetEffectiveShippingPercent(bool instantCourier)
    {
        PcRulesConfig rules = this.HotReload.Rules;
        if (this.IsVadiPlusUnlocked)
            return instantCourier ? rules.VadiPlusInstantCourierPercent : 0;
        return instantCourier ? rules.InstantCourierFeePercent : rules.NextDayShippingFeePercent;
    }

    public (long subtotal, long bulkSavings, long fee, long total) CalculateCartTotals(bool instantCourier)
    {
        PcRulesConfig rules = this.HotReload.Rules;
        long subtotal = 0;
        long bulkSavings = 0;
        var map = this.CachedListings.ToDictionary(x => x.QualifiedItemId, StringComparer.OrdinalIgnoreCase);

        foreach (var (qid, qty) in this.Cart)
        {
            if (!map.TryGetValue(qid, out var item))
                continue;

            long lineRaw = (long)item.BasePrice * qty;
            subtotal += lineRaw;

            int bulkPct = qty >= rules.BulkTier2Qty ? rules.BulkTier2Percent
                : (qty >= rules.BulkTier1Qty ? rules.BulkTier1Percent : 0);
            if (bulkPct > 0)
                bulkSavings += (long)Math.Floor(lineRaw * (bulkPct / 100.0));
        }

        long afterBulk = Math.Max(0, subtotal - bulkSavings);
        int feePercent = this.GetEffectiveShippingPercent(instantCourier);
        long fee = (long)Math.Ceiling(afterBulk * (feePercent / 100.0));
        return (subtotal, bulkSavings, fee, afterBulk + fee);
    }

    public (bool ok, string message) Checkout(bool instantCourier)
    {
        if (this.Cart.Count == 0)
            return (false, Loc.IsTurkish ? "Sepetiniz boş." : "Your cart is empty.");

        if (instantCourier && !this.HotReload.Rules.EnableInstantCourier)
            return (false, Loc.IsTurkish ? "Anında kurye şu an kapalı." : "Instant courier is disabled.");

        var (subtotal, bulkSavings, fee, total) = this.CalculateCartTotals(instantCourier);
        if (total <= 0)
            return (false, Loc.IsTurkish ? "Sepette geçerli ürün yok." : "No valid items in cart.");

        if (Game1.player.Money < total)
            return (false, Loc.IsTurkish
                ? $"Yetersiz altın! Gerekli: {Loc.FormatGold(total)}"
                : $"Insufficient gold! Needed: {Loc.FormatGold(total)}");

        var map = this.CachedListings.ToDictionary(x => x.QualifiedItemId, StringComparer.OrdinalIgnoreCase);
        Game1.player.Money -= (int)Math.Min(total, int.MaxValue);

        int deliveryDay = Game1.Date.TotalDays + 1;
        int totalQty = 0;
        long seedSpend = 0;

        foreach (var (qid, qty) in this.Cart)
        {
            if (!map.TryGetValue(qid, out var listing))
                continue;

            totalQty += qty;
            if (listing.CategoryKey is "seeds" or "saplings")
                seedSpend += (long)listing.BasePrice * qty;

            if (instantCourier)
            {
                this.DeliverItemToPlayerOrClaimable(qid, listing.DisplayName, qty);
            }
            else
            {
                var existingPending = this.SaveService.State.PendingCargo
                    .FirstOrDefault(p => p.QualifiedItemId.Equals(qid, StringComparison.OrdinalIgnoreCase) && p.DeliveryTotalDays == deliveryDay);
                if (existingPending is not null)
                    existingPending.Quantity += qty;
                else
                    this.SaveService.State.PendingCargo.Add(new PendingCargoItem
                    {
                        QualifiedItemId = qid,
                        DisplayName = listing.DisplayName,
                        Quantity = qty,
                        DeliveryTotalDays = deliveryDay
                    });
            }
        }

        bool wasVip = this.IsVadiPlusUnlocked;
        this.SaveService.State.TotalMarketSpent += total;
        this.SaveService.State.YesterdaySeedSpend += seedSpend;

        this.Cart.Clear();
        string modeLabel = instantCourier
            ? (Loc.IsTurkish ? "Anında Kurye" : "Instant Courier")
            : (Loc.IsTurkish ? "Ertesi Sabah Kargo" : "Next-Morning Cargo");
        this.SaveService.AddTransaction(Loc.IsTurkish ? "VadiMarket" : "ValleyMarket", $"{totalQty}x ({modeLabel})", -total);
        this.SaveService.Save();
        this.RefreshCatalog();

        string vipBonus = !wasVip && this.IsVadiPlusUnlocked
            ? (Loc.IsTurkish ? " VadiPlus ÜCRETSİZ KARGO açıldı!" : " ValleyPlus FREE SHIPPING unlocked!")
            : "";

        return instantCourier
            ? (true, (Loc.IsTurkish ? $"Sipariş teslim edildi! ({totalQty} ürün)" : $"Order delivered! ({totalQty} items)") + vipBonus)
            : (true, (Loc.IsTurkish ? $"Sipariş onaylandı! {totalQty} ürün yarın sabah kargoda." : $"Order placed! {totalQty} items arrive tomorrow morning.") + vipBonus);
    }

    public int ProcessArrivingCargo(int currentTotalDays, bool forceSim = false)
    {
        int arrivedCount = 0;
        var pending = this.SaveService.State.PendingCargo;

        for (int i = pending.Count - 1; i >= 0; i--)
        {
            if (forceSim || pending[i].DeliveryTotalDays <= currentTotalDays)
            {
                var item = pending[i];
                pending.RemoveAt(i);
                arrivedCount += item.Quantity;

                var existing = this.SaveService.State.ClaimableCargo
                    .FirstOrDefault(c => c.QualifiedItemId.Equals(item.QualifiedItemId, StringComparison.OrdinalIgnoreCase));
                if (existing is not null)
                    existing.Quantity += item.Quantity;
                else
                    this.SaveService.State.ClaimableCargo.Add(new ClaimableCargoItem
                    {
                        QualifiedItemId = item.QualifiedItemId,
                        DisplayName = item.DisplayName,
                        Quantity = item.Quantity
                    });
            }
        }

        if (arrivedCount > 0)
            this.SaveService.Save();
        return arrivedCount;
    }

    public (int claimed, int remaining) ClaimAllCargo()
    {
        int claimed = 0;
        var list = this.SaveService.State.ClaimableCargo;

        for (int i = list.Count - 1; i >= 0; i--)
        {
            var entry = list[i];
            int given = this.TryGiveToInventory(entry.QualifiedItemId, entry.Quantity);
            claimed += given;
            entry.Quantity -= given;
            if (entry.Quantity <= 0)
                list.RemoveAt(i);
        }

        int remaining = list.Sum(x => x.Quantity);
        this.SaveService.Save();
        this.RefreshCatalog();
        return (claimed, remaining);
    }

    private void DeliverItemToPlayerOrClaimable(string qid, string displayName, int qty)
    {
        int given = this.TryGiveToInventory(qid, qty);
        int leftover = qty - given;
        if (leftover > 0)
        {
            var existing = this.SaveService.State.ClaimableCargo
                .FirstOrDefault(c => c.QualifiedItemId.Equals(qid, StringComparison.OrdinalIgnoreCase));
            if (existing is not null)
                existing.Quantity += leftover;
            else
                this.SaveService.State.ClaimableCargo.Add(new ClaimableCargoItem
                {
                    QualifiedItemId = qid,
                    DisplayName = displayName,
                    Quantity = leftover
                });
        }
    }

    private int TryGiveToInventory(string qid, int quantity)
    {
        int remaining = quantity;
        int given = 0;
        while (remaining > 0)
        {
            var item = ItemRegistry.Create(qid, 1);
            if (item is null)
                break;

            int stackSize = Math.Min(remaining, Math.Max(1, item.maximumStackSize()));
            item.Stack = stackSize;
            var leftover = Game1.player.addItemToInventory(item);
            if (leftover is null)
            {
                given += stackSize;
                remaining -= stackSize;
            }
            else
            {
                given += stackSize - leftover.Stack;
                break;
            }
        }
        return given;
    }

    private Dictionary<string, int> CountAllOwnedItems()
    {
        var counts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        void CountItems(IEnumerable<Item?> items)
        {
            foreach (var item in items)
            {
                if (item is null || string.IsNullOrEmpty(item.QualifiedItemId))
                    continue;
                counts[item.QualifiedItemId] = counts.TryGetValue(item.QualifiedItemId, out int c) ? c + item.Stack : item.Stack;
            }
        }

        if (Game1.player?.Items is not null)
            CountItems(Game1.player.Items);

        Utility.ForEachLocation(location =>
        {
            foreach (var obj in location.Objects.Values)
            {
                if (obj is Chest chest && chest.playerChest.Value)
                    CountItems(chest.Items);
            }
            return true;
        });

        return counts;
    }

    private static string ClassifyItemKey(Item item)
    {
        if (item is SObject obj)
        {
            if (obj.Category == SObject.fertilizerCategory || item.HasContextTag("fertilizer_item"))
                return "fertilizer";

            string internalName = (obj.Name ?? "").ToLowerInvariant();
            string displayLower = (obj.DisplayName ?? "").ToLowerInvariant();
            if (internalName.Contains("fertilizer") || internalName.Contains("retaining soil") || internalName.Contains("speed-gro") ||
                displayLower.Contains("gübre") || displayLower.Contains("hızlı-büyü") || displayLower.Contains("su tutucu"))
                return "fertilizer";

            if (obj.Category == SObject.SeedsCategory)
                return (internalName.Contains("sapling") || displayLower.Contains("fidan")) ? "saplings" : "seeds";

            if (obj.Category is SObject.buildingResources or SObject.metalResources or SObject.monsterLootCategory or SObject.baitCategory or SObject.tackleCategory or SObject.CraftingCategory)
                return "materials";

            if (obj.Category is SObject.CookingCategory or SObject.artisanGoodsCategory or SObject.ingredientsCategory or SObject.MilkCategory or SObject.EggCategory or SObject.VegetableCategory or SObject.FruitsCategory)
                return "food";
        }
        return "other";
    }

    private static bool IsModdedItem(string qid, string shopId)
    {
        string raw = qid.StartsWith("(") && qid.Contains(')') ? qid[(qid.IndexOf(')') + 1)..] : qid;
        return raw.Contains('_') || raw.Contains('.') || shopId.Contains('.') || shopId.Contains('_');
    }

    private static string FriendlyShopName(string shopId)
    {
        bool tr = Loc.IsTurkish;
        return shopId switch
        {
            "SeedShop" => "Pierre",
            "Joja" => "JojaMart",
            "Carpenter" => "Robin",
            "Blacksmith" => "Clint",
            "FishShop" => "Willy",
            "AnimalShop" => "Marnie",
            "Saloon" => "Gus",
            "Hospital" => "Harvey",
            "Sandy" => tr ? "Vaha" : "Oasis",
            "ShadowShop" => "Krobus",
            "Dwarf" => tr ? "Cüce" : "Dwarf",
            "AdventureShop" => "Marlon",
            "VolcanoShop" => tr ? "Volkan" : "Volcano",
            _ => shopId.Contains("RSV", StringComparison.OrdinalIgnoreCase) || shopId.Contains("Ridgeside", StringComparison.OrdinalIgnoreCase)
                ? "Ridgeside"
                : shopId.Contains("SVE", StringComparison.OrdinalIgnoreCase) || shopId.Contains("FlashShifter", StringComparison.OrdinalIgnoreCase)
                    ? "SVE"
                    : shopId.Contains("EastScarp", StringComparison.OrdinalIgnoreCase) || shopId.Contains("LemurKat", StringComparison.OrdinalIgnoreCase)
                        ? "East Scarp"
                        : shopId.Length > 14 ? shopId[..14] : shopId
        };
    }
}
