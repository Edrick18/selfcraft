using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;
using Texel = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Die Kacheln, aus denen die Körper der Gruppe „Rohstoffe, Metalle und Werkzeugteile“ gebaut sind (<c>Models.FormsMaterial*.cs</c>): Zinn, Roheisen,
/// Blasenstahl, Gusseisen, Gold und Kupferdraht, Erze und Kohlen, Kristalle, Pulver, Ziegelrot, Fell und Leder, Federn, Rinde, Wachs, Fasern,
/// Bambus und Segeltuch. Die Metalle der Werkzeuge (Kupfer, Bronze, Eisen, Stahl) und Feuerstein, Stein, Holz, Knochen, Schnur und Leder zeigen die
/// Kacheln der Werkzeuge (<c>TextureAtlas.Materials.cs</c>), damit ein Barren aussieht wie das Beil aus demselben Metall.
/// <para>Es sind keine Gegenstandssymbole, sondern Oberflächen für kleine Quader: ein Quader zeigt nur einen Ausschnitt (zwei Bildpunkte je Pixel des
/// Körpers, die Mitte der Kachel wird am meisten gesehen). Jede Kachel ist 32 × 32 und wird grob und kontrastreich gemalt wie die Werkstoffe der
/// Werkzeuge. Ein Name, der mit <c>Mf</c> beginnt, gehört dieser Gruppe.</para>
/// </summary>
public static class MaterialFormParts
{
    public const int TinSurface = 0, TinEdge = 1, PigIron = 2, Blister = 3, CastIron = 4, Gold = 5, NativeCopper = 6, WireCopper = 7,
        Cassiterite = 8, IronOre = 9, Phosphorite = 10, Slag = 11, Coke = 12, Charcoal = 13, Coal = 14, Bloom = 15, Quartz = 16, QuartzTip = 17,
        CalcinedFlint = 18, Quicklime = 19,
        CrystalCopper = 20, CrystalCopperTip = 21, CrystalTin = 22, CrystalTinTip = 23, CrystalIron = 24, CrystalIronTip = 25,
        Lime = 26, BoneMeal = 27, WoodAsh = 28, Potash = 29, Fertilizer = 30, Saltpeter = 31, Mortar = 32, Daub = 33, FlintPowder = 34, Manure = 35,
        Rot = 36, Straw = 37, BrickRed = 38, HideFur = 39, HideFlesh = 40, Leather = 41, FeatherVane = 42, FeatherShaft = 43, Bark = 44,
        WaxCake = 45, WaxTop = 46, FiberGreen = 47, FlaxFibre = 48, BambooCane = 49, BambooNode = 50, Canvas = 51, CanvasHeavy = 52, DarkHole = 53;

    /// <summary>So viele Kacheln werden gemalt; <see cref="BlockRegistry.FormMaterialTiles"/> reserviert mehr.</summary>
    public const int Count = 54;

    /// <summary>Die Kachel Nummer <paramref name="k"/> (0 bis <see cref="Count"/> − 1) im Atlas.</summary>
    public static int Tile(int k) => BlockRegistry.TileFormMaterial0 + k;
}

