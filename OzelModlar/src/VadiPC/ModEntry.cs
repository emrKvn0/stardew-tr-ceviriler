using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewValley;
using StardewValley.Menus;
using StardewValley.Objects;
using VadiPC.Config;
using VadiPC.Services;
using VadiPC.UI;

namespace VadiPC;

public interface IGenericModConfigMenuApi
{
    void Register(IManifest mod, Action reset, Action save, bool titleScreenOnly = false);
    void AddBoolOption(IManifest mod, Func<bool> getValue, Action<bool> setValue, Func<string> name, Func<string>? tooltip = null, string? fieldId = null);
    void AddKeybind(IManifest mod, Func<SButton> getValue, Action<SButton> setValue, Func<string> name, Func<string>? tooltip = null, string? fieldId = null);
}

public sealed class ModEntry : Mod
{
    private const string DesktopQualifiedId = "(F)VadiPC_Desktop";
    private const string LaptopQualifiedId = "(F)VadiPC_Laptop";
    private const string MaruIntroMailId = "Local.VadiPC_MaruIntro";

    private ModConfig Config = new();
    private HotReloadManager HotReload = null!;
    private SaveStateService SaveService = null!;
    private BankService BankService = null!;
    private ShopScannerService MarketService = null!;
    private FarmInventoryService FarmService = null!;
    private StockMarketService BorsaService = null!;
    private CropProfitService CropProfitService = null!;
    private SocialRadarService SocialRadarService = null!;
    private MailNoteService MailNoteService = null!;

    private bool IntroSkippedThisSession;
    private bool PendingScreenshot;

    public override void Entry(IModHelper helper)
    {
        Loc.Init(helper.Translation);
        this.Config = helper.ReadConfig<ModConfig>();
        this.HotReload = new HotReloadManager(helper.DirectoryPath, this.Monitor);
        this.SaveService = new SaveStateService(helper, this.Monitor);
        this.BankService = new BankService(this.SaveService, this.HotReload);
        this.MarketService = new ShopScannerService(this.SaveService, this.HotReload, this.Monitor);
        this.FarmService = new FarmInventoryService(this.HotReload, this.MarketService);
        this.BorsaService = new StockMarketService(this.SaveService, this.HotReload);
        this.CropProfitService = new CropProfitService(this.MarketService);
        this.SocialRadarService = new SocialRadarService();
        this.MailNoteService = new MailNoteService(this.SaveService);

        helper.Events.GameLoop.GameLaunched += this.OnGameLaunched;
        helper.Events.GameLoop.SaveLoaded += this.OnSaveLoaded;
        helper.Events.GameLoop.DayStarted += this.OnDayStarted;
        helper.Events.GameLoop.UpdateTicked += this.OnUpdateTicked;
        helper.Events.Display.Rendered += this.OnRendered;
        helper.Events.Input.ButtonPressed += this.OnButtonPressed;

        helper.ConsoleCommands.Add("vadipc_open", "Opens the ValleyOS computer UI.", (_, _) => this.OpenVadiOs());
        helper.ConsoleCommands.Add("vadipc_give", "Adds Desktop & Laptop computers to inventory.", (_, _) => this.GiveComputersToPlayer());
        helper.ConsoleCommands.Add("vadipc_money", "Adds test gold to wallet. Usage: vadipc_money [amount]", this.CmdGiveMoney);
        helper.ConsoleCommands.Add("vadipc_reload", "Hot-reloads pc_rules.json, pc_theme.json, and textures.", (_, _) => this.HotReload.ReloadAll(notifyUser: true));
        helper.ConsoleCommands.Add("vadipc_nextday_sim", "Simulates next day for Bank, Market, Stocks & Mail.", (_, _) => this.SimulateNextDay());
        helper.ConsoleCommands.Add("vadipc_maru_mail", "Delivers Maru's computer announcement letter to your mailbox immediately.", (_, _) => this.DeliverMaruLetter(force: true));
    }

    private void OnGameLaunched(object? sender, GameLaunchedEventArgs e)
    {
        this.HotReload.Initialize();

        var gmcm = this.Helper.ModRegistry.GetApi<IGenericModConfigMenuApi>("spacechase0.GenericModConfigMenu");
        if (gmcm is not null)
        {
            gmcm.Register(
                mod: this.ModManifest,
                reset: () => this.Config = new ModConfig(),
                save: () => this.Helper.WriteConfig(this.Config));

            gmcm.AddKeybind(
                this.ModManifest,
                () => this.Config.OpenPcKey,
                val => this.Config.OpenPcKey = val,
                () => Loc.Get("gmcm.openkey"));

            gmcm.AddKeybind(
                this.ModManifest,
                () => this.Config.HotReloadKey,
                val => this.Config.HotReloadKey = val,
                () => Loc.Get("gmcm.reloadkey"));

            gmcm.AddBoolOption(
                this.ModManifest,
                () => this.Config.AutoHotReloadFiles,
                val => this.Config.AutoHotReloadFiles = val,
                () => Loc.Get("gmcm.autoreload"));

            gmcm.AddBoolOption(
                this.ModManifest,
                () => this.Config.DevMode,
                val => this.Config.DevMode = val,
                () => Loc.Get("gmcm.devmode"));
        }
    }

