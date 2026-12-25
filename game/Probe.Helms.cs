using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Players;
using Selfcraft.Core.World;
using Selfcraft.Game.Player;
using Model = Selfcraft.Game.Player.PlayerModel;

namespace Selfcraft.Game;

/// <summary>
/// Alles, was die Figur auf dem Kopf trägt, von nahem: Hüte, Hauben, jede Bauart der Helme, Visiere und Helmzier, je fünf Figuren in
/// einer Reihe von schräg vorn und schräg hinten. Geprüft wird, dass jede Kopfbedeckung rund gebaut ist und keine Stufen hat.
/// </summary>
public partial class Probe
{
    private async Task HelmLook(GameSession s)
    {
        var server = s.Server!;
        static ItemStack Part(ArmorSpot spot, ArmorForm form, ArmorStuff stuff) => new(ArmorParts.Id(spot, form, stuff), 1);
        static ItemStack Helm(ArmorForm form, ArmorStuff stuff) => Part(ArmorSpot.Helm, form, stuff);
        static ItemStack Visor(ArmorStuff stuff) => Part(ArmorSpot.Visor, ArmorForm.Visor, stuff);
        static ItemStack Crest(ArmorStuff stuff) => Part(ArmorSpot.Crest, ArmorForm.Crest, stuff);
        ItemStack linen = Helm(ArmorForm.Padding, ArmorStuff.Linen), fur = Helm(ArmorForm.Padding, ArmorStuff.Fur);
        ItemStack mail = Helm(ArmorForm.Chain, ArmorStuff.Iron), steelMail = Helm(ArmorForm.Chain, ArmorStuff.Steel);

        (string Name, (ushort Hat, ItemStack[] Parts)[] Heads)[] rows =
        [
            ("huete", [(ItemIds.StrawHat, []), (ItemIds.FurHat, []), (ItemIds.LinenHood, []), (0, [linen]), (0, [linen, mail])]),
            ("platte",
            [
                (0, [Helm(ArmorForm.Plate, ArmorStuff.Copper)]), (0, [Helm(ArmorForm.Plate, ArmorStuff.Bronze)]), (0, [linen, mail, Helm(ArmorForm.Plate, ArmorStuff.Iron)]),
                (0, [linen, steelMail, Helm(ArmorForm.Plate, ArmorStuff.Steel)]), (0, [Helm(ArmorForm.Leather, ArmorStuff.Leather)]),
            ]),
            ("bauarten",
            [
                (0, [Helm(ArmorForm.Scale, ArmorStuff.Copper)]), (0, [linen, mail, Helm(ArmorForm.Scale, ArmorStuff.Iron)]), (0, [Helm(ArmorForm.Lamellar, ArmorStuff.Bronze)]),
                (0, [Helm(ArmorForm.Lamellar, ArmorStuff.Steel)]), (0, [Helm(ArmorForm.Brigandine, ArmorStuff.Iron)]),
            ]),
            ("visiere",
            [
                (0, [fur, Helm(ArmorForm.Plate, ArmorStuff.Copper), Visor(ArmorStuff.Copper)]), (0, [linen, mail, Helm(ArmorForm.Plate, ArmorStuff.Bronze), Visor(ArmorStuff.Bronze)]),
                (0, [Helm(ArmorForm.Scale, ArmorStuff.Iron), Visor(ArmorStuff.Iron)]), (0, [Helm(ArmorForm.Plate, ArmorStuff.Steel), Visor(ArmorStuff.Steel)]),
                (0, [Helm(ArmorForm.Leather, ArmorStuff.Leather), Visor(ArmorStuff.Copper)]),
            ]),
            ("zier",
            [
                (0, [Helm(ArmorForm.Plate, ArmorStuff.Copper), Crest(ArmorStuff.Bone)]), (0, [Helm(ArmorForm.Plate, ArmorStuff.Bronze), Crest(ArmorStuff.Fur)]),
                (0, [mail, Helm(ArmorForm.Plate, ArmorStuff.Iron), Crest(ArmorStuff.Linen)]), (0, [Helm(ArmorForm.Lamellar, ArmorStuff.Steel), Crest(ArmorStuff.Fur)]),
                (0, [Helm(ArmorForm.Plate, ArmorStuff.Steel), Crest(ArmorStuff.Linen)]),
            ]),
        ];

        var feet = s.Player.WorldPosition.ToBlockPos();
        var area = new List<(BlockPos, ushort)>();
        for (int x = -6; x <= 6; x++)
        for (int z = -7; z <= 3; z++)
        {
            area.Add((feet.Offset(x, -1, z), BlockIds.Planks));
            for (int up = 0; up <= 4; up++) area.Add((feet.Offset(x, up, z), z == -5 && up <= 3 ? BlockIds.Stone : BlockIds.Air));
        }
        s.SetInventoryOpen(false);
        server.ClearInventoryForTest("Probe");
        s.Client.SendChat("/heilen");
        s.Client.SendChat("/wetter klar");
        s.Client.SendChat("/zeit 12");
        server.RemoveCreaturesNearForTest(new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 0.5), 40);
        server.SetBlocks([.. area]);
        await Seconds(1.5);

