using Selfcraft.Core.Client;

namespace Selfcraft.Core.Painting;

/// <summary>Die Formen des Fadenkreuzes (<see cref="ComfortOptions.CrossShape"/>); alle mit dunklem Saum, die Mitte ist die Mitte des Bildes.</summary>
public static partial class Glyphs
{
    /// <summary>Das Fadenkreuz in dieser Form; null: keins.</summary>
    public static Sheet? Cross(int shape) => shape switch
    {
        ComfortOptions.CrossNone => null,
        ComfortOptions.CrossGap => Stamp(Stuff.Chalk,
            ".....:::.....",
            ".....:a:.....",
            ".....:b:.....",
            ".....:a:.....",
            ".....:::.....",
            ":::::...:::::",
            ":9ab:...:ba9:",
            ":::::...:::::",
            ".....:::.....",
            ".....:a:.....",
            ".....:b:.....",
            ".....:9:.....",
            ".....:::....."),
        ComfortOptions.CrossDot => Stamp(Stuff.Chalk,
            ".:::.",
            ":aba:",
            ":bbb:",
            ":ab9:",
            ".:::."),
        ComfortOptions.CrossRing => Stamp(Stuff.Chalk,
            "...:::::...",
            "..:abbba:..",
            ".:a:::::a:.",
            ":a:.....:a:",
            ":b:.....:b:",
            ":b:.....:b:",
            ":b:.....:b:",
            ":a:.....:9:",
            ".:a:::::9:.",
            "..:abba9:..",
            "...:::::..."),
        ComfortOptions.CrossCorner => Stamp(Stuff.Chalk,
            "::::...::::",
            ":ab:...:ba:",
            ":b::...::b:",
            ":::.....:::",
            "...........",
            "...........",
            "...........",
            ":::.....:::",
            ":b::...::b:",
            ":a9:...:9a:",
            "::::...::::"),
        _ => Cross(),
    };

    /// <summary>Dasselbe Zeichen, jeder Punkt <paramref name="times"/> mal so breit und hoch.</summary>
    public static Sheet Bigger(Sheet from, int times)
    {
        if (times <= 1) return from;
        var to = new Sheet(from.W * times, from.H * times);
        for (int y = 0; y < to.H; y++)
        for (int x = 0; x < to.W; x++)
        {
            int at = y / times * from.W + x / times;
            to.What[y * to.W + x] = from.What[at];
            to.Tone[y * to.W + x] = from.Tone[at];
        }
        return to;
    }
}
