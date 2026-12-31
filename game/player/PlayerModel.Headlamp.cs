using System;
using Godot;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;
using Selfcraft.Game.World;

namespace Selfcraft.Game.Player;

/// <summary>
/// Moderne: die Stirnlampe auf dem Kopf der Figur. Das Band liegt um das, was sie sonst trägt: über den Brauen, um den Rand der Fellmütze,
/// um den Kopf des Strohhuts oder über dem Stirnreif eines Helms. Vorn die Lampe, hinten der Akku; an leuchtet die Linse (<see cref="FigurePattern.Glow"/>).
/// </summary>
internal static partial class PlayerShapes
{
    private static readonly Color LampStrap = new(0.24f, 0.26f, 0.31f), LampOrange = new(0.89f, 0.46f, 0.14f), LampCase = new(0.21f, 0.22f, 0.25f),
        LampSand = new(0.8f, 0.76f, 0.64f), LampRubber = new(0.14f, 0.14f, 0.15f), LensDark = new(0.52f, 0.6f, 0.66f), LensLit = new(1f, 0.98f, 0.86f),
        LedGreen = new(0.38f, 0.95f, 0.45f);

    /// <summary>Halbe Höhe des Bands, und so weit steht die Linse vor dem Band.</summary>
    private const float StrapHalf = 0.0145f, LensOut = 0.053f;

    /// <summary>Umriss und Höhe des Bands, je nachdem was darunter sitzt (Maße des Kopfes).</summary>
    private static Ring StrapRing(Outfit o)
    {
        var helm = o.Armor[ArmorSpot.Helm];
        if (helm.Any)
        {
            const float above = 1.811f; // über Stirnreif und Visier
            if (helm.IsLeather) return Hug(above, 0.2175f, 0.208f, 0.2155f);
            if (!helm.HasOuter) return Hug(1.8f, 0.2175f, 0.2035f, 0.2165f); // Ketten- oder Polsterhaube
            return helm.Form switch
            {
                ArmorForm.Splinter => Hug(above, 0.2235f, 0.2145f, 0.2215f),
                ArmorForm.Welding => Hug(above, 0.2175f, 0.2085f, 0.2155f),
                ArmorForm.Ballistic => Hug(above, 0.2255f, 0.2165f, 0.2235f),
                ArmorForm.Diving => Hug(above, 0.2375f, 0.2395f, 0.2355f),
                ArmorForm.Titan => Hug(above, 0.2245f, 0.2155f, 0.2225f),
                ArmorForm.Scale => Hug(above, 0.2225f, 0.2145f, 0.2195f),
                ArmorForm.Lamellar => Hug(above, 0.2165f, 0.2105f, 0.2145f),
                ArmorForm.Brigandine => Hug(above, 0.2195f, 0.2115f, 0.2165f),
                _ => helm.Plate?.Style switch
                {
                    ToolStyle.Cast => Hug(above, 0.2235f, 0.2165f, 0.2205f),
                    ToolStyle.Forged => Hug(above, 0.2055f, 0.2005f, 0.2045f),
                    ToolStyle.Refined => Hug(above, 0.2275f, 0.2195f, 0.2255f),
                    _ => Hug(above, 0.2165f, 0.2095f, 0.2145f),
                },
            };
        }
        return o.Hat switch
        {
            ItemIds.FurHat => Hug(1.776f, 0.2445f, 0.2365f, 0.2395f),
            ItemIds.StrawHat or ItemIds.BeeHat => new Ring(1.874f, 0.2105f, 0.2045f, 0.2065f, 0.1f),
            Core.Content.Forage.ForageIds.Conehat => Circle(1.874f, 0.215f),
            Core.Content.Forage.ForageIds.LargeConehat => Circle(1.874f, 0.27f),
            ItemIds.LinenHood => Hug(1.818f, 0.2365f, 0.2125f, 0.2235f),
            _ => GarbStrap(o.Hat) ?? Hug(1.77f, 0.2085f, 0.2055f, 0.2075f),
        };
    }

