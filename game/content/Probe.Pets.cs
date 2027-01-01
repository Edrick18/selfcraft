using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Content;
using Selfcraft.Core.Content.Animals;
using Selfcraft.Core.Content.Trade;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Players;
using Selfcraft.Core.World;
using Selfcraft.Game.Player;
using Selfcraft.Game.World;

namespace Selfcraft.Game;

/// <summary>
/// Probelauf der Haustiere (Content/Animals/Pets): alle Rassen von allen Seiten („HundBilder“, „KatzeBilder“), ihre Haltungen („HaustierHaltung“), Hütte, Körbchen, Napf und
/// Falle („HaustierDinge“), Zähmen, Halsband, Name und Anweisungen mit echten Klicks („HaustierLeben“), Hüten, Melden und Bringen („HundArbeit“), Mäuse („MausNacht“) und der
/// Kauf beim Händler („HaustierKauf“).
/// </summary>
public partial class Probe
{
    private void PetSteps(List<(string Step, Func<GameSession, Task> Run)> steps)
    {
        steps.Add(("HundBilder", s => PetLooks(s, EntityKind.Dog, "hund")));
        steps.Add(("KatzeBilder", s => PetLooks(s, EntityKind.Cat, "katze")));
        steps.Add(("HaustierHaltung", PetPoses));
        steps.Add(("HaustierDinge", PetThings));
        steps.Add(("HaustierLeben", PetLife));
        steps.Add(("HundArbeit", DogWork));
        steps.Add(("MausNacht", MouseNight));
        steps.Add(("HaustierKauf", PetShop));
    }

    private const double PetCamera = -Math.PI / 2;

    private ClientEntity PetDummy(GameSession s, EntityKind kind, byte variant, byte breed, Vec3d at, double yaw, PetLook look = default)
    {
        var e = new ClientEntity(-60000 - ++_beastDummy, kind, at, (float)yaw, variant, 60, BeastLook.Pack(breed, Mood.Calm)) { Pet = look };
        s.Client.Entities[e.Id] = e;
        s.Entities.Add(e);
        return e;
    }

    private static void PetGone(GameSession s, List<int> shown)
    {
        foreach (int id in shown)
        {
            s.Client.Entities.Remove(id);
            s.Entities.Forget(id);
        }
        shown.Clear();
    }

