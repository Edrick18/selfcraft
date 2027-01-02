using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Audio;
using Selfcraft.Core.Client;
using Selfcraft.Core.Content;
using Selfcraft.Core.Content.Chemistry;
using Selfcraft.Core.Content.Herdbook;
using Selfcraft.Core.Content.Riding;
using Selfcraft.Core.Content.Wool;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;
using Selfcraft.Game.World;

namespace Selfcraft.Game;

/// <summary>
/// Paket Herdbook: <c>HerdLineup</c> stellt die Rassen einer Art nebeneinander, erwachsen, jung, mit Trophäe und Symbolen; <c>HerdThings</c> zeigt Trophäen an der Wand,
/// Felle, Eier und Wolle in Gepäck, Hand, Nest und am Boden; <c>HerdTaken</c> nimmt im Schleichen eine Trophäe; <c>HerdRide</c> sattelt die drei Wapitis;
/// <c>HerdVoices</c> spielt die Bärenstimmen; <c>HerdBook</c> öffnet die Lexikonseiten in kleinen Fenstern und mit großer Oberfläche.
/// </summary>
public partial class Probe
{
    /// <summary>Alle neuen Rassen mit der ursprünglichen daneben; <c>Tall</c>: Platz, den ein erwachsenes Tier braucht (Blöcke).</summary>
    private static readonly (string Name, EntityKind Kind, byte[] Breeds, double Wide, double Tall)[] HerdRows =
    [
        ("huhn", EntityKind.Chicken, [0, 1, 2, 3, 4], 1.15, 0.6), ("waschbaer", EntityKind.Raccoon, [0, 1, 2], 1.5, 0.5), ("hyaene", EntityKind.Hyena, [0, 1, 2], 2.4, 0.95),
        ("gazelle", EntityKind.Gazelle, [0, 1, 2], 2.4, 1.1), ("wapiti", EntityKind.Wapiti, [0, 1, 2], 4.2, 2.1), ("schaf", EntityKind.Sheep, [0, 2, 3, 4, 5], 2.3, 1),
    ];

    /// <summary>Was es von einer Rasse als Symbol gibt.</summary>
    private static IEnumerable<ItemStack> HerdGoods(EntityKind kind, byte breed)
    {
        yield return Trophies.Stack(Trophies.Stuffed, kind, breed, true);
        yield return Trophies.Stack(Trophies.Stuffed, kind, breed, false);
        if (kind == EntityKind.Chicken)
        {
            yield return BreedMarks.From(new ItemStack(ItemIds.Egg, 1), kind, breed);
            yield return BreedMarks.From(new ItemStack(ItemIds.FertileEgg, 1), kind, breed);
            yield break;
        }
        yield return BreedMarks.From(new ItemStack(ItemIds.Hide, 1), kind, breed);
        yield return BreedMarks.From(new ItemStack(ChemistryItems.Pelt, 1), kind, breed);
        if (kind == EntityKind.Sheep) yield return Fleece.Wool(breed, true, 1);
    }

    private static readonly bool HerdQuick = false;

