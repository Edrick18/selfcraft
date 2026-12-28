using System;
using System.Linq;
using System.Threading.Tasks;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Amboss-Umbau im Probelauf. Teil A: links hinter dem Spieler vier Ambosse in allen Richtungen, darauf ein glühender Kupferbarren,
/// eine Luppe und ein kalter Eisenbarren; ein Bild von allen und eines nah am glühenden Barren.
/// Teil B: an der Stelle eines Ambosses eine Esse; mit der Holzzange in der Nebenhand den glühenden Barren herausnehmen, ohne sich
/// zu verbrennen; Leiste und Inventar mit dem Nebenhand-Feld fotografieren.
/// Teil D: Kupfer-, Bronze- und Eisenamboss nebeneinander, die Ambossform mit 900 Einheiten Kupfer gießen, den Kupferamboss
/// herausnehmen; eine Luppe nimmt nur der Bronzeamboss.
/// Teil E: Hammerwerk mit Dampfmaschine über einem Bronzeamboss schlägt eine glühende Luppe von selbst zum Eisenbarren.
/// </summary>
public partial class Probe
{
    private async Task AnvilModels(GameSession s)
    {
        var server = s.Server!;
        var feet = s.Player.WorldPosition.ToBlockPos();
        BlockPos At(int ahead, int side, int up = 0) => feet.Offset(ahead, up, side);
        int Slot(ushort id) => Array.FindIndex(s.Client.Inventory.Snapshot(), x => x.Id == id);

        var stage = new System.Collections.Generic.List<(BlockPos, ushort)>();
        for (int a = -8; a <= -1; a++)
        for (int sd = -11; sd <= -3; sd++)
        {
            stage.Add((At(a, sd, -1), BlockIds.Granite));
            for (int up = 0; up <= 3; up++) stage.Add((At(a, sd, up), BlockIds.Air));
        }
        BlockPos[] anvils = [At(-6, -10), At(-6, -8), At(-6, -6), At(-6, -4)];
        for (int f = 0; f < 4; f++) stage.Add((anvils[f], Anvils.Make(f)));
        server.SetBlocks([.. stage]);
        await ClearHotbar(s);
        s.Client.SendChat("/gib anvil 1");
        await Until(() => anvils.All(p => Anvils.Is(s.Client.World.GetBlock(p))) && Slot(BlockIds.Anvil) >= 0, 3, "vier Ambosse und einer in der Hand");
        s.Client.SelectSlot(Slot(BlockIds.Anvil));

        ushort cu = Metals.Ingot(Metal.Copper), fe = Metals.Ingot(Metal.Iron);
        server.PutInContainerForTest(anvils[1], ContainerRules.AnvilInputSlot, Heat.With(new ItemStack(cu, 1), 1000));
        server.PutInContainerForTest(anvils[2], ContainerRules.AnvilInputSlot, Heat.With(new ItemStack(ItemIds.Bloom, 1), 1100));
        server.PutInContainerForTest(anvils[3], ContainerRules.AnvilInputSlot, new ItemStack(fe, 1));
        await Until(() => s.AnvilView.VoxelsAt(anvils[1]) == Forging.VoxelsPerIngot && s.AnvilView.GlowsAt(anvils[1])
            && s.AnvilView.VoxelsAt(anvils[2]) > Forging.VoxelsPerIngot && s.AnvilView.VoxelsAt(anvils[3]) == Forging.VoxelsPerIngot
            && !s.AnvilView.GlowsAt(anvils[3]), 3, "Stücke auf den Ambossen zu sehen");
        Note($"Ambosse: {string.Join(", ", anvils.Select(p => Facings.Name(Anvils.Facing(s.Client.World.GetBlock(p)))))}; "
             + $"Würfel {string.Join("/", anvils.Select(p => s.AnvilView.VoxelsAt(p)))}");

        // Alle vier von vorn
        s.Player.Body.Position = new Vec3d(feet.X - 1.5, feet.Y, feet.Z - 6.5);
        await Seconds(0.2);
        await AimAt(s, At(-6, -7), 8, 4, 8);
        await Seconds(0.5);
        Shot("112_ambosse_vier_richtungen");

        // Nah am glühenden Kupferbarren
        s.Player.Body.Position = new Vec3d(anvils[1].X + 2.2, feet.Y, anvils[1].Z + 1.3);
        await Seconds(0.2);
        await AimAt(s, anvils[1], 8, 10, 8);
        await Seconds(0.5);
        Shot("113_amboss_gluehender_barren");

        // Teil B: Holzzange in die Nebenhand, mit ihr den glühenden Barren aus der Esse nehmen
        var forge = anvils[2];
        server.SetBlocks([.. anvils.Select(p => (p, BlockIds.Air)), (forge, BlockIds.Forge)]);
        await ClearHotbar(s);
        s.Client.SendChat("/gib wood_tongs 1");
        await Until(() => s.Client.World.GetBlock(forge) == BlockIds.Forge && Slot(ItemIds.WoodTongs) >= 0, 3, "Esse und Holzzange");
        server.PutInContainerForTest(forge, ContainerRules.ForgeHeatSlot, Heat.With(new ItemStack(cu, 1), 1050));
        s.Client.SelectSlot(Slot(ItemIds.WoodTongs));
        await Seconds(0.1);
        s.Client.SwapHands();
        await Until(() => s.Client.OffHand.Id == ItemIds.WoodTongs && s.Hud.OffHandShows(ItemIds.WoodTongs), 3, "Zange in der Nebenhand");
        s.Player.Body.Position = new Vec3d(forge.X + 0.5, feet.Y, forge.Z + 2.3);
        await Seconds(0.2);
        await AimAt(s, forge, 8, 16, 8);
        float health = s.Client.Stats?.Health ?? 0;
        s.Client.UseBlock(forge);
        await Until(() => s.Client.Inventory.SelectedStack.Id == cu && Heat.Of(s.Client.Inventory.SelectedStack) > 900, 3, "glühender Barren mit der Zange gefasst");
        await Seconds(2.2);
        Note($"Zange: {ItemRegistry.Describe(s.Client.OffHand)}; Leben {health:0.0} → {s.Client.Stats?.Health:0.0}");
        if ((s.Client.Stats?.Health ?? 0) < health - 0.4f) throw new Exception("mit Zange verbrannt");
        Shot("114_zange_nebenhand_gluehender_barren");
        s.SetInventoryOpen(true);
        s.SetCharacterOpen(true);
        await Seconds(0.6);
        Shot("115_inventar_nebenhand");
        s.SetInventoryOpen(false);
        await Seconds(0.2);
        server.ClearInventoryForTest("Probe");
        await Until(() => s.Client.OffHand.IsEmpty, 3, "Nebenhand geleert");

        // Teil D: Kupfer-, Bronze- und Eisenamboss nebeneinander; die Ambossform am Boden mit 900 Einheiten Kupfer füllen
        var moldSpot = anvils[3];
        server.SetBlocks((anvils[0], Anvils.Make(Anvils.Copper, 0)), (anvils[1], Anvils.Make(Anvils.Bronze, 0)), (anvils[2], BlockIds.Anvil));
        await ClearHotbar(s);
        s.Client.SendChat("/gib mold_anvil 1");
        await Until(() => anvils.Take(3).All(p => Anvils.Is(s.Client.World.GetBlock(p))) && Slot(ItemIds.AnvilMold) >= 0, 3, "drei Ambosse und die Ambossform");
        s.Player.Body.Position = new Vec3d(moldSpot.X + 0.5, feet.Y, moldSpot.Z + 2.3);
        await Seconds(0.2);
        s.Client.SelectSlot(Slot(ItemIds.AnvilMold));
        await Seconds(0.1);
        s.Client.UseBlock(moldSpot.Offset(0, -1, 0));
        await Until(() => s.Client.World.GetBlock(moldSpot) == BlockIds.CastingMold, 3, "Ambossform am Boden");
        int Empty() => Enumerable.Range(0, Inventory.HotbarSize).First(i => s.Client.Inventory[i].IsEmpty);
        int hand = Empty();
        server.SetOffHandForTest("Probe", new ItemStack(ItemIds.SteelTongs, 1));
        server.SetSlotForTest("Probe", hand, Casting.Molten(Metal.Copper, Casting.AnvilUnits, 1250));
        await Until(() => s.Client.Inventory[hand].Id == ItemIds.CrucibleMolten, 3, "Tiegel mit 900 Einheiten Kupfer");
        s.Client.SelectSlot(hand);
        await Seconds(0.1);
        s.Client.UseBlock(moldSpot);
        await Until(() => server.MoldAt(moldSpot) is { Metal: Metal.Copper, Units: Casting.AnvilUnits }, 3, "Ambossform voll");
        await AimAt(s, moldSpot, 8, 4, 8);
        await Seconds(0.5);
        Shot("116_ambossform_gegossen");
        await Until(() => server.MoldAt(moldSpot).Temperature < Heat.MeltPoint(Metal.Copper), 60, "Kupfer in der Ambossform erstarrt");
        server.SetFireTemperatureForTest(moldSpot, 190);
        s.Client.SelectSlot(Empty());
        await Seconds(0.1);
        s.Client.UseBlock(moldSpot);
        await Until(() => Slot(BlockIds.CopperAnvil) >= 0, 3, "Kupferamboss aus der Form genommen");
        server.SetBlocks((moldSpot, BlockIds.Air));

        // Stufen: eine glühende Luppe nimmt der Kupferamboss nicht, der Bronzeamboss schon
        server.SetSlotForTest("Probe", 0, Heat.With(new ItemStack(ItemIds.Bloom, 1), 1100));
        await Until(() => s.Client.Inventory[0].Id == ItemIds.Bloom, 3, "Luppe in der Hand");
        s.Client.SelectSlot(0);
        s.Player.Body.Position = new Vec3d(anvils[1].X - 1.3, feet.Y, anvils[1].Z + 0.5);
        await Seconds(0.2);
        s.Client.UseBlock(anvils[0]);
        await Seconds(0.6);
        if (s.Client.Anvils.ContainsKey(anvils[0]) || s.Client.Inventory[0].Id != ItemIds.Bloom) Fail("der Kupferamboss nimmt Eisen");
        s.Client.UseBlock(anvils[1]);
        await Until(() => s.Client.Anvils.ContainsKey(anvils[1]) && s.AnvilPicker.IsOpen, 3, "Luppe auf dem Bronzeamboss");
        s.AnvilPicker.RequestClose();
        await Until(() => !s.AnvilPicker.IsOpen, 3, "Wahl geschlossen");
        server.PutInContainerForTest(anvils[0], ContainerRules.AnvilInputSlot, Heat.With(new ItemStack(cu, 1), 950));
        server.PutInContainerForTest(anvils[2], ContainerRules.AnvilInputSlot, Heat.With(new ItemStack(Metals.Ingot(Metal.Steel), 1), 1150));
        await Until(() => s.AnvilView.VoxelsAt(anvils[0]) > 0 && s.AnvilView.VoxelsAt(anvils[2]) > 0, 3, "Stücke auf allen drei Ambossen");
        Note($"Stufen: {string.Join(", ", anvils.Take(3).Select(p => BlockRegistry.Get(s.Client.World.GetBlock(p)).Name))}; Kupferamboss nahm die Luppe nicht; "
             + $"in der Hand {ItemRegistry.Get(s.Client.Inventory[Slot(BlockIds.CopperAnvil)].Id).Name}");
        s.Player.Body.Position = new Vec3d(feet.X - 1.5, feet.Y, feet.Z - 6.5);
        await Seconds(0.2);
        await AimAt(s, At(-6, -8), 8, 4, 8);
        await Seconds(0.6);
        Shot("117_amboss_stufen");
        s.Player.Body.Position = new Vec3d(anvils[1].X - 1.6, feet.Y, anvils[1].Z + 0.5);
        await Seconds(0.2);
        await AimAt(s, anvils[1], 8, 10, 8);
        await Seconds(0.5);
        Note("Blickziel: " + s.Hud.LookAtText);
        if (!s.Hud.LookAtText.Contains("Bronzeamboss")) Fail("Blickziel nennt die Ambossstufe nicht");
        server.ClearInventoryForTest("Probe");

        // Teil E: Dampfmaschine, Achse und Hammerwerk neben einem Bronzeamboss (Alles bewegt sich, Teil 4: Nockenwelle entlang X, der
        // Kopf am langen Stiel zeigt nach Norden auf den Amboss); eine glühende Luppe wird von selbst zum Eisenbarren
        server.SetBlocks([.. anvils.Select(p => (p, BlockIds.Air))]);
        var water = At(-4, -10);
        var engine = At(-4, -10, 1);
        var hammer = At(-2, -10, 1);
        var anvilE = At(-2, -11, 1);
        server.SetBlocks((At(-5, -10), BlockIds.Granite), (At(-4, -11), BlockIds.Granite), (At(-4, -9), BlockIds.Granite), (At(-3, -10), BlockIds.Granite),
            (At(-2, -10), BlockIds.Granite), (At(-2, -11), BlockIds.Granite),
            (water, BlockIds.Water), (engine, Facings.Make(BlockIds.SteamEngine, 1)), (At(-3, -10, 1), BlockIds.Axle), (hammer, BlockIds.TripHammer), (anvilE, BlockIds.BronzeAnvil),
            (anvilE.Offset(2, 0, 0), BlockIds.Granite)); // Tritt, von dem man auf Amboss und Stiel schaut
        await Until(() => s.Client.World.GetBlock(hammer) == BlockIds.TripHammer && s.Client.World.GetBlock(anvilE) == BlockIds.BronzeAnvil, 3, "Hammerwerk neben dem Amboss");
        server.PutInContainerForTest(engine, ContainerRules.FuelSlot, new ItemStack(ItemIds.Coal, 8));
        server.LightForTest(engine);
        await Until(() => server.PowerAt(hammer).Supply == Mechanics.SteamEnginePower, 5, "Kraft am Hammerwerk");
        server.PutInContainerForTest(anvilE, ContainerRules.AnvilInputSlot, Heat.With(new ItemStack(ItemIds.Bloom, 1), 1300));
        await Until(() => s.Client.PieceOn(anvilE) is { } piece && piece.SlagCount > 0, 3, "Luppe liegt als Stück unter dem Hammerkopf");
        // von Osten auf Hammerwerk und Amboss: der Stiel liegt quer im Bild
        s.Player.Body.Position = new Vec3d(anvilE.X + 2.45, anvilE.Y + 1, anvilE.Z + 0.9);
        await Seconds(0.2);
        await AimAt(s, anvilE, 8, 12, 14);
        await Seconds(0.6);

        // Teil 4: der Stiel hebt und fällt so oft, wie die Nocken der Welle es vorgeben
        await Until(() => s.RotorView.HelveAt(hammer) > HelveMotion.MaxTilt * 0.9f, 2, "Stiel oben");
        Shot("125_hammerwerk_oben");
        await Until(() => s.RotorView.HelveAt(hammer) == 0, 2, "Kopf liegt auf");
        Shot("126_hammerwerk_unten");

        // Teil G: bei jedem Aufschlag Funken, und wer das Hammerwerk anschaut, sieht, was es tut
        int sparks = s.HammerSparks;
        await Until(() => s.HammerSparks > sparks, 3, "Funken beim Aufschlag des Hammerwerks");
        await Seconds(0.1);
        Shot("126b_hammerwerk_funken");
        await AimAt(s, hammer, 11.5, 12, 14); // ein Pfosten des Gestells
        await Seconds(0.3);
        Note("Blickziel Hammerwerk: " + s.Hud.LookAtText.Replace("\n", " / "));
        if (!s.Hud.LookAtText.Contains("Schlägt")) Fail("Blickziel sagt nicht, dass das Hammerwerk schlägt");
        Shot("126c_hammerwerk_stand");
        // von der Seite, damit man den Schwanzhammer als Ganzes sieht (ohne den Tritt davor)
        var step = s.Player.Body.Position;
        server.SetBlocks((anvilE.Offset(2, 0, 0), BlockIds.Air), (anvilE.Offset(4, -1, 0), BlockIds.Granite), (anvilE.Offset(4, -1, 1), BlockIds.Granite));
        s.Player.Body.Position = new Vec3d(anvilE.X + 4.3, anvilE.Y, anvilE.Z + 1.0);
        await Seconds(0.4);
        await AimAt(s, anvilE, 8, 11, 16);
        await Until(() => s.RotorView.HelveAt(hammer) > HelveMotion.MaxTilt * 0.9f, 2, "Stiel oben");
        Shot("126d_seite_oben");
        await Until(() => s.RotorView.HelveAt(hammer) == 0, 2, "Kopf liegt auf");
        Shot("126e_seite_unten");
        server.SetBlocks((anvilE.Offset(2, 0, 0), BlockIds.Granite), (anvilE.Offset(4, -1, 0), BlockIds.Air), (anvilE.Offset(4, -1, 1), BlockIds.Air));
        await Seconds(0.2);
        s.Player.Body.Position = step;
        await AimAt(s, anvilE, 8, 12, 14);
        await Seconds(0.3);
        int drops = 0;
        bool raised = false;
        var clock = System.Diagnostics.Stopwatch.StartNew();
        while (clock.Elapsed.TotalSeconds < 4)
        {
            await Frame();
            float tilt = s.RotorView.HelveAt(hammer) ?? 0;
            if (tilt > HelveMotion.MaxTilt * 0.5f) raised = true;
            else if (tilt == 0 && raised)
            {
                raised = false;
                drops++;
            }
        }
        double expected = HelveMotion.StrikesPerSecond(s.RotorView.SpeedAt(hammer) ?? 0) * clock.Elapsed.TotalSeconds;
        Note($"Hammerwerk: Welle {s.RotorView.SpeedAt(hammer):0.00} je Sekunde, {drops} Schläge in {clock.Elapsed.TotalSeconds:0.0} s (erwartet {expected:0.0})");
        if (Math.Abs(drops - expected) > 1.5) Fail("Schläge passen nicht zur Drehzahl");
        Note($"Hammerwerk: Kraft {server.PowerAt(hammer).Supply} erzeugt, {server.PowerAt(hammer).Demand:0.##} gebraucht; Luppe noch {s.Client.PieceOn(anvilE)?.Wrong()} Würfel falsch");
        Shot("118_hammerwerk_luppe");
        await Until(() => s.Client.Anvils.TryGetValue(anvilE, out var v) && v.Item.Id == Metals.Ingot(Metal.Iron), 60, "Hammerwerk schlägt die Luppe zum Eisenbarren");
        await Seconds(0.5);
        Note($"Hammerwerk fertig: {ItemRegistry.Describe(s.Client.Anvils[anvilE].Item)} auf dem Amboss");
        Shot("119_hammerwerk_eisenbarren");
        server.SetBlocks((water, BlockIds.Granite), (engine, BlockIds.Air), (At(-3, -10, 1), BlockIds.Air), (hammer, BlockIds.Air), (anvilE, BlockIds.Air), (anvilE.Offset(2, 0, 0), BlockIds.Air));

        // Aufräumen
        server.SetBlocks([.. anvils.Select(p => (p, BlockIds.Air))]);
        s.Player.Body.Position = new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 0.5);
        s.Player.Body.Pitch = 0;
        s.Player.Body.Yaw = 0;
        await Seconds(0.3);
    }
}
