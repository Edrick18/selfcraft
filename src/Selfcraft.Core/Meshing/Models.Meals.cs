using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>Formen der Mahlzeiten (<see cref="Meals"/>): Steintopf leer, gefüllt und versiegelt; Suppe und Marmelade in den Formen von Kochtopf und Schüssel.</summary>
public static partial class Models
{
    private static IReadOnlyList<ModelBox>? MealForm(ushort id) =>
        id is ItemIds.RawCrock or ItemIds.Crock || Cooking.IsCrockMeal(id) ? Separate(CrockForm(id))
        : Cooking.IsPotMeal(id) ? Separate(PotForm(id))
        : Cooking.IsBowlMeal(id) ? Separate(BowlForm(id))
        : null;

    /// <summary>Die Mahlzeit von oben, wie sie im Gefäß steht.</summary>
    private static int MealSurface(MealKind k) => k switch
    {
        MealKind.Soup => Meals.TileOf(Meals.TileSoup),
        MealKind.Jam => Meals.TileOf(Meals.TileJam),
        _ => VT(VesselForms.MeatStew + (int)k),
    };

    /// <summary>Dasselbe für die kleinen Stücke am Boden und auf dem Feuer.</summary>
    private static int MealTop(ushort id) => Cooking.MealOf(id) is MealKind.Soup or MealKind.Jam ? MealSurface(Cooking.MealOf(id)) : BlockRegistry.TileMealTop;

    /// <summary>
    /// Steintopf: hoch und gerade, unten graues Steinzeug, oben braun glasiert, kurzer Hals mit zwei Ösen. Gefüllt trägt er vorn ein Schildchen in
    /// der Farbe des Inhalts, versiegelt einen Deckel, unter dem das Wachs hervorquillt.
    /// </summary>
    private static List<ModelBox> CrockForm(ushort id)
    {
        bool raw = id == ItemIds.RawCrock, meal = Cooking.IsCrockMeal(id), closed = Cooking.IsSealed(id);
        int body = raw ? BlockRegistry.TileClay : Meals.TileOf(Meals.TileStoneware), glaze = raw ? BlockRegistry.TileClay : Meals.TileOf(Meals.TileGlaze);
        var list = new List<ModelBox>();
        Octa(list, 3.7f, 3.2f, 4.0f, body);
        Octa(list, 4.4f, 4.0f, 7.4f, body);
        Octa(list, 4.5f, 7.4f, 9.4f, glaze);
        Octa(list, 3.9f, 9.4f, 10.0f, glaze);
        Ring(list, 4.1f, 0.8f, 10.0f, 11.3f, glaze, glaze);
        if (!closed) Octa(list, 3.4f, 9.6f, meal ? 10.8f : 10.3f, meal ? MealSurface(Cooking.MealOf(id)) : raw ? VT(VesselForms.InsideRaw) : Meals.TileOf(Meals.TileCrockInside));
        foreach (int side in new[] { -1, 1 }) // die Ösen am Hals
        {
            float a = 8 + side * 4.3f, b = 8 + side * 5.4f;
            list.Add(new(MathF.Min(a, b), 7.9f, 7.1f, MathF.Max(a, b), 9.0f, 8.9f, glaze));
        }
        if (closed)
        {
            int wax = Meals.TileOf(Meals.TileSeal);
            Octa(list, 4.35f, 11.0f, 11.7f, wax);
            foreach (var (x, z, down, wide) in new[] { (6.6f, 12.15f, 1.5f, 0.9f), (9.3f, 12.15f, 0.8f, 0.7f), (12.15f, 6.9f, 1.2f, 0.8f), (12.15f, 9.4f, 1.9f, 0.9f), (6.8f, 3.85f, 1.3f, 0.8f), (3.85f, 8.6f, 1.6f, 0.9f) })
                list.Add(new(x - wide / 2, 11.3f - down, z - wide / 2, x + wide / 2, 11.4f, z + wide / 2, wax)); // Tropfen
            Octa(list, 3.6f, 11.7f, 12.5f, glaze);
            Octa(list, 1.2f, 12.5f, 13.5f, body);
        }
        if (meal) CrockLabel(list, 8, 5.9f, 12.4f, 1, MealSurface(Cooking.MealOf(id)));
        return list;
    }

    /// <summary>Das Schildchen vorn am Steintopf: helles Leinen, darauf ein Klecks in der Farbe des Inhalts.</summary>
    private static void CrockLabel(List<ModelBox> list, float x, float y, float z, float size, int content)
    {
        list.Add(new(x - 1.6f * size, y - 1.2f * size, z, x + 1.6f * size, y + 1.2f * size, z + 0.2f * size, Meals.TileOf(Meals.TileLabel)));
        list.Add(new(x - 1.0f * size, y - 0.7f * size, z + 0.1f * size, x + 1.0f * size, y + 0.7f * size, z + 0.36f * size, content));
    }

    /// <summary>Der Steintopf als Stück für ein Viertel am Boden (um die Mitte, Boden y = 0).</summary>
    private static List<ModelBox> CrockPiece(ushort id)
    {
        bool raw = id == ItemIds.RawCrock, meal = Cooking.IsCrockMeal(id), closed = Cooking.IsSealed(id);
        int body = raw ? BlockRegistry.TileClay : Meals.TileOf(Meals.TileStoneware), glaze = raw ? BlockRegistry.TileClay : Meals.TileOf(Meals.TileGlaze);
        var list = new List<ModelBox> { new(-2.5f, 0, -2.5f, 2.5f, 0.5f, 2.5f, body), new(-2.8f, 0.5f, -2.8f, 2.8f, 3.4f, 2.8f, body), new(-2.85f, 3.4f, -2.85f, 2.85f, 5.2f, 2.85f, glaze) };
        list.AddRange(Vessel(2.8f, 5.2f, 6.4f, glaze, closed ? -1 : meal ? MealTop(id) : raw ? VT(VesselForms.InsideRaw) : Meals.TileOf(Meals.TileCrockInside)).Skip(1));
        if (closed)
        {
            list.Add(new(-2.55f, 6.2f, -2.55f, 2.55f, 6.7f, 2.55f, Meals.TileOf(Meals.TileSeal)));
            foreach (var (x, z, down) in new[] { (-1.1f, 2.4f, 1.1f), (1.3f, 2.4f, 0.7f), (2.4f, -0.6f, 0.9f), (-2.4f, 0.8f, 1.2f) })
                list.Add(new(x - 0.3f, 6.3f - down, z - 0.3f, x + 0.3f, 6.4f, z + 0.3f, Meals.TileOf(Meals.TileSeal)));
            list.Add(new(-2.1f, 6.7f, -2.1f, 2.1f, 7.3f, 2.1f, glaze));
            list.Add(new(-0.7f, 7.3f, -0.7f, 0.7f, 8.0f, 0.7f, body));
        }
        if (meal) CrockLabel(list, 0, 2.0f, 2.8f, 0.8f, MealSurface(Cooking.MealOf(id)));
        return list;
    }
}
