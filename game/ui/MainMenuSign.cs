using System;
using System.Collections.Generic;
using Godot;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Lettering;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;
using Selfcraft.Game.World;

namespace Selfcraft.Game.Ui;

/// <summary>
/// Das Gerüst vor der Kulisse: ein behauener Balken auf zwei Pfosten, darauf „Selfcraft“ aus verwittertem Stein, daran zwei Seile, an denen die Bretter
/// des Menüs hängen. Es hängt an der Kamera und steht deshalb still, wird aber wie alles andere vom Feuer beschienen. Maße in Bildpunkten der Blöcke
/// (16 je Block), Ursprung ist die Oberkante des Balkens unter der Mitte des Schriftzugs.
/// </summary>
public sealed partial class MenuSign : Node3D
{
    /// <summary>Breite des Schriftzugs, Dicke des Balkens, Mitte und halber Abstand der Seile, an denen die Bretter hängen.</summary>
    public const float WordWide = 164, BeamHigh = 9, BoardsAt = 15, RopeOut = 25;

    private const float Away = 2.5f; // so weit steht das Gerüst vor der Kamera (Blöcke)
    private const float Deep = 4, Overhang = 3; // Dicke der Buchstaben; so weit steht der Balken links und rechts über den Schriftzug hinaus

    /// <summary>Nur das Gerüst: Das Licht davor soll nicht auf die Landschaft fallen und das Lagerfeuer nicht durch das Gerüst.</summary>
    private const uint Layer = 1u << 9;

    private readonly OmniLight3D _light = new() { LightColor = new Color(1f, 0.77f, 0.54f), OmniRange = 4.5f, OmniAttenuation = 0.8f, LightCullMask = Layer, ShadowBlur = 1.2f };
    private readonly MeshInstance3D _ropes = new() { Layers = Layer };
    private float _length = -1;

    /// <summary>Schriftzug, Balken und Pfosten als Flächen; nur Daten, läuft im Hintergrund.</summary>
    public static MeshData Build()
    {
        var data = new MeshData();
        var boxes = new List<ModelBox>();
        Letters(boxes);
        Timber(boxes);
        Models.Emit(data, boxes, 0, 0, 0, Dusk);
        return data;
    }

    public void Raise(MeshData timber) => AddChild(new MeshInstance3D { Mesh = ToMesh(timber), Layers = Layer });

    public override void _Ready()
    {
        AddChild(_ropes);
        AddChild(_light);
    }

    /// <summary>
    /// Das Gerüst ins Bild rücken: der Ursprung liegt <paramref name="x"/>, <paramref name="y"/> Bildpunkte neben der Bildmitte, eine Einheit ist
    /// <paramref name="unit"/> Bildpunkte groß, die Seile sind <paramref name="rope"/> Einheiten lang.
    /// </summary>
    public void Place(Camera3D camera, float height, float x, float y, float unit, float rope)
    {
        float pixel = 2 * Away * MathF.Tan(Mathf.DegToRad(camera.Fov) / 2) / height, scale = unit * 16 * pixel;
        Position = new Vector3(x * pixel, -y * pixel, -Away);
        Scale = Vector3.One * scale;
        _light.Position = (new Vector3(-0.28f, -0.42f, -1.45f) - Position) / scale; // von dort, wo im Bild das Feuer brennt, nur diesseits des Gerüsts
        if (Math.Abs(rope - _length) < 0.5f) return;
        _length = rope;
        var data = new MeshData();
        Models.Emit(data, Ropes(rope), 0, 0, 0, Dusk);
        _ropes.Mesh = ToMesh(data);
    }

    /// <summary>Von wo bis wo der Balken im Bild reicht, in Bildpunkten (für den Probelauf: Rechts muss Luft bleiben).</summary>
    public (float Left, float Right) Span(Camera3D camera)
    {
        const float half = (WordWide / 2 + Overhang) / 16, front = 5.6f / 16;
        return (camera.UnprojectPosition(ToGlobal(new Vector3(-half, 0, front))).X, camera.UnprojectPosition(ToGlobal(new Vector3(half, 0, front))).X);
    }