    private void OnSaveLoaded(object? sender, SaveLoadedEventArgs e)
    {
        this.SaveService.Load();
        this.BorsaService.EnsureInitialized();
        this.MailNoteService.EnsureWelcomeMail();
        // Sonradan eklenen mevcut save'lerde (3. gün ve sonrası) Maru'nun mektubu ilk yüklemede posta kutusuna düşsün
        if (Game1.Date.TotalDays >= 3)
            this.DeliverMaruLetter(force: false);
        this.Monitor.Log($"ValleyPC ready (DevMode={this.Config.DevMode}). Use '{this.Config.OpenPcKey}' or right-click a placed computer.", LogLevel.Info);
    }

    private void OnDayStarted(object? sender, DayStartedEventArgs e)
    {
        int today = Game1.Date.TotalDays;
        var bankNotes = this.BankService.ProcessNewDay(today, forceSim: false);
        int arrivedCargo = this.MarketService.ProcessArrivingCargo(today, forceSim: false);
        var flashDeals = this.MarketService.RollNewDailyFlashDeals(today, forceNew: false);
        this.BorsaService.ProcessNewDay(today, forceSim: false);
        this.MailNoteService.ProcessDailyMails(today, bankNotes, arrivedCargo, this.SaveService.State.DailyBorsaNews, flashDeals, forceSim: false);

        if (today >= 3)
            this.DeliverMaruLetter(force: false);

        foreach (string note in bankNotes)
            Game1.addHUDMessage(new HUDMessage(note, HUDMessage.achievement_type));

        if (arrivedCargo > 0)
            Game1.addHUDMessage(new HUDMessage(
                Loc.IsTurkish
                    ? $"VadiMarket kargonuz geldi ({arrivedCargo} adet)! Bilgisayardan teslim alabilirsiniz."
                    : $"Your ValleyMarket cargo arrived ({arrivedCargo} items)! Claim it on your computer.",
                HUDMessage.achievement_type));
    }

    private void DeliverMaruLetter(bool force)
    {
        if (!Context.IsWorldReady || Game1.player is null)
            return;

        if (!force && Game1.player.hasOrWillReceiveMail(MaruIntroMailId))
            return;

        if (force)
            Game1.player.mailReceived.Remove(MaruIntroMailId);

        if (!Game1.player.mailbox.Contains(MaruIntroMailId))
        {
            Game1.player.mailbox.Add(MaruIntroMailId);
            if (force)
                Game1.addHUDMessage(new HUDMessage(
                    Loc.IsTurkish ? "Maru'nun mektubu posta kutuna bırakıldı!" : "Maru's letter delivered to your mailbox!",
                    HUDMessage.achievement_type));
        }
    }

    private void OnRendered(object? sender, RenderedEventArgs e)
    {
        if (!this.PendingScreenshot)
            return;

        this.PendingScreenshot = false;
        try
        {
            // Önce aktif SpriteBatch'i flush et ki VadiOsMenu arayüzü render target'a/backbuffer'a yazılsın!
            e.SpriteBatch.End();

            GraphicsDevice gd = Game1.graphics.GraphicsDevice;
            var prevTargets = gd.GetRenderTargets();
            string outDir = Path.Combine(Constants.GamePath, "VadiPC_Project", "screenshots");
            Directory.CreateDirectory(outDir);
            string fileName = $"valleyos_{DateTime.Now:yyyyMMdd_HHmmss_fff}.png";
            string fullPath = Path.Combine(outDir, fileName);

            int w = gd.PresentationParameters.BackBufferWidth;
            int h = gd.PresentationParameters.BackBufferHeight;

            // Dünya (screen) + HUD (uiScreen) + açık ValleyOS menüsünü doğrudan 1080p RenderTarget'a çizip kaydet!
            using var composite = new RenderTarget2D(gd, w, h);
            gd.SetRenderTarget(composite);
            gd.Clear(Color.Black);

            using var sb = new SpriteBatch(gd);
            sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp);
            if (Game1.game1?.screen is not null)
                sb.Draw(Game1.game1.screen, new Rectangle(0, 0, w, h), Color.White);
            if (Game1.game1?.uiScreen is not null)
                sb.Draw(Game1.game1.uiScreen, new Rectangle(0, 0, w, h), Color.White);
            if (Game1.activeClickableMenu is VadiOsMenu activeOs)
                activeOs.draw(sb);
            sb.End();

            gd.SetRenderTargets(prevTargets);
            using (var fs = File.Create(fullPath))
                composite.SaveAsPng(fs, w, h);

            e.SpriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp);