public static partial class TextureAtlas
{
    /// <summary>Bildpunkt (x, y) der Kachel; <c>null</c>, wenn die Kachel nicht in diesem Bereich liegt oder noch keiner sie malt.</summary>
    private static Texel? MaterialFormTexel(int tile, int x, int y)
    {
        if (tile < BlockRegistry.TileFormMaterial0 || tile >= BlockRegistry.TileFormMaterial0 + BlockRegistry.FormMaterialTiles) return null;
        return (tile - BlockRegistry.TileFormMaterial0) switch
        {
            MaterialFormParts.TinSurface => Metal32(Metal.Tin, x, y, edge: false),
            MaterialFormParts.TinEdge => Metal32(Metal.Tin, x, y, edge: true),
            MaterialFormParts.PigIron => MfPigIron(x, y),
            MaterialFormParts.Blister => MfBlister(x, y),
            MaterialFormParts.CastIron => MfCastIron(x, y),
            MaterialFormParts.Gold => MfGold(x, y),
            MaterialFormParts.NativeCopper => MfNativeCopper(x, y),
            MaterialFormParts.WireCopper => MfWireCopper(x, y),
            MaterialFormParts.Cassiterite => MfCassiterite(x, y),
            MaterialFormParts.IronOre => MfIronOre(x, y),
            MaterialFormParts.Phosphorite => MfPhosphorite(x, y),
            MaterialFormParts.Slag => MfSlag(x, y),
            MaterialFormParts.Coke => MfCoke(x, y),
            MaterialFormParts.Charcoal => MfCharcoal(x, y),
            MaterialFormParts.Coal => MfCoal(x, y),
            MaterialFormParts.Bloom => MfBloom(x, y),
            MaterialFormParts.Quartz => MfCrystalFace(x, y, (206, 218, 232), (150, 176, 206), (246, 250, 255), 9161, 0),
            MaterialFormParts.QuartzTip => MfCrystalFace(x, y, (232, 240, 248), (184, 204, 226), (255, 255, 255), 9162, 1),
            MaterialFormParts.CalcinedFlint => MfCalcinedFlint(x, y),
            MaterialFormParts.Quicklime => MfQuicklime(x, y),
            MaterialFormParts.CrystalCopper => MfCrystalFace(x, y, (40, 156, 100), (18, 94, 62), (126, 226, 176), 9171, 0),
            MaterialFormParts.CrystalCopperTip => MfCrystalFace(x, y, (96, 206, 150), (46, 142, 96), (182, 246, 212), 9172, 1),
            MaterialFormParts.CrystalTin => MfCrystalFace(x, y, (66, 48, 40), (34, 24, 22), (156, 128, 100), 9173, 0),
            MaterialFormParts.CrystalTinTip => MfCrystalFace(x, y, (118, 92, 72), (66, 48, 40), (196, 166, 132), 9174, 1),
            MaterialFormParts.CrystalIron => MfCrystalFace(x, y, (132, 34, 38), (78, 18, 28), (206, 82, 68), 9175, 0),
            MaterialFormParts.CrystalIronTip => MfCrystalFace(x, y, (190, 70, 62), (126, 34, 38), (238, 130, 106), 9176, 1),
            MaterialFormParts.Lime => MfPowder(x, y, (238, 238, 232), (206, 208, 206), (255, 255, 252), 9181, 0.10, 0.05),
            MaterialFormParts.BoneMeal => MfPowder(x, y, (230, 222, 200), (196, 184, 156), (250, 246, 232), 9182, 0.14, 0.07),
            MaterialFormParts.WoodAsh => MfWoodAsh(x, y),
            MaterialFormParts.Potash => MfPotash(x, y),
            MaterialFormParts.Fertilizer => MfFertilizer(x, y),
            MaterialFormParts.Saltpeter => MfSaltpeter(x, y),
            MaterialFormParts.Mortar => MfMortar(x, y),
            MaterialFormParts.Daub => MfDaub(x, y),
            MaterialFormParts.FlintPowder => MfPowder(x, y, (186, 184, 192), (142, 138, 150), (216, 214, 222), 9187, 0.14, 0.09),
            MaterialFormParts.Manure => MfManure(x, y),
            MaterialFormParts.Rot => MfRot(x, y),
            MaterialFormParts.Straw => MfStraw(x, y),
            MaterialFormParts.BrickRed => MfBrickRed(x, y),
            MaterialFormParts.HideFur => MfHideFur(x, y),
            MaterialFormParts.HideFlesh => MfHideFlesh(x, y),
            MaterialFormParts.Leather => MfLeather(x, y),
            MaterialFormParts.FeatherVane => MfFeatherVane(x, y),
            MaterialFormParts.FeatherShaft => MfFeatherShaft(x, y),
            MaterialFormParts.Bark => MfBark(x, y),
            MaterialFormParts.WaxCake => MfWaxCake(x, y),
            MaterialFormParts.WaxTop => MfWaxTop(x, y),
            MaterialFormParts.FiberGreen => MfFiber(x, y, (184, 188, 112), (148, 162, 88), (222, 222, 156), 9301),
            MaterialFormParts.FlaxFibre => MfFiber(x, y, (226, 198, 120), (178, 146, 80), (250, 228, 160), 9302),
            MaterialFormParts.BambooCane => MfBambooCane(x, y),
            MaterialFormParts.BambooNode => MfBambooNode(x, y),
            MaterialFormParts.Canvas => MfCanvas(x, y, (224, 216, 190), 0.8, 16),
            MaterialFormParts.CanvasHeavy => MfCanvas(x, y, (196, 176, 130), 1.3, 10),
            MaterialFormParts.DarkHole => Rgb(30 + MfNoise(9401, x, y) * 8, 26 + MfNoise(9401, x, y) * 8, 24 + MfNoise(9401, x, y) * 8),
            >= TanneryParts.From and < TanneryParts.To => TanneryTexel(tile - TanneryParts.Tile(0), x, y), // Häute und Rinde (TextureAtlas.Tannery.cs)
            >= StuffParts.From and < StuffParts.From + StuffParts.Count => StuffTexel(tile - StuffParts.Tile(0), x, y), // Stoffe aus der Natur (TextureAtlas.Stuffs.cs)
            _ => null,
        };
    }

    // ---------------- kleine Helfer ----------------

