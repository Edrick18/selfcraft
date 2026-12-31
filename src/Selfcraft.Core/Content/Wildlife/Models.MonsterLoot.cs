using System.Numerics;
using Selfcraft.Core.Content;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Figures;
using C = Selfcraft.Core.Content.MonsterLootTextures;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Formen der Monsterbeute (<see cref="MonsterLoot"/>): Stoffe, Geräte, Dornenstreu und Lockurne, geschnitzt mit <see cref="Carving"/>. Die Kachel eines Teils ist beim
/// Schnitzen die Nummer seines Farbfelds; <see cref="LootSwatch"/> macht daraus Kachel und Ausschnitt. Die Trophäen sind die Köpfe der Figuren selbst, verkleinert.
/// </summary>
public static partial class Models
{
    /// <summary>Der Quader bekommt sein Farbfeld: eine Viertelkachel breit und hoch.</summary>
    internal static ModelBox LootSwatch(ModelBox b, int field)
    {
        const float zoom = 0.2f, edge = 0.025f; // etwas weniger als das Feld, sonst blutet am Rand das nächste herein
        // gedrehte Teile liegen vor dem Drehen auch einmal außerhalb des Blocks: Der Ausschnitt wandert dann mit zurück ins Feld
        return b with { Tile = MonsterLoot.FirstTile + field / 16, EndTile = -1, TopTile = -1, Zoom = zoom, Du = field % 4 * 0.25f + edge, Dv = field % 16 / 4 * 0.25f + edge };
    }

    internal static IReadOnlyList<ModelBox>? LootForm(ushort id) => MonsterLoot.TrophyKind(id) is { } kind ? TrophyInHand(kind) : TrophyShape((-20, id, 0), () =>
    {
        var c = new Carving();
        LootCarving(c, id);
        return [.. c.Boxes().Select(b => LootSwatch(b, b.Tile))];
    }) is { Length: > 0 } form ? form : null;

