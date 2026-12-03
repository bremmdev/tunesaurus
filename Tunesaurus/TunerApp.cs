using Microsoft.UI.Reactor;
using Microsoft.UI.Reactor.Core;
using Microsoft.UI.Reactor.Elements;
using Microsoft.UI.Xaml;
using Tunesaurus.Core;
using static Microsoft.UI.Reactor.Factories;

namespace Tunesaurus;

public sealed class TunerApp : Component
{
    private const string IconFont = "Segoe Fluent Icons";
    private const double MeterWidth = 480;

    public override Element Render()
    {
        // UseState has no lazy overload; UseMemo keeps file/device I/O out of the 20 Hz re-renders.
        var (settings, setSettings) = UseState(UseMemo(AppSettings.Load));
        var mic = UseMemo(() => new MicInput(Tuning.ByName(settings.Tuning)));
        var tone = UseMemo(() => new ReferenceTone());
        var (tuner, setTuner) = UseState(mic.State);
        var (error, setError) = UseState<string?>(null);
        var (devices, setDevices) = UseState(UseMemo(MicInput.Devices));
        var systemScheme = UseColorScheme();
        var (celebrationT, setCelebrationT) = UseState(-1.0);

        UseEffect(() =>
        {
            mic.StateChanged += setTuner;
            mic.Failed += setError;
            return () =>
            {
                mic.StateChanged -= setTuner;
                mic.Failed -= setError;
                mic.Dispose();
                tone.Dispose();
            };
        }, Array.Empty<object>());

        UseEffect(() =>
        {
            setError(null);
            mic.Start(settings.MicId);
            setTuner(mic.State);
            return mic.Stop;
        }, settings.MicId ?? "");

        // All strings ticked → strum the open strings and let the dino celebrate.
        // Listening pauses during the strum so the mic doesn't pick it up.
        UseEffect(() =>
        {
            if (!tuner.AllDone)
            {
                setCelebrationT(-1);
                return () => { };
            }
            mic.PauseFor(ReferenceTone.Duration + TimeSpan.FromMilliseconds(400));
            tone.PlayStrum(tuner.Tuning.Strings.Select(s => s.Frequency).ToArray());
            return DinoCelebration.Animate(setCelebrationT);
        }, tuner.AllDone);

        void Update(AppSettings next)
        {
            if (next == settings) return;
            setSettings(next);
            next.Save();
        }

        // WinUI selection events briefly report -1 (nothing selected) while items or selection change.
        void SelectTuning(int index)
        {
            if (index < 0 || Tuning.All[index] == tuner.Tuning) return;
            var tuning = Tuning.All[index];
            mic.SetTuning(tuning);
            setTuner(mic.State);
            Update(settings with { Tuning = tuning.Name });
        }

        // Clicking a string locks/unlocks it and plays its reference note.
        // Listening pauses meanwhile, otherwise the mic would "tune" the reference note itself.
        void ClickString(int index)
        {
            mic.ToggleLock(index);
            mic.PauseFor(ReferenceTone.Duration + TimeSpan.FromMilliseconds(200));
            tone.Play(tuner.Tuning.Strings[index].Frequency);
            setTuner(mic.State);
        }

        bool isDark = settings.Theme switch
        {
            "Dark" => true,
            "Light" => false,
            _ => systemScheme == ColorScheme.Dark,
        };
        var p = isDark ? Palette.Dark : Palette.Light;

        // --- Title bar: tuning, level, settings ---------------------------------------------

        int tuningIndex = Tuning.All.ToList().FindIndex(t => t.Name == tuner.Tuning.Name);
        var tuningPicker = ComboBox(Tuning.All.Select(t => t.Name).ToArray(), tuningIndex, SelectTuning)
            .Width(160)
            .VAlign(VerticalAlignment.Center)
            .AutomationName("Tuning")
            .Resources(r => AccentResources(r, p));

        var levelBar = Canvas(
                Border(null).Width(48).Height(6).CornerRadius(3).Background(p.Surface),
                Border(null).Width(Math.Max(6, 48 * tuner.Level)).Height(6).CornerRadius(3).Background(p.Accent))
            .Width(48).Height(6)
            .VAlign(VerticalAlignment.Center)
            .ToolTip("Input level");

        string[] micNames = ["Windows default", .. devices.Select(d => d.Name)];
        int micIndex = settings.MicId is null ? 0 : Math.Max(0, devices.ToList().FindIndex(d => d.Id == settings.MicId) + 1);

        var settingsPanel = VStack(8,
                TextBlock("Microphone").SemiBold(),
                ComboBox(micNames, micIndex, i => { if (i >= 0) Update(settings with { MicId = i == 0 ? null : devices[i - 1].Id }); })
                    .Width(260)
                    .AutomationName("Microphone"),
                TextBlock("Theme").SemiBold().Margin(0, 8, 0, 0),
                RadioButtons(AppSettings.Themes, Array.IndexOf(AppSettings.Themes, settings.Theme), i => { if (i >= 0) Update(settings with { Theme = AppSettings.Themes[i] }); }))
            .RequestedTheme(isDark ? ElementTheme.Dark : ElementTheme.Light)
            .Resources(r => AccentResources(r, p));

        var settingsButton = Flyout(
                Button(TextBlock("\uE713").FontFamily(IconFont).FontSize(16).Foreground(p.Text))
                    .AutomationName("Settings")
                    .Resources(FlatButton),
                settingsPanel)
            .Opened(() => setDevices(MicInput.Devices()));

        var titleBar = TitleBar("Tunesaurus")
            .NoIcon()
            .RightHeader(HStack(16, tuningPicker, levelBar, settingsButton).Margin(0, 0, 8, 0))
            .PreferredTheme(isDark ? WindowTitleBarTheme.Dark : WindowTitleBarTheme.Light);

        // --- Center: note, cents, meter, hint --------------------------------------------------

        var reading = tuner.Reading;
        string stateColor = reading is null ? p.Muted : reading.InTune ? p.InTune : p.OffTune;

        // The dino stays after its animation until the next pluck. The AllDone check also drops
        // a stray animation frame that lands after the celebration was cancelled.
        bool celebrating = tuner.AllDone && celebrationT >= 0 && (celebrationT < DinoCelebration.Seconds || reading is null);

        Element center = error is not null
            ? TextBlock(error).FontSize(16).Foreground(p.Muted).HAlign(HorizontalAlignment.Center).VAlign(VerticalAlignment.Center)
            : VStack(4,
                    TextBlock(reading is null ? "–" : tuner.Tuning.Strings[reading.StringIndex].Name)
                        .FontSize(64).Bold().Foreground(stateColor).HAlign(HorizontalAlignment.Center),
                    TextBlock(reading is null ? " " : FormatCents(reading.Cents))
                        .FontSize(18).Foreground(p.Muted).HAlign(HorizontalAlignment.Center),
                    Meter(reading, stateColor, p).Margin(0, 12, 0, 12),
                    TextBlock(Hint(reading)).FontSize(18).SemiBold().Foreground(stateColor).HAlign(HorizontalAlignment.Center))
                .HAlign(HorizontalAlignment.Center)
                .VAlign(VerticalAlignment.Center);

        if (celebrating && error is null)
            center = DinoCelebration.Render(celebrationT, p, isDark);

        // --- Strings -------------------------------------------------------------------------

        var strings = HStack(12, tuner.Tuning.Strings.Select((note, i) => StringButton(i, note, tuner, p, ClickString).WithKey($"string-{i}")).ToArray())
            .HAlign(HorizontalAlignment.Center)
            .Margin(0, 0, 0, 24);

        return Grid([GridSize.Star()], [GridSize.Auto, GridSize.Star(), GridSize.Auto],
                titleBar.Grid(row: 0),
                center.Grid(row: 1),
                strings.Grid(row: 2))
            .Background(p.Background)
            .RequestedTheme(isDark ? ElementTheme.Dark : ElementTheme.Light);
    }

