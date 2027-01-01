using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Time;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>Zahlen und Fragen des Pakets Garden, die Server, Bild und Texte teilen. Alles vorläufig, von Claude (in Vintage Story gibt es davon nichts).</summary>
public static class GardenRules
{
    // ---------------- Beton ----------------

    /// <summary>Spielstunden, bis frischer Beton fest ist.</summary>
    public const double CureHours = 12;

    /// <summary>Auf Asphalt läuft man noch etwas schneller als auf dem Steinweg; seine Treppen und Halbblöcke zählen mit.</summary>
    public const double AsphaltPace = 1.4;

    public static double PaceOf(ushort id) => id == GardenIds.Asphalt || Shapes.Is(id) && Shapes.MaterialOf(id) == GardenIds.Asphalt ? AsphaltPace : 1;

    /// <summary>Womit man Hecken und Ranken schneidet: jede Schere und die Akku-Heckenschere.</summary>
    public static bool CutsHedges(ushort item) => item != 0 && ItemRegistry.Exists(item) && ItemRegistry.Tool(item)?.Kind == ToolItems.ShearsKind;

    // ---------------- Hecke und Kletterpflanzen ----------------

    /// <summary>Tage: junge Hecke bis niedrig, niedrig bis voll, geschnitten bis wieder ausgetrieben; Kletterpflanze je Stufe und bis sie auf das nächste Feld greift.</summary>
    public const double YoungDays = 4, LowDays = 5, NeatDays = 20, ClimbDays = 3, SpreadDays = 2;

    /// <summary>Darunter wächst nichts (°C).</summary>
    public const double GrowTemperature = 5;

    /// <summary>So hoch darf eine Hecke werden, so viele zusammenhängende Blöcke schneidet ein Schnitt mit der Schere.</summary>
    public const int HedgeHeight = 3, TrimBlocks = 8;

    /// <summary>So weit reicht ein Pergolabalken von einem Pfosten oder einer Wand aus.</summary>
    public const int BeamReach = 3;

    // ---------------- Wasser ----------------

    /// <summary>Liter in Regentonne und Brunnen, und wie viel Grundwasser je Spielstunde nachläuft.</summary>
    public const int BarrelLiters = 100, WellLiters = 60;
    public const double WellLitersPerHour = 6;

    /// <summary>Liter, die ein Block Dachfläche bei stärkstem Regen je Spielstunde liefert.</summary>
    public const double RainLitersPerHour = 2;

    /// <summary>So weit hinter der Rinne sammelt sie das Wasser vom Dach, und so viele Stücke Rinne laufen in ein Fallrohr.</summary>
    public const int RoofDepth = 8, GutterRun = 24;

    /// <summary>
    /// Dachfläche, von der Regen in die Tonne bei <paramref name="barrel"/> läuft: durch das Fallrohr darüber hinauf in die Rinne, an ihr entlang, und je Stück Rinne alles,
    /// was dahinter mit der Dachschräge ansteigt und unter freiem Himmel liegt. Eine Tonne im Freien fängt für sich allein einen Block auf.
    /// </summary>
    public static int RoofArea(IBlockAccess world, BlockPos barrel)
    {
        int area = Weather.UnderSky(world, barrel.X, barrel.Y, barrel.Z) ? 1 : 0;
        var up = barrel.Offset(0, 1, 0);
        while (GardenIds.IsDownpipe(world.GetBlock(up.X, up.Y, up.Z))) up = up.Offset(0, 1, 0);
        if (up == barrel.Offset(0, 1, 0) || !GardenIds.IsGutter(world.GetBlock(up.X, up.Y, up.Z))) return area;
        var run = new List<BlockPos> { up };
        for (int i = 0; i < run.Count && run.Count < GutterRun; i++)
            foreach (var (x, z) in ((int, int)[])[(1, 0), (-1, 0), (0, 1), (0, -1)])
                if (run[i].Offset(x, 0, z) is var next && GardenIds.IsGutter(world.GetBlock(next.X, next.Y, next.Z)) && !run.Contains(next)) run.Add(next);
        return area + run.Sum(p => RoofBehind(world, p, GardenIds.Facing(world.GetBlock(p.X, p.Y, p.Z))));
    }

    /// <summary>Wie viele Blöcke Dach hinter diesem Stück Rinne liegen.</summary>
    private static int RoofBehind(IBlockAccess world, BlockPos gutter, int facing)
    {
        var (dx, dz) = Facings.Dir(facing);
        int top = gutter.Y, area = 0;
        for (int i = 1; i <= RoofDepth; i++)
        {
            int x = gutter.X + dx * i, z = gutter.Z + dz * i, y = System.Math.Min(top + 2, WorldConstants.WorldHeight - 1);
            while (y >= top && !Weather.StopsRain(world.GetBlock(x, y, z))) y--;
            if (y < top || !Weather.UnderSky(world, x, y, z)) break; // hinter dem First, eine Lücke oder etwas darüber
            top = y;
            area++;
        }
        return area;
    }

