using System.Text;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using VadiPC.Config;

namespace VadiPC.UI;

public static class OsThemeRenderer
{
    public const int IconMarket = 0;
    public const int IconBank = 1;
    public const int IconSettings = 2;
    public const int IconLogo = 3;
    public const int IconCargo = 4;
    public const int IconCoin = 5;
    public const int IconReload = 6;
    public const int IconPower = 7;
    public const int IconFarmStock = 8;
    public const int IconBorsa = 9;
    public const int IconSocial = 10;
    public const int IconRadar = 11;
    public const int IconMail = 12;
    public const int IconNotes = 13;
    public const int IconMusic = 14;
    public const int IconArcade = 15;

    /// <summary>
    /// Stardew Valley'in piksel bitmap fontu (smallFont) 1.0f dışında kesirli ölçeklendiğinde
    /// piksel sütunları düşer ve harfler ince/kesik görünür. Tam 1.0f ölçekte oyunun kendi
    /// sıcak font ruhuyla %100 net ve kesintisiz çizilir.
    /// </summary>
    public static float NormalizeTextScale(float requestedScale)
    {
        return requestedScale >= 1.15f ? requestedScale : 1.0f;
    }

    public static void DrawLine(SpriteBatch b, Vector2 start, Vector2 end, Color color, float thickness = 2f)
    {
        Vector2 edge = end - start;
        float length = edge.Length();
        if (length < 0.5f)
            return;
        float angle = (float)Math.Atan2(edge.Y, edge.X);
        b.Draw(Game1.staminaRect, start, null, color, angle, new Vector2(0f, 0.5f), new Vector2(length, thickness), SpriteEffects.None, 1f);
    }

    public static void DrawWrappedText(SpriteBatch b, SpriteFont font, string text, Rectangle bounds, Color color, float scale = 0.78f)
    {
        if (string.IsNullOrEmpty(text))
            return;

        float eff = NormalizeTextScale(scale);
        string safe = SanitizeForFont(font, text);
        float lineHeight = font.LineSpacing * eff;
        float y = bounds.Y;

        foreach (string paragraph in safe.Split('\n'))
        {
            if (string.IsNullOrEmpty(paragraph))
            {
                y += lineHeight * 0.7f;
                continue;
            }

            string current = "";
            foreach (string word in paragraph.Split(' '))
            {
                string candidate = string.IsNullOrEmpty(current) ? word : current + " " + word;
                if (font.MeasureString(candidate).X * eff > bounds.Width && !string.IsNullOrEmpty(current))
                {
                    if (y + lineHeight <= bounds.Bottom)
                        DrawRawCrisp(b, font, current, new Vector2(bounds.X, y), color, eff, shadow: true);
                    y += lineHeight;
                    current = word;
                }
                else
                {
                    current = candidate;
                }
            }

            if (!string.IsNullOrEmpty(current) && y + lineHeight <= bounds.Bottom)
                DrawRawCrisp(b, font, current, new Vector2(bounds.X, y), color, eff, shadow: true);
            y += lineHeight * 1.1f;
        }
    }

    public static void DrawRect(SpriteBatch b, Rectangle rect, Color color)
    {
        if (rect.Width <= 0 || rect.Height <= 0)
            return;
        b.Draw(Game1.staminaRect, rect, color);
    }

    public static void DrawBorder(SpriteBatch b, Rectangle rect, Color color, int thickness = 1)
    {
        if (rect.Width <= 0 || rect.Height <= 0 || thickness <= 0)
            return;
        b.Draw(Game1.staminaRect, new Rectangle(rect.X, rect.Y, rect.Width, thickness), color);
        b.Draw(Game1.staminaRect, new Rectangle(rect.X, rect.Bottom - thickness, rect.Width, thickness), color);
        b.Draw(Game1.staminaRect, new Rectangle(rect.X, rect.Y, thickness, rect.Height), color);
        b.Draw(Game1.staminaRect, new Rectangle(rect.Right - thickness, rect.Y, thickness, rect.Height), color);
    }

