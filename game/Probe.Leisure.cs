using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Content;
using Selfcraft.Core.Content.Thrown;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;
using Fw = Selfcraft.Core.Content.Fireworks;

namespace Selfcraft.Game;

/// <summary>
/// Paket Leisure: <c>LeisureFountains</c> Springbrunnen an einer echten Pumpe, alle Teile und Frost, <c>LeisureTanks</c> Aquarien und Terrarium, <c>LeisureSnow</c> Kugeln rollen,
/// Schneemänner bauen, schmücken und schmelzen, Eisfiguren, <c>LeisureFireworks</c> alle Bilder und Farben bei Nacht, nah und fern, mit Ankunft des Knalls, <c>LeisureGarden</c>
/// Sonnenuhr, Windspiel und Vogelbad, <c>LeisureItems</c> Symbole, Hand, Boden und das Anschauen bei 1280 × 720.
/// </summary>
public partial class Probe
{
    private static ushort Runs(int id) => LeisureIds.With((ushort)id, FountainState.Running);

    /// <summary>Wie <c>ClutterSet</c>, aber ein Brunnenteil darf inzwischen schon laufen.</summary>
    private async Task LeisureSet(GameSession s, List<(BlockPos At, ushort Id)> put, string what)
    {
        static ushort Plain(ushort id) => LeisureIds.IsFountain(id) || LeisureIds.IsBirdbath(id) ? LeisureIds.ItemOf(id) : id; // ob voll, trocken oder gefroren, entscheidet das Wetter
        s.Server!.SetBlocks([.. put]);
        if (!await RuinsWait(() => put.All(p => Plain(s.Client.World.GetBlock(p.At)) == Plain(p.Id)), 15))
            Fail($"{what}: kam nicht im Spiel an ({string.Join(", ", put.Where(p => Plain(s.Client.World.GetBlock(p.At)) != Plain(p.Id)).Take(4).Select(p => $"{BlockRegistry.Get(p.Id).Key} ist {BlockRegistry.Get(s.Client.World.GetBlock(p.At)).Key}"))})");
        await RuinsSettle(s);
    }

