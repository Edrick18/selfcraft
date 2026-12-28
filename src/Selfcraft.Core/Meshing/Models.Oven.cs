using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Koch-Plan, Schritt 2: der Lehmbackofen, genau der Körper, den man am Boden geformt hat (<c>Models.Clayware.cs</c>): dicke Wände, vorn das Mundloch,
/// darüber das Tonnendach und hinten der Kamin. Gebaut mit der Öffnung nach Süden (+Z) und um die Blickrichtung gedreht.
/// </summary>
public static partial class Models
{
    /// <summary>So hoch liegt die Backplatte (Pixel).</summary>
    private const float OvenFloor = 1.2f;

    private static ModelBox[] Oven(ushort id)
    {
        const int clay = OvClay, soot = OvSoot;
        var list = new List<ModelBox>();
        // Hide bleibt beim Drehen nicht an seiner Seite: hier wird jede Seite gezeichnet
        Place(list, WareOf(BlockIds.ClayOven).Body(raw: true, l => l == 0 ? OvTerra : clay).Select(b => b with { Hide = 0 }), 8, 0, 8, 1);
        list.AddRange(
        [
            // verrußtes Inneres: Backplatte, Wände, unter dem Dach
            new(2, 1, 2, 14, OvenFloor, 15.6f, soot),
            new(2, OvenFloor, 2, 14, 10, 2.25f, soot),
            new(2, OvenFloor, 2.25f, 2.25f, 10, 14, soot), new(13.75f, OvenFloor, 2.25f, 14, 10, 14, soot),
            new(5, 11.75f, 3, 11, 12, 13, soot),
            // Ruß über dem Mundloch und im Kamin
            new(5, 9, 15.9f, 11, 10.6f, 16, OvClaySoot), new(6.2f, 10.6f, 15.9f, 9.8f, 12, 16, OvClaySoot),
            new(7, 14.4f, 3, 9, 14.8f, 5, soot),
        ]);
        // Feuer und Glut liegen in der Gasse in der Mitte, der Teig links und rechts davon
        ushort kind = Facings.Base(id);
        if (kind == BlockIds.ClayOvenLit)
        {
            list.Add(new(6.8f, OvenFloor, 3.5f, 9.2f, OvenFloor + 0.7f, 13, OvGlow));
            list.Add(new(4, OvenFloor, 2.6f, 12, OvenFloor + 1.4f, 4.4f, BlockRegistry.TileCharred, OvGlow, TopTile: OvGlow));
        }
        else if (kind == BlockIds.ClayOvenHot)
            list.Add(new(7.2f, OvenFloor, 3.5f, 8.8f, OvenFloor + 0.3f, 13, OvGlow));
        else
            list.Add(new(7, OvenFloor, 3.5f, 9, OvenFloor + 0.2f, 12, BlockRegistry.TileAsh));
        return TurnBoxes(Facings.Of(id), list);
    }

    private static ModelBox[] TurnBoxes(int facing, IReadOnlyList<ModelBox> parts) => parts.Select(p =>
    {
        var (x0, z0, x1, z1) = Anvils.TurnRect(facing, p.X0, p.Z0, p.X1, p.Z1);
        var (ox, oz, _, _) = Anvils.TurnRect(facing, p.Ox, p.Oz, p.Ox, p.Oz); // der Drehpunkt schräg liegender Teile dreht mit
        return p with { X0 = x0, Z0 = z0, X1 = x1, Z1 = z1, Ox = ox, Oz = oz };
    }).ToArray();

    /// <summary>Teig und fertige Laibe auf der Backplatte: zwei vorn, zwei hinten.</summary>
    private static void OvenContents(List<ModelBox> list, ushort block, IReadOnlyList<ItemStack> items)
    {
        for (int i = 0; i < items.Count && i < Baking.Slots; i++)
        {
            if (items[i].IsEmpty) continue;
            float cx = i % 2 == 0 ? 4.7f : 11.3f, cz = i < 2 ? 11.8f : 7.2f;
            if (Pies.IsBake(items[i].Id))
            {
                var pie = new List<ModelBox>();
                OvenPie(pie, items[i].Id, cx, cz);
                list.AddRange(TurnBoxes(Facings.Of(block), pie));
                continue;
            }
            if (Hardening.HoldsHeat(items[i].Id)) // Werkzeug zum Anlassen, das in der zweiten Reihe auf dem in der ersten
            {
                var tool = new List<ModelBox>();
                Place(tool, LyingTool(items[i].Id, Hardening.Look(items[i])), cx + (i < 2 ? -0.6f : 0.9f), OvenFloor + (i < 2 ? 0.4f : 1.2f), 8.6f, 0.36f);
                list.AddRange(TurnBoxes(Facings.Of(block), tool));
                continue;
            }
            if (items[i].Id is ItemIds.RawFillet or ItemIds.FriedFillet)
            {
                list.AddRange(TurnBoxes(Facings.Of(block), OvenFillets(items[i], cx, cz)));
                continue;
            }
            if (items[i].Id is ItemIds.SoakedGrain or ItemIds.Malt)
            {
                int grain = items[i].Id == ItemIds.Malt ? BlockRegistry.TileMalt : BlockRegistry.TileSoakedGrain;
                float g = 0.8f + 1.4f * items[i].Count / Baking.GrainPerSpot;
                list.AddRange(TurnBoxes(Facings.Of(block), [new(cx - 1.7f, OvenFloor, cz - 1.5f, cx + 1.7f, OvenFloor + g, cz + 1.5f, grain)]));
                continue;
            }
            ushort id = items[i].Id;
            int kind = System.Math.Max(0, Breads.KindOf(id));
            int tile = id == ItemIds.Dough ? BlockRegistry.TileLoafRaw : id == ItemIds.Loaf ? BlockRegistry.TileLoafCrust : FoodParts.Tile(FdBreadPart(id, kind));
            float h = Breads.IsDough(id) ? 1 : Breads.IsPerfect(id) ? 1.5f : 1.25f;
            list.AddRange(TurnBoxes(Facings.Of(block),
            [
                new(cx - 1.6f, OvenFloor, cz - 1.5f, cx + 1.6f, OvenFloor + h, cz + 1.5f, tile),
                new(cx - 1.1f, OvenFloor + h, cz - 1, cx + 1.1f, OvenFloor + h + 0.8f, cz + 1, tile),
            ]));
        }
    }
}
