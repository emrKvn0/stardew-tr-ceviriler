using System.Text.Json;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewValley;

namespace VadiPC.Config;

public sealed class HotReloadManager : IDisposable
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };

    private readonly string ModDir;
    private readonly IMonitor Monitor;
    private readonly string RulesPath;
    private readonly string ThemePath;
    private readonly string AssetsDir;

    private DateTime LastRulesWriteUtc;
    private DateTime LastThemeWriteUtc;
    private DateTime LastAssetsWriteUtc;

    public PcRulesConfig Rules { get; private set; } = new();
    public PcThemeConfig Theme { get; private set; } = new();
    public Texture2D? IconsTexture { get; private set; }
    public Dictionary<string, Texture2D> Wallpapers { get; } = new(StringComparer.OrdinalIgnoreCase);

    public event Action? Reloaded;

    public HotReloadManager(string modDir, IMonitor monitor)
    {
        this.ModDir = modDir;
        this.Monitor = monitor;
        this.RulesPath = Path.Combine(modDir, "pc_rules.json");
        this.ThemePath = Path.Combine(modDir, "pc_theme.json");
        this.AssetsDir = Path.Combine(modDir, "assets");
    }

    public void Initialize()
    {
        this.EnsureDefaultConfigFiles();
        this.ReloadAll(notifyUser: false);
    }

    public void PollForChanges()
    {
        try
        {
            DateTime rulesUtc = File.Exists(this.RulesPath) ? File.GetLastWriteTimeUtc(this.RulesPath) : DateTime.MinValue;
            DateTime themeUtc = File.Exists(this.ThemePath) ? File.GetLastWriteTimeUtc(this.ThemePath) : DateTime.MinValue;
            DateTime assetsUtc = this.GetLatestAssetWriteUtc();

            if (rulesUtc != this.LastRulesWriteUtc ||
                themeUtc != this.LastThemeWriteUtc ||
                assetsUtc != this.LastAssetsWriteUtc)
            {
                this.ReloadAll(notifyUser: true);
            }
        }
        catch (Exception ex)
        {
            this.Monitor.Log($"HotReload kontrol hatası: {ex.Message}", LogLevel.Trace);
        }
    }

    public void ReloadAll(bool notifyUser)
    {
        this.EnsureDefaultConfigFiles();

        try
        {
            string rulesJson = File.ReadAllText(this.RulesPath);
            var parsedRules = JsonSerializer.Deserialize<PcRulesConfig>(rulesJson, JsonOptions);
            if (parsedRules is not null)
                this.Rules = parsedRules;
            this.LastRulesWriteUtc = File.GetLastWriteTimeUtc(this.RulesPath);
        }
        catch (Exception ex)
        {
            this.Monitor.Log($"pc_rules.json okunamadı (mevcut ayarlar korundu): {ex.Message}", LogLevel.Warn);
        }

        try
        {
            string themeJson = File.ReadAllText(this.ThemePath);
            var parsedTheme = JsonSerializer.Deserialize<PcThemeConfig>(themeJson, JsonOptions);
            if (parsedTheme is not null)
                this.Theme = parsedTheme;
            this.LastThemeWriteUtc = File.GetLastWriteTimeUtc(this.ThemePath);
        }
        catch (Exception ex)
        {
            this.Monitor.Log($"pc_theme.json okunamadı (mevcut tema korundu): {ex.Message}", LogLevel.Warn);
        }

        this.ReloadTextures();
        this.LastAssetsWriteUtc = this.GetLatestAssetWriteUtc();

        this.Reloaded?.Invoke();

        if (notifyUser)
        {
            this.Monitor.Log("ValleyPC Hot-Reload completed (pc_rules.json, pc_theme.json, textures).", LogLevel.Info);
            if (Context.IsWorldReady)
                Game1.addHUDMessage(new HUDMessage(
                    Loc.IsTurkish ? "VadiPC ayarları ve teması anında yenilendi!" : "ValleyPC settings & theme reloaded!",
                    HUDMessage.achievement_type));
        }
    }

    public void SaveTheme()
    {
        try
        {
            string json = JsonSerializer.Serialize(this.Theme, JsonOptions);
            File.WriteAllText(this.ThemePath, json);
            this.LastThemeWriteUtc = File.GetLastWriteTimeUtc(this.ThemePath);
            this.Reloaded?.Invoke();
        }
        catch (Exception ex)
        {
            this.Monitor.Log($"pc_theme.json kaydedilemedi: {ex.Message}", LogLevel.Warn);
        }
    }

    public Texture2D? GetActiveWallpaper()
    {
        if (this.Wallpapers.TryGetValue(this.Theme.Wallpaper, out var tex))
            return tex;
        return this.Wallpapers.Values.FirstOrDefault();
    }

    private void EnsureDefaultConfigFiles()
    {
        if (!File.Exists(this.RulesPath))
        {
            File.WriteAllText(this.RulesPath, JsonSerializer.Serialize(new PcRulesConfig(), JsonOptions));
        }

        if (!File.Exists(this.ThemePath))
        {
            File.WriteAllText(this.ThemePath, JsonSerializer.Serialize(new PcThemeConfig(), JsonOptions));
        }
    }

    private void ReloadTextures()
    {
        if (Game1.graphics?.GraphicsDevice is null)
            return;

        string iconsPath = Path.Combine(this.AssetsDir, "ui_icons.png");
        if (File.Exists(iconsPath))
        {
            try
            {
                using var stream = new FileStream(iconsPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                var nextTex = Texture2D.FromStream(Game1.graphics.GraphicsDevice, stream);
                this.IconsTexture?.Dispose();
                this.IconsTexture = nextTex;
            }
            catch (Exception ex)
            {
                this.Monitor.Log($"ui_icons.png yüklenemedi: {ex.Message}", LogLevel.Warn);
            }
        }

        string wpDir = Path.Combine(this.AssetsDir, "wallpapers");
        if (Directory.Exists(wpDir))
        {
            var fresh = new Dictionary<string, Texture2D>(StringComparer.OrdinalIgnoreCase);
            foreach (string file in Directory.GetFiles(wpDir, "*.png"))
            {
                string key = Path.GetFileNameWithoutExtension(file);
                try
                {
                    using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                    fresh[key] = Texture2D.FromStream(Game1.graphics.GraphicsDevice, stream);
                }
                catch (Exception ex)
                {
                    this.Monitor.Log($"Duvar kağıdı yüklenemedi ({key}): {ex.Message}", LogLevel.Warn);
                }
            }

            if (fresh.Count > 0)
            {
                foreach (var old in this.Wallpapers.Values)
                    old.Dispose();
                this.Wallpapers.Clear();
                foreach (var kv in fresh)
                    this.Wallpapers[kv.Key] = kv.Value;
            }
        }
    }

    private DateTime GetLatestAssetWriteUtc()
    {
        DateTime latest = DateTime.MinValue;
        if (!Directory.Exists(this.AssetsDir))
            return latest;

        foreach (string file in Directory.EnumerateFiles(this.AssetsDir, "*.png", SearchOption.AllDirectories))
        {
            DateTime t = File.GetLastWriteTimeUtc(file);
            if (t > latest)
                latest = t;
        }
        return latest;
    }

    public void Dispose()
    {
        this.IconsTexture?.Dispose();
        this.IconsTexture = null;
        foreach (var tex in this.Wallpapers.Values)
            tex.Dispose();
        this.Wallpapers.Clear();
    }
}
