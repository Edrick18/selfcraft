using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Koch-Plan, Schritt 2: der Lehmbackofen als Kuppel auf einem Steinsockel, mit Bogenöffnung zum Spieler. Gebaut mit der Öffnung nach
/// Süden (+Z) und um die Blickrichtung gedreht.
/// </summary>
public static partial class Models
{
    private const float OvenFloor = 5.2f;

    private static ModelBox[] Oven(ushort id)
    {
        const int clay = OvClay, soot = OvSoot;
        var list = new List<ModelBox>
        {
            // Sockel aus Bruchstein, vorn ein paar vorstehende Steine
            new(0.5f, 0, 0.5f, 15.5f, 4, 15.2f, OvFoot),
            new(1, 0, 15.2f, 5.6f, 2.2f, 16, OvPebble),
            new(6.2f, 1.6f, 15.2f, 10.8f, 4, 15.7f, OvPebbleBrown),
            new(11.6f, 0, 15.2f, 15, 2.6f, 16, OvPebble),
            new(1, 4, 1, 15, 5, 16, OvTerra),             // Backplatte aus gebranntem Ton, vorn als Sims
            new(3, 5, 1.5f, 13, 11, 3.5f, clay),          // Rückwand, die Ecken abgeschrägt
            new(2.2f, 5, 2.4f, 3.5f, 11, 3.5f, clay), new(12.5f, 5, 2.4f, 13.8f, 11, 3.5f, clay),
            new(1.5f, 5, 3.5f, 3.5f, 11, 12, clay),       // Seitenwände
            new(12.5f, 5, 3.5f, 14.5f, 11, 12, clay),
            // Lehmwulst am Fuß der Kuppel
            new(1.1f, 10.2f, 3.5f, 1.5f, 11.3f, 12.4f, clay), new(14.5f, 10.2f, 3.5f, 14.9f, 11.3f, 12.4f, clay),
            new(3, 10.2f, 1.1f, 13, 11.3f, 1.5f, clay),
            new(1.5f, 5, 12, 4, 11, 14, clay),            // Front neben der Öffnung
            new(12, 5, 12, 14.5f, 11, 14, clay),
            new(4, 9.8f, 12, 12, 11, 14, OvClaySoot),     // Sturz, verrußt
            new(4, 8.8f, 12, 5.2f, 9.8f, 14, clay),
            new(10.8f, 8.8f, 12, 12, 9.8f, 14, clay),
            // Kuppel in Stufen, die Ecken abgeschrägt
            new(2, 11, 3, 14, 12.4f, 13, clay), new(3, 11, 2, 13, 12.4f, 13.8f, clay),
            new(3, 12.4f, 3.6f, 13, 13.7f, 12.2f, clay), new(4, 12.4f, 2.8f, 12, 13.7f, 13, clay),
            new(4.4f, 13.7f, 4.4f, 11.6f, 14.7f, 11.4f, clay),
            new(5.8f, 14.7f, 5.8f, 10.2f, 15.4f, 10, clay),
            // Rauchabzug hinten
            new(6.4f, 11, 1, 9.6f, 15.2f, 4.2f, clay),
            new(6, 15.2f, 0.6f, 10, 16, 1.6f, OvClaySoot), new(6, 15.2f, 3.6f, 10, 16, 4.6f, OvClaySoot),
            new(6, 15.2f, 1.6f, 7, 16, 3.6f, OvClaySoot), new(9, 15.2f, 1.6f, 10, 16, 3.6f, OvClaySoot),
            new(7, 15.2f, 1.6f, 9, 15.5f, 3.6f, soot),
            // Bogen aus Ziegeln vor der Öffnung
            new(2.8f, 5, 14, 4, 8.8f, 14.8f, OvArch), new(12, 5, 14, 13.2f, 8.8f, 14.8f, OvArch),
            new(3.4f, 8.8f, 14, 5.4f, 10.4f, 14.8f, OvArch), new(10.6f, 8.8f, 14, 12.6f, 10.4f, 14.8f, OvArch),
            new(5.4f, 9.8f, 14, 10.6f, 11.2f, 14.8f, OvArch),
            new(7.4f, 9.6f, 14.6f, 8.6f, 11.5f, 15.1f, OvPebbleBrown),
            new(5.2f, 11.2f, 13.6f, 10.8f, 12.4f, 14.05f, OvClaySoot), // Ruß über dem Mundloch
            // verrußtes Inneres
            new(3.5f, 5, 3.5f, 12.5f, OvenFloor, 12, soot),
            new(3.5f, OvenFloor, 3.5f, 12.5f, 11, 3.8f, soot),
            new(3.5f, OvenFloor, 3.8f, 3.7f, 9.8f, 12, soot), new(12.3f, OvenFloor, 3.8f, 12.5f, 9.8f, 12, soot),
            new(3.7f, 10.6f, 3.8f, 12.3f, 11, 12, soot),
        };
        // Feuer und Glut liegen in der Gasse in der Mitte, der Teig links und rechts davon
        ushort kind = Facings.Base(id);
        if (kind == BlockIds.ClayOvenLit)
        {
            list.Add(new(6.8f, OvenFloor, 3.9f, 9.2f, 5.9f, 12, OvGlow));
            list.Add(new(4.5f, OvenFloor, 3.9f, 11.5f, 6.6f, 5.2f, BlockRegistry.TileCharred, OvGlow, TopTile: OvGlow));
        }
        else if (kind == BlockIds.ClayOvenHot)
            list.Add(new(7.2f, OvenFloor, 3.9f, 8.8f, 5.5f, 12, OvGlow));
        else
            list.Add(new(7, OvenFloor, 4, 9, 5.4f, 8, BlockRegistry.TileAsh));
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
            float cx = i % 2 == 0 ? 5.4f : 10.6f, cz = i < 2 ? 10.3f : 7;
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
            bool baked = items[i].Id == ItemIds.Loaf;
            int tile = baked ? BlockRegistry.TileLoafCrust : BlockRegistry.TileLoafRaw;
            float h = baked ? 1.5f : 1;
            list.AddRange(TurnBoxes(Facings.Of(block),
            [
                new(cx - 1.6f, OvenFloor, cz - 1.5f, cx + 1.6f, OvenFloor + h, cz + 1.5f, tile),
                new(cx - 1.1f, OvenFloor + h, cz - 1, cx + 1.1f, OvenFloor + h + 0.8f, cz + 1, tile),
            ]));
        }
    }
}