    /// <summary>Liter im Brunnen: Stand <paramref name="liters"/> zur Spielstunde <paramref name="since"/>, seitdem läuft Grundwasser nach.</summary>
    public static int WellLevel(int liters, double since, double now) => System.Math.Min(WellLiters, liters + (int)(System.Math.Max(0, now - since) * WellLitersPerHour));

    // ---------------- Grill ----------------

    /// <summary>So viele Stücke liegen zugleich auf dem Rost; dahinter das Feld für die Holzkohle.</summary>
    public const int GrillPlaces = 4, GrillFuelSlot = 4, GrillSlots = 5, GrillFuelMost = 8;

    /// <summary>Hitze des Rosts (°C), ein Stück Holzkohle hält so lange (Sekunden), gegart wird so vielmal schneller als an der Feuerstelle.</summary>
    public const double GrillHeat = 260, GrillCharcoalSeconds = 80, GrillSpeed = 1.5;

    /// <summary>Mitte eines Platzes auf dem Rost, in Pixeln.</summary>
    public static (float X, float Z) GrillPlace(int i) => (i % 2 == 0 ? 5.6f : 10.4f, i / 2 == 0 ? 5.6f : 10.4f);

    /// <summary>Gehört das auf den Rost? Alles Essbare, das auch an der Feuerstelle ein einzelnes Stück bleibt und bei dieser Hitze gar wird.</summary>
    public static bool Grills(ushort id) => Cooking.Single(id) is { Output: not 0, MeltPoint: <= GrillHeat } single && !Breads.IsPerfect(id) && !Breads.IsPartBaked(id) && !Breads.IsDough(id) && ItemRegistry.Get(single.Output).Food is not null;

    /// <summary>Sekunden, bis ein Stück auf dem Grill gar ist.</summary>
    public static double GrillSeconds(ushort id) => Cooking.PieceSeconds(id, GrillHeat, GrillSpeed);

    public static bool GrillBurns(ushort id) => id is ItemIds.Charcoal or ItemIds.Coal or ItemIds.Coke or ItemIds.Lignite;

    // ---------------- Briefkasten, Sonnenschirm ----------------

    public const int MailSlots = 9;

    /// <summary>Hält ein offener Sonnenschirm den Regen ab? Sein Tuch reicht einen Block weit nach allen Seiten.</summary>
    public static bool UnderParasol(IBlockAccess world, BlockPos p)
    {
        for (int y = 0; y <= 2; y++)
        for (int x = -1; x <= 1; x++)
        for (int z = -1; z <= 1; z++)
            if (world.GetBlock(p.X + x, p.Y + y, p.Z + z) is var id && GardenIds.IsParasolTop(id) && GardenIds.IsParasolOpen(id)) return true;
        return false;
    }

    // ---------------- Bedienen ----------------

    /// <summary>
    /// Was die rechte Taste an einem Block tut, der sich sonst nicht benutzen lässt (Schalung, Hecke, Rankgitter), mit diesem Gegenstand in der Hand; null, wenn sie setzt
    /// wie immer. So entscheidet das Spiel, ob es den Klick an den Server schickt (game/content/Garden.cs), und so heißt er in der Tastenhilfe.
    /// </summary>
    public static string? Job(ushort block, ushort held, bool sneak)
    {
        if (block == GardenIds.Formwork) return GardenIds.IsFresh(held) && !sneak ? "Beton hineingießen" : null;
        if (GardenIds.IsHedge(block)) return !CutsHedges(held) ? null : sneak ? "Durchgang schneiden" : GardenIds.FormOf(block) is HedgeForm.Wild or HedgeForm.LowWild ? "schneiden" : GardenIds.FormOf(block) == HedgeForm.Trimmed ? "niedrig schneiden" : null;
        if (!GardenIds.IsFrame(block) || sneak) return null;
        int growth = GardenIds.GrowthOf(block);
        return GardenIds.IsSeedling(held) ? "einpflanzen" : growth > 0 && CutsHedges(held) ? "zurückschneiden" : IsGrape(growth) && (held == 0 || !BlockRegistry.Exists(held)) ? "Trauben pflücken" : null;
    }

    /// <summary>Rankender Wein mit reifen Trauben.</summary>
    public static bool IsGrape(int growth) => GardenIds.ClimberOf(growth) == 4 && GardenIds.StageOf(growth) == GardenIds.Stages;