    private async Task HerdLineup(GameSession s)
    {
        var (stand, floor) = await BeastMeadow(s);
        s.Player.Body.Position = stand;
        s.Hud.Visible = false;
        const double Right = 0, Camera = -Math.PI / 2;
        foreach (var (name, kind, breeds, wide, tall) in HerdRows)
        {
            var shown = new List<int>();
            var props = new List<Node>();
            bool hens = kind == EntityKind.Chicken;
            byte female = hens ? Chickens.Hen : Livestock.Female, male = hens ? Chickens.Rooster : Livestock.Male, young = hens ? Chickens.Chick : Livestock.Baby;
            double total = wide * breeds.Length, away = Math.Max(1.6, total * 0.62), x = stand.X - 2 - away;
            void Put(byte variant, byte breed, double nearer, double side, double yaw)
            {
                byte look = kind == EntityKind.Sheep ? (byte)(Fleece.Full | (Fleece.Of(breed).Domestic ? Fleece.Woolly : 0)) : (byte)0;
                var e = new ClientEntity(-62000 - ++_beastDummy, kind, new Vec3d(x + nearer, floor, stand.Z + side), (float)yaw, variant, 60,
                    BeastLook.Pack(breed, Mood.Calm) | (look != 0 ? Selfcraft.Core.Content.Animals.BeastMarks.Pack(Selfcraft.Core.Content.Animals.BeastMarks.With(look)) : 0));
                s.Client.Entities[e.Id] = e;
                s.Entities.Add(e);
                shown.Add(e.Id);
            }
            void Clear()
            {
                foreach (int id in shown) { s.Client.Entities.Remove(id); s.Entities.Forget(id); }
                shown.Clear();
                foreach (var p in props) p.QueueFree();
                props.Clear();
            }
            var layer = new CanvasLayer { Layer = 60 };
            AddChild(layer);
            var row = new HBoxContainer { AnchorRight = 1, OffsetTop = 12 };
            layer.AddChild(row);
            foreach (byte breed in breeds)
            {
                var cell = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
                cell.AddChild(new Label { Text = Breeds.Of(kind, breed)!.Name, HorizontalAlignment = HorizontalAlignment.Center });
                var icons = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
                foreach (var good in HerdGoods(kind, breed))
                {
                    var icon = new TextureRect { CustomMinimumSize = Vector2.One * Math.Min(64, 1500f / (breeds.Length * 5)), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize };
                    icon.ShowIcon(BlockMaterials.Icon(good, s.Client.Guns));
                    icons.AddChild(icon);
                }
                cell.AddChild(icons);
                row.AddChild(cell);
            }

            double Side(int i) => total / 2 - (i + 0.5) * wide; // von links nach rechts
            async Task Take(string what, double turn)
            {
                for (int i = 0; i < breeds.Length; i++)
                {
                    Put(male, breeds[i], -wide * 0.42, Side(i) + wide * 0.16, Right + turn);
                    Put(female, breeds[i], wide * 0.1, Side(i) - wide * 0.08, Right + turn * 0.8);
                    Put(young, breeds[i], wide * 0.52, Side(i) + wide * 0.24, Right + turn - 0.2);
                    var mesh = ItemMeshes.Get(Trophies.Stack(Trophies.Stuffed, kind, breeds[i], true), s.Client.Guns);
                    var bust = new MeshInstance3D { Mesh = mesh, Scale = Vector3.One * (float)Math.Clamp(wide * 0.3, 0.35, 0.8) };
                    bust.Rotation = new Vector3(0, (float)Camera + 0.5f, 0);
                    bust.Position = s.Renderer.ToLocal(new Vec3d(x + wide * 0.62, floor, stand.Z + Side(i) - wide * 0.27)) - new Vector3(0, mesh.GetAabb().Position.Y * bust.Scale.Y, 0);
                    s.AddChild(bust);
                    props.Add(bust);
                }
                await FurnishShot(s, new Vec3d(x + away + wide * 0.4, floor + tall * 1.35, stand.Z), new Vec3d(x, floor + tall * 0.62, stand.Z), $"{name}_{what}", 50, 1.1);
                Clear();
            }
            await Take("1_seite", 0);
            await Take("2_schraeg", -0.75);
            layer.Visible = false;
            if (!HerdQuick)
                foreach (byte breed in breeds)
                {
                    Put(male, breed, 0, wide * 0.32, Camera + 0.75);
                    Put(female, breed, 0, -wide * 0.32, Right - 0.5);
                    Put(young, breed, wide * 0.45, 0.05, Camera + 0.5);
                    double near = Math.Max(1.5, wide * 1.15);
                    await FurnishShot(s, new Vec3d(x + near, floor + tall * 1.2, stand.Z), new Vec3d(x, floor + tall * 0.6, stand.Z), $"{name}_nah_{breed}", 50, 0.9);
                    Clear();
                }
            layer.QueueFree();
        }
        s.Hud.Visible = true;
        Note("HerdLineup: fertig");
    }

