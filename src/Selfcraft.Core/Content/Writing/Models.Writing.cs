using Selfcraft.Core.Content;
using Selfcraft.Core.Items;

namespace Selfcraft.Core.Meshing;

/// <summary>Die Körper des Pakets Writing: Sieb (Werkzeug), die Dinge zum Schreiben und der Wegweiser.</summary>
public static partial class Models
{
    private static int WritingTile(int index) => ContentPacks.Of(ContentId.Writing).FirstTile + index;

    /// <summary>Das Sieb ist ein Werkzeug mit Stiel: ein Rahmen mit Leinengewebe, die Faust bei <see cref="ToolGrip"/>.</summary>
    private static List<ModelBox>? WritingTool(ushort id)
    {
        if (id != WritingIds.Sieve) return null;
        int wood = WritingTile(WritingArt.SieveWood), mesh = WritingTile(WritingArt.SieveMesh);
        return
        [
            new ModelBox(-0.6f, -9, -0.6f, 0.6f, 0, 0.6f, wood),       // Stiel
            new ModelBox(-4.2f, 0, -0.6f, 4.2f, 1.2f, 0.6f, wood),     // Rahmen unten
            new ModelBox(-4.2f, 7.8f, -0.6f, 4.2f, 9, 0.6f, wood),     // oben
            new ModelBox(-4.2f, 1.2f, -0.6f, -3, 7.8f, 0.6f, wood),    // links
            new ModelBox(3, 1.2f, -0.6f, 4.2f, 7.8f, 0.6f, wood),      // rechts
            new ModelBox(-3, 1.2f, -0.1f, 3, 7.8f, 0.1f, mesh),        // Gewebe
        ];
    }

    /// <summary>Gegenstände ohne Stiel (0 bis 16): Brei, Pergament, Tinte mit Feder und die Bücher.</summary>
    internal static IReadOnlyList<ModelBox>? WritingItemForm(ushort id)
    {
        var list = new List<ModelBox>();
        void B(float x0, float y0, float z0, float x1, float y1, float z1, int tile) => list.Add(new ModelBox(x0, y0, z0, x1, y1, z1, tile));
        if (id == WritingIds.Pulp)
        {
            int pulp = WritingTile(WritingArt.Pulp);
            B(3, 0, 4, 13, 2.5f, 12, pulp);
            B(4.5f, 2.5f, 5.5f, 11, 4, 10.5f, pulp);
            B(2, 0, 7, 4, 1.4f, 10.5f, pulp);
            B(9.5f, 4, 6.5f, 11.5f, 4.8f, 9, pulp);
            return list;
        }
        if (id == WritingIds.Parchment)
        {
            int sheet = WritingTile(WritingArt.Parchment);
            B(3, 0, 3, 13, 0.6f, 13, sheet);
            B(2.6f, 0.6f, 11.6f, 13.4f, 2.4f, 13.4f, sheet);   // hinten eingerollt
            B(2.8f, 0.6f, 2.6f, 13.2f, 1.6f, 4, sheet);        // vorn leicht gewellt
            return list;
        }
        if (id == WritingIds.InkAndQuill)
        {
            int clay = WritingTile(WritingArt.Clay), ink = WritingTile(WritingArt.Ink), feather = WritingTile(WritingArt.Feather);
            B(4, 0, 4, 12, 1, 12, clay);
            B(4, 1, 4, 12, 4, 5, clay);
            B(4, 1, 11, 12, 4, 12, clay);
            B(4, 1, 5, 5, 4, 11, clay);
            B(11, 1, 5, 12, 4, 11, clay);
            B(5, 1, 5, 11, 3, 11, ink);
            list.Add(new ModelBox(8.6f, 2, 7.8f, 9.2f, 15, 8.2f, feather, RotZ: -28, Ox: 8.9f, Oy: 2, Oz: 8));       // Kiel
            list.Add(new ModelBox(7.2f, 7.5f, 7.9f, 10.6f, 14, 8.1f, feather, RotZ: -28, Ox: 8.9f, Oy: 2, Oz: 8));   // Fahne
            return list;
        }
        if (WritingIds.IsBook(id))
        {
            int cover = WritingTile(WritingArt.Cover(id)), pages = WritingTile(WritingArt.Edges);
            B(3, 0, 4, 13, 1.1f, 12, cover);                  // Rücken unten
            B(3.6f, 1.1f, 4.4f, 12.6f, 3.3f, 11.6f, pages);   // Seiten
            B(3, 3.3f, 4, 13, 4.4f, 12, cover);               // Deckel
            B(2.4f, 0, 4, 3.6f, 4.4f, 12, cover);             // Buchrücken
            return list;
        }
        return null;
    }

    /// <summary>Wohin Brett <paramref name="direction"/> (0 Norden, im Uhrzeigersinn) gedreht ist: Die Grundform zeigt nach Osten.</summary>
    public static float SignpostTurn(int direction) => -45 * (direction - 2);

    /// <summary>Höhe der Bretter über dem unteren Block: die geraden sitzen oben, die schrägen darunter.</summary>
    public static (float Low, float High) SignpostBoard(int direction) => direction % 2 == 0 ? (23, 27) : (17, 21);

    /// <summary>Wie weit die Bretter vom Pfosten (Blockmitte) reichen (Pixel).</summary>
    public const float SignpostFrom = 1.5f, SignpostTo = 17;

    private static void SignpostBoardBoxes(List<ModelBox> list, int direction, float below, int tile)
    {
        var (y0, y1) = SignpostBoard(direction);
        y0 -= below;
        y1 -= below;
        float turn = SignpostTurn(direction), mid = 8;
        list.Add(new ModelBox(mid + SignpostFrom, y0, 7.5f, mid + SignpostTo, y1, 8.5f, tile, RotY: turn, Ox: 8, Oz: 8));
        list.Add(new ModelBox(mid + SignpostTo, y0 + 1, 7.5f, mid + SignpostTo + 2, y1 - 1, 8.5f, tile, RotY: turn, Ox: 8, Oz: 8)); // Spitze
    }

    /// <summary>Die Körper des Wegweisers; null für alles andere. Der untere Block trägt die schrägen Bretter, der obere die geraden.</summary>
    public static IReadOnlyList<ModelBox>? SignpostModel(ushort id)
    {
        if (!WritingIds.IsSignpost(id)) return null;
        int post = WritingTile(WritingArt.Post), board = WritingTile(WritingArt.Board);
        var list = new List<ModelBox>();
        if (WritingIds.IsTop(id))
        {
            int mask = id - WritingIds.SignpostTop;
            list.Add(new ModelBox(6, 0, 6, 10, 14, 10, post));
            list.Add(new ModelBox(5.5f, 14, 5.5f, 10.5f, 15.2f, 10.5f, post));
            for (int i = 0; i < 4; i++)
                if ((mask >> i & 1) != 0) SignpostBoardBoxes(list, 2 * i, 16, board);
            return list;
        }
        list.Add(new ModelBox(6, 0, 6, 10, 16, 10, post));
        if (id == WritingIds.Signpost) // in der Hand und im Gepäck: Pfosten mit zwei Brettern
        {
            list.Add(new ModelBox(9.5f, 9, 7.5f, 15.5f, 12, 8.5f, board));
            list.Add(new ModelBox(0.5f, 12.5f, 7.5f, 6.5f, 15.5f, 8.5f, board));
            return list;
        }
        int diagonal = id - WritingIds.SignpostFoot;
        for (int i = 0; i < 4; i++)
            if ((diagonal >> i & 1) != 0) SignpostBoardBoxes(list, 2 * i + 1, 0, board);
        return list;
    }
}
