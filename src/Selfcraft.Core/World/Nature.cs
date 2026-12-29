using Selfcraft.Core.Items;

namespace Selfcraft.Core.World;

public static partial class BlockIds
{
    /// <summary>Die Gruppe Natur (<see cref="Nature"/>): weitere Wasserpflanzen, Korallen, Flechten, Matten, Ruinenfunde und verzweigtes Laub. 44000–45999.</summary>
    public const ushort NatureFrom = 44000, NatureTo = 46000;

    // ---------------- steht im Wasser: 44000–44199 ----------------

    public const ushort SpikedMilfoil = NatureFrom, NorthernMilfoil = NatureFrom + 1, ParrotFeather = NatureFrom + 2, SeaLace = NatureFrom + 3, IrishMoss = NatureFrom + 4;

    /// <summary>Seegras in Gelb, Orange und Rot; das grüne ist <see cref="Eelgrass"/>.</summary>
    public const ushort ColouredEelgrass = NatureFrom + 5;

    /// <summary>Weitere Farben und Formen lebender Korallen in der Reihenfolge von <see cref="Nature.Corals"/>.</summary>
    public const ushort MoreCoral0 = NatureFrom + 10;

    /// <summary>Knollen-, Glatt- und Kelchschwamm, je vier Farben (<see cref="Nature.SpongeColours"/>).</summary>
    public const ushort MoreSponge0 = NatureFrom + 40;

    public const ushort MoreAnemone0 = NatureFrom + 60;

    // Aufwuchs: haftet an jeder festen Fläche
    public const ushort ReefCrust0 = NatureFrom + 80, ReefRibbon0 = NatureFrom + 86, ReefFringe0 = NatureFrom + 90, WaterShroom0 = NatureFrom + 96, GrowthEnd = NatureFrom + 100;

    public const ushort FanWorms = NatureFrom + 100, BoneWorms = NatureFrom + 101;

    /// <summary>Tote Korallen im Wasser; an Land stehen sie als <see cref="DeadCoral0"/>.</summary>
    public const ushort DeadCoralInWater0 = NatureFrom + 110;

    public const ushort NatureWetEnd = NatureFrom + 200;

    // ---------------- steht an Land: ab 44200 ----------------

    public const ushort DeadCoral0 = NatureFrom + 200;

    /// <summary>Korallenfels in Braun, Grün und Blau; die ersten drei Farben sind <see cref="ReefRock"/>.</summary>
    public const ushort MoreReefRock = NatureFrom + 220;

    public const ushort CoralCobble = NatureFrom + 225, CoralFence = NatureFrom + 226;

    /// <summary>Bakterienmatten von der heißesten bis zur kühlsten.</summary>
    public const ushort HotMat0 = NatureFrom + 230;

    public const ushort BeardLichen = NatureFrom + 240, LaceLichen = NatureFrom + 241;

    /// <summary>Altes Heu: stehend, längs Z, längs X.</summary>
    public const ushort OldHay = NatureFrom + 250;

    /// <summary>Trockene Kadaver, je vier Richtungen.</summary>
    public const ushort DryCarcass0 = NatureFrom + 260;

    public const ushort Tule = NatureFrom + 290, TuleCut = NatureFrom + 291, TuleRoot = NatureFrom + 292;

    /// <summary>Verzweigtes Laub je Baumart (<see cref="TreeKind"/>); die Eiche hat <see cref="BranchyLeaves"/>, Bambus keines.</summary>
    public const ushort BranchyLeaves0 = NatureFrom + 300;
}

/// <summary>Wuchs der Korallen und Schwämme, die auch tot vorkommen. Die Reihenfolge steckt in den Kennungen.</summary>
public enum ReefForm : byte { Staghorn, Brain, Fan, Plate, Tube, Shrub, Table, Lump, Smooth, Vase }

/// <summary>Eine weitere lebende Koralle: Wuchs, Kennwort, Name und Farbe.</summary>
public sealed record ReefCoral(ReefForm Form, string Key, string Name, (int R, int G, int B) Rgb);

/// <summary>
/// Die Gruppe Natur (Vorbild: Vintage Story). Was davon im Wasser steht (<see cref="IsWet"/>), gehört zur Wasserwelt: <see cref="Waterlife.Is"/> fragt hier
/// nach, und damit gilt für diese Blöcke dasselbe wie für Tang und Koralle dort, vom Schwimmen bis zum Wasser, das beim Pflücken zurückbleibt. Der Rest steht
/// an Land. Die Kennungen gehören zum Paket Flora (<c>FloraPack.Nature.cs</c>).
/// </summary>
public static partial class Nature
{
    public static bool Is(ushort id) => id is >= BlockIds.NatureFrom and < BlockIds.NatureTo;

