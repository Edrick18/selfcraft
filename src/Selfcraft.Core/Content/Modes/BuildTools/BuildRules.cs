using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content.Modes;

/// <summary>Ein Kasten aus Blöcken, beide Ecken gehören dazu.</summary>
public readonly record struct BuildBox(BlockPos Min, BlockPos Max)
{
    /// <summary>Der Kasten zwischen zwei beliebigen Ecken.</summary>
    public static BuildBox Of(BlockPos a, BlockPos b) => new(
        new(System.Math.Min(a.X, b.X), System.Math.Min(a.Y, b.Y), System.Math.Min(a.Z, b.Z)),
        new(System.Math.Max(a.X, b.X), System.Math.Max(a.Y, b.Y), System.Math.Max(a.Z, b.Z)));

    public static BuildBox At(BlockPos min, int sizeX, int sizeY, int sizeZ) => new(min, min.Offset(sizeX - 1, sizeY - 1, sizeZ - 1));

    public int SizeX => Max.X - Min.X + 1;
    public int SizeY => Max.Y - Min.Y + 1;
    public int SizeZ => Max.Z - Min.Z + 1;

    public bool IsEmpty => SizeX <= 0 || SizeY <= 0 || SizeZ <= 0;

    public long Volume => IsEmpty ? 0 : (long)SizeX * SizeY * SizeZ;

    public bool Contains(BlockPos p) => p.X >= Min.X && p.X <= Max.X && p.Y >= Min.Y && p.Y <= Max.Y && p.Z >= Min.Z && p.Z <= Max.Z;

    public BuildBox Shifted(int dx, int dy, int dz) => new(Min.Offset(dx, dy, dz), Max.Offset(dx, dy, dz));

    /// <summary>Was beide gemeinsam haben, vielleicht nichts (<see cref="IsEmpty"/>).</summary>
    public BuildBox Meet(BuildBox o) => new(
        new(System.Math.Max(Min.X, o.Min.X), System.Math.Max(Min.Y, o.Min.Y), System.Math.Max(Min.Z, o.Min.Z)),
        new(System.Math.Min(Max.X, o.Max.X), System.Math.Min(Max.Y, o.Max.Y), System.Math.Min(Max.Z, o.Max.Z)));

    /// <summary>Alle Chunks, in die der Kasten ragt, mit ihrem Anteil; außerhalb der Welthöhe ist nichts.</summary>
    public IEnumerable<(ChunkPos Chunk, BuildBox Part)> Chunks()
    {
        if (IsEmpty) yield break;
        var (low, high) = (Min.Chunk, Max.Chunk);
        for (int y = System.Math.Max(0, low.Y); y <= System.Math.Min(WorldConstants.ChunkColumnHeight - 1, high.Y); y++)
        for (int z = low.Z; z <= high.Z; z++)
        for (int x = low.X; x <= high.X; x++)
        {
            var chunk = new ChunkPos(x, y, z);
            var o = chunk.Origin;
            const int s = WorldConstants.ChunkSize;
            var part = Meet(At(new BlockPos(o.X, o.Y, o.Z), s, s, s));
            if (!part.IsEmpty) yield return (chunk, part);
        }
    }
}

/// <summary>Welche Stellen eines Bereichs eine Füllung trifft.</summary>
public enum BuildMask : byte
{
    All,    // alles
    Air,    // nur Luft und was man einfach überbaut (Gras, Schnee)
    Blocks, // nur, wo schon etwas steht
}

/// <summary>Was der Geländepinsel tut.</summary>
public enum BrushKind : byte
{
    Raise,
    Lower,
    Smooth,
    Cover,
}

/// <summary>Grenzen und Regeln der Bauwerkzeuge. Alle Zahlen sind vorläufig.</summary>
public static class BuildRules
{
    /// <summary>So viele Blöcke umfasst ein Bereich höchstens, und so lang ist er auf jeder Seite höchstens.</summary>
    public const int MaxCells = 1_000_000, MaxSide = 256;

    /// <summary>So weit (Blöcke) darf eine Ecke vom Spieler weg sein, wenn er sie setzt oder dorthin einfügt.</summary>
    public const int Reach = 320;

    public const int MaxRadius = 48, MaxBrush = 16, MaxStrength = 8, MaxRepeat = 64;

    /// <summary>So viele Schritte nimmt man zurück, und so viele Blöcke merken sie sich zusammen je Spieler.</summary>
    public const int UndoSteps = 50, UndoCells = 6_000_000;

    /// <summary>Hat ein Bereich eine erlaubte Größe? Sonst der Satz, der sagt, warum nicht.</summary>
    public static string? TooBig(BuildBox box) =>
        box.SizeX > MaxSide || box.SizeY > MaxSide || box.SizeZ > MaxSide ? $"Der Bereich ist zu lang: höchstens {MaxSide} Blöcke je Seite."
        : box.Volume > MaxCells ? $"Der Bereich ist zu groß: {box.Volume:N0} Blöcke, höchstens {MaxCells:N0}." : null;

