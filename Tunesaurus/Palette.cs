namespace Tunesaurus;

/// <summary>Tailwind slate grays, teal chrome, green = in tune, amber = needs tuning.</summary>
public sealed record Palette(
    string Background,
    string Surface,
    string Text,
    string Muted,
    string Accent,
    string OnAccent,
    string InTune,
    string OffTune)
{
    public static readonly Palette Light = new(
        Background: "#F8FAFC", // slate-50
        Surface: "#E2E8F0",    // slate-200
        Text: "#0F172A",       // slate-900
        Muted: "#64748B",      // slate-500
        Accent: "#0F766E",     // teal-700
        OnAccent: "#FFFFFF",
        InTune: "#16A34A",     // green-600
        OffTune: "#B45309");   // amber-700

    public static readonly Palette Dark = new(
        Background: "#0F172A", // slate-900
        Surface: "#1E293B",    // slate-800
        Text: "#F1F5F9",       // slate-100
        Muted: "#94A3B8",      // slate-400
        Accent: "#5EEAD4",     // teal-300
        OnAccent: "#0F172A",   // slate-900
        InTune: "#4ADE80",     // green-400
        OffTune: "#FCD34D");   // amber-300
}