    private async Task HerdThings(GameSession s)
    {
        var server = s.Server!;
        var (cx, y, cz) = await FurnishRoom(s, 48, 11, 5);
        BlockPos At(int x, int up = 0, int z = 0) => new(cx + x, y + up, cz + z);
        Vec3d Eye(double x, double up, double z) => new(cx + x, y + up, cz + z);
        // je Art eine Wand mit Männchen oben und Weibchen unten
        var hung = new List<(BlockPos At, ItemStack Stack)>();
        foreach (var (name, kind, breeds, _, _) in HerdRows)
        {
            for (int i = 0; i < breeds.Length; i++)
            {
                hung.Add((At(i * 2 - breeds.Length + 1, 2), Trophies.Stack(Trophies.Stuffed, kind, breeds[i], true)));
                hung.Add((At(i * 2 - breeds.Length + 1, 0), Trophies.Stack(Trophies.Stuffed, kind, breeds[i], false)));
            }
            server.SetBlocks([.. hung.Select(h => (h.At, BlockIds.Air))]);
            await Seconds(0.4);
            server.SetBlocks([.. hung.Select((h, i) => (h.At, TrophyIds.MountOf(i % TrophyIds.Shapes)))]);
            await Until(() => hung.All(h => TrophyIds.IsMount(s.Client.World.GetBlock(h.At))), 5, "Halterungen hängen");
            foreach (var (at, stack) in hung) server.PutInContainerForTest(at, 0, stack);
            await Seconds(1.2);
            foreach (var (at, stack) in hung)
                if (server.ContainerSlotsForTest(at)[0] != stack) Fail($"An der Halterung hängt nicht {ItemRegistry.Describe(stack)}");
            await FurnishShot(s, Eye(0.5, 1.9, 3.4 + breeds.Length * 0.75), Eye(0.5, 1.5, 0), $"wand_{name}", 52, 0.8);
            server.SetBlocks([.. hung.Select(h => (h.At, BlockIds.Air))]);
            hung.Clear();
            await Seconds(0.3);
        }

        // Nester mit Eiern aller Rassen
        for (int i = 0; i < 5; i++) server.SetBlocks([(At(-2 + i, 0, 2), BlockIds.Henbox)]);
        await Seconds(0.6);
        for (int i = 0; i < 5; i++)
            for (int k = 0; k < 3; k++) server.PutInContainerForTest(At(-2 + i, 0, 2), k, new ItemStack(k == 2 ? ItemIds.FertileEgg : ItemIds.Egg, 1) { Hue = (byte)i });
        await Seconds(0.8);
        await FurnishShot(s, Eye(0.5, 2.1, 5.0), Eye(0.5, 0.15, 2.5), "nester", 52, 0.8);
        for (int i = 0; i < 5; i++) server.SetBlocks([(At(-2 + i, 0, 2), BlockIds.Air)]);

        // Gepäck: alles, was eine Rasse trägt
        s.Hud.Visible = true;
        static int Place(int i) => i < 10 ? i : i + 4; // dazwischen die Taschenfelder
        var goods = HerdRows.SelectMany(r => r.Breeds.SelectMany(b => HerdGoods(r.Kind, b))).ToList();
        goods.AddRange(BreedMarks.Coats.SelectMany(c => new[] { ChemistryItems.SaltedHide, ChemistryItems.OiledHide }.Select(id => BreedMarks.From(new ItemStack(id, 1), c.Kind, c.Breed))));
        goods.Add(Trophies.Stack(Trophies.Raw, EntityKind.Hyena, Breeds.Striped, true));
        goods.Add(new ItemStack(Trophies.Stuffed, 1));
        goods.Add(Fleece.Wool(Breeds.Merino, true, 3) with { Id = WoolIds.Roving });
        for (int page = 0; page * 24 < goods.Count; page++)
        {
            server.ClearInventoryForTest("Probe");
            var part = goods.Skip(page * 24).Take(24).ToList();
            for (int i = 0; i < part.Count; i++) server.SetSlotForTest("Probe", Place(i), part[i]);
            await Until(() => s.Client.Inventory[Place(part.Count - 1)] is var last && last.Id == part[^1].Id && last.Hue == part[^1].Hue, 5, "im Rucksack"); // Rohes altert schon
            s.SetInventoryOpen(true);
            await Seconds(1.2);
            Shot($"gepaeck_{page}");
            s.SetInventoryOpen(false);
            await Seconds(0.3);
        }
        Note("Namen: " + string.Join(", ", goods.Select(g => ItemRegistry.Describe(g)).Distinct()));

        // in der Hand und am Boden
        ItemStack[] some = [Trophies.Stack(Trophies.Stuffed, EntityKind.Wapiti, Breeds.Roosevelt, true), Trophies.Stack(Trophies.Stuffed, EntityKind.Chicken, Breeds.Brahma, true),
            Trophies.Stack(Trophies.Raw, EntityKind.Raccoon, Breeds.Cozumel, true), BreedMarks.From(new ItemStack(ItemIds.Hide, 1), EntityKind.Hyena, Breeds.Striped), new ItemStack(ItemIds.Egg, 1) { Hue = Breeds.Araucana }];
        for (int i = 0; i < some.Length; i++)
        {
            server.ClearInventoryForTest("Probe");
            server.SetSlotForTest("Probe", 0, some[i]);
            await Until(() => s.Client.Inventory[0].Id == some[i].Id && s.Client.Inventory[0].Hue == some[i].Hue, 3, "im Fach");
            s.Client.SelectSlot(0);
            await Seconds(0.7);
            Shot($"hand_{i}");
        }
        server.ClearInventoryForTest("Probe");
        var laid = goods.Where((_, i) => i % 3 == 0).Take(27).ToList();
        for (int i = 0; i < laid.Count; i++) server.DropItemForTest(Eye(-4.5 + i % 9 * 1.15, 0.5, 2 + i / 9 * 1.3), laid[i], 1000);
        await Seconds(1.6);
        await FurnishShot(s, Eye(0.2, 3.4, 8.2), Eye(0.2, 0, 3), "am_boden", 60, 0.6);
        await FurnishShot(s, Eye(-2.5, 1.6, 5.6), Eye(-2.5, 0.1, 3), "am_boden_nah", 60, 0.4);
        server.RemoveCreaturesNearForTest(Eye(0, 0, 3), 20);
        Note("HerdThings: fertig");
    }