    private async Task LeisureFountains(GameSession s)
    {
        var server = s.Server!;
        var (cx, g, cz) = await ClutterGround(s, 48, 13);
        int y = g + 1;
        BlockPos At(int x, int up = 0, int z = 0) => new(cx + x, y + up, cz + z);
        Vec3d Eye(double x, double up, double z) => new(cx + x, y + up, cz + z);
        ushort Block(BlockPos p) => s.Client.World.GetBlock(p);
        s.Hud.Visible = false;
        server.AirTemperatureForTest = 18;
        Rotors.HeldWind = 1; // die Pumpen sollen nicht auf den Wind warten
        await RuinsStand(s, Eye(0.5, 0.01, 12.5));

        // zwei Windpumpen hinten, Rohre unter dem Boden
        var l = new List<(BlockPos, ushort)>();
        void Put(int x, int up, int z, int id) => l.Add((At(x, up, z), (ushort)id));
        foreach (int px in (int[])[-9, 7])
        {
            for (int dx = -1; dx <= 1; dx++) for (int dz = -1; dz <= 1; dz++) if ((dx, dz) != (0, 0)) Put(px + dx, 0, -11 + dz, BlockIds.Stone);
            Put(px, -1, -11, BlockIds.Stone);
            Put(px + 1, 0, -11, Facings.Make(BlockIds.Pump, 1));
            Put(px + 1, 1, -11, BlockIds.AxleY); Put(px + 1, 2, -11, BlockIds.AxleY); Put(px + 1, 3, -11, PowerNet.Gear(3, 4)); Put(px + 1, 3, -10, BlockIds.AxleZ); Put(px + 1, 3, -9, Rotors.Make(RotorKind.WindSmall, 1, 2));
            Put(px, 0, -11, BlockIds.Water);
            Put(px + 2, 0, -11, BlockIds.WaterPipe); Put(px + 2, -1, -11, BlockIds.WaterPipe);
        }
        for (int x = -6; x <= 0; x++) Put(x, -1, -11, BlockIds.WaterPipe);
        for (int z = -10; z <= 0; z++) Put(0, -1, z, BlockIds.WaterPipe);
        for (int z = -10; z <= 4; z++) Put(9, -1, z, BlockIds.WaterPipe);
        for (int x = -9; x <= 8; x++) if (x is not 0) Put(x, -1, 6, BlockIds.WaterPipe);
        Put(9, -1, 5, BlockIds.WaterPipe); Put(9, -1, 6, BlockIds.WaterPipe);
        // Platz aus geschliffenem Stein
        for (int x = -4; x <= 4; x++) for (int z = -4; z <= 4; z++) if (x != 0 || z > 0) Put(x, -1, z, Math.Abs(x) == 4 || Math.Abs(z) == 4 ? Masonry.Polished(LeisureIds.RockKinds[2]) : Masonry.Polished(LeisureIds.RockKinds[0]));
        // der große Brunnen: 5 × 5, Säule mit zwei Schalen, vier Düsen
        int stone = LeisureIds.Basin, column = LeisureIds.Column, bowl = LeisureIds.Bowl;
        for (int x = -2; x <= 2; x++) for (int z = -2; z <= 2; z++) Put(x, 0, z, (x, z) == (0, 0) ? column : Math.Abs(x) == 1 && Math.Abs(z) == 1 ? LeisureIds.Nozzle + 12 + 4 : stone);
        Put(0, 1, 0, bowl); Put(0, 2, 0, column); Put(0, 3, 0, bowl);
        // drei kleine Becken, drei Wasserbilder, drei Metalle
        for (int k = 0; k < 3; k++)
            for (int x = -1; x <= 1; x++) for (int z = -1; z <= 1; z++) Put(k * 6 - 6 + x, 0, 7 + z, (x, z) == (0, 0) ? LeisureIds.Nozzle + k * 12 + k * 4 : stone + (k + 1) * 4);
        for (int k = 0; k < 3; k++) Put(k * 6 - 6, -1, 7, BlockIds.WaterPipe);
        Put(0, -1, 6, BlockIds.WaterPipe);
        await LeisureSet(s, [.. l.GroupBy(p => p.Item1).Select(p => p.Last())], "Brunnen");
        await Until(() => Block(At(0, 3)) == Runs(bowl) && LeisureIds.StateOf(Block(At(-2, 0, -2))) == FountainState.Running, 25, $"Wasser steigt bis in die obere Schale ({server.WaterAt(At(0, 3))})");
        await Until(() => Enumerable.Range(0, 3).All(k => LeisureIds.StateOf(Block(At(k * 6 - 6, 0, 7))) == FountainState.Running), 15, "alle drei Düsen laufen");
        await Seconds(1.5);
        Note($"Brunnen: {s.Fountains.Count} Stücke mit Wasser, {s.Fountains.Drops} Tropfen, {s.Fountains.Running.Count()} plätschern, Wassernetz {server.WaterAt(At(0))}");
        if (s.Fountains.Drops < 200) Fail("am Brunnen spritzt es kaum");
        await FurnishShot(s, Eye(5.4, 3.4, 6.2), Eye(0.5, 1.5, 0.5), "brunnen_1", 62, 1);
        await FurnishShot(s, Eye(-3.4, 1.9, 3.6), Eye(0.5, 1.6, 0.5), "brunnen_2", 62);
        await FurnishShot(s, Eye(2, 4.9, 2.4), Eye(0.5, 3.3, 0.5), "brunnen_schale", 50);
        await FurnishShot(s, Eye(1.9, 1.35, 4.4), Eye(1.4, 0.7, 1.6), "brunnen_kranz", 52);
        for (int k = 0; k < 3; k++) await FurnishShot(s, Eye(k * 6 - 6 + 2.4, 2, 11), Eye(k * 6 - 5.5, k == 0 ? 1.5 : 0.9, 7.5), $"duese_{k}", 56);
        await FurnishShot(s, Eye(-5.5, 1.1, 9.4), Eye(-5.5, 0.6, 7.5), "duese_nah", 50);
        // ein Klick wechselt das Bild
        await RuinsStand(s, Eye(-5.5, 0.01, 9.6));
        await GardenUse(s, At(-6, 0, 7), ItemStack.Empty, () => LeisureIds.JetOf(Block(At(-6, 0, 7))) == JetShape.Crown, "Düse umgestellt");
        // abends
        s.Client.SendChat("/zeit 20.3");
        await Seconds(1.5);
        await FurnishShot(s, Eye(5.4, 3, 6.2), Eye(0.5, 1.5, 0.5), "brunnen_abends", 62, 1);
        s.Client.SendChat("/zeit 11");
        // Frost
        server.AirTemperatureForTest = -9;
        await Until(() => Block(At(0, 3)) == LeisureIds.With((ushort)bowl, FountainState.Frozen) && LeisureIds.StateOf(Block(At(1, 0, 1))) == FountainState.Frozen, 10, "gefroren");
        await Seconds(1);
        await FurnishShot(s, Eye(5.4, 3.4, 6.2), Eye(0.5, 1.5, 0.5), "brunnen_frost", 62, 1);
        await FurnishShot(s, Eye(2, 2.5, 2.9), Eye(0.5, 1.4, 0.5), "brunnen_frost_nah", 54);
        server.AirTemperatureForTest = 18;
        await LeisureSet(s, [.. l.Where(p => p.Item1.Y >= y).Select(p => (p.Item1, BlockIds.Air)).Distinct()], "abräumen");

        // alle Werkstoffe: Becken, Säule mit Schale, Speier an einer Wand
        var all = new List<(BlockPos, ushort)>();
        for (int k = 0; k < LeisureIds.Stuffs; k++)
        {
            int x = k * 2 - 7;
            all.Add((At(x, 0, 2), (ushort)(stone + k * 4))); all.Add((At(x, 0, 0), (ushort)(column + k * 4))); all.Add((At(x, 1, 0), (ushort)(bowl + k * 4)));
            all.Add((At(x, 1, -3), (ushort)(LeisureIds.Spout + k * 16)));
        }
        for (int x = -8; x <= 8; x++) for (int up = 0; up < 3; up++) all.Add((At(x, up, -4), BlockIds.PinePlanks));
        await LeisureSet(s, all, "Werkstoffe");
        await FurnishShot(s, Eye(-3.4, 2.6, 6.4), Eye(-3.4, 0.8, 0), "werkstoffe_links", 64, 0.8);
        await FurnishShot(s, Eye(4.4, 2.6, 6.4), Eye(4.4, 0.8, 0), "werkstoffe_rechts", 64, 0.8);
        foreach (int k in (int[])[0, 3, 5, 7]) await FurnishShot(s, Eye(k * 2 - 6, 1.7, -1.2), Eye(k * 2 - 6.5, 1.4, -3), $"speier_{k}", 42);
        // ein Speier, der läuft: Wandbrunnen mit Trog, das Rohr in der Wand
        await LeisureSet(s, [.. all.Select(p => (p.Item1, BlockIds.Air))], "abräumen");
        var wall = new List<(BlockPos, ushort)>();
        for (int x = -3; x <= 3; x++) for (int up = 0; up < 3; up++) wall.Add((At(x, up, 5), up == 1 && (x is -2 or 0 or 2) ? BlockIds.WaterPipe : Masonry.Polished(LeisureIds.RockKinds[1])));
        for (int x = -2; x <= 2; x++) wall.Add((At(x, 1, 4), BlockIds.WaterPipe)); // die Leitung läuft hinter der Wand
        for (int x = -2; x <= 2; x++) { wall.Add((At(x, 0, 6), (ushort)(stone + 4))); wall.Add((At(x, 1, 6), x is -2 or 0 or 2 ? (ushort)(LeisureIds.Spout + (x == 0 ? 1 : 6) * 16) : BlockIds.Air)); }
        for (int z = 4; z <= 6; z++) wall.Add((At(0, -1, z), BlockIds.WaterPipe));
        wall.Add((At(0, 0, 4), BlockIds.WaterPipe));
        foreach (int px in (int[])[-9, 7]) wall.AddRange(l.Where(p => p.Item1.Z <= cz - 9 && Math.Abs(p.Item1.X - cx - px) <= 2));
        await LeisureSet(s, [.. wall.GroupBy(p => p.Item1).Select(p => p.Last())], "Wandbrunnen");
        await Until(() => LeisureIds.StateOf(Block(At(0, 1, 6))) == FountainState.Running && LeisureIds.StateOf(Block(At(1, 0, 6))) == FountainState.Running, 20, "die Speier laufen in den Trog");
        await Seconds(1);
        await FurnishShot(s, Eye(2.6, 2.1, 9.6), Eye(0.5, 0.9, 6), "wandbrunnen", 56, 1);
        await FurnishShot(s, Eye(1.7, 1.5, 7.9), Eye(0.5, 1.1, 6.3), "wandbrunnen_nah", 50);
        server.AirTemperatureForTest = null;
        Rotors.HeldWind = SteadyWind;
    }