    /// <summary>Rauschen −0,5 bis 0,5, je Bildpunkt oder je <paramref name="cell"/> × <paramref name="cell"/> Bildpunkte.</summary>
    private static double MfNoise(int seed, int x, int y, int cell = 1) => Hashing.Unit(seed, x / cell, y / cell, 19) - 0.5;

    private static double MfUnit(int seed, int x, int y, int salt = 1) => Hashing.Unit(seed, x, y, salt);

    private static Texel MfMul((int R, int G, int B) c, double k) => Rgb(c.R * k, c.G * k, c.B * k);

    /// <summary>Mischung zweier Farben, <paramref name="t"/> 0 = a, 1 = b.</summary>
    private static (int R, int G, int B) MfMix((int R, int G, int B) a, (int R, int G, int B) b, double t) =>
        ((int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));

    // ---------------- Metalle ----------------

    /// <summary>Roheisen: dunkelgrau, rauh und grobporig, hier und da Rost und ein Graphitglanz.</summary>
    private static Texel MfPigIron(int x, int y)
    {
        double v = Fbm(9101, x + 0.5, y + 0.5, 8) * 22 + MfNoise(9102, x, y) * 22;
        if (MfUnit(9103, x / 2, y / 2) < 0.07) return Rgb(136 + v * 0.4, 86 + v * 0.3, 56 + v * 0.3);
        if (MfUnit(9104, x, y, 3) < 0.03) return Rgb(182, 182, 190);
        if (MfUnit(9105, x / 2, y / 2, 4) < 0.08) v -= 30;
        return Rgb(88 + v, 82 + v, 82 + v);
    }

    /// <summary>Blasenstahl: grau mit braunem Zunder und runden Blasen (heller Ring, dunkle Mitte).</summary>
    private static Texel MfBlister(int x, int y)
    {
        const int cell = 8;
        int gx = x / cell, gy = y / cell;
        double cx = gx * cell + 3 + MfUnit(9111, gx, gy, 1) * 2, cy = gy * cell + 3 + MfUnit(9111, gx, gy, 2) * 2;
        double d = System.Math.Sqrt((x + 0.5 - cx) * (x + 0.5 - cx) + (y + 0.5 - cy) * (y + 0.5 - cy));
        double v = MfNoise(9112, x, y) * 16;
        if (MfUnit(9113, gx, gy, 3) < 0.7)
        {
            if (d < 1.3) return Rgb(52 + v, 46 + v, 48 + v);
            if (d < 2.6) return Rgb(168 + v, 164 + v, 170 + v);
        }
        if (Fbm(9114, x + 0.5, y + 0.5, 8) > 0.25) return Rgb(88 + v, 68 + v, 56 + v);
        return Rgb(112 + v, 108 + v, 114 + v);
    }

    /// <summary>Gusseisen: dunkel mit feinem Korn, Gussnähten in waagerechten Linien und Rostpunkten.</summary>
    private static Texel MfCastIron(int x, int y)
    {
        double v = MfNoise(9121, x, y) * 14 + Fbm(9122, x + 0.5, y + 0.5, 8) * 10;
        if (y % 11 == 3) v += 26;
        if (y % 11 == 4) v -= 14;
        if (MfUnit(9123, x, y, 2) < 0.025) return Rgb(132 + v, 82 + v, 54 + v);
        return Rgb(76 + v, 76 + v, 84 + v);
    }

    private static Texel MfGold(int x, int y)
    {
        var (_, _, _, dx, dy) = Facet(9131, x, y, 10);
        double v = System.Math.Clamp((-dx - dy) / 6, -1, 1) * 34 + MfNoise(9132, x, y) * 10;
        if ((x + y) % 11 is 2 or 3) v += 42;
        if ((x + y) % 11 == 8) v -= 26;
        if (MfUnit(9133, x, y, 2) < 0.025) return Rgb(255, 246, 190);
        return Rgb(228 + v * 0.7, 180 + v * 0.8, 44 + v * 0.7);
    }

    /// <summary>Kupferkies: messinggelb, kantig, kupfrig angelaufen und mit grünem Belag in den Mulden. Matter und grünlicher als Gold.</summary>
    private static Texel MfNativeCopper(int x, int y)
    {
        var (cell, near, next, dx, dy) = Facet(9141, x, y, 9);
        double v = System.Math.Clamp((-dx - dy) / 6, -1, 1) * 30 + MfNoise(9142, x, y) * 14;
        double pick = Hashing.Unit(9144, cell, 0, 1);
        v += pick < 0.3 ? -34 : pick > 0.7 ? 30 : 0; // helle und dunkle Bruchflächen
        double patch = Fbm(9143, x + 0.5, y + 0.5, 8);
        if (patch > 0.3) return Rgb(78 + v * 0.5, 148 + v * 0.5, 108 + v * 0.4);
        if (next - near < 1.1) return Rgb(232, 206, 134); // blanke Kante zwischen den Flächen
        if (patch < -0.32) return Rgb(172 + v, 114 + v * 0.8, 84 + v * 0.7);
        return Rgb(172 + v, 142 + v * 0.9, 74 + v * 0.6);
    }

