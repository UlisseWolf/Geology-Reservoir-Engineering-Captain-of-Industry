using GeologyReservoirEngineering.Logic;

namespace GeologyReservoirEngineering.Tests;

/// <summary>Tests for <see cref="MachinePaint"/>: the machines' paint colour and sign icon.</summary>
internal static class MachinePaintTests {

    private const double TOLERANCE = 0.002;

    private static readonly PaintProfile PUMP = PaintProfile.GroundwaterPump;
    private static readonly PaintProfile GENERATOR = PaintProfile.DieselGeneratorT2;

    public static void Register(TestRunner runner) {
        runner.Add("colour conversions round-trip", roundTrip);
        runner.Add("paint of the median shade becomes the target colour", medianPaint);
        runner.Add("darker paint keeps its shading", darkerPaint);
        runner.Add("colours other than the blue paint are left alone", otherColours);
        runner.Add("the edges of the paint's hue range blend", hueEdges);
        runner.Add("a grey target gives grey paint", greyTarget);
        runner.Add("repainting keeps alpha", keepsAlpha);
        runner.Add("sign position scales with the texture", signScales);
        runner.Add("the sign gets a dark field and the icon", signIcon);
        runner.Add("pixels outside the sign are not touched", outsideSign);
        runner.Add("a transparent icon leaves the dark field", transparentIcon);
        runner.Add("highlights keep their shading with a bright target", brightTarget);
        runner.Add("bluish grey metal is not paint", bluishGrey);
        runner.Add("the generator's worn paint is repainted, its grey metal is not", generatorProfile);
        runner.Add("icon profiles repaint lit paint and leave lit metal alone", iconProfiles);
        runner.Add("a grey target keeps saturated paint grey", greyTargetSaturatedPaint);
        runner.Add("wrong pixel arrays are rejected", invalidInputs);
    }

    private static void roundTrip() {
        foreach ((double r, double g, double b) in new[] { (0.8, 0.16, 0.12), (0.25, 0.73, 0.9), (0.5, 0.5, 0.5), (0.1, 0.9, 0.3) }) {
            MachinePaint.RgbToHsv(r, g, b, out double h, out double s, out double v);
            MachinePaint.HsvToRgb(h, s, v, out double r2, out double g2, out double b2);
            Assert.Near(r, r2, 1e-9, $"red of {r},{g},{b}");
            Assert.Near(g, g2, 1e-9, $"green of {r},{g},{b}");
            Assert.Near(b, b2, 1e-9, $"blue of {r},{g},{b}");
        }
    }

    /// <summary>A pixel of the paint's hue with the given saturation and brightness.</summary>
    private static float[] paintPixel(double saturation, double value, double hue = 210, float alpha = 1) {
        MachinePaint.HsvToRgb(hue, saturation, value, out double r, out double g, out double b);
        return new[] { (float)r, (float)g, (float)b, alpha };
    }

    private static void medianPaint() {
        float[] pixel = paintPixel(PUMP.ReferenceSaturation, PUMP.ReferenceValue);
        MachinePaint.RepaintBlue(pixel, PUMP, 0.8, 0.16, 0.12);  // the high-enthalpy red, #CC281E
        Assert.Near(0.8, pixel[0], TOLERANCE, "red");
        Assert.Near(0.16, pixel[1], TOLERANCE, "green");
        Assert.Near(0.12, pixel[2], TOLERANCE, "blue");
    }

    private static void darkerPaint() {
        float[] pixel = paintPixel(PUMP.ReferenceSaturation, PUMP.ReferenceValue / 2);
        MachinePaint.RepaintBlue(pixel, PUMP, 0.8, 0.16, 0.12);
        Assert.Near(0.4, pixel[0], TOLERANCE, "half as bright: red");
        Assert.Near(0.08, pixel[1], TOLERANCE, "half as bright: green");
        Assert.Near(0.06, pixel[2], TOLERANCE, "half as bright: blue");
    }