    /// <summary>Jede Rasse einzeln groß von vorn, der Seite, hinten, oben und am Kopf; dann Hündin und Welpe, alt und mit Halsband, zuletzt alle neben einem Menschen.</summary>
    private async Task PetLooks(GameSession s, EntityKind kind, string species)
    {
        var (stand, floor) = await BeastMeadow(s);
        bool cat = kind == EntityKind.Cat;
        double tall = Creatures.Get(kind).Height, k = cat ? 0.56 : 1;
        var shown = new List<int>();
        var spot = new Vec3d(stand.X - 9, floor, stand.Z);
        s.Player.Body.Position = stand + new Vec3d(0, 0, 9);
        Vector3 Local(Vec3d at) => s.Renderer.ToLocal(at);
        int breeds = Breeds.Count(kind);
        for (byte b = 0; b < breeds; b++)
        {
            string name = $"{species}_{b}_{Breeds.Name(kind, b, Livestock.Male).ToLowerInvariant().Replace(' ', '_').Replace("ü", "ue").Replace("ä", "ae")}";
            shown.Add(PetDummy(s, kind, kind == EntityKind.Cat && b == Breeds.CalicoCat ? Livestock.Female : Livestock.Male, b, spot, 0).Id); // blickt nach Norden (−Z)
            await Seconds(0.6);
            foreach (var (view, x, y, z, high) in new[]
                     { ("1_schraeg", 1.05, 0.95, -1.15, 0.5), ("2_seite", 1.55, 0.5, 0.0, 0.5), ("3_hinten", -0.8, 0.9, 1.35, 0.5), ("4_oben", 0.25, 2.0, 0.1, 0.5), ("5_kopf", 0.5, 1.0, -1.0, 0.85), ("6_vorn", 0.0, 0.75, -1.5, 0.6) })
            {
                double near = view == "5_kopf" ? 0.85 : 1;
                await Closeup(s, () => (Local(spot + new Vec3d(x * k * near, y * (cat ? 0.6 : 1), z * k * near)), Local(spot + new Vec3d(0, tall * high, view == "5_kopf" ? -0.42 * k : 0))), $"{name}_{view}", view == "5_kopf" ? 36 : 48, 0.5);
            }
            PetGone(s, shown);
            // Weibchen, Welpe, alt und mit Halsband
            byte grown = Livestock.Female;
            double gap = cat ? 0.62 : 1.05;
            shown.Add(PetDummy(s, kind, grown, b, spot + new Vec3d(0, 0, -1.5 * gap), 0.9).Id);
            shown.Add(PetDummy(s, kind, Livestock.Baby, b, spot + new Vec3d(0.3 * k, 0, -0.45 * gap), 0.6).Id);
            shown.Add(PetDummy(s, kind, Livestock.Male, b, spot + new Vec3d(0, 0, 0.5 * gap), 0.9, new PetLook(PetPose.None, PetMarks.Old | PetMarks.Owned, 0, 0, "")).Id);
            shown.Add(PetDummy(s, kind, Livestock.Male, b, spot + new Vec3d(0, 0, 1.6 * gap), 1.0, new PetLook(PetPose.None, PetMarks.Collar | PetMarks.Owned | PetMarks.Happy, (byte)(1 + b * 3), 0, "")).Id);
            await Closeup(s, () => (Local(spot + new Vec3d(2.5 * k, 1.1 * k, 0)), Local(spot + new Vec3d(0, tall * 0.45, 0))), $"{name}_7_familie", 62, 0.8);
            PetGone(s, shown);
        }
        // alle nebeneinander neben einem Menschen
        var man = new PlayerModel(default(Appearance)) { Rotation = new Vector3(0, (float)PetCamera, 0) };
        man.SetWorn([0, 0, 0, ItemIds.StrawHat, ItemIds.LinenShirt, ItemIds.LinenTrousers, ItemIds.LinenShoes, 0]);
        double wide = cat ? 0.75 : 1.25, left = -(breeds + 0.5) * wide / 2;
        for (byte b = 0; b < breeds; b++) shown.Add(PetDummy(s, kind, Livestock.Male, b, spot + new Vec3d(0, 0, left + (b + 0.5) * wide), PetCamera + 0.9).Id);
        man.Position = Local(spot + new Vec3d(0, 0, left + (breeds + 0.4) * wide));
        s.AddChild(man);
        await Closeup(s, () => (Local(spot + new Vec3d(wide * 3.9, 1.3, 0)), Local(spot + new Vec3d(0, 0.6, 0))), $"{species}_8_vergleich", 62, 0.8);
        man.QueueFree();
        PetGone(s, shown);
    }