    /// <summary>Kupferdraht: dicht gewickelt, schräge helle und dunkle Windungen.</summary>
    private static Texel MfWireCopper(int x, int y)
    {
        int w = (x + y * 2) % 6;
        double n = MfNoise(9151, x, y) * 14;
        if (w == 0) return Rgb(244 + n, 162 + n, 104 + n);
        if (w == 1) return Rgb(214 + n, 124 + n, 70 + n);
        if (w == 4) return Rgb(118 + n, 58 + n, 32 + n);
        return Rgb(190 + n, 98 + n, 54 + n);
    }

    // ---------------- Gestein, Erze, Kohlen ----------------

    /// <summary>Zinnstein: sehr dunkles Braun mit glasigen schwarzen Flächen und hellen, sandfarbenen Einsprengseln.</summary>
    private static Texel MfCassiterite(int x, int y)
    {
        var (_, _, _, dx, dy) = Facet(9201, x, y, 8);
        double v = System.Math.Clamp((-dx - dy) / 7, -1, 1) * 14 + MfNoise(9202, x, y) * 12;
        double u = MfUnit(9203, x / 2, y / 2, 2);
        if (u < 0.07) return Rgb(190 + v, 168 + v, 132 + v);
        if (u > 0.93) return Rgb(22 + v * 0.3, 20 + v * 0.3, 24 + v * 0.3);
        return Rgb(72 + v, 52 + v, 40 + v);
    }

    /// <summary>Eisenerz: rostrotes Gestein, dunkle und orangene Flecken.</summary>
    private static Texel MfIronOre(int x, int y)
    {
        double v = Fbm(9211, x + 0.5, y + 0.5, 8) * 22 + MfNoise(9212, x, y) * 14;
        double u = MfUnit(9213, x / 2, y / 2, 2);
        if (u < 0.10) return Rgb(196 + v * 0.5, 112 + v * 0.4, 58 + v * 0.3);
        if (u > 0.90) return Rgb(66 + v * 0.4, 36 + v * 0.3, 32 + v * 0.3);
        if (Fbm(9214, x + 0.5, y + 0.5, 16) > 0.35) return Rgb(100 + v, 88 + v, 84 + v);
        return Rgb(134 + v, 68 + v, 46 + v);
    }

    /// <summary>Phosphorit: graugelbes Gestein mit ockerfarbenen Knollen.</summary>
    private static Texel MfPhosphorite(int x, int y)
    {
        double v = Fbm(9221, x + 0.5, y + 0.5, 8) * 18 + MfNoise(9222, x, y) * 10;
        var (_, near, _, _, _) = Facet(9223, x, y, 14);
        if (near < 3.3) return Rgb(214 + v, 180 + v, 84 + v);
        if (near < 4.3) return Rgb(110 + v, 94 + v, 60 + v);
        if (MfUnit(9224, x, y, 3) < 0.03) return Rgb(240, 236, 220);
        return Rgb(142 + v, 134 + v, 112 + v);
    }

    /// <summary>Schlacke: schwarz mit blaugrünem Glasschimmer, Blasen und rostbraunen Schlieren.</summary>
    private static Texel MfSlag(int x, int y)
    {
        double v = Fbm(9231, x + 0.5, y + 0.5, 8) * 16 + MfNoise(9232, x, y) * 12;
        var (_, near, _, _, _) = Facet(9233, x, y, 9);
        if (near < 1.6) return Rgb(22 + v * 0.3, 22 + v * 0.3, 28 + v * 0.3);
        if (near < 2.3) return Rgb(76 + v * 0.5, 108 + v * 0.5, 114 + v * 0.5);
        if (Fbm(9234, x + 0.5, y + 0.5, 16) > 0.4) return Rgb(96 + v, 72 + v, 54 + v);
        if (MfUnit(9235, x, y, 2) < 0.02) return Rgb(140, 184, 190);
        return Rgb(52 + v, 56 + v, 68 + v);
    }

    /// <summary>Koks: silbergrau, porös, mit dunklen Poren und hellen Graten.</summary>
    private static Texel MfCoke(int x, int y)
    {
        double v = Fbm(9241, x + 0.5, y + 0.5, 8) * 22 + MfNoise(9242, x, y) * 14;
        double u = MfUnit(9243, x / 2, y / 2, 2);
        if (u < 0.15) return Rgb(62 + v * 0.3, 60 + v * 0.3, 66 + v * 0.3);
        if (u > 0.92) return Rgb(200 + v * 0.4, 198 + v * 0.4, 196 + v * 0.4);
        return Rgb(146 + v, 142 + v, 140 + v);
    }