    private static void LootCarving(Carving c, ushort id)
    {
        Vector3 V(float x, float y, float z) => new(x, y, z);
        switch (id)
        {
            case MonsterLoot.Slime: // ein zäher Klumpen, der zerläuft
                c.Soft(V(8, 2.4f, 8), V(11, 2.6f, 9), 0.9f, C.Mud, yaw: 6);
                c.Soft(V(7.6f, 4.4f, 8.2f), V(8, 3.4f, 7), 1.1f, C.MudLight, yaw: -9);
                c.Soft(V(8.4f, 6.5f, 7.8f), V(4.8f, 2.6f, 4.4f), 0.9f, C.MudLight, yaw: 20);
                c.Box(V(7, 7.86f, 8.1f), V(1.9f, 0.3f, 1.1f), C.MudWet, yaw: 24);
                c.Box(V(5.1f, 5.95f, 9.6f), V(1.4f, 0.4f, 1.9f), C.MudWet, yaw: -20);
                c.Taper([V(12.2f, 3, 9.6f), V(13.4f, 1.5f, 10.4f), V(14.6f, 0.7f, 10.8f)], [2.2f, 1.7f, 0.9f], C.Mud);
                c.Taper([V(3.6f, 2.8f, 6), V(2.4f, 1.3f, 5.2f), V(1.4f, 0.6f, 4.9f)], [2, 1.5f, 0.8f], C.Mud);
                c.Rod(V(10.6f, 5.6f, 10.4f), V(11.2f, 8.2f, 11.4f), 0.35f, 0.35f, C.Fur); // ein Halm steckt darin
                break;
            case MonsterLoot.Claw: // gekrümmte Steinkralle, innen eine helle Schneide
                c.Soft(V(3.7f, 3.4f, 8), V(4.4f, 4.4f, 4), 0.8f, C.Rock, roll: 28);
                c.Taper([V(3.8f, 3.6f, 8), V(5.6f, 7.8f, 8), V(9, 11.2f, 8), V(14, 12, 8)], [3.6f, 3.1f, 2.2f, 0.4f], C.Stone, 0.85f, 4, true);
                c.Taper([V(5.4f, 4.6f, 8), V(6.9f, 7.5f, 8), V(9.6f, 10.1f, 8), V(13.6f, 11.6f, 8)], [1.3f, 1.2f, 1, 0.3f], C.StonePale, 0.8f, 4);
                c.Box(V(5.1f, 7.4f, 9.35f), V(0.6f, 2.2f, 0.5f), C.StoneLight, roll: -24);
                c.Box(V(7.5f, 10.1f, 9.05f), V(0.6f, 1.9f, 0.5f), C.StoneLight, roll: -48);
                break;
            case MonsterLoot.Ear: // eine große, dünne Ohrmuschel mit Falten
                for (int i = 0; i < 6; i++)
                {
                    float a = -0.62f + 0.25f * i, far = 9.8f - 1.4f * System.MathF.Abs(i - 2.6f);
                    var tip = V(7.4f + System.MathF.Sin(a) * far, 3 + System.MathF.Cos(a) * far, 8.6f - 0.5f * System.MathF.Abs(i - 2.5f));
                    c.Flat(V(7.6f + 0.22f * i, 2.6f, 8), tip, 2.5f, 0.42f, V(0.12f * (i - 2.5f), 0, 1), i % 2 == 0 ? C.Skin : C.Fur);
                    c.Flat(V(7.7f + 0.2f * i, 3.4f, 8.34f), Vector3.Lerp(V(7.6f, 2.6f, 8.34f), tip + V(0, 0, 0.32f), 0.8f), 1.5f, 0.3f, V(0.12f * (i - 2.5f), 0, 1), C.SkinPink);
                }
                c.Soft(V(8, 2.4f, 8), V(3, 2.6f, 2.2f), 0.5f, C.Fur);
                c.Tuft(V(6.8f, 2.6f, 9), V(5.4f, 5.4f, 10), 0.9f, C.Fur);
                c.Tuft(V(9.2f, 2.4f, 9), V(10.6f, 4.8f, 10), 0.9f, C.Fur);
                break;
            case MonsterLoot.Core: Heart(c, V(8, 7, 8), 1); break;
            case MonsterLoot.Tongue: // aufgerollt, das klebrige Ende liegt vorn
                c.Ring(V(7.4f, 6.8f, 8), 4.3f, 2, 3, C.TongueDark, 18, 0, 300);
                c.Ring(V(7.4f, 6.8f, 8), 1.9f, 1.7f, 2.7f, C.Tongue, 12, 30, 330);
                c.Taper([V(9.4f, 3.1f, 8), V(11.8f, 2.4f, 8.2f), V(13.4f, 2.4f, 8.6f)], [2, 2.1f, 2.7f], C.Tongue, 1.3f, 3, true);
                c.Soft(V(13.6f, 2.5f, 8.8f), V(2.9f, 2.9f, 3.8f), 0.7f, C.TonguePale);
                for (int i = 0; i < 4; i++) c.Box(V(12.8f + i % 2 * 1.4f, 4.02f, 7.9f + i / 2 * 1.6f), V(0.5f, 0.3f, 0.5f), C.TongueDark);
                break;
            case MonsterLoot.Resin: // drei Tropfen, außen klebt Sand
                Drop(V(7, 5.2f, 8), 6.4f, 0);
                Drop(V(11.3f, 3.4f, 9.4f), 4, 25);
                Drop(V(5, 2.6f, 11.2f), 2.9f, 50);
                c.Box(V(3.9f, 5, 7.2f), V(0.7f, 0.7f, 0.7f), C.Cord, 20, 30);
                c.Box(V(9.7f, 6.6f, 10.2f), V(0.6f, 0.6f, 0.6f), C.Cord, 10, 50);
                c.Box(V(6, 8.3f, 6.4f), V(0.8f, 0.5f, 0.7f), C.Cord, 0, 15);
                break;
            case MonsterLoot.Rime: Shard(c, V(8, 7.6f, 8), 1); break;
            case MonsterLoot.Heartroot: // ein Knoten, in dem noch etwas treibt
                c.Soft(V(8, 8, 8), V(6.4f, 6.6f, 5.4f), 1.3f, C.Root, 8, 14, 10);
                c.Soft(V(6.6f, 9.4f, 8.3f), V(4, 4, 4.4f), 1, C.RootLight, 0, 30, -20);
                c.Box(V(8.9f, 8, 10.55f), V(0.7f, 4, 0.7f), C.Sap, 0, 14, 24);
                c.Box(V(7.6f, 6.4f, 10.4f), V(0.55f, 2.4f, 0.6f), C.Sap, 0, 10, -40);
                c.Taper([V(6.4f, 6, 8), V(4.6f, 3.4f, 8.6f), V(2.4f, 2, 7.6f)], [2, 1.2f, 0.4f], C.Root);
                c.Taper([V(9.4f, 5.8f, 7.6f), V(11, 3, 7.2f), V(10.6f, 0.8f, 6.4f)], [2.1f, 1.3f, 0.4f], C.Root);
                c.Taper([V(8, 5.4f, 9), V(7.6f, 2.8f, 10.6f), V(8.6f, 0.9f, 12)], [1.7f, 1, 0.35f], C.RootLight);
                c.Taper([V(10.6f, 10, 8), V(12.4f, 11.4f, 8.6f), V(13, 13.4f, 8.2f)], [1.5f, 0.9f, 0.4f], C.RootLight);
                c.Taper([V(7, 11, 8), V(7.4f, 13, 8.2f), V(8.4f, 14.4f, 8.6f)], [0.8f, 0.55f, 0.3f], C.Sap);
                c.Leaf(V(8.2f, 14.2f, 8.5f), V(11.2f, 15.2f, 9.2f), 1.9f, V(0, 1, 0.2f), C.Sap);
                c.Leaf(V(7.6f, 13.2f, 8.2f), V(5, 14.8f, 8.8f), 1.7f, V(0, 1, 0.3f), C.Sap);
                break;
            case MonsterLoot.Gill: Feather(c, V(5, 1.6f, 8), V(10.6f, 14.4f, 8.6f), 4.6f); break;
            case MonsterLoot.Glaze: // vier Scherben, außen blau, innen Ton
                Sherd(V(5.6f, 1.2f, 6), V(6.4f, 1, 5), 14, 4);
                Sherd(V(10.8f, 1.5f, 8.6f), V(5.2f, 1, 6), -32, -7);
                Sherd(V(6.4f, 1.5f, 11.4f), V(4.4f, 0.95f, 3.8f), 48, 9);
                Sherd(V(8, 2.8f, 8), V(5, 0.9f, 3.8f), 74, 14);
                break;
            case MonsterLoot.MudCoat: // eine Schale Schlick mit Halmen darin
                Pot(c, 8, [(0.4f, 5), (1.6f, 7.2f), (3, 9), (4.4f, 10)], 1.4f, C.Clay);
                c.Soft(V(8, 5.6f, 8), V(8.4f, 2, 8.4f), 0.8f, C.MudLight, yaw: 11);
                c.Soft(V(8.4f, 6.8f, 7.6f), V(4.8f, 1.6f, 4.6f), 0.6f, C.Mud, yaw: 33);
                c.Box(V(6.8f, 6.75f, 9.6f), V(2.2f, 0.3f, 1), C.MudWet, yaw: 20);
                for (int i = 0; i < 6; i++) c.Rod(V(6.4f + 0.6f * i, 5.8f, 7 + i % 3), V(4.6f + 1.4f * i, 9.6f + i % 2, 6 + 1.6f * (i % 3)), 0.32f, 0.32f, i % 2 == 0 ? C.Cord : C.Thorn);
                break;
            case MonsterLoot.TapClaw: // die Kralle quer an einem Stiel
                c.Rod(V(8, 0.4f, 8), V(8, 11, 8), 1.4f, 1.4f, C.Wood);
                c.Soft(V(8, 0.9f, 8), V(2.1f, 1.7f, 2.1f), 0.4f, C.Root);
                Lashing(c, V(8, 10.2f, 8), 2.3f, 4);
                c.Soft(V(7.6f, 12.4f, 8), V(3.6f, 3, 2.8f), 0.7f, C.Rock, roll: -8);
                c.Taper([V(8.6f, 12.4f, 8), V(11.4f, 12.6f, 8), V(13.8f, 11, 8), V(14.8f, 8.2f, 8)], [2.7f, 2.3f, 1.6f, 0.35f], C.Stone, 0.85f, 3, true);
                c.Taper([V(9.6f, 11.6f, 8), V(11.4f, 11.5f, 8), V(13.1f, 10.4f, 8), V(14.4f, 8.4f, 8)], [1, 1, 0.8f, 0.25f], C.StonePale, 0.8f);
                c.Taper([V(6.4f, 12.6f, 8), V(4.4f, 13, 8), V(2.8f, 12.6f, 8)], [2.2f, 1.6f, 0.9f], C.StoneLight, 0.9f, 2, true);
                break;
            case MonsterLoot.EarTrumpet: // ein Trichter aus Ohrhaut auf Knochenreifen
                for (int i = 0; i < 6; i++)
                {
                    float r = 1 + 0.16f * i * i + 0.2f * i, z = 3 + 1.8f * i;
                    c.Ring(V(8, 8 + 0.12f * i * i, z), r, 0.55f + 0.05f * i, 2, i % 2 == 0 ? C.Skin : C.Fur, 12);
                }
                c.Ring(V(8, 11, 13.4f), 6.05f, 0.8f, 0.7f, C.StonePale, 16);
                c.Ring(V(8, 11, 12.7f), 5.3f, 0.3f, 0.5f, C.SkinPink, 14);
                c.Ring(V(8, 8, 2), 1.15f, 0.7f, 0.9f, C.StonePale, 8);
                Lashing(c, V(8, 8.7f, 7.4f), 4, 0);
                break;
            case MonsterLoot.QuakeStone: // der Kern in Lederriemen auf einem kurzen Stiel
                Heart(c, V(8, 10, 8), 0.82f);
                c.Rod(V(8, 0.3f, 8), V(8, 6.6f, 8), 1.8f, 1.8f, C.Wood);
                c.Soft(V(8, 0.8f, 8), V(2.6f, 1.4f, 2.6f), 0.4f, C.Root);
                c.Box(V(8, 10, 8), V(7.4f, 1.1f, 7.1f), C.Leather, yaw: 4);
                c.Box(V(8, 10, 8), V(1.2f, 7.3f, 7.3f), C.Leather, yaw: 4);
                Lashing(c, V(8, 6, 8), 2.6f, 3);
                break;
            case MonsterLoot.TongueHook: // die Zunge am Ende eines Stocks, aufgerollt, vorn klebrig
                c.Taper([V(2.6f, 1, 8), V(5.4f, 4.6f, 8), V(8.4f, 8.4f, 8)], [1.3f, 1.35f, 1.2f], C.Wood, 1, 3, true);
                Lashing(c, V(7.6f, 7.4f, 8), 1.9f, 3, 41);
                c.Ring(V(10.4f, 10.6f, 8), 2.4f, 1.3f, 1.8f, C.TongueDark, 14, -110, 190);
                c.Taper([V(8.1f, 10.4f, 8), V(9, 13.4f, 8), V(11.8f, 14.6f, 8), V(14, 13.8f, 8)], [1.3f, 1.3f, 1.4f, 1.9f], C.Tongue, 1.1f, 3, true);
                c.Soft(V(14.2f, 13.4f, 8), V(2.2f, 2.2f, 2.6f), 0.5f, C.TonguePale);
                break;
            case MonsterLoot.RimeStone: // der Kern hängt in einem Netz aus Schnur
                Shard(c, V(8, 6, 8), 0.78f);
                c.Rod(V(5.4f, 7.4f, 8), V(8, 12.4f, 8), 0.5f, 0.5f, C.Cord);
                c.Rod(V(10.6f, 7.4f, 8), V(8, 12.5f, 8), 0.5f, 0.5f, C.Cord);
                c.Rod(V(8, 7.2f, 5.6f), V(8, 12.4f, 8), 0.46f, 0.46f, C.Cord);
                c.Rod(V(8, 7.2f, 10.4f), V(8, 12.4f, 8), 0.46f, 0.46f, C.Cord);
                c.Box(V(8, 7, 8), V(5.7f, 0.6f, 5.6f), C.Cord, yaw: 5);
                c.Box(V(8, 7, 8), V(5.6f, 0.55f, 5.7f), C.Cord, yaw: 50);
                c.Ring(V(8, 13.8f, 8), 1.4f, 0.5f, 0.6f, C.Cord, 10);
                break;
            case MonsterLoot.GrowthBrew: // ein kleiner Krug, aus dem es sprießt
                Pot(c, 8, [(0.4f, 5), (2, 7.4f), (4, 8.2f), (6, 7.2f), (7.6f, 4.6f), (8.8f, 4.4f), (9.8f, 5.4f)], 1.7f, C.Clay);
                c.Box(V(8, 9.9f, 8), V(3.4f, 0.8f, 3.5f), C.Sap, yaw: 20);
                c.Rod(V(8.3f, 9.6f, 8), V(8.8f, 13, 8.2f), 0.6f, 0.6f, C.Sap);
                c.Leaf(V(8.8f, 12.6f, 8.2f), V(12.2f, 14.4f, 9), 2.1f, V(0, 1, 0.2f), C.Sap);
                c.Leaf(V(8.6f, 11.8f, 8.1f), V(5.4f, 13.6f, 8.6f), 1.9f, V(0, 1, 0.3f), C.Sap);
                c.Leaf(V(8.8f, 13, 8.2f), V(9.2f, 15.6f, 7.2f), 1.5f, V(0, 0.3f, 1), C.Sap);
                Lashing(c, V(8, 8.3f, 8), 4.9f, 1);
                break;
            case MonsterLoot.GillBag: // ein Lederbeutel mit Mundstück, an beiden Seiten Kiemen
                c.Soft(V(8, 5, 8), V(6.6f, 7.4f, 5), 1.4f, C.Leather);
                c.Soft(V(8, 3.4f, 8), V(7.4f, 4.4f, 5.6f), 1.3f, C.Leather, yaw: 3);
                c.Box(V(8, 5, 10.62f), V(0.35f, 6, 0.4f), C.Cord);
                c.Taper([V(8, 8.4f, 8), V(8, 10.6f, 8), V(8, 12.4f, 8.6f)], [3, 2, 1.5f], C.Leather, 1, 3, true);
                c.Rod(V(8, 12.2f, 8.5f), V(8, 14, 9.3f), 1.9f, 1.9f, C.StonePale);
                Lashing(c, V(8, 10.4f, 8), 2.7f, 2);
                Feather(c, V(5.4f, 4.6f, 8), V(1.6f, 11.6f, 7.4f), 2.4f);
                Feather(c, V(10.6f, 4.6f, 8), V(14.4f, 11.6f, 7.4f), 2.4f);
                break;
            case MonsterLoot.Caltrops: // sieben Dornensterne, jeder steht auf drei Spitzen
                (float X, float Z, float Turn, float Size)[] stars = [(8, 8, 10, 1.1f), (3.6f, 4, 40, 1), (12.2f, 3.8f, 75, 0.95f), (4, 12, 110, 1), (12.4f, 11.8f, 20, 1.05f), (8, 13, 60, 0.85f), (8.2f, 3.2f, 95, 0.85f)];
                foreach (var (x, z, turn, size) in stars) Star(c, V(x, 1.15f * size, z), turn, size);
                break;
            case MonsterLoot.LureUrn: // eine bauchige Urne mit blauem Band und zwei gemalten Augen
                Pot(c, 8, [(0.4f, 5), (1.8f, 7.2f), (3.6f, 9), (5.8f, 10), (8, 9.6f), (10, 7.8f), (11.4f, 5.4f), (12.6f, 5), (13.8f, 6.4f)], 2, C.Clay);
                Pot(c, 8, [(6.9f, 10.35f), (8.9f, 9.2f)], 0.9f, C.Glaze);
                Pot(c, 8, [(3, 8.9f)], 0.6f, C.Glaze);
                Carving.Pair(s =>
                {
                    c.Box(V(8 + s * 1.7f, 7, 13.1f), V(1.5f, 1.5f, 0.6f), C.AmberLight, roll: 45);
                    c.Box(V(8 + s * 1.7f, 7, 13.35f), V(0.55f, 1.1f, 0.5f), C.Fur);
                    c.Taper([V(8 + s * 2.6f, 12.4f, 8), V(8 + s * 5, 11.8f, 8), V(8 + s * 5.2f, 9.6f, 8), V(8 + s * 4.3f, 8.6f, 8)], [1, 1.05f, 1.05f, 0.9f], C.Clay, 1.2f);
                });
                break;
        }

        void Drop(Vector3 at, float size, float yaw)
        {
            c.Soft(at, V(size, size * 0.86f, size * 0.94f), size * 0.2f, C.AmberDark, 4, yaw);
            c.Soft(at + V(0.1f, size * 0.1f, 0.14f), V(size * 0.8f, size * 0.8f, size * 0.86f), size * 0.17f, C.Amber, 4, yaw + 20);
            c.Box(at + V(-size * 0.14f, size * 0.49f, size * 0.14f), V(size * 0.34f, 0.3f, size * 0.24f), C.AmberLight, 0, yaw + 10);
        }
        void Sherd(Vector3 at, Vector3 size, float yaw, float roll)
        {
            c.Box(at, size, C.Clay, 3, yaw, roll);
            c.Box(at + V(0, size.Y * 0.5f, 0), V(size.X * 0.93f, size.Y * 0.5f, size.Z * 0.9f), C.Glaze, 3, yaw, roll);
            c.Box(at + V(size.X * 0.36f, 0, size.Z * 0.3f), V(size.X * 0.45f, size.Y * 0.86f, size.Z * 0.62f), C.Clay, 3, yaw + 38, roll);
            c.Box(at + V(size.X * -0.1f, size.Y * 0.78f, 0), V(size.X * 0.5f, 0.2f, 0.5f), C.IceLight, 3, yaw + 8, roll);
        }
    }