    /// <summary>Steht im Wasser und ist selbst Quellwasser. Nur Zahlen, denn jede Frage nach Wasser kommt hier vorbei.</summary>
    public static bool IsWet(ushort id) => id is >= BlockIds.NatureFrom and < BlockIds.NatureWetEnd;

    // ---------------- Farben und Formen ----------------

    public static readonly ReefCoral[] Corals =
    [
        new(ReefForm.Tube, "tube_brown", "Röhrenkoralle, braun", (126, 92, 62)), new(ReefForm.Tube, "tube_green", "Röhrenkoralle, grün", (104, 128, 78)),
        new(ReefForm.Tube, "tube_orange", "Röhrenkoralle, orange", (184, 108, 56)), new(ReefForm.Tube, "tube_pink", "Röhrenkoralle, rosa", (184, 122, 132)),
        new(ReefForm.Tube, "tube_red", "Röhrenkoralle, rot", (156, 62, 54)), new(ReefForm.Tube, "tube_yellow", "Röhrenkoralle, gelb", (180, 154, 78)),
        new(ReefForm.Shrub, "shrub_blue", "Strauchkoralle, blau", (88, 108, 146)), new(ReefForm.Shrub, "shrub_orange", "Strauchkoralle, orange", (184, 110, 60)),
        new(ReefForm.Shrub, "shrub_purple", "Strauchkoralle, violett", (122, 86, 130)), new(ReefForm.Shrub, "shrub_red", "Strauchkoralle, rot", (154, 64, 56)),
        new(ReefForm.Shrub, "shrub_tan", "Strauchkoralle, hell", (180, 158, 120)), new(ReefForm.Shrub, "shrub_yellow", "Strauchkoralle, gelb", (178, 152, 76)),
        new(ReefForm.Fan, "fan_blue", "Fächerkoralle, blau", (90, 110, 148)), new(ReefForm.Fan, "fan_orange", "Fächerkoralle, orange", (186, 114, 62)),
        new(ReefForm.Fan, "fan_tan", "Fächerkoralle, hell", (178, 158, 122)),
        new(ReefForm.Staghorn, "staghorn_brown", "Geweihkoralle, braun", (124, 92, 66)), new(ReefForm.Staghorn, "staghorn_purple", "Geweihkoralle, violett", (124, 90, 132)),
        new(ReefForm.Staghorn, "staghorn_red", "Geweihkoralle, rot", (158, 70, 58)),
        new(ReefForm.Brain, "brain_blue", "Hirnkoralle, blau", (94, 112, 142)), new(ReefForm.Brain, "brain_yellow", "Hirnkoralle, gelb", (178, 152, 80)),
        new(ReefForm.Plate, "plate_blue", "Tellerkoralle, blau", (92, 110, 140)), new(ReefForm.Plate, "plate_orange", "Tellerkoralle, orange", (180, 110, 64)),
        new(ReefForm.Plate, "plate_yellow", "Tellerkoralle, gelb", (178, 154, 86)),
    ];

    /// <summary>Farben der weiteren Schwämme.</summary>
    public static readonly (string Key, string Name, (int R, int G, int B) Rgb)[] SpongeColours =
        [("blue", "blau", (90, 112, 144)), ("brown", "braun", (128, 96, 66)), ("red", "rot", (152, 68, 56)), ("yellow", "gelb", (182, 156, 80))];

    /// <summary>Weitere Anemonen: Fangarme, ihre Spitzen und der Fuß.</summary>
    public static readonly (string Key, string Name, (int R, int G, int B) Arm, (int R, int G, int B) Tip, (int R, int G, int B) Foot)[] Anemones =
    [
        ("blue", "blau", (74, 100, 140), (142, 172, 200), (70, 84, 110)), ("green", "grün", (92, 124, 72), (164, 188, 118), (96, 96, 64)),
        ("red", "rot", (150, 54, 50), (206, 122, 104), (112, 52, 46)), ("yellow", "gelb", (182, 150, 74), (222, 204, 146), (140, 108, 66)),
        ("mix_pink", "rosa und grün", (112, 130, 84), (206, 128, 146), (128, 88, 84)), ("mix_violet", "violett und gelb", (118, 82, 128), (208, 184, 104), (92, 68, 96)),
        ("mix_white", "weiß und braun", (140, 108, 78), (222, 216, 200), (116, 88, 66)),
        ("stripe_red", "rot gestreift", (172, 84, 70), (226, 206, 188), (132, 74, 62)), ("stripe_blue", "blau gestreift", (90, 116, 150), (214, 222, 224), (78, 92, 112)),
        ("stripe_green", "grün gestreift", (104, 128, 82), (220, 220, 186), (92, 100, 70)),
    ];

