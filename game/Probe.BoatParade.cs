using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Figures;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Physics;
using Selfcraft.Core.Players;
using Selfcraft.Core.World;
using Selfcraft.Game.World;
using Model = Selfcraft.Game.Player.PlayerModel;

namespace Selfcraft.Game;

/// <summary>
/// Die Boote für sich, ohne Fahrgefühl des Spiels: Jedes liegt auf einem echten Becken, mit und ohne Mannschaft, von der Seite, von vorn, von oben
/// und aus Sicht dessen, der fährt, im Bau und fertig, stehend und in Fahrt (dieselbe Rechnung wie im Spiel, <see cref="BoatBody"/>).
/// </summary>
public partial class Probe
{
    private const int PoolWest = -13, PoolEast = 13, PoolNorth = -46, PoolSouth = 8, PoolDeep = 4, ThingsEast = 36;

    /// <summary>Ein Boot mit Figuren, von der Probe gestellt.</summary>
    private sealed class ParadeBoat
    {
        public required BoatRig Rig { get; init; }
        public required BoatBody Body { get; init; }
        public List<(Model Figure, int Seat)> Crew { get; } = new();
        public BoatInput Input { get; set; }
        public BoatFlags Flags { get; set; }
        public int Step { get; set; } = int.MaxValue;
        public int Added { get; set; }
        public float Wind { get; set; }
        public float Gust { get; set; } = 1;
        public float? Stroke { get; set; }
        public bool Runs { get; set; }
    }

    private readonly List<ParadeBoat> _parade = new();
    private Camera3D? _paradeCamera;

    private async Task BoatParade(GameSession s)
    {
        var server = s.Server!;
        s.SetInventoryOpen(false);
        server.ClearInventoryForTest("Probe");
        server.SetSatietyForTest("Probe", 1400);
        s.Client.SendChat("/wetter klar");
        s.Client.SendChat("/zeit 10");
        var feet = s.Player.WorldPosition.ToBlockPos();
        string only = OS.GetEnvironment("BOOT_TEIL"); // beim Bauen nur ein Teil, leer: alles
        bool Part(string name) => only.Length == 0 || only.Split(',').Contains(name);
        server.RemoveCreaturesNearForTest(s.Player.WorldPosition, 80);
        if (only == "viele") { await ManyBoats(s, feet); return; } // misst nur, läuft sonst nie mit
        if (Part("dinge")) await BoatThings(s, feet);
        if (only == "dinge") return;
        await Pool(s, feet);
        s.Player.Body.Position = Spot(feet, 0, 0, PoolSouth + 9); // steht abseits an Land
        double water = feet.Y - 1 + BlockRegistry.LiquidHeight(BlockIds.Water);
        _paradeCamera = new Camera3D { Fov = 55, Near = 0.05f, Far = 600 };
        s.AddChild(_paradeCamera);
        _paradeCamera.Current = true;
        foreach (var kind in Enum.GetValues<BoatKind>())
            if (Part(kind.ToString().ToLowerInvariant())) await BoatPortrait(s, feet, water, kind);
        _paradeCamera.QueueFree();
        _paradeCamera = null;
        s.Client.SendChat("/zeit 12");
    }

    /// <summary>Floß, Kiele, Paddel, Tuch, Netz und Schraube: auf dem Boden, in der Hand und als Symbole im Gepäck.</summary>
    private async Task BoatThings(GameSession s, BlockPos feet)
    {
        // eigene trockene Stelle: Wo der Spieler steht, liegt nach BoatsLook vielleicht schon ein See
        var home = s.Player.Body.Position;
        int x = feet.X + ThingsEast, top = feet.Y + 24;
        while (top > feet.Y - 24 && !Soil.IsGrass(s.Client.World.GetBlock(new BlockPos(x, top - 1, feet.Z)))) top--;
        if (top == feet.Y - 24) top = feet.Y;
        var dry = new BlockPos(x, top, feet.Z);
        var b = new List<(BlockPos, ushort)>();
        for (int dx = -14; dx <= 6; dx++)
        for (int dz = -9; dz <= 9; dz++)
        for (int y = -3; y <= 12; y++) b.Add((dry.Offset(dx, y, dz), y >= 0 ? BlockIds.Air : y == -1 ? Soil.Grass(2) : BlockIds.Dirt));
        s.Server!.SetBlocks([.. b]);
        s.Player.Teleport(Spot(dry, 0, 0, 0));
        await Until(() => Soil.IsGrass(s.Client.World.GetBlock(dry.Offset(-14, -1, 9))), 8, "die Wiese für die Gegenstände");
        await Seconds(1.5);
        await FormsGround(s, "boot_dinge", BoatItems.Ids);
        var server = s.Server!;
        server.ClearInventoryForTest("Probe");
        for (int i = 0; i < BoatItems.Ids.Length; i++) server.SetSlotForTest("Probe", i, new ItemStack(BoatItems.Ids[i], 1));
        await Until(() => s.Client.Inventory[BoatItems.Ids.Length - 1].Id != 0, 4, "die Bootsteile im Gepäck");
        s.SetInventoryOpen(true);
        await Seconds(0.6);
        Shot("boot_dinge_symbole");
        s.SetInventoryOpen(false);
        server.ClearInventoryForTest("Probe");
        s.Player.Teleport(home);
        await Seconds(0.5);
    }