    /// <summary>Jede Haltung in zwei Ansichten, und das Gehen und Rennen in acht Bildern.</summary>
    private async Task PetPoses(GameSession s)
    {
        var (stand, floor) = await BeastMeadow(s);
        s.Player.Body.Position = stand + new Vec3d(0, 0, 9);
        var spot = new Vec3d(stand.X - 9, floor, stand.Z);
        var shown = new List<int>();
        Vector3 Local(Vec3d at) => s.Renderer.ToLocal(at);
        PetPose[] dog = [PetPose.Sit, PetPose.Lie, PetPose.Sleep, PetPose.Stretch, PetPose.Beg, PetPose.Point, PetPose.Bark, PetPose.Growl, PetPose.Scratch, PetPose.Eat, PetPose.Bow],
            cat = [PetPose.Sit, PetPose.Lie, PetPose.Sleep, PetPose.Stretch, PetPose.Groom, PetPose.Beg, PetPose.Crouch, PetPose.Scratch, PetPose.Eat];
        foreach (var (kind, poses) in new[] { (EntityKind.Dog, dog), (EntityKind.Cat, cat) })
        {
            double k = kind == EntityKind.Cat ? 0.56 : 1;
            for (int i = 0; i < poses.Length; i++)
            {
                byte breed = (byte)(i % Breeds.Count(kind));
                for (int n = 0; n < 2; n++) // links von der Seite, rechts schräg von vorn
                    shown.Add(PetDummy(s, kind, Livestock.Male, breed, spot + new Vec3d(0, 0, (n - 0.5) * 1.35 * k), n == 0 ? 0 : PetCamera + 0.6, new PetLook(poses[i], PetMarks.Owned, 0, 0, "")).Id);
                string name = $"haltung_{(kind == EntityKind.Dog ? "hund" : "katze")}_{(int)poses[i]:00}_{poses[i]}".ToLowerInvariant();
                await Closeup(s, () => (Local(spot + new Vec3d(2.1 * k, 0.95 * k, 0)), Local(spot + new Vec3d(0, 0.28 * k, 0))), name, 52, 1.9);
                PetGone(s, shown);
            }
            // sie gehen und rennen quer durchs Bild
            foreach (var (gait, speed) in new[] { ("gehen", Creatures.Get(kind).WalkSpeed), ("rennen", Creatures.Get(kind).RunSpeed) })
            {
                var runner = PetDummy(s, kind, Livestock.Male, 0, spot + new Vec3d(0, 0, 3), 0, new PetLook(PetPose.None, PetMarks.Owned | PetMarks.Happy, 0, 0, ""));
                shown.Add(runner.Id);
                await Seconds(0.3);
                double began = Time.GetTicksUsec() / 1e6, shot = 0.5;
                for (int i = 0; i < 4;)
                {
                    double t = Time.GetTicksUsec() / 1e6 - began;
                    runner.Position = spot + new Vec3d(0, 0, 3 - t * speed);
                    if (t > shot)
                    {
                        var at = runner.Position;
                        // die Kamera läuft mit
                        await Closeup(s, () =>
                        {
                            double now = Time.GetTicksUsec() / 1e6 - began;
                            runner.Position = at = spot + new Vec3d(0, 0, 3 - now * speed);
                            return (Local(at + new Vec3d(1.5 * k, 0.45 * k, -0.15)), Local(at + new Vec3d(0, 0.32 * k, 0)));
                        }, $"gang_{(kind == EntityKind.Dog ? "hund" : "katze")}_{gait}_{i}", 48, 0.05);
                        shot = Time.GetTicksUsec() / 1e6 - began + 0.13;
                        i++;
                    }
                    await Frame();
                }
                PetGone(s, shown);
            }
        }
        // die Maus
        foreach (var (view, x, y, z) in new[] { ("seite", 0.34, 0.12, 0.0), ("vorn", 0.16, 0.16, -0.3), ("hinten", -0.2, 0.2, 0.28) })
        {
            shown.Add(PetDummy(s, EntityKind.Mouse, 0, 0, spot, 0).Id);
            await Closeup(s, () => (Local(spot + new Vec3d(x, y, z)), Local(spot + new Vec3d(0, 0.06, 0))), $"maus_{view}", 45, 0.6);
            PetGone(s, shown);
        }
    }

    /// <summary>Hütte, Körbchen, Napf und Falle in der Welt von mehreren Seiten, dann am Boden, in der Hand und als Symbol.</summary>
    private async Task PetThings(GameSession s)
    {
        var server = s.Server!;
        var feet = await Paddock(s, 9, 9, 12);
        Vector3 Local(double x, double y, double z) => s.Renderer.ToLocal(new Vec3d(feet.X + 0.5 + x, feet.Y + y, feet.Z + 0.5 + z));
        var stage = new List<(BlockPos, ushort)>();
        for (int f = 0; f < 4; f++) stage.Add((feet.Offset(-3 + f * 2, 0, 5), (ushort)(PetIds.Kennel + f)));
        stage.Add((feet.Offset(-4, 0, 2), PetIds.Basket));
        for (int p = 0; p <= PetIds.BowlPortions; p++) stage.Add((feet.Offset(-2 + p, 0, 2), (ushort)(PetIds.Bowl + p)));
        stage.Add((feet.Offset(3, 0, 2), PetIds.Trap));
        stage.Add((feet.Offset(4, 0, 2), PetIds.TrapSet));
        stage.Add((feet.Offset(5, 0, 2), PetIds.TrapFull));
        server.SetBlocks([.. stage]);
        await Until(() => s.Client.World.GetBlock(feet.Offset(5, 0, 2)) == PetIds.TrapFull, 5, "die Dinge stehen");
        await Seconds(1);
        s.Player.Body.Position = new Vec3d(feet.X + 0.5, feet.Y, feet.Z - 7);
        await Closeup(s, () => (Local(0, 2.6, 0.5), Local(0, 0.4, 5)), "dinge_1_huetten", 70, 0.6);
        await Closeup(s, () => (Local(-4.1, 1.1, 3.5), Local(-3, 0.5, 5)), "dinge_2_huette_nah", 50, 0.6);
        await Closeup(s, () => (Local(-4.4, 1.5, 6.6), Local(-3, 0.5, 5)), "dinge_2_huette_hinten", 50, 0.6);
        await Closeup(s, () => (Local(-4, 1.1, 0.9), Local(-4, 0.15, 2)), "dinge_3_koerbchen", 50, 0.6);
        await Closeup(s, () => (Local(-0.5, 1.4, 0.3), Local(-0.5, 0.1, 2)), "dinge_4_naepfe", 62, 0.6);
        await Closeup(s, () => (Local(4, 1.0, 0.8), Local(4, 0.05, 2)), "dinge_5_fallen", 68, 0.6);
        await Closeup(s, () => (Local(5.3, 0.5, 1.5), Local(5, 0.05, 2)), "dinge_6_falle_nah", 45, 0.6);
        // darin liegen sie wirklich
        string me = "Probe";
        int dog = server.SpawnPetForTest(EntityKind.Dog, Breeds.HuntDog, new Vec3d(feet.X + 0.5 + 1, feet.Y, feet.Z + 5.5), me, order: PetOrder.Stay);
        int cat = server.SpawnPetForTest(EntityKind.Cat, Breeds.TabbyCat, new Vec3d(feet.X + 0.5 - 4, feet.Y + 0.15, feet.Z + 2.5), me, order: PetOrder.Stay);
        var open = PetIds.Opening((ushort)(PetIds.Kennel + 2));
        server.PosePetForTest(dog, PetPose.Lie, 60, (float)Math.Atan2(-open.X, -open.Z));
        server.PosePetForTest(cat, PetPose.Sleep, 60, 0.5f);
        await Until(() => s.Client.Entities.ContainsKey(dog) && s.Client.Entities.ContainsKey(cat), 5, "Hund und Katze");
        await Closeup(s, () => (Local(1 + open.X * 2.1, 0.9, 5 + open.Z * 2.1), Local(1, 0.4, 5)), "dinge_7_hund_in_huette", 50, 2.5);
        await Closeup(s, () => (Local(-4.3, 0.95, 1), Local(-4, 0.15, 2)), "dinge_8_katze_im_koerbchen", 50, 1);
        server.RemoveCreaturesNearForTest(feet.Center, 40);
        ushort[] things = [PetIds.Basket, PetIds.Kennel, PetIds.Bowl, PetIds.Trap, PetIds.Collar, PetIds.Treat, PetIds.Whistle];
        await FormsGround(s, "haustier_dinge", things);
        await Icons(s, "haustier_symbole", things);
    }

