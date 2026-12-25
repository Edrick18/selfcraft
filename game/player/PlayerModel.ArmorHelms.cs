using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Selfcraft.Core.Items;
using Selfcraft.Game.World;

namespace Selfcraft.Game.Player;

/// <summary>
/// Die Helme der übrigen Bauarten (Schuppenhelm, Lamellenhelm, Brigantinenkappe), das Visier und die Helmzier. Alle Maße wie bei den
/// Plattenhelmen in den Maßen des Kopfes (um <see cref="HeadRise"/> gehoben).
/// </summary>
internal static partial class PlayerShapes
{
    private static readonly Color CrestCloth = new(0.72f, 0.09f, 0.07f); // mit Krapp gefärbtes Leinen der Helmzier
    private static readonly Color CrestStripe = new(0.92f, 0.87f, 0.72f);
    private static readonly Color BoneWhite = new(0.9f, 0.85f, 0.68f);

    // ---------------- Helme ----------------

    /// <summary>Wangen, Ohren und Nacken: eine Wand rund um den Kopf, vorn bis an die Wangen, außen weiter als die Kettenhaube darunter.</summary>
    private const float GuardOut = 0.223f;

    /// <summary>Schuppenhelm: runde Kappe und Nackenschutz aus Schuppen, die Wangen hängen davor, das Gesicht bleibt frei.</summary>
    private static Ring[] ScaleHelm(Builder b, ToolMaterial m)
    {
        var c = FormColor(m);
        var dark = Gaps(m);
        float grain = FormGrain(m);
        var none = FigurePattern.None;
        var crown = Dome(Hug(1.766f, 0.21f, 0.202f, 0.207f) with { Cut = 0.1f, FrontCut = 0.1f }, 1.946f, 2.4f);
        b.Round(dark, grain, none, crown);
        for (int row = 0; row < 3; row++) // die oberste Reihe besteht aus wenigen großen Schuppen
            RoundScales(b, y => Slice(crown, y), 0, 16, row < 2 ? 1 : 2, m, 1.77f + row * 0.05f, 0.05f, row);
        b.Round(c, grain, none, [.. Slice(crown, 1.918f, 1.946f).Select(r => r.Grow(0.008f).AtHeight(r.Y + 0.004f))]);
        b.Round(c.Lightened(0.25f), 0.2f, none, Circle(1.946f, 0.018f), Circle(1.958f, 0.03f), Circle(1.972f, 0.03f), Circle(1.984f, 0.014f)); // Knauf
        Browband(b, c.Lightened(0.12f), grain);
        Curtain(b, dark, grain, FigurePattern.None, 1.574f);
        float open = Guard(0).FrontAt(0.158f);
        for (int row = 0; row < 2; row++) RoundScales(b, Guard, open, 16 - open, 1, m, 1.558f + row * 0.096f, 0.096f, row);
        return crown;
    }

    /// <summary>Lamellenhelm: spitze Haube aus stehenden Plättchen in zwei Kränzen, Nackenschutz und Wangen aus geschnürten Reihen.</summary>
    private static Ring[] LamellarHelm(Builder b, ToolMaterial m)
    {
        var c = FormColor(m);
        var dark = Gaps(m);
        float grain = FormGrain(m);
        var lace = Lacing(m);
        var none = FigurePattern.None;
        Ring[] crown =
        [
            Hug(1.766f, 0.209f, 0.202f, 0.206f) with { Cut = 0.1f, FrontCut = 0.1f }, new(1.82f, 0.2f, 0.194f, 0.198f, 0.112f),
            new(1.876f, 0.172f, 0.168f, 0.17f, 0.116f), Circle(1.93f, 0.122f), Circle(1.966f, 0.064f), Circle(1.982f, 0.036f),
        ];
        b.Round(dark, grain, none, crown);
        RoundLamellae(b, y => Slice(crown, y), 0, 16, 1, m, 1.772f, 0.104f);
        RoundLamellae(b, y => Slice(crown, y), 0, 16, 1, m, 1.88f, 0.062f);
        b.Round(c, grain, none, Circle(1.936f, 0.124f), Circle(1.948f, 0.114f), Circle(1.972f, 0.068f), Circle(1.99f, 0.04f));
        b.Round(c.Lightened(0.25f), 0.2f, none, Circle(1.984f, 0.034f), Circle(1.998f, 0.026f), Circle(2.012f, 0.013f), Circle(2.05f, 0.004f)); // Spitze
        Browband(b, Leather, 0.6f); // verschnürt
        var brow = Hug(1.757f, 0.2275f, 0.2175f, 0.2275f);
        foreach (float u in Spread(brow, 16)) b.Knob(brow, u, 0.012f, 0.02f, 0.005f, lace, 0.4f);
        Curtain(b, dark, grain, none, 1.57f);
        float open = Guard(0).FrontAt(0.158f);
        RoundLamellae(b, Guard, open, 16 - open, 1, m, 1.57f, 0.17f);
        return crown;
    }