    /// <summary>Ein Becken mit Sandgrund und grasigem Ufer.</summary>
    private async Task Pool(GameSession s, BlockPos feet)
    {
        for (int z0 = PoolNorth - 6; z0 <= PoolSouth + 14; z0 += 10)
        {
            var b = new Dictionary<BlockPos, ushort>();
            for (int x = PoolWest - 8; x <= PoolEast + 8; x++)
            for (int z = z0; z < Math.Min(z0 + 10, PoolSouth + 15); z++)
            {
                bool wet = x >= PoolWest && x <= PoolEast && z >= PoolNorth && z <= PoolSouth;
                b[feet.Offset(x, -PoolDeep - 2, z)] = BlockIds.Granite;
                b[feet.Offset(x, -PoolDeep - 1, z)] = BlockIds.Sand;
                for (int y = -PoolDeep; y <= -1; y++) b[feet.Offset(x, y, z)] = wet ? BlockIds.Water : y == -1 ? Soil.Grass(2) : BlockIds.Dirt;
                for (int y = 0; y <= 13; y++) b[feet.Offset(x, y, z)] = BlockIds.Air;
            }
            s.Server!.SetBlocks([.. b.Select(p => (p.Key, p.Value))]);
            await Seconds(0.2);
        }
        await Until(() => s.Client.World.GetBlock(feet.Offset(PoolEast, -1, PoolNorth)) == BlockIds.Water, 15, "das Becken steht");
        await Seconds(2);
    }

    private ParadeBoat Launch(GameSession s, BoatKind kind, Vec3d at, double yaw, int crew)
    {
        var def = Boats.Get(kind);
        var boat = new ParadeBoat { Rig = new BoatRig(kind), Body = new BoatBody(def) { Position = at with { Y = at.Y - def.Draft }, Yaw = yaw } };
        s.AddChild(boat.Rig.Node);
        for (int i = 0; i < Math.Min(crew, def.Seats.Length); i++)
        {
            var figure = new Model(i == 0 ? default : Appearance.Random(new Random(i * 7 + 3)));
            s.AddChild(figure);
            boat.Crew.Add((figure, i));
        }
        _parade.Add(boat);
        Show(s, boat, 0);
        return boat;
    }

    private void Land(ParadeBoat boat)
    {
        _parade.Remove(boat);
        boat.Rig.Node.QueueFree();
        foreach (var (figure, _) in boat.Crew) figure.QueueFree();
    }

    private static void Show(GameSession s, ParadeBoat boat, double dt)
    {
        var body = boat.Body;
        if (boat.Runs) body.Step(s.Client.World, boat.Input, dt);
        float stroke = boat.Stroke ?? (float)body.Stroke;
        boat.Rig.Node.Transform = new Transform3D(new Basis(Vector3.Up, (float)body.Yaw), s.Renderer.ToLocal(body.Position));
        boat.Rig.Apply(new BoatLook(boat.Step, boat.Added, boat.Flags, (float)body.Speed, stroke, (float)boat.Input.Turn, (float)boat.Input.Power, boat.Wind, boat.Gust), dt);
        foreach (var (figure, seat) in boat.Crew)
        {
            // im Spiel setzen das RemotePlayers und PlayerController nach dem Licht an der Stelle; hier liegt alles unter freiem Himmel
            figure.SetBrightness(0.025f + 0.975f * MathF.Pow(BlockMaterials.Daylight, 1.35f));
            figure.Transform = boat.Rig.Node.Transform * boat.Rig.Seat(seat);
            figure.PoseSeat(boat.Rig.Def.Drive, seat == 0, stroke, (float)boat.Input.Turn);
        }
    }

