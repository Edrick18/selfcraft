using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Vintage-Ton: alle Blöcke einer Stoffgruppe nebeneinander im Tageslicht, damit man sieht, was aus dem Rahmen fällt. Volle Blöcke stehen als Wandstücke von 2 × 3,
/// Körper auf drei Stufen. Die Bilder heißen immer gleich, so lassen sich Vorher und Nachher nebeneinanderlegen.
/// </summary>
public partial class Probe
{
    private static readonly string[] StyleWoodNames =
    [
        "Eichenbretter", "Birkenbretter", "Kiefernbretter", "Ahornbretter", "Lärchenbretter", "Walnussbretter", "Akazienbretter", "Sumpfzypressenbretter", "Mammutbaumbretter", "Kapokbretter", "Ebenholzbretter", "Purpurherzbretter", "Gestapelter Bambus",
        "Eichenstamm", "Birkenstamm", "Kiefernstamm", "Ahornstamm", "Lärchenstamm", "Walnussstamm", "Akazienstamm", "Sumpfzypressenstamm", "Mammutbaumstamm", "Kapokstamm", "Ebenholzstamm", "Purpurherzstamm",
        "Truhe", "Lagerbrett", "Holztür", "Einfache Tür", "Fass", "Handmühle", "Sägewerk", "Achse", "Kleines Wasserrad", "Hammerwerk", "Trichter", "Rutsche", "Futtertrog", "Obstpresse", "Flechtzaun", "Holzleiter", "Blasebalg", "Brotbrett",
        "Holztisch", "Stuhl", "Regal", "Schrank",
        "Annahmetruhe", "Ausgabetruhe", "Lagerbuch", "Lagerkontor", "Lagermelder", "Verteilergetriebe", "Bremse", "Förderband", "Göpel", "Vitrine", "Schreibtisch", "Schild", "Werkzeugwand", "Falltür", "Gatter", "Sprossenfenster",
    ];

    private static readonly string[] StyleWallNames =
    [
        "Ziegelmauer", "Lehmziegel", "Dunkle Lehmziegel", "Feuerziegelmauer", "Trockenmauer", "Stampflehm", "Lehmflechtwerk", "Schlackenstein", "Quadermauer aus Stein", "Quadermauer aus Granit",
        "Quadermauer aus Kalkstein", "Quadermauer aus Sandstein", "Quadermauer aus Schiefer", "Quadermauer aus Basalt", "Weißer Kalkputz", "Roter Kalkputz", "Gelber Kalkputz", "Blauer Kalkputz", "Ofenklappe",
        "Esse", "Rennofen", "Koksofentür", "Hochofen-Herd", "Abstich", "Frischherd", "Lehmbackofen", "Lehmherd", "Zweilochherd", "Gemauerter Herd", "Herd mit Bratenwender", "Zementierkiste", "Destille",
        "Polierter Stein", "Polierter Granit", "Polierter Kalkstein", "Polierter Schiefer", "Grüner Kalkputz", "Orangefarbener Kalkputz", "Violetter Kalkputz", "Brauner Kalkputz",
        "Flechtwerk mit frischem Lehmputz", "Flechtwerk mit rissigem Lehmputz", "Fachwerk mit Lehm", "Fachwerk, weiß verputzt", "Ziegeldach", "Schieferdach", "Dampfmaschine",
    ];

    private static readonly string[] StyleOreNames =
    [
        "Stein", "Granit", "Kalkstein", "Sandstein", "Schiefer", "Basalt", "Kupferkies", "Zinnerz", "Hämatit", "Salpetergestein",
        "Phosphoritgestein", "Steinkohle", "Golderz", "Quarzgang", "Steinsalz", "Raseneisenerz", "Blauer Ton", "Kies", "Sand",
        "Roter Ton", "Feuersteinader", "Verkohlte Reste", "Eichenbretter", "Ziegelmauer", "Erde (50 %)",
        "Armer Kupferkies", "Ergiebiger Kupferkies", "Armes Zinnerz", "Ergiebiges Zinnerz", "Armer Hämatit", "Ergiebiger Hämatit",
        "Lose Steine", "Loser Kupferkiesbrocken", "Loser Zinnstein", "Loser Hämatitbrocken",
    ];

    private static readonly string[] StyleMetalNames =
    [
        "Kupferamboss", "Bronzeamboss", "Eisenamboss", "Eisentür", "Dampfmaschine", "Pumpe", "Wasserrohr", "Rieselrohr", "Greifer", "Drahtzieherei", "Gebläse", "Dynamo", "Dampfgenerator", "Elektromotor", "Akku", "Elektroofen", "Kühlschrank", "Ladestation",
        "Kupferlampe", "Bronzeleuchter", "Eisenlaterne", "Gaslaterne", "Uhrwerklampe", "Spiegellampe", "Stromschalter", "Umspanner", "Steuerkasten", "Klimagerät", "Solarzelle", "Fertiger", "Laufwerk", "Beregner", "Ladesäule", "Türantrieb", "Förderband", "Lagerzugang",
    ];

