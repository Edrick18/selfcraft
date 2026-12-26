using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Selfcraft.Core.Client;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Figures;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Players;
using Selfcraft.Core.World;
using Selfcraft.Game.Player;

namespace Selfcraft.Game;

/// <summary>
/// Bilder der Rassen einer Tierart: jede mit Weibchen, Männchen und Jungem nah, von der Seite, auf fünf Blöcke, der Kopf, alle Haltungen und zuletzt
/// alle nebeneinander mit einem Menschen als Maßstab. Die Tiere stehen nur im Bild, der Server kennt sie nicht.
/// </summary>
public partial class Probe
{
    private async Task WolfLooks(GameSession s) => await BreedLooks(s, "wolf", EntityKind.Wolf, hunts: true,
        [("grau", 0, 0.62), ("polar", Breeds.White, 0.62), ("steppe", Breeds.Steppe, 0.62)], ground: [BlockIds.Firn, BlockIds.Sand]);

    private async Task DeerLooks(GameSession s) => await BreedLooks(s, "hirsch", EntityKind.Deer, hunts: false,
        [("reh", 0, 0.75), ("rothirsch", Breeds.RedDeer, 1.15), ("elch", Breeds.Moose, 1.6), ("rentier", Breeds.Reindeer, 0.95)], ground: [BlockIds.Firn]);

    private async Task PigLooks(GameSession s) => await BreedLooks(s, "schwein", EntityKind.Pig, hunts: false, [("wild", 0, 0.6), ("warze", Breeds.Warthog, 0.6)], ground: [BlockIds.Sand]);

    private async Task SheepLooks(GameSession s) => await BreedLooks(s, "schaf", EntityKind.Sheep, hunts: false, [("mufflon", 0, 0.85), ("dickhorn", Breeds.Bighorn, 0.92)], ground: [BlockIds.Stone]);

    private async Task GoatLooks(GameSession s) => await BreedLooks(s, "ziege", EntityKind.Goat, hunts: false,
        [("ziege", 0, 0.65), ("alpen", Breeds.AlpineIbex, 0.7), ("nubien", Breeds.NubianIbex, 0.62), ("schraube", Breeds.Markhor, 0.78), ("schnee", Breeds.SnowGoat, 0.72)], ground: [BlockIds.Stone]);

    private async Task CattleLooks(GameSession s) => await BreedLooks(s, "rind", EntityKind.Cattle, hunts: false,
        [("auerochse", 0, 1.25), ("wisent", Breeds.Wisent, 1.3), ("bison", Breeds.Bison, 1.35)], ground: []);

    /// <summary>Hasen haben kein Männchen im Bild: Die zweite Figur trägt das Winterkleid, das nur der Schneehase hat.</summary>
    private async Task HareLooks(GameSession s) => await BreedLooks(s, "hase", EntityKind.Hare, hunts: false, [("feld", 0, 0.32), ("schnee", Breeds.SnowHare, 0.33), ("kanin", Breeds.Rabbit, 0.27)], ground: [BlockIds.Firn]);

