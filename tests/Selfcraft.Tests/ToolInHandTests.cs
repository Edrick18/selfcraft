using Selfcraft.Core.Effects;
using Selfcraft.Core.Items;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Werkzeuge in der Hand: Körper mit Stiel und Kopf, Griff am Stiel und je Art ein eigener Schlag.</summary>
public static class ToolInHandTests
{
    /// <summary>
    /// Nutzt sich ab wie ein Werkzeug, hat aber keinen Stiel mit Kopf, sondern einen eigenen Körper bei den Dingen seiner Gruppe: Angelruten
    /// (stehen schräg in der Hand und wechseln beim Werfen ihre Lage), die Bohrköpfe des Handbohrers, der Hakenpflug, Rauchgerät und Wachstuch der Imker, die Stricknadeln, der Dosenöffner.
    /// </summary>
    internal static bool HasOwnBody(ItemDef item) => Angling.RodOf(item.Id) is not null || Prospecting.BitOf(item.Id) is not null || Core.Content.DyeingIds.IsSoap(item.Id) || item.Id is Core.Content.RelicIds.Brush or ItemIds.Plow or FieldItems.Drill or FieldItems.Reaper or ItemIds.Smoker or ItemIds.WaxCloth or Core.Content.Wool.WoolIds.Needles or Core.Content.PreserveIds.Opener;