    /// <summary>Brigantinenkappe: mit gefärbtem Leinen bezogen und vernietet, Reif und Spangen aus dem Metall, Wangen und Nacken aus Stoff.</summary>
    private static Ring[] BrigandineCap(Builder b, ToolMaterial m)
    {
        var c = FormColor(m);
        float grain = FormGrain(m);
        var (trim, trimGrain) = Edging(m);
        var none = FigurePattern.None;
        var crown = Dome(Hug(1.766f, 0.211f, 0.203f, 0.208f), 1.95f);
        b.Round(DyedCloth, 1, none, crown);
        Browband(b, c, grain);
        Ridge(b, crown, 0.02f, 0.006f, c, grain); // Spange über den Scheitel
        b.Round(c.Lightened(0.22f), 0.2f, none, Circle(1.95f, 0.036f), Circle(1.964f, 0.04f), Circle(1.976f, 0.026f), Circle(1.982f, 0.01f)); // Knopf
        foreach (var (y, count) in new[] { (1.822f, 16), (1.888f, 12) })
        {
            var on = Slice(crown, y);
            foreach (float u in Spread(on, count)) RivetsOn(b, on, u, m);
        }

        Curtain(b, DyedCloth.Darkened(0.04f), 1, none, 1.566f); // Wangen, Ohren und Nacken in einem Stück
        var guard = Guard(0);
        float open = guard.FrontAt(0.157f);
        b.Wrap(open, 16 - open, 0.005f, 0.06f, trim, trimGrain, none, guard.AtHeight(1.552f), guard.AtHeight(1.574f));
        foreach (float y in new[] { 1.62f, 1.69f })
            foreach (float u in Spread(guard, 20))
                if (u > open + 0.3f && u < 16 - open - 0.3f) RivetsOn(b, guard.AtHeight(y), u, m);
        return crown;
    }

    /// <summary>Der Umriss von Wangen- und Nackenschutz.</summary>
    private static Ring Guard(float y) => Hug(y, GuardOut, 0.19f, GuardOut);

    /// <summary>Wangen, Ohren und Nacken: eine Wand um den Kopf, vorn bleibt das Gesicht frei.</summary>
    private static void Curtain(Builder b, Color color, float grain, FigurePattern pattern, float bottom)
    {
        float open = Guard(0).FrontAt(0.158f);
        b.Wrap(open, 16 - open, 0, 0.05f, color, grain, pattern, Guard(bottom), Guard(1.752f));
    }

    /// <summary>Stirnreif, weiter als die Kettenhaube darunter; oben und unten leicht gerundet.</summary>
    private static void Browband(Builder b, Color color, float grain)
    {
        var brow = Hug(0, GuardOut + 0.0045f, 0.2175f, GuardOut + 0.0045f);
        b.Round(color, grain, FigurePattern.None, brow.Grow(-0.003f).AtHeight(1.739f), brow.AtHeight(1.744f), brow.AtHeight(1.77f), brow.Grow(-0.004f).AtHeight(1.775f));
    }