    /// <summary>Ein Dornenstern: drei Spitzen nach unten, eine nach oben.</summary>
    private static void Star(Carving c, Vector3 at, float turn, float size)
    {
        for (int k = 0; k < 4; k++)
        {
            float a = (turn + k * 120) * System.MathF.PI / 180;
            var way = k == 3 ? new Vector3(0.12f, 1, 0.05f) : new Vector3(System.MathF.Cos(a), -0.42f, System.MathF.Sin(a));
            c.Rod(at, at + way * (1.2f * size), 0.62f * size, 0.62f * size, C.Thorn);
            c.Rod(at + way * (1.1f * size), at + way * (2.3f * size), 0.32f * size, 0.32f * size, C.Root);
        }
    }

    /// <summary>
    /// Die Blöcke der Beute in Hand und Fach. Dornenstreu liegt am Boden so flach, dass die Faust sie ganz verdeckte: Hier ist sie eine Handvoll größerer Sterne.
    /// </summary>
    internal static IReadOnlyList<ModelBox>? LootBlockItem(ushort id) => id != MonsterLoot.Caltrops ? null : TrophyShape((-50, id, 0), () =>
    {
        var c = new Carving();
        Star(c, new(5.4f, 5.6f, 7), 15, 1.9f);
        Star(c, new(10.8f, 5.4f, 8.6f), 70, 1.8f);
        Star(c, new(7.8f, 9.4f, 8.8f), 40, 1.9f);
        return [.. c.Boxes().Select(b => LootSwatch(b, b.Tile))];
    });

