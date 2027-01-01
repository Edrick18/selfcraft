using Selfcraft.Core.Items;
using Selfcraft.Core.World;
using T = Selfcraft.Core.Content.VariantTiles;

namespace Selfcraft.Core.Content;

/// <summary>
/// Die Blöcke der Gruppe „Ausführungen“ (<see cref="VariantIds"/>), gebaut wie die der Moderne (<see cref="ModernKind"/>); <see cref="Modern.KindAt"/> fragt hier
/// nach. Alle Zahlen vorläufig (Entwurf von Claude).
/// </summary>
public static class VariantBlocks
{
    // ---------------- Werte ----------------

    /// <summary>Fächer: Amphore, beschlagene Truhe, Schubladenschrank, Stahlschrank.</summary>
    public const int AmphoraSlots = 8, BoundSlots = 24, DrawerSlots = 30, LockerSlots = 36;

    /// <summary>In der mit Pech gedichteten Amphore verdirbt alles so viel langsamer (das Vorratsgefäß hält nur Korn länger).</summary>
    public const double AmphoraKeeps = 0.6;

    /// <summary>Heizlüfter: so viel zieht er, und so viel Wärme gibt er ab.</summary>
    public const double HeaterWatts = 120, HeaterHeat = 90;

    /// <summary>Unter der ersten Temperatur springt der Heizlüfter an, ab der zweiten ruht er (°C).</summary>
    public const double HeaterCold = 19, HeaterWarm = 21.5;

    /// <summary>Schwengelpumpe: So viel steht im Rohr bereit, und so viel fließt je Spielstunde nach (der Brunnen: 60 und 6).</summary>
    public const double PumpHolds = 120, PumpRefill = 24;

    /// <summary>So lange bleibt der Schwengel nach einem Zug in Bewegung (Sekunden).</summary>
    public const double PumpSeconds = 1.4;

    /// <summary>Unteres und oberes Ende der Säule im Thermometer (Pixel) und was sie dort anzeigt (°C).</summary>
    public const float ScaleLow = 4.9f, ScaleHigh = 12.9f;
    public const double ColdEnd = -30, HotEnd = 50;

    public static readonly SeatDef StoolSeat = new(7.5f, 0, 1.2, Turns: true), RockerSeat = new(7, 0, 1.45, Arms: 10.5f), BarSeat = new(11, 0, 1.3, Turns: true), BeanSeat = new(5.2f, -0.3f, 1.55);

    private static BlockDef Stands(BlockDef d, int _) => d with { NeedsSupport = true };