    /// <summary>Holzkohle: schwarz mit grauem Anflug und feinen Rissen quer zur Faser.</summary>
    private static Texel MfCharcoal(int x, int y)
    {
        double v = MfNoise(9251, x, y) * 14 + Fbm(9252, x + 0.5, y + 0.5, 8) * 8;
        if ((y * 3 + x + (int)(Value(9253, x, y, 8) * 4)) % 11 == 0) return Rgb(88 + v, 82 + v, 76 + v);
        if (MfUnit(9254, x, y, 3) < 0.04) return Rgb(104, 100, 96);
        if (x % 7 == 3) v += 10;
        return Rgb(36 + v, 32 + v, 32 + v);
    }

    /// <summary>Steinkohle: tiefschwarz, glänzende Bruchflächen mit blauweißem Schimmer.</summary>
    private static Texel MfCoal(int x, int y)
    {
        var (cell, _, _, dx, dy) = Facet(9261, x, y, 8);
        double v = System.Math.Clamp((-dx - dy) / 6, -1, 1) * 22 + MfNoise(9262, x, y) * 8;
        if ((x + y + cell * 3) % 10 is 3 or 4 && Hashing.Unit(9263, cell, 0, 1) > 0.4) return Rgb(110 + v, 124 + v, 146 + v);
        if (MfUnit(9264, x / 2, y / 2, 2) < 0.12) return Rgb(12, 12, 16);
        return Rgb(30 + v, 30 + v, 38 + v);
    }

    /// <summary>Eisenluppe: schwammiges Eisen, rostbraun und grau, mit vielen Löchern und dunkler Schlackenhaut.</summary>
    private static Texel MfBloom(int x, int y)
    {
        double f = Fbm(9271, x + 0.5, y + 0.5, 8), v = f * 22 + MfNoise(9272, x, y) * 14;
        if (MfUnit(9273, x / 2, y / 2, 2) < 0.13) return Rgb(44 + v * 0.3, 36 + v * 0.3, 34 + v * 0.3);
        if (f < -0.35) return Rgb(66 + v, 62 + v, 66 + v);
        if (Fbm(9274, x + 0.5, y + 0.5, 16) > 0.3) return Rgb(158 + v, 90 + v, 52 + v);
        return Rgb(116 + v, 100 + v, 88 + v);
    }

    /// <summary>Gebrannter Feuerstein: kreidig weißgrau, mit Rissen und dunklen Resten.</summary>
    private static Texel MfCalcinedFlint(int x, int y)
    {
        double v = Fbm(9281, x + 0.5, y + 0.5, 8) * 14 + MfNoise(9282, x, y) * 10;
        if ((x * 2 + y) % 13 == 0 && Fbm(9283, x + 0.5, y + 0.5, 8) > -0.1) return Rgb(150 + v, 146 + v, 138 + v);
        if (MfUnit(9284, x, y, 2) < 0.035) return Rgb(98, 94, 92);
        return Rgb(214 + v, 212 + v, 202 + v);
    }

    /// <summary>Branntkalk: weiß, porös, mit gelblichem Hauch.</summary>
    private static Texel MfQuicklime(int x, int y)
    {
        double v = Fbm(9291, x + 0.5, y + 0.5, 8) * 10 + MfNoise(9292, x, y) * 8;
        if (MfUnit(9293, x / 2, y / 2, 2) < 0.10) return Rgb(176 + v, 172 + v, 160 + v);
        if (Fbm(9294, x + 0.5, y + 0.5, 16) > 0.3) return Rgb(236 + v, 226 + v, 196 + v);
        return Rgb(238 + v, 236 + v, 228 + v);
    }

    /// <summary>
    /// Fläche einer Kristallsäule: senkrechte Flächen in drei Helligkeiten (hell, mittel, dunkel) mit feinen Längsrissen, <paramref name="tip"/> 1 für die
    /// schräge Spitze (heller, die Flächen laufen schräg).
    /// </summary>
    private static Texel MfCrystalFace(int x, int y, (int R, int G, int B) body, (int R, int G, int B) dark, (int R, int G, int B) light, int seed, int tip)
    {
        int band = (tip == 0 ? x : x + y / 3) / 4 % 3;
        var c = band == 0 ? light : band == 1 ? body : dark;
        double n = MfNoise(seed, x, y) * 14;
        if ((tip == 0 ? x : x + y / 3) % 4 == 0) return MfMul(c, 0.78 + n / 200);
        if (tip == 0 && MfUnit(seed + 1, x, y / 6, 2) < 0.12) return MfMul(light, 1.0 + n / 200);
        return Rgb(c.R + n, c.G + n, c.B + n);
    }

    // ---------------- Pulver und Pasten ----------------

