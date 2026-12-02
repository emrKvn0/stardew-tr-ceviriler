using StardewModdingAPI;
using StardewValley;
using StardewValley.GameData.Locations;
using StardewValley.Locations;
using StardewValley.Objects;
using StardewValley.Quests;
using StardewValley.SpecialOrders;
using SObject = StardewValley.Object;

namespace VadiPC.Services;

public sealed class VillagerStatus
{
    public string InternalName { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public int Hearts { get; set; }
    public int MaxHearts { get; set; } = 10;
    public bool TalkedToday { get; set; }
    public int GiftsThisWeek { get; set; }
    public bool GiftedToday { get; set; }
    public string BirthdayLabel { get; set; } = "";
    public int DaysUntilBirthday { get; set; } = 999;
    public string CurrentLocationName { get; set; } = "";
    public bool IsModded { get; set; }
}

public sealed class ActiveQuestSummary
{
    public string Kind { get; set; } = "";
    public string Title { get; set; } = "";
    public string Details { get; set; } = "";
    public string TimeLeft { get; set; } = "";
}

public sealed class CatchableFishEntry
{
    public string QualifiedItemId { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public string LocationsText { get; set; } = "";
    public string TimeWindow { get; set; } = "";
    public string WeatherRule { get; set; } = "";
    public bool AlreadyCaught { get; set; }
}

public sealed class RadarSnapshot
{
    public string TodayWeather { get; set; } = "";
    public string TomorrowWeather { get; set; } = "";
    public string LuckLabel { get; set; } = "";
    public double DailyLuck { get; set; }
    public bool TravelingCartOpen { get; set; }
    public int MuseumDonatedCount { get; set; }
    public List<string> MuseumReadyToDonate { get; set; } = new();
    public List<CatchableFishEntry> CatchableFishNow { get; set; } = new();
}

public sealed class SocialRadarService
{
    private static readonly HashSet<string> VanillaVillagers = new(StringComparer.OrdinalIgnoreCase)
    {
        "Abigail", "Alex", "Caroline", "Clint", "Demetrius", "Dwarf", "Elliott", "Emily", "Evelyn",
        "George", "Gus", "Haley", "Harvey", "Jas", "Jodi", "Kent", "Krobus", "Leah", "Leo", "Lewis",
        "Linus", "Marnie", "Maru", "Pam", "Penny", "Pierre", "Robin", "Sam", "Sandy", "Sebastian",
        "Shane", "Vincent", "Willy", "Wizard"
    };

    public List<VillagerStatus> Villagers { get; private set; } = new();
    public List<ActiveQuestSummary> Quests { get; private set; } = new();
    public RadarSnapshot Radar { get; private set; } = new();

