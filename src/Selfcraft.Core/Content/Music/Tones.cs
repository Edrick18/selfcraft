namespace Selfcraft.Core.Content;

/// <summary>Eine Aufnahme: klingender Ton (MIDI-Nummer) und die Schleife des gehaltenen Tons in Sekunden (0: ohne, er klingt aus).</summary>
public readonly record struct ToneTake(int Note, double LoopFrom, double LoopTo);

/// <summary>Welche Töne aufgenommen sind, je Instrument in der Reihenfolge der Dateien (sounds/&lt;Klang&gt;_&lt;n&gt;.ogg). Gemessen beim Schneiden, nicht von Hand ändern.</summary>
public static class Tones
{
    public static ToneTake[] Of(Instrument kind) => kind switch
    {
        Instrument.Ocarina => Ocarina, Instrument.Recorder => Recorder, Instrument.Lute => Lute, Instrument.Harp => Harp, Instrument.Piano => Piano, _ => [],
    };

    private static ToneTake[] Table(params (int Note, double From, double To)[] rows) => [.. rows.Select(r => new ToneTake(r.Note, r.From, r.To))];

    private static readonly ToneTake[] Ocarina = Table(
        (69, 1.48000, 3.87363), (71, 1.22000, 3.60161), (73, 1.32000, 5.12977), (74, 1.88000, 4.13950), (76, 1.12000, 3.74211), (78, 1.14000, 4.14263),
        (80, 1.12000, 3.33848), (81, 1.38000, 4.87499), (82, 1.14000, 3.56948), (84, 0.98000, 3.22177), (85, 0.96000, 3.45950));

    private static readonly ToneTake[] Recorder = Table(
        (72, 1.74000, 4.40020), (74, 1.22000, 3.93392), (76, 1.58000, 5.31170), (78, 1.56000, 4.40444), (80, 0.90000, 3.30946), (82, 1.36000, 5.04943),
        (84, 1.06000, 3.68306), (86, 1.88000, 4.40218), (88, 1.68000, 5.90608), (90, 1.56000, 5.45776), (91, 1.80000, 5.92322), (94, 1.84000, 4.44796),
        (96, 1.62000, 5.08220));

    private static readonly ToneTake[] Lute = Table(
        (50, 0, 0), (52, 0, 0), (54, 0, 0), (55, 0, 0), (57, 0, 0), (59, 0, 0), (61, 0, 0), (62, 0, 0), (64, 0, 0), (66, 0, 0), (67, 0, 0), (69, 0, 0),
        (71, 0, 0), (73, 0, 0), (74, 0, 0), (76, 0, 0), (78, 0, 0), (79, 0, 0), (81, 0, 0));

    private static readonly ToneTake[] Harp = Table(
        (36, 0, 0), (40, 0, 0), (42, 0, 0), (44, 0, 0), (46, 0, 0), (48, 0, 0), (52, 0, 0), (54, 0, 0), (56, 0, 0), (58, 0, 0), (60, 0, 0), (64, 0, 0),
        (66, 0, 0), (68, 0, 0), (70, 0, 0), (72, 0, 0), (76, 0, 0), (78, 0, 0), (80, 0, 0), (82, 0, 0), (84, 0, 0), (88, 0, 0), (90, 0, 0), (92, 0, 0));

    private static readonly ToneTake[] Piano = Table(
        (21, 0, 0), (25, 0, 0), (29, 0, 0), (33, 0, 0), (37, 0, 0), (41, 0, 0), (45, 0, 0), (49, 0, 0), (53, 0, 0), (57, 0, 0), (61, 0, 0), (65, 0, 0),
        (69, 0, 0), (73, 0, 0), (77, 0, 0), (81, 0, 0), (85, 0, 0), (89, 0, 0), (93, 0, 0), (97, 0, 0), (101, 0, 0), (105, 0, 0));
}