    /// <summary>So lange laufen lassen; die Kamera folgt, wenn sie an einem Boot hängt.</summary>
    private async Task Sail(GameSession s, double seconds, Action? camera = null)
    {
        double left = seconds, last = Time.GetTicksUsec() / 1e6;
        while (left > 0)
        {
            await Frame();
            double now = Time.GetTicksUsec() / 1e6, dt = Math.Min(now - last, 0.1);
            last = now;
            left -= dt;
            foreach (var boat in _parade) Show(s, boat, dt);
            camera?.Invoke();
        }
    }

    private void Aim(GameSession s, Vec3d from, Vec3d to)
    {
        var a = s.Renderer.ToLocal(from);
        var b = s.Renderer.ToLocal(to);
        _paradeCamera!.LookAtFromPosition(a, b, MathF.Abs((b - a).Normalized().Y) > 0.98f ? Vector3.Forward : Vector3.Up);
    }

    /// <summary>Stelle im Rahmen des Boots (rechts, hoch über der Wasserlinie, nach hinten) in der Welt.</summary>
    private static Vec3d Around(ParadeBoat boat, double right, double up, double back) =>
        Boats.ToWorld(boat.Body.Position, boat.Body.Yaw, new Vec3d(right, up + boat.Rig.Def.Draft, back));

