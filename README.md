# Stardew Valley Mod Türkçe Çevirileri & Özel Modlar

Stardew Valley 1.6 mod paketi için tüm `tr.json` ve özel Türkçe çeviri dosyalarının tam yedeği (**137 dosya**, **92 mod/modül**), kendi geliştirdiğimiz **8 özel SMAPI modu** ve yamalanan mevcut mod düzeltmeleri.

## Kurulum (Modlar Güncellendiğinde Geri Yükleme)
1. **Türkçe Çeviriler + Yamalar:** PowerShell ile `.\kur.ps1` çalıştırın (veya `Mods` klasörünü oyunun `Stardew Valley\Mods` klasörüne kopyalayıp **"Hedefteki dosyaları değiştir"** deyin).
2. **Özel Modlar:** `OzelModlar` klasöründeki tek tek `.zip` dosyalarını (veya hepsini tek seferde kurmak için `OzelModlar/OzelModlar-Tumu.zip`) doğrudan `Stardew Valley\Mods` klasörüne çıkarın.

## Bize Ait Özel Modlar (`OzelModlar/`)

Tüm özel modların derlenmiş ve kuruluma hazır `.zip` paketleri `OzelModlar/` altında, açık C# kaynak kodları ise `OzelModlar/src/` altındadır.