    /// <summary>
    /// <c>Tall</c>: Blickhöhe auf ein erwachsenes Tier in Blöcken, danach richten sich Abstand und Lücken; auf <paramref name="ground"/> stehen am Ende noch
    /// einmal alle. <paramref name="hunts"/>: Raubtiere pirschen und ruhen, die anderen grasen nur.
    /// </summary>
    private async Task BreedLooks(GameSession s, string species, EntityKind kind, bool hunts, (string Name, byte Id, double Tall)[] breeds, ushort[] ground)
    {
        var (stand, floor) = await BeastMeadow(s);
        var shown = new List<int>();
        const double Right = 0, Left = Math.PI, Camera = -Math.PI / 2;
        void Add(EntityKind what, byte breed, double away, double side, double yaw, Mood mood, ushort item, int count)
        {
            var e = new ClientEntity(-60000 - ++_beastDummy, what, new Vec3d(stand.X - away, floor, stand.Z + side), (float)yaw, item, count, BeastLook.Pack(breed, mood));
            s.Client.Entities[e.Id] = e;
            s.Entities.Add(e);
            shown.Add(e.Id);
        }
        void Put(byte variant, byte breed, double away, double side, double yaw, Mood mood = Mood.Calm) => Add(kind, breed, away, side, yaw, mood, variant, 60);
        async Task Take(string name, double height, double away, double wait = 0.7)
        {
            Face(s, new Vec3d(stand.X - away, floor + height, stand.Z));
            await Seconds(wait);
            Shot($"{species}_{name}");
            foreach (int id in shown)
            {
                s.Client.Entities.Remove(id);
                s.Entities.Forget(id);
            }
            shown.Clear();
        }

        s.Player.Body.Position = stand;
        foreach (var (name, id, tall) in breeds)
        {
            double near = 1.3 + tall * 3;
            Put(Livestock.Female, id, near, -tall * 2.3, Camera - 0.75);
            Put(Livestock.Male, id, near, 0.1, Camera + 0.75);
            Put(Livestock.Baby, id, near * 0.85, tall * 2.1, Camera - 0.6);
            await Take($"{name}_1_vorn", tall, near);
            Put(Livestock.Female, id, near, -tall * 1.7, Right);
            Put(Livestock.Male, id, near, tall * 1.7, Left);
            Put(Livestock.Baby, id, near * 0.65, 0.1, Right);
            await Take($"{name}_2_seite", tall, near);
            Put(Livestock.Male, id, 5, 0, Camera + 0.5);
            await Take($"{name}_3_fuenf_bloecke", 1.2, 5);
            Put(Livestock.Male, id, tall * 2.7, 0.15, Camera + 0.45);
            await Take($"{name}_4_kopf", tall * 1.3, tall * 2.7);
            Put(Livestock.Male, id, near, -tall * 2.6, Camera + 0.8, Mood.Alert);
            Put(Livestock.Male, id, near, 0, Camera + 0.5, Mood.Threat);
            Put(hunts ? Livestock.Male : Livestock.Female, id, near, tall * 2.6, Camera - 0.9, hunts ? Mood.Stalk : Mood.Threat);
            await Take($"{name}_5_haltung", tall, near, 1.6);
            Put(Livestock.Female, id, near, -tall * 2.2, Right + 0.3, Mood.Graze);
            Put(Livestock.Female, id, near, tall * 1.2, Left - 0.4, hunts ? Mood.Rest : Mood.Alert);
            Add(EntityKind.Carcass, id, near * 0.7, tall * 2.1, 0.6, Mood.Calm, (ushort)kind, Remains.Pack(0.7, false, Livestock.Baby));
            await Take($"{name}_6_haltung", tall * 0.8, near, 2.2);
        }

        // Alle nebeneinander auf Gras, dann auf dem Boden, auf dem sie leben: Größe und Farbe auf Entfernung. In der Mitte steht ein Mensch
        async Task Compare(string name, byte adult, bool young)
        {
            const double Man = 1.1;
            double wide = breeds.Sum(b => b.Tall * 2.1) + Man, away = Math.Max(5, wide * 0.62), side = -wide / 2, high = breeds.Average(b => b.Tall);
            var man = new PlayerModel(default(Appearance)) { Rotation = new Godot.Vector3(0, (float)Camera, 0) };
            man.SetWorn([0, 0, 0, ItemIds.StrawHat, ItemIds.LinenShirt, ItemIds.LinenTrousers, ItemIds.LinenShoes, 0]);
            for (int i = 0; i < breeds.Length; i++)
            {
                if (i == breeds.Length / 2)
                {
                    man.Position = s.Renderer.ToLocal(new Vec3d(stand.X - away, floor, stand.Z + side + Man / 2));
                    side += Man;
                }
                double room = breeds[i].Tall * 2.1;
                Put(adult, breeds[i].Id, away, side + room / 2, Right);
                if (young) Put(Livestock.Baby, breeds[i].Id, away - 1 - breeds[i].Tall * 0.3, side + room * 0.75, Right + 0.4);
                side += room;
            }
            s.AddChild(man);
            await Take(name, high, away);
            man.QueueFree();
        }
        await Compare("7_vergleich_maennchen", Livestock.Male, false);
        await Compare("7_vergleich_weibchen", Livestock.Female, true);
        var feet = stand.ToBlockPos();
        foreach (ushort block in ground)
        {
            var stage = new List<(BlockPos, ushort)>();
            for (int a = 1; a <= 18; a++)
            for (int sd = -13; sd <= 13; sd++) stage.Add((feet.Offset(-a, -1, sd), block));
            s.Server!.SetBlocks([.. stage]);
            await Until(() => s.Client.World.GetBlock(feet.Offset(-18, -1, 13)) == block, 8, "Boden für den Vergleich");
            await Seconds(0.8);
            await Compare($"8_auf_{BlockRegistry.Get(block).Name.ToLowerInvariant()}", Livestock.Male, true);
        }
    }
}