    private async Task LeisureTanks(GameSession s)
    {
        var server = s.Server!;
        var (cx, g, cz) = await FurnishRoom(s, 48, 7, 4);
        int y = g + 1;
        BlockPos At(int x, int up = 0, int z = 0) => new(cx + x, y + up, cz + z);
        Vec3d Eye(double x, double up, double z) => new(cx + x, y + up, cz + z);
        var parts = new List<(BlockPos, ushort)>();
        // großes Aquarium 5 × 2 × 2, Terrarium 2 × 1, kleines trübes, leere in den drei Rahmen
        for (int x = -6; x <= 6; x++) parts.Add((At(x, 0, 0), BlockIds.Planks));
        for (int x = -6; x <= -2; x++) for (int up = 1; up <= 2; up++) parts.Add((At(x, up), LeisureIds.Tank));
        for (int x = 0; x <= 1; x++) parts.Add((At(x, 1), (ushort)(LeisureIds.Tank + 2)));
        parts.Add((At(3, 1), (ushort)(LeisureIds.Tank + 1)));
        for (int f = 0; f < 3; f++) parts.Add((At(4 + f, 1 + (f == 1 ? 1 : 0)), (ushort)(LeisureIds.Tank + f)));
        parts.Add((At(5, 1), BlockIds.Planks));
        await ClutterSet(s, parts, "Becken");
        ItemStack One(int id) => id == 0 ? ItemStack.Empty : new ItemStack((ushort)id, 1);
        ItemStack[] Slots(int ground, int[] decor, int[] animals) => [One(ground), .. Enumerable.Range(0, 4).Select(i => One(i < decor.Length ? decor[i] : 0)), .. Enumerable.Range(0, 3).Select(i => One(i < animals.Length ? animals[i] : 0))];
        var plants = BlockRegistry.All.Where(d => Waterlife.Is(d.Id) && LeisureRules.IsDecor(d.Id)).Select(d => (int)d.Id).ToList();
        var small = Fishes.All.Where(f => f.Length * LeisureRules.FishRoom <= 5).OrderBy(f => f.Length).ToList();
        Note($"Zierat vom Grund: {plants.Count} Arten ({string.Join(", ", plants.Select(p => BlockRegistry.Get((ushort)p).Name).Distinct().Take(20))}); Fische bis 5 Blöcke Becken: {small.Count} von {Fishes.All.Length}");
        int P(int i) => plants[i * 7 % plants.Count];
        int Fish(int i) => small[i * 5 % small.Count].Item;
        double fed = 1e9;
        for (int x = 0; x < 5; x++)
        {
            server.SetLeisureForTest(At(x - 6, 1), Slots(x < 3 ? BlockIds.Gravel : BlockIds.Sand, x == 1 ? [LeisureIds.TankTower, P(1), P(2)] : x == 3 ? [LeisureIds.TankChest, P(3), P(4), LeisureIds.TankJar] : x == 2 ? [P(5), LeisureIds.TankRoot, P(6)] : [P(x + 7), P(x + 8), P(x + 9)],
                x == 4 ? [LeisureIds.LiveCrab, Fish(1)] : [Fish(x * 2 + 2), Fish(x * 2 + 3)]), LeisureRules.TankFull, 0, fed);
            server.SetLeisureForTest(At(x - 6, 2), Slots(0, [], x % 2 == 0 ? [Fish(x + 11)] : []), LeisureRules.TankFull * 9 / 10, 0, fed);
        }
        int flower = BlockIds.Flower0;
        server.SetLeisureForTest(At(0, 1), Slots(Soil.Grass(1), [BlockIds.Fern, flower, LeisureIds.TankRoot, flower + 2], [ItemIds.Butterfly0 + 1, ItemIds.Butterfly0 + 4]), 0, 0, fed);
        server.SetLeisureForTest(At(1, 1), Slots(Soil.Dirt(1), [flower + 1, BlockIds.BigLeaf, flower + 3], [LeisureIds.LiveFrog, ItemIds.Butterfly0 + 7]), 0, 0, fed);
        server.SetLeisureForTest(At(3, 1), Slots(BlockIds.Gravel, [P(2), LeisureIds.TankJar], [Fish(0), LeisureIds.LiveCrayfish]), LeisureRules.TankFull * 8 / 10, 0.9, 0);
        server.SetLeisureForTest(At(4, 1), Slots(BlockIds.Sand, [P(1)], []), LeisureRules.TankFull / 2, 0.45, 0);
        await Until(() => s.Tanks.AnimalsAt(At(-6, 1)).Count == 2 && s.Tanks.AnimalsAt(At(1, 1)).Count == 2 && s.Tanks.AnimalsAt(At(3, 1)).Count == 2, 8, "Tiere sind im Bild");
        await Seconds(1);
        await FurnishShot(s, Eye(-3.5, 2.3, 4.6), Eye(-3.5, 1.9, 0.5), "aquarium_1", 62, 0.8);
        var before = s.Tanks.AnimalsAt(At(-6, 1)).ToArray();
        await FurnishShot(s, Eye(-5, 2.1, 2.3), Eye(-4.9, 1.75, 0.5), "aquarium_nah_1", 56, 0.8);
        await FurnishShot(s, Eye(-2, 2, 2.3), Eye(-2.2, 1.7, 0.5), "aquarium_nah_2", 56, 0.8);
        await FurnishShot(s, Eye(-3.4, 3.9, 2), Eye(-3.5, 2.6, 0.5), "aquarium_oben", 60);
        var after = s.Tanks.AnimalsAt(At(-6, 1));
        float moved = before.Zip(after, (a, b) => (a.At - b.At).Length()).Max();
        Note($"Fische: in der Zwischenzeit bis zu {moved:0.00} Blöcke weiter");
        if (moved < 0.05) Fail("die Fische stehen still");
        foreach (int x in Enumerable.Range(-6, 5))
            foreach (var (item, at) in s.Tanks.AnimalsAt(At(x, 1)))
                if (at.X + x < -5.99 || at.X + x > -1.01 || at.Z is < 0.05f or > 0.95f || at.Y is < 0 or > 1.95f) Fail($"{ItemRegistry.Get(item).Name} ragt aus dem Becken ({at})");
        await FurnishShot(s, Eye(1, 2.1, 2.5), Eye(1, 1.5, 0.5), "terrarium", 54, 0.8);
        await FurnishShot(s, Eye(1.4, 1.9, 1.6), Eye(1.4, 1.3, 0.5), "terrarium_nah", 54, 1.2);
        await FurnishShot(s, Eye(3.6, 1.9, 2.1), Eye(3.5, 1.5, 0.5), "trueb", 54);
        await FurnishShot(s, Eye(5.5, 2.6, 3.4), Eye(5.4, 1.9, 0.5), "rahmen", 58);
        // mit echten Klicks: einsetzen, füttern, herausfangen
        await RuinsStand(s, Eye(4.5, 0.01, 2.5));
        var (tank, minnow) = (At(4, 1), small[0].Item);
        await GardenUse(s, tank, new ItemStack(minnow, 1), () => s.Tanks.AnimalsAt(tank).Any(a => a.Item == minnow), "Fisch eingesetzt");
        await GardenUse(s, tank, new ItemStack(ItemIds.Worm, 1), () => LeisureRules.View(s.Client.Displays.GetValueOrDefault(tank)).Fed, "gefüttert");
        await GardenUse(s, tank, new ItemStack(ItemIds.ButterflyNet, 1), () => s.Tanks.AnimalsAt(tank).Count == 0, "herausgefangen");
        // nachts bei einer Lampe davor
        s.Client.SendChat("/zeit 22");
        await ClutterSet(s, [(At(-4, 0, 3), BlockIds.Torch)], "Fackel");
        await Seconds(1);
        await FurnishShot(s, Eye(-3.5, 2.3, 4.6), Eye(-3.5, 1.9, 0.5), "aquarium_nachts", 62, 0.8);
        s.Client.SendChat("/zeit 11");
    }

