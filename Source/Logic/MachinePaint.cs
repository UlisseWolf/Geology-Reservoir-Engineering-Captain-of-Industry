using System;

namespace GeologyReservoirEngineering.Logic;

/// <summary>
/// The colours of the mod's machines, worked out on plain pixel arrays so that they can be
/// tested without the game. The machines reuse two vanilla models, each with a single texture
/// and blue paint: the Groundwater Pump (<c>LandWaterPump-512-albedo</c>, game 0.8.8), which also
/// has a sign with a water drop on top of the tower, and the Diesel Generator II
/// (<c>CombustionEngine-512-albedo</c>). <c>Visuals/MachinePainter</c> copies the texture while
/// the game runs, passes its pixels here, and gives each machine its own copy:
/// <list type="bullet">
/// <item><see cref="RepaintBlue"/> turns the blue paint into another colour, keeping its
/// shading, and leaves every other colour of the texture alone. The paint's values differ from
/// one texture to the other, so they come in a <see cref="PaintProfile"/>;</item>
/// <item><see cref="DrawSignIcon"/> replaces the water drop on the pump's sign with an icon.</item>
/// </list>
///
/// Pixels are RGBA floats from 0 to 1, four per pixel, rows from the bottom of the texture up
/// (the order of Unity's <c>Texture2D.GetPixels</c>). The values are the texture's stored sRGB
/// values: the copy is read and written back without converting them, so the reference values
/// below, measured on the stored texture, apply unchanged.
/// </summary>
internal static class MachinePaint {

    // ---- The blue paint ---------------------------------------------------------------------
    // Both textures paint in hues between 190° and 230°; their other saturated colours are far
    // from it (green, yellow, red and rust, below 130°, and red parts at 340° to 360°). How
    // saturated and bright the paint is differs: see PaintProfile.

    /// <summary>Lowest hue of the blue paint, in degrees.</summary>
    public const double PAINT_HUE_MIN = 190;

    /// <summary>Highest hue of the blue paint, in degrees.</summary>
    public const double PAINT_HUE_MAX = 230;

    /// <summary>Width of the soft edge on each side of the hue range, in degrees.</summary>
    public const double HUE_FEATHER = 5;

    /// <summary>
    /// Repaints the blue paint of <paramref name="rgba"/> with the colour
    /// (<paramref name="red"/>, <paramref name="green"/>, <paramref name="blue"/>), in place.
    /// A paint pixel of the median saturation and brightness becomes exactly the target colour.
    /// Below the median, saturation and brightness keep their ratio to it; above it, the rest of
    /// the range up to 1 is shared out evenly (<see cref="MapAround"/>), so a bright target colour
    /// does not flatten the highlights into one solid colour. Scratches, shadows and highlights
    /// stay. Pixels near the edges of the paint's range are blended, and alpha is never changed.
    /// </summary>
    public static void RepaintBlue(float[] rgba, PaintProfile paint, double red, double green, double blue) {
        checkPixels(rgba);
        RgbToHsv(red, green, blue, out double targetHue, out double targetSaturation, out double targetValue);
        for (int i = 0; i < rgba.Length; i += 4) {
            RgbToHsv(rgba[i], rgba[i + 1], rgba[i + 2], out double hue, out double saturation, out double value);
            double weight = PaintWeight(hue, saturation, paint);
            if (weight <= 0) {
                continue;
            }
            HsvToRgb(
                targetHue,
                MapSaturation(saturation, paint.ReferenceSaturation, targetSaturation),
                MapAround(value, paint.ReferenceValue, targetValue),
                out double r, out double g, out double b);
            rgba[i] = lerp(rgba[i], r, weight);
            rgba[i + 1] = lerp(rgba[i + 1], g, weight);
            rgba[i + 2] = lerp(rgba[i + 2], b, weight);
        }
    }

    /// <summary>
    /// Moves <paramref name="x"/> (0 to 1) so that <paramref name="reference"/> lands on
    /// <paramref name="target"/>: 0 stays 0, 1 stays 1, and both sides of the reference are
    /// stretched or squeezed in a straight line.
    /// </summary>
    public static double MapAround(double x, double reference, double target) {
        if (x <= reference) {
            return target * x / reference;
        }
        return target + (1 - target) * (x - reference) / (1 - reference);
    }