| Mod Adı | Sürüm | UniqueID | Zip Paketi | Açıklama |
| :--- | :--- | :--- | :--- | :--- |
| Canlı Sular (Living Waters) | `1.1.0` | `Local.LivingWaters` | `OzelModlar/LivingWaters.zip` | Sulara balık salma, canlı balık popülasyonu/üreme/göç sistemi, `LivingWatersLogs` kalıcı denetim günlüğü, HUD & Su Günlüğü ve **Visible Fish** canlı Harmony entegrasyonu (`shekurika.WaterFish` opsiyonel). |
| Live State Exporter | `1.4.0` | `Local.LiveStateExporter` | `OzelModlar/LiveStateExporter.zip` | Save dosyalarına dokunmadan güncel oyun durumunu (`live_summary.md`, `live_chests.md`, `live_cc.md`, `live_social.md`, `live_fish.md`, `live_world.md`) kurallı ve önbellekli dışa aktarır (`advisor_rules.json` dahil). |
| Native Stardew Cursor | `1.0.0` | `Local.NativeStardewCursor` | `OzelModlar/NativeStardewCursor.zip` | Stardew'un tüm dünya/menü imleçlerini gerçek monitör yenileme hızında (ör. 300Hz) yerel OS donanım imleci olarak sıfır gecikmeyle çizer. |
| Happy Birthday Cache Lag Fix | `1.0.0` | `Local.HappyBirthdayLagFix` | `OzelModlar/HappyBirthdayLagFix.zip` | `Happy Birthday` modunun Content Patcher hediye token'larını günde 1 kez önbellekleyerek her 10 oyun dakikasında bir tüm mod asset önbelleğinin sıfırlanmasını ve FPS droplarını önler. |
| Mute On Focus Loss | `1.0.0` | `Antigravity.MuteOnFocusLoss` | `OzelModlar/MuteOnFocusLoss.zip` | Alt-Tab yapıldığında (pencere odak kaybettiğinde) tüm oyun seslerini ve müziği otomatik susturur, geri dönünce eski seviyesine getirir. |
| Luck Tooltip Enhancer | `1.0.0` | `Local.LuckTooltipEnhancer` | `OzelModlar/LuckTooltipEnhancer.zip` | **UI Info Suite 2 Alternative** (`DazUki.UIInfoSuite2Alt` gerekli) şans ikonuna 0–100% şans yüzdesi, kesin değer ve min/max aralığı ekler. |
| Wear More Rings UI Text Fit Fix | `1.0.0` | `Local.WearMoreRingsUIFix` | `OzelModlar/WearMoreRingsUIFix.zip` | Genişletilmiş yüzük slotlarıyla (`bcmpinc.WearMoreRings`, örn. 12 yüzük) envanter ekranındaki sağ bilgi satırlarının (çiftlik adı, para, gelir, Türkçe uzun tarih) yüzüklerin ve sağ üst ikonların üstüne binmesini / sağdan kesilmesini önler. |
| ValleyPC (ValleyOS) | `2.1.1` | `Local.VadiPC` / `Local.VadiPC.CP` | `OzelModlar/VadiPC.zip` | Eve yerleştirilebilen Masaüstü & Dizüstü bilgisayarlarla çalışan tam kapsamlı **ValleyOS** sistemi: VadiMarket (kargo, indirim, Pierre tarzı tohum/ürün tooltip'i, `F1` Lookup Anything uyumu), VadiBank, VadiBorsa, Çiftlik & Stok Monitörü, Köylü Takipçisi, Balık Radarı, E-Posta, Notlar, Müzik Çalar ve Arcade (`[CP] VadiPC` dâhil, [Nexus:56324](https://www.nexusmods.com/stardewvalley/mods/56324)). |

- Toplu kurulum paketi: `OzelModlar/OzelModlar-Tumu.zip` (8 özel modun tamamı — `VadiPC` + `[CP] VadiPC` dâhil).

## Değiştirilen / Yamalanan Mevcut Modlar (`DegistirilenModlar/`)

Bu yamalar hem tekil `.zip` olarak `DegistirilenModlar/` altında hem de `kur.ps1` ile otomatik uygulanacak şekilde `Mods/` altında yer alır:

| Mod Adı | Sürüm | Nexus ID | Zip Paketi | Yapılan Değişiklik |
| :--- | :--- | :--- | :--- | :--- |
| Ridgeside Village (CP) | `2.5.17` | [7286](https://www.nexusmods.com/stardewvalley/mods/7286) | `DegistirilenModlar/RidgesideVillage-SOStrings-Fix.zip` | `Data/SpecialOrders/SOStrings.json` içindeki dinamik `ShirtNameFromId` blokları ayrılarak özel sipariş metinlerinin save yüklenmeden önce Türkçe yüklenmesi sağlandı. |
| (CP) I Fixed Him - Shane | `1.4.0` | [21660](https://www.nexusmods.com/stardewvalley/mods/21660) | `DegistirilenModlar/IFixedHimShane-TR-Fix.zip` | Doğrudan JSON içi Türkçe çeviriler + `MarriageDialogue.json` ve `MissingMarriageDialogue.json` içindeki eksik tırnak (JSON sözdizimi) hatalarının düzeltilmesi. |

> **Not (`Visible Fish` hakkında):** `VisibleFish` (`shekurika.WaterFish` v0.4.2) modunun kendi DLL/asset dosyaları orijinal haliyle bırakılmıştır; sudaki balık davranışı üzerindeki tüm değişikliklerimiz **Canlı Sular (`LivingWaters.zip`)** modunun içindeki `VisibleFishBridge.cs` Harmony köprüsü aracılığıyla çalışma zamanında uygulanır.

## Çevirilerin Uyumlu Olduğu Mod Sürümleri

| Mod Adı | Sürüm | Nexus ID | UniqueID | Çeviri Yolu |
| :--- | :--- | :--- | :--- | :--- |
| [CP] Additional Farm Cave | `4.0` | [14109](https://www.nexusmods.com/stardewvalley/mods/14109) | `Tikamin557.CP.AdditionalFarmCave` | `Additional Farm Cave/[CP] Additional Farm Cave/i18n/tr.json` |
| [CP] Better Junimos Config Wizard | `3.2.0` | - | `ceruleandeep.BetterJunimos.CP` | `[CP] Better Junimos Config Wizard/i18n/tr.json` |
| [CP] Clint Reforged | `1.2.1` | [18345](https://www.nexusmods.com/stardewvalley/mods/18345) | `SoftPandaBoi.ClintReforged` | `[CP] Clint Reforged/i18n/tr.json` |
| [CP] I Fixed Him - Shane Dialogue Consistency | `1.4.0` | [21660](https://www.nexusmods.com/stardewvalley/mods/21660) | `joiinks.IFixedHim` | `[CP] I Fixed Him Shane Mod` (8 dosya) |
| [CP] Skip or Socialize | `0.1.0` | [42940](https://www.nexusmods.com/stardewvalley/mods/42940) | `dylanjames.skiporsocialize.cp` | `[CP] Skip or Socialize/i18n/tr.json` |
| [MFM] More New Fish | `1.0.0` | - | `MNFLetters` | `[MFM] New Fish/i18n/tr.json` |
| [NPC] Rodney O'Brien | `3.3.1` | [13437](https://www.nexusmods.com/stardewvalley/mods/13437) | `TheFrenchDodo.RodneyOBrien` | `[CP] Rodney O'Brien/i18n/tr.json` |
| Automate | `2.6.1` | [1063](https://www.nexusmods.com/stardewvalley/mods/1063) | `Pathoschild.Automate` | `Automate/i18n/tr.json` |
| Better Crafting | `2.18.0` | - | `leclair.bettercrafting` | `BetterCrafting/i18n/tr.json` |
| Better Junimos | `3.2.0` | [2221](https://www.nexusmods.com/stardewvalley/mods/2221) | `hawkfalcon.BetterJunimos` | `BetterJunimos/i18n/tr.json` |
| Better Ranching | `2.0.5` | [859](https://www.nexusmods.com/stardewvalley/mods/859) | `BetterRanching` | `BetterRanching/i18n/tr.json` |
| Bigger Backpack | `7.3` | [1845](https://www.nexusmods.com/stardewvalley/mods/1845) | `spacechase0.BiggerBackpack` | `BiggerBackpack/i18n/tr.json` |
| Buildable Ginger Island Farm | `1.1.7` | [20600](https://www.nexusmods.com/stardewvalley/mods/20600) | `mouahrara.BuildableGingerIslandFarm` | `Buildable Ginger Island Farm/i18n/tr.json` |
| Chests Anywhere | `1.30.1` | [518](https://www.nexusmods.com/stardewvalley/mods/518) | `Pathoschild.ChestsAnywhere` | `ChestsAnywhere/i18n/tr.json` |
| Community Center | `1.3.2` | [6966](https://www.nexusmods.com/stardewvalley/mods/6966) | `LemurKat.CommunityCenter.CP` | `[CP] Community Center/i18n/tr.json` |
| Convenient Inventory | `1.6.1` | [10384](https://www.nexusmods.com/stardewvalley/mods/10384) | `gaussfire.ConvenientInventory` | `ConvenientInventory/i18n/tr.json` |
| Cornucopia - More Crops | `1.7.0` | - | `Cornucopia.MoreCrops` | `[CP] Cornucopia More Crops/i18n/tr.json` |
| Cornucopia - More Flowers | `1.5.7` | - | `Cornucopia.MoreFlowers` | `[CP] Cornucopia More Flowers/i18n/tr.json` |
| Customizable Slime Hutch | `1.1.2` | [45529](https://www.nexusmods.com/stardewvalley/mods/45529) | `JennaJuffuffles.CustomSlimeShed` | `Customizable Slime Hutch/[CP] Customizable Slime Hutch/i18n/tr.json` |
| Cuter Slimes Refreshed | `1.2.8` | [21889](https://www.nexusmods.com/stardewvalley/mods/21889) | `jennajuffuffles.CuterSlimesRefreshed` | `Cuter Slimes Refreshed/[CP] Cuter Slimes Refreshed/i18n/tr.json` |
| Data Layers | `1.23.0` | [1691](https://www.nexusmods.com/stardewvalley/mods/1691) | `Pathoschild.DataLayers` | `DataLayers/i18n/tr.json` |
| Deluxe Journal | `1.4.0` | [11436](https://www.nexusmods.com/stardewvalley/mods/11436) | `MolsonCAD.DeluxeJournal` | `DeluxeJournal/i18n/tr.json` |
| Destroyable Bushes | `1.5.2` | [6304](https://www.nexusmods.com/stardewvalley/mods/6304) | `Esca.DestroyableBushes` | `DestroyableBushes/i18n/tr.json` |
| Downhill Project | `1.0.16` | [32872](https://www.nexusmods.com/stardewvalley/mods/32872) | `DH.Kiyuga.Main` | `Downhill Project/[CP] Downhill Main/i18n/tr.json` |
| Downhill Project NPCs | `1.0.16` | [32872](https://www.nexusmods.com/stardewvalley/mods/32872) | `DH.Kiyuga.Characters` | `Downhill Project/[NPC] Downhill Characters/i18n/tr.json` |
| Downhill Reset | `1.0.16` | - | `DH.Kiyuga.TerrainReset` | `Downhill Project/[C#] Downhill Code/i18n/tr.json` |
| Dynamic Reflections | `4.0.1` | [12831](https://www.nexusmods.com/stardewvalley/mods/12831) | `PeacefulEnd.DynamicReflections` | `DynamicReflections/i18n/tr.json` |
| East Scarp: Barber Shop | `3.0.9` | - | `ES.BarberShop` | `East Scarp REMASTERED/ESBarberShop/i18n/tr.json` |
| East Scarp: C# | `3.0.9` | - | `atravita.EastScarp` | `East Scarp REMASTERED/East Scarp C#/i18n/tr.json` |
| East Scarp: Locations | `3.0.9` | - | `Lemurkat.EastScarp` | `East Scarp REMASTERED/East Scarp Core/i18n/tr.json` |
| Eli & Dylan | `1.4.4` | [13883](https://www.nexusmods.com/stardewvalley/mods/13883) | `TenebrousNova.EliDylan.CP` | `[NPC] Eli and Dylan/[CP] Eli and Dylan/i18n/tr.json` |
| Eli and Dylan Code | `1.4.4` | - | `atravita.NovaNPCTest` | `[NPC] Eli and Dylan/NovaNPCTest/i18n/tr.json` |
| ExtraMachineConfig | `1.18.1` | [22256](https://www.nexusmods.com/stardewvalley/mods/22256) | `selph.ExtraMachineConfig` | `ExtraMachineConfig/i18n/tr.json` |
| Farm Type Manager (FTM) | `1.26.1` | [3231](https://www.nexusmods.com/stardewvalley/mods/3231) | `Esca.FarmTypeManager` | `FarmTypeManager/i18n/tr.json` |
| Fast Animations | `1.16.2` | [1089](https://www.nexusmods.com/stardewvalley/mods/1089) | `Pathoschild.FastAnimations` | `FastAnimations/i18n/tr.json` |
| Frontier Farm | `1.15.11` | - | `flashshifter.FrontierFarm` | `Frontier Farm/[CP] Frontier Farm/i18n/tr.json` |
| Generic Mod Config Menu | `1.16.0` | [5098](https://www.nexusmods.com/stardewvalley/mods/5098) | `spacechase0.GenericModConfigMenu` | `GenericModConfigMenu/i18n/tr.json` |
| GI Extra locations - ContentPatcher | `1.5.1` | [42648](https://www.nexusmods.com/stardewvalley/mods/42648) | `mistyspring.GiEXredux` | `GI Extra Locations - Redux/[CP] GiEX redux/i18n/tr.json` |
| Happy Birthday en-US Translation Content Pack | `2.0.4` | [11148](https://www.nexusmods.com/stardewvalley/mods/11148) | `Omegasis.HappyBirthday.ContentPatcher.ContentPack.en-US` | `[CP] HappyBirthdayContentPack en-US` (38 dosya) |
| Harvest With Scythe | `7.5` | [2731](https://www.nexusmods.com/stardewvalley/mods/2731) | `bcmpinc.HarvestWithScythe` | `HarvestWithScythe/i18n/tr.json` |
| Integrated Minecarts (CP Component) | `4.6.0` | [11881](https://www.nexusmods.com/stardewvalley/mods/11881) | `jibb.minecarts` | `Integrated Minecarts/[CP] Integrated Minecarts/i18n/tr.json` |
| Item extensions | `1.16.0` | [20357](https://www.nexusmods.com/stardewvalley/mods/20357) | `mistyspring.ItemExtensions` | `ItemExtensions/i18n/tr.json` |
| ItsStardewTime | `1.0.2` | [43187](https://www.nexusmods.com/stardewvalley/mods/43187) | `Cabbose.Sage.TimeMaster.ItsStardewTime` | `ItsStardewTime/i18n/tr.json` |
| Leilani | `1.5.0` | [9375](https://www.nexusmods.com/stardewvalley/mods/9375) | `ZoeDoll.NPCLeilani` | `[NPC] Leilani/i18n/tr.json` |
| Livestock Bazaar | `1.8.1` | [29997](https://www.nexusmods.com/stardewvalley/mods/29997) | `mushymato.LivestockBazaar` | `LivestockBazaar/i18n/tr.json` |
| Lookup Anything | `1.55.0` | [541](https://www.nexusmods.com/stardewvalley/mods/541) | `Pathoschild.LookupAnything` | `LookupAnything/i18n/tr.json` |
| Lurking in the Dark | `3.0.11` | [10770](https://www.nexusmods.com/stardewvalley/mods/10770) | `7thAxis.LitD.CP` | `Lurking in the Dark/i18n/tr.json` |
| Machine Control Panel | `2.5.0` | [28261](https://www.nexusmods.com/stardewvalley/mods/28261) | `mushymato.MachineControlPanel` | `MachineControlPanel/i18n/tr.json` |
| Mapping Extensions and Extra Properties (MEEP) | `2.5.3` | [14493](https://www.nexusmods.com/stardewvalley/mods/14493) | `DecidedlyHuman.MappingExtensionsAndExtraProperties` | `MappingExtensionsAndExtraProperties/i18n/tr.json` |
| MistyCore | `1.1.0` | [41330](https://www.nexusmods.com/stardewvalley/mods/41330) | `mistyspring.mistycore` | `MistyCore/i18n/tr.json` |
| More Fish | `5.4.0` | [3578](https://www.nexusmods.com/stardewvalley/mods/3578) | `MoreFish` | `[CP] New Fish/i18n/tr.json` |
| MultiSave - Continued | `1.0.7` | [22953](https://www.nexusmods.com/stardewvalley/mods/22953) | `recon88.MultiSave` | `MultiSave/i18n/tr.json` |
| No Pam Enabling | `1.0.0` | [23080](https://www.nexusmods.com/stardewvalley/mods/23080) | `recon88.NoPamEnabling` | `[CP] No Pam Enabling/assets/i18n/tr.json` |
| Nora The Herpetologist | `2.9.2` | [18176](https://www.nexusmods.com/stardewvalley/mods/18176) | `Bagi.Nora.CP` | `[NPC] Nora the Herpetologist v.2.9.2 ESR/[CP] The Herpetologist/i18n/tr.json` |
| NPC Map Locations | `3.5.2` | [239](https://www.nexusmods.com/stardewvalley/mods/239) | `Bouhm.NPCMapLocations` | `NPCMapLocations/i18n/tr.json` |
| Passable Crops | `1.3.1` | [15223](https://www.nexusmods.com/stardewvalley/mods/15223) | `NCarigon.PassableCrops` | `PassableCrops/i18n/tr.json` |
| PredictReactionToGift | `1.0.5` | [28556](https://www.nexusmods.com/stardewvalley/mods/28556) | `YunHikari.PredictReactionToGift` | `PredictReactionToGift/i18n/tr.json` |
| Quest Helper | `0.4.1` | [41150](https://www.nexusmods.com/stardewvalley/mods/41150) | `aedenthorn.QuestHelper` | `QuestHelper/i18n/tr.json` |
| Relocate Buildings And Farm Animals | `1.0.3` | [20606](https://www.nexusmods.com/stardewvalley/mods/20606) | `mouahrara.RelocateBuildingsAndFarmAnimals` | `Relocate Buildings And Farm Animals/i18n/tr.json` |
| Remapping | `1.6.1` | [29049](https://www.nexusmods.com/stardewvalley/mods/29049) | `ReMapping.Vlgor` | `Remapping/i18n/tr.json` |
| Renamer | `1.0.0` | [47846](https://www.nexusmods.com/stardewvalley/mods/47846) | `irocendar.Renamer` | `Renamer/i18n/tr.json` |
| Ridgeside Village [Content Patcher component] | `2.5.17` | [7286](https://www.nexusmods.com/stardewvalley/mods/7286) | `Rafseazz.RSVCP` | `Ridgeside Village/[CP] Ridgeside Village/i18n/tr.json` |
| Ridgeside Village [Custom Companions component] | `2.5.17` | - | `Rafseazz.RSVCC` | `Ridgeside Village/[CC] Ridgeside Village/i18n/tr.json` |
| Ridgeside Village [SMAPI component] | `2.5.17` | - | `Rafseazz.RidgesideVillage` | `Ridgeside Village/RidgesideVillage/i18n/tr.json` |
| Ridgeside Village Seasonal Outfits | `1.1.3` | [18202](https://www.nexusmods.com/stardewvalley/mods/18202) | `Rafseazz.RSVSeasonalOutfits` | `[CP] RSV Seasonal Outfits/i18n/tr.json` |
| Seasonal Cute Characters | `6.1.4` | [5450](https://www.nexusmods.com/stardewvalley/mods/5450) | `Poltergeister.SeasonalCuteCharacters` | `[CP] Seasonal Cute Characters/i18n/tr.json` |
| Seasonal Mariner to Mermaid | `1.6.1` | [22799](https://www.nexusmods.com/stardewvalley/mods/22799) | `JennaJuffuffles.MarinerToMermaid` | `Seasonal Mariner To Mermaid/[CP] Seasonal Mariner To Mermaid/i18n/tr.json` |
| Sign Lock | `1.0.1` | [52538](https://www.nexusmods.com/stardewvalley/mods/52538) | `JennaJuffuffles.SignLock` | `Sign Lock/[SMAPI] Sign Lock/i18n/tr.json` |
| Sitting Restores Energy | `0.0.8` | [42891](https://www.nexusmods.com/stardewvalley/mods/42891) | `dylanjames.sittingrestoresenergy` | `SittingRestoresEnergy/i18n/tr.json` |
| Small Mods For Collections | `0.0.2` | [49704](https://www.nexusmods.com/stardewvalley/mods/49704) | `dylanjames.smallmods` | `SmallMods/i18n/tr.json` |
| Smart Building | `1.9.4` | [11158](https://www.nexusmods.com/stardewvalley/mods/11158) | `DecidedlyHuman.SmartBuilding` | `SmartBuilding/i18n/tr.json` |
| Social Page Order Redux | `1.3.1` | [23374](https://www.nexusmods.com/stardewvalley/mods/23374) | `FlyingTNT.SocialPageOrderRedux` | `SocialPageOrderRedux/i18n/tr.json` |
| Solarium at the Spa Revisited | `1.1.1` | [42636](https://www.nexusmods.com/stardewvalley/mods/42636) | `jennajuffuffles.SpaSolariumRevisited` | `Solarium at the Spa Revisited/[CP] Solarium at the Spa Revisited/i18n/tr.json` |
| SpaceCore | `1.28.4` | [1348](https://www.nexusmods.com/stardewvalley/mods/1348) | `spacechase0.SpaceCore` | `SpaceCore/i18n/tr.json` |
| Spouses React To Player Death | `1.1.0` | [7493](https://www.nexusmods.com/stardewvalley/mods/7493) | `CasualInvidia.SpousesReactToDeath` | `[CP] SpousesReactToDeath/i18n/tr.json` |
| Standardized Seed Sprites | `2.3.3` | [21305](https://www.nexusmods.com/stardewvalley/mods/21305) | `7eventy7.StandardizedSeedSprites` | `[CP] Standardized Seed Sprites/i18n/tr.json` |
| Stardew Valley Expanded | `1.15.11` | - | `FlashShifter.SVECode` | `Stardew Valley Expanded/Stardew Valley Expanded Code/i18n/tr.json` |
| Stardew Valley Expanded | `1.15.11` | - | `FlashShifter.StardewValleyExpandedCP` | `Stardew Valley Expanded/[CP] Stardew Valley Expanded/i18n/tr.json` |
| StardewHack | `7.4` | [3213](https://www.nexusmods.com/stardewvalley/mods/3213) | `bcmpinc.StardewHack` | `StardewHack/i18n/tr.json` |
| StardewUI | `0.6.4-unofficial-mushymato.1` | [43861](https://www.nexusmods.com/stardewvalley/mods/43861) | `focustense.StardewUI` | `StardewUI/i18n/tr.json` |
| Sword and Sorcery (SMAPI Component) | `2.3.10` | - | `KCC.SnS` | `Sword & Sorcery/[SMAPI] Sword & Sorcery/i18n/tr.json` |
| TDIT - Portraits for East Scarp | `1.0.3` | [48630](https://www.nexusmods.com/stardewvalley/mods/48630) | `DolphINaF.ESPortraits` | `TDIT - Portraits for East Scarp/i18n/tr.json` |
| TDIT - Portraits for Extras | `1.4.1` | [35358](https://www.nexusmods.com/stardewvalley/mods/35358) | `DolphINaF.ExtraPortraits` | `TDIT - Portraits for Extras/[CP] Portraits for Extras/i18n/tr.json` |
| TDIT - Portraits for Vendors | `1.10.4` | [20414](https://www.nexusmods.com/stardewvalley/mods/20414) | `DolphINaF.VendorPortraits` | `TDIT - Portraits for Vendors/i18n/tr.json` |
| Tiny Totem Statue Obelisks | `2.2.1` | [23118](https://www.nexusmods.com/stardewvalley/mods/23118) | `JennaJuffuffles.Obelisk` | `Tiny Totem Statue Obelisks/[CP] Tiny Totem Statue Obelisks/i18n/tr.json` |
| Tractor Mod | `4.24.4` | [1401](https://www.nexusmods.com/stardewvalley/mods/1401) | `Pathoschild.TractorMod` | `TractorMod/i18n/tr.json` |
| TrinketTinker | `1.9.3` | [29073](https://www.nexusmods.com/stardewvalley/mods/29073) | `mushymato.TrinketTinker` | `TrinketTinker/i18n/tr.json` |
| UI Info Suite 2 Alternative | `2.9.3` | [43127](https://www.nexusmods.com/stardewvalley/mods/43127) | `DazUki.UIInfoSuite2Alt` | `UIInfoSuite2Alt/i18n/tr.json` |
| Unlockable Bundles | `4.3.1` | - | `DLX.Bundles` | `Unlockable Bundles/i18n/tr.json` |
| Wear More Rings | `7.9` | [3214](https://www.nexusmods.com/stardewvalley/mods/3214) | `bcmpinc.WearMoreRings` | `WearMoreRings/i18n/tr.json` |
| What Does Trash Bear Want | `1.0.1` | [28577](https://www.nexusmods.com/stardewvalley/mods/28577) | `JohnPeters.WhatDoesTrashBearWant` | `WhatDoesTrashBearWant 1.0.1/WhatDoesTrashBearWant/i18n/tr.json` |
| World Navigator | `1.4.4` | [28256](https://www.nexusmods.com/stardewvalley/mods/28256) | `pneuma163.WorldNavigator` | `World Navigator/i18n/tr.json` |