    /// <summary>
    /// Eine Reihe Schuppen um einen runden Umriss, je <paramref name="step"/> Orte breit; jede zweite Reihe (<paramref name="row"/>) um eine
    /// halbe versetzt. Färbung und Spitzen wie bei <see cref="Scales"/>.
    /// </summary>
    private static void RoundScales(Builder b, Func<float, Ring> at, float from, float to, float step, ToolMaterial m, float bottom, float pitch, int row)
    {
        var c = FormColor(m);
        float grain = FormGrain(m);
        var none = FigurePattern.None;
        Ring tip = at(bottom), root = at(bottom + ScaleTip), top = at(bottom + pitch + ScaleTip * 0.6f), low = at(bottom + ScaleTip + 0.008f);
        foreach (var (a, z, k) in Around(from, to, step, row % 2 == 1))
        {
            int n = (row * 5 + k * 3) % 11;
            var body = m.Style switch
            {
                ToolStyle.Hammered => n % 3 == 0 ? c.Darkened(0.1f) : c,
                ToolStyle.Cast => n % 3 == 0 ? c.Darkened(0.07f) : c,
                ToolStyle.Forged => n % 2 == 0 ? c.Darkened(0.1f) : c,
                _ => n % 4 == 0 ? c.Lightened(0.14f) : c,
            };
            var edge = body.Lightened(m.Style == ToolStyle.Forged ? 0.1f : 0.14f);
            if (m.Style == ToolStyle.Hammered && n == 4) edge = c.Lerp(Verdigris, 0.55f);
            else if (m.Style == ToolStyle.Forged && n == 4) edge = c.Lerp(Rust, 0.6f);
            float gap = 0.045f * step, w = z - a;
            b.Wrap(a + gap, z - gap, 0.005f, 0.006f, body, grain, none, root, top);
            b.Wrap(a + gap + w * 0.13f, z - gap - w * 0.13f, 0.01f, 0.004f, edge, grain, none, tip, low);
        }
    }

    /// <summary>Eine Reihe stehender Lamellen um einen runden Umriss mit der Schnur darüber, Färbung wie bei <see cref="Lamellae"/>.</summary>
    private static void RoundLamellae(Builder b, Func<float, Ring> at, float from, float to, float step, ToolMaterial m, float bottom, float tall)
    {
        var c = FormColor(m);
        float grain = FormGrain(m), cord = bottom + tall * 0.66f;
        var lace = Lacing(m);
        var none = FigurePattern.None;
        Ring low = at(bottom), mid = at(bottom + tall / 2), high = at(bottom + tall);
        foreach (var (a, z, k) in Around(from, to, step, false))
        {
            var plate = m.Style switch
            {
                ToolStyle.Hammered => k % 5 == 2 ? c.Lerp(Verdigris, 0.4f) : k % 2 == 0 ? c : c.Darkened(0.1f),
                ToolStyle.Forged => (k * 3 + (int)(bottom * 40)) % 9 == 0 ? c.Lerp(Rust, 0.5f) : k % 2 == 0 ? c : c.Darkened(0.08f),
                _ => k % 2 == 0 ? c : c.Darkened(0.08f),
            };
            b.Wrap(a + 0.05f, z - 0.05f, 0.006f, 0.006f, plate, grain, none, low, mid, high);
        }
        if (to - from >= 16) b.Round(lace, 0.4f, none, at(cord).Grow(0.0095f), at(cord + 0.011f).Grow(0.0095f));
        else b.Wrap(from + 0.04f, to - 0.04f, 0.0095f, 0.004f, lace, 0.4f, none, at(cord), at(cord + 0.011f));
    }

    /// <summary>Teilt die Orte von <paramref name="from"/> bis <paramref name="to"/> in Felder; rundum geht es ohne Lücke weiter, sonst enden versetzte Reihen in halben Feldern.</summary>
    private static IEnumerable<(float From, float To, int K)> Around(float from, float to, float step, bool offset)
    {
        bool closed = to - from >= 16;
        int n = (int)MathF.Round((to - from) / step);
        float w = (to - from) / n, shift = offset ? w / 2 : 0;
        for (int i = 0; i < n + (closed || !offset ? 0 : 1); i++)
        {
            float a = from + i * w - shift, z = a + w;
            yield return closed ? (a, z, i) : (MathF.Max(from, a), MathF.Min(to, z), i);
        }
    }

