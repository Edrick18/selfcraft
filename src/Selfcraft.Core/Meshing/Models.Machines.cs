using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Alles bewegt sich, Teil 3: Maschinen zeigen, wo die Kraft hineingeht. Der Körper weicht an der Anschlussseite um einige Pixel
/// zurück; dort sitzt ein Lager aus Eisen, durch das ein Wellenstummel mit Flansch und Klaue bis an die Blockkante reicht. Der Stummel
/// dreht im Zeichner mit dem Netz (<see cref="Spinning"/>), so sieht man an jeder Maschine, ob und wie sie angetrieben wird.
/// </summary>
public static partial class Models
{
    /// <summary>So weit weicht der Körper an der Anschlussseite mindestens zurück (Pixel).</summary>
    private const float StubDepth = 3.5f;

    /// <summary>Die eine Anschlussseite einer Maschine mit Wellenstummel, oder −1.</summary>
    public static int StubDir(ushort id)
    {
        if (PowerNet.BackDriven(id)) return PowerNet.FacingDir(Facings.Of(id));
        return Facings.Base(id) is BlockIds.Pump or BlockIds.Grabber ? 2 : -1;
    }

    private static IReadOnlyList<ModelBox>? MachineBlock(ushort id)
    {
        int dir = StubDir(id);
        if (dir < 0) return null;
        var def = BlockRegistry.Get(id);
        float[] lo = [def.Box.X0, def.Box.Y0, def.Box.Z0];
        float[] hi = [def.Box.X1, def.Box.Y1, def.Box.Z1];
        int axis = PowerNet.AxisOf(dir);
        bool plus = (dir & 1) == 0;
        float gap = plus ? 16 - hi[axis] : lo[axis];
        if (gap < StubDepth)
        {
            if (plus) hi[axis] = 16 - StubDepth;
            else lo[axis] = StubDepth;
        }
        // Teil 5: eigener Körper je Maschine; sonst ein Kasten, der an der Anschlussseite zurückweicht
        var list = MachineBody(id) is { } body
            ? body.Select(b => Lay(b, BodyDir(id))).ToList()
            : new List<ModelBox> { new(lo[0], lo[1], lo[2], hi[0], hi[1], hi[2], def.TileSide, TopTile: def.TileTop) };
        // Lager: viereckiger Ring aus Eisen um die Welle, 1 Pixel vor dem Körper
        float face = plus ? hi[axis] : lo[axis];
        float r0 = 1.75f, r1 = 3.75f;
        (float A, float B)[] ring = [(-r1, -r0), (r0, r1)];
        int u = (axis + 1) % 3, v = (axis + 2) % 3;
        foreach (var (a0, a1) in ring)
        {
            list.Add(Ring(axis, u, v, face, plus, 8 + a0, 8 + a1, 8 - r1, 8 + r1));
            list.Add(Ring(axis, u, v, face, plus, 8 - r0, 8 + r0, 8 + a0, 8 + a1));
        }
        return list;
    }

    /// <summary>
    /// Teil 5: Körper der Maschinen im lokalen Rahmen (Pixel ab Blockmitte, +Z zur Anschlussseite bzw. in Laufrichtung). Was sich
    /// bewegt, steht in <see cref="Driven"/>. Die Anschlussseite bleibt 3,5 Pixel frei für Lager und Wellenstummel.
    /// </summary>
    private static IReadOnlyList<ModelBox>? MachineBody(ushort id)
    {
        var def = BlockRegistry.Get(id);
        int side = def.TileSide, top = def.TileTop, iron = BlockRegistry.TileAnvilSide, ironTop = BlockRegistry.TileAnvilTop;
        int planks = BlockRegistry.TilePlanks;
        switch (Facings.Base(id))
        {
            case BlockIds.Sawmill:
                return ProcSawmillBody();
            case BlockIds.WireDrawer:
                return ProcWireBody();
            case BlockIds.Pump:
                return SteamPumpBody(); // Models.Steam: Auslauf zum Rohr in Blickrichtung (Schritt 6, Teil 4)
            case BlockIds.SteamEngine or BlockIds.SteamEngineLit:
                return SteamEngineBody(Facings.Base(id) == BlockIds.SteamEngineLit); // Models.Steam: mit Speisewasserstutzen (Schritt 6, Teil 4)
            case BlockIds.BlastFurnace or BlockIds.BlastFurnaceLit:
                // Hochofen-Weg B, Teil 2: Gebläse. Bretterbock, eiserner Windkasten mit Deckel, vorn die Düse bis an den Blockrand zum Herd
                return
                [
                    new(-6.5f, -8, -6.5f, 6.5f, -6, 4.5f, planks),
                    new(-5, -6, -5, 5, 3, 4, iron, ironTop),
                    new(-5.5f, 3, -5.5f, 5.5f, 4, 3.5f, planks),          // Deckel
                    new(-1.75f, -3.5f, -8, 1.75f, 0, -5, iron, ironTop),  // Düse
                ];
            case BlockIds.Grabber:
                // Schritt 6: Sockel und Säule des Arms; oben kommt die Welle von oben in die Säule, der Drehkranz mit dem Arm ist bewegt (Driven)
                return HandGrabberBody();
        }
        return null;
    }