    /// <summary>Der Kern des Erzrückens: ein Brocken, in dessen Rissen es glüht.</summary>
    private static void Heart(Carving c, Vector3 at, float s)
    {
        c.Soft(at, new Vector3(7.4f, 6.8f, 7) * s, 1.3f * s, C.Rock, 12, 20, 8);
        c.Soft(at + new Vector3(0.7f, 1.4f, 0.4f) * s, new Vector3(5.4f, 5, 5.8f) * s, 1.1f * s, C.Stone, -10, 48, 14);
        for (int i = 0; i < 6; i++) // die Risse stehen aus dem Stein heraus, rundherum
        {
            float a = (20 + i * 60) * System.MathF.PI / 180, h = (i % 3 - 1) * 1.5f;
            var way = new Vector3(System.MathF.Cos(a), 0, System.MathF.Sin(a));
            c.Box(at + (way * 3.35f + new Vector3(0, h, 0)) * s, new Vector3(0.9f, 3.4f, 0.8f) * s, C.Ember, 0, 90 - a * 180 / System.MathF.PI, i % 2 == 0 ? 32 : -28);
            c.Box(at + (way * 3.5f + new Vector3(0, h, 0)) * s, new Vector3(0.45f, 2.3f, 0.8f) * s, C.EmberBright, 0, 90 - a * 180 / System.MathF.PI, i % 2 == 0 ? 32 : -28);
        }
        c.Box(at + new Vector3(-0.6f, 3.75f, 0.7f) * s, new Vector3(3, 0.7f, 0.8f) * s, C.Ember, 0, 34);
        c.Box(at + new Vector3(-0.6f, 3.9f, 0.7f) * s, new Vector3(2, 0.7f, 0.4f) * s, C.EmberBright, 0, 34);
    }