    private static void otherColours() {
        float[] pixels = {
            0.5f, 0.5f, 0.5f, 1,    // grey metal
            0.8f, 0.7f, 0.1f, 1,    // yellow ladder
            0.3f, 0.5f, 0.35f, 1,   // green motor
            0.6f, 0.3f, 0.2f, 1,    // rust
            0.5f, 0.52f, 0.58f, 1,  // bluish grey, under the saturation threshold
        };
        float[] before = (float[])pixels.Clone();
        MachinePaint.RepaintBlue(pixels, PUMP, 0.8, 0.16, 0.12);
        for (int i = 0; i < pixels.Length; i++) {
            Assert.Equal(before[i], pixels[i], $"value {i}");
        }
    }

    private static void hueEdges() {
        Assert.Equal(0.0, MachinePaint.PaintWeight(MachinePaint.PAINT_HUE_MIN - MachinePaint.HUE_FEATHER, 0.4, PUMP), "below the range");
        Assert.Near(0.5, MachinePaint.PaintWeight(MachinePaint.PAINT_HUE_MIN - MachinePaint.HUE_FEATHER / 2, 0.4, PUMP), 1e-9, "halfway into the edge");
        Assert.Equal(1.0, MachinePaint.PaintWeight(210, 0.4, PUMP), "inside the range");
        Assert.Equal(0.0, MachinePaint.PaintWeight(MachinePaint.PAINT_HUE_MAX + MachinePaint.HUE_FEATHER, 0.4, PUMP), "above the range");
        Assert.Equal(0.0, MachinePaint.PaintWeight(210, PUMP.SaturationMin, PUMP), "too grey");
    }

    private static void greyTarget() {
        float[] pixel = paintPixel(PUMP.ReferenceSaturation, PUMP.ReferenceValue);
        MachinePaint.RepaintBlue(pixel, PUMP, 0.6, 0.6, 0.6);
        Assert.Near(0.6, pixel[0], TOLERANCE, "red");
        Assert.Near(0.6, pixel[1], TOLERANCE, "green");
        Assert.Near(0.6, pixel[2], TOLERANCE, "blue");
    }

    private static void keepsAlpha() {
        float[] pixel = paintPixel(0.4, 0.5, alpha: 0.25f);
        MachinePaint.RepaintBlue(pixel, PUMP, 0.8, 0.16, 0.12);
        Assert.Equal(0.25f, pixel[3], "alpha");
    }

    private static void signScales() {
        PixelRect at512 = MachinePaint.SignRect(512, 512);
        Assert.Equal(MachinePaint.SIGN_X, at512.X, "512: x");
        Assert.Equal(MachinePaint.SIGN_Y, at512.Y, "512: y");
        Assert.Equal(MachinePaint.SIGN_WIDTH, at512.Width, "512: width");
        Assert.Equal(MachinePaint.SIGN_HEIGHT, at512.Height, "512: height");
        PixelRect at1024 = MachinePaint.SignRect(1024, 1024);
        Assert.Equal(2 * MachinePaint.SIGN_X, at1024.X, "1024: x");
        Assert.Equal(2 * MachinePaint.SIGN_HEIGHT, at1024.Height, "1024: height");
    }

    /// <summary>A texture of one colour.</summary>
    private static float[] filled(int width, int height, float r, float g, float b, float a = 1) {
        var pixels = new float[width * height * 4];
        for (int i = 0; i < pixels.Length; i += 4) {
            pixels[i] = r;
            pixels[i + 1] = g;
            pixels[i + 2] = b;
            pixels[i + 3] = a;
        }
        return pixels;
    }

    private static float[] at(float[] pixels, int width, int x, int y) {
        int i = (y * width + x) * 4;
        return new[] { pixels[i], pixels[i + 1], pixels[i + 2], pixels[i + 3] };
    }