            Game1.playSound("smallSelect");
            this.Monitor.Log($"Screenshot saved: {fullPath}", LogLevel.Info);
            if (Game1.activeClickableMenu is VadiOsMenu menu)
                menu.ShowToast($"Screenshot saved: {fileName}", true);
            else
                Game1.addHUDMessage(new HUDMessage($"Screenshot saved: {fileName}", HUDMessage.achievement_type));
        }
        catch (Exception ex)
        {
            this.Monitor.Log($"Screenshot failed: {ex.Message}", LogLevel.Warn);
            try { e.SpriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp); } catch { }
        }
    }

    private void OnUpdateTicked(object? sender, UpdateTickedEventArgs e)
    {
        // Dev modda açılış logosunu otomatik geç (SkipIntro)
        if (!this.IntroSkippedThisSession &&
            this.Config.DevMode &&
            this.Config.SkipIntroInDevMode &&
            Game1.activeClickableMenu is TitleMenu titleMenu)
        {
            this.IntroSkippedThisSession = true;
            try
            {
                titleMenu.skipToTitleButtons();
            }
            catch
            {
                // Sessizce geç
            }
        }

        // Her 30 tickte (~0.5 sn) JSON/PNG değişikliği kontrolü
        if (this.Config.AutoHotReloadFiles && e.IsMultipleOf(30))
        {
            this.HotReload.PollForChanges();
        }
    }

    private void OnButtonPressed(object? sender, ButtonPressedEventArgs e)
    {
        if (!Context.IsWorldReady)
            return;

        // Dev modda F9 ile doğrudan OpenGL backbuffer'dan jilet gibi 1080p PNG ekran görüntüsü al
        if (this.Config.DevMode && e.Button == SButton.F9)
        {
            this.PendingScreenshot = true;
            this.Helper.Input.Suppress(e.Button);
            return;
        }

        // Hot-Reload tuşu (açık menü varken bile çalışır!)
        if (e.Button == this.Config.HotReloadKey && this.Config.HotReloadKey != SButton.None)
        {
            this.HotReload.ReloadAll(notifyUser: true);
            this.Helper.Input.Suppress(e.Button);
            return;
        }

        if (!Context.IsPlayerFree)
            return;

        // Hızlı açma kısayolu
        if (e.Button == this.Config.OpenPcKey && this.Config.OpenPcKey != SButton.None)
        {
            this.OpenVadiOs();
            this.Helper.Input.Suppress(e.Button);
            return;
        }

        // Eve/dünyaya yerleştirilmiş VadiPC mobilyasına sağ tıklama
        if (e.Button.IsActionButton())
        {
            Vector2 tile = e.Cursor.GrabTile;
            if (this.IsVadiPcAtTile(Game1.currentLocation, tile) ||
                this.IsVadiPcAtTile(Game1.currentLocation, e.Cursor.Tile))
            {
                this.Helper.Input.Suppress(e.Button);
                this.OpenVadiOs();
            }
        }
    }

    private bool IsVadiPcAtTile(GameLocation? location, Vector2 tile)
    {
        if (location is null)
            return false;

        // 1. Doğrudan o karedeki mobilya
        Furniture? furn = location.GetFurnitureAt(tile);
        if (IsVadiPcFurniture(furn))
            return true;

        // 2. Bir masanın üstüne konmuş Laptop (heldObject) veya 2x2 Desktop'un üst görsel satırı
        foreach (var f in location.furniture)
        {
            if (f is null)
                continue;

            if (IsVadiPcFurniture(f))
            {
                Rectangle bb = f.boundingBox.Value;
                // Masaüstü PC'nin monitörü bounding box'ın 1 kare yukarısına taştığı için üst kareye tıklamayı da yakala
                Rectangle visualTiles = new(
                    bb.X / Game1.tileSize,
                    (bb.Y / Game1.tileSize) - 1,
                    Math.Max(1, bb.Width / Game1.tileSize),
                    Math.Max(1, bb.Height / Game1.tileSize) + 1);
                if (visualTiles.Contains((int)tile.X, (int)tile.Y))
                    return true;
            }

            if (f.heldObject.Value is Furniture heldFurn && IsVadiPcFurniture(heldFurn))
            {
                Rectangle bb = f.boundingBox.Value;
                Rectangle tableTiles = new(
                    bb.X / Game1.tileSize,
                    (bb.Y / Game1.tileSize) - 1,
                    Math.Max(1, bb.Width / Game1.tileSize),
                    Math.Max(1, bb.Height / Game1.tileSize) + 1);
                if (tableTiles.Contains((int)tile.X, (int)tile.Y))
                    return true;
            }
        }

        return false;
    }

    private static bool IsVadiPcFurniture(Furniture? furniture)
    {
        if (furniture is null)
            return false;
        string qid = furniture.QualifiedItemId ?? "";
        string id = furniture.ItemId ?? "";
        return qid.Equals(DesktopQualifiedId, StringComparison.OrdinalIgnoreCase)
            || qid.Equals(LaptopQualifiedId, StringComparison.OrdinalIgnoreCase)
            || id.Equals("VadiPC_Desktop", StringComparison.OrdinalIgnoreCase)
            || id.Equals("VadiPC_Laptop", StringComparison.OrdinalIgnoreCase);
    }

    private void OpenVadiOs()
    {
        if (!Context.IsWorldReady)
        {
            this.Monitor.Log("Önce bir save dosyası yüklemelisin.", LogLevel.Warn);
            return;
        }

        Game1.activeClickableMenu = new VadiOsMenu(
            this.HotReload,
            this.Config,
            this.MarketService,
            this.BankService,
            this.FarmService,
            this.BorsaService,
            this.CropProfitService,
            this.SocialRadarService,
            this.MailNoteService,
            this.SaveService,
            this.DevGiveMoney,
            this.GiveComputersToPlayer,
            this.SimulateNextDay);
    }

    private void GiveComputersToPlayer()
    {
        if (!Context.IsWorldReady)
        {
            this.Monitor.Log("Önce bir save dosyası yüklemelisin.", LogLevel.Warn);
            return;
        }

        var desktop = ItemRegistry.Create(DesktopQualifiedId, 1);
        var laptop = ItemRegistry.Create(LaptopQualifiedId, 1);

        if (desktop is not null)
            Game1.player.addItemByMenuIfNecessary(desktop);
        if (laptop is not null)
            Game1.player.addItemByMenuIfNecessary(laptop);

        Game1.addHUDMessage(new HUDMessage(
            Loc.IsTurkish ? "Envantere VadiPC Masaüstü ve Laptop eklendi!" : "Added ValleyPC Desktop & Laptop to inventory!",
            HUDMessage.achievement_type));
    }

    private void CmdGiveMoney(string command, string[] args)
    {
        if (!Context.IsWorldReady)
        {
            this.Monitor.Log("Load a save first.", LogLevel.Warn);
            return;
        }

        int amount = 10_000_000;
        if (args.Length > 0 && int.TryParse(args[0], out int parsed) && parsed > 0)
            amount = parsed;

        Game1.player.Money = (int)Math.Min((long)Game1.player.Money + amount, 999_999_999L);
        Game1.addHUDMessage(new HUDMessage(
            Loc.IsTurkish ? $"Test altını eklendi: +{Loc.FormatGold(amount)}" : $"Test gold added: +{Loc.FormatGold(amount)}",
            HUDMessage.achievement_type));
    }

    private void DevGiveMoney()
    {
        Game1.player.Money = (int)Math.Min((long)Game1.player.Money + 10_000_000L, 999_999_999L);
        if (Game1.activeClickableMenu is VadiOsMenu menu)
            menu.ShowToast(Loc.IsTurkish ? "+10.000.000g test altını cüzdana eklendi!" : "+10,000,000g test gold added to wallet!", true);
    }

    private void SimulateNextDay()
    {
        if (!Context.IsWorldReady)
            return;

        int nextDay = Game1.Date.TotalDays + 1;
        var notes = this.BankService.ProcessNewDay(nextDay, forceSim: true);
        int cargo = this.MarketService.ProcessArrivingCargo(nextDay, forceSim: true);
        var flashDeals = this.MarketService.RollNewDailyFlashDeals(nextDay, forceNew: true);
        this.BorsaService.ProcessNewDay(nextDay, forceSim: true);
        this.MailNoteService.ProcessDailyMails(nextDay, notes, cargo, this.SaveService.State.DailyBorsaNews, flashDeals, forceSim: true);

        string msg = Loc.IsTurkish
            ? (cargo > 0
                ? $"Ertesi gün simüle edildi! {cargo} kargo, yeni fırsatlar, VadiBorsa ve VadiMail güncellendi."
                : "Ertesi gün simüle edildi (Faiz, Fırsatlar, VadiBorsa ve VadiMail güncellendi!).")
            : (cargo > 0
                ? $"Next day simulated! {cargo} cargo arrived; Flash Deals, Stocks & Mail updated."
                : "Next day simulated (Interest, Flash Deals, Stocks & Mail updated!).");

        if (Game1.activeClickableMenu is VadiOsMenu menu)
            menu.ShowToast(msg, true);
        else
            Game1.addHUDMessage(new HUDMessage(msg, HUDMessage.achievement_type));
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            this.HotReload?.Dispose();
        base.Dispose(disposing);
    }
}