    /// <summary>Feines Pulver: Grundfarbe, etwas gröber gekörnt, dunkle und helle Körner.</summary>
    private static Texel MfPowder(int x, int y, (int R, int G, int B) baseC, (int R, int G, int B) darkC, (int R, int G, int B) lightC, int seed, double darkShare, double lightShare)
    {
        double u = MfUnit(seed, x / 2, y / 2, 2), v = MfNoise(seed + 1, x, y) * 10 + Fbm(seed + 2, x + 0.5, y + 0.5, 8) * 8;
        if (u < darkShare) return Rgb(darkC.R + v * 0.5, darkC.G + v * 0.5, darkC.B + v * 0.5);
        if (u > 1 - lightShare) return Rgb(lightC.R, lightC.G, lightC.B);
        return Rgb(baseC.R + v, baseC.G + v, baseC.B + v);
    }

    private static Texel MfWoodAsh(int x, int y)
    {
        double u = MfUnit(9401, x / 2, y / 2, 2), v = MfNoise(9402, x, y) * 12 + Fbm(9403, x + 0.5, y + 0.5, 8) * 10;
        if (u < 0.07) return Rgb(44, 40, 40);
        if (u < 0.15) return Rgb(104 + v, 100 + v, 98 + v);
        if (u > 0.92) return Rgb(196 + v, 192 + v, 186 + v);
        return Rgb(150 + v, 146 + v, 142 + v);
    }

    /// <summary>Pottasche: grobe, graue bis weißliche Kristallbrocken mit blauem Stich.</summary>
    private static Texel MfPotash(int x, int y)
    {
        var (_, _, _, dx, dy) = Facet(9411, x, y, 13);
        double v = System.Math.Clamp((-dx - dy) / 5, -1, 1) * 22 + MfNoise(9412, x, y) * 10;
        if (MfUnit(9413, x, y, 2) < 0.05) return Rgb(120, 126, 140);
        if (MfUnit(9414, x, y, 3) < 0.04) return Rgb(252, 252, 255);
        return Rgb(204 + v, 210 + v, 218 + v);
    }

    /// <summary>Dünger: dunkles, körniges Braun mit weißen Düngerkügelchen.</summary>
    private static Texel MfFertilizer(int x, int y)
    {
        double u = MfUnit(9421, x / 2, y / 2, 2), v = MfNoise(9422, x, y) * 12;
        if (u < 0.14) return Rgb(228 + v * 0.4, 222 + v * 0.4, 208 + v * 0.4);
        if (u < 0.34) return Rgb(122 + v, 92 + v, 62 + v);
        if (u > 0.9) return Rgb(44 + v * 0.5, 32 + v * 0.5, 26 + v * 0.5);
        return Rgb(78 + v, 58 + v, 44 + v);
    }

    /// <summary>Salpeter: weißlich mit gelbem Hauch, dazu feine, helle Nadeln.</summary>
    private static Texel MfSaltpeter(int x, int y)
    {
        double v = MfNoise(9431, x, y) * 8;
        if ((x - y + 64) % 7 == 0 && MfUnit(9432, (x + y) / 7, y / 4, 3) < 0.6) return Rgb(252, 252, 246);
        if (Fbm(9433, x + 0.5, y + 0.5, 8) > 0.3) return Rgb(218 + v, 204 + v, 134 + v);
        return Rgb(236 + v, 232 + v, 214 + v);
    }

    /// <summary>Mörtel: feuchtes Graubeige mit dunklen, nassen Stellen, Sandkörnern und Kellenstrichen.</summary>
    private static Texel MfMortar(int x, int y)
    {
        double v = MfNoise(9441, x, y) * 10;
        if (y % 9 == 4) v += 12;
        if (Fbm(9442, x + 0.5, y + 0.5, 8) > 0.15) return Rgb(126 + v, 120 + v, 110 + v);
        if (MfUnit(9443, x, y, 2) < 0.07) return Rgb(200 + v, 190 + v, 168 + v);
        return Rgb(158 + v, 152 + v, 140 + v);
    }

    /// <summary>Lehmputz: feuchter, brauner Lehm mit eingeknetetem Stroh in kurzen hellen Strichen.</summary>
    private static Texel MfDaub(int x, int y)
    {
        double v = MfNoise(9451, x, y) * 12 + Fbm(9452, x + 0.5, y + 0.5, 8) * 14;
        int run = x / 4;
        if (MfUnit(9453, run, y, 2) < 0.12) return Rgb(214 + v * 0.4, 184 + v * 0.4, 100 + v * 0.3);
        if (Fbm(9454, x + 0.5, y + 0.5, 16) > 0.3) return Rgb(104 + v, 72 + v, 46 + v);
        return Rgb(128 + v, 92 + v, 60 + v);
    }