    private static void signIcon() {
        float[] texture = filled(512, 512, 1, 1, 1, 0.5f);
        float[] icon = filled(64, 64, 1, 0, 0);  // an opaque red square
        MachinePaint.DrawSignIcon(texture, 512, 512, icon, 64, 64);

        PixelRect sign = MachinePaint.SignRect(512, 512);
        float[] corner = at(texture, 512, sign.X, sign.Y);  // outside the icon's square
        Assert.Equal(MachinePaint.SIGN_BACKGROUND, corner[0], "field: red");
        Assert.Equal(MachinePaint.SIGN_BACKGROUND, corner[2], "field: blue");
        Assert.Equal(0.5f, corner[3], "field keeps the texture's alpha");

        float[] centre = at(texture, 512, sign.X + sign.Width / 2, sign.Y + sign.Height / 2);
        Assert.Near(1, centre[0], 1e-6, "icon: red");
        Assert.Near(0, centre[1], 1e-6, "icon: green");
        Assert.Equal(0.5f, centre[3], "icon keeps the texture's alpha");
    }

    private static void outsideSign() {
        float[] texture = filled(512, 512, 0.3f, 0.4f, 0.5f);
        MachinePaint.DrawSignIcon(texture, 512, 512, filled(8, 8, 1, 1, 1), 8, 8);
        PixelRect sign = MachinePaint.SignRect(512, 512);
        foreach ((int x, int y) in new[] { (sign.X - 1, sign.Y), (sign.X, sign.Y - 1), (sign.X + sign.Width, sign.Y), (sign.X, sign.Y + sign.Height), (0, 0), (511, 511) }) {
            Assert.Equal(0.3f, at(texture, 512, x, y)[0], $"pixel {x},{y}");
        }
    }

    private static void transparentIcon() {
        float[] texture = filled(512, 512, 1, 1, 1);
        MachinePaint.DrawSignIcon(texture, 512, 512, filled(16, 16, 1, 1, 1, 0), 16, 16);
        PixelRect sign = MachinePaint.SignRect(512, 512);
        float[] centre = at(texture, 512, sign.X + sign.Width / 2, sign.Y + sign.Height / 2);
        Assert.Near(MachinePaint.SIGN_BACKGROUND, centre[0], 1e-6, "centre");
    }

    private static void brightTarget() {
        // A highlight brighter than the median stays brighter than the target, without clipping.
        float[] median = paintPixel(PUMP.ReferenceSaturation, PUMP.ReferenceValue);
        float[] highlight = paintPixel(PUMP.ReferenceSaturation, 0.75);
        float[] brightest = paintPixel(PUMP.ReferenceSaturation, 1.0);
        foreach (float[] pixel in new[] { median, highlight, brightest }) {
            MachinePaint.RepaintBlue(pixel, PUMP, 0.9, 0.48, 0.08);  // the medium-enthalpy orange, #E67A14
        }
        MachinePaint.RgbToHsv(median[0], median[1], median[2], out _, out _, out double medianValue);
        MachinePaint.RgbToHsv(highlight[0], highlight[1], highlight[2], out _, out _, out double highlightValue);
        MachinePaint.RgbToHsv(brightest[0], brightest[1], brightest[2], out _, out _, out double brightestValue);
        Assert.Near(0.9, medianValue, TOLERANCE, "median: the target's brightness");
        Assert.Near(0.95, highlightValue, TOLERANCE, "highlight: halfway to white");
        Assert.Near(1.0, brightestValue, TOLERANCE, "brightest: full brightness");
        Assert.Equal(0.5, MachinePaint.MapAround(0.25, 0.5, 1.0), "below the reference: same ratio");
        Assert.Equal(0.0, MachinePaint.MapAround(0, 0.4, 0.9), "0 stays 0");
        Assert.Equal(1.0, MachinePaint.MapAround(1, 0.4, 0.9), "1 stays 1");
    }

    private static void bluishGrey() {
        // Grey metal with a blue cast from the texture's compression, saturation 0.12 to 0.17.
        foreach (double saturation in new[] { 0.12, 0.15, 0.17 }) {
            float[] pixel = paintPixel(saturation, 0.5);
            float[] before = (float[])pixel.Clone();
            MachinePaint.RepaintBlue(pixel, PUMP, 0.9, 0.74, 0.16);
            Assert.Equal(before[0], pixel[0], $"saturation {saturation}: red");
            Assert.Equal(before[2], pixel[2], $"saturation {saturation}: blue");
        }
    }