    /// <summary>Reifkern: ein Stern aus Eisnadeln um eine klare Mitte.</summary>
    private static void Shard(Carving c, Vector3 at, float s)
    {
        c.Soft(at, new Vector3(4.6f, 5, 4.4f) * s, 1 * s, C.Ice, 14, 30, 20);
        c.Soft(at + new Vector3(0.2f, 0.5f, 0.3f) * s, new Vector3(3.6f, 4.4f, 3.8f) * s, 0.8f * s, C.IceLight, -20, 12, 40);
        (float X, float Y, float Z, float Long)[] needles =
        [
            (0.1f, 1, 0.1f, 7), (-0.15f, -1, 0.1f, 6), (1, 0.35f, 0.1f, 5.6f), (-1, 0.5f, -0.2f, 5.4f), (0.3f, 0.3f, 1, 5.2f), (-0.2f, 0.2f, -1, 5.2f),
            (0.8f, 1, 0.6f, 5), (-0.8f, 0.9f, 0.7f, 4.6f), (0.9f, -0.7f, -0.5f, 4.8f), (-0.9f, -0.6f, 0.4f, 4.6f), (0.5f, -0.9f, 0.9f, 4.2f), (-0.5f, 0.8f, -0.9f, 4.4f),
        ];
        for (int i = 0; i < needles.Length; i++)
        {
            var (x, y, z, far) = needles[i];
            var way = Vector3.Normalize(new Vector3(x, y, z));
            c.Rod(at + way * s, at + way * (far * 0.62f * s), 1.25f * s, 1.15f * s, i % 3 == 0 ? C.IceLight : C.Ice, i * 13);
            c.Rod(at + way * (far * 0.55f * s), at + way * (far * s), 0.6f * s, 0.55f * s, C.IceWhite, i * 13);
        }
    }

