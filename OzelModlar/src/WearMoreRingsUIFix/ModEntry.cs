using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewValley;
using StardewValley.Menus;

namespace WearMoreRingsUIFix;

/// <summary>
/// Prevents InventoryPage info lines (farm name, current funds, total earnings, date)
/// from overlapping expanded WearMoreRings slot columns or clipping at the right border.
/// </summary>
public sealed class ModEntry : Mod
{
    private static readonly MethodInfo? TargetDrawTextMethod = AccessTools.Method(
        typeof(Utility),
        nameof(Utility.drawTextWithShadow),
        new[]
        {
            typeof(SpriteBatch),
            typeof(string),
            typeof(SpriteFont),
            typeof(Vector2),
            typeof(Color),
            typeof(float),
            typeof(float),
            typeof(int),
            typeof(int),
            typeof(float),
            typeof(int)
        });

    private static readonly MethodInfo? DrawFittedRightTextMethod = AccessTools.Method(
        typeof(ModEntry),
        nameof(DrawFittedRightText));

    private static IMonitor? LogMonitor;
    private static bool HasUIInfoSuite;

    public override void Entry(IModHelper helper)
    {
        LogMonitor = this.Monitor;
        helper.Events.GameLoop.GameLaunched += this.OnGameLaunched;
    }

    private void OnGameLaunched(object? sender, GameLaunchedEventArgs e)
    {
        HasUIInfoSuite =
            this.Helper.ModRegistry.IsLoaded("DazUki.UIInfoSuite2Alt")
            || this.Helper.ModRegistry.IsLoaded("Annosz.UiInfoSuite2");

        if (TargetDrawTextMethod is null || DrawFittedRightTextMethod is null)
        {
            this.Monitor.Log("Target drawTextWithShadow signature was not found; skipping InventoryPage UI fix.", LogLevel.Warn);
            return;
        }

        try
        {
            MethodInfo? drawMethod = AccessTools.Method(typeof(InventoryPage), nameof(InventoryPage.draw), new[] { typeof(SpriteBatch) });
            if (drawMethod is null)
            {
                this.Monitor.Log("InventoryPage.draw was not found; skipping UI fix.", LogLevel.Warn);
                return;
            }

            var harmony = new Harmony(this.ModManifest.UniqueID);
            var transpiler = new HarmonyMethod(typeof(ModEntry), nameof(Transpile_InventoryPage_Draw))
            {
                priority = Priority.Last
            };
            harmony.Patch(drawMethod, transpiler: transpiler);
            this.Monitor.Log("Applied InventoryPage right-panel text fit fix (compatible with WearMoreRings and UI Info Suite).", LogLevel.Info);
        }
        catch (Exception ex)
        {
            this.Monitor.Log($"Failed to apply WearMoreRingsUIFix: {ex}", LogLevel.Warn);
        }
    }

    private static IEnumerable<CodeInstruction> Transpile_InventoryPage_Draw(IEnumerable<CodeInstruction> instructions)
    {
        List<CodeInstruction> original = instructions.ToList();
        if (TargetDrawTextMethod is null || DrawFittedRightTextMethod is null)
            return original;

        var patched = new List<CodeInstruction>(original.Count + 8);
        int drawTextCallIndex = 0;
        int replacedCount = 0;

        foreach (CodeInstruction ins in original)
        {
            if (ins.Calls(TargetDrawTextMethod))
            {
                // Call 0 is player.Name under the portrait; calls 1..4 are FarmName, Funds, Earnings, Date.
                if (drawTextCallIndex is >= 1 and <= 4)
                {
                    int lineIndex = drawTextCallIndex - 1;
                    var loadThis = new CodeInstruction(OpCodes.Ldarg_0);
                    if (ins.labels.Count > 0)
                    {
                        loadThis.labels.AddRange(ins.labels);
                        ins.labels.Clear();
                    }
                    if (ins.blocks.Count > 0)
                    {
                        loadThis.blocks.AddRange(ins.blocks);
                        ins.blocks.Clear();
                    }

                    patched.Add(loadThis);
                    patched.Add(new CodeInstruction(OpCodes.Ldc_I4, lineIndex));
                    patched.Add(new CodeInstruction(OpCodes.Call, DrawFittedRightTextMethod));
                    replacedCount++;
                }
                else
                {
                    patched.Add(ins);
                }

                drawTextCallIndex++;
                continue;
            }

            patched.Add(ins);
        }

        if (replacedCount != 4)
        {
            LogMonitor?.Log($"Expected 4 InventoryPage right-panel text calls, found {replacedCount}; leaving vanilla draw unchanged.", LogLevel.Warn);
            return original;
        }

        return patched;
    }

    public static void DrawFittedRightText(
        SpriteBatch b,
        string text,
        SpriteFont font,
        Vector2 originalPosition,
        Color color,
        float scale,
        float layerDepth,
        int horizontalShadowOffset,
        int verticalShadowOffset,
        float shadowIntensity,
        int numShadows,
        InventoryPage page,
        int lineIndex)
    {
        if (string.IsNullOrEmpty(text))
        {
            Utility.drawTextWithShadow(b, text, font, originalPosition, color, scale, layerDepth, horizontalShadowOffset, verticalShadowOffset, shadowIntensity, numShadows);
            return;
        }

        int panelTopY = page.yPositionOnScreen + IClickableMenu.borderWidth + IClickableMenu.spaceToClearTopBorder + 200;
        int maxEquipmentRight = page.xPositionOnScreen + 256;

        foreach (ClickableComponent icon in page.equipmentIcons)
        {
            if (icon is not null && icon.bounds.Y >= panelTopY && icon.bounds.Right > maxEquipmentRight)
                maxEquipmentRight = icon.bounds.Right;
        }

        float safeLeft = maxEquipmentRight + 10f;
        float fullRight = page.xPositionOnScreen + page.width - IClickableMenu.borderWidth - 16f;

        // Top two lines can sit next to UI Info Suite's calendar/billboard/quest buttons on the top-right.
        float lineSafeRight = (HasUIInfoSuite && lineIndex <= 1)
            ? Math.Min(fullRight, page.xPositionOnScreen + page.width - 128f)
            : fullRight;

        float availableWidth = Math.Max(120f, lineSafeRight - safeLeft);
        Vector2 measured = font.MeasureString(text);
        if (measured.X <= 0f)
        {
            Utility.drawTextWithShadow(b, text, font, originalPosition, color, scale, layerDepth, horizontalShadowOffset, verticalShadowOffset, shadowIntensity, numShadows);
            return;
        }

        float fittedScale = scale;
        if (measured.X * fittedScale > availableWidth)
            fittedScale = Math.Max(0.50f, (availableWidth / measured.X) * 0.99f);

        float drawnWidth = measured.X * fittedScale;
        float preferredCenterX = (safeLeft + fullRight) * 0.5f;
        float drawX = preferredCenterX - drawnWidth * 0.5f;

        if (drawX + drawnWidth > lineSafeRight)
            drawX = lineSafeRight - drawnWidth;
        if (drawX < safeLeft)
            drawX = safeLeft;

        float drawY = originalPosition.Y + (measured.Y * (scale - fittedScale)) * 0.5f;

        Utility.drawTextWithShadow(
            b,
            text,
            font,
            new Vector2(drawX, drawY),
            color,
            fittedScale,
            layerDepth,
            horizontalShadowOffset,
            verticalShadowOffset,
            shadowIntensity,
            numShadows);
    }
}