    private static Element Meter(TunerReading? reading, string needleColor, Palette p)
    {
        double cents = Math.Clamp(reading?.Cents ?? 0, -50, 50);
        double x = MeterWidth / 2 + cents / 50 * (MeterWidth / 2);

        return Canvas(
                Border(null).Width(MeterWidth).Height(8).CornerRadius(4).Background(p.Surface).Canvas(0, 12),
                Border(null).Width(2).Height(20).Background(p.Muted).Canvas(MeterWidth / 2 - 1, 6),
                Border(null).Width(6).Height(32).CornerRadius(3).Background(needleColor).Canvas(x - 3, 0))
            .Width(MeterWidth)
            .Height(32)
            .HAlign(HorizontalAlignment.Center);
    }

    private static Element StringButton(int index, Note note, TunerState tuner, Palette p, Action<int> onClick)
    {
        bool locked = tuner.LockedString == index;
        bool active = tuner.Reading?.StringIndex == index;
        bool done = tuner.Done[index];

        string background = locked ? p.Accent : p.Surface;
        string foreground = locked ? p.OnAccent : p.Text;

        var content = HStack(4,
            TextBlock(note.Name).FontSize(16).SemiBold().Foreground(foreground),
            done ? TextBlock("\uE73E").FontFamily(IconFont).FontSize(12).Foreground(locked ? foreground : p.InTune).VAlign(VerticalAlignment.Center) : null,
            locked ? TextBlock("\uE72E").FontFamily(IconFont).FontSize(12).Foreground(foreground).VAlign(VerticalAlignment.Center) : null);

        // Colors live on the wrapping Border (plain properties update on re-render);
        // the Button itself stays transparent and only adds hover/press feedback.
        var button = Button(content, () => onClick(index))
            .HAlign(HorizontalAlignment.Stretch)
            .VAlign(VerticalAlignment.Stretch)
            .CornerRadius(6)
            .AutomationName($"String {index + 1}: {note.Name}{(locked ? ", locked" : "")}{(done ? ", tuned" : "")}")
            .ToolTip(locked ? "Play note and unlock" : "Play note and lock this string")
            .Resources(FlatButton);

        return Border(button)
            .Width(76)
            .Height(44)
            .CornerRadius(8)
            .Background(background)
            .WithBorder(active ? p.Accent : background, 2);
    }