    private static void generatorProfile() {
        float[] worn = paintPixel(0.15, 0.42);
        MachinePaint.RepaintBlue(worn, GENERATOR, 0.9, 0.48, 0.08);
        MachinePaint.RgbToHsv(worn[0], worn[1], worn[2], out double wornHue, out _, out _);
        MachinePaint.RgbToHsv(0.9, 0.48, 0.08, out double targetHue, out _, out _);
        Assert.Near(targetHue, wornHue, 1, "worn paint takes the target hue");

        float[] median = paintPixel(GENERATOR.ReferenceSaturation, GENERATOR.ReferenceValue);
        MachinePaint.RepaintBlue(median, GENERATOR, 0.9, 0.48, 0.08);
        Assert.Near(0.9, median[0], TOLERANCE, "median: red");
        Assert.Near(0.48, median[1], TOLERANCE, "median: green");
        Assert.Near(0.08, median[2], TOLERANCE, "median: blue");

        float[] metal = paintPixel(0.08, 0.5);
        float[] before = (float[])metal.Clone();
        MachinePaint.RepaintBlue(metal, GENERATOR, 0.9, 0.48, 0.08);
        Assert.Equal(before[0], metal[0], "grey metal: red");
        Assert.Equal(before[1], metal[1], "grey metal: green");
        Assert.Equal(before[2], metal[2], "grey metal: blue");

        // The same worn paint is still grey metal on the pump, whose paint is more saturated.
        Assert.Equal(0.0, MachinePaint.PaintWeight(210, 0.15, PUMP), "pump: 0.15 is metal");
    }

    private static void iconProfiles() {
        foreach (PaintProfile icon in new[] { PaintProfile.GroundwaterPumpIcon, PaintProfile.DieselGeneratorT2Icon }) {
            float[] paint = paintPixel(icon.ReferenceSaturation, icon.ReferenceValue);
            MachinePaint.RepaintBlue(paint, icon, 0.8, 0.16, 0.12);
            Assert.Near(0.8, paint[0], TOLERANCE, "median paint: red");
            Assert.Near(0.16, paint[1], TOLERANCE, "median paint: green");

            // The radiator and the tower's metal, slightly blue under the render's light.
            float[] metal = paintPixel(0.10, 0.4);
            float[] before = (float[])metal.Clone();
            MachinePaint.RepaintBlue(metal, icon, 0.8, 0.16, 0.12);
            Assert.Equal(before[0], metal[0], "lit metal: red");
            Assert.Equal(before[2], metal[2], "lit metal: blue");
        }
    }

    private static void greyTargetSaturatedPaint() {
        // Carbon dioxide is #CCCCCC: no saturation, so no hue. Paint above the median must not
        // turn red.
        float[] pixel = paintPixel(0.8, 0.5);
        MachinePaint.RepaintBlue(pixel, PUMP, 0.8, 0.8, 0.8);
        Assert.Near(pixel[0], pixel[1], 1e-6, "red equals green");
        Assert.Near(pixel[0], pixel[2], 1e-6, "red equals blue");
        Assert.Near(0.85, MachinePaint.MapSaturation(0.39, 0.39, 0.85), 1e-9, "the median gets the target");
        Assert.Equal(1.0, MachinePaint.MapSaturation(1, 0.39, 1), "a fully saturated target reaches 1");
    }

    private static void invalidInputs() {
        Assert.Throws<System.ArgumentException>(() => MachinePaint.RepaintBlue(new float[3], PUMP, 1, 0, 0), "three floats");
        Assert.Throws<System.ArgumentException>(() => MachinePaint.DrawSignIcon(new float[16], 2, 3, new float[4], 1, 1), "size mismatch");
        Assert.Throws<System.ArgumentOutOfRangeException>(() => MachinePaint.SignRect(0, 512), "empty texture");
    }
}