    public static readonly ModernKind[] Kinds =
    [
        new(VariantIds.Amphora, "amphora", "Amphore")
        {
            Faced = true, Container = ContainerKind.Amphora, Hardness = 0.8f, Tile = T.Terracotta, Box = _ => (3, 0, 3, 13, 16, 13), Tune = Stands,
        },
        new(VariantIds.BoundChest, "bound_chest", "Beschlagene Truhe")
        {
            Faced = true, Container = ContainerKind.BoundChest, Material = BlockMaterial.Wood, Hardness = 2.5f, Tile = T.ChestWood,
            Box = n => (n & 1) == 0 ? ((byte)0, (byte)0, (byte)2, (byte)16, (byte)14, (byte)15) : ((byte)1, (byte)0, (byte)0, (byte)14, (byte)14, (byte)16),
        },
        new(VariantIds.DrawerCabinet, "drawer_cabinet", "Schubladenschrank")
        {
            Faced = true, Container = ContainerKind.DrawerCabinet, Material = BlockMaterial.Wood, Hardness = 1.5f, Tile = T.DrawerFront,
        },
        new(VariantIds.Locker, "steel_locker", "Stahlschrank") { Faced = true, Container = ContainerKind.Locker, Hardness = 3, Tile = T.LockerPaint },
        new(VariantIds.Brazier, "brazier", "Kohlebecken")
        {
            Faced = true, HasOn = true, OnName = "Kohlebecken (brennt)", Container = ContainerKind.Stove, Hardness = 1.5f, Tile = T.Bronze, Light = 11,
            Box = _ => (1, 0, 1, 15, 10, 15), Tune = Stands,
        },
        new(VariantIds.FanHeater, "fan_heater", "Heizlüfter")
        {
            Faced = true, HasOn = true, OnName = "Heizlüfter (läuft)", Part = ElectricPart.Device, Hardness = 0.8f, Tile = T.HeaterShell, Light = 4, Interactable = false,
            Box = n => (n & 1) == 0 ? ((byte)2, (byte)0, (byte)3, (byte)14, (byte)15, (byte)12) : ((byte)3, (byte)0, (byte)2, (byte)13, (byte)15, (byte)14), Tune = Stands,
        },
        new(VariantIds.FoldingStool, "folding_stool", "Scherenstuhl") { Faced = true, Material = BlockMaterial.Wood, Hardness = 0.5f, Tile = T.StoolHide, Box = _ => (1, 0, 1, 15, 8, 15), Tune = Stands },
        new(VariantIds.RockingChair, "rocking_chair", "Schaukelstuhl") { Faced = true, Material = BlockMaterial.Wood, Hardness = 1, Tile = T.RockerWood, Box = _ => (2, 0, 2, 14, 11, 14), Tune = Stands },
        new(VariantIds.BarStool, "bar_stool", "Barhocker") { Faced = true, Hardness = 0.8f, Tile = T.BarVinyl, Box = _ => (3, 0, 3, 13, 11, 13), Tune = Stands },
        new(VariantIds.BeanBag, "bean_bag", "Sitzsack") { Faced = true, Material = BlockMaterial.Plant, Hardness = 0.4f, Tile = T.BeanCloth, Box = _ => (1, 0, 1, 15, 9, 15), Tune = Stands },
        new(VariantIds.TripodTable, "tripod_table", "Dreifußtisch") { Faced = true, Interactable = false, Hardness = 1.2f, Tile = T.Bronze, Tune = Stands },
        new(VariantIds.GlassTable, "glass_table", "Glastisch") { Faced = true, Interactable = false, Hardness = 0.8f, Tile = T.GlassTop, Tune = Stands },
        new(VariantIds.HandPump, "hand_pump", "Schwengelpumpe")
        {
            Faced = true, HasOn = true, Container = GardenIds.WellKind, Hardness = 2.5f, Tile = T.PumpPaint, Box = _ => (2, 0, 2, 14, 16, 14), Tune = Stands,
        },
        new(VariantIds.Thermometer, "wall_thermometer", "Thermometer")
        {
            Faced = true, Hangs = true, Solid = false, Material = BlockMaterial.Wood, Hardness = 0.4f, Tile = T.ThermoScale,
            Box = n => (n & 3) switch
            {
                0 => ((byte)5, (byte)1, (byte)0, (byte)11, (byte)16, (byte)3),
                1 => ((byte)13, (byte)1, (byte)5, (byte)16, (byte)16, (byte)11),
                2 => ((byte)5, (byte)1, (byte)13, (byte)11, (byte)16, (byte)16),
                _ => ((byte)0, (byte)1, (byte)5, (byte)3, (byte)16, (byte)11),
            },
        },
        new(VariantIds.WeatherVane, "weather_vane", "Wetterfahne") { Solid = false, Interactable = false, Hardness = 1, Tile = T.Gilt, Box = _ => (4, 0, 4, 12, 16, 12), Tune = Stands },
        .. Bags.More.Select(b => new ModernKind(b.Block, "standing_" + b.Key, b.Name)
        {
            Faced = true, Container = b.Container, Material = BlockMaterial.Plant, Hardness = 0.3f, Tile = VariantBags.TileOf(b.Id), Box = n => VariantBags.BoxOf(b.Id, (n & 1) == 0),
            Tune = (d, _) => d with { NeedsSupport = true, Drop = BlockIds.Air }, // was herausfällt, ist die Tasche mit ihrem Inhalt
        }),
    ];

    private static readonly ModernKind?[] ByOffset = Number();

    private static ModernKind?[] Number()
    {
        var table = new ModernKind?[VariantIds.Used - VariantIds.First];
        foreach (var k in Kinds)
            for (int i = 0; i < k.States; i++)
            {
                if (table[k.First + i - VariantIds.First] is { } other) throw new InvalidOperationException($"{k.Key} und {other.Key} teilen sich Kennung {k.First + i}");
                table[k.First + i - VariantIds.First] = k;
            }
        return table;
    }

