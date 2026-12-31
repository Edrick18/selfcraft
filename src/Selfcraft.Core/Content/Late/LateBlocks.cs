using Selfcraft.Core.Math;
using Selfcraft.Core.World;
using T = Selfcraft.Core.Content.LateTiles;

namespace Selfcraft.Core.Content;

/// <summary>
/// Die Blöcke der Gruppe „Zweite Ausführungen“ (<see cref="LateIds"/>). Sie sind gebaut wie die der Moderne (<see cref="ModernKind"/>), liegen aber hinter
/// deren Nummern; <see cref="Modern.KindAt"/> fragt hier nach. Alle Zahlen vorläufig (Entwurf von Claude).
/// </summary>
public static class LateBlocks
{
    // ---------------- Betten ----------------

    /// <summary>Abstand vom Fußteil zum Kopfteil in den Kennungen: bei Matratze und Zelt, bei den Betten mit Strom; und die geschlossene Haube.</summary>
    public const int SoftHeadStep = 4, HeadStep = 8, ClosedStep = 16;

    /// <summary>So viel zieht das Massagebett, solange jemand darin liegt, sonst nur seine Uhr; und die Schlafkapsel mit Lüftung und Heizung.</summary>
    public const double MassageWatts = 80, MassageIdleWatts = 2, CapsuleWatts = 90, CapsuleIdleWatts = 5;

    /// <summary>
    /// Massagebett: Auf dem laufenden Bett schläft man schon ein, wenn man nur etwas müde ist (sonst <see cref="Sleeping.TiredEnough"/>), und wird so viel
    /// schneller ausgeschlafen.
    /// </summary>
    public const double NapTired = 3, MassageRest = 1.35;

    /// <summary>Schlafkapsel: So warm oder kühl hält die Klimaanlage die Luft unter der Haube (°C).</summary>
    public const double CapsuleClimate = 20;

    public const byte ShroomLight = 9, PaintLight = 5, CandleLight = 11;

    public static readonly ModernKind[] Kinds =
    [
        new(LateIds.MassageBed, "massage_bed", "Massagebett")
        {
            Faced = true, HasOn = true, Extra = 16, Part = ElectricPart.Device, Solid = false, Hardness = 1, Material = BlockMaterial.Wood, Tile = T.Padding,
            Box = _ => (0, 0, 0, 16, 11, 16), Tune = (d, _) => d with { NeedsSupport = true },
        },
        new(LateIds.Capsule, "sleep_capsule", "Schlafkapsel")
        {
            Faced = true, HasOn = true, Extra = 32, Part = ElectricPart.Device, Solid = false, Hardness = 1.6f, Tile = T.CapsuleShell,
            Box = _ => (0, 0, 0, 16, 15, 16), Light = 6,
            // das Licht sitzt am Kopfende
            Tune = (d, n) => d with { NeedsSupport = true, LightEmission = (n & HeadStep) != 0 ? d.LightEmission : (byte)0 },
        },
        new(LateIds.AirMattress, "air_mattress", "Luftmatratze")
        {
            Faced = true, Extra = 8, Solid = false, Hardness = 0.4f, Material = BlockMaterial.Plant, Tile = T.Flock,
            Box = _ => (0, 0, 0, 16, 5, 16), Tune = (d, _) => d with { NeedsSupport = true }, // sie schwimmt auch, das prüft der Server
        },
        new(LateIds.BivouacTent, "bivouac_tent", "Biwakzelt")
        {
            Faced = true, Extra = 8, Solid = false, Hardness = 0.5f, Material = BlockMaterial.Plant, Tile = T.Tent,
            Box = _ => (0, 0, 0, 16, 14, 16), Tune = (d, _) => d with { NeedsSupport = true },
        },
        new(LateIds.ShroomLantern, "shroom_lantern", "Pilzleuchte")
        {
            Hardness = 0.6f, Tile = T.Nickel, Interactable = false, Light = ShroomLight,
            Box = _ => (4, 0, 4, 12, 13, 12), Tune = (d, _) => d with { NeedsSupport = true },
        },
        new(LateIds.GlowPaint, "glow_paint", "Leuchtfarbe")
        {
            Extra = 6, Solid = false, Hardness = 0.3f, Material = BlockMaterial.Plant, Tile = T.Glow, Interactable = false, Light = PaintLight, Box = PaintBox,
        },
        new(LateIds.Cutlery, "cupronickel_cutlery", "Gedeck aus Kupfernickel")
        {
            Faced = true, Solid = false, Hardness = 0.3f, Tile = T.Cupronickel, Interactable = false,
            Box = n => (n & 1) == 0 ? ((byte)1, (byte)0, (byte)3, (byte)15, (byte)2, (byte)13) : ((byte)3, (byte)0, (byte)1, (byte)13, (byte)2, (byte)15),
            Tune = (d, _) => d with { NeedsSupport = true },
        },
        new(LateIds.Goblet, "electrum_goblet", "Elektrumpokal")
        {
            Hardness = 0.6f, Tile = T.Electrum, Interactable = false, Box = _ => (5, 0, 5, 11, 11, 11), Tune = (d, _) => d with { NeedsSupport = true },
        },
        new(LateIds.Candlestick, "leaded_bronze_candlestick", "Kerzenleuchter")
        {
            HasOn = true, OnName = "Kerzenleuchter (brennt)", Hardness = 0.6f, Tile = T.LeadBronze, Light = CandleLight,
            Box = _ => (3, 0, 5, 13, 16, 11), Tune = (d, _) => d with { NeedsSupport = true },
        },
        new(LateIds.Vase, "leaded_bronze_vase", "Bleibronzevase")
        {
            Hardness = 0.6f, Tile = T.LeadBronze, Interactable = false, Box = _ => (4, 0, 4, 12, 14, 12), Tune = (d, _) => d with { NeedsSupport = true },
        },
    ];