    /// <summary>Nietköpfe auf einem runden Umriss, je Metall gruppiert wie bei <see cref="Rivets"/>.</summary>
    private static void RivetsOn(Builder b, Ring on, float u, ToolMaterial m)
    {
        var c = FormColor(m).Lightened(m.Style == ToolStyle.Forged ? 0.34f : 0.24f);
        int k = (int)MathF.Floor(u);
        float across = 1 / on.At(k).DistanceTo(on.At(k + 1)); // so viele Orte ist eine Einheit breit
        void Head(float dx, float dy, float half) => b.Knob(on.AtHeight(on.Y + dy), u + dx * across, half, half * 2, 0.007f, c);
        switch (m.Style)
        {
            case ToolStyle.Hammered: Head(0, 0, 0.0155f); break;
            case ToolStyle.Cast: Head(0, 0, 0.0125f); break;
            case ToolStyle.Forged: Head(-0.0125f, 0, 0.0095f); Head(0.0125f, 0, 0.0095f); break;
            default: Head(0, 0.0105f, 0.0092f); Head(0, -0.0105f, 0.0092f); break;
        }
    }

    // ---------------- Visier ----------------

    /// <summary>
    /// Das Visier: ein gewölbter Gesichtsschutz, an zwei Drehnieten an den Schläfen aufgehängt; davor sitzt er bei jedem Helm.
    /// Je Metall anders getrieben, immer mit Schlitzen.
    /// </summary>
    private static void Visor(Builder b, ToolMaterial m)
    {
        var c = FormColor(m);
        float grain = FormGrain(m);
        var light = c.Lightened(0.24f);
        var dark = c.Darkened(0.3f);
        var none = FigurePattern.None;
        const float front = -0.25f, wide = 2.45f; // bis zu diesem Ort reicht die Platte um die Wangen
        var face = new Ring(0, 0.238f, 0.25f, 0.1f, 0.05f, 0.105f);
        // die Platte: unten zum Kinn hin eingezogen
        void Plate(float bottom, float top) => b.Wrap(-wide, wide, 0, 0.026f, c, grain, none,
            face.Grow(-0.016f).AtHeight(bottom), face.Grow(-0.004f).AtHeight(bottom + 0.03f), face.AtHeight(bottom + 0.07f), face.AtHeight(top));
        void On(float x0, float x1, float y0, float y1, float lift, Color color, float g = 0, float sunk = 0.006f) =>
            Panel(b, face, x0, x1, y0, y1, lift, color, g, sunk);

        // Bügel und Drehnieten an den Schläfen
        float hinge = face.SideAt(-0.095f);
        b.Wraps(1.8f, hinge, -0.004f, 0.02f, dark, grain, none, face.AtHeight(1.71f), face.AtHeight(1.742f));
        b.Both(0.212f, 0.2465f, 1.698f, 1.754f, -0.136f, -0.082f, c, grain);
        b.Both(0.24f, 0.254f, 1.714f, 1.738f, -0.121f, -0.097f, light.Lightened(0.15f), 0);
        b.Wrap(-wide, wide, 0.007f, 0.026f, dark, grain, none, face.AtHeight(1.708f), face.AtHeight(1.748f)); // Stirnleiste

        switch (m.Style)
        {
            case ToolStyle.Hammered: // eine getriebene Platte mit Atemlöchern
                Plate(1.492f, 1.712f);
                b.Round(c.Lightened(0.08f), grain, none, // Buckel vor dem Mund
                    new Ring(1.522f, 0.07f, 0.247f, -0.23f, 0.002f, 0.006f), new Ring(1.54f, 0.092f, 0.267f, -0.23f, 0.002f, 0.03f),
                    new Ring(1.612f, 0.092f, 0.267f, -0.23f, 0.002f, 0.03f), new Ring(1.632f, 0.07f, 0.249f, -0.23f, 0.002f, 0.006f));
                On(0.028f, 0.142f, 1.652f, 1.684f, 0.0035f, Slit);
                foreach (float y in new[] { 1.55f, 1.586f })
                    foreach (float x in new[] { -0.042f, 0f, 0.042f })
                        b.Box(x - 0.011f, x + 0.011f, y, y + 0.02f, front - 0.0195f, front - 0.01f, Slit, 0);
                foreach (float x in new[] { 0.075f, 0.16f }) On(x - 0.012f, x + 0.012f, 1.717f, 1.739f, 0.013f, light);
                On(0.152f, 0.174f, 1.566f, 1.59f, 0.006f, light);
                break;
            case ToolStyle.Cast: // gegossene Gesichtsmaske mit Brauenwulst und Nasenrücken
                Plate(1.482f, 1.712f);
                On(0.022f, 0.16f, 1.684f, 1.706f, 0.014f, light, grain); // Brauen
                On(0.034f, 0.13f, 1.648f, 1.684f, 0.004f, Slit);
                b.Flap(1, -0.02f, 0.02f, light, grain, none, (1.578f, front - 0.012f, front + 0.01f), (1.594f, front - 0.028f, front + 0.01f), (1.69f, front - 0.014f, front + 0.01f)); // Nase
                b.Mid(0.036f, 1.578f, 1.602f, front - 0.018f, front, c, grain);
                On(0, 0.072f, 1.534f, 1.556f, 0.004f, Slit); // Mund
                On(0, 0.086f, 1.556f, 1.57f, 0.01f, light, grain);
                On(0, 0.086f, 1.52f, 1.534f, 0.01f, light, grain);
                b.Wraps(wide - 0.3f, wide + 0.02f, 0.006f, 0.028f, light, grain, none, face.Grow(-0.012f).AtHeight(1.492f), face.AtHeight(1.55f), face.AtHeight(1.708f)); // Rand
                break;
            case ToolStyle.Forged: // Brillenschutz mit Querspangen
                Plate(1.49f, 1.712f);
                On(0.026f, 0.158f, 1.654f, 1.69f, 0.0035f, Slit);
                foreach (float y in new[] { 1.562f, 1.602f }) On(0.028f, 0.142f, y, y + 0.02f, 0.0035f, Slit);
                b.Flap(1, -0.018f, 0.018f, light, grain, none, (1.496f, front - 0.004f, front + 0.02f), (1.53f, front - 0.018f, front + 0.02f), (1.708f, front - 0.018f, front + 0.02f)); // Mittelspange
                On(0, 0.198f, 1.628f, 1.648f, 0.011f, dark, grain);
                b.Wrap(-wide + 0.2f, wide - 0.2f, 0.009f, 0.02f, dark, grain, none, face.Grow(-0.016f).AtHeight(1.486f), face.Grow(-0.01f).AtHeight(1.504f));
                foreach (float x in new[] { 0.09f, 0.16f }) On(x - 0.01f, x + 0.01f, 1.628f, 1.648f, 0.019f, light.Lightened(0.15f));
                break;
            default: // spitze Hundsgugel mit Sehschlitz und Atemlöchern
                Plate(1.494f, 1.714f);
                Ring[] snout = // die Schnauze läuft nach vorn spitz zu
                [
                    new(1.516f, 0.08f, 0.246f, -0.225f, 0.002f, 0.006f), new(1.55f, 0.124f, 0.3f, -0.225f, 0.002f, 0.07f),
                    new(1.585f, 0.132f, 0.338f, -0.225f, 0.002f, 0.108f), new(1.61f, 0.13f, 0.325f, -0.225f, 0.002f, 0.096f),
                    new(1.65f, 0.112f, 0.252f, -0.225f, 0.002f, 0.02f),
                ];
                b.Round(c.Lightened(0.06f), grain, none, snout);
                On(0.018f, 0.17f, 1.658f, 1.69f, 0.0035f, Slit);
                On(0, 0.2f, 1.692f, 1.708f, 0.013f, light, grain);
                foreach (float u in new[] { 1.35f, 1.7f, 2.3f })
                    foreach (int side in new[] { 1, -1 }) b.Rib(side * u, 0.0055f, 0.002f, 0.008f, Slit, 0, none, Slice(snout, 1.562f, 1.604f));
                On(0.15f, 0.164f, 1.548f, 1.624f, 0.0035f, Slit);
                break;
        }
    }

