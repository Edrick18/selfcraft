using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Content;
using Selfcraft.Core.Content.Riding;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Players;
using Selfcraft.Core.World;
using Model = Selfcraft.Game.Player.PlayerModel;

namespace Selfcraft.Game;

/// <summary>
/// <c>WareLittle</c>: kleine Laternen neben den großen, an Wand und Decke, die Schamotteroste mit ihren Mauern, Laternen am Hals der Reittiere und das
/// Korallenarmband am Handgelenk.
/// </summary>
public partial class Probe
{
    private async Task WareLittle(GameSession s)
    {
        var server = s.Server!;
        var (cx, g, cz) = await ClutterGround(s, 48, 14);
        s.Hud.Visible = false;
        var b = new Dictionary<BlockPos, ushort>();
        BlockPos P(int x, int y, int z) => new(cx + x, g + 1 + y, cz + z);
        Vector3 L(double x, double y, double z) => s.Renderer.ToLocal(new Vec3d(cx + 0.5 + x, g + 1 + y, cz + 0.5 + z));
        async Task Place(string what)
        {
            await ClutterSet(s, [.. b.Where(p => p.Value == BlockIds.Planks).Select(p => (p.Key, p.Value))], "Unterbau");
            await ClutterSet(s, [.. b.Select(p => (p.Key, p.Value))], what);
        }
        async Task Clear()
        {
            await ClutterSet(s, [.. b.Select(p => (p.Key, BlockIds.Air))], "abräumen");
            b.Clear();
        }
        // je Metall eine Spalte, von vorn nach hinten: ohne Futter, Silber, Gold, Elektrum, dahinter die große
        for (int m = 0; m < Lanterns.Metals.Length; m++)
            for (int l = 0; l < 5; l++)
            {
                for (int y = 0; y < l; y++) b[P(m - 6, y, 3 - l)] = BlockIds.Planks;
                b[P(m - 6, l, 3 - l)] = Lanterns.Of(Lanterns.Metals[m].Metal, (Lining)(l % 4), l < 4).First;
            }
        await Place("kleine Laternen");
        await Closeup(s, () => (L(0, 4.8, 8.6), L(0, 1.8, 1.2)), "klein_alle", 62, 0.8);
        await Closeup(s, () => (L(-4.4, 2.4, 5.2), L(-4.4, 1.2, 2)), "klein_links", 50, 0.4);
        await Closeup(s, () => (L(0, 2.4, 5.2), L(0, 1.2, 2)), "klein_mitte", 50, 0.4);
        await Closeup(s, () => (L(4.4, 2.4, 5.2), L(4.4, 1.2, 2)), "klein_rechts", 50, 0.4);
        await Closeup(s, () => (L(-5.5, 0.9, 4), L(-5.5, 0.3, 3)), "klein_nah", 50, 0.4);
        await Clear();

        for (int x = -4; x <= 4; x++)
        {
            for (int y = 0; y < 4; y++) b[P(x, y, 0)] = BlockIds.Planks;
            b[P(x, 3, 1)] = BlockIds.Planks;
            var kind = Lanterns.Of(Lanterns.Metals[(x + 4) % 13].Metal, (Lining)((x + 4) % 4), x < 3);
            if (x % 2 == 0) b[P(x, 1, 1)] = Lamps.Make(kind, Mount.Wall, Enumerable.Range(0, 4).First(f => Facings.Dir(f) == (0, -1)));
            else b[P(x, 2, 1)] = Lamps.Make(kind, Mount.Ceiling);
        }
        await Place("kleine Laternen an Wand und Decke");
        await Closeup(s, () => (L(0, 2, 5), L(0, 1.6, 0)), "klein_wand", 60, 0.8);
        await Closeup(s, () => (L(-2.2, 1.8, 2.9), L(-3, 1.6, 0.6)), "klein_wand_nah", 56, 0.4);
        await Clear();

        for (int t = 0; t <= OreIds.RefractoryTiers; t++)
        {
            b[P(t * 2 - 3, 0, 2)] = Gratings.Of(t);
            b[P(t * 2 - 3, 0, 0)] = b[P(t * 2 - 3, 1, 0)] = t == 0 ? BlockIds.FireBrickWall : OreIds.Wall(t);
        }
        await Place("Roste und Mauern");
        await Closeup(s, () => (L(0, 2.6, 6.6), L(0, 0.6, 1)), "klein_roste", 56, 0.8);
        await Clear();
        s.Hud.Visible = true;
        await WareBag(s, [.. Lanterns.SmallItems.Select(id => new ItemStack(id, 1)), .. Enumerable.Range(0, 4).Select(t => new ItemStack(Gratings.Of(t), 1)),
            .. Enumerable.Range(1, 3).Select(t => new ItemStack(OreIds.Wall(t), 1)), .. Enumerable.Range(1, 3).Select(t => new ItemStack(OreIds.Refractory(t), 1))], "klein_fach");
        await WareHand(s, new ItemStack(Lanterns.Of(Metal.Gold, Lining.Silver, true).First, 1), "klein_in_der_hand");

        // Reittiere: groß in Eisen, groß in Gold, klein in Kupfer, klein in Messing mit Silber
        s.Hud.Visible = false;
        ushort[] worn = [Lanterns.Of(Metal.Iron).First, Lanterns.Of(Metal.Gold).First, Lanterns.Of(Metal.Copper, small: true).First, Lanterns.Of(Metal.Brass, Lining.Silver, true).First];
        for (int i = 0; i < worn.Length; i++)
        {
            int deer = server.SpawnAnimalForTest(EntityKind.Wapiti, i % 2 == 0 ? Livestock.Female : Livestock.Male, new Vec3d(cx + 0.5, g + 1, cz + 0.5));
            server.MakeMountForTest(deer, Tack.Tamed | Tack.Saddle | Tack.Bridle | Tack.Lantern, worn[i]);
            await Until(() => s.Client.MountLanterns.GetValueOrDefault(deer) == worn[i], 5, "die Laterne hängt am Hals");
            // Beim Äsen hängt der Hals herab, deshalb mehrere Aufnahmen; die letzten beiden bei Nacht, mit ihrem Licht
            for (int n = 0; n < 6; n++)
            {
                if (n is 0 or 4) s.Client.SendChat(n == 0 ? "/zeit 12" : "/zeit 23");
                await Seconds(1.5);
                await Closeup(s, () =>
                {
                    var e = s.Client.Entities[deer];
                    var ahead = new Vec3d(-Math.Sin(e.Yaw), 0, -Math.Cos(e.Yaw));
                    var right = new Vec3d(-ahead.Z, 0, ahead.X);
                    return (s.Renderer.ToLocal(e.Position + ahead * 1.9 + right * 1.1 + new Vec3d(0, 1.3, 0)), s.Renderer.ToLocal(e.Position + ahead * 0.7 + new Vec3d(0, 1.2, 0)));
                }, $"klein_reittier_{i}_{n}", 52, 0.4);
            }
            server.RemoveCreaturesNearForTest(new Vec3d(cx + 0.5, g + 1, cz + 0.5), 40);
            await Until(() => !s.Client.Entities.ContainsKey(deer), 5, "das Tier ist weg");
        }

        s.Client.SendChat("/zeit 12");

        // Korallenarmband an zwei Figuren, dann an der eigenen Hand und im Charakterfenster
        ushort[] Dress(ushort wrist)
        {
            var set = new ushort[ArmorRules.Slots];
            set[ArmorRules.ClothingFirst + 1] = ItemIds.LinenShirt;
            set[ArmorRules.ClothingFirst + 2] = ItemIds.LinenTrousers;
            set[DecoJewels.WristSlot] = wrist;
            return set;
        }
        var row = new List<Model>();
        ushort[] wrists = [NatureItems.Bracelet, DecoJewels.Of("bracelet_seed_oak"), NatureItems.Bracelet];
        for (int i = 0; i < wrists.Length; i++)
        {
            var figure = new Model(default(Appearance).With(Feature.Build, i % 2)) { Position = L(i * 1.2 - 1.2, 0, 0) };
            figure.SetWorn(Dress(wrists[i]), []);
            s.AddChild(figure);
            row.Add(figure);
        }
        foreach (int side in (int[])[-1, 1])
        {
            await Closeup(s, () => (L(0, 1.4, side * 3.4), L(0, 1, 0)), $"koralle_reihe_{(side < 0 ? "a" : "b")}", 52, 0.8);
            await Closeup(s, () => (L(-0.9, 1.1, side * 1.0), L(-1.2, 0.85, 0)), $"koralle_nah_{(side < 0 ? "a" : "b")}", 52, 0.4);
        }
        foreach (var figure in row) figure.QueueFree();
        s.Hud.Visible = true;
        var own = Dress(NatureItems.Bracelet);
        for (int slot = 0; slot < own.Length; slot++) server.SetArmorForTest("Probe", slot, own[slot]);
        await Until(() => s.Client.Armor.Select(a => a.IsEmpty ? (ushort)0 : a.Id).SequenceEqual(own), 5, "angelegt");
        await Seconds(0.6);
        Shot("koralle_eigene_hand");
        s.SetInventoryOpen(true);
        await Seconds(0.2);
        s.SetCharacterOpen(true);
        await Seconds(0.8);
        Shot("koralle_charakter");
        s.SetInventoryOpen(false);
        for (int slot = 0; slot < own.Length; slot++) server.SetArmorForTest("Probe", slot, 0);
    }
}