    public static void DrawPanel(SpriteBatch b, Rectangle rect, Color fill, Color border, int borderThickness = 2, bool shadow = false)
    {
        if (shadow)
            DrawRect(b, new Rectangle(rect.X + 4, rect.Y + 4, rect.Width, rect.Height), Color.Black * 0.38f);
        DrawRect(b, rect, fill);
        DrawBorder(b, rect, border, borderThickness);
    }

    public static void DrawButton(SpriteBatch b, Rectangle rect, string text, Color fill, Color hoverFill, Color border, Color textColor, int mouseX, int mouseY, float scale = 0.78f, bool active = false)
    {
        bool hovered = rect.Contains(mouseX, mouseY);
        Color bg = active ? hoverFill : (hovered ? hoverFill : fill);
        DrawRect(b, rect, bg);
        DrawBorder(b, rect, active || hovered ? border : border * 0.7f, active ? 2 : 1);

        float eff = NormalizeTextScale(scale);
        string safe = SanitizeForFont(Game1.smallFont, text);
        Vector2 rawSize = Game1.smallFont.MeasureString(safe);
        float maxW = Math.Max(16, rect.Width - 10);
        if (rawSize.X * eff > maxW)
        {
            // Kesirli ölçekleyip fontu bozmak yerine temiz kısaltma yap
            int len = safe.Length;
            while (len > 1 && Game1.smallFont.MeasureString(safe[..len] + "..").X * eff > maxW)
                len--;
            safe = safe[..len] + "..";
            rawSize = Game1.smallFont.MeasureString(safe);
        }

        Vector2 size = rawSize * eff;
        Vector2 pos = new(
            MathF.Floor(rect.X + (rect.Width - size.X) / 2f),
            MathF.Floor(rect.Y + (rect.Height - size.Y) / 2f) + 1f
        );
        DrawRawCrisp(b, Game1.smallFont, safe, pos, textColor, eff, shadow: true);
    }

    public static void DrawIcon(SpriteBatch b, Texture2D? iconsSheet, int iconIndex, Rectangle dest, Color? tint = null)
    {
        if (iconsSheet is null)
            return;
        Rectangle src = new(iconIndex * 32, 0, 32, 32);
        b.Draw(iconsSheet, dest, src, tint ?? Color.White);
    }

    public static void DrawNpcPortrait(SpriteBatch b, string npcInternalName, Rectangle dest, Color frameBg, Color frameBorder)
    {
        DrawPanel(b, dest, frameBg, frameBorder, 1);
        Rectangle inner = new(dest.X + 2, dest.Y + 2, dest.Width - 4, dest.Height - 4);
        try
        {
            NPC? npc = Game1.getCharacterFromName(npcInternalName);
            if (npc?.Portrait is not null)
            {
                // Vanilla (128px -> 64x64) ve HD portre modları (TDIT 256px/512px -> 128x128/256x256) için dinamik kare boyutu
                int frameSize = npc.Portrait.Width >= 128
                    ? npc.Portrait.Width / 2
                    : Math.Min(npc.Portrait.Width, npc.Portrait.Height);
                if (frameSize <= 0)
                    frameSize = 64;
                Rectangle src = new(0, 0, frameSize, Math.Min(frameSize, npc.Portrait.Height));
                b.Draw(npc.Portrait, inner, src, Color.White);
                return;
            }
            if (npc?.Sprite?.Texture is not null)
            {
                b.Draw(npc.Sprite.Texture, inner, new Rectangle(0, 0, 16, 20), Color.White);
                return;
            }
        }
        catch
        {
            // Fallback
        }
        DrawText(b, Game1.smallFont, "?", new Vector2(inner.Center.X - 6, inner.Center.Y - 12), Color.LightGray, 0.9f);
    }

    public static void DrawText(SpriteBatch b, SpriteFont font, string text, Vector2 pos, Color color, float scale = 1f, bool shadow = true)
    {
        if (string.IsNullOrEmpty(text))
            return;
        float eff = NormalizeTextScale(scale);
        string safe = SanitizeForFont(font, text);
        DrawRawCrisp(b, font, safe, pos, color, eff, shadow);
    }