    /// <summary>Wie ein Spieler: schleichen, Messer in der Hand, rechte Taste halten; im Fenster liegt die Trophäe, und an der Halterung hängt sie.</summary>
    private async Task HerdTaken(GameSession s)
    {
        var server = s.Server!;
        var (cx, y, cz) = await FurnishRoom(s, 80, 8, 4);
        s.Hud.Visible = true;
        server.ClearInventoryForTest("Probe");
        server.RemoveCreaturesNearForTest(new Vec3d(cx, y, cz), 60);
        server.SetSlotForTest("Probe", 0, new ItemStack(ItemIds.FlintKnife, 1));
        await Until(() => s.Client.Inventory[0].Id == ItemIds.FlintKnife, 3, "Messer");
        s.Client.SelectSlot(0);
        foreach (bool sneak in new[] { false, true })
        {
            double x = cx + (sneak ? 4.5 : 0.5); // der erste Kadaver bleibt liegen
            var at = new Vec3d(x, y, cz + 2.5);
            server.SpawnRemainsForTest(EntityKind.Carcass, EntityKind.Hyena, at, Livestock.Male, breed: Breeds.Striped);
            await RuinsStand(s, new Vec3d(x, y + 0.01, cz + 4.6));
            void Shift(bool down) => Input.ParseInputEvent(new InputEventKey { Device = MouseCapture.ProbeDevice, PhysicalKeycode = Key.Shift, Keycode = Key.Shift, ShiftPressed = down, Pressed = down });
            if (sneak) Shift(true);
            await Seconds(0.5);
            Face(s, at + new Vec3d(0, 0.25, 0));
            await Seconds(0.5);
            Note($"Blickziel: {s.Hud.LookAtText}");
            Input.ParseInputEvent(new InputEventMouseButton { Device = MouseCapture.ProbeDevice, ButtonIndex = MouseButton.Right, Pressed = true });
            await Until(() => s.Client.Container is { Kind: ContainerKind.Carcass }, 8, "Ausbeute-Fenster");
            Input.ParseInputEvent(new InputEventMouseButton { Device = MouseCapture.ProbeDevice, ButtonIndex = MouseButton.Right, Pressed = false });
            if (sneak) Shift(false);
            await Seconds(0.6);
            var slots = s.Client.Container?.Slots.Where(x => !x.IsEmpty).ToArray() ?? [];
            Note($"{(sneak ? "Im Schleichen" : "Aufrecht")}: {string.Join(", ", slots.Select(x => $"{x.Count} × {ItemRegistry.Describe(x)}"))}");
            if (slots.Any(x => x.Id == Trophies.Raw) != sneak) Fail(sneak ? "Im Schleichen gibt es keine Trophäe" : "Aufrecht gibt es eine Trophäe");
            Shot(sneak ? "ausbeute_schleichen" : "ausbeute_aufrecht");
            s.SetInventoryOpen(false);
            await Seconds(0.4);
            server.RemoveCreaturesNearForTest(at, 10);
            await Seconds(0.4);
        }
        Note("HerdTaken: fertig");
    }