    private async Task LeisureSnow(GameSession s)
    {
        var server = s.Server!;
        var (cx, g, cz) = await ClutterGround(s, 48, 13);
        int y = g + 1;
        BlockPos At(int x, int up = 0, int z = 0) => new(cx + x, y + up, cz + z);
        Vec3d Eye(double x, double up, double z) => new(cx + x, y + up, cz + z);
        ushort Block(BlockPos p) => s.Client.World.GetBlock(p);
        s.Hud.Visible = false;
        server.AirTemperatureForTest = -6;
        await ClutterSet(s, [.. from x in Enumerable.Range(-10, 21) from z in Enumerable.Range(-8, 20) select (At(x, 0, z), SnowLayers.From)], "Schnee");

        // rollen mit echten Klicks: der Spieler geht hinterher
        await RuinsStand(s, Eye(-7.5, 0.1, 6.5));
        await GardenUse(s, At(-6, 0, 6), new ItemStack(ThrownItems.Snowball, 4), () => Block(At(-6, 0, 6)) == LeisureIds.Ball, "Kugel angefangen", sneak: true);
        bool rolled = false;
        for (int x = -6; x < -1; x++)
        {
            int to = x + 1;
            await RuinsStand(s, Eye(x - 1, 0.1, 6.5));
            await GardenUse(s, At(x, 0, 6), ItemStack.Empty, () => LeisureIds.IsBall(Block(At(to, 0, 6))), "gerollt");
            await Until(() => s.SnowFigures.IsRolling(At(to, 0, 6)), 1, "die Kugel rollt im Bild");
            rolled = true;
            if (x == -3) await FurnishShot(s, Eye(0.5, 1.4, 9), Eye(to, 0.5, 6.5), "kugel_rollt", 54, 0.05);
        }
        if (!rolled || Block(At(-1, 0, 6)) != LeisureIds.Ball + 5) Fail($"die Kugel ist nicht gewachsen ({Block(At(-1, 0, 6))})");
        await FurnishShot(s, Eye(-3.5, 2, 10), Eye(-3, 0.3, 6.5), "kugel_spur", 58);
        await RuinsStand(s, Eye(-0.5, 0.1, 8.5));
        LookFrom(s, Eye(-0.5, 0.1, 8.5), Eye(-0.5, 0.5, 6.5));
        await Seconds(0.3);
        await GardenUse(s, At(-1, 0, 6), new ItemStack((ushort)(LeisureIds.Ball + 3), 1), () => LeisureIds.IsSnowman(Block(At(-1, 0, 6))), "zweite Kugel");
        await GardenUse(s, At(-1, 1, 6), new ItemStack((ushort)(LeisureIds.Ball + 1), 1), () => Snowmen.View(s.Client.Displays.GetValueOrDefault(At(-1, 0, 6))) is { Head: 1 }, "Kopf");
        ushort hat = ItemRegistry.All.First(d => Snowmen.IsHat(d.Id) && Wardrobe.Info(d.Id) is not null).Id, scarf = ItemRegistry.All.First(d => Snowmen.IsScarf(d.Id)).Id, nose = ItemRegistry.All.First(d => Snowmen.SlotFor(d.Id) == Snowmen.Nose).Id;
        ushort tool = ItemRegistry.All.First(d => Snowmen.IsHeld(d.Id) && ItemRegistry.Tool(d.Id)!.Kind == ToolKind.Shovel).Id;
        foreach (ushort thing in (ushort[])[hat, scarf, nose, ItemIds.Charcoal, ItemIds.Charcoal, ItemIds.Charcoal, ItemIds.Stick, ItemIds.Stick, tool])
            await GardenUse(s, At(-1, 0, 6), new ItemStack(thing, 1), () => s.Client.Inventory[0].IsEmpty, $"{ItemRegistry.Get(thing).Name} sitzt");
        await Seconds(0.6);
        await FurnishShot(s, Eye(-0.5, 1.6, 9.6), Eye(-0.5, 1, 6.5), "schneemann_1", 50, 0.6);
        await FurnishShot(s, Eye(0.9, 1.9, 8), Eye(-0.5, 1.5, 6.5), "schneemann_kopf", 46);
        await FurnishShot(s, Eye(-2.6, 1.5, 4.6), Eye(-0.5, 1, 6.5), "schneemann_hinten", 54);

        // eine Reihe: verschiedene Größen, Hüte, Schmelze
        var hats = ItemRegistry.All.Where(d => Snowmen.IsHat(d.Id)).Select(d => d.Id).ToList();
        var scarves = ItemRegistry.All.Where(d => Snowmen.IsScarf(d.Id)).Select(d => d.Id).ToList();
        var men = new List<(BlockPos, ushort)>();
        for (int k = 0; k < 7; k++) { men.Add((At(k * 2 - 6, 0, 0), LeisureIds.Snowman)); men.Add((At(k * 2 - 6, 1, 0), LeisureIds.SnowmanTop)); }
        for (int k = 0; k < 6; k++) men.Add((At(k * 2 - 5, 0, 3), (ushort)(LeisureIds.Ball + k)));
        await ClutterSet(s, men, "Reihe");
        for (int k = 0; k < 7; k++)
        {
            var (low, mid, head) = k switch { 0 => (3, 2, 0), 1 => (5, 4, 3), _ => (5, 3, 1) };
            double melt = k switch { 2 => 0.15, 3 => 0.35, 4 => 0.55, 5 => 0.75, 6 => 0.92, _ => 0 };
            server.SetLeisureForTest(At(k * 2 - 6, 0, 0), [new(hats[k * 11 % hats.Count], 1), new(scarves[k % scarves.Count], 1), new(nose, 1), new(ItemIds.Charcoal, 3), new(ItemIds.Stick, 2), k is 1 or 3 ? new(tool, 1) : ItemStack.Empty], Snowmen.Pack(low, mid, head), melt, 0);
        }
        await Seconds(1.5);
        for (int k = 0; k < 4; k++) await FurnishShot(s, Eye(k * 2 - 5.2, 1.8, 2.4), Eye(k * 2 - 5.5, k == 1 ? 1.5 : 1.35, 0.5), $"hut_{k}", 46);
        await FurnishShot(s, Eye(-2.4, 1.9, 5.4), Eye(-2.9, 0.7, 0), "schneemaenner_links", 60);
        await FurnishShot(s, Eye(4, 1.9, 5.4), Eye(3.9, 0.7, 0), "schneemaenner_rechts", 60);
        await FurnishShot(s, Eye(2.5, 1.3, 2.3), Eye(2.5, 0.8, 0.5), "schmelze_nah", 52);
        if (s.SnowFigures.Drops == 0) Fail("vom tauenden Schneemann tropft nichts");
        // ganz geschmolzen: übrig bleibt, was er trug
        server.AirTemperatureForTest = 20;
        server.SetLeisureForTest(At(6, 0, 0), progress: 0.9999, timer: 0.001);
        await Until(() => Block(At(6, 0, 0)) == BlockIds.Air, 15, "geschmolzen");
        await Seconds(1);
        await FurnishShot(s, Eye(6.5, 1.5, 2.6), Eye(6.5, 0.2, 0.5), "geschmolzen", 50);
        server.AirTemperatureForTest = -6;
        await ClutterSet(s, [.. men.Select(p => (p.Item1, BlockIds.Air))], "abräumen");

        // Eisfiguren: vier Formen in drei Stufen
        await ClutterSet(s, [.. from k in Enumerable.Range(0, 4) from st in Enumerable.Range(0, 3) select (At(k * 2 - 3, 0, st * 2 - 1), (ushort)(LeisureIds.Ice + k * 12 + (2 - st) * 4))], "Eis");
        await FurnishShot(s, Eye(0.5, 2.6, 7), Eye(0.5, 0.3, 1.5), "eisfiguren", 58);
        for (int k = 0; k < 4; k++) await FurnishShot(s, Eye(k * 2 - 2.5 + 1.5, 0.95, 4.5), Eye(k * 2 - 2.5, 0.42, 3.5), $"eisfigur_{k}", 46);
        server.AirTemperatureForTest = null;
    }

