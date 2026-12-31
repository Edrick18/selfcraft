using Selfcraft.Core.Items;

namespace Selfcraft.Core.World;

public static partial class BlockIds
{
    /// <summary>Dritter Bereich des Zierats (<see cref="Clutter"/>): 49600–49999, je Stück acht Kennungen. Neues nur hinten anfügen.</summary>
    public const ushort ClutterDepthFrom = 49600, ClutterDepthEnd = 50000;
}

public static partial class Clutter
{
    /// <summary>So viele Stücke liegen im dritten Bereich; sie stehen am Ende von <see cref="All"/>.</summary>
    public const int DepthCount = 18;

    /// <summary>Stelle des ersten Stücks aus dem dritten Bereich.</summary>
    public static int DepthFirst => All.Length - DepthCount;

    private const ClutterGroup Dp = ClutterGroup.Depths;

    private const ClutterPlace Under = ClutterPlace.Under;

    /// <summary>Was in alten Bergwerken, Katakomben und Kellern steht, dazu Karren und Boot der Händler. Kennungen ab 49600: nur hinten anfügen.</summary>
    private static ClutterPiece[] Depths() =>
    [
        .. new[]
        {
            // ---------------- Bergwerk ----------------
            Solid("mine_cart", "Alte Grubenlore", Dp, Me, E3, Fl, B(1, 0, 0, 15, 13, 16)),
            Solid("mine_cart_tipped", "Umgekippte Grubenlore", Dp, Me, E3, Fl, B(1, 0, 0, 15, 11, 16)),
            Solid("windlass", "Alte Haspel", Dp, Wd, E1, Fl, B(1, 0, 4, 15, 14, 12)),
            Small("ore_heap", "Haufen aus taubem Gestein", Dp, Sn, E0, Fl, B(1, 0, 1, 15, 7, 15)),
            Small("miners_tools", "Altes Gezähe", Dp, Wd, E1, Le, B(2, 0, 0, 14, 14, 6)),
            Small("pit_lamp", "Rostige Grubenlampe", Dp, Me, E3, Ha, B(5, 3, 5, 11, 16, 11)) with { Light = 11, Flames = [new(8, 6.2f, 8)] },
            // ---------------- Katakomben ----------------
            Solid("sarcophagus", "Steinsarg", Dp, Sn, E2, Fl, B(2, 0, 0, 14, 11, 16)) with { Over = new(Back: 14) },
            Small("urn", "Alte Graburne", Dp, Ce, E0, Fl, B(4, 0, 4, 12, 12, 12)),
            Small("urn_row", "Reihe alter Urnen", Dp, Ce, E1, Le, B(0, 0, 0, 16, 11, 7)),
            Small("skull_stack", "Aufgeschichtete Schädel", Dp, Bn, E0, Le, B(1, 0, 0, 15, 12, 7)),
            Small("grave_tablet", "Verwitterte Grabtafel", Dp, Sn, E2, Wa, B(2, 2, 0, 14, 14, 2)),
            Small("votive_bowl", "Opferschale mit Kerzen", Dp, Ce, E1, Fl, B(3, 0, 3, 13, 7, 13)) with { Light = 9, Flames = [new(6, 5.4f, 7), new(10, 6.2f, 7.2f), new(8.2f, 4.6f, 10.2f)] },
            // ---------------- Keller und Lagerhalle ----------------
            Solid("wine_rack", "Altes Weinregal", Dp, Wd, E3, Fl, B(0, 0, 2, 16, 16, 14)),
            Solid("cask_rack", "Fasslager", Dp, Wd, E3, Fl, B(0, 0, 1, 16, 16, 15)),
            Solid("storage_rack", "Altes Lagerregal", Dp, Wd, E2, Fl, B(0, 0, 1, 16, 16, 15)) with { Over = new(Up: 13) },
            Small("hand_truck", "Alte Sackkarre", Dp, Wd, E3, Le, B(3, 0, 0, 13, 16, 8)),
            // ---------------- bei den Händlern ----------------
            Solid("handcart", "Alter Handkarren", Dp, Wd, E2, Fl, B(1, 0, 0, 15, 11, 16)) with { Over = new(Front: 14) },
            Solid("rowboat", "Altes Ruderboot", Dp, Wd, E1, Fl, B(0, 0, 1, 16, 9, 15)) with { Over = new(West: 18, East: 20) },
        }.Select(p => p with { In = Under }),
    ];
}