    public void RefreshSocial()
    {
        if (!Context.IsWorldReady)
            return;

        var list = new List<VillagerStatus>();
        int todayOfYear = GetDayOfYear(Game1.currentSeason, Game1.dayOfMonth);

        foreach (var npc in Utility.getAllCharacters())
        {
            if (npc is null || !npc.CanSocialize || npc.IsMonster)
                continue;

            Game1.player.friendshipData.TryGetValue(npc.Name, out var fs);
            int points = fs?.Points ?? 0;
            int hearts = points / 250;
            int maxHearts = npc.datable.Value && fs is not null && fs.IsMarried() ? 14 : (npc.datable.Value ? 10 : 10);

            string bSeason = npc.Birthday_Season ?? "";
            int bDay = npc.Birthday_Day;
            int daysUntil = 999;
            string bLabel = "-";
            if (!string.IsNullOrEmpty(bSeason) && bDay > 0)
            {
                int bOfYear = GetDayOfYear(bSeason, bDay);
                daysUntil = (bOfYear - todayOfYear + 112) % 112;
                bLabel = $"{Loc.Season(bSeason)} {bDay}";
            }

            list.Add(new VillagerStatus
            {
                InternalName = npc.Name,
                DisplayName = npc.displayName ?? npc.Name,
                Hearts = hearts,
                MaxHearts = maxHearts,
                TalkedToday = fs?.TalkedToToday ?? false,
                GiftsThisWeek = fs?.GiftsThisWeek ?? 0,
                GiftedToday = (fs?.GiftsToday ?? 0) > 0,
                BirthdayLabel = bLabel,
                DaysUntilBirthday = daysUntil,
                CurrentLocationName = npc.currentLocation?.DisplayName ?? npc.currentLocation?.Name ?? (Loc.IsTurkish ? "Bilinmiyor" : "Unknown"),
                IsModded = !VanillaVillagers.Contains(npc.Name)
            });
        }

        this.Villagers = list
            .GroupBy(v => v.InternalName, StringComparer.OrdinalIgnoreCase)
            .Select(g => g.First())
            .OrderBy(v => v.DaysUntilBirthday <= 7 ? 0 : 1)
            .ThenBy(v => v.DaysUntilBirthday)
            .ThenByDescending(v => v.Hearts)
            .ThenBy(v => v.DisplayName, StringComparer.CurrentCultureIgnoreCase)
            .ToList();

        // Görevler + Özel Siparişler + Günlük İlan Panosu
        var quests = new List<ActiveQuestSummary>();

        if (Game1.questOfTheDay is not null && !Game1.player.acceptedDailyQuest.Value)
        {
            quests.Add(new ActiveQuestSummary
            {
                Kind = Loc.IsTurkish ? "Pierre Panosu" : "Help Wanted",
                Title = Game1.questOfTheDay.GetName() ?? (Loc.IsTurkish ? "Günlük İlan" : "Daily Board"),
                Details = Game1.questOfTheDay.GetDescription() ?? (Loc.IsTurkish ? "Bugünkü ilan panosu görevi bekliyor." : "Today's Help Wanted quest is available."),
                TimeLeft = Loc.IsTurkish ? "Bugün alınabilir" : "Today only"
            });
        }

        foreach (var order in Game1.player.team.specialOrders)
        {
            if (order is null)
                continue;
            int daysLeft = order.GetDaysLeft();
            quests.Add(new ActiveQuestSummary
            {
                Kind = Loc.IsTurkish ? "Özel Sipariş" : "Special Order",
                Title = order.GetName() ?? order.questKey.Value,
                Details = order.GetDescription() ?? "",
                TimeLeft = Loc.IsTurkish ? $"{daysLeft} gün kaldı" : $"{daysLeft}d left"
            });
        }

        foreach (var q in Game1.player.questLog)
        {
            if (q is null || q.completed.Value)
                continue;
            quests.Add(new ActiveQuestSummary
            {
                Kind = Loc.IsTurkish ? "Aktif Görev" : "Active Quest",
                Title = q.GetName() ?? (Loc.IsTurkish ? "Görev" : "Quest"),
                Details = q.currentObjective ?? q.GetDescription() ?? "",
                TimeLeft = q.daysLeft.Value > 0 ? (Loc.IsTurkish ? $"{q.daysLeft.Value} gün" : $"{q.daysLeft.Value} days") : (Loc.IsTurkish ? "Süresiz" : "No limit")
            });
        }

        this.Quests = quests;
    }

    public void RefreshRadar()
    {
        if (!Context.IsWorldReady)
            return;

        string todayWeatherKey = Game1.isGreenRain ? "greenrain"
            : Game1.isLightning ? "storm"
            : Game1.isRaining ? "rain"
            : Game1.isSnowing ? "snow"
            : Game1.isDebrisWeather ? "wind"
            : "sun";

        var snap = new RadarSnapshot
        {
            TodayWeather = Loc.Weather(todayWeatherKey),
            TomorrowWeather = Loc.Weather(Game1.weatherForTomorrow),
            DailyLuck = Game1.player.DailyLuck,
            LuckLabel = LuckLabelFor(Game1.player.DailyLuck),
            TravelingCartOpen = Game1.dayOfMonth % 7 is 5 or 0
        };

        // Müze bağış kontrolü (envanter + sandıklar)
        var museum = Game1.locations.OfType<LibraryMuseum>().FirstOrDefault();
        if (museum is not null)
        {
            snap.MuseumDonatedCount = museum.museumPieces.Count();
            var readySet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            void CheckMuseumItems(IEnumerable<Item?> items)
            {
                foreach (var it in items)
                {
                    if (it is SObject obj && museum.isItemSuitableForDonation(obj))
                        readySet.Add(obj.DisplayName ?? obj.Name ?? obj.QualifiedItemId);
                }
            }

            if (Game1.player?.Items is not null)
                CheckMuseumItems(Game1.player.Items);

            Utility.ForEachLocation(loc =>
            {
                foreach (var obj in loc.Objects.Values)
                {
                    if (obj is Chest chest && chest.playerChest.Value)
                        CheckMuseumItems(chest.Items);
                }
                return true;
            });

            snap.MuseumReadyToDonate = readySet.OrderBy(x => x).ToList();
        }

        // Canlı Balık Radarı (Data/Fish + Data/Locations üzerinden vanilla + tüm mod haritaları!)
        snap.CatchableFishNow = ScanCatchableFishNow();
        this.Radar = snap;
    }