    private async Task LeisureFireworks(GameSession s)
    {
        var server = s.Server!;
        var (cx, g, cz) = await ClutterGround(s, 48, 13);
        int y = g + 1;
        BlockPos At(int x, int up = 0, int z = 0) => new(cx + x, y + up, cz + z);
        Vec3d Eye(double x, double up, double z) => new(cx + x, y + up, cz + z);
        ushort Block(BlockPos p) => s.Client.World.GetBlock(p);
        s.Hud.Visible = false;
        await ClutterSet(s, [.. from x in Enumerable.Range(-10, 21) from z in Enumerable.Range(-8, 20) select (At(x, -1, z), BlockIds.Stone)], "Platz");

        // bei Tag: alles steht da, mit Schnur verbunden
        var stand = new List<(BlockPos, ushort)>();
        for (int x = -8; x <= 8; x++) stand.Add((At(x, 0, 0), x % 2 == 0 ? x switch
        {
            -8 => LeisureIds.Rocket, -6 => LeisureIds.RocketOf(BurstShape.Ring, 2), -4 => LeisureIds.RocketOf(BurstShape.Crackle, 4), -2 => (ushort)(LeisureIds.Fount + 3), 0 => LeisureIds.Battery, 2 => (ushort)(LeisureIds.Candle + 1), 4 => LeisureIds.Banger,
            6 => (ushort)(LeisureIds.Fount + 5), _ => LeisureIds.RocketOf(BurstShape.Double, 6),
        } : LeisureIds.Cord));
        for (int z = 1; z <= 4; z++) stand.Add((At(-7, 0, z), LeisureIds.Cord));
        for (int x = -6; x <= -3; x++) stand.Add((At(x, 0, 4), LeisureIds.Cord));
        for (int up = 0; up < 3; up++) stand.Add((At(3, up, -4), BlockIds.PinePlanks));
        stand.Add((At(3, 1, -3), LeisureIds.Wheel));
        await ClutterSet(s, stand, "Feuerwerk");
        await FurnishShot(s, Eye(-4, 1.9, 4.6), Eye(-4, 0.4, 0), "stand_links", 60);
        await FurnishShot(s, Eye(4.6, 1.9, 4), Eye(4.4, 0.5, 0), "stand_rechts", 60);
        await FurnishShot(s, Eye(-6.2, 1, 1.5), Eye(-7, 0.5, 0.3), "raketen_nah", 46);
        await FurnishShot(s, Eye(1.9, 1.1, 1.8), Eye(1.4, 0.35, 0.4), "batterie_nah", 46);
        await FurnishShot(s, Eye(4.3, 1.8, -1.2), Eye(3.5, 1.5, -2.6), "feuerrad_nah", 46);
        await ClutterSet(s, [.. stand.Select(p => (p.Item1, BlockIds.Air))], "abräumen");
        s.Client.SendChat("/zeit 23");
        await Seconds(2);

        // eine feste Kamera; Fotos zu bestimmten Zeiten nach dem Ereignis
        var camera = new Camera3D { Fov = 62, Near = 0.05f, Far = 900 };
        AddChild(camera);
        var old = GetViewport().GetCamera3D();
        camera.Current = true;
        void Aim(Vec3d from, Vec3d to, float fov = 62)
        {
            camera.Fov = fov;
            camera.LookAtFromPosition(s.Renderer.ToLocal(from), s.Renderer.ToLocal(to), Vector3.Up);
        }
        async Task Launch(ushort id, int x, int z)
        {
            await ClutterSet(s, [(At(x, 0, z), id)], "Rakete");
            server.LightFireworkForTest(At(x, 0, z), 0.3);
        }
        for (int k = 0; k < LeisureIds.BurstShapes; k++)
        {
            Aim(Eye(0.5, 1.6, 12), Eye(0.5, 37, -1), 68);
            int banged = s.Fireworks.Banged;
            await Launch(LeisureIds.RocketOf((BurstShape)k, k * 3 % 8), 0, 0);
            if (k == 0)
            {
                await Until(() => s.Fireworks.Flying > 0, 5, "die Rakete steigt");
                Aim(Eye(0.5, 1.6, 13), Eye(0.5, 7, 0), 70);
                await Seconds(0.35);
                Shot("rakete_steigt");
                Aim(Eye(0.5, 1.6, 12), Eye(0.5, 37, -1), 68);
            }
            await Until(() => s.Fireworks.Banged > banged, 8, "sie platzt");
            await Seconds(k == 5 ? 0.5 : 0.75);
            Shot($"stern_{k}_{(BurstShape)k}_a");
            await Seconds(k is 2 or 3 ? 1.1 : 0.7);
            Shot($"stern_{k}_{(BurstShape)k}_b");
            if (k == 0) Note($"Kugelstern: {s.Fireworks.Sparks} Funken");
            await Until(() => s.Fireworks.Bursting == 0, 8, "verglüht");
        }
        // alle acht Farben auf einmal
        Aim(Eye(0.5, 1.6, 12.5), Eye(0.5, 36, -3), 84);
        int all = s.Fireworks.Banged;
        await ClutterSet(s, [.. Enumerable.Range(0, 8).Select(c => (At(c * 2 - 7 + (c < 4 ? -2 : 2), 0, 0), LeisureIds.RocketOf(BurstShape.Ball, c)))], "acht Farben");
        for (int c = 0; c < 8; c++) server.LightFireworkForTest(At(c * 2 - 7 + (c < 4 ? -2 : 2), 0, 0), 0.3);
        await Until(() => s.Fireworks.Banged >= all + 8, 8, "alle acht");
        await Seconds(0.5);
        Shot("acht_farben");
        await Seconds(3);
        // am Boden
        foreach (var (id, name, wait) in ((ushort, string, double)[])[((ushort)(LeisureIds.Fount + 1), "fontaene", 3), ((ushort)(LeisureIds.Candle + 4), "roemisches_licht", 3.4), (LeisureIds.Battery, "batterie", 4.2)])
        {
            Aim(name == "fontaene" ? Eye(0.5, 1.7, 7.5) : Eye(0.5, 1.7, 11.5), name == "fontaene" ? Eye(0.5, 2.3, 0.5) : Eye(0.5, name == "batterie" ? 13 : 5, 0.5), name == "batterie" ? 78 : 66);
            await Launch(id, 0, 0);
            await Until(() => s.Fireworks.Burning > 0, 5, $"{name} brennt");
            await Seconds(wait);
            Shot(name);
            await Seconds(0.8);
            Shot(name + "_2");
            await ClutterSet(s, [(At(0), BlockIds.Air)], "weg");
            await Seconds(1.5);
        }
        await ClutterSet(s, [(At(0, 0, -1), BlockIds.PinePlanks), (At(0, 1, -1), BlockIds.PinePlanks), (At(0, 2, -1), BlockIds.PinePlanks), (At(0, 1, 0), LeisureIds.Wheel)], "Rad");
        Aim(Eye(1.4, 1.9, 5), Eye(0.5, 1.5, 0.5), 58);
        server.LightFireworkForTest(At(0, 1, 0), 0.3);
        await Until(() => s.Fireworks.Burning > 0, 5, "das Rad dreht sich");
        await Seconds(2.5);
        Shot("feuerrad");
        await ClutterSet(s, [(At(0, 1, 0), BlockIds.Air)], "weg");
        // Schnur: läuft Feld für Feld und zündet eine Reihe
        var row = new List<(BlockPos, ushort)>();
        for (int x = -8; x <= 8; x++) row.Add((At(x, 0, 3), x % 4 == 0 ? (ushort)(LeisureIds.Fount + (x + 8) / 4) : LeisureIds.Cord));
        // die Schnur führt an den Fontänen vorbei
        for (int x = -8; x <= 8; x++) row.Add((At(x, 0, 4), LeisureIds.Cord));
        await ClutterSet(s, row, "Reihe");
        Aim(Eye(0.5, 2.6, 15), Eye(0.5, 1.5, 3), 66);
        server.LightFireworkForTest(At(-8, 0, 4));
        await Seconds(1.6);
        Shot("zuendschnur");
        Aim(Eye(-4.2, 1, 6.2), Eye(-4.5, 0.1, 4.5), 52);
        await Seconds(0.1);
        Shot("zuendschnur_nah");
        Aim(Eye(0.5, 2.6, 15), Eye(0.5, 1.5, 3), 66);
        await Until(() => s.Fireworks.Burning >= 5, 20, "alle fünf Fontänen brennen");
        await Seconds(1);
        Shot("fontaenen_reihe");
        await Until(() => server.BurningFireworksForTest == 0, 30, "abgebrannt");
        if (!await RuinsWait(() => row.All(p => Block(p.Item1) == BlockIds.Air), 5)) Fail($"von der Reihe steht noch etwas: {string.Join(", ", row.Where(p => Block(p.Item1) != BlockIds.Air).Select(p => $"{BlockRegistry.Get(Block(p.Item1)).Key} bei {p.Item1.X - cx}|{p.Item1.Z - cz}"))}");

        // von weitem: der Knall kommt später als das Licht
        var far = Eye(0.5, 0, 150);
        int ground = Math.Max(server.Generator.SurfaceHeight(cx, cz + 150), WorldConstants.SeaLevel);
        await ClutterSet(s, [(At(0), LeisureIds.RocketOf(BurstShape.Ball, 0)), (At(3), LeisureIds.RocketOf(BurstShape.Palm, 5))], "für die Ferne");
        await RuinsStand(s, new Vec3d(far.X, ground + 1.01, far.Z));
        Aim(new Vec3d(far.X, ground + 6, far.Z), Eye(0.5, 30, 0), 50);
        int seen = s.Fireworks.Banged;
        double? delay = null;
        server.LightFireworkForTest(At(0), 0.3);
        server.LightFireworkForTest(At(3), 0.8);
        await Until(() => s.Fireworks.Banged > seen, 10, "aus 150 Blöcken zu sehen");
        delay = s.Fireworks.NextBang;
        await Seconds(0.8);
        Shot("aus_der_ferne");
        Note($"150 Blöcke entfernt: der Knall kommt {delay:0.00} s nach dem Licht (Schall {150 / Fw.SoundSpeed:0.00} s)");
        if (delay is not (> 0.3 and < 0.65)) Fail("der Knall kommt nicht verzögert an");
        if (old is not null) old.Current = true;
        camera.QueueFree();
        s.Client.SendChat("/zeit 11");
    }