    /// <summary>Ein Kiemenast mit Fiedern zu beiden Seiten, zur Spitze heller.</summary>
    private static void Feather(Carving c, Vector3 root, Vector3 tip, float width)
    {
        var way = tip - root;
        var side = Vector3.Normalize(Vector3.Cross(way, Vector3.UnitZ));
        var bow = side * (width * 0.16f);
        c.Taper([root, Vector3.Lerp(root, tip, 0.5f) + bow, tip], [width * 0.24f, width * 0.18f, width * 0.07f], C.SkinPink);
        for (int i = 0; i < 9; i++)
        {
            float t = 0.16f + 0.095f * i, far = width * (1 - System.MathF.Abs(t - 0.45f) * 1.15f);
            var at = Vector3.Lerp(root, tip, t) + bow * (4 * t * (1 - t));
            foreach (int d in (int[])[-1, 1])
            {
                var end = at + side * (d * far) + way * 0.14f + new Vector3(0, 0, 0.5f * (i % 2));
                c.Rod(at, Vector3.Lerp(at, end, 0.6f), width * 0.105f, width * 0.08f, C.Gill, 45);
                c.Rod(Vector3.Lerp(at, end, 0.55f), end, width * 0.07f, width * 0.06f, C.GillBright, 45);
            }
        }
    }