    public static readonly (string Key, string Name, (int R, int G, int B) Rgb)[] CrustColours =
    [
        ("blue", "blau", (90, 110, 142)), ("brown", "braun", (120, 92, 66)), ("orange", "orange", (184, 112, 60)), ("red", "rot", (150, 64, 56)),
        ("tan", "hell", (178, 158, 122)), ("yellow", "gelb", (180, 154, 80)),
    ];

    public static readonly (string Key, string Name, (int R, int G, int B) Rgb)[] RibbonColours =
        [("blue", "blau", (94, 116, 152)), ("orange", "orange", (190, 116, 62)), ("red", "rot", (158, 62, 56)), ("yellow", "gelb", (186, 160, 84))];

    public static readonly (string Key, string Name, (int R, int G, int B) Rgb)[] FringeColours =
    [
        ("blue", "blau", (98, 122, 158)), ("green", "grün", (106, 134, 84)), ("purple", "violett", (130, 94, 140)), ("red", "rot", (162, 70, 62)),
        ("white", "weiß", (206, 204, 192)), ("yellow", "gelb", (188, 164, 90)),
    ];

    public static readonly (string Key, string Name, (int R, int G, int B) Rgb)[] ShroomColours =
        [("blue", "blau", (92, 112, 146)), ("brown", "braun", (130, 98, 68)), ("red", "rot", (152, 70, 60)), ("yellow", "gelb", (180, 154, 84))];

    /// <summary>Farben des neuen Korallenfelses.</summary>
    public static readonly (string Key, string Name, (int R, int G, int B) Rgb)[] RockColours =
        [("brown", "braun", (122, 98, 76)), ("green", "grün", (106, 122, 88)), ("blue", "blau", (96, 112, 134))];

    /// <summary>Tote Formen: Kennwort und Name. Alle sind bleich.</summary>
    public static readonly (string Key, string Name)[] DeadForms =
    [
        ("staghorn", "Tote Geweihkoralle"), ("brain", "Tote Hirnkoralle"), ("fan", "Tote Fächerkoralle"), ("plate", "Tote Tellerkoralle"), ("tube", "Tote Röhrenkoralle"),
        ("shrub", "Tote Strauchkoralle"), ("table", "Tote Tischkoralle"), ("lump", "Toter Knollenschwamm"), ("smooth", "Toter Glattschwamm"), ("vase", "Toter Kelchschwamm"),
    ];

    /// <summary>Matten an heißen Quellen: Temperatur in °C, von innen nach außen (Vintage Story: hotspringbacteria).</summary>
    public static readonly (int Celsius, string Colour, (int R, int G, int B) Rgb)[] Mats =
        [(87, "gelb", (190, 164, 82)), (74, "orange", (184, 112, 54)), (65, "rostbraun", (134, 78, 48)), (55, "grün", (92, 104, 58))];

    public static readonly (string Key, string Name, byte High)[] Carcasses =
    [
        ("tiny", "Winziger trockener Kadaver", 3), ("small", "Kleiner trockener Kadaver", 5), ("medium", "Trockener Kadaver", 6), ("large", "Großer trockener Kadaver", 7),
        ("sitting", "Vertrockneter Mensch, sitzend", 12), ("lying", "Vertrockneter Mensch, liegend", 5),
    ];

    /// <summary>Die Baumarten mit eigenem verzweigtem Laub: alle außer Eiche (hat es schon) und Bambus (hat keines).</summary>
    public static readonly TreeKind[] BranchyKinds = [.. Enumerable.Range((int)TreeKind.Birch, (int)TreeKind.CrimsonKing - (int)TreeKind.Birch + 1).Select(i => (TreeKind)i)];

    // ---------------- Kennungen ----------------

    public static ushort Coral(int index) => (ushort)(BlockIds.MoreCoral0 + index);

    /// <summary>Eine der weiteren lebenden Korallen?</summary>
    public static bool IsCoral(ushort id) => id >= BlockIds.MoreCoral0 && id < BlockIds.MoreCoral0 + 23;

    /// <summary>Ein Fächer der Gruppe, lebend oder tot: im Fach und in der Hand steht er mit der Fläche zum Auge.</summary>
    public static bool IsFan(ushort id) => id == Dead(ReefForm.Fan) || IsCoral(id) && Corals[id - BlockIds.MoreCoral0].Form == ReefForm.Fan;