    private async Task PetLife(GameSession s)
    {
        var server = s.Server!;
        var feet = await Paddock(s, 9, 9, 12);
        Vec3d Place(double side, double ahead, double up = 0) => new(feet.X + 0.5 + side, feet.Y + up, feet.Z + 0.5 + ahead);
        void Hold(Key key, bool down) => Input.ParseInputEvent(new InputEventKey { Keycode = key, PhysicalKeycode = key, Pressed = down, ShiftPressed = down && key == Key.Shift });
        async Task Hand(ItemStack stack)
        {
            server.SetSlotForTest("Probe", 0, stack);
            await Until(() => stack.IsEmpty ? s.Client.Inventory[0].IsEmpty : s.Client.Inventory[0].Id == stack.Id, 4, "im Fach");
            s.Client.SelectSlot(0);
            await Seconds(0.3);
        }
        async Task<bool> On(int id, Func<bool> done, bool sneak = false, int tries = 8)
        {
            for (int go = 0; go < tries && !done(); go++)
            {
                s.Player.Body.Position = Place(0, 0);
                server.MoveAnimalForTest(id, Place(0, 1.9));
                await Seconds(0.3);
                LookAt(s, server.PositionForTest(id)!.Value + new Vec3d(0, 0.3, 0));
                if (sneak) Hold(Key.Shift, true);
                await Seconds(0.15);
                await Click();
                if (sneak) Hold(Key.Shift, false);
                await Seconds(0.5);
            }
            return done();
        }

        // ein Streuner lässt sich füttern, bis er bleibt
        int dog = server.SpawnPetForTest(EntityKind.Dog, Breeds.Mongrel, Place(0, 2));
        await Until(() => s.Client.Entities.ContainsKey(dog), 5, "der Streuner");
        ushort meat = ItemRegistry.All.First(d => Pets.Eats(d.Id) && d.Id != PetIds.Treat).Id;
        await Hand(new ItemStack(meat, 20));
        server.PosePetForTest(dog, PetPose.None, 60);
        bool tame = false;
        for (int go = 0; go < 12 && !tame; go++)
        {
            server.TrainPetForTest(dog, p => p.FedAt = double.NegativeInfinity); // sonst bräuchte er zwischen zwei Bissen seine Pause
            double before = server.PetForTest(dog)!.Trust;
            await On(dog, () => server.PetForTest(dog)!.Trust > before, tries: 2);
            if (go == 0) Shot("leben_1_fuettern");
            await Seconds(1.2);
            tame = server.PetForTest(dog)!.Owned;
        }
        if (!tame) Fail("der Streuner ließ sich nicht zähmen"); else Note("Zähmen mit Futter: gelungen");

        // Halsband mit Farbe, das Namensfenster
        await Hand(new ItemStack(PetIds.Collar, 1) { Hue = 1 + (int)Dye.Red });
        if (!await On(dog, () => s.PetNameWindow is { IsOpen: true })) Fail("das Namensfenster ging nicht auf");
        else
        {
            await Seconds(0.3);
            Shot("leben_2_namensfenster");
            var window = s.GetWindow();
            var (size, ui) = (window.Size, GameSettings.Options[GameOptions.UiScale]);
            foreach (var (wide, scale, name) in new[] { (new Vector2I(1280, 720), 1.0, "1280"), (new Vector2I(1920, 1080), 1.5, "gross") })
            {
                window.Size = wide;
                GameSettings.Set(GameOptions.UiScale, scale);
                await Seconds(0.5);
                Shot($"leben_2_namensfenster_{name}");
            }
            window.Size = size;
            GameSettings.Set(GameOptions.UiScale, ui);
            s.PetNameWindow!.Write("Bello");
            await Until(() => server.PetForTest(dog)!.Name == "Bello" && s.Client.Entities[dog].Pet.Name == "Bello", 5, "der Name kommt an");
        }
        await Seconds(0.6);
        LookAt(s, server.PositionForTest(dog)!.Value + new Vec3d(0, 0.4, 0));
        await Seconds(0.5);
        Shot("leben_3_halsband_und_name");

        // streicheln, sitzen lassen, folgen
        await Hand(ItemStack.Empty);
        server.PosePetForTest(dog, PetPose.None, 0);
        if (!await On(dog, () => server.CareForTest(dog) is { Petted: true })) Fail("streicheln ging nicht"); else Shot("leben_4_streicheln");
        if (!await On(dog, () => server.PetForTest(dog)!.Order is PetOrder.Stay, sneak: true)) Fail("bleib ging nicht");
        await Seconds(1);
        Shot("leben_5_bleibt");
        if (!await On(dog, () => server.PetForTest(dog)!.Order is PetOrder.Follow, sneak: true)) Fail("folgen ging nicht");
        s.Player.Body.Position = Place(0, -8);
        await Until(() => (server.PositionForTest(dog)!.Value - s.Player.Body.Position).Length < 4, 10, "er läuft nach");

        // ein Schlag durch den eigenen Hund hindurch trifft das Schaf dahinter
        s.Player.Body.Position = Place(0, 0);
        int sheep = server.SpawnAnimalForTest(EntityKind.Sheep, Livestock.Female, Place(0, 2.5), 5);
        await Until(() => s.Client.Entities.ContainsKey(sheep), 5, "das Schaf");
        float health = server.BeastForTest(dog)!.Value.Health;
        bool struck = false;
        await Hand(new ItemStack(ItemRegistry.All.Where(d => d.Tool is not null && Selfcraft.Core.Physics.Melee.IsWeapon(d.Tool)).MaxBy(d => d.Tool!.Blow.Reach)!.Id, 1));
        for (int go = 0; go < 20 && !struck; go++)
        {
            s.Player.Body.Position = Place(0, 0);
            server.PosePetForTest(dog, PetPose.None, 3, 0);
            server.MoveAnimalForTest(dog, Place(0, 1.6));
            server.MoveAnimalForTest(sheep, Place(0, 2.5));
            LookAt(s, Place(0, 2.05, 0.45 + 0.05 * (go % 5)));
            await Seconds(0.3);
            if (s.Player.TargetCreature != dog) continue; // der Hund muss wirklich davor stehen
            float was = server.BeastForTest(sheep)?.Health ?? 0;
            if (go < 5) Shot("leben_7_schlag_am_hund_vorbei");
            s.Player.StrikeForTest();
            await Seconds(0.9);
            struck = (server.BeastForTest(sheep)?.Health ?? 0) < was;
        }
        if (server.BeastForTest(dog)!.Value.Health < health) Fail("der eigene Hund wurde getroffen");
        if (!struck) Fail("der Schlag traf auch das Schaf hinter dem Hund nicht"); else Note("Schlag am Hund vorbei: trifft das Schaf dahinter");
        server.RemoveCreaturesNearForTest(feet.Center, 40);

        // Katze springt auf den Tisch
        var table = feet.Offset(0, 0, 4);
        server.SetBlocks([(table, BlockIds.Chest)]);
        await Until(() => s.Client.World.GetBlock(table) == BlockIds.Chest, 5, "die Truhe steht");
        int cat = server.SpawnPetForTest(EntityKind.Cat, Breeds.RedCat, Place(2, 2), "Probe", order: PetOrder.Stay);
        await Until(() => s.Client.Entities.ContainsKey(cat), 5, "die Katze");
        bool up = false;
        for (double t = 0; t < 40 && !up; t += 0.5)
        {
            server.TrainPetForTest(cat, p => (p.NextPerch, p.Food) = (0, 1));
            await Seconds(0.5);
            up = server.PositionForTest(cat) is { } at && at.Y > feet.Y + 0.6;
        }
        if (!up) Fail("die Katze sprang auf kein Möbel"); else Note("Die Katze springt auf die Truhe");
        await Seconds(2);
        await Closeup(s, () => (s.Renderer.ToLocal(Place(1.2, 2.6, 1.6)), s.Renderer.ToLocal(Place(0, 4, 0.9))), "leben_6_katze_auf_truhe", 50, 1.5);
        server.RemoveCreaturesNearForTest(feet.Center, 40);
        server.SetBlocks([(table, BlockIds.Air)]);
    }