        const float apart = 0.92f;
        var middle = new Vec3d(feet.X + 0.5, feet.Y, feet.Z - 2.5);
        int most = 0;
        foreach (var (name, heads) in rows)
        {
            var figures = new List<Model>();
            for (int i = 0; i < heads.Length; i++)
            {
                var (hat, parts) = heads[i];
                var worn = new ushort[ArmorRules.Slots];
                worn[ArmorRules.ClothingFirst] = hat;
                worn[ArmorRules.ClothingFirst + 1] = ItemIds.LinenShirt;
                worn[ArmorRules.ClothingFirst + 2] = ItemIds.LinenTrousers;
                var look = default(Appearance).With(Feature.Hair, i % 4).With(Feature.HairColor, i * 2).With(Feature.Beard, i == 2 ? (int)BeardStyle.Full : 0).With(Feature.Build, i % 2);
                CheckHead($"{name} {i + 1}", PlayerShapes.Build(look, worn, parts));
                var figure = new Model(look) { Position = s.Renderer.ToLocal(middle + new Vec3d((i - (heads.Length - 1) / 2.0) * apart, 0, 0)) };
                figure.SetWorn(worn, parts);
                most = Math.Max(most, figure.PieceCount);
                s.AddChild(figure);
                figures.Add(figure);
            }
            // etwas oberhalb der Köpfe, damit man die Kuppeln sieht
            LookFrom(s, middle + new Vec3d(0, 0.35, 2.75), middle + new Vec3d(0, 1.72, 0));
            foreach (var (side, turn) in new[] { ("vorn", MathF.PI + 0.5f), ("hinten", 0.55f) })
            {
                foreach (var figure in figures) figure.Rotation = new Vector3(0, turn, 0);
                await Seconds(0.7);
                Shot($"helme_{name}_{side}");
            }
            foreach (var figure in figures) figure.QueueFree();
        }
        Note($"Helme an der Figur: höchstens {most} Stücke je Figur");
        if (most > 330) Fail($"eine Figur mit Helm besteht aus {most} Stücken");
    }

    /// <summary>Über der Stirn steht eine runde Schale und keine breite, gerade Stufe; der eckige Kopf endet darunter.</summary>
    private void CheckHead(string what, List<Cuboid> pieces)
    {
        const float brow = 1.8f; // in der Figur sitzt der Kopf um 2 cm höher
        static bool Wide(Cuboid c, float least) => c.Max.X - c.Min.X > least && c.Max.Z - c.Min.Z > least;
        var head = pieces.Where(c => c.Bone == Bone.Body && c.Max.Y > brow).ToList();
        if (!head.Any(c => c.Shape is not null && c.Max.Y > 1.88f && Wide(c, 0.36f))) Fail($"{what}: keine runde Kuppel auf dem Kopf");
        foreach (var c in head.Where(c => c.Shape is null && Wide(c, 0.2f)))
            if (c.Min.Y > brow) Fail($"{what}: eine eckige Stufe auf dem Kopf bei {c.Min.Y:0.000} bis {c.Max.Y:0.000}");
            else if (c.Max.Y > 1.85f) Fail($"{what}: der eckige Kopf reicht bis {c.Max.Y:0.000} in die Kuppel");
    }
}
