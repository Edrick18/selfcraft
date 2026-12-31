using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Selfcraft.Core.Client;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Players;
using Selfcraft.Game.Player;

namespace Selfcraft.Game;

/// <summary>
/// Probelauf des Pakets Wildlife (Schritt „Wildtiere“): Fuchs, Waschbär, Hyäne, Gazelle und Wapiti von vorn und von der Seite, alle nebeneinander mit
/// einem Menschen als Maßstab, und ihre Seiten im Lexikon. Die Tiere stehen nur im Bild, der Server kennt sie nicht.
/// </summary>
public partial class Probe
{
    partial void WildlifeSteps(List<(string Step, Func<GameSession, Task> Run)> steps)
    {
        steps.Add(("Wildtiere", WildlifeLook));
        steps.Add(("NeueTiere", NewAnimalsLook)); // Probe.Animals2.cs
        steps.Add(("Falter", ButterflyLook));
        steps.Add(("FalterDinge", ButterflyThings));
        steps.Add(("Gegendmonster", RegionalMonsterLook)); // Probe.NewMonsters.cs
        steps.Add(("Gegendkampf", RegionalMonsterFights));
        steps.Add(("Monsterbeute", MonsterLootLook));
    }

    private async Task WildlifeLook(GameSession s)
    {
        var (stand, floor) = await BeastMeadow(s);
        s.Client.SendChat("/zeit 12"); // um zehn liegt die Wiese im Schatten, da säuft alles Dunkle ab
        await Seconds(1);
        stand += new Vec3d(-4, 0, 0); // aus dem Schatten des Baums hinter der Kamera
        var shown = new List<int>();
        const double Right = 0, Camera = -Math.PI / 2;
        void Put(EntityKind kind, byte variant, double away, double side, double yaw, Mood mood = Mood.Calm)
        {
            var e = new ClientEntity(-70000 - ++_beastDummy, kind, new Vec3d(stand.X - away, floor, stand.Z + side), (float)yaw, variant, 60, BeastLook.Pack(0, mood));
            s.Client.Entities[e.Id] = e;
            s.Entities.Add(e);
            shown.Add(e.Id);
        }
        async Task Take(string name, double height, double away, double wait = 0.9)
        {
            Face(s, new Vec3d(stand.X - away, floor + height, stand.Z));
            await Seconds(wait);
            Shot(name);
            foreach (int id in shown)
            {
                s.Client.Entities.Remove(id);
                s.Entities.Forget(id);
            }
            shown.Clear();
        }

        s.Player.Body.Position = stand;
        (EntityKind Kind, string Name, double Tall)[] species =
        [
            (EntityKind.Fox, "fuchs", 0.5), (EntityKind.Raccoon, "waschbaer", 0.45), (EntityKind.Hyena, "hyaene", 0.8),
            (EntityKind.Gazelle, "gazelle", 1.0), (EntityKind.Wapiti, "wapiti", 1.5),
        ];
        foreach (var (kind, name, tall) in species)
        {
            double near = 1.1 + tall * 2.4;
            Put(kind, Livestock.Female, near, -tall * 1.7, Camera - 0.75);
            Put(kind, Livestock.Male, near, 0.1, Camera + 0.75);
            Put(kind, Livestock.Baby, near * 0.85, tall * 1.5, Camera - 0.6);
            await Take($"tier_{name}_1_vorn", tall * 0.55, near);
            Put(kind, Livestock.Female, near, -tall * 1.6, Right);
            Put(kind, Livestock.Male, near, tall * 1.3, Right + Math.PI);
            Put(kind, Livestock.Baby, near * 0.7, 0, Right);
            await Take($"tier_{name}_2_seite", tall * 0.55, near);
        }

        // alle nebeneinander, in der Mitte ein Mensch
        var man = new PlayerModel(default(Appearance)) { Rotation = new Godot.Vector3(0, (float)Camera, 0) };
        man.SetWorn([0, 0, 0, ItemIds.StrawHat, ItemIds.LinenShirt, ItemIds.LinenTrousers, ItemIds.LinenShoes, 0]);
        man.Position = s.Renderer.ToLocal(new Vec3d(stand.X - 6, floor, stand.Z - 0.2));
        s.AddChild(man);
        double[] at = [-3.9, -2.8, -1.6, 1.3, 3.3];
        for (int i = 0; i < species.Length; i++) Put(species[i].Kind, i == 4 ? Livestock.Male : Livestock.Female, 6, at[i], Right + 0.25);
        await Take("tier_alle", 0.9, 6);
        man.QueueFree();

        // die Seiten im Lexikon
        foreach (var page in (string[])["guide:fuechse", "guide:waschbaeren", "guide:hyaenen", "guide:gazellen", "guide:wapitis", "guide:reiten"])
        {
            s.LexiconScreen.Open(page);
            await Seconds(0.7);
            Shot($"tier_lexikon_{page[6..]}");
            if (s.LexiconScreen.PageId != page) Fail($"Lexikonseite {page} fehlt");
            if (s.LexiconScreen.Overflow() is { } problem) Fail($"Lexikon {page}: {problem}");
            s.LexiconScreen.Close();
            await Seconds(0.2);
        }
    }
}