    private async Task DogWork(GameSession s)
    {
        var server = s.Server!;
        var (stand, floor) = await BeastMeadow(s);
        Vec3d Place(double ahead, double side) => new(stand.X - ahead, floor, stand.Z + side);
        void Skilled(int id) => server.TrainPetForTest(id, p => { for (int i = 0; i < p.Skill.Length; i++) p.Skill[i] = 1; p.Food = 1; });
        // hüten
        int dog = server.SpawnPetForTest(EntityKind.Dog, Breeds.HerdDog, Place(3, 2), "Probe");
        Skilled(dog);
        var flock = Enumerable.Range(0, 4).Select(i => server.SpawnAnimalForTest(EntityKind.Sheep, Livestock.Female, Place(20 + i % 2 * 3, -6 + i * 4), 3)).ToList();
        await Until(() => flock.All(s.Client.Entities.ContainsKey), 5, "die Schafe");
        double Spread() => flock.Where(id => server.PositionForTest(id) is not null).Average(id => (server.PositionForTest(id)!.Value - stand).Length);
        double before = Spread();
        server.SetSlotForTest("Probe", 0, new ItemStack(PetIds.Whistle, 1));
        await Until(() => s.Client.Inventory[0].Id == PetIds.Whistle, 4, "die Pfeife");
        s.Client.SelectSlot(0);
        Face(s, Place(18, 0));
        await Seconds(0.4);
        s.Client.SendContent(new PetWhistleMsg(true));
        for (int i = 0; i < 3; i++) { await Seconds(5); Shot($"arbeit_1_hueten_{i}"); }
        for (double t = 0; t < 45 && Spread() > before - 7; t += 1) await Seconds(1);
        Shot("arbeit_1_hueten_fertig");
        Note($"Hüten: im Mittel {before:0.0} Blöcke entfernt, danach {Spread():0.0}");
        if (Spread() > before - 7) Fail("der Hütehund brachte die Schafe nicht heran");
        server.RemoveCreaturesNearForTest(stand, 90);
        // melden
        s.Client.SendChat("/zeit 23");
        int guard = server.SpawnPetForTest(EntityKind.Dog, Breeds.GuardDog, Place(3, 1), "Probe", order: PetOrder.Guard);
        Skilled(guard);
        await Until(() => s.Client.Entities.ContainsKey(guard), 5, "der Hofhund");
        server.SetBlocks([(Place(2, 3).ToBlockPos(), BlockIds.Torch), (Place(5, -1).ToBlockPos(), BlockIds.Torch)]);
        int wolf = server.SpawnAnimalForTest(EntityKind.Wolf, Livestock.Male, Place(20, 0), 0);
        bool warned = false;
        for (double t = 0; t < 20 && !warned; t += 0.1) { await Frame(); await Seconds(0.1); warned = s.Client.Entities.GetValueOrDefault(guard)?.Pet.Pose is PetPose.Bark or PetPose.Growl; }
        if (!warned) Fail("der Hofhund meldete den Wolf nicht"); else Note("Melden: gelungen");
        var at = server.PositionForTest(guard)!.Value;
        await Closeup(s, () => (s.Renderer.ToLocal(at + new Vec3d(-1.6, 0.9, 1.4)), s.Renderer.ToLocal(at + new Vec3d(0, 0.4, 0))), "arbeit_2_meldet", 55, 0.5);
        server.RemoveCreaturesNearForTest(stand, 90);
        s.Client.SendChat("/zeit 10");
        // Beute im Maul
        ushort arrow = ItemRegistry.All.First(d => Hunting.IsArrow(d.Id)).Id;
        int hunter = server.SpawnPetForTest(EntityKind.Dog, Breeds.HuntDog, Place(4, 0), "Probe");
        double clock = server.PetClockForTest();
        server.TrainPetForTest(hunter, p => (p.Carries, p.ErrandUntil) = (new ItemStack(arrow, 1), clock + 60));
        server.PosePetForTest(hunter, PetPose.None, 30, (float)(PetCamera + 0.7));
        await Until(() => s.Client.Entities.GetValueOrDefault(hunter)?.Pet.Carries == arrow, 5, "der Pfeil im Maul");
        at = server.PositionForTest(hunter)!.Value;
        await Closeup(s, () => (s.Renderer.ToLocal(at + new Vec3d(1.25, 0.85, 0.25)), s.Renderer.ToLocal(at + new Vec3d(0.3, 0.5, 0))), "arbeit_3_pfeil_im_maul", 50, 1);
        server.RemoveCreaturesNearForTest(stand, 90);
    }