    // ---------------- Helmzier ----------------


    /// <param name="crown">Die Kuppel des Helms, auf der die Zier sitzt.</param>
    private static void CrestOn(Builder b, ArmorStuff stuff, Ring[] crown)
    {
        switch (stuff)
        {
            case ArmorStuff.Linen: ClothCrest(b, crown); break;
            case ArmorStuff.Fur: FurCrest(b, crown); break;
            default: BoneHorns(b, crown); break;
        }
    }

    /// <summary>Stoffkamm quer über den Helm: gefältelte Bahnen als Fächer, hinten zwei Bänder.</summary>
    private static void ClothCrest(Builder b, Ring[] crown)
    {
        float top = crown[^1].Y, high = MathF.Min(0.17f, 2.115f - top); // unter dem Namen über dem Kopf bleiben
        Ridge(b, crown, 0.036f, 0.012f, Leather, 0.6f, across: true);
        for (int i = -7; i <= 7; i++)
        {
            float x = i * 0.0335f, side = MathF.Abs(i) / 7f;
            float up = high * MathF.Sqrt(1 - side * side * 0.82f);
            float low = HeightAt(crown, MathF.Min(MathF.Abs(x), 0.2f)) - 0.012f; // jede Bahn steht auf der Rundung
            float deep = i % 2 == 0 ? 0.028f : 0.022f;
            var color = i is -4 or 0 or 4 ? CrestStripe : i % 2 == 0 ? CrestCloth : CrestCloth.Darkened(0.16f);
            b.Box(x - 0.0165f, x + 0.0165f, low, top + up, -deep, deep + 0.002f, color, 0.8f);
        }
        foreach (int side in new[] { -1, 1 }) // die Bänder liegen auf dem Hinterkopf auf und fallen in den Nacken
        {
            var color = side > 0 ? CrestCloth : CrestCloth.Darkened(0.14f);
            var rows = new List<(float, float, float)>();
            for (float y = crown[0].Y + 0.01f; y < top - 0.004f; y += 0.03f)
            {
                float z = Slice(crown, y).Back;
                rows.Add((y, z - 0.03f, z + 0.012f));
            }
            float inner = side > 0 ? 0.016f : 0.02f;
            b.Flap(side, inner, inner + 0.054f, color, 0.8f, FigurePattern.None, [.. rows]);
            float back = crown[0].Back + 0.012f;
            b.Flap(side, inner + 0.004f, inner + 0.06f, color, 0.8f, FigurePattern.None,
                (1.6f - side * 0.03f, back + 0.014f, back + 0.034f), (1.72f, back + 0.006f, back + 0.027f), (crown[0].Y + 0.02f, back - 0.02f, back + 0.003f));
            b.Flap(side, inner + 0.003f, inner + 0.061f, CrestStripe, 0.8f, FigurePattern.None,
                (1.566f - side * 0.03f, back + 0.014f, back + 0.04f), (1.606f - side * 0.03f, back + 0.012f, back + 0.037f));
        }
    }