    public void Burn(float flame)
    {
        _light.LightEnergy = 3f * flame;
        _light.ShadowEnabled = GameSettings.Shadows > 0;
    }

    private static ArrayMesh ToMesh(MeshData data)
    {
        var mesh = new ArrayMesh();
        BlockMaterials.AddSurfaces(mesh, data);
        return mesh;
    }

    /// <summary>Himmelslicht von oben, dazu ein Rest Feuerschein von links unten, der zum rechten Rand hin nachlässt.</summary>
    private static (float Sky, float Block) Dusk(float x, float y, float z, float nx, float ny, float nz)
    {
        float toward = Math.Clamp(0.3f - 0.4f * nx - 0.35f * ny + 0.25f * nz, 0, 1), near = Math.Clamp(1 - (x + 4.5f) / 14, 0.35f, 1);
        return (0.95f, 0.34f * toward * near);
    }

    private static double Dice(int x, int k, int y) => Hashing.Unit(90311, x, k, y);

    // ---------------- Schriftzug ----------------

    /// <summary>
    /// Die Buchstaben der eigenen Schrift, in Steinwürfel übersetzt. Sie stehen weiter auseinander als im Text und sind vorn fast eben, damit man das Wort auf
    /// den ersten Blick liest. Moos wächst nur obenauf, wo der Regen hinkommt, nie in den Öffnungen.
    /// </summary>
    private static void Letters(List<ModelBox> boxes)
    {
        var word = LetterGrid.Of(UiFont.HeadingShapes, "Selfcraft", 36, 78);
        int columns = word.GetLength(0), rows = word.GetLength(1);
        float cell = WordWide / columns;
        bool Is(int c, int r) => c >= 0 && r >= 0 && c < columns && r < rows && word[c, r];
        for (int c = 0; c < columns; c++)
        {
            bool open = true; // darüber ist nur noch Himmel
            for (int r = rows - 1; r >= 0; r--)
            {
                if (!Is(c, r)) continue;
                float x = c * cell - WordWide / 2, y = r * cell;
                bool rim = !Is(c - 1, r) || !Is(c + 1, r) || !Is(c, r - 1) || !Is(c, r + 1);
                double chip = Dice(c, 1, r);
                // größere Brocken stehen gemeinsam vor, dazu einzelne Kerben
                float front = Deep / 2 - 0.3f * (float)Dice(c / 4, 2, (r + c / 4) / 4) - (chip < 0.03 ? 0.8f : chip < 0.08 ? 0.4f : 0) - (rim && chip > 0.88 ? 0.5f : 0);
                int stone = Dice(c / 5, 3, r / 3) > 0.86 ? BlockRegistry.TileWeathered0 + 5 : Slab; // glatt gehauen, an verwitterten Stellen körnig
                bool green = open && r > rows / 2 && Dice(c / 4, 4, 0) < 0.42;
                boxes.Add(new ModelBox(x, y, -Deep / 2, x + cell, y + cell, front, stone, TopTile: green ? Leaf : -1));
                if (green)
                {
                    float hang = 0.35f + 0.75f * (float)Dice(c, 5, 0), up = 0.25f + 0.3f * (float)Dice(c, 7, 0);
                    boxes.Add(new ModelBox(x - 0.06f, y + cell - hang, -Deep / 2 - 0.1f, x + cell + 0.06f, y + cell + up, front + 0.25f, Leaf));
                }
                open = false;
            }
        }
    }

    private static readonly int Slab = Modern.Tile(ModernGroup.Furniture, 40), Leaf = BlockRegistry.TileMossTop0 + 5, Rope = Shelves.Tile(Shelves.TileCord), Hewn = Shelves.Tile(Shelves.TileDark), HewnEnd = Shelves.Tile(Shelves.TileEnd);

    // ---------------- Balken ----------------

