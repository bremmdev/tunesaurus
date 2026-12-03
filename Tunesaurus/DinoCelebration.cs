using System.Diagnostics;
using System.Numerics;
using Microsoft.UI.Reactor;
using Microsoft.UI.Reactor.Core;
using Microsoft.UI.Xaml;
using static Microsoft.UI.Reactor.Factories;

namespace Tunesaurus;

/// <summary>
/// The "all strings in tune" moment: the Tunesaurus rex (same character as the app icon) stomps up into the center with a RAWR! speech bubble
/// (the app strums the open strings at the same time, see <see cref="ReferenceTone.PlayStrum"/>).
/// </summary>
public static class DinoCelebration
{
    public const double Seconds = 3.0;

    /// <param name="t">Seconds since the celebration started; anything ≥ <see cref="Seconds"/> is the resting pose.</param>
    public static Element Render(double t, Palette p, bool isDark)
    {
        double rise = EaseOutBack(Math.Clamp(t / 0.5, 0, 1));
        double stomp = t is > 0.5 and < 1.3 ? Math.Sin((t - 0.5) * 30) * 4 * (1.3 - t) : 0;
        double bubble = Math.Clamp((t - 0.45) / 0.25, 0, 1);

        var dino = Image(RexArt(isDark)).Width(128).Height(128)
            .AccessibilityHidden() // decorative; the group is announced as "All strings in tune"
            .Translation((float)stomp, (float)(160 * (1 - rise)), 0)
            .VAlign(VerticalAlignment.Center);

        var speech = Border(
                VStack(2,
                    TextBlock("RAWR!").FontFamily(TunerApp.AppFont).FontSize(30).FontWeight(Microsoft.UI.Text.FontWeights.ExtraBold).Foreground(p.OnAccent),
                    TextBlock("All strings in tune").FontFamily(TunerApp.AppFont).FontSize(15).Bold().Foreground(p.OnAccent)))
            .Background(p.Accent)
            .CornerRadius(16)
            .Padding(18, 12)
            .VAlign(VerticalAlignment.Center)
            .CenterPoint(new Vector3(0, 30, 0))
            .Scale((float)(0.6 + 0.4 * EaseOutBack(bubble)))
            .Opacity(bubble);

        return HStack(20, dino, speech)
            .HAlign(HorizontalAlignment.Center)
            .VAlign(VerticalAlignment.Center)
            .AutomationName("All strings in tune");
    }

    /// <summary>The rex artwork (no tile) in the colors for the current theme.</summary>
    public static string RexArt(bool isDark) =>
        Path.Combine(AppContext.BaseDirectory, "Assets", isDark ? "rex-dark.svg" : "rex-light.svg");

    /// <summary>
    /// Calls <paramref name="onFrame"/> with the elapsed seconds ~60 times a second (from a background
    /// thread), ending with exactly <see cref="Seconds"/>. Returns an action that stops it.
    /// </summary>
    public static Action Animate(Action<double> onFrame)
    {
        var cts = new CancellationTokenSource();
        var clock = Stopwatch.StartNew();
        _ = Task.Run(async () =>
        {
            try
            {
                while (!cts.IsCancellationRequested && clock.Elapsed.TotalSeconds < Seconds)
                {
                    onFrame(clock.Elapsed.TotalSeconds);
                    await Task.Delay(16);
                }
                if (!cts.IsCancellationRequested) onFrame(Seconds);
            }
            catch (InvalidOperationException)
            {
                // Window closed mid-animation.
            }
        });
        return cts.Cancel;
    }

    private static double EaseOutBack(double x)
    {
        const double c1 = 1.70158, c3 = c1 + 1;
        return 1 + c3 * Math.Pow(x - 1, 3) + c1 * Math.Pow(x - 1, 2);
    }
}