    public static void DrawTextTruncated(SpriteBatch b, SpriteFont font, string text, Vector2 pos, float maxWidth, Color color, float scale = 1f, bool shadow = true)
    {
        if (string.IsNullOrEmpty(text))
            return;

        float eff = NormalizeTextScale(scale);
        string safe = SanitizeForFont(font, text);
        if (font.MeasureString(safe).X * eff <= maxWidth)
        {
            DrawRawCrisp(b, font, safe, pos, color, eff, shadow);
            return;
        }

        string ellipsis = "...";
        int len = safe.Length;
        while (len > 1 && font.MeasureString(safe[..len] + ellipsis).X * eff > maxWidth)
            len--;

        DrawRawCrisp(b, font, safe[..len] + ellipsis, pos, color, eff, shadow);
    }

    private static void DrawRawCrisp(SpriteBatch b, SpriteFont font, string safeText, Vector2 pos, Color color, float effScale, bool shadow)
    {
        Vector2 snapped = new(MathF.Floor(pos.X), MathF.Floor(pos.Y));
        if (shadow)
            b.DrawString(font, safeText, snapped + new Vector2(1f, 1f), Color.Black * 0.80f, 0f, Vector2.Zero, effScale, SpriteEffects.None, 1f);
        b.DrawString(font, safeText, snapped, color, 0f, Vector2.Zero, effScale, SpriteEffects.None, 1f);
    }

    public static void DrawTextRightAligned(SpriteBatch b, SpriteFont font, string text, int rightX, float y, Color color, float scale = 1f, bool shadow = true)
    {
        if (string.IsNullOrEmpty(text))
            return;
        float eff = NormalizeTextScale(scale);
        string safe = SanitizeForFont(font, text);
        float w = font.MeasureString(safe).X * eff;
        DrawRawCrisp(b, font, safe, new Vector2(rightX - w, y), color, eff, shadow);
    }

    public static List<string> WrapLines(SpriteFont font, string text, float maxWidth, float scale = 1f)
    {
        var result = new List<string>();
        if (string.IsNullOrEmpty(text))
            return result;

        float eff = NormalizeTextScale(scale);
        string safe = SanitizeForFont(font, text);
        foreach (string paragraph in safe.Split('\n'))
        {
            if (string.IsNullOrWhiteSpace(paragraph))
            {
                result.Add("");
                continue;
            }

            string indent = paragraph.StartsWith("  ") ? "    " : "";
            string current = "";
            foreach (string word in paragraph.Split(' '))
            {
                string candidate = string.IsNullOrEmpty(current) ? word : current + " " + word;
                if (font.MeasureString(candidate).X * eff > maxWidth && !string.IsNullOrEmpty(current))
                {
                    result.Add(current);
                    current = indent + word;
                }
                else
                {
                    current = candidate;
                }
            }
            if (!string.IsNullOrEmpty(current))
                result.Add(current);
        }
        return result;
    }

    public static string SanitizeForFont(SpriteFont font, string text)
    {
        if (string.IsNullOrEmpty(text))
            return string.Empty;

        var chars = font.Characters;
        bool needsFix = false;
        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            if (c != '\n' && c != '\r' && !chars.Contains(c))
            {
                needsFix = true;
                break;
            }
        }

        if (!needsFix)
            return text;

        var sb = new StringBuilder(text.Length);
        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            if (c == '\n' || c == '\r' || chars.Contains(c))
            {
                sb.Append(c);
                continue;
            }

            char mapped = c switch
            {
                'ğ' => 'g',
                'Ğ' => 'G',
                'ş' => 's',
                'Ş' => 'S',
                'ı' => 'i',
                'İ' => 'I',
                'ç' => 'c',
                'Ç' => 'C',
                'ö' => 'o',
                'Ö' => 'O',
                'ü' => 'u',
                'Ü' => 'U',
                '—' => '-',
                '–' => '-',
                '×' => 'x',
                '•' => '*',
                '↑' => '^',
                '↓' => 'v',
                _ => '?'
            };