    private static readonly string[] StyleClothNames =
    [
        "Strohsack", "Fellschlafsack", "Daunenschlafsack", "Strohbett", "Federbett", "Leinensack", "Ledersack", "Gurtbett", "Kastenbett", "Reisebündel", "Pelzsack", "Bronzeliege", "Wandbett", "Truhenbett", "Himmelbett", "Klappbett", "Stockbett", "Etagenbett",
        "Bienenkorb", "Legenest", "Vorratsgefäß", "Öllampe", "Blumentopf", "Blumenschale", "Seilhängematte", "Wattesack", "Heizdeckenbett", "Strohmatte", "Roter Teppich", "Blauer Teppich", "Gelber Teppich", "Weißer Teppich",
        "Violetter Teppich", "Voller Bienenkorb", "Wilder Bienenstock", "Ledersessel", "Schreibtisch", "Drehstuhl", "Vitrine", "Schilfmatte", "Fellteppich", "Brenngrube", "Brenngrube mit Trockengras", "Gussform", "Holzkohlehaufen",
        "Strohkranz", "Pflanzkübel", "Soldatensack", "Wachstuchsack", "Verstellbett", "Glimmender Meiler", "Feuerholzstapel",
    ];

    private Task StyleWood(GameSession s) => StyleStand(s, "stil_holz", StyleWoodNames);
    private Task StyleWall(GameSession s) => StyleStand(s, "stil_mauer", StyleWallNames);
    private async Task StyleOre(GameSession s)
    {
        var home = s.Player.WorldPosition;
        await StyleStand(s, "stil_erz", StyleOreNames);
        s.Player.Teleport(home);
        await StyleGround(s);
    }

    private async Task StyleMetal(GameSession s)
    {
        await StyleStand(s, "stil_metall", StyleMetalNames);
        // dasselbe Werkzeug aus jedem Metall in der Hand: Das Material muss zu erkennen sein
        foreach (var kind in new[] { MetalTool.Pickaxe, MetalTool.Sword })
        foreach (var metal in new[] { Metal.Copper, Metal.Bronze, Metal.Iron, Metal.Steel })
        {
            ushort id = Metals.Tool(metal, kind);
            s.Server!.SetSlotForTest("Probe", 0, new ItemStack(id, 1));
            await Until(() => s.Client.Inventory[0].Id == id, 3, $"{ItemRegistry.Get(id).Name} im Fach");
            s.Client.SelectSlot(0);
            await Until(() => s.Player.HeldShown == id, 3, $"{ItemRegistry.Get(id).Name} in der Hand");
            await Seconds(0.6);
            Shot($"stil_metall_hand_{(kind == MetalTool.Sword ? "schwert" : "spitzhacke")}_{(int)metal}");
        }
        s.Server!.ClearInventoryForTest("Probe");
    }
    private Task StyleCloth(GameSession s) => StyleStand(s, "stil_stoff", StyleClothNames);

    private async Task StyleStand(GameSession s, string prefix, string[] names)
    {
        var server = s.Server!;
        var defs = new List<BlockDef>();
        foreach (string name in names)
            if (BlockRegistry.All.FirstOrDefault(d => d.Name == name) is { } d) defs.Add(d);
            else Note($"Kein Block „{name}“");
        var full = defs.Where(d => d.Render == RenderKind.Opaque).ToArray();
        var bodies = defs.Where(d => d.Render != RenderKind.Opaque).ToArray();

        var feet = await BuildingSite(s);
        BlockPos P(int x, int y, int z) => feet.Offset(x, y, z);
        Vec3d V(double x, double y, double z) => new(feet.X + 0.5 + x, feet.Y + y, feet.Z + 0.5 + z);
        async Task Put(Dictionary<BlockPos, ushort> b, string what)
        {
            server.SetBlocks([.. b.Select(p => (p.Key, p.Value))]);
            await Until(() => b.All(p => s.Client.World.GetBlock(p.Key) == p.Value), 12, what);
            await Seconds(1);
        }

        // fünf Wandstücke je Bild
        for (int page = 0; page * 5 < full.Length; page++)
        {
            var b = new Dictionary<BlockPos, ushort>();
            for (int k = 0; k < 5; k++)
            for (int x = 0; x < 2; x++)
            for (int y = 0; y < 3; y++)
                b[P(-5 + k * 2 + x, y, -6)] = page * 5 + k < full.Length ? full[page * 5 + k].Id : BlockIds.Air;
            await Put(b, "Wandstücke stehen");
            await BuildingShot(s, $"{prefix}_wand_{page + 1}", V(-0.5, 0, -0.6), V(-0.5, 1.4, -6));
        }
        // drei Stufen mit je sechs Körpern
        for (int page = 0; page * 18 < bodies.Length; page++)
        {
            var b = new Dictionary<BlockPos, ushort>();
            for (int step = 0; step < 3; step++)
            for (int x = -6; x <= 6; x++)
            for (int z = 0; z < 2; z++)
            {
                for (int y = 0; y < 4; y++) b[P(x, y, -5 - step * 2 - z)] = y < step ? Masonry.Polished(0) : BlockIds.Air;
                int k = page * 18 + step * 6 + (x + 5) / 2;
                if (z == 0 && x >= -5 && (x + 5) % 2 == 0 && k < Math.Min(bodies.Length, page * 18 + (step + 1) * 6)) b[P(x, step, -5 - step * 2)] = bodies[k].Id;
            }
            server.SetBlocks([.. b.Select(p => (p.Key, p.Value))]);
            await Seconds(2);
            await BuildingShot(s, $"{prefix}_stufen_{page + 1}", V(0, 1.6, 0.2), V(0, 0.9, -7));
            await BuildingShot(s, $"{prefix}_stufen_{page + 1}_links", V(-3, 1.2, -2.2), V(-3, 0.7, -7));
            await BuildingShot(s, $"{prefix}_stufen_{page + 1}_rechts", V(3, 1.2, -2.2), V(3, 0.7, -7));
        }
    }
}