    private static readonly ModernKind?[] ByOffset = Number();

    private static ModernKind?[] Number()
    {
        var table = new ModernKind?[LateIds.End - LateIds.First];
        foreach (var k in Kinds)
            for (int i = 0; i < k.States; i++)
            {
                if (table[k.First + i - LateIds.First] is { } other) throw new InvalidOperationException($"{k.Key} und {other.Key} teilen sich Kennung {k.First + i}");
                table[k.First + i - LateIds.First] = k;
            }
        return table;
    }

    /// <summary>Wie das Stück klingt, wenn man es setzt oder abbaut.</summary>
    public static Audio.SoundGround? GroundOf(ushort id) => !LateIds.Is(id) ? null : id switch
    {
        >= LateIds.AirMattress and < LateIds.ShroomLantern or < LateIds.Capsule => Audio.SoundGround.Cloth,
        LateIds.ShroomLantern => Audio.SoundGround.Glass,
        >= LateIds.GlowPaint and < LateIds.Cutlery => Audio.SoundGround.Dirt, // Farbe wird abgekratzt
        _ => Audio.SoundGround.Metal,
    };

    public static ModernKind? KindAt(ushort id) => LateIds.Is(id) ? ByOffset[id - LateIds.First] : null;

    /// <summary>Die Blöcke hinter <paramref name="all"/>, mit Lücken bis zu ihrer ersten Kennung (wie <c>BlockRegistry.ModernBlocks</c>).</summary>
    public static BlockDef[] Append(BlockDef[] all, BlockDef gap)
    {
        if (all.Length > LateIds.First) throw new InvalidOperationException($"Blöcke reichen bis {all.Length} in die Gruppe „Zweite Ausführungen“");
        var more = Enumerable.Repeat(gap, LateIds.First - all.Length).ToList();
        for (int id = LateIds.First; id <= LateIds.Vase; id++)
        {
            if (KindAt((ushort)id) is not { } k) { more.Add(gap); continue; }
            int n = id - k.First, tile = T.Tile(k.Tile), four = k.Faced ? 4 : 1;
            bool on = k.HasOn && n % (four * 2) >= four;
            var def = new BlockDef((ushort)id, n == 0 ? k.Key : $"{k.Key}_{n}", on ? k.OnName ?? k.Name : k.Name, k.Render, k.Solid, k.Hardness, k.First, tile, tile, tile)
            {
                Interactable = k.Interactable, Material = k.Material, ItemTile = tile, LightEmission = on || !k.HasOn ? k.Light : (byte)0,
            };
            if (k.Box is { } box) def = def with { Box = box(n) };
            more.Add(k.Tune is { } tune ? tune(def, n) : def);
        }
        return [.. all, .. more];
    }