    private async Task LeisureGarden(GameSession s)
    {
        var server = s.Server!;
        var (cx, g, cz) = await ClutterGround(s, 48, 13);
        int y = g + 1;
        BlockPos At(int x, int up = 0, int z = 0) => new(cx + x, y + up, cz + z);
        Vec3d Eye(double x, double up, double z) => new(cx + x, y + up, cz + z);
        s.Hud.Visible = false;
        server.AirTemperatureForTest = 18;
        var l = new List<(BlockPos, ushort)>();
        for (int k = 0; k < LeisureIds.StoneStuffs; k++) { l.Add((At(k * 2 - 4, 0, 0), (ushort)(LeisureIds.Sundial + k))); l.Add((At(k * 2 - 4, 0, 3), (ushort)(LeisureIds.Birdbath + k * 3 + (k == 4 ? 2 : k == 3 ? 0 : 1)))); }
        for (int x = -3; x <= 3; x++) l.Add((At(x, 3, -4), BlockIds.PinePlanks));
        for (int up = 0; up < 3; up++) { l.Add((At(-3, up, -4), BlockIds.PinePlanks)); l.Add((At(3, up, -4), BlockIds.PinePlanks)); }
        for (int k = 0; k < 3; k++) l.Add((At(k * 2 - 2, 2, -4), (ushort)(LeisureIds.Chime + k)));
        await LeisureSet(s, l, "Garten");
        await RuinsStand(s, Eye(0.5, 0.01, 12.5));
        await FurnishShot(s, Eye(0.5, 2.9, 7.6), Eye(0.5, 0.7, 1.5), "garten", 62);
        foreach (int hour in (int[])[7, 10, 12, 16])
        {
            s.Client.SendChat($"/zeit {hour}");
            await Seconds(1.2);
            await FurnishShot(s, Eye(-3.5, 2, 1.5), Eye(-3.5, 0.68, 0.5), $"sonnenuhr_{hour}", 46);
        }
        s.Client.SendChat("/zeit 11");
        for (int k = 0; k < 3; k++) await FurnishShot(s, Eye(k * 2 - 1, 2.3, -2), Eye(k * 2 - 1.5, 2.45, -3.5), $"windspiel_{k}", 40);
        await Until(() => s.Trinkets.RungTimes > 0, 40, $"der Wind ({s.Client.Wind.Strength:0.00}) bringt ein Windspiel zum Klingen");
        // der Vogel kommt, badet und fliegt auf, wenn der Spieler kommt
        var bath = At(-4, 0, 3);
        for (int k = 0; k < 3; k++) s.Trinkets.CallBird(At(k * 2 - 4, 0, 3));
        await Until(() => s.Trinkets.IsBathing(bath), 15, "ein Vogel sitzt am Bad");
        await Seconds(0.8);
        await FurnishShot(s, Eye(-2.9, 1.5, 4.9), Eye(-3.5, 0.9, 3.5), "vogel_sitzt", 32, 0.2);
        await Seconds(3.2);
        await FurnishShot(s, Eye(-2.9, 1.5, 4.9), Eye(-3.5, 0.9, 3.5), "vogel_badet", 32, 0.3);
        await FurnishShot(s, Eye(-1, 1.5, 4.9), Eye(-1.5, 0.9, 3.5), "vogel_2", 32, 0.3);
        await RuinsStand(s, Eye(-3.5, 0.01, 5.5));
        await Until(() => !s.Trinkets.IsBathing(bath), 3, "er fliegt auf, wenn man kommt");
        // ablesen und anstoßen mit echten Klicks
        await RuinsStand(s, Eye(0.5, 0.01, 1.8));
        s.Hud.Visible = true;
        await GardenUse(s, At(0, 0, 0), ItemStack.Empty, () => true, "abgelesen");
        LookFrom(s, Eye(0.5, 0.01, 1.8), Eye(0.5, 0.8, 0.5));
        await Seconds(0.8);
        Shot("ablesen");
        server.AirTemperatureForTest = null;
    }