    private static List<CatchableFishEntry> ScanCatchableFishNow()
    {
        var results = new Dictionary<string, (CatchableFishEntry Entry, HashSet<string> Locs)>(StringComparer.OrdinalIgnoreCase);
        Dictionary<string, string>? fishData = null;
        try { fishData = DataLoader.Fish(Game1.content); } catch { }
        if (fishData is null)
            return new();

        int nowTime = Game1.timeOfDay;
        bool isRaining = Game1.isRaining || Game1.isLightning;
        string season = Game1.currentSeason ?? "spring";

        foreach (var (locKey, locData) in Game1.locationData)
        {
            if (locData?.Fish is null || locData.Fish.Count == 0)
                continue;

            // Farklı çiftlik türlerinin (ör. Sahil/Nehir Çiftliği) balıklarını standart çiftlikte listeye karıştırma
            if (locKey.StartsWith("Farm_", StringComparison.OrdinalIgnoreCase))
                continue;

            string locFriendly = FriendlyMapName(locKey, locData.DisplayName);

            foreach (var spawn in locData.Fish)
            {
                if (spawn is null)
                    continue;

                if (spawn.Season.HasValue && !spawn.Season.Value.ToString().Equals(season, StringComparison.OrdinalIgnoreCase))
                    continue;

                // Modlu balıkların koşullarını (ör. More New Fish, SVE, RSV, East Scarp) güvenle kontrol et
                if (!string.IsNullOrWhiteSpace(spawn.Condition))
                {
                    try
                    {
                        if (!GameStateQuery.CheckConditions(spawn.Condition, Game1.getLocationFromName(locKey), Game1.player))
                            continue;
                    }
                    catch { }
                }

                var candidateIds = new List<string>();
                if (!string.IsNullOrWhiteSpace(spawn.ItemId))
                    candidateIds.Add(spawn.ItemId);
                if (spawn.RandomItemId is not null)
                {
                    foreach (string rid in spawn.RandomItemId)
                        if (!string.IsNullOrWhiteSpace(rid))
                            candidateIds.Add(rid);
                }

                foreach (string rawSpawnId in candidateIds)
                {
                    string qid = rawSpawnId.StartsWith("(") ? rawSpawnId : $"(O){rawSpawnId}";
                    string rawId = qid.StartsWith("(O)") ? qid[3..] : qid;

                    if (!fishData.TryGetValue(rawId, out string? rawFish) || string.IsNullOrWhiteSpace(rawFish))
                        continue;

                    string[] fields = rawFish.Split('/');
                    if (fields.Length < 8 || fields[1].Equals("trap", StringComparison.OrdinalIgnoreCase))
                        continue;

                    // Mevsim kontrolü (fields[6] — vanilla + 'all' destekli modlu balıklar)
                    if (!fields[6].Contains(season, StringComparison.OrdinalIgnoreCase) &&
                        !fields[6].Contains("all", StringComparison.OrdinalIgnoreCase))
                        continue;

                    // Hava kontrolü (fields[7]: sunny / rainy / both)
                    string weatherRule = fields[7].Trim().ToLowerInvariant();
                    if (weatherRule == "rainy" && !isRaining)
                        continue;
                    if (weatherRule == "sunny" && isRaining)
                        continue;

                    // Saat kontrolü (fields[5]: ör. "600 1900")
                    string timeField = fields[5].Trim();
                    if (!IsTimeWithinWindows(timeField, nowTime))
                        continue;

                    if (!results.TryGetValue(qid, out var pair))
                    {
                        var pdata = ItemRegistry.GetData(qid);
                        string disp = pdata?.DisplayName ?? fields[0];
                        bool caught = Game1.player.fishCaught.ContainsKey(qid) || Game1.player.fishCaught.ContainsKey(rawId);

                        var entry = new CatchableFishEntry
                        {
                            QualifiedItemId = qid,
                            DisplayName = disp,
                            TimeWindow = FormatTimeWindow(timeField),
                            WeatherRule = weatherRule switch
                            {
                                "rainy" => Loc.IsTurkish ? "Yağmurlu" : "Rainy",
                                "sunny" => Loc.IsTurkish ? "Güneşli" : "Sunny",
                                _ => Loc.IsTurkish ? "Her Hava" : "Any Weather"
                            },
                            AlreadyCaught = caught
                        };
                        pair = (entry, new HashSet<string>(StringComparer.OrdinalIgnoreCase));
                        results[qid] = pair;
                    }

                    pair.Locs.Add(locFriendly);
                }
            }
        }

        return results.Values
            .Select(p =>
            {
                p.Entry.LocationsText = string.Join(", ", p.Locs.Take(3)) + (p.Locs.Count > 3 ? $" (+{p.Locs.Count - 3})" : "");
                return p.Entry;
            })
            .OrderBy(f => f.AlreadyCaught ? 1 : 0)
            .ThenBy(f => f.DisplayName, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    private static bool IsTimeWithinWindows(string timeField, int nowTime)
    {
        string[] parts = timeField.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        for (int i = 0; i + 1 < parts.Length; i += 2)
        {
            if (int.TryParse(parts[i], out int start) && int.TryParse(parts[i + 1], out int end))
            {
                if (nowTime >= start && nowTime <= end)
                    return true;
            }
        }
        return false;
    }

    private static string FormatTimeWindow(string timeField)
    {
        string[] parts = timeField.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length >= 2 && int.TryParse(parts[0], out int s) && int.TryParse(parts[1], out int e))
            return $"{s / 100:00}:{s % 100:00}-{e / 100:00}:{e % 100:00}";
        return timeField;
    }

    private static string FriendlyMapName(string key, string? displayName)
    {
        if (!Loc.IsTurkish)
        {
            return key switch
            {
                "Town" => "Town River",
                "Forest" => "Cindersap Forest",
                "Mountain" => "Mountain Lake",
                "Beach" => "Ocean / Beach",
                "BeachNightMarket" => "Night Market",
                "Submarine" => "Submarine (Night Market)",
                "Woods" or "SecretWoods" => "Secret Woods",
                "Backwoods" => "Backwoods",
                "Desert" => "Calico Desert",
                "Sewer" => "The Sewers",
                "BugLand" => "Mutant Bug Lair",
                "WitchSwamp" => "Witch's Swamp",
                "Mine" or "UndergroundMine" => "The Mines",
                "UndergroundMine20" => "Mines (Floor 20)",
                "UndergroundMine60" => "Mines (Floor 60)",
                "UndergroundMine100" => "Mines (Floor 100)",
                "IslandWest" => "Ginger Island (West)",
                "IslandNorth" => "Ginger Island (North)",
                "IslandSouth" => "Ginger Island (South)",
                "IslandSouthEast" => "Ginger Island (SE)",
                "IslandSouthEastCave" => "Pirate Cove",
                "IslandEast" => "Ginger Island (East)",
                "Caldera" => "Volcano Caldera",
                "Farm" => "Farm",
                "Temp" => "Special Event",
                _ => !string.IsNullOrWhiteSpace(displayName) && !displayName.StartsWith("[")
                    ? displayName
                    : key.Replace('_', ' ')
            };
        }

        return key switch
        {
            "Town" => "Kasaba Nehri",
            "Forest" => "Orman",
            "Mountain" => "Dağ Gölü",
            "Beach" => "Sahil",
            "BeachNightMarket" => "Gece Pazarı",
            "Submarine" => "Denizaltı (Gece Pazarı)",
            "Woods" or "SecretWoods" => "Gizli Orman",
            "Backwoods" => "Arka Orman",
            "Desert" => "Calico Çölü",
            "Sewer" => "Kanalizasyon",
            "BugLand" => "Mutant Böcek İni",
            "WitchSwamp" => "Cadı Bataklığı",
            "Mine" or "UndergroundMine" => "Madenler",
            "UndergroundMine20" => "Maden (20. Kat)",
            "UndergroundMine60" => "Maden (60. Kat)",
            "UndergroundMine100" => "Maden (100. Kat)",
            "IslandWest" => "Zencefil Adası (Batı)",
            "IslandNorth" => "Zencefil Adası (Kuzey)",
            "IslandSouth" => "Zencefil Adası (Güney)",
            "IslandSouthEast" => "Zencefil Adası (Güneydoğu)",
            "IslandSouthEastCave" => "Korsan Koyu (Ada)",
            "IslandEast" => "Zencefil Adası (Doğu)",
            "Caldera" => "Volkan Krateri",
            "Farm" => "Çiftlik",
            "Temp" => "Özel Etkinlik",
            _ => !string.IsNullOrWhiteSpace(displayName) && !displayName.StartsWith("[")
                ? displayName
                : key.Replace('_', ' ')
        };
    }

    private static int GetDayOfYear(string season, int day)
    {
        int sIdx = season.ToLowerInvariant() switch
        {
            "spring" => 0,
            "summer" => 1,
            "fall" => 2,
            "winter" => 3,
            _ => 0
        };
        return sIdx * 28 + day;
    }

    private static string LuckLabelFor(double luck) => luck switch
    {
        >= 0.07 => Loc.Get("luck.great"),
        >= 0.02 => Loc.Get("luck.good"),
        > -0.02 => Loc.Get("luck.neutral"),
        > -0.07 => Loc.Get("luck.bad"),
        _ => Loc.Get("luck.worst")
    };
}