    /// <summary>Teil 5: Modelle ohne Wellenstummel (Trichter, Rutsche, Blasebalg; das Förderband steht in Models.Band.cs), in Blockpixeln.</summary>
    private static IReadOnlyList<ModelBox>? HandlingBlock(ushort id)
    {
        var def = BlockRegistry.Get(id);
        ModelBox[] local;
        switch (Facings.Base(id))
        {
            case BlockIds.Chute:
                // Schritt 6: schräge Rinne; Boden, Gefälle und Maße in Models.Hand.cs (der Boden bleibt der erste Kasten)
                local = [.. HandChute(BodyDir(id))];
                break;
            case BlockIds.Hopper:
                local = [.. HandHopper()];
                break;
            case BlockIds.Bellows:
                // fester Teil: Bodenbrett, unterer Lederwulst und Düse (lokal +Z, zum Feuer); Leder und Deckbrett atmen im Drehteil-Zeichner (BellowsLid)
                local = CrudeBellowsBody(); // Models.Bellows
                break;
            default:
                return null;
        }
        int dir = BodyDir(id);
        return [.. local.Select(b => Lay(b, dir))];
    }

    /// <summary>Teil 5: der bewegte Teil des Blasebalgs (Leder und Deckbrett, Gelenk an der Düse), im lokalen Rahmen.</summary>
    public static readonly DrivenPart BellowsLid = CrudeBellowsLid(); // Models.Bellows

    private static ModelBox Ring(int axis, int u, int v, float face, bool plus, float u0, float u1, float v0, float v1)
    {
        float[] a = new float[3], b = new float[3];
        a[axis] = plus ? face : face - 1;
        b[axis] = plus ? face + 1 : face;
        a[u] = u0;
        b[u] = u1;
        a[v] = v0;
        b[v] = v1;
        return new ModelBox(a[0], a[1], a[2], b[0], b[1], b[2], BlockRegistry.TileAnvilSide);
    }

    /// <summary>Wellenstummel bis an die Blockkante: Welle, Flansch am Lager, Klaue am Ende (dreht mit dem Netz).</summary>
    private static IReadOnlyList<SpinPart>? MachineSpin(ushort id)
    {
        int dir = StubDir(id);
        if (dir < 0) return null;
        var def = BlockRegistry.Get(id);
        int axis = PowerNet.AxisOf(dir);
        bool plus = (dir & 1) == 0;
        float[] lo = [def.Box.X0, def.Box.Y0, def.Box.Z0];
        float[] hi = [def.Box.X1, def.Box.Y1, def.Box.Z1];
        float gap = System.Math.Max(StubDepth, plus ? 16 - hi[axis] : lo[axis]);
        float start = 8 - gap; // von der Blockmitte aus gezählt, +Z zeigt zur Anschlussseite
        int axle = BlockRegistry.TileAxle, end = BlockRegistry.TileLogTop, iron = BlockRegistry.TileAnvilSide;
        ModelBox[] boxes =
        [
            new(-1.5f, -1.5f, start - 0.5f, 1.5f, 1.5f, 8, axle, end),
            new(-3, -3, start + 1.1f, 3, 3, start + 1.9f, iron),
            new ModelBox(-3, -3, start + 1.1f, 3, 3, start + 1.9f, iron).Spun(45),
            new(-2.6f, -0.8f, 7, 2.6f, 0.8f, 8, axle, end),
        ];
        return [new SpinPart(boxes, dir)];
    }
}