    /// <summary>Rundes Gefäß um die Blockmitte: Schichten (Unterkante, Durchmesser), jede <paramref name="thick"/> hoch und achteckig aus zwei Quadern.</summary>
    private static void Pot(Carving c, float middle, (float Y, float Wide)[] rows, float thick, int field)
    {
        for (int i = 0; i < rows.Length; i++)
        {
            var (y, w) = rows[i];
            c.Box(new Vector3(middle, y + thick / 2, middle), new Vector3(w, thick, w * 0.62f), field, yaw: 3);
            c.Box(new Vector3(middle, y + thick / 2 + 0.03f, middle), new Vector3(w * 0.62f, thick + 0.05f, w - 0.05f), field, yaw: 3);
            c.Box(new Vector3(middle, y + thick / 2 - 0.02f, middle), new Vector3(w * 0.8f, thick + 0.09f, w * 0.82f), field, yaw: 3);
        }
    }

    /// <summary>Eine Wicklung aus Schnur um einen senkrechten Stab (<paramref name="slant"/>: um so viel Grad geneigt).</summary>
    private static void Lashing(Carving c, Vector3 at, float wide, int turns, float slant = 0)
    {
        for (int i = 0; i < System.Math.Max(1, turns); i++)
        {
            float a = slant * System.MathF.PI / 180;
            var up = new Vector3(System.MathF.Sin(a), System.MathF.Cos(a), 0) * ((i - (turns - 1) / 2f) * 0.62f);
            c.Box(at + up, new Vector3(wide - 0.07f * (i % 2), 0.6f, wide - 0.05f * (i % 2)), C.Cord, 0, 0, -slant + (i % 2 == 0 ? 3 : -3));
        }
    }

    // ---------------- Trophäen ----------------

    /// <summary>Ein Quader aus dem Netz der Figur: Mitte, halbe Kanten (in Blöcken), Farbe und Größe seiner Oberfläche.</summary>
    internal readonly record struct TrophyPiece(Vector3 At, Vector3 X, Vector3 Y, Vector3 Z, Vector3 Color, float Size);

    private static readonly Dictionary<EntityKind, TrophyPiece[]> TrophyPieces = [];

    /// <summary>Was an die Wand kommt: der Kopf mit allem, was daran wächst; beim Urnenkriecher ragt er aus dem Hals seiner Urne.</summary>
    private static bool OnTrophy(EntityKind kind, Joint joint) => joint is Joint.Head or Joint.Jaw or Joint.Eyes || kind switch
    {
        EntityKind.Bogmaw or EntityKind.Palegill or EntityKind.Crawler or EntityKind.Scurrier => joint is Joint.EarLeft or Joint.EarRight or Joint.Neck || kind == EntityKind.Palegill && joint is Joint.WingLeft or Joint.WingRight,
        EntityKind.Urnback => joint is Joint.MidLeft or Joint.MidRight or Joint.MidLeftLower or Joint.MidRightLower or Joint.MidLeftFoot or Joint.MidRightFoot or Joint.Neck,
        EntityKind.Hulk => joint is Joint.Neck or Joint.MidRight, // die Stirnplatten und der vorderste Erzzacken, ohne sie wäre der Kopf ein glatter Klotz
        _ => joint is Joint.EarLeft or Joint.EarRight,
    };

