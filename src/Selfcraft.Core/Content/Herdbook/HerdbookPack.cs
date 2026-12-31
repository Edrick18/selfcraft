using Selfcraft.Core.Entities;
using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content.Herdbook;

/// <summary>
/// Paket Herdbook: was die Tierrassen an Dingen mitbringen. Felle und Eier tragen ihre Rasse am Stapel (<see cref="BreedMarks"/>), dazu Trophäen
/// (<see cref="Trophies"/>). Die Rassen selbst stehen in <see cref="Breeds"/>, was Hühner können in <see cref="HenHabits"/>, das Vlies in <c>Content/Wool/Fleece</c>.
/// Bereiche: Gegenstände 29980–29999, Rezepte 54900–54949, Proben 11200–11249, keine Blöcke.
/// </summary>
public sealed partial class HerdbookPack : ContentPack
{
    public const ushort First = 29980, End = 30000;

    public override ContentId Id => ContentId.Herdbook;
    public override ushort FirstItem => First;
    public override int ItemSpan => End - First;
    public override int FirstRecipe => 54900;
    public override int RecipeSpan => 50;
    public override int FirstProbe => 11200;

    /// <summary>Das Paket hat keine Blöcke; so liegt der gerechnete Bereich niemandem im Weg.</summary>
    public override int BlockSpan => 0;

    public static bool IsItem(ushort id) => id is >= First and < End;

    public override int TileCount => HerdbookTiles.Count;

    public override (byte R, byte G, byte B, byte A) Texel(int index, int x, int y) => HerdbookTiles.Texel(index, x, y);

    public override IEnumerable<ItemDef> Items() =>
    [
        new(Trophies.Raw, "raw_trophy", "Rohe Trophäe", FirstTile),
        new(Trophies.Stuffed, "trophy", "Trophäe", FirstTile),
    ];

    /// <summary>Wie Rüstungsteile und Köpfe: sperrig.</summary>
    public override IEnumerable<(int Size, ushort[] Items)> StackRows() => [(8, [Trophies.Raw, Trophies.Stuffed])];

    /// <summary>Roh hält sie wie ein rohes Fell.</summary>
    public override (double FreshHours, double TransitionHours, double Rot)? Perish(ushort id) => id == Trophies.Raw ? (120, 24, 1) : null;

    public override IReadOnlyList<ModelBox>? ItemForm(ushort id) => Trophies.Is(id) ? Models.TrophyForm(id, Trophies.Mark(EntityKind.Raccoon, Breeds.Raccoon, true)) : null;
}
