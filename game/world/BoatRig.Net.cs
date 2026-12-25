using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;
using Selfcraft.Game.World;

namespace Selfcraft.Game;

/// <summary>
/// Das Schleppnetz am Fischkutter. Gerafft hängt es im Galgen; ausgelegt zieht es hinter dem Heck her, am Ende der Sack, der sich mit dem Fang bläht.
/// Beim Einholen zieht die Winde ihn heran, hebt ihn triefend über das Heck, und er hängt am Galgen, bis der Fang im Laderaum ist. Wie lange das dauert,
/// rechnet <see cref="BoatNet.WinchSeconds"/> für Spiel und Server gleich.
/// </summary>
public sealed partial class BoatRig
{
    /// <summary>Unter diesem Anteil des Wegs ist das Netz aus dem Wasser und schwebt zwischen Heck und Galgen.</summary>
    private const float NetLifts = 0.4f;

    /// <summary>Ist das Netz ganz herangezogen, ist der Trichter noch so lang und so breit (Anteil).</summary>
    private const float NetShort = 0.3f, NetNarrow = 0.6f;

    /// <summary>
    /// Hebt die Winde den Sack, wird der Trichter ein Bündel zwischen ihm und dem Galgen: so schmal (Anteil), und so weit hängt es durch, leer und voll
    /// (Blöcke). Vom gerafften Vorhang sieht man im Galgen solange noch so viel.
    /// </summary>
    private const float NetBundle = 0.1f, SagEmpty = 0.12f, SagFull = 0.24f, NetBunch = 0.14f;

    /// <summary>Ein voller Sack zieht im Wasser nach unten (Bogenmaß), und sein Gewicht macht ihn in der Luft länger (Anteil).</summary>
    private const float Droop = 0.34f, Stretch = 0.12f;

    /// <summary>So schnell dreht die Trommel beim Fieren und beim Einholen (Bogenmaß je Sekunde).</summary>
    private const float WinchOut = 8, WinchIn = 5;

    /// <summary>So lange tropft ein Netz nach, und so lange schlagen die Fische darin (Sekunden).</summary>
    private const float NetDries = 14, FishTire = 22;

    /// <summary>Leer ist der Sack so schmal und so kurz, voll so dick (Anteile der gebauten Form).</summary>
    private const float BagSlim = 0.36f, BagShort = 0.86f, BagFat = 1.12f;

    private float _drape = 1, _catch, _netWet, _netAlive, _netDrips, _winchFor = 1;
    private bool _outboard;
    private readonly List<(MultiMesh Fish, Transform3D[] Places)> _netFish = new();
    private readonly List<MultiMeshInstance3D> _netFishNodes = new();
    private MeshInstance3D? _bag;
    private int _netShown = -1;