    /// <summary>Tiermist: dunkelbraune Ballen mit Stroh und grünlichen Resten.</summary>
    private static Texel MfManure(int x, int y)
    {
        double v = MfNoise(9461, x, y) * 12 + Fbm(9462, x + 0.5, y + 0.5, 8) * 16;
        if (MfUnit(9463, x / 4, y, 2) < 0.09) return Rgb(196 + v * 0.4, 166 + v * 0.4, 84 + v * 0.3);
        if (MfUnit(9464, x / 2, y / 2, 3) < 0.06) return Rgb(94 + v * 0.5, 106 + v * 0.5, 50 + v * 0.4);
        if (MfUnit(9465, x / 2, y / 2, 4) < 0.22) return Rgb(54 + v, 38 + v, 26 + v);
        return Rgb(90 + v, 64 + v, 40 + v);
    }

    /// <summary>Verdorbenes: schleimiges Olivbraun mit grünem Schimmel.</summary>
    private static Texel MfRot(int x, int y)
    {
        double v = MfNoise(9471, x, y) * 12 + Fbm(9472, x + 0.5, y + 0.5, 8) * 18;
        if (MfUnit(9473, x / 2, y / 2, 2) < 0.07) return Rgb(176, 198, 150);
        if (Fbm(9474, x + 0.5, y + 0.5, 16) > 0.2) return Rgb(52 + v, 64 + v, 34 + v);
        if (MfUnit(9475, x, y, 3) < 0.05) return Rgb(132 + v, 140 + v, 72 + v);
        return Rgb(88 + v, 86 + v, 46 + v);
    }

    /// <summary>Stroh und trockenes Gras: senkrechte Halme in drei Gelbtönen.</summary>
    private static Texel MfStraw(int x, int y)
    {
        int k = (x + (int)(Value(9481, x, y, 16) * 1.5)) % 4;
        double n = MfNoise(9482, x, y / 3) * 14;
        var c = k == 0 ? (140, 118, 80) : k == 3 ? (198, 176, 128) : (182, 159, 111);
        return Rgb(c.Item1 + n, c.Item2 + n, c.Item3 + n);
    }

    /// <summary>Ziegelrot wie in der Ziegelmauer: gebrannter Lehm, körnig, mit dunklen Brennflecken und hellen Sandkörnern.</summary>
    private static Texel MfBrickRed(int x, int y)
    {
        double v = Fbm(9491, x + 0.5, y + 0.5, 8) * 14 + MfNoise(9492, x, y) * 14;
        double u = MfUnit(9493, x / 2, y / 2, 2);
        if (u < 0.13) return Rgb(116 + v * 0.5, 80 + v * 0.4, 62 + v * 0.3);
        if (u > 0.93) return Rgb(190 + v * 0.4, 134 + v * 0.4, 104 + v * 0.3);
        return Rgb(168 + v, 106 + v * 0.8, 80 + v * 0.6);
    }

    // ---------------- Fell, Leder, Federn, Holz ----------------

    /// <summary>Fell: braune Haare in kurzen senkrechten Strichen, hell und dunkel.</summary>
    private static Texel MfHideFur(int x, int y)
    {
        double u = MfUnit(9501, x, y / 3, 2), v = MfNoise(9502, x, y) * 10;
        if (u < 0.28) return Rgb(80 + v, 55 + v, 34 + v);
        if (u > 0.78) return Rgb(150 + v, 112 + v, 70 + v);
        return Rgb(112 + v, 80 + v, 50 + v);
    }

    /// <summary>Fleischseite: blassrosa, mit Adern, Fetthäuten und helleren Flecken.</summary>
    private static Texel MfHideFlesh(int x, int y)
    {
        double f = Fbm(9511, x + 0.5, y + 0.5, 8), v = MfNoise(9512, x, y) * 10;
        if (f > 0.45) return Rgb(226 + v, 198 + v, 176 + v);
        if (MfUnit(9513, x / 2, y / 2, 2) < 0.08 || f < -0.5) return Rgb(158 + v, 106 + v, 98 + v);
        return Rgb(202 + v, 156 + v, 144 + v);
    }

    /// <summary>Leder: warmes Hellbraun mit feinem Narbenbild und dunklen Poren.</summary>
    private static Texel MfLeather(int x, int y)
    {
        double v = Fbm(9521, x + 0.5, y + 0.5, 4) * 14;
        double u = MfUnit(9522, x / 2, y / 2, 2);
        if (u < 0.22) return Rgb(126 + v, 84 + v, 50 + v);
        if (u > 0.86) return Rgb(200 + v, 150 + v, 100 + v);
        return Rgb(168 + v, 118 + v, 72 + v);
    }