    /// <summary>
    /// The new saturation of a paint pixel. Like <see cref="MapAround"/>, but the part above the
    /// reference is scaled by the target's own saturation: a grey target (saturation 0, which
    /// has no hue and would otherwise read as red) stays grey everywhere, and a vivid target
    /// behaves almost like <see cref="MapAround"/>.
    /// </summary>
    public static double MapSaturation(double saturation, double reference, double target) {
        if (saturation <= reference) {
            return target * saturation / reference;
        }
        return target + (1 - target) * target * (saturation - reference) / (1 - reference);
    }

    /// <summary>
    /// How much a pixel of this hue (degrees) and saturation belongs to the blue paint: 1 inside
    /// the paint's range, 0 outside, and in between over the soft edges.
    /// </summary>
    public static double PaintWeight(double hue, double saturation, PaintProfile paint) {
        double hueWeight = smoothStep(PAINT_HUE_MIN - HUE_FEATHER, PAINT_HUE_MIN, hue)
            * (1 - smoothStep(PAINT_HUE_MAX, PAINT_HUE_MAX + HUE_FEATHER, hue));
        return hueWeight * smoothStep(paint.SaturationMin, paint.SaturationFull, saturation);
    }

    // ---- The sign on top of the tower ---------------------------------------------------------
    // The sign's white field, inside its blue frame, in LandWaterPump-512-albedo (game 0.8.8),
    // counted in pixels from the texture's bottom-left corner. The frame keeps the paint colour.

    /// <summary>Size of the texture the sign position was measured on.</summary>
    public const int REFERENCE_SIZE = 512;

    public const int SIGN_X = 193;
    public const int SIGN_Y = 167;
    public const int SIGN_WIDTH = 23;
    public const int SIGN_HEIGHT = 30;

    /// <summary>Free pixels between the icon and the edge of the sign's field.</summary>
    public const int ICON_MARGIN = 1;

    /// <summary>
    /// Brightness of the sign's new dark grey field. The game draws product icons on dark
    /// backgrounds, and some of them, such as steam, are nearly white: on the original white
    /// field they would not show.
    /// </summary>
    public const float SIGN_BACKGROUND = 0.12f;

    /// <summary>The sign's field in a texture of the given size, scaled from <see cref="REFERENCE_SIZE"/>.</summary>
    public static PixelRect SignRect(int width, int height) {
        if (width <= 0 || height <= 0) {
            throw new ArgumentOutOfRangeException(nameof(width), "the texture has no pixels");
        }
        int x0 = scale(SIGN_X, width);
        int y0 = scale(SIGN_Y, height);
        int x1 = scale(SIGN_X + SIGN_WIDTH, width);
        int y1 = scale(SIGN_Y + SIGN_HEIGHT, height);
        return new PixelRect(x0, y0, Math.Max(1, x1 - x0), Math.Max(1, y1 - y0));
    }

    /// <summary>
    /// Fills the sign's field of the texture (<paramref name="rgba"/>, <paramref name="width"/> ×
    /// <paramref name="height"/>) with <see cref="SIGN_BACKGROUND"/> and draws the icon in the
    /// largest square that fits inside it, centred. The icon is shrunk by averaging the pixels
    /// each texture pixel covers, weighted by their alpha, and blended over the field by its own
    /// alpha. The texture's alpha is kept.
    /// </summary>
    public static void DrawSignIcon(float[] rgba, int width, int height, float[] icon, int iconWidth, int iconHeight) {
        checkPixels(rgba, width, height);
        checkPixels(icon, iconWidth, iconHeight);
        PixelRect sign = SignRect(width, height);
        int side = Math.Max(1, Math.Min(sign.Width, sign.Height) - 2 * ICON_MARGIN);
        var square = new PixelRect(sign.X + (sign.Width - side) / 2, sign.Y + (sign.Height - side) / 2, side, side);

        for (int y = sign.Y; y < sign.Y + sign.Height; y++) {
            for (int x = sign.X; x < sign.X + sign.Width; x++) {
                float r = SIGN_BACKGROUND, g = SIGN_BACKGROUND, b = SIGN_BACKGROUND;
                if (square.Contains(x, y)) {
                    averageIconPixel(icon, iconWidth, iconHeight, side, x - square.X, y - square.Y,
                        out float ir, out float ig, out float ib, out float ia);
                    r = ir + r * (1 - ia);
                    g = ig + g * (1 - ia);
                    b = ib + b * (1 - ia);
                }
                int i = (y * width + x) * 4;
                rgba[i] = r;
                rgba[i + 1] = g;
                rgba[i + 2] = b;
            }
        }
    }