    private void Trawl(in BoatLook look, float dt)
    {
        if (!_movers.TryGetValue(BoatMover.NetHeap, out var heap)) return;
        if (_bag is null) RigNet();
        var bag = _bag!;
        bool outboard = (look.Flags & BoatFlags.Net) != 0, done = look.Step >= Def.Steps.Length;
        if (_first) (_net, _catch, _drape) = (outboard ? 1 : 0, look.Load, outboard || look.Load > 0 ? 0 : 1);
        else if (outboard != _outboard) _winchFor = (float)BoatNet.WinchSeconds(outboard, look.Load);
        _outboard = outboard;
        float before = _net, t = (float)_time;
        _net = Mathf.MoveToward(_net, outboard ? 1 : 0, dt / _winchFor);
        _winch = (_winch + (_net > before ? -WinchOut : _net < before ? WinchIn : 0) * dt) % MathF.Tau;
        _movers[BoatMover.Winch].Basis = new Basis(Vector3.Right, _winch);
        _catch = Mathf.MoveToward(_catch, look.Load, dt * (look.Load < _catch ? 1.1f : 0.5f));
        _drape = Mathf.MoveToward(_drape, _net <= 0 && _catch <= 0.005f ? 1 : 0, dt / 0.6f);

        // gerafft: das leere Netz im Galgen
        var aboard = _movers[BoatMover.NetAboard];
        aboard.Visible = _net < NetLifts / 2;
        aboard.Basis = new Basis(Vector3.Right, 0.03f * MathF.Sin(t * 1.3f)) * Basis.FromScale(new Vector3(1, Mathf.Lerp(NetBunch, 1, Smooth(_drape)), 1));

        // im Wasser: Bei Fahrt gestreckt, im Stand sackt es, in Kurven schwenkt es aus; über Grund ruckt es
        var net = _movers[BoatMover.NetOut];
        float pull = Math.Clamp(_speed / (float)Def.Speed * 2.5f, 0, 1), far = Smooth((_net - NetLifts) / (1 - NetLifts));
        float jolt = (look.Flags & BoatFlags.NetGround) != 0 ? pull * 0.035f * MathF.Sin(t * 11) * MathF.Sin(t * 3.7f) : 0;
        var sway = new Basis(Vector3.Up, (0.25f * _rudder * pull + 0.03f * MathF.Sin(t * 0.9f)) * far)
            * new Basis(Vector3.Right, ((1 - pull) * 0.3f + 0.015f * MathF.Sin(t * 1.4f) + jolt) * far);
        // der Sack: am Ende des Trichters, dann im Bogen über das Heck an den Galgen
        bool shown = done && _drape < 1;
        var hang = Px(_form.Pivot(BoatMover.NetHeap));
        float over = Smooth(1 - _net / NetLifts), knot = (float)Def.Draft + Models.NetKnot / 16;
        var trail = net.Position + sway * new Vector3(0, knot - net.Position.Y, (Models.NetTail - Models.NetLap) / 16 * Mathf.Lerp(NetShort, 1, far));
        var above = new Vector3(0, hang.Y + 0.1f, trail.Z + 0.2f);
        var at = trail.Lerp(above, over).Lerp(above.Lerp(hang, over), over);
        float swell = MathF.Sqrt(_catch), here = 1 - Smooth(_drape);
        float swing = over * (0.05f * MathF.Sin(t * 1.9f) + (_net > 0 ? 0.08f * MathF.Sin(t * 2.7f) : 0));
        var turn = sway * new Basis(Vector3.Right, -(MathF.PI / 2 - Droop * swell) * (1 - Smooth(over * 1.5f)) + swing - _pitch * over) * new Basis(Vector3.Back, (0.04f * MathF.Sin(t * 1.4f + 1) - _roll) * over);
        // im Wasser atmet er mit der Strömung, in der Luft zieht ihn das Gewicht in die Länge und federt nach
        float breath = 1 + 0.03f * MathF.Sin(t * 2.3f) * pull * far, heavy = 1 + (Stretch + 0.015f * MathF.Sin(t * 3.4f)) * swell * over;
        float fat = Mathf.Lerp(BagSlim, BagFat, swell) / MathF.Sqrt(heavy);
        var size = new Vector3(fat * breath, Mathf.Lerp(BagShort, 1, swell) * heavy, fat / breath) * Math.Max(here, 0.05f);
        var pose = new Transform3D(turn, at);
        Bundle(net, sway, at, far, over, Mathf.Lerp(SagEmpty, SagFull, swell));
        net.Visible = shown;
        net.Basis *= Basis.FromScale(Vector3.One * Math.Max(here, 0.05f));
        bag.Visible = shown;
        bag.Transform = pose * new Transform3D(Basis.FromScale(size), Vector3.Zero);
        heap.Transform = bag.Transform;
        var line = _movers[BoatMover.NetLine];
        line.Visible = shown && over > 0;
        var from = hang + new Vector3(0, Models.NetHoist / 16, 0);
        var way = at - turn.Y * 0.1f - from; // bis in den Hals hinein
        float len = Math.Max(way.Length(), 0.02f);
        var z = way / len;
        var x = (MathF.Abs(z.Y) > 0.99f ? Vector3.Right : Vector3.Up.Cross(z)).Normalized();
        line.Transform = new Transform3D(new Basis(x, z.Cross(x), z * len), from);

        bool dips = _net > NetLifts * 0.8f;
        _netWet = _first ? 0 : dips ? 1 : MathF.Max(0, _netWet - dt / NetDries);
        _netAlive = _first ? 0 : dips ? 1 : MathF.Max(0, _netAlive - dt / FishTire);
        ShowFish(heap, pose, size, shown, dips ? 0 : _netAlive, t);
        Drip(bag.Transform, shown && !dips, before > NetLifts * 0.8f != dips, dt);
    }

    /// <summary>
    /// Der Trichter zwischen Galgen und Sack. Zwei Stellen bestimmen seine Lage: die Mitte seiner Öffnung und der Hals des Sacks. Im Wasser liegen sie, wo
    /// er gebaut ist; wird der Sack gehoben, rückt die Öffnung auf den halben Weg und hängt durch, und alles dazwischen wird zum Bündel.
    /// </summary>
    private void Bundle(MeshInstance3D net, in Basis sway, Vector3 neck, float far, float over, float sag)
    {
        float along = Mathf.Lerp(NetShort, 1, far), water = (float)Def.Draft - net.Position.Y;
        var (mouth, tail) = (new Vector2(water, Models.NetMouth / 16), new Vector2(water + Models.NetKnot / 16, (Models.NetTail - Models.NetLap) / 16)); // Höhe, Länge
        var end = neck - net.Position;
        over = Smooth(over * 1.6f);
        var open = (sway * new Vector3(0, mouth.X, mouth.Y * along)).Lerp(end * 0.5f + Vector3.Down * sag, over);
        float det = mouth.X * tail.Y - mouth.Y * tail.X;
        net.Basis = new Basis(sway.X * Mathf.Lerp(Mathf.Lerp(NetNarrow, 1, far), NetBundle, over), (open * tail.Y - end * mouth.Y) / det, (end * mouth.X - open * tail.X) / det);
    }