    private async Task LeisureItems(GameSession s)
    {
        var server = s.Server!;
        var (cx, g, cz) = await ClutterGround(s, 48, 8);
        var size = s.GetWindow().Size;
        s.Hud.Visible = true;
        var items = ItemCatalog.Listed.Select(d => d.Id).Where(i => LeisureIds.Is(i) || LeisureIds.IsItem(i)).ToList();
        for (int page = 0; page * 22 < items.Count; page++)
        {
            server.ClearInventoryForTest("Probe");
            var part = items.Skip(page * 22).Take(22).ToList();
            for (int i = 0; i < part.Count; i++) server.SetSlotForTest("Probe", i < 10 ? i : i + 4, new ItemStack(part[i], 1)); // 10 bis 13 sind die Taschenplätze
            await Until(() => s.Client.Inventory[part.Count + (part.Count > 10 ? 3 : -1)].Id == part[^1], 5, $"{ItemRegistry.Get(part[^1]).Key} im Rucksack");
            await Seconds(0.3);
            s.SetInventoryOpen(true);
            await Seconds(1.2);
            Shot($"symbole_{page}");
            s.SetInventoryOpen(false);
            await Seconds(0.3);
        }
        ushort[] hands = [LeisureIds.Basin, LeisureIds.Column + 4, LeisureIds.Bowl + 8, LeisureIds.Spout + 5 * 16, LeisureIds.Nozzle, LeisureIds.Tank, LeisureIds.Ball, LeisureIds.Ball + 4, LeisureIds.Ice, LeisureIds.Ice + 12, LeisureIds.Rocket, LeisureIds.Fount + 2, LeisureIds.Candle + 1,
            LeisureIds.Wheel, LeisureIds.Banger, LeisureIds.Battery, LeisureIds.Cord, LeisureIds.Sundial, LeisureIds.Chime, LeisureIds.Birdbath, LeisureIds.Star, LeisureIds.Paper, LeisureIds.Tube, LeisureIds.LiveFrog, LeisureIds.LiveCrayfish, LeisureIds.LiveCrab,
            LeisureIds.TankChest, LeisureIds.TankTower, LeisureIds.TankRoot, LeisureIds.TankJar];
        foreach (ushort id in hands)
        {
            server.ClearInventoryForTest("Probe");
            server.SetSlotForTest("Probe", 0, new ItemStack(id, 1));
            await Until(() => s.Client.Inventory[0].Id == id, 3, "im Fach");
            s.Client.SelectSlot(0);
            await Seconds(0.6);
            Shot($"hand_{ItemRegistry.Get(id).Key}");
        }
        server.ClearInventoryForTest("Probe");
        for (int i = 0; i < hands.Length; i++) server.DropItemForTest(new Vec3d(cx - 3.4 + i % 8, g + 1.4, cz + i / 8 * 1.1), new ItemStack(hands[i], 1));
        await Seconds(1.5);
        await FurnishShot(s, new Vec3d(cx + 0.3, g + 3.4, cz + 5), new Vec3d(cx + 0.3, g + 1, cz + 1.4), "am_boden", 58);

        // Anschauen bei 1280 × 720: Name, Zustand, Tasten, dazu eine Lexikonseite
        var at = new BlockPos(cx, g + 1, cz + 6);
        await ClutterSet(s, [(at, LeisureIds.Tank), (at.Offset(2, 0, 0), LeisureIds.Snowman), (at.Offset(2, 1, 0), LeisureIds.SnowmanTop)], "zum Anschauen");
        server.SetLeisureForTest(at, [new(BlockIds.Sand, 1), new(LeisureIds.TankTower, 1), ItemStack.Empty, ItemStack.Empty, ItemStack.Empty, new(Fishes.All.OrderBy(f => f.Length).First().Item, 1), ItemStack.Empty, ItemStack.Empty], LeisureRules.TankFull, 0.6, 0);
        server.SetLeisureForTest(at.Offset(2, 0, 0), setting: Snowmen.Pack(5, 3, 1), progress: 0.4);
        s.GetWindow().Size = new Vector2I(1280, 720);
        var feet = new Vec3d(cx + 1.5, g + 1.01, cz + 8.6);
        await RuinsStand(s, feet);
        server.SetSlotForTest("Probe", 0, new ItemStack(ItemIds.Worm, 3));
        await Seconds(0.5);
        LookFrom(s, feet, new Vec3d(cx + 0.5, g + 1.6, cz + 6.9));
        await Seconds(1);
        Shot("ansehen_becken_1280");
        LookFrom(s, feet, new Vec3d(cx + 2.5, g + 1.8, cz + 6.7));
        await Seconds(1);
        Shot("ansehen_schneemann_1280");
        s.GetWindow().Size = size;
    }
}
