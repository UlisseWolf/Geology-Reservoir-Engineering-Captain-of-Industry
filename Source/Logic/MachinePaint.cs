using System;

namespace GeologyReservoirEngineering.Logic;

/// <summary>
/// The colours of the mod's seven machines, worked out on plain pixel arrays so that they can be
/// tested without the game. All seven reuse the vanilla Groundwater Pump model, whose single
/// texture (<c>LandWaterPump-512-albedo</c>, game 0.8.8) has blue paint and a sign with a water
/// drop on top of the tower. <c>Visuals/MachinePaint</c> copies that texture while the game runs,
/// passes its pixels here, and gives each machine its own copy:
/// <list type="bullet">
/// <item><see cref="RepaintBlue"/> turns the blue paint into another colour, keeping its
/// shading, and leaves every other colour of the texture alone;</item>
/// <item><see cref="DrawSignIcon"/> replaces the water drop on the sign with an icon.</item>
/// </list>
///
/// Pixels are RGBA floats from 0 to 1, four per pixel, rows from the bottom of the texture up
/// (the order of Unity's <c>Texture2D.GetPixels</c>). The values are the texture's stored sRGB
/// values: the copy is read and written back without converting them, so the reference values
/// below, measured on the stored texture, apply unchanged.
/// </summary>
internal static class MachinePaint {

    // ---- The blue paint ---------------------------------------------------------------------
    // Measured on LandWaterPump-512-albedo (game 0.8.8): among pixels with a saturation above
    // 0.15, the paint is the large group of hues between 190° and 230° (55,000 of 262,144
    // pixels); the next colours are the green motor (about 120°) and the yellow and rust parts
    // (10° to 50°). Its median saturation is 0.39 and its median brightness 0.50.

    /// <summary>Lowest hue of the blue paint, in degrees.</summary>
    public const double PAINT_HUE_MIN = 190;

    /// <summary>Highest hue of the blue paint, in degrees.</summary>
    public const double PAINT_HUE_MAX = 230;

    /// <summary>Width of the soft edge on each side of the hue range, in degrees.</summary>
    public const double HUE_FEATHER = 5;

    /// <summary>Below this saturation a pixel is grey metal, not paint.</summary>
    public const double PAINT_SATURATION_MIN = 0.10;

    /// <summary>From this saturation up, a blue pixel is fully paint.</summary>
    public const double PAINT_SATURATION_FULL = 0.18;

    /// <summary>Median saturation of the paint: a pixel this saturated gets the target's saturation.</summary>
    public const double REFERENCE_SATURATION = 0.39;

    /// <summary>Median brightness of the paint: a pixel this bright gets the target's brightness.</summary>
    public const double REFERENCE_VALUE = 0.50;

    /// <summary>
    /// Repaints the blue paint of <paramref name="rgba"/> with the colour
    /// (<paramref name="red"/>, <paramref name="green"/>, <paramref name="blue"/>), in place.
    /// A paint pixel of the median saturation and brightness becomes exactly the target colour;
    /// lighter, darker, duller or brighter paint keeps the same ratio to it, so scratches,
    /// shadows and highlights stay. Pixels near the edges of the paint's range are blended, and
    /// alpha is never changed.
    /// </summary>
    public static void RepaintBlue(float[] rgba, double red, double green, double blue) {
        checkPixels(rgba);
        RgbToHsv(red, green, blue, out double targetHue, out double targetSaturation, out double targetValue);
        for (int i = 0; i < rgba.Length; i += 4) {
            RgbToHsv(rgba[i], rgba[i + 1], rgba[i + 2], out double hue, out double saturation, out double value);
            double weight = PaintWeight(hue, saturation);
            if (weight <= 0) {
                continue;
            }
            HsvToRgb(
                targetHue,
                Math.Min(1, targetSaturation * saturation / REFERENCE_SATURATION),
                Math.Min(1, targetValue * value / REFERENCE_VALUE),
                out double r, out double g, out double b);
            rgba[i] = lerp(rgba[i], r, weight);
            rgba[i + 1] = lerp(rgba[i + 1], g, weight);
            rgba[i + 2] = lerp(rgba[i + 2], b, weight);
        }
    }

    /// <summary>
    /// How much a pixel of this hue (degrees) and saturation belongs to the blue paint: 1 inside
    /// the paint's range, 0 outside, and in between over the soft edges.
    /// </summary>
    public static double PaintWeight(double hue, double saturation) {
        double hueWeight = smoothStep(PAINT_HUE_MIN - HUE_FEATHER, PAINT_HUE_MIN, hue)
            * (1 - smoothStep(PAINT_HUE_MAX, PAINT_HUE_MAX + HUE_FEATHER, hue));
        return hueWeight * smoothStep(PAINT_SATURATION_MIN, PAINT_SATURATION_FULL, saturation);
    }

    // ---- The sign on top of the tower ---------------------------------------------------------
    // The sign's white field, inside its blue frame, in LandWaterPump-512-albedo (game 0.8.8),
    // counted in pixels from the texture's bottom-left corner. The frame keeps the paint colour.

    /// <summary>Size of the texture the sign position was measured on.</summary>
    public const int REFERENCE_SIZE = 512;

    public const int SIGN_X = 193;
    public const int SIGN_Y = 168;
    public const int SIGN_WIDTH = 23;
    public const int SIGN_HEIGHT = 29;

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

    /// <summary>
    /// The pixels of a rectangle of a texture <paramref name="width"/> pixels wide, such as one
    /// icon inside a sheet of icons; rectangles count from the bottom-left corner, like the rows.
    /// </summary>
    public static float[] Crop(float[] rgba, int width, int x, int y, int cropWidth, int cropHeight) {
        checkPixels(rgba);
        int height = width > 0 ? rgba.Length / 4 / width : 0;
        if (width <= 0 || x < 0 || y < 0 || cropWidth <= 0 || cropHeight <= 0 || x + cropWidth > width || y + cropHeight > height) {
            throw new ArgumentOutOfRangeException(nameof(x), "the rectangle is not inside the texture");
        }
        var crop = new float[cropWidth * cropHeight * 4];
        for (int row = 0; row < cropHeight; row++) {
            Array.Copy(rgba, ((y + row) * width + x) * 4, crop, row * cropWidth * 4, cropWidth * 4);
        }
        return crop;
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