    public static ModernKind? KindAt(ushort id) => id is >= VariantIds.First and < VariantIds.Used ? ByOffset[id - VariantIds.First] : null;

    /// <summary>Die Blöcke hinter <paramref name="all"/>, mit Lücken bis zu ihrer ersten Kennung (wie <see cref="LateBlocks.Append"/>).</summary>
    public static BlockDef[] Append(BlockDef[] all, BlockDef gap)
    {
        if (all.Length > VariantIds.First) throw new InvalidOperationException($"Blöcke reichen bis {all.Length} in die Gruppe „Ausführungen“");
        var more = Enumerable.Repeat(gap, VariantIds.First - all.Length).ToList();
        for (int id = VariantIds.First; id < VariantIds.Used; id++)
        {
            if (KindAt((ushort)id) is not { } k) { more.Add(gap); continue; }
            int n = id - k.First, tile = T.Tile(k.Tile), four = k.Faced ? 4 : 1;
            bool on = k.HasOn && n >= four;
            var def = new BlockDef((ushort)id, n == 0 ? k.Key : $"{k.Key}_{n}", on ? k.OnName ?? k.Name : k.Name, k.Render, k.Solid, k.Hardness, k.First, tile, tile, tile)
            {
                Interactable = k.Interactable, Material = k.Material, ItemTile = tile, LightEmission = on || !k.HasOn ? k.Light : (byte)0,
            };
            if (k.Box is { } box) def = def with { Box = box(n) };
            more.Add(k.Tune is { } tune ? tune(def, n) : def);
        }
        return [.. all, .. more];
    }

    // ---------------- Fragen ----------------

    public static int FacingOf(ushort id) => KindAt(id) is { Faced: true } k ? id - k.First & 3 : 0;

    public static bool IsOn(ushort id) => KindAt(id) is { HasOn: true } k && id - k.First >= 4;

    public static SeatDef? SeatOf(ushort id) => KindAt(id)?.First switch
    {
        VariantIds.FoldingStool => StoolSeat,
        VariantIds.RockingChair => RockerSeat,
        VariantIds.BarStool => BarSeat,
        VariantIds.BeanBag => BeanSeat,
        _ => null,
    };

    /// <summary>Wie das Stück klingt, wenn man es setzt oder abbaut.</summary>
    public static Audio.SoundGround? GroundOf(ushort id) => KindAt(id)?.First switch
    {
        null => null,
        VariantIds.Amphora => Audio.SoundGround.Stone,
        VariantIds.BoundChest or VariantIds.DrawerCabinet or VariantIds.FoldingStool or VariantIds.RockingChair or VariantIds.Thermometer => Audio.SoundGround.Wood,
        VariantIds.GlassTable => Audio.SoundGround.Glass,
        VariantIds.BeanBag or >= VariantIds.StandingBags => Audio.SoundGround.Cloth,
        _ => Audio.SoundGround.Metal,
    };

    /// <summary>Was von diesen Stücken brennt: die Möbel aus Holz und Stoff. Eisenbänder schützen die beschlagene Truhe, Taschen gehen wie die übrigen nicht in Flammen auf.</summary>
    public static bool Burns(ushort id) => KindAt(id)?.First is VariantIds.DrawerCabinet or VariantIds.FoldingStool or VariantIds.RockingChair or VariantIds.BeanBag;

    /// <summary>Liter im Rohr der Pumpe: Stand <paramref name="liters"/> zur Spielstunde <paramref name="since"/>, seitdem läuft Grundwasser nach.</summary>
    public static int PumpLevel(int liters, double since, double now) => (int)System.Math.Min(PumpHolds, liters + (int)(System.Math.Max(0, now - since) * PumpRefill));

    /// <summary>So hoch steht die Säule bei dieser Lufttemperatur (Pixel über <see cref="ScaleLow"/>).</summary>
    public static float ColumnAt(double celsius) => (float)((System.Math.Clamp(celsius, ColdEnd, HotEnd) - ColdEnd) / (HotEnd - ColdEnd) * (ScaleHigh - ScaleLow));
}