    /// <summary>Kennungen der weiteren Korallen dieses Wuchses.</summary>
    public static IEnumerable<ushort> CoralsOf(ReefForm form) => Enumerable.Range(0, Corals.Length).Where(i => Corals[i].Form == form).Select(Coral);

    /// <summary><paramref name="shape"/> 0 Knollen-, 1 Glatt-, 2 Kelchschwamm.</summary>
    public static ushort Sponge(int shape, int colour) => (ushort)(BlockIds.MoreSponge0 + shape * 4 + colour);

    public static bool IsSponge(ushort id) => id >= BlockIds.MoreSponge0 && id < BlockIds.MoreSponge0 + 12;

    public static bool IsAnemone(ushort id) => id >= BlockIds.MoreAnemone0 && id < BlockIds.MoreAnemone0 + 10;

    /// <summary>Haftet an jeder festen Fläche: Krusten, Rüschen, Fransen und Wasserpilze.</summary>
    public static bool IsGrowth(ushort id) => id is >= BlockIds.ReefCrust0 and < BlockIds.GrowthEnd;

    public static ushort Dead(ReefForm form, bool inWater = false) => (ushort)((inWater ? BlockIds.DeadCoralInWater0 : BlockIds.DeadCoral0) + (int)form);

    public static bool IsDead(ushort id) => id >= BlockIds.DeadCoral0 && id < BlockIds.DeadCoral0 + 10;

    public static bool IsDeadInWater(ushort id) => id >= BlockIds.DeadCoralInWater0 && id < BlockIds.DeadCoralInWater0 + 10;

    public static bool IsReefRock(ushort id) => id is >= BlockIds.MoreReefRock and < BlockIds.MoreReefRock + 3;

    public static ushort Mat(int step) => (ushort)(BlockIds.HotMat0 + step);

    public static bool IsMat(ushort id) => id >= BlockIds.HotMat0 && id < BlockIds.HotMat0 + 4;

    public static bool IsLichen(ushort id) => id is BlockIds.BeardLichen or BlockIds.LaceLichen;

    public static bool IsHay(ushort id) => id is >= BlockIds.OldHay and < BlockIds.OldHay + 3;

    /// <summary>Beim Setzen nach der angeklickten Fläche wie der Heuballen (0/1 = ±X, 4/5 = ±Z), sonst aufrecht.</summary>
    public static ushort HayPlaced(ushort id, int face) => id != BlockIds.OldHay ? id : (ushort)(id + (face is 0 or 1 ? 2 : face is 4 or 5 ? 1 : 0));

    /// <summary>Kachel und Drehung einer Fläche: die Halmenden an den Enden der Achse.</summary>
    public static (int Tile, int Turn) HayFace(BlockDef def, int f)
    {
        int axis = def.Id - BlockIds.OldHay, along = f / 2; // 0 oben und unten, 1 ±X, 2 ±Z
        bool end = axis == 0 ? along == 0 : axis == 1 ? along == 2 : along == 1;
        return end ? (def.TileTop, 0) : (def.TileSide, axis == 2 || axis == 1 && along == 1 ? 1 : 0);
    }

    public static ushort Carcass(int kind, int facing = 0) => (ushort)(BlockIds.DryCarcass0 + kind * 4 + facing);

    public static bool IsCarcass(ushort id) => id >= BlockIds.DryCarcass0 && id < BlockIds.DryCarcass0 + 24;

    public static bool IsTule(ushort id) => id is BlockIds.Tule or BlockIds.TuleCut;

    public static bool HasBranchy(TreeKind kind) => kind <= TreeKind.CrimsonKing;

    /// <summary>Verzweigtes Laub dieser Art; beim Bambus, der keines hat, sein gewöhnliches.</summary>
    public static ushort Branchy(TreeKind kind) => kind == TreeKind.Oak ? BlockIds.BranchyLeaves : HasBranchy(kind) ? (ushort)(BlockIds.BranchyLeaves0 + (int)kind) : Trees.Def(kind).Leaves;

    /// <summary>Verzweigtes Laub irgendeiner Art, auch das der Eiche.</summary>
    public static bool IsBranchy(ushort id) => id == BlockIds.BranchyLeaves || id > BlockIds.BranchyLeaves0 && id <= BlockIds.BranchyLeaves0 + (int)TreeKind.CrimsonKing;