    private async Task BoatPortrait(GameSession s, BlockPos feet, double water, BoatKind kind)
    {
        var def = Boats.Get(kind);
        string name = "boot_" + kind.ToString().ToLowerInvariant();
        double size = def.HalfLength;
        string only = OS.GetEnvironment("BOOT_BILD");
        bool Want(string shot) => only.Length == 0 || only.Split(',').Contains(shot);

        // im Stand: leer, dann mit Mannschaft
        var boat = Launch(s, kind, Spot(feet, 0, 0, -4) with { Y = water }, 0.0, 0);
        if (Want("stand"))
        {
            Aim(s, Around(boat, size * 1.25, size * 0.62 + 0.5, -size * 1.15), Around(boat, 0, 0.15, 0));
            await Sail(s, 1.2);
            Shot(name + "_1_schraeg");
            Aim(s, Around(boat, size * 1.9, 0.5, 0), Around(boat, 0, 0.35, 0));
            await Sail(s, 0.4);
            Shot(name + "_2_seite");
            Aim(s, Around(boat, 0, size * 2.0, 0.02), Around(boat, 0, 0, 0));
            await Sail(s, 0.4);
            Shot(name + "_3_oben");
        }
        Land(boat);

        if (Want("bau") && def.Steps.Length > 0)
        {
            // jeder Bauschritt halb und ganz
            int step = 0;
            foreach (var (at, added) in Enumerable.Range(0, def.Steps.Length).SelectMany(i => new[] { (i, 0), (i, (def.Steps[i].Count + 1) / 2) }))
            {
                if (added == 0 && at > 0 && def.Steps[at - 1].Count < 3) continue;
                boat = Launch(s, kind, Spot(feet, 0, 0, -4) with { Y = water }, 0.0, 0);
                (boat.Step, boat.Added) = (at, added);
                Aim(s, Around(boat, size * 1.15, size * 0.75 + 0.5, -size * 1.05), Around(boat, 0, 0.1, 0));
                await Sail(s, 0.5);
                Shot($"{name}_4_bau_{step++}");
                Land(boat);
            }
        }

        if (!Want("fahrt")) return;
        boat = Launch(s, kind, Spot(feet, 0, 0, 3) with { Y = water }, 0.0, def.Seats.Length);
        boat.Runs = true;
        boat.Input = new BoatInput(1, 0);
        boat.Flags = BoatFlags.Sail | BoatFlags.Lit;
        boat.Wind = 0.9f;
        await Sail(s, 2.4, () => Aim(s, Around(boat, size * 1.5, size * 0.7 + 0.4, -size * 1.0), Around(boat, 0, 0.3, 0)));
        Shot(name + "_5_fahrt");
        if (def.Drive == BoatDrive.Sail) // Mast und beide Segel ganz
        {
            // Wind von hinten: von achtern gesehen; danach von der Seite, das Boot liegt still, die Segel stehen
            boat.Runs = false;
            await Sail(s, 0.3, () => Aim(s, Around(boat, 2.6, 3.0, 9.2), Around(boat, -0.6, 2.75, 0)));
            Shot(name + "_9_fern_1");
            boat.Wind = 2.0f;
            await Sail(s, 2.2, () => Aim(s, Around(boat, -8.6, 3.2, 1.2), Around(boat, -0.4, 2.7, 0)));
            Shot(name + "_9_fern_2");
            await Sail(s, 0.2, () => Aim(s, Around(boat, 8.6, 2.4, -2.2), Around(boat, 0, 2.7, 0)));
            Shot(name + "_9_fern_3");
            boat.Wind = 0.9f;
            boat.Runs = true;
        }
        await Sail(s, 0.35, () => Aim(s, Around(boat, -size * 1.7, size * 0.35 + 0.2, size * 0.5), Around(boat, 0, 0.35, 0)));
        Shot(name + "_6_fahrt");
        await Sail(s, 0.3, () => Aim(s, Around(boat, 0, size * 1.6 + 2, size * 2.6), Around(boat, 0, 0, size * 0.4)));
        Shot(name + "_7_kielwasser");
        // Haltung aus der Nähe, durch den Zug hindurch
        if (def.Drive is BoatDrive.Oars or BoatDrive.Paddle)
            for (int i = 0; i < 4; i++)
            {
                boat.Stroke = 0.02f + i * 0.25f;
                await Sail(s, 0.25, () => Aim(s, Around(boat, 1.9, 1.5, def.Seats[0].Z - 1.7), Around(boat, 0, 0.75, def.Seats[0].Z - 0.2)));
                Shot($"{name}_7_haltung_{i}");
            }
        else
        {
            await Sail(s, 0.25, () => Aim(s, Around(boat, 1.9, 1.5, def.Seats[0].Z - 1.7), Around(boat, 0, 0.75, def.Seats[0].Z - 0.2)));
            Shot($"{name}_7_haltung");
        }
        boat.Stroke = null;
        // aus den Augen dessen, der fährt: den eigenen Kopf sieht man nicht
        boat.Crew[0].Figure.Headless = true;
        void Eyes()
        {
            var seat = boat.Rig.Node.Transform * boat.Rig.Seat(0);
            _paradeCamera!.Fov = 75;
            _paradeCamera.Transform = seat * new Transform3D(new Basis(Vector3.Right, -0.35f), new Vector3(0, 1.62f - BoatMotion.SeatDrop, -0.08f));
        }
        for (int i = 0; i < 3; i++)
        {
            await Sail(s, 0.42, Eyes);
            Shot($"{name}_8_eigene_{i}");
        }
        _paradeCamera!.Fov = 55;
        boat.Crew[0].Figure.Headless = false;
        if (kind == BoatKind.Trawler) // das Netz hinter dem Heck
        {
            boat.Flags |= BoatFlags.Net;
            await Sail(s, 2.4, () => Aim(s, Around(boat, 5.5, 4.2, 8.5), Around(boat, 0, 0.2, 5)));
            Shot(name + "_9_netz");
        }
        if (kind == BoatKind.Foil) // in voller Fahrt auf den Flügeln
        {
            boat.Body.Position = Spot(feet, 3, 0, 4) with { Y = boat.Body.Position.Y };
            boat.Body.Yaw = 0;
            boat.Body.Speed = def.Speed;
            await Sail(s, 1.5, () => Aim(s, Around(boat, -5.6, 0.75, -1.2), Around(boat, 0, 0.45, 0.4)));
            Shot(name + "_6_abgehoben");
            await Sail(s, 0.35, () => Aim(s, Around(boat, 3.6, 2.0, -5), Around(boat, 0, 0.3, 0)));
            Shot(name + "_6_abgehoben_vorn");
            boat.Body.Position = Spot(feet, 0, 0, 4) with { Y = boat.Body.Position.Y };
            await Sail(s, 1.3, () => Aim(s, Around(boat, 3.2, 3.4, 7.5), Around(boat, 0, 0.1, 0)));
            Shot(name + "_6_abgehoben_hinten");
            boat.Body.Position = Spot(feet, 0, 0, -12) with { Y = boat.Body.Position.Y };
        }
        if (def.Drive is BoatDrive.Steam or BoatDrive.Battery) // Glut, Anzeigen und Scheinwerfer im Dunkeln
        {
            boat.Runs = false;
            boat.Flags |= BoatFlags.Lamp;
            s.Client.SendChat("/zeit 23");
            await Sail(s, 1.5, () => Aim(s, Around(boat, size * 1.1, size * 0.6 + 0.6, -size * 1.0), Around(boat, 0, 0.3, 0)));
            Shot(name + "_9_nacht");
            boat.Crew[0].Figure.Headless = true;
            await Sail(s, 0.3, Eyes);
            Shot(name + "_9_nacht_eigene");
            _paradeCamera.Fov = 55;
            s.Client.SendChat("/zeit 10");
            await Sail(s, 1);
        }
        Land(boat);
    }
}
