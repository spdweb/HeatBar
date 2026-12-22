using HeatBar.OpenRgb;

namespace HeatBar;

public static class GaugeRenderer
{
    /// <summary>Number of shades used for the blended boundary LED (keeps update traffic down).</summary>
    private const int BlendSteps = 8;

    /// <summary>Paints one gauge in its configured style.</summary>
    public static void Render(Span<RgbColor> leds, double percent, GaugeConfig gauge, RgbColor empty, RgbColor fill, bool smoothFill)
    {
        var bottomIsFirst = gauge.FillFrom == FillFrom.FirstLed;
        var baseGlow = Math.Clamp(gauge.BaseGlow, 0, 100) / 100.0;
        if (gauge.Style == GaugeStyle.Redline)
            RenderRedline(leds, percent, empty, bottomIsFirst, gauge.Blend == RedlineBlend.Smooth, smoothFill, baseGlow);
        else
            Render(leds, percent, empty, fill, bottomIsFirst, smoothFill, baseGlow);
    }

    /// <summary>
    /// Thermometer style: paints one gauge into <paramref name="leds"/>: LEDs from the bottom up to
    /// round(percent × count) get the fill color, the rest the empty color.
    /// </summary>
    /// <param name="baseGlow">0..1: the bottom LED shows at least this much of the fill color (a starting point at 0 %).</param>
    public static void Render(Span<RgbColor> leds, double percent, RgbColor empty, RgbColor fill, bool bottomIsFirst, bool smooth, double baseGlow = 0)
    {
        var count = leds.Length;
        if (count == 0) return;
        var level = Math.Clamp(percent, 0, 100) / 100.0 * count;

        int full;
        double partial = 0;
        if (smooth)
        {
            full = (int)Math.Floor(level);
            partial = Math.Round((level - full) * BlendSteps) / BlendSteps;
        }
        else
        {
            full = (int)Math.Round(level, MidpointRounding.AwayFromZero);
        }

        for (var i = 0; i < count; i++)
        {
            var t = i < full ? 1 : i == full ? partial : 0;
            if (i == 0) t = Math.Max(t, baseGlow);
            var c = t >= 1 ? fill : t > 0 ? RgbColor.Lerp(empty, fill, t) : empty;
            leds[bottomIsFirst ? i : count - 1 - i] = c;
        }
    }

    /// <summary>
    /// "Redline" style: unlit LEDs show <paramref name="empty"/> (for example a dim white); lit LEDs take
    /// their color from where they sit on the bar: green in the bottom third, yellow in the middle, red at the top.
    /// With <paramref name="smooth"/> the color shifts gradually along the bar instead of in three bands.
    /// </summary>
    /// <param name="fade">Fade the next LED in from <paramref name="empty"/> as the level approaches it, instead of switching it on at once.</param>
    /// <param name="baseGlow">0..1: the bottom LED shows at least this much of its color (a starting point at 0 %).</param>
    public static void RenderRedline(Span<RgbColor> leds, double percent, RgbColor empty, bool bottomIsFirst, bool smooth, bool fade = false, double baseGlow = 0)
    {
        var count = leds.Length;
        if (count == 0) return;
        var level = Math.Clamp(percent, 0, 100) / 100.0 * count;

        int lit;
        double partial = 0;
        if (fade)
        {
            lit = (int)Math.Floor(level);
            partial = level - lit;
        }
        else
        {
            lit = (int)Math.Round(level, MidpointRounding.AwayFromZero);
        }

        for (var i = 0; i < count; i++)
        {
            var color = RedlineColor(i, count, smooth);
            var t = i < lit ? 1 : i == lit && partial > 0 ? FadeAmount(partial) : 0;
            if (i == 0) t = Math.Max(t, baseGlow);
            var c = t >= 1 ? color : t > 0 ? RgbColor.Lerp(empty, color, t) : empty;
            leds[bottomIsFirst ? i : count - 1 - i] = c;
        }
    }

    /// <summary>Number of brightness steps a fading LED goes through (fewer steps = less SMBus traffic).</summary>
    public const int FadeSteps = 16;

    /// <summary>
    /// Mix from <paramref name="from"/> to <paramref name="to"/> by <paramref name="t"/> (0..1), quantized to
    /// <see cref="FadeSteps"/> steps. The curve is squared because LEDs look much brighter than their value at
    /// low levels; without it the LED seems to jump to full almost immediately.
    /// </summary>
    public static RgbColor FadeIn(RgbColor from, RgbColor to, double t) => RgbColor.Lerp(from, to, FadeAmount(t));

    /// <summary>How far <see cref="FadeIn"/> mixes toward the target color for <paramref name="t"/> (0..1).</summary>
    public static double FadeAmount(double t)
    {
        t = Math.Round(Math.Clamp(t, 0, 1) * FadeSteps) / FadeSteps;
        return t * t;
    }

    /// <summary>Smooth Redline: position along the bar (0..1) from which it's pure red.</summary>
    public static double RedFrom { get; set; } = 0.9;

    /// <summary>Color of LED <paramref name="i"/> (0 = bottom) on a bar of <paramref name="count"/> LEDs.</summary>
    public static RgbColor RedlineColor(int i, int count, bool smooth)
    {
        if (!smooth)
        {
            // Thirds: decide by the LED's center, so the bands are as even as the LED count allows.
            var center = (i + 0.5) / count;
            return center < 1.0 / 3 ? new RgbColor(0, 255, 0) : center < 2.0 / 3 ? new RgbColor(255, 255, 0) : new RgbColor(255, 0, 0);
        }
        // Smooth: pure green at the bottom, yellow halfway, and already pure red at 80% of the way up, so the
        // top of the bar reads red. (Light bars blend neighboring LEDs; if the LEDs just below the top are
        // orange, the top looks orange even when the last LED is pure red.)
        var pos = count == 1 ? 1.0 : (double)i / (count - 1);
        var hue = pos <= 0.5 ? 120 - 60 * (pos / 0.5)
                : pos <= RedFrom ? 60 - 60 * ((pos - 0.5) / (RedFrom - 0.5))
                : 0;
        return FromHue(hue);
    }

    /// <summary>Fully saturated, full-brightness color for a hue between 0° (red) and 120° (green).</summary>
    public static RgbColor FromHue(double hue)
    {
        hue = Math.Clamp(hue, 0, 120);
        // Red to yellow: red stays full, green rises. Yellow to green: green stays full, red falls.
        return hue <= 60
            ? new RgbColor(255, (byte)Math.Round(255 * hue / 60), 0)
            : new RgbColor((byte)Math.Round(255 * (120 - hue) / 60), 255, 0);
    }
}