    /// <summary>
    /// The icon's pixels under one pixel of a <paramref name="side"/> × <paramref name="side"/>
    /// square: colour premultiplied by alpha, and alpha, averaged.
    /// </summary>
    private static void averageIconPixel(float[] icon, int iconWidth, int iconHeight, int side, int column, int row,
        out float red, out float green, out float blue, out float alpha) {
        int x0 = column * iconWidth / side, x1 = Math.Max(x0 + 1, (column + 1) * iconWidth / side);
        int y0 = row * iconHeight / side, y1 = Math.Max(y0 + 1, (row + 1) * iconHeight / side);
        double r = 0, g = 0, b = 0, a = 0;
        for (int y = y0; y < y1; y++) {
            for (int x = x0; x < x1; x++) {
                int i = (y * iconWidth + x) * 4;
                double pixelAlpha = icon[i + 3];
                r += icon[i] * pixelAlpha;
                g += icon[i + 1] * pixelAlpha;
                b += icon[i + 2] * pixelAlpha;
                a += pixelAlpha;
            }
        }
        int count = (x1 - x0) * (y1 - y0);
        red = (float)(r / count);
        green = (float)(g / count);
        blue = (float)(b / count);
        alpha = (float)(a / count);
    }

    // ---- Colour helpers -------------------------------------------------------------------------

    /// <summary>Hue in degrees (0 to 360), saturation and value (0 to 1).</summary>
    internal static void RgbToHsv(double r, double g, double b, out double hue, out double saturation, out double value) {
        double max = Math.Max(r, Math.Max(g, b));
        double min = Math.Min(r, Math.Min(g, b));
        double delta = max - min;
        value = max;
        saturation = max <= 0 ? 0 : delta / max;
        if (delta <= 0) {
            hue = 0;
        }
        else if (max == r) {
            hue = 60 * ((g - b) / delta);
        }
        else if (max == g) {
            hue = 60 * ((b - r) / delta + 2);
        }
        else {
            hue = 60 * ((r - g) / delta + 4);
        }
        if (hue < 0) {
            hue += 360;
        }
    }

    internal static void HsvToRgb(double hue, double saturation, double value, out double r, out double g, out double b) {
        double chroma = value * saturation;
        double sector = (hue % 360) / 60;
        double x = chroma * (1 - Math.Abs(sector % 2 - 1));
        double m = value - chroma;
        (r, g, b) = (int)sector switch {
            0 => (chroma, x, 0.0),
            1 => (x, chroma, 0.0),
            2 => (0.0, chroma, x),
            3 => (0.0, x, chroma),
            4 => (x, 0.0, chroma),
            _ => (chroma, 0.0, x),
        };
        r += m;
        g += m;
        b += m;
    }

    private static double smoothStep(double edge0, double edge1, double x) {
        double t = Math.Max(0, Math.Min(1, (x - edge0) / (edge1 - edge0)));
        return t * t * (3 - 2 * t);
    }

    private static float lerp(float from, double to, double weight) => (float)(from + (to - from) * weight);

    private static int scale(int reference, int size) => (int)Math.Round((double)reference * size / REFERENCE_SIZE);

    private static void checkPixels(float[] rgba) {
        if (rgba == null || rgba.Length % 4 != 0) {
            throw new ArgumentException("expected four floats per pixel", nameof(rgba));
        }
    }