    /// <summary>Die Quader des Kopfs, aus dem fertigen Netz zurückgerechnet: je Quader sechs Flächen zu vier Punkten.</summary>
    internal static TrophyPiece[] TrophyParts(EntityKind kind)
    {
        lock (TrophyPieces)
        {
            if (TrophyPieces.TryGetValue(kind, out var known)) return known;
            var f = AnimalFigures.Of(kind)!;
            var list = new List<TrophyPiece>();
            for (int i = 0; i + 23 < f.Positions.Length; i += 24)
            {
                if (!OnTrophy(kind, f.Parts[i])) continue;
                Vector3 at = Vector3.Zero, color = Vector3.Zero;
                float glow = 0;
                for (int k = 0; k < 24; k++) (at, color, glow) = (at + f.Positions[i + k] / 24, color + f.Average[i + k] / 24, glow + f.Glow[i + k] / 24);
                // drei Richtungen senkrecht zueinander aus den Flächen, dazu wie weit der Quader in jede reicht
                var axes = new List<Vector3>();
                for (int k = 0; k < 24 && axes.Count < 3; k += 4)
                    if (axes.TrueForAll(a => MathF.Abs(Vector3.Dot(a, f.Normals[i + k])) < 0.5f)) axes.Add(f.Normals[i + k]);
                if (axes.Count < 3) continue;
                Vector3 Half(Vector3 a)
                {
                    float most = 0;
                    for (int k = 0; k < 24; k++) most = MathF.Max(most, Vector3.Dot(f.Positions[i + k] - at, a));
                    return a * most;
                }
                Vector3 x = Half(axes[0]), y = Half(axes[1]), z = Half(axes[2]);
                float size = x.Length() * y.Length() + y.Length() * z.Length() + z.Length() * x.Length();
                list.Add(new(at, x, y, z, Vector3.Min(Vector3.One, color * (kind == EntityKind.Hulk ? 1.5f : 1) * (1 + 0.35f * glow)), size));
            }
            return TrophyPieces[kind] = [.. list];
        }
    }

    /// <summary>Der Kopf vor dem Brett: das Gesicht nach +Z, der Hals am Holz (z = <paramref name="back"/>), höchstens <paramref name="size"/> Pixel breit und hoch.</summary>
    private static List<ModelBox> TrophyHead(EntityKind kind, float size, float back)
    {
        var parts = TrophyParts(kind);
        Vector3 low = new(float.MaxValue), high = new(float.MinValue);
        foreach (var p in parts)
        {
            var reach = Vector3.Abs(p.X) + Vector3.Abs(p.Y) + Vector3.Abs(p.Z);
            (low, high) = (Vector3.Min(low, p.At - reach), Vector3.Max(high, p.At + reach));
        }
        var span = high - low;
        float s = MathF.Min(size / MathF.Max(span.X, span.Y), 13 / span.Z); // nicht tiefer als ein knapper Block
        // Figuren sehen nach −Z, das Brett nach +Z: um die Hochachse gewendet
        Vector3 Turn(Vector3 v) => new(-v.X, v.Y, -v.Z);
        var shift = new Vector3(8 + s * (low.X + high.X) / 2, 8 - s * (low.Y + high.Y) / 2, back + s * high.Z);
        var colors = C.TrophyColors(Array.IndexOf(MonsterLoot.Kinds, kind));
        int first = MonsterLoot.LootTiles * 16 + Array.IndexOf(MonsterLoot.Kinds, kind) * C.TrophyFields;
        var list = new List<ModelBox>();
        foreach (var p in parts)
        {
            Vector3 x = Turn(p.X) * s, y = Turn(p.Y) * s, z = Turn(p.Z) * s;
            if (MathF.Max(x.Length(), MathF.Max(y.Length(), z.Length())) < 0.12f) continue; // Haare, die man nicht mehr sieht
            var b = Turned(Turn(p.At) * s + shift, x, y, z, 0);
            list.Add(LootSwatch(b, first + C.Nearest(colors, p.Color)));
        }
        return list;
    }

    /// <summary>An der Halterung, die in diese Richtung hängt.</summary>
    private static IReadOnlyList<ModelBox> TrophyOnMount(EntityKind kind, int facing) =>
        TrophyShape((-30 - facing, (int)kind, 0), () => [.. TurnFront(facing, TrophyHead(kind, 13, 1.7f))]);

    /// <summary>In der Hand, im Fach und am Boden: der Kopf auf einer kleinen Holzscheibe.</summary>
    private static ModelBox[] TrophyInHand(EntityKind kind) => TrophyShape((-40, (int)kind, 0), () =>
    {
        var c = new Carving();
        c.Box(new Vector3(8, 8, 2), new Vector3(11, 7.4f, 1.6f), C.Wood);
        c.Box(new Vector3(8, 8, 1.95f), new Vector3(7.4f, 11, 1.5f), C.Wood);
        c.Box(new Vector3(8, 8, 2.05f), new Vector3(9.6f, 9.6f, 1.58f), C.Wood);
        c.Box(new Vector3(8, 8, 2.2f), new Vector3(8.4f, 8.4f, 1.6f), C.Root);
        return [.. c.Boxes().Select(b => LootSwatch(b, b.Tile)), .. TrophyHead(kind, 12, 2.7f)];
    });
}