    /// <summary>
    /// Womit man füllen darf: alles, was das Kreativinventar als Block anbietet, dazu Wasser und Lava. Was aus mehreren Blöcken besteht oder eine eigene
    /// Form hat, lässt sich nicht einzeln in jede Stelle setzen.
    /// </summary>
    public static bool Fills(ushort id) => id == BlockIds.Air || BlockRegistry.Exists(id) && !IsPart(id) && !Chiseled.Is(id) && id != BlockIds.Bedrock
        && (CreativeItems.Offers(id) || BlockRegistry.IsLiquid(id) && BlockRegistry.FlowLevel(id) == 0);

    /// <summary>Gehört der Block zu etwas, das mehrere Felder belegt?</summary>
    public static bool IsPart(ushort id) => Doors.IsDoor(id) || Sleeping.Is(id) || BigGates.Is(id) || ArmorStands.Is(id) || Overheads.IsPole(id)
        || WritingIds.IsSignpost(id) || CoffinFurnace.IsCoffin(id) || MachineTools.Is(id) || Wool.WoolIds.Is(id) || SteelIds.Is(id) || Stowage.IsRight(id)
        || FurnishIds.IsLargeTrough(id) || FurnishIds.IsDummy(id) || Draft.IsGin(id) || Rolling.IsTop(id) || Hives.IsTop(id) || Steam.IsBoilerFront(id)
        || Steam.IsBoilerRear(id) || Steam.IsHammer(id) || Steam.IsHammerTop(id) || Stainless.IsTank(id) || Stainless.IsTankTop(id) || Icebox.IsCabinetTop(id)
        || Lamps.Of(id) is { Tall: true } || StudioIds.IsFiller(id) || StudioIds.IsWallMain(id) || StudioIds.IsWorks(id) && StudioIds.Of(id).Kind.Cells > 1
        || LeisureIds.IsSnowman(id) || KilnIds.IsFurnace(id) || MusicIds.Is(id) && MusicIds.Of(id).Kind is var music && (music.Cells > 1 || music.Part is MusicPart.BellRope or MusicPart.RopeEnd);

    /// <summary>Der Gegenstand, unter dem man einen Block kennt: Treppen nach Norden und nach Osten sind derselbe.</summary>
    public static ushort ItemOf(ushort id)
    {
        if (id == BlockIds.Air) return id;
        foreach (ushort item in PickBlock.Items(id)) // er selbst zuerst; die Richtungen einer Truhe sind auch Gegenstände, aber keine, die man kennt
            if (CreativeItems.Offers(item)) return item;
        if (!BlockRegistry.Exists(id)) return id;
        // Was man nicht in der Hand hat (ein abgestellter Korb): die erste Kennung seiner Familie
        var def = BlockRegistry.Get(id);
        ushort first = id;
        while (first > 1 && id - first < 512 && BlockRegistry.Exists((ushort)(first - 1)) && BlockRegistry.Get((ushort)(first - 1)) is var o && o.Name == def.Name && o.Render == def.Render) first--;
        return first;
    }

    /// <summary>
    /// Ersetzt man einen Block mit Richtung durch einen aus derselben Familie (Treppe durch Treppe), behält er sie: gleich weit von seiner ersten Kennung.
    /// </summary>
    public static ushort Swap(ushort was, ushort to)
    {
        ushort from = ItemOf(was);
        if (was <= from || to == BlockIds.Air || !BlockRegistry.Exists(from) || BlockRegistry.Get(from).Render != BlockRegistry.Get(to).Render) return to;
        int at = to + (was - from);
        return at <= ushort.MaxValue && BlockRegistry.Exists((ushort)at) && ItemOf((ushort)at) == to ? (ushort)at : to;
    }

    /// <summary>Gehört die Stelle zur Kugel? Gerechnet wird von Blockmitte zu Blockmitte mit einem halben Block Zugabe, damit sie rund wirkt.</summary>
    public static bool InBall(int dx, int dy, int dz, int radius) => dx * dx + dy * dy + dz * dz <= (radius + 0.5) * (radius + 0.5) - 0.01;

    public static bool InDisc(int dx, int dz, int radius) => InBall(dx, 0, dz, radius);

    /// <summary>Name einer Vorlage: Buchstaben, Ziffern, Leerzeichen, Binde- und Unterstrich; sonst null.</summary>
    public static string? CleanName(string? name)
    {
        name = name?.Trim().Normalize(System.Text.NormalizationForm.FormC) ?? "";
        if (name.Length is 0 or > 40 || !name.All(c => char.IsLetterOrDigit(c) || c is ' ' or '-' or '_')) return null;
        string first = name.Split(' ')[0].ToUpperInvariant();
        bool taken = first is "CON" or "PRN" or "AUX" or "NUL" || first.Length == 4 && (first.StartsWith("COM") || first.StartsWith("LPT")) && char.IsDigit(first[3]);
        return taken ? null : name; // Windows kennt diese Namen als Geräte
    }

    /// <summary>Die sechs Richtungen wie bei den Auflagen: Osten, Westen, oben, unten, Süden, Norden.</summary>
    public static (int X, int Y, int Z) Dir(int face) => face switch
    {
        0 => (1, 0, 0),
        1 => (-1, 0, 0),
        2 => (0, 1, 0),
        3 => (0, -1, 0),
        4 => (0, 0, 1),
        _ => (0, 0, -1),
    };
}