    private async Task MouseNight(GameSession s)
    {
        var server = s.Server!;
        var feet = await Paddock(s, 9, 9, 12);
        s.Client.SendChat("/zeit 23");
        await Seconds(1);
        var basket = feet.Offset(0, 0, 6);
        ushort reed = BlockIds.ReedBasket;
        server.SetBlocks([(basket, reed), (feet.Offset(-1, 0, 5), BlockIds.Torch), (feet.Offset(3, 0, 5), BlockIds.Torch), (feet.Offset(-4, 0, 3), BlockIds.Torch)]);
        await Until(() => s.Client.World.GetBlock(basket) == reed, 5, "der Korb steht");
        ushort grain = ItemRegistry.All.First(d => d.Food is { Group: FoodGroup.Grain } && d.Key.Contains("grain")).Id;
        server.PutInContainerForTest(basket, 0, new ItemStack(grain, 20));
        s.Player.Body.Position = new Vec3d(feet.X + 0.5, feet.Y, feet.Z - 1);
        await Seconds(0.5);
        int mouse = 0;
        for (int go = 0; go < 20 && mouse == 0; go++) { mouse = server.MouseForTest(s.Client.PlayerId); await Seconds(0.2); }
        if (mouse == 0) { Fail("es kam keine Maus an den Korb"); return; }
        await Until(() => s.Client.Entities.ContainsKey(mouse), 5, "die Maus");
        await Until(() => server.PositionForTest(mouse) is { } p && (p - basket.Center).Length < 1.7, 25, "die Maus am Korb");
        await Closeup(s, () =>
        {
            var at = s.Client.Entities.TryGetValue(mouse, out var e) ? e.Position : basket.Center;
            return (s.Renderer.ToLocal(at + new Vec3d(0.5, 0.7, -0.9)), s.Renderer.ToLocal(at + new Vec3d(0, 0.1, 0)));
        }, "maus_1_am_korb", 50, 0.5);
        for (int i = 0; i < 2; i++) { server.HurryMiceForTest(); await Seconds(1); }
        int left = server.ContainerSlotsForTest(basket)[0].Count;
        Note($"Körner danach: {left} von 20");
        int mice = Math.Max(1, (20 - left + Pets.GrainsPerMouse - 1) / Pets.GrainsPerMouse); // in der Nacht kann von selbst eine zweite dazukommen
        if (left != 20 - mice * Pets.GrainsPerMouse || mice > 2) Fail("je Maus sind es nicht genau zwei Körner");
        for (double t = 0; t < 40 && server.PositionForTest(mouse) is not null; t += 0.5) await Seconds(0.5);
        if (server.PositionForTest(mouse) is { } stays) Fail($"die Maus verschwindet nicht, sie ist {(stays - basket.Center).Length:0.0} Blöcke vom Korb");
        else Note($"Die Maus ist fort; inzwischen von selbst gekommen: {server.MiceCountForTest()}");
        server.RemoveMiceForTest();
        // die Falle
        var trap = feet.Offset(2, 0, 6);
        server.SetBlocks([(trap, PetIds.TrapSet)]);
        mouse = 0;
        for (int go = 0; go < 20 && mouse == 0; go++) { mouse = server.MouseForTest(s.Client.PlayerId); await Seconds(0.2); }
        await Until(() => s.Client.World.GetBlock(trap) is >= PetIds.TrapFull and < PetIds.TrapEnd, 40, "die Falle schnappt zu");
        await Closeup(s, () => (s.Renderer.ToLocal(trap.Center + new Vec3d(0.5, 0.5, -0.9)), s.Renderer.ToLocal(trap.Center + new Vec3d(0, -0.4, 0))), "maus_2_in_der_falle", 50, 0.5);
        // die Katze
        server.SetBlocks([(trap, BlockIds.Air)]);
        mouse = 0;
        for (int go = 0; go < 20 && mouse == 0; go++) { mouse = server.MouseForTest(s.Client.PlayerId); await Seconds(0.2); }
        int cat = server.SpawnPetForTest(EntityKind.Cat, Breeds.TabbyCat, feet.Offset(-3, 0, 4).Center with { Y = feet.Y }, "Probe", order: PetOrder.Stay);
        for (double t = 0; t < 12 && server.MiceCountForTest() > 0; t += 0.5)
        {
            await Seconds(0.5);
            if (t is > 1.9 and < 2.1 && server.PositionForTest(cat) is { } c)
                await Closeup(s, () => (s.Renderer.ToLocal(c + new Vec3d(1, 0.8, -1.1)), s.Renderer.ToLocal(c + new Vec3d(0, 0.15, 0))), "maus_3_katze_jagt", 55, 0.1);
        }
        await Until(() => server.MiceCountForTest() == 0, 30, "die Katze fängt die Maus");
        Note("Korb, Falle und Katze: gelungen");
        server.RemoveCreaturesNearForTest(feet.Center, 40);
        s.Client.SendChat("/zeit 10");
    }

