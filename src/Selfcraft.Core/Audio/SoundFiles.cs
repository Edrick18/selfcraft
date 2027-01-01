using System.Buffers.Binary;

namespace Selfcraft.Core.Audio;

/// <summary>Was im Kopf einer Ogg-Vorbis-Datei steht: Werte je Sekunde, Spuren, Dauer.</summary>
public readonly record struct OggInfo(int Rate, int Channels, double Seconds);

/// <summary>
/// Die Klangdateien im Ordner <c>sounds/</c>: <c>&lt;Klang&gt;_&lt;n&gt;.ogg</c>, der Klang heißt wie in <see cref="Sound"/>, die Spielarten zählen ab 0.
/// Gibt es zu einem Klang keine Datei, rechnet ihn <see cref="Synth"/>.
/// </summary>
public static class SoundFiles
{
    public const int Rate = 44100;

    /// <summary>Welcher Klang und welche Spielart, null bei einem fremden Namen.</summary>
    public static (Sound Sound, int Variant)? Parse(string file)
    {
        if (!file.EndsWith(".ogg", StringComparison.Ordinal)) return null;
        int cut = file.LastIndexOf('_');
        if (cut <= 0 || !int.TryParse(file.AsSpan(cut + 1, file.Length - cut - 5), System.Globalization.NumberStyles.None, null, out int variant)) return null;
        string name = file[..cut];
        return char.IsLetter(name[0]) && Enum.TryParse<Sound>(name, out var sound) && Enum.IsDefined(sound) && sound != Sound.None ? (sound, variant) : null;
    }

    public static string Name(Sound sound, int variant) => $"{sound}_{variant}.ogg";

    /// <summary>Je Klang die Dateien in der Reihenfolge ihrer Nummern; was keinen passenden Namen hat, steht in <paramref name="strange"/>.</summary>
    public static Dictionary<Sound, string[]> Sort(IEnumerable<string> files, List<string>? strange = null)
    {
        var found = new Dictionary<Sound, SortedDictionary<int, string>>();
        foreach (string file in files)
        {
            if (Parse(file) is not var (sound, variant)) strange?.Add(file);
            else
            {
                if (!found.TryGetValue(sound, out var list)) found[sound] = list = new();
                list[variant] = file;
            }
        }
        return found.ToDictionary(f => f.Key, f => f.Value.Values.ToArray());
    }

    /// <summary>Nur was rundum ist, darf zwei Spuren haben; alles andere hat einen Ort in der Welt.</summary>
    public static bool MayBeStereo(Sound s) =>
        s is Sound.LoopRain or Sound.LoopWind or Sound.LoopRoof or Sound.LoopCanopy or Sound.LoopFoliage or Sound.LoopNeedles or Sound.LoopUnder or Sound.Thunder
            or Sound.ThunderFar or Sound.LoopRumble or Sound.LoopHail or Sound.LoopSand;

    /// <summary>
    /// Bei Regen und Wind sind die Dateien keine Spielarten, sondern Stärken: 0 leicht, 1 stark. Das Spiel blendet zwischen ihnen, statt zu würfeln.
    /// </summary>
    public static bool ByStrength(Sound s) => s is Sound.LoopRain or Sound.LoopWind;

    /// <summary>Anteile der leichten und der starken Fassung (Faktoren, zusammen immer gleich laut) bei <paramref name="strength"/> 0 bis 1.</summary>
    public static (float Light, float Strong) Blend(float strength)
    {
        double t = System.Math.Clamp((strength - 0.25) / 0.55, 0, 1) * System.Math.PI / 2;
        return ((float)System.Math.Cos(t), (float)System.Math.Sin(t));
    }

    /// <summary>Liest den Kopf und das Ende einer Ogg-Vorbis-Datei; null, wenn es keine ist.</summary>
    public static OggInfo? Read(ReadOnlySpan<byte> data)
    {
        if (data.Length < 58 || !data.StartsWith("OggS"u8)) return null;
        int body = 27 + data[26];
        if (data.Length < body + 16 || data[body] != 1 || !data[(body + 1)..].StartsWith("vorbis"u8)) return null;
        int channels = data[body + 11], rate = BinaryPrimitives.ReadInt32LittleEndian(data[(body + 12)..]);
        int last = data.LastIndexOf("OggS"u8);
        long samples = BinaryPrimitives.ReadInt64LittleEndian(data[(last + 6)..]);
        return rate <= 0 || channels <= 0 ? null : new OggInfo(rate, channels, samples / (double)rate);
    }
}