    /// <summary>Das gewöhnliche Laub derselben Art; alles andere bleibt, wie es ist.</summary>
    public static ushort PlainLeaves(ushort id) => id == BlockIds.BranchyLeaves ? BlockIds.Leaves : IsBranchy(id) ? Trees.Def((TreeKind)(id - BlockIds.BranchyLeaves0)).Leaves : id;

    /// <summary>Hat vier Richtungen: erste Kennung, sonst 0.</summary>
    public static ushort FacingBase(ushort id) => IsCarcass(id) ? (ushort)(id - (id - BlockIds.DryCarcass0) % 4) : (ushort)0;

    /// <summary>
    /// Der Gegenstand zu einem Block: tote Korallen aus dem Wasser sind dieselben wie an Land, Kadaver und Heu haben Richtungen, die Teichbinse trägt man
    /// als Wurzelstock.
    /// </summary>
    public static ushort ItemOf(ushort id) => IsDeadInWater(id) ? (ushort)(id - BlockIds.DeadCoralInWater0 + BlockIds.DeadCoral0)
        : IsCarcass(id) ? FacingBase(id) : IsHay(id) ? BlockIds.OldHay : IsTule(id) ? BlockIds.TuleRoot : id;

    /// <summary>Gibt es nur in der Welt, nicht als eigenen Gegenstand.</summary>
    public static bool WorldOnly(ushort id) => ItemOf(id) != id || id != BlockIds.BranchyLeaves && IsBranchy(id);

    /// <summary>So viele Abwandlungen baut der Mesher je Stelle an Land, 1 für ein festes Modell.</summary>
    public static int Variants(ushort id) => IsDead(id) || IsLichen(id) || IsTule(id) ? 8 : 1;

    /// <summary>Schwimmt mit seinen Blättern auf ruhigem Wasser: Seerosen und Laichkraut (<c>Blocks.WildsShore.cs</c>).</summary>
    public static bool Swims(ushort id) => id is BlockIds.WaterLily or BlockIds.WaterLilyBloom or BlockIds.Pondweed;

    /// <summary>Sucht sich beim Setzen selbst seinen Platz (<c>GameServer.NaturePlaceFor</c>).</summary>
    public static bool PlacesItself(ushort id) => IsWet(id) || IsDead(id) || IsLichen(id) || Swims(id) || id == BlockIds.TuleRoot;

    // ---------------- Absterben ----------------

    /// <summary>
    /// Was aus einer lebenden Koralle oder einem Schwamm wird, wenn sie zu lange nicht im Wasser sind, sonst 0. Weichkorallen, Anemonen und Aufwuchs haben
    /// kein Skelett, sie verfaulen.
    /// </summary>
    public static ushort DeadOf(ushort id) =>
        IsCoral(id) ? Dead(Corals[id - BlockIds.MoreCoral0].Form)
        : Waterlife.IsFirstCoral(id) ? Dead((ReefForm)(int)Waterlife.FormOf(id))
        : IsSponge(id) ? Dead((ReefForm)((int)ReefForm.Lump + (id - BlockIds.MoreSponge0) / 4))
        : id switch
        {
            BlockIds.TableCoral => Dead(ReefForm.Table),
            BlockIds.WallCoral => Dead(ReefForm.Plate),
            BlockIds.ColdCoral => Dead(ReefForm.Shrub),
            BlockIds.Sponge => Dead(ReefForm.Smooth),
            BlockIds.TubeSponge or BlockIds.GlassSponge => Dead(ReefForm.Vase),
            _ => NatureItems.IsLivePiece(id) ? NatureItems.DeadPiece : (ushort)0,
        };

    /// <summary>
    /// Wie lange etwas aus dem Riff außerhalb des Wassers lebt (Vintage Story): Teller, Schwämme und Korallenstücke einen Tag und dann sechs am Absterben,
    /// die übrigen Korallen drei und vier, Anemonen einen und bis zu drei.
    /// </summary>
    public static (double FreshHours, double TransitionHours, double Rot)? Perish(ushort id)
    {
        if (IsAnemone(id) || id is BlockIds.SeaAnemone or BlockIds.SoftCoral) return (24, 48, 0.5);
        if (IsGrowth(id) && id < BlockIds.WaterShroom0 || id is BlockIds.FanWorms or BlockIds.BoneWorms) return (24, 48, 0.25);
        ushort dead = DeadOf(id);
        if (dead == 0) return null;
        return dead == NatureItems.DeadPiece || (dead - BlockIds.DeadCoral0) is (int)ReefForm.Plate or >= (int)ReefForm.Table ? (24, 144, 1) : (72, 96, 1);
    }
}