    private async Task PetShop(GameSession s)
    {
        var server = s.Server!;
        var home = s.Player.WorldPosition;
        var camp = server.Generator.TradeCampsWithin((int)home.X, (int)home.Z, 6000).Where(c => c.Type != CampType.Water && Pets.Sells(c.Kind)).MinBy(c => Math.Abs(c.X - home.X) + Math.Abs(c.Z - home.Z));
        if (camp is null) { Fail("kein Händler für Landwirtschaft im Umkreis"); return; }
        await VisitCamp(s, camp);
        server.ClearInventoryForTest("Probe");
        server.SetSlotForTest("Probe", 0, new ItemStack(TradeIds.Coin, 64));
        await Seconds(0.4);
        s.Client.UseBlock(camp.Counter);
        await Until(() => s.TradeWindow is { IsOpen: true }, 5, "Handelsfenster");
        await Seconds(0.6);
        Shot("kauf_1_fenster");
        var window = s.GetWindow();
        var (size, ui) = (window.Size, GameSettings.Options[GameOptions.UiScale]);
        foreach (var (wide, scale, name) in new[] { (new Vector2I(1280, 720), 1.0, "1280"), (new Vector2I(1920, 1080), 1.5, "gross") })
        {
            window.Size = wide;
            GameSettings.Set(GameOptions.UiScale, scale);
            await Seconds(0.5);
            Shot($"kauf_1_fenster_{name}");
        }
        window.Size = size;
        GameSettings.Set(GameOptions.UiScale, ui);
        s.TradeWindow!.BuyPet(false);
        s.TradeWindow!.BuyPet(true);
        await Until(() => server.AnimalsOfKindForTest(EntityKind.Dog).Any() && server.AnimalsOfKindForTest(EntityKind.Cat).Any(), 6, "Welpe und Kätzchen gekauft");
        s.TradeWindow!.RequestClose();
        await Seconds(1);
        int pup = server.AnimalsOfKindForTest(EntityKind.Dog).Last();
        var at = server.PositionForTest(pup)!.Value;
        await Closeup(s, () => (s.Renderer.ToLocal(at + new Vec3d(1.3, 1.2, 1.3)), s.Renderer.ToLocal(at + new Vec3d(0, 0.25, 0))), "kauf_2_welpe", 55, 0.8);
        s.Client.SendChat(At(home));
        await Until(() => s.Renderer.IsMeshed(home.ToBlockPos().Chunk), 30, "zurück am Start");
        await Seconds(1);
    }
}
