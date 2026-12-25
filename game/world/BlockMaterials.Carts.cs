using System.Collections.Generic;
using System.Globalization;
using Godot;
using Selfcraft.Core.Meshing;

namespace Selfcraft.Game.World;

/// <summary>Gras im Kasten eines Karrens weglassen: Es stünde sonst durch den Boden. Der Shader der Blöcke schneidet Pflanzen an den Wänden ab.</summary>
public static partial class BlockMaterials
{
    /// <summary>So viele Karren gelten höchstens zugleich (Länge des Felds im Shader).</summary>
    public const int MaxCarts = 8;

    // Eigenschaft statt Feld: Der Shader entsteht aus einem Feld in einer anderen Datei, und welches zuerst dran ist, steht nicht fest
    private static string CartCut => $$"""

        uniform int cart_count = 0;
        uniform vec4 cart_at[{{MaxCarts}}];

        bool in_cart(vec3 p) {
            for (int i = 0; i < cart_count; i++) {
                vec3 d = p - cart_at[i].xyz;
                if (d.y < {{Glsl(Models.CartFloorUnder)}} || d.y > 1.8) continue;
                float cs = sin(cart_at[i].w), cc = cos(cart_at[i].w);
                if (abs(cc * d.x - cs * d.z) < {{Glsl(Models.CartHalfWidth)}} && abs(cs * d.x + cc * d.z) < {{Glsl(Models.CartHalfLength)}}) return true;
            }
            return false;
        }

        """;

    private static readonly Vector4[] CartAt = new Vector4[MaxCarts];
    private static int _cartCount;

    private static string Glsl(float v) => v.ToString("0.0###", CultureInfo.InvariantCulture);

    /// <summary>Karren in der Nähe (Ort und Drehung), in jedem Bild. Ohne Karren, und solange sie stehen, kostet es nichts.</summary>
    public static void SetCarts(List<Vector4> carts)
    {
        bool same = carts.Count == _cartCount;
        for (int i = 0; i < carts.Count; i++)
        {
            same &= CartAt[i] == carts[i];
            CartAt[i] = carts[i];
        }
        if (same) return;
        _cartCount = carts.Count;
        Opaque.Put("cart_count", _cartCount);
        BothSides.Put("cart_count", _cartCount);
        Opaque.Put("cart_at", CartAt);
        BothSides.Put("cart_at", CartAt);
    }
}