    /// <summary>Die drei Wapitis mit Sattel, Zaum, Taschen und Satteldecke: Alles sitzt auf dem Rücken seiner Rasse.</summary>
    private async Task HerdRide(GameSession s)
    {
        var (stand, floor) = await BeastMeadow(s);
        s.Player.Body.Position = stand;
        s.Hud.Visible = false;
        var rigs = new List<AnimalRig>();
        for (byte breed = 0; breed < 3; breed++)
        {
            var rig = AnimalRig.Create(EntityKind.Wapiti, Livestock.Male, breed)!;
            rig.Node.Position = s.Renderer.ToLocal(new Vec3d(stand.X - 9, floor, stand.Z + 3.4 - breed * 3.4));
            rig.Node.Rotation = new Vector3(0, -0.45f, 0);
            s.AddChild(rig.Node);
            rig.Wear(Tack.Saddle | Tack.Bridle | Tack.Bags | Tack.Pillion, 1);
            rig.SetLight(1, 0, false, 1); // sonst bleiben Sattelzeug und Vlies dunkel
            rigs.Add(rig);
        }
        await FurnishShot(s, new Vec3d(stand.X - 2.2, floor + 2.2, stand.Z), new Vec3d(stand.X - 9, floor + 1, stand.Z), "wapitis_gesattelt", 60, 0.8);
        for (int i = 0; i < 3; i++)
            await FurnishShot(s, new Vec3d(stand.X - 6, floor + 2.3, stand.Z + 3.4 - i * 3.4 - 0.5), new Vec3d(stand.X - 9, floor + 1.2, stand.Z + 3.4 - i * 3.4), $"sattel_{i}", 45, 0.4);
        foreach (var rig in rigs) rig.Node.QueueFree();
        await HerdHarness(s, stand, floor);
        s.Hud.Visible = true;
        Note("HerdRide: fertig");
    }