    /// <summary>Zotteliger Fellkamm von der Stirn bis in den Nacken mit hellen Spitzen und einem Schweif.</summary>
    private static void FurCrest(Builder b, Ring[] crown)
    {
        var fur = Fur.Darkened(0.12f);
        var tips = FurTrim;
        float high = MathF.Min(0.115f, 2.1f - crown[^1].Y);
        // der Bogen des Helms von der Stirn über den Scheitel bis zum Hinterkopf (x = Tiefe, y = Höhe)
        var arc = new List<Vector2>();
        foreach (var r in crown) arc.Add(new Vector2(-r.Front, r.Y));
        for (int i = crown.Length - 1; i >= 0; i--) arc.Add(new Vector2(crown[i].Back, crown[i].Y));
        float length = 0;
        for (int i = 1; i < arc.Count; i++) length += arc[i].DistanceTo(arc[i - 1]);
        const int count = 11;
        for (int i = 0; i < count; i++) // die Büschel stehen gleichmäßig verteilt und senkrecht auf dem Bogen
        {
            float t = (i + 0.5f) / count, want = t * length;
            int k = 1;
            for (; k < arc.Count - 1 && want > arc[k].DistanceTo(arc[k - 1]); k++) want -= arc[k].DistanceTo(arc[k - 1]);
            var along = (arc[k] - arc[k - 1]).Normalized();
            var foot = arc[k - 1] + along * want;
            var way = (new Vector2(-along.Y, along.X) + new Vector2(0, 0.35f)).Normalized(); // nach außen, etwas aufgerichtet
            along = new Vector2(way.Y, -way.X);
            float middle = 1 - MathF.Abs(2 * t - 1), half = 0.048f + 0.026f * middle;
            float up = high * (0.62f + 0.38f * MathF.Sqrt(middle)) * (i % 2 == 0 ? 1 : 0.88f);
            Vector3[] Cut(float at, float wide, float deep)
            {
                Vector2 p = foot + way * at, d = along * deep;
                return [new(-wide, p.Y - d.Y, p.X - d.X), new(wide, p.Y - d.Y, p.X - d.X), new(wide, p.Y + d.Y, p.X + d.X), new(-wide, p.Y + d.Y, p.X + d.X)];
            }
            b.Loft([Cut(-0.03f, half, 0.024f), Cut(up * 0.55f, half, 0.031f), Cut(up - 0.02f, half * 0.94f, 0.024f)], i % 2 == 0 ? fur : fur.Darkened(0.1f), 1, FigurePattern.Fur);
            b.Loft([Cut(up - 0.024f, half * 0.7f, 0.02f), Cut(up, half * 0.6f, 0.012f)], tips, 1, FigurePattern.Fur);
        }
        float back = crown[0].Back;
        b.Flap(1, -0.056f, 0.056f, fur, 1, FigurePattern.Fur,
            (1.69f, back + 0.012f, back + 0.066f), (1.76f, back - 0.004f, back + 0.064f), (1.82f, back - 0.05f, back + 0.03f));
        b.Flap(1, -0.044f, 0.044f, fur.Darkened(0.1f), 1, FigurePattern.Fur, (1.59f, back + 0.026f, back + 0.066f), (1.64f, back + 0.02f, back + 0.074f), (1.695f, back + 0.014f, back + 0.068f));
        b.Flap(1, -0.03f, 0.03f, tips, 1, FigurePattern.Fur, (1.53f, back + 0.038f, back + 0.052f), (1.595f, back + 0.028f, back + 0.064f));
    }