    /// <summary>Tastenhilfe für alles andere aus dem Garten, das man benutzt; null bei allem Übrigen.</summary>
    public static string? Hint(ushort block, ushort held) =>
        GardenIds.IsCured(block) ? "Schalung abnehmen" : GardenIds.IsBlind(block) ? "verstellen" : GardenIds.IsParasol(block) ? GardenIds.IsParasolOpen(block) ? "zuklappen" : "aufspannen"
        : GardenIds.IsWell(block) || VariantIds.IsPump(block) || block == GardenIds.RainBarrel ? held == ItemIds.Bucket || WaterCans.Holds(held) ? "Wasser schöpfen" : held == ItemIds.BucketWater && block == GardenIds.RainBarrel ? "hineingießen" : "Wasserstand ansehen"
        : GardenIds.IsMailbox(block) ? held == 0 ? "öffnen" : "öffnen oder einwerfen"
        : GardenIds.IsGrill(block) ? GrillBurns(held) ? "Kohle nachlegen" : Grills(held) ? "auflegen" : "herunternehmen" : null;

    // ---------------- Körper ----------------

    /// <summary>Was mehr gibt als seinen Gegenstand: ein bewachsenes Gerüst seine Pflanze, eine volle Schalung ihren Beton. Sonst null.</summary>
    public static List<ItemStack>? Drops(ushort id)
    {
        if (GardenIds.IsFrame(id) && GardenIds.GrowthOf(id) is > 0 and var growth)
            return [new(GardenIds.ItemOf(id), 1), new((ushort)(GardenIds.Seedling + GardenIds.ClimberOf(growth)), 1)];
        if (GardenIds.IsPoured(id)) return [new(GardenIds.Formwork, 1), new((ushort)(GardenIds.Fresh + id - GardenIds.Poured), 1)];
        if (GardenIds.IsCured(id)) return [new(GardenIds.Formwork, 1), new((ushort)(GardenIds.Boarded + id - GardenIds.Cured), 1)];
        return null;
    }

    /// <summary>Woran ein Block aufhält, in Pixeln; leer: man geht hindurch oder daran vorbei.</summary>
    public static GateBox[] Body(ushort id)
    {
        GateBox Faced(int x0, int y0, int z0, int x1, int y1, int z1)
        {
            var (ax, az, bx, bz) = Anvils.TurnRect(GardenIds.Facing(id), x0, z0, x1, z1);
            return new((byte)ax, (byte)y0, (byte)az, (byte)bx, (byte)y1, (byte)bz);
        }
        if (GardenIds.IsHedge(id))
            return GardenIds.FormOf(id) switch // zwischen zwei Hecken bleiben vier Pixel, da passt niemand hindurch
            {
                HedgeForm.Young => [new(3, 0, 3, 13, 12, 13)],
                HedgeForm.LowTrimmed => [new(2, 0, 2, 14, 9, 14)],
                HedgeForm.LowWild => [new(2, 0, 2, 14, 11, 14)],
                HedgeForm.Arch => [new(2, 13, 2, 14, 16, 14)],
                _ => [new(2, 0, 2, 14, 16, 14)],
            };
        if (GardenIds.IsTrellis(id)) return [Faced(0, 0, 0, 16, 16, GardenIds.GrowthOf(id) > 0 && GardenIds.StageOf(GardenIds.GrowthOf(id)) > 1 ? 3 : 2)]; // dichtes Laub steht weiter vor
        if (GardenIds.IsPergolaPost(id)) return [new(6, 0, 6, 10, 16, 10)];
        if (GardenIds.IsPergolaBeam(id)) return [GardenIds.AlongZ(id) ? new(5, 10, 0, 11, 16, 16) : new(0, 10, 5, 16, 16, 11)];
        if (GardenIds.IsWell(id)) return id < GardenIds.WellTop ? [new(0, 0, 0, 16, 14, 16)] : [Faced(0, 0, 7, 2, 16, 9), Faced(14, 0, 7, 16, 16, 9), Faced(0, 9, 1, 16, 16, 15)];
        if (id == GardenIds.RainBarrel) return [new(1, 0, 1, 15, 15, 15)];
        if (GardenIds.IsBench(id)) return [Faced(0, 0, 3, 16, 7, 14), Faced(0, 7, 1, 16, 16, 3)];
        if (GardenIds.IsChair(id)) return [Faced(2, 0, 2, 14, 7, 14), Faced(2, 7, 1, 14, 16, 3)]; // über die Lehne steigt niemand
        if (GardenIds.IsTable(id)) return [new(0, 13, 0, 16, 16, 16), new(5, 0, 5, 11, 13, 11)];
        if (GardenIds.IsParasol(id)) return GardenIds.IsParasolTop(id) ? [new(7, 0, 7, 9, 16, 9)] : [new(3, 0, 3, 13, 2, 13), new(7, 2, 7, 9, 16, 9)];
        if (GardenIds.IsGrill(id)) return [new(3, 0, 3, 13, 11, 13)];
        if (GardenIds.IsMailbox(id)) return [Faced(4, 7, 2, 12, 14, 14), Faced(6, 0, 6, 10, 7, 9)];
        return [];
    }
}