    // ---------------- Betten: Zustände ----------------

    public static bool IsBed(ushort id) => id is >= LateIds.MassageBed and < LateIds.ShroomLantern;

    public static bool IsMassage(ushort id) => id is >= LateIds.MassageBed and < LateIds.Capsule;

    public static bool IsCapsule(ushort id) => id is >= LateIds.Capsule and < LateIds.AirMattress;

    public static bool IsMattress(ushort id) => id is >= LateIds.AirMattress and < LateIds.BivouacTent;

    public static bool IsTent(ushort id) => id is >= LateIds.BivouacTent and < LateIds.ShroomLantern;

    /// <summary>Betten, die am Netz hängen.</summary>
    public static bool IsPoweredBed(ushort id) => id is >= LateIds.MassageBed and < LateIds.AirMattress;

    public static int HeadStepOf(ushort id) => IsPoweredBed(id) ? HeadStep : SoftHeadStep;

    public static bool IsBedHead(ushort id) => IsBed(id) && (Modern.StateOf(id) & HeadStepOf(id)) != 0;

    /// <summary>Ist die Haube der Schlafkapsel zu?</summary>
    public static bool IsClosed(ushort id) => IsCapsule(id) && (Modern.StateOf(id) & ClosedStep) != 0;

    /// <summary>Derselbe Teil des Betts, an oder aus und mit der Haube auf oder zu.</summary>
    public static ushort BedState(ushort id, bool on, bool closed = false)
    {
        if (!IsPoweredBed(id)) return id;
        id = Modern.With(id, on);
        return !IsCapsule(id) || IsClosed(id) == closed ? id : (ushort)(id + (closed ? ClosedStep : -ClosedStep));
    }

    // ---------------- Leuchtfarbe ----------------

    /// <summary>
    /// Der Farbfleck liegt flach auf einer Fläche. Zustand ist die angeklickte Seite des Blocks dahinter (0 +X, 1 −X, 2 oben, 3 unten, 4 +Z, 5 −Z).
    /// </summary>
    private static (byte, byte, byte, byte, byte, byte) PaintBox(int face) => face switch
    {
        0 => (0, 0, 0, 1, 16, 16),
        1 => (15, 0, 0, 16, 16, 16),
        2 => (0, 0, 0, 16, 1, 16),
        3 => (0, 15, 0, 16, 16, 16),
        4 => (0, 0, 0, 16, 16, 1),
        _ => (0, 0, 15, 16, 16, 16),
    };

    /// <summary>Der Block, auf dem dieser Farbfleck sitzt.</summary>
    public static BlockPos PaintedOn(BlockPos pos, ushort id) => (id - LateIds.GlowPaint) switch
    {
        0 => pos.Offset(-1, 0, 0),
        1 => pos.Offset(1, 0, 0),
        2 => pos.Offset(0, -1, 0),
        3 => pos.Offset(0, 1, 0),
        4 => pos.Offset(0, 0, -1),
        _ => pos.Offset(0, 0, 1),
    };

    // ---------------- Texte ----------------

    /// <summary>Zustand beim Anschauen, leer, wenn es nichts zu sagen gibt.</summary>
    public static string Info(ushort id) => IsMassage(id) && Modern.IsOn(id) ? "Massiert" : IsCapsule(id) && Modern.IsOn(id) ? "Klima an" : "";
}