    [Test]
    public static void ToolsHaveHandleAndHead()
    {
        int shaped = 0;
        foreach (var item in ItemRegistry.All)
        {
            if (HasOwnBody(item))
            {
                Assert.True((Models.ItemForm(item.Id) ?? Models.ModernItem(item.Id)).Count >= 3, $"{item.Name}: eigener Körper aus mehreren Teilen");
                shaped++;
                continue;
            }
            if (item.Id == Selfcraft.Core.Content.Thrown.ThrownItems.Sling) // die Schleuder hat Tasche und Riemen statt Stiel und Kopf
            {
                Assert.True(Models.Item(item.Id).VertexCount >= 3 * 24, $"{item.Name}: eigener Körper aus mehreren Teilen");
                continue;
            }
            var parts = Models.Tool(item.Id);
            if (item.Id == Selfcraft.Core.Content.Modes.PoleItems.Pole) // der Fluchtstab ist kein Werkzeug (er nutzt sich nicht ab), liegt aber wie eines in der Hand
            {
                Assert.True(parts is { Count: >= 3 } && Models.Item(item.Id).VertexCount == parts.Count * 24, $"{item.Name}: eigener Körper aus mehreren Teilen");
                continue;
            }
            if (Core.Content.ToolHeads.ToolOf(item.Id) != 0) // Werkzeugkopf: der Körper des Werkzeugs ohne Stiel
            {
                Assert.True(parts is { Count: > 0 }, $"{item.Name}: Körper des Kopfes");
                Assert.Equal(parts!.Count * 24, Models.Item(item.Id).VertexCount, $"{item.Name}: das Netz ist der Körper, nicht das ausgestanzte Bild");
                continue;
            }
            // Pfeile, Bolzen, Harpunen und Betäubungspfeile sind kein Werkzeug, haben aber wie eines Stiel und Kopf
            bool arrow = Hunting.IsArrow(item.Id) || Hunting.IsBolt(item.Id) || Hunting.ProjectileOf(item.Id)?.Kind is Hunting.AmmoKind.Harpoon or Hunting.AmmoKind.Dart;
            if (!arrow && (item.Tool is not { } || item.Tool is { Kind: ToolKind.Mold or ToolKind.Pan }))
            {
                Assert.True(parts is null, $"{item.Name}: kein Werkzeugkörper");
                continue;
            }
            shaped++;
            Assert.True(parts is not null, $"{item.Name}: hat Stiel und Kopf");
            Assert.True(parts!.Count >= 3, $"{item.Name}: mehrere Teile");
            var m = Models.Item(item.Id);
            Assert.Equal(parts!.Count * 24, m.VertexCount, $"{item.Name}: das Netz ist der Körper, nicht das ausgestanzte Bild");

            // Der Griffpunkt liegt in einem Teil: die Faust fasst nicht ins Leere. Zurückgedreht in die aufrechte Lage:
            // (den Bogen hält man in der Mitte, alles andere unten am Stiel)
            // der Betäubungspfeil ist keine Hand lang: man nimmt ihn in der Mitte
            bool bow = Hunting.IsBow(item.Id), dart = Hunting.ProjectileOf(item.Id)?.Kind == Hunting.AmmoKind.Dart;
            float grip = bow || dart ? 0 : Models.ToolGrip;
            bool held = parts.Any(p => p.Y0 <= grip && p.Y1 >= grip && p.X0 <= 0 && p.X1 >= 0)
                || item.Tool is { Kind: ToolKind.Tongs } && parts.Any(p => p.Y0 <= Models.ToolGrip && p.Y1 >= Models.ToolGrip)
                // die Schere hält man an beiden Augen: Am Griffpunkt liegt je eines links und rechts
                || Core.Content.ToolItems.IsShears(item.Id) && parts.Any(p => p.Y0 <= grip && p.Y1 >= grip && p.X0 > 0)
                    && parts.Any(p => p.Y0 <= grip && p.Y1 >= grip && p.X1 < 0);
            Assert.True(held, $"{item.Name}: am Griffpunkt ist ein Stiel");
            if (bow)
            {
                // die Arme sind aus gedrehten Stücken gebogen: die Ecken in die aufrechte Lage zurückrechnen
                var heights = parts.SelectMany(p =>
                {
                    float r = (p.RotZ - Models.ToolTurn) * MathF.PI / 180;
                    return new[] { (p.X0, p.Y0), (p.X1, p.Y0), (p.X0, p.Y1), (p.X1, p.Y1) }.Select(c => c.Item1 * MathF.Sin(r) + c.Item2 * MathF.Cos(r));
                }).ToList();
                Assert.True(heights.Max() > 7.5f && heights.Min() < -7.5f, $"{item.Name}: Arme nach oben und unten");
            }
            else Assert.True(parts.Max(p => p.Y1) - grip > (dart ? 6 : 10), $"{item.Name}: der Kopf sitzt deutlich über der Faust");
        }
        Assert.True(shaped > 40, $"viele Werkzeuge haben eine Form ({shaped})");

        // Werkstoff am Kopf erkennbar, Knochengriff erkennbar
        string Tiles(ushort id) => string.Join(",", Models.Tool(id)!.Select(p => p.Tile).Distinct().Order());
        Assert.True(Tiles(ItemIds.StoneAxe) != Tiles(ItemIds.FlintAxeBone), "Stein und Feuerstein sehen verschieden aus");
        Assert.True(Tiles(Metals.Tool(Metal.Copper, MetalTool.Axe)) != Tiles(Metals.Tool(Metal.Iron, MetalTool.Axe)), "Kupfer und Eisen sehen verschieden aus");
        // jede Klinge, Spitze und Schlagfläche hebt sich hell vom Körper ab
        foreach (var t in Enum.GetValues<MetalTool>())
            Assert.True(Models.Tool(Metals.Tool(Metal.Copper, t))!.Any(p => p.Tile >= Core.World.BlockRegistry.TileToolEdge0
                && p.Tile < Core.World.BlockRegistry.TileToolEdge0 + 6), $"{t}: helle Schneide");
        Assert.True(Models.Tool(ItemIds.StoneAxeBone)!.Any(p => p.Tile == Core.World.BlockRegistry.TileToolBone)
            && Models.Tool(ItemIds.StoneAxe)!.All(p => p.Tile != Core.World.BlockRegistry.TileToolBone), "Knochenstiel");

        // Arten sehen verschieden aus
        var shapes = Enum.GetValues<MetalTool>().Select(t => Models.Bounds(Models.Tool(Metals.Tool(Metal.Iron, t))!)).ToList();
        Assert.Equal(shapes.Count, shapes.Distinct().Count(), "jede Art hat ihre eigene Form");
    }

