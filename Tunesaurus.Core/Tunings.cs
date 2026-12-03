namespace Tunesaurus.Core;

/// <summary>A note as written in a tuning (e.g. "Ab", octave 2), with its frequency at A4 = 440 Hz.</summary>
public sealed record Note(string Name, int Octave)
{
    private static readonly Dictionary<char, int> Semitones = new()
    {
        ['C'] = 0, ['D'] = 2, ['E'] = 4, ['F'] = 5, ['G'] = 7, ['A'] = 9, ['B'] = 11,
    };

    /// <summary>MIDI note number (A4 = 69).</summary>
    public int Midi
    {
        get
        {
            int semitone = Semitones[Name[0]];
            if (Name.Length > 1) semitone += Name[1] == '#' ? 1 : -1;
            return 12 * (Octave + 1) + semitone;
        }
    }

    public double Frequency => 440.0 * Math.Pow(2, (Midi - 69) / 12.0);

    /// <summary>Parses "E2", "Ab2", "C#3".</summary>
    public static Note Parse(string text) => new(text[..^1], int.Parse(text[^1..]));

    public override string ToString() => $"{Name}{Octave}";
}

/// <summary>A named tuning: string notes from lowest to highest. Any number of strings.</summary>
public sealed record Tuning(string Name, IReadOnlyList<Note> Strings)
{
    private static Tuning Of(string name, string notes) =>
        new(name, notes.Split(' ').Select(Note.Parse).ToArray());

    public static readonly IReadOnlyList<Tuning> All =
    [
        Of("E Standard", "E2 A2 D3 G3 B3 E4"),
        Of("Eb Standard", "Eb2 Ab2 Db3 Gb3 Bb3 Eb4"),
        Of("D Standard", "D2 G2 C3 F3 A3 D4"),
        Of("C# Standard", "C#2 F#2 B2 E3 G#3 C#4"),
        Of("C Standard", "C2 F2 Bb2 Eb3 G3 C4"),
        Of("B Standard", "B1 E2 A2 D3 F#3 B3"),
        Of("Drop D", "D2 A2 D3 G3 B3 E4"),
        Of("Drop C#", "C#2 G#2 C#3 F#3 A#3 D#4"),
        Of("Drop C", "C2 G2 C3 F3 A3 D4"),
        Of("Drop B", "B1 F#2 B2 E3 G#3 C#4"),
        Of("Drop A", "A1 E2 A2 D3 F#3 B3"),
    ];

    public static Tuning Default => All[0];

    public static Tuning ByName(string? name) => All.FirstOrDefault(t => t.Name == name) ?? Default;
}
