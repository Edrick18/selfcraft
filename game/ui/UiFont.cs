using System;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Lettering;

namespace Selfcraft.Game.Ui;

/// <summary>
/// Die Schriften der Oberfläche an einer Stelle: <see cref="Text"/> für alles, was man liest, <see cref="Heading"/> für Überschriften und Knöpfe.
/// Beide zeichnet <see cref="LetterFont"/>, sobald <see cref="Prepare"/> oder der erste Gebrauch es verlangt. Was sie nicht haben, etwa fremde Buchstaben in
/// Spielernamen, kommt aus der eingebauten Schrift.
/// </summary>
public static class UiFont
{
    private static readonly Lazy<LetterFont> Carved = new(() => new LetterFont(LetterCut.Heading));
    private static readonly Lazy<byte[]> TextFile = new(() => new LetterFont(LetterCut.Text).ToFile()), HeadingFile = new(() => Carved.Value.ToFile());

    private static Task? _drawing;
    private static Font? _text, _heading;

    /// <summary>Beide Schriften im Hintergrund zeichnen (zusammen etwa 0,1 s), gleich beim Programmstart. Wer sie vorher braucht, wartet auf sie.</summary>
    public static Task Prepare() => _drawing ??= Task.WhenAll(Task.Run(() => TextFile.Value), Task.Run(() => HeadingFile.Value));

    public static Font Text => _text ??= Load(TextFile, ThemeDB.FallbackFont);

    public static Font Heading => _heading ??= Load(HeadingFile, new FontVariation { BaseFont = ThemeDB.FallbackFont, VariationEmbolden = 0.7f });

    /// <summary>Die Umrisse der Überschriften, für Buchstaben als Körper.</summary>
    public static LetterFont HeadingShapes => Carved.Value;

    /// <summary>
    /// Ohne Einrasten auf ganze Bildpunkte: Es zöge den Lesetext bei 15 Punkt in die Höhe, sodass er schmaler wirkt als bei 14 und 16, und nähme den geschnitzten
    /// Buchstaben ihre Schieflage.
    /// </summary>
    private static FontFile Load(Lazy<byte[]> file, Font missing) => new() { Data = file.Value, Hinting = TextServer.Hinting.None, Fallbacks = [missing] };
}