    private static void checkPixels(float[] rgba, int width, int height) {
        checkPixels(rgba);
        if (width <= 0 || height <= 0 || rgba.Length != width * height * 4) {
            throw new ArgumentException($"expected {width} × {height} pixels", nameof(rgba));
        }
    }
}

/// <summary>
/// How the blue paint of one texture looks: where grey metal ends and paint begins, and the
/// paint's median shade, which becomes exactly the target colour.
/// </summary>
internal readonly struct PaintProfile {

    /// <summary>
    /// LandWaterPump-512-albedo (game 0.8.8): 57,561 paint pixels, median saturation 0.39 and
    /// brightness 0.50. In the paint's hue range, grey metal with a slight blue cast from the
    /// texture's compression reaches about 0.15 and paint starts at about 0.26.
    /// </summary>
    public static readonly PaintProfile GroundwaterPump = new(0.18, 0.26, 0.39, 0.50);

    /// <summary>
    /// CombustionEngine-512-albedo (game 0.8.8), the Diesel Generator II. Its paint is worn: on the
    /// large blue panels a quarter of the paint pixels are below a saturation of 0.18 and the
    /// palest reach about 0.09, while the grey metal parts stay below about 0.10 (three quarters
    /// below 0.07 to 0.10, measured on three grey areas). Median of the paint pixels with a
    /// saturation of 0.15 or more: saturation 0.31, brightness 0.42. The paint is full from 0.22,
    /// not at the palest paint's 0.15, so the step from worn to full paint is soft: repainting
    /// scales saturation about 2.4 times, which turns small differences in the worn blue into
    /// visible steps.
    /// </summary>
    public static readonly PaintProfile DieselGeneratorT2 = new(0.09, 0.22, 0.31, 0.42);

    /// <summary>
    /// The Groundwater Pump's toolbar icon (<c>LandWaterPump.png</c>, 256 × 256, asset bundle
    /// layoutentity_848f, game 0.8.8): a lit render of the model, so its paint is more saturated
    /// than the texture's. 6,165 paint pixels, median saturation 0.46 and brightness 0.48; in the
    /// paint's hue range the grey metal reaches about 0.12 and the paint starts at about 0.20.
    /// </summary>
    public static readonly PaintProfile GroundwaterPumpIcon = new(0.12, 0.22, 0.46, 0.48);

    /// <summary>
    /// The Diesel Generator II's toolbar icon (<c>DieselGeneratorT2.png</c>, same bundle): 3,515
    /// paint pixels, median saturation 0.33 and brightness 0.36. The grey radiator reaches about
    /// 0.10 under the render's light, so lower thresholds colour it too; the engine block's worn
    /// paint is repainted from 0.14 and fully from 0.22, which looks worn like the model itself.
    /// A few compression-noise specks on the radiator are still above that (about 220 of its
    /// 7,166 visible pixels).
    /// </summary>
    public static readonly PaintProfile DieselGeneratorT2Icon = new(0.14, 0.22, 0.33, 0.36);

    /// <summary>Up to this saturation a pixel is grey metal, not paint.</summary>
    public readonly double SaturationMin;

    /// <summary>From this saturation up, a blue pixel is fully paint.</summary>
    public readonly double SaturationFull;

    /// <summary>Median saturation of the paint: a pixel this saturated gets the target's saturation.</summary>
    public readonly double ReferenceSaturation;

    /// <summary>Median brightness of the paint: a pixel this bright gets the target's brightness.</summary>
    public readonly double ReferenceValue;

    public PaintProfile(double saturationMin, double saturationFull, double referenceSaturation, double referenceValue) {
        SaturationMin = saturationMin;
        SaturationFull = saturationFull;
        ReferenceSaturation = referenceSaturation;
        ReferenceValue = referenceValue;
    }
}

/// <summary>A rectangle of whole pixels, from the bottom-left corner.</summary>
internal readonly struct PixelRect {

    public readonly int X, Y, Width, Height;

    public PixelRect(int x, int y, int width, int height) {
        X = x;
        Y = y;
        Width = width;
        Height = height;
    }

    public bool Contains(int x, int y) => x >= X && x < X + Width && y >= Y && y < Y + Height;
}