    /// <summary>Transparent button with a neutral overlay on hover/press, valid in light and dark.</summary>
    private static void FlatButton(ResourceBuilder r) => r
        .Set("ButtonBackground", "Transparent")
        .Set("ButtonBackgroundPointerOver", "#1A808080")
        .Set("ButtonBackgroundPressed", "#33808080")
        .Set("ButtonBorderBrush", "Transparent")
        .Set("ButtonBorderBrushPointerOver", "Transparent")
        .Set("ButtonBorderBrushPressed", "Transparent");

    /// <summary>Replaces the Windows accent color with our teal in ComboBoxes and RadioButtons.</summary>
    private static void AccentResources(ResourceBuilder r, Palette p)
    {
        foreach (var state in new[] { "", "PointerOver", "Pressed" })
        {
            r.Set("RadioButtonOuterEllipseCheckedStroke" + state, p.Accent)
             .Set("RadioButtonOuterEllipseCheckedFill" + state, p.Accent);
        }
        r.Set("RadioButtonCheckGlyphFill", p.OnAccent)
         .Set("RadioButtonCheckGlyphFillPointerOver", p.OnAccent)
         .Set("RadioButtonCheckGlyphFillPressed", p.OnAccent)
         .Set("ComboBoxItemPillFillBrush", p.Accent);
    }

    private static string FormatCents(double cents)
    {
        int rounded = (int)Math.Round(cents);
        return rounded switch
        {
            > 0 => $"+{rounded}¢",
            < 0 => $"−{-rounded}¢",
            _ => "0¢",
        };
    }

    private static string Hint(TunerReading? reading) => reading switch
    {
        null => "Pluck a string",
        { InTune: true } => "In tune",
        { Cents: < 0 } => "Tune up ↑",
        _ => "Tune down ↓",
    };
}