    private static void Timber(List<ModelBox> boxes)
    {
        const float left = -WordWide / 2 - Overhang, right = WordWide / 2 + Overhang, post0 = BoardsAt - 45, post1 = BoardsAt + 45;
        // der Balken: mit dem Beil behauen, darum in Stücken leicht verschieden dick; oben liegt der Schriftzug eben auf
        for (float x = left; x < right;)
        {
            int k = (int)(x - left);
            float end = Math.Min(right, x + 7 + (float)Dice(k, 20, 0) * 9);
            boxes.Add(new ModelBox(x, -BeamHigh + (float)Dice(k, 21, 0) * 0.9f, -5 + (float)Dice(k, 22, 0) * 0.5f, end, -(float)Dice(k, 24, 0) * 0.25f, 4.6f + (float)Dice(k, 23, 0) * 0.7f, Hewn, HewnEnd));
            x = end;
        }
        foreach (float at in (float[])[post0, post1])
        {
            // Pfosten aus einem Stamm, die Ecken gebrochen; so lang, dass sie auch in einem hohen Bild unten hinausreichen
            boxes.Add(new ModelBox(at - 4.5f, -260, -3.4f, at + 4.5f, -BeamHigh + 1, 3.4f, BlockRegistry.TileLogSide));
            boxes.Add(new ModelBox(at - 3.4f, -260, -4.5f, at + 3.4f, -BeamHigh + 1, 4.5f, BlockRegistry.TileLogSide));
            Lash(boxes, at, -BeamHigh / 2, 5.4f, BeamHigh / 2 + 0.5f, 5.9f);
        }
        // Streben, damit der Balken links nicht kippt
        boxes.Add(new ModelBox(post0 - 26, -26.9f, -2, post0, -23.1f, 2, Hewn, HewnEnd, RotZ: -45, Ox: post0, Oy: -25));
        boxes.Add(new ModelBox(post1, -26.9f, -2, post1 + 22, -23.1f, 2, Hewn, HewnEnd, RotZ: 45, Ox: post1, Oy: -25));
    }

    /// <summary>Verschnürung: sechs Windungen Seil um Pfosten und Balken, jede ein wenig anders gelegt.</summary>
    private static void Lash(List<ModelBox> boxes, float x, float y, float wide, float high, float deep)
    {
        for (int i = 0; i < 6; i++)
        {
            float at = x - wide + 1.2f + i * 1.55f, slack = (float)Dice(i, 30, (int)x) * 0.35f;
            boxes.Add(new ModelBox(at, y - high - 0.4f - slack, -deep, at + 1, y + high + 0.4f, deep + slack, Rope, Grain: 1, Zoom: 1.6f, RotZ: 5, Ox: x, Oy: y));
        }
    }

    private static List<ModelBox> Ropes(float length)
    {
        var boxes = new List<ModelBox>();
        foreach (int side in (int[])[-1, 1])
        {
            float x = BoardsAt + side * RopeOut;
            for (int i = 0; i < 3; i++) // Schlinge um den Balken
                boxes.Add(new ModelBox(x - 2 + i * 1.4f, -BeamHigh - 0.6f, -5.8f, x - 0.9f + i * 1.4f, 0.4f, 5.7f + 0.2f * i, Rope, Grain: 1, Zoom: 1.6f));
            boxes.Add(new ModelBox(x - 0.6f, -length, -0.6f, x + 0.6f, -BeamHigh, 0.6f, Rope, Grain: 1, Zoom: 1.6f));
            boxes.Add(new ModelBox(x - 1.2f, -length - 1.8f, -1.2f, x + 1.2f, -length + 0.2f, 1.2f, Rope, Zoom: 1.6f)); // Knoten unter dem letzten Brett
            boxes.Add(new ModelBox(x - 0.4f, -length - 5, -0.4f, x + 0.6f, -length - 1.6f, 0.4f, Rope, Grain: 1, Zoom: 1.6f));
        }
        return boxes;
    }
}