    [Test]
    public static void EveryToolStrikesItsOwnWay()
    {
        Assert.Equal(SwingStyle.Punch, Motion.StyleOf(null), "leere Hand stößt");
        Assert.Equal(SwingStyle.Chop, Motion.StyleOf(ToolKind.Axe), "Beil");
        Assert.Equal(SwingStyle.Pick, Motion.StyleOf(ToolKind.Pickaxe), "Spitzhacke");
        Assert.Equal(SwingStyle.Dig, Motion.StyleOf(ToolKind.Shovel), "Schaufel");
        Assert.Equal(SwingStyle.Thrust, Motion.StyleOf(ToolKind.Spear), "Speer");

        var mids = new List<HandPose>();
        foreach (var style in Enum.GetValues<SwingStyle>())
        {
            Assert.True(Motion.Hand(style, 0, 0, 0, 0) == default(HandPose), $"{style}: beginnt in der Ruhelage");
            var end = Motion.Hand(style, 1, 0, 0, 0);
            Assert.True(Size(end) < 1e-3f, $"{style}: endet in der Ruhelage ({end})");
            float most = 0, step = 0;
            var last = Motion.Hand(style, 0, 0, 0, 0);
            for (float t = 0.02f; t <= 1.001f; t += 0.02f)
            {
                var p = Motion.Hand(style, t, 0, 0, 0);
                most = MathF.Max(most, Size(p));
                step = MathF.Max(step, Size(new HandPose(p.X - last.X, p.Y - last.Y, p.Z - last.Z, p.Pitch - last.Pitch, p.Yaw - last.Yaw,
                    p.Roll - last.Roll, p.Wrist - last.Wrist)));
                last = p;
            }
            Assert.True(most > 0.15f, $"{style}: sichtbare Bewegung ({most:0.00})");
            Assert.True(step < 0.6f, $"{style}: ohne Sprünge ({step:0.00})");
            mids.Add(Motion.Hand(style, 0.55f, 0, 0, 0));
        }
        Assert.Equal(mids.Count, mids.Distinct().Count(), "jede Bewegung ist anders");

        // Spitzhacke: erst hoch ausholen, dann nach unten durchschlagen
        Assert.True(Motion.Hand(SwingStyle.Pick, 0.3f, 0, 0, 0) is { Pitch: > 0.1f, Wrist: > 0.3f }, "Ausholen nach oben");
        float pickHit = Motion.Beats(SwingStyle.Pick).Hit;
        Assert.True(Motion.Hand(SwingStyle.Pick, pickHit, 0, 0, 0) is { Pitch: < 0, Wrist: < -0.4f, Z: < -0.1f }, "Treffer nach vorn unten");
        Assert.True(Motion.Hand(SwingStyle.Pick, pickHit + 0.1f, 0, 0, 0).Wrist > Motion.Hand(SwingStyle.Pick, pickHit, 0, 0, 0).Wrist, "Rückprall");
        Assert.True(Motion.Duration(SwingStyle.Pick) > Motion.Duration(SwingStyle.Slash) + 0.15f, "schweres Gerät schlägt langsamer als ein Messer");
        // Speer: gerade vor, ohne das Handgelenk zu kippen
        Assert.True(Motion.Hand(SwingStyle.Thrust, Motion.Beats(SwingStyle.Thrust).Hit, 0, 0, 0) is { Z: < -0.2f, Wrist: > -0.3f }, "Stich");
    }

    private static float Size(HandPose p) =>
        MathF.Abs(p.X) + MathF.Abs(p.Y) + MathF.Abs(p.Z) + MathF.Abs(p.Pitch) + MathF.Abs(p.Yaw) + MathF.Abs(p.Roll) + MathF.Abs(p.Wrist);
}