    /// <summary>Zwei geschwungene Hörner aus Knochen an den Schläfen, an einem Lederband um den Helm.</summary>
    private static void BoneHorns(Builder b, Ring[] crown)
    {
        b.Round(Leather, 0.6f, FigurePattern.None, Slice(crown, 1.79f).Grow(0.011f), Slice(crown, 1.826f).Grow(0.011f));
        // achteckige Scheiben übereinander: aus der Schläfe heraus, nach oben und mit der Spitze leicht nach vorn
        Span<(float X, float Y, float Z, float Wide, float Deep, float Tilt)> horn =
        [
            (0.19f, 1.812f, -0.014f, 0.042f, 0.046f, 1f), (0.25f, 1.822f, -0.015f, 0.04f, 0.043f, 0.85f), (0.296f, 1.85f, -0.018f, 0.035f, 0.038f, 0.55f),
            (0.325f, 1.9f, -0.024f, 0.03f, 0.032f, 0.28f), (0.338f, 1.955f, -0.034f, 0.025f, 0.027f, 0.06f), (0.335f, 2.01f, -0.05f, 0.019f, 0.021f, -0.08f),
            (0.322f, 2.06f, -0.071f, 0.013f, 0.014f, -0.2f), (0.306f, 2.108f, -0.096f, 0.004f, 0.005f, -0.3f),
        ];
        foreach (int side in new[] { 1, -1 })
        {
            var rings = new Vector3[horn.Length][];
            for (int i = 0; i < horn.Length; i++)
            {
                var (x, y, z, wide, deep, tilt) = horn[i];
                rings[i] = new Vector3[8];
                for (int k = 0; k < 8; k++)
                {
                    // im Uhrzeigersinn von oben, auf der linken Seite gespiegelt; tilt neigt die Scheibe zur Seite, 1 = sie steht senkrecht
                    var (sin, cos) = MathF.SinCos((k + 0.5f) * MathF.PI / 4);
                    float lean = tilt * MathF.PI / 2;
                    rings[i][k] = new Vector3(side * x + sin * wide * MathF.Cos(lean), y - side * sin * wide * MathF.Sin(lean), z - cos * deep);
                }
            }
            b.Loft([rings[0], rings[1], rings[2]], BoneWhite.Darkened(0.16f), 0.5f);
            b.Loft([rings[2], rings[3], rings[4], rings[5]], BoneWhite, 0.5f);
            b.Loft([rings[5], rings[6], rings[7]], BoneWhite.Lightened(0.35f), 0.5f);
        }
        b.Both(0.206f, 0.262f, 1.768f, 1.866f, -0.03f, -0.006f, Leather, 0.6f); // Bindung
    }
}