            sb.Append(chars.Contains(mapped) ? mapped : '?');
        }
        return sb.ToString();
    }

    public static void DrawGameItemIcon(SpriteBatch b, string qualifiedItemId, Rectangle dest)
    {
        try
        {
            var data = ItemRegistry.GetDataOrErrorItem(qualifiedItemId);
            Texture2D tex = data.GetTexture();
            Rectangle src = data.GetSourceRect();
            if (tex is not null)
            {
                float ratio = Math.Min((float)dest.Width / Math.Max(1, src.Width), (float)dest.Height / Math.Max(1, src.Height));
                int w = Math.Max(1, (int)(src.Width * ratio));
                int h = Math.Max(1, (int)(src.Height * ratio));
                Rectangle centered = new(dest.X + (dest.Width - w) / 2, dest.Y + (dest.Height - h) / 2, w, h);
                b.Draw(tex, centered, src, Color.White);
            }
        }
        catch
        {
            DrawRect(b, dest, Color.SlateGray * 0.4f);
        }
    }

    public static void DrawBadge(SpriteBatch b, Rectangle rect, string text, Color bg, Color textColor, float scale = 0.62f)
    {
        DrawRect(b, rect, bg);
        float eff = NormalizeTextScale(scale);
        string safe = SanitizeForFont(Game1.smallFont, text);
        Vector2 rawSize = Game1.smallFont.MeasureString(safe);
        float maxW = Math.Max(12, rect.Width - 6);
        if (rawSize.X * eff > maxW)
        {
            int len = safe.Length;
            while (len > 1 && Game1.smallFont.MeasureString(safe[..len]).X * eff > maxW)
                len--;
            safe = safe[..len];
            rawSize = Game1.smallFont.MeasureString(safe);
        }
        Vector2 size = rawSize * eff;
        Vector2 pos = new(MathF.Floor(rect.X + (rect.Width - size.X) / 2f), MathF.Floor(rect.Y + (rect.Height - size.Y) / 2f) + 1f);
        b.DrawString(Game1.smallFont, safe, pos, textColor, 0f, Vector2.Zero, eff, SpriteEffects.None, 1f);
    }

    public static Rectangle GetScrollbarThumb(Rectangle track, int scrollOffset, int maxScroll)
    {
        if (maxScroll <= 0 || track.Height <= 10)
            return Rectangle.Empty;

        float thumbRatio = Math.Clamp(track.Height / (float)(track.Height + maxScroll), 0.14f, 0.85f);
        int thumbH = Math.Max(32, (int)(track.Height * thumbRatio));
        float progress = Math.Clamp(scrollOffset / (float)maxScroll, 0f, 1f);
        int thumbY = track.Y + (int)((track.Height - thumbH) * progress);
        return new Rectangle(track.X + 1, thumbY, Math.Max(8, track.Width - 2), thumbH);
    }

    public static int ScrollOffsetFromPointerY(Rectangle track, int maxScroll, int pointerY)
    {
        if (maxScroll <= 0 || track.Height <= 10)
            return 0;

        Rectangle thumb = GetScrollbarThumb(track, 0, maxScroll);
        int usableH = Math.Max(1, track.Height - thumb.Height);
        float rel = Math.Clamp((pointerY - track.Y - thumb.Height / 2f) / usableH, 0f, 1f);
        return (int)Math.Round(rel * maxScroll);
    }

    public static void DrawScrollbar(SpriteBatch b, Rectangle track, int scrollOffset, int maxScroll, PcThemeConfig theme, int mouseX = -1, int mouseY = -1, bool dragging = false)
    {
        if (maxScroll <= 0 || track.Height <= 10)
            return;
        DrawRect(b, track, theme.Sidebar);
        DrawBorder(b, track, theme.WindowBorder, 1);
        Rectangle thumb = GetScrollbarThumb(track, scrollOffset, maxScroll);
        bool hovered = dragging || thumb.Contains(mouseX, mouseY) || track.Contains(mouseX, mouseY);
        DrawRect(b, thumb, dragging ? theme.Accent : (hovered ? theme.Accent * 0.9f : theme.Accent * 0.65f));
        int midY = thumb.Center.Y;
        DrawRect(b, new Rectangle(thumb.X + 2, midY - 2, Math.Max(2, thumb.Width - 4), 1), Color.White * 0.55f);
        DrawRect(b, new Rectangle(thumb.X + 2, midY + 1, Math.Max(2, thumb.Width - 4), 1), Color.White * 0.55f);
    }
}
