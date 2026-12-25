using System;
using System.Linq;
using Godot;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;
using Selfcraft.Game.Player;

namespace Selfcraft.Game.World;

/// <summary>
/// Rüstungs-Baukasten: was auf dem Rüstungsständer hängt. Das Holzgestell steckt im Chunk-Netz (Meshing/Models.ArmorStand.cs); die
/// Teile meldet der Server für den unteren Block, je Stelle und Schicht ein Feld (<see cref="ArmorParts.PartSlots"/>, auch leere),
/// und sie werden mit denselben Formen wie an der Spielerfigur gezeichnet (<see cref="PlayerModel"/> ohne Körper).
/// </summary>
public partial class DisplayRenderer
{
    /// <summary>Tageshelligkeit 0..1, für die Teile auf den Rüstungsständern.</summary>
    public float Daylight { get; set; } = 1;

    private void ShowStand(BlockPos pos, Shown s, ushort block, ItemStack[] items)
    {
        if (s.Stand is null)
        {
            s.Stand = new PlayerModel(default, mannequin: true) { Position = new Vector3(0.5f, 0, 0.5f) };
            s.Node.AddChild(s.Stand);
        }
        s.StandItems = items;
        s.Stand.Rotation = new Vector3(0, -ArmorStands.Facing(block) * Mathf.Pi / 2, 0); // Vorderseite: 0 = −Z, 1 = +X, 2 = +Z, 3 = −X
        s.Stand.SetBrightness(StandBrightness(s.Light));
        s.Stand.SetWorn([], [.. items.Where(i => !i.IsEmpty)]);
        s.Parts = s.Stand.PieceCount;
        s.Node.Mesh = null;
        s.Node.Position = _renderer.ToLocal(pos);
    }

    private static void DropStand(Shown s)
    {
        if (s.Stand is null) return;
        s.Node.RemoveChild(s.Stand);
        s.Stand.QueueFree();
        s.Stand = null;
        s.Parts = 0;
    }

    /// <summary>Wie bei den Mitspielern: Himmel mal Tageshelligkeit oder Fackellicht, das Hellere zählt.</summary>
    private float StandBrightness((int Sky, int Block) light)
    {
        static float Curve(float l) => 0.025f + 0.975f * MathF.Pow(System.Math.Clamp(l, 0, 1), 1.35f);
        return System.Math.Max(Curve(light.Sky / 15f * Daylight), Curve(light.Block / 15f) * 0.95f);
    }
}
