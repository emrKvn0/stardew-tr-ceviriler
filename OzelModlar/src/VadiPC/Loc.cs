using StardewModdingAPI;
using StardewValley;

namespace VadiPC;

/// <summary>
/// Merkezi çoklu dil yardımcısı.
/// Varsayılan dil İngilizce (i18n/default.json), Stardew dil ayarında Türkçe seçilirse otomatik Türkçe (i18n/tr.json) döner.
/// </summary>
public static class Loc
{
    private static ITranslationHelper? Helper;

    public static void Init(ITranslationHelper helper)
    {
        Helper = helper;
    }

    public static bool IsTurkish =>
        LocalizedContentManager.CurrentLanguageCode == LocalizedContentManager.LanguageCode.tr;

    public static string Get(string key)
    {
        if (Helper is null)
            return key;
        var t = Helper.Get(key);
        return t.HasValue() ? t.ToString() : key;
    }

    public static string Get(string key, object tokens)
    {
        if (Helper is null)
            return key;
        var t = Helper.Get(key, tokens);
        return t.HasValue() ? t.ToString() : key;
    }

    public static string Season(string? season)
    {
        return (season ?? "").ToLowerInvariant() switch
        {
            "spring" => Get("season.spring"),
            "summer" => Get("season.summer"),
            "fall" => Get("season.fall"),
            "winter" => Get("season.winter"),
            _ => season ?? ""
        };
    }

    public static string Weather(string? weather)
    {
        return (weather ?? "").ToLowerInvariant() switch
        {
            "sun" or "sunny" => Get("weather.sun"),
            "rain" => Get("weather.rain"),
            "storm" => Get("weather.storm"),
            "snow" => Get("weather.snow"),
            "wind" => Get("weather.wind"),
            "greenrain" => Get("weather.greenrain"),
            "festival" => Get("weather.festival"),
            _ => string.IsNullOrWhiteSpace(weather) ? Get("weather.sun") : weather
        };
    }

    public static string FormatGold(long amount)
    {
        string sep = IsTurkish ? "." : ",";
        return $"{amount:N0}g".Replace(",", sep);
    }

    public static string DateLabel()
    {
        if (!Context.IsWorldReady)
            return Get("date.day1");
        return Get("date.format", new
        {
            year = Game1.year,
            season = Season(Game1.currentSeason),
            day = Game1.dayOfMonth
        });
    }
}