    /// <summary>Hausschafe im Zuggeschirr (hinten) und im Göpelgeschirr (vorn), mit vollem Vlies und frisch geschoren.</summary>
    private async Task HerdHarness(GameSession s, Vec3d stand, double floor)
    {
        const byte Wool = Selfcraft.Core.Content.Wool.Fleece.Woolly;
        var rigs = new List<AnimalRig>();
        var sheep = new[] { (Breeds.Merino, Livestock.Female, Wool | 4), (Breeds.Merino, Livestock.Female, Wool | 0), (Breeds.HeathSheep, Livestock.Male, Wool | 4), (Breeds.Karakul, Livestock.Male, Wool | 4) };
        for (int row = 0; row < 2; row++)
            for (int i = 0; i < sheep.Length; i++)
            {
                var (breed, sex, look) = sheep[i];
                var rig = AnimalRig.Create(EntityKind.Sheep, sex, breed, (byte)look)!;
                rig.Node.Position = s.Renderer.ToLocal(new Vec3d(stand.X - 6 - row * 2.6, floor, stand.Z + 3 - i * 2));
                rig.Node.Rotation = new Vector3(0, -0.45f, 0);
                s.AddChild(rig.Node);
                rig.SetLight(1, 0, false, 1);
                rigs.Add(rig);
                if (row == 0)
                {
                    var collar = AnimalMeshes.Build(Selfcraft.Core.Figures.AnimalFigures.CollarFor(EntityKind.Sheep, sex, breed, rig.Shorn)!.Figure);
                    rig.Node.AddChild(new MeshInstance3D { Mesh = collar.Mesh, Skin = collar.Skin, Skeleton = new NodePath("..") });
                    continue;
                }
                var m = new Selfcraft.Core.Meshing.MeshData();
                Models.Emit(m, Models.DraftHarness(Selfcraft.Core.Figures.AnimalFigures.UnderHarness(EntityKind.Sheep, sex, breed, rig.Shorn)!, false).Boxes, 0, 0, 0, 1, 0);
                var mesh = new ArrayMesh();
                BlockMaterials.AddSurfaces(mesh, m);
                var bone = new BoneAttachment3D { BoneName = nameof(Selfcraft.Core.Figures.Joint.Body) };
                rig.Node.AddChild(bone);
                bone.AddChild(new MeshInstance3D { Mesh = mesh, Position = -rig.BodyPivot });
            }
        await FurnishShot(s, new Vec3d(stand.X - 1.5, floor + 2.6, stand.Z), new Vec3d(stand.X - 7, floor + 0.5, stand.Z), "schafe_geschirr", 60, 0.8);
        for (int i = 0; i < sheep.Length; i++)
            await FurnishShot(s, new Vec3d(stand.X - 4, floor + 1.4, stand.Z + 3 - i * 2 - 0.4), new Vec3d(stand.X - 6, floor + 0.6, stand.Z + 3 - i * 2), $"geschirr_{i}", 45, 0.4);
        foreach (var rig in rigs) rig.Node.QueueFree();
    }

    /// <summary>Legt die berechneten Bärenstimmen als WAV ab und spielt jede einmal.</summary>
    private async Task HerdVoices(GameSession s)
    {
        var me = s.Player.WorldPosition;
        foreach (var sound in new[] { Sound.BearGrowl, Sound.BlackBearHuff, Sound.PolarBearRoar, Sound.PandaBark, Sound.SunBearRoar, Sound.CallBear, Sound.BlackBearGrunt, Sound.PolarBearChuff, Sound.PandaBleat, Sound.SunBearHum })
        {
            s.Audio.Play(sound, me + new Vec3d(3, 1, 0), 1, 1);
            await Seconds(2.6);
            Note($"{sound}: {Synth.Render(sound, 0).Length / (double)Synth.Rate:0.00} s, {Sounds.Level(sound)} LUFS, „{SoundCaptions.Of(sound)}“");
        }
        Note("HerdVoices: fertig");
    }

    private async Task HerdBook(GameSession s)
    {
        foreach (string page in (string[])["guide:rassen", "guide:schafe", "guide:baeren", "guide:waschbaeren", "guide:hyaenen", "guide:gazellen", "guide:wapitis", "guide:wolle"])
        {
            s.OpenLexicon(page);
            await Seconds(0.8);
            await InAllSizes("lexikon_" + page[6..], () => null);
        }
        s.OpenLexicon($"item:{Trophies.Stuffed}");
        await Seconds(0.8);
        Shot("lexikon_trophaee");
        s.LexiconScreen.Close();
        s.SetInventoryOpen(false);
        Note("HerdBook: fertig");
    }
}