    /// <summary>Die Lampe sitzt über allem, was die Figur auf dem Kopf hat; darum kommt sie zuletzt.</summary>
    private static void Headlamp(Builder b, Outfit o)
    {
        if (o.Lamp == 0) return;
        b.On(Bone.Body, new Vector3(0, -HeadRise, 0));
        bool lit = o.Lamp == ItemIds.HeadlampLit;
        const FigurePattern none = FigurePattern.None;
        var ring = StrapRing(o);
        float y = ring.Y, front = ring.Front, back = ring.Back;
        b.Round(LampStrap, 0.5f, none, ring.AtHeight(y - StrapHalf), ring.AtHeight(y + StrapHalf));
        b.Round(LampOrange, 0.3f, none, ring.Grow(0.0014f).AtHeight(y - 0.003f), ring.Grow(0.0014f).AtHeight(y + 0.003f)); // eingewebter Streifen
        b.Both(ring.X - 0.004f, ring.X + 0.006f, y - 0.019f, y + 0.019f, -0.012f, 0.012f, LampRubber, 0.2f); // Schnallen
        b.Wrap(1, 7.4f, 0.004f, 0.008f, LampRubber, 0, none, ring.AtHeight(y + 0.0085f), ring.AtHeight(y + 0.0135f)); // Kabel

        void Lamp(float half, float low, float high, float from, float to, Color color, float grain, FigurePattern pattern = none) =>
            b.Mid(half, y + low, y + high, -(front + to), -(front + from), color, grain, pattern);
        Lamp(0.052f, -0.027f, 0.027f, -0.012f, 0.012f, LampRubber, 0.2f);
        Lamp(0.043f, -0.032f, 0.032f, 0.006f, 0.034f, LampCase, 0.3f);
        Lamp(0.039f, -0.022f, 0.022f, 0.03f, 0.046f, LampOrange, 0.3f);
        Lamp(0.027f, -0.0325f, 0.0325f, 0.03f, 0.0445f, LampOrange, 0.3f);
        var (lens, glow) = lit ? (LensLit, FigurePattern.Glow) : (LensDark, none);
        Lamp(0.03f, -0.0155f, 0.0155f, 0.04f, LensOut, lens, 0, glow);
        Lamp(0.0185f, -0.024f, 0.024f, 0.04f, LensOut - 0.0015f, lens, 0, glow);
        Lamp(0.013f, 0.031f, 0.0385f, 0.012f, 0.026f, LampOrange.Darkened(0.12f), 0.2f); // Schalter
        // der Akku am Hinterkopf
        b.Mid(0.054f, y - 0.029f, y + 0.029f, back - 0.01f, back + 0.026f, LampSand, 0.3f);
        b.Mid(0.046f, y + 0.026f, y + 0.034f, back - 0.004f, back + 0.022f, LampCase, 0.3f);
        b.Mid(0.045f, y - 0.021f, y + 0.021f, back + 0.02f, back + 0.03f, LampSand.Darkened(0.12f), 0.3f);
        b.Box(0.026f, 0.036f, y + 0.006f, y + 0.016f, back + 0.024f, back + 0.033f, lit ? LedGreen : LampRubber, 0, lit ? FigurePattern.Glow : none);
    }

    /// <summary>Wo die Linse der leuchtenden Stirnlampe an der Figur sitzt; null: keine oder aus.</summary>
    public static Vector3? LitLens(System.Collections.Generic.IReadOnlyList<ushort> worn, System.Collections.Generic.IReadOnlyList<ItemStack> parts)
    {
        var o = Outfit.Of(worn, parts);
        if (o.Lamp != ItemIds.HeadlampLit) return null;
        var ring = StrapRing(o);
        return new Vector3(0, ring.Y + HeadRise, -(ring.Front + LensOut));
    }
}

public sealed partial class PlayerModel
{
    private MeshInstance3D? _halo;
    private static ShaderMaterial? _haloMaterial;

    /// <summary>Der Lichthof vor der Linse: Wer hineinschaut, wird geblendet; von der Seite und von hinten ist er nicht zu sehen.</summary>
    private void ShowHalo()
    {
        var at = _mannequin ? null : PlayerShapes.LitLens(_worn, _parts);
        if (at is null)
        {
            if (_halo is not null) _halo.Visible = false;
            return;
        }
        if (_halo is null)
        {
            _haloMaterial ??= new ShaderMaterial { Shader = new Shader { Code = HaloCode } };
            _trunk.AddChild(_halo = new MeshInstance3D
            {
                Mesh = new QuadMesh { Size = new Vector2(0.62f, 0.62f), Material = _haloMaterial }, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            });
        }
        _halo.Position = at.Value + new Vector3(0, 0, -0.02f);
        _halo.Visible = true;
    }

    private const string HaloCode = """
        shader_type spatial;
        render_mode unshaded, blend_add, cull_disabled, depth_draw_never, shadows_disabled;
        varying float facing;
        void vertex() {
            vec3 at = (MODEL_MATRIX * vec4(0.0, 0.0, 0.0, 1.0)).xyz;
            vec3 to_eye = normalize(INV_VIEW_MATRIX[3].xyz - at);
            vec3 ahead = normalize((MODEL_MATRIX * vec4(0.0, 0.0, -1.0, 0.0)).xyz);
            facing = smoothstep(0.1, 0.95, dot(to_eye, ahead));
            MODELVIEW_MATRIX = VIEW_MATRIX * mat4(INV_VIEW_MATRIX[0], INV_VIEW_MATRIX[1], INV_VIEW_MATRIX[2], MODEL_MATRIX[3]);
        }
        void fragment() {
            vec2 p = (UV - 0.5) * 2.0;
            float d = length(p);
            float disc = pow(max(0.0, 1.0 - d), 3.0), core = exp(-d * d * 60.0);
            float ray = exp(-abs(p.y) * 26.0) * pow(max(0.0, 1.0 - abs(p.x)), 2.5);
            ALBEDO = vec3(1.0, 0.95, 0.8) * (disc * 0.34 + core * 0.8 + ray * 0.2) * facing;
        }
        """;
}