    /// <summary>Federfahne: weißgrau, mit feinen schrägen Ästen und einem grauen Streifen am Rand.</summary>
    private static Texel MfFeatherVane(int x, int y)
    {
        double v = MfNoise(9531, x, y) * 8;
        if ((x * 2 + y) % 5 == 0) return Rgb(206 + v, 206 + v, 216 + v);
        if (x % 12 < 3) return Rgb(182 + v, 184 + v, 196 + v);
        return Rgb(242 + v, 242 + v, 246 + v);
    }

    private static Texel MfFeatherShaft(int x, int y)
    {
        double v = MfNoise(9541, x, y) * 10;
        if (y % 6 == 0) return Rgb(196 + v, 182 + v, 146 + v);
        return Rgb(240 + v, 232 + v, 204 + v);
    }

    /// <summary>Rinde eines dünnen Asts: braun, mit dunklen Längsrissen und hellen Graten.</summary>
    private static Texel MfBark(int x, int y)
    {
        double v = MfNoise(9551, x, y) * 12;
        int wob = (int)(Value(9552, x, y, 16) * 2);
        if ((x + wob + 64) % 5 == 2 && MfUnit(9553, x, y / 5, 2) < 0.8) return Rgb(60 + v, 40 + v, 28 + v);
        if ((x + wob + 64) % 5 == 4 && MfUnit(9554, x, y / 3, 2) < 0.5) return Rgb(138 + v, 100 + v, 68 + v);
        if (MfUnit(9555, x, y, 3) < 0.03) return Rgb(186, 176, 150);
        return Rgb(98 + v, 68 + v, 46 + v);
    }

    private static Texel MfWaxCake(int x, int y)
    {
        double f = Fbm(9571, x + 0.5, y + 0.5, 8), v = MfNoise(9572, x, y) * 8;
        if (f > 0.3) return Rgb(200 + v, 138 + v, 30 + v);
        if (MfUnit(9573, x / 2, y / 2, 2) < 0.08) return Rgb(250 + v, 212 + v, 104 + v);
        return Rgb(230 + v, 170 + v, 50 + v);
    }

    /// <summary>Wabenmuster auf dem Wachskuchen: Zellen von 7 × 6 Bildpunkten, jede zweite Reihe versetzt, dunkle Wände.</summary>
    private static Texel MfWaxTop(int x, int y)
    {
        int row = y / 6;
        int sx = x + row % 2 * 3;
        double v = MfNoise(9581, x, y) * 6;
        if (sx % 7 == 0 || y % 6 == 0) return Rgb(176 + v, 118 + v, 24 + v);
        if (sx % 7 == 1 || y % 6 == 1) return Rgb(252 + v, 218 + v, 112 + v);
        return Rgb(234 + v, 176 + v, 54 + v);
    }

    /// <summary>Lose Fasern: lange, feine Fäden senkrecht, in drei Tönen.</summary>
    private static Texel MfFiber(int x, int y, (int R, int G, int B) baseC, (int R, int G, int B) darkC, (int R, int G, int B) lightC, int seed)
    {
        int k = (x + (int)(Value(seed, x, y, 8) * 2) + 64) % 3;
        double n = MfNoise(seed + 1, x, y / 4) * 12;
        var c = k == 0 ? darkC : k == 1 ? baseC : lightC;
        return Rgb(c.R + n, c.G + n, c.B + n);
    }

    private static Texel MfBambooCane(int x, int y)
    {
        double n = MfNoise(9601, x, y / 4) * 12;
        int k = x % 5;
        if (k == 0) return Rgb(108 + n, 128 + n, 50 + n);
        if (k == 1) return Rgb(196 + n, 206 + n, 114 + n);
        return Rgb(152 + n, 170 + n, 74 + n);
    }

    private static Texel MfBambooNode(int x, int y)
    {
        double n = MfNoise(9611, x, y) * 10;
        if (y % 8 is 3 or 4) return Rgb(70 + n, 82 + n, 32 + n);
        return Rgb(112 + n, 124 + n, 52 + n);
    }

    /// <summary>Segeltuch: grobes Gewebe (Kette und Schuss als Schachbrett) mit Nähten, die alle <paramref name="seam"/> Bildpunkte quer laufen.</summary>
    private static Texel MfCanvas(int x, int y, (int R, int G, int B) cloth, double contrast, int seam)
    {
        bool warp = ((x >> 1) + (y >> 1) & 1) == 0;
        bool high = warp ? (x & 1) == 0 : (y & 1) == 0;
        double k = 1 + (high ? 0.05 : -0.06) * contrast + MfNoise(9621, x, y) * 0.05;
        if (y % seam is 7 or 8 && (x / 2) % 3 != 2) k *= 0.74; // Naht aus Stichen
        if (Fbm(9622, x + 0.5, y + 0.5, 16) > 0.35) k *= 0.93;
        return Rgb(cloth.R * k, cloth.G * k, cloth.B * k);
    }
}