    private static Vector3 Px(System.Numerics.Vector3 v) => new Vector3(v.X, v.Y, v.Z) / 16;

    // ---------------- Fische ----------------

    /// <summary>Fische im Netz, die man einzeln sieht: wie viele, wie lang im vollen Sack (Pixel), und ab hier (Pixel unter dem Hals) liegen welche.</summary>
    private static readonly (FishKind Kind, int Count, float Long, int Seed)[] NetFish = [(FishKind.Herring, 40, 9.5f, 3), (FishKind.Cod, 6, 11, 11)];
    private const float FishFrom = -6.5f;

    /// <summary>So viele liegen oben auf dem Haufen, solange der Sack dort breit genug ist (Pixel).</summary>
    private const int FishOnTop = 5;
    private const float TopWide = 4.4f;

    /// <summary>
    /// Die Fische an den Maschen, von unten nach oben gestapelt, gleichmäßig über die Fläche des Sacks. Jeder liegt mit der Flanke außen, ein wenig anders
    /// und schräg: Hier schaut ein Schwanz durch das Netz, dort ein Kopf.
    /// </summary>
    private void RigNet()
    {
        _body.AddChild(_bag = new MeshInstance3D { Mesh = _bagMesh ??= BlockMaterials.BoatMesh(Models.CodEndMesh()), Visible = false });
        var shape = Models.CodEndShape;
        var area = new float[shape.Length]; // Fläche vom Boden bis zu dieser Stelle des Umrisses
        for (int i = shape.Length - 2; i >= 0; i--)
            area[i] = area[i + 1] + (shape[i].Y > FishFrom ? 0 : (shape[i].R + shape[i + 1].R) * new Vector2(shape[i].R - shape[i + 1].R, shape[i].Y - shape[i + 1].Y).Length());
        foreach (var (kind, count, size, seed) in NetFish)
        {
            var places = new Transform3D[count];
            var rng = new Random(seed);
            float Roll() => (float)rng.NextDouble() * 2 - 1;
            var mesh = FishMesh(kind);
            float scale = size / 16 / mesh.GetAabb().Size.X;
            for (int i = 0; i < count; i++)
            {
                float reach = area[0] * (i + 0.5f) / count, a = i * 2.39996f + Roll() * 0.3f;
                int k = shape.Length - 2;
                while (k > 0 && area[k] < reach) k--;
                var (top, low) = (shape[k], shape[k + 1]);
                float f = (reach - area[k + 1]) / MathF.Max(area[k] - area[k + 1], 0.001f), fall = top.Y - low.Y;
                var outward = new Vector3(MathF.Sin(a) * fall, low.R - top.R, MathF.Cos(a) * fall).Normalized();
                var level = new Vector3(MathF.Cos(a), 0, -MathF.Sin(a));
                var along = new Basis(outward, Roll() * 0.9f + (rng.Next(2) == 0 ? MathF.PI : 0)) * level;
                var lie = new Basis(outward.Cross(along), Roll() * 0.22f) * new Basis(along, outward.Cross(along), outward);
                float r = Mathf.Lerp(low.R, top.R, f) - 0.9f + Roll() * 0.35f;
                places[i] = new Transform3D(lie * Basis.FromScale(Vector3.One * scale), new Vector3(MathF.Sin(a) * r, Mathf.Lerp(low.Y, top.Y, f), MathF.Cos(a) * r));
            }
            var fish = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = mesh, InstanceCount = count + FishOnTop, VisibleInstanceCount = 0 };
            var node = new MultiMeshInstance3D { Multimesh = fish };
            _body.AddChild(node);
            _netFishNodes.Add(node);
            _netFish.Add((fish, places));
        }
        LightNet(_sky, _block);
    }

    private void LightNet(int sky, int block)
    {
        if (_bag is not null) ItemMeshes.SetLight(_bag, sky, block);
        foreach (var node in _netFishNodes) ItemMeshes.SetLight(node, sky, block);
    }

    private static readonly Dictionary<FishKind, ArrayMesh> FishShapes = new();
    private static readonly Dictionary<int, ArrayMesh> HeapShapes = new();
    private static ArrayMesh? _bagMesh;

    /// <summary>Der Haufen aus so vielen Lagen, vom Boden an.</summary>
    private ArrayMesh HeapMesh(int layers)
    {
        if (HeapShapes.TryGetValue(layers, out var mesh)) return mesh;
        var data = new MeshData();
        Models.Emit(data, _form.Boxes(BoatMover.NetHeap).TakeLast(layers * Models.HeapBoxes).ToList(), 0, 0, 0, 1, 0);
        return HeapShapes[layers] = BlockMaterials.BoatMesh(data);
    }

    /// <summary>Der ganze Fisch wie als Gegenstand, um seine Mitte.</summary>
    private static ArrayMesh FishMesh(FishKind kind)
    {
        if (FishShapes.TryGetValue(kind, out var mesh)) return mesh;
        var data = new MeshData();
        Models.Emit(data, Models.ModernItem(Fishes.ItemOf(kind)), -0.5f, -0.5f, -0.5f, 1, 0);
        return FishShapes[kind] = BlockMaterials.BoatMesh(data);
    }

    /// <summary>Haufen und Fische so hoch, wie das Netz voll ist; frisch aus dem Wasser schlagen sie noch.</summary>
    private void ShowFish(MeshInstance3D heap, in Transform3D bag, Vector3 size, bool shown, float alive, float t)
    {
        const int steps = 40;
        var shape = Models.CodEndShape;
        int most = shape.Length - 1 - Models.HeapFrom, level = shown ? (int)MathF.Ceiling(_catch * steps) : 0;
        int layers = level == 0 ? 0 : Math.Clamp((int)MathF.Ceiling(MathF.Pow((float)level / steps, 0.7f) * most), 1, most);
        bool still = level == _netShown && alive <= 0;
        heap.Visible = layers > 0;
        if (level != _netShown && layers > 0) heap.Mesh = HeapMesh(layers);
        _netShown = level;
        var (top, room) = shape[shape.Length - 1 - layers];
        for (int k = 0; k < _netFish.Count; k++)
        {
            var (fish, places) = _netFish[k];
            var node = _netFishNodes[k];
            node.Visible = level > 0;
            if (level == 0) continue;
            node.Transform = bag;
            if (still) continue;
            // sie werden nicht kleiner, wenn der Sack schmal ist: Dann liegen sie weiter innen
            float wide = MathF.Max(0.1f, size.X - (BagFat - size.X) * 0.3f);
            int count = 0;
            for (; count < places.Length && places[count].Origin.Y < top; count++)
            {
                var p = places[count];
                fish.SetInstanceTransform(count, new Transform3D(Flap(p.Basis.Z, count) * p.Basis, new Vector3(p.Origin.X * wide, p.Origin.Y * size.Y, p.Origin.Z * wide) / 16));
            }
            if (k == 0 && room * size.X > TopWide)
                for (int i = 0; i < FishOnTop; i++, count++)
                {
                    float a = i * MathF.Tau / FishOnTop + 0.4f, r = (room * wide - TopWide) * 0.6f;
                    var lie = new Basis(Vector3.Up, a * 1.7f) * new Basis(Vector3.Right, -MathF.PI / 2 + 0.12f * (i - 2)); // die Flanke nach oben
                    fish.SetInstanceTransform(count, new Transform3D(Flap(Vector3.Up, count) * lie * Basis.FromScale(Vector3.One * places[0].Basis.X.Length()),
                        new Vector3(MathF.Sin(a) * r, (top + 0.4f + i * 0.25f) * size.Y, MathF.Cos(a) * r) / 16));
                }
            fish.VisibleInstanceCount = count;
        }

        Basis Flap(Vector3 axis, int i) => alive <= 0 ? Basis.Identity
            : new Basis(axis.Normalized(), alive * 0.4f * MathF.Sin(t * (13 + i % 5) + i * 1.7f) * MathF.Max(0, MathF.Sin(t * (0.9f + i % 3 * 0.3f) + i * 2.1f)));
    }

    // ---------------- Wasser ----------------

    /// <summary>Wasser läuft aus dem Sack, solange er nass ist; wo er durch die Fläche geht, spritzt es.</summary>
    private void Drip(in Transform3D bag, bool hangs, bool breaks, float dt)
    {
        if (_netWet <= 0 || ParticleRenderer.Boats is not { } drops || !Node.IsInsideTree()) return;
        var g = Node.GlobalTransform * _body.Transform;
        var light = ((byte)_sky, (byte)_block);
        if (breaks && !_first) drops.NetBreaks(g * (bag * new Vector3(0, -0.6f, 0)), light);
        if (!hangs) return;
        _netDrips += dt * _netWet * _netWet * (30 + 70 * _catch);
        for (; _netDrips >= 1; _netDrips--) drops.NetDrip(g * bag, light);
    }
}
