namespace Selfcraft.Core.Help;

public static partial class Lexicon
{
    /// <summary>Artikel der Moderne sowie Boote, Angeln und Fische, je Gruppe in ihrer Datei.</summary>
    private static IEnumerable<LexiconPage> ModernPages() => [.. GlazingPages(), .. ChipsPages(), .. ControlsPages(), .. EstatePages(), .. CellsPages(), .. OutfitPages(),
        .. BoatsPages(), .. AnglingPages(), .. FishesPages(), .. WaterworldPages(), .. FurniturePages(), .. MasonryPages(), .. ShapesPages(), .. ChimneyPages(), .. RoofsPages(), .. ShelvesPages(), .. GroundPilesPages(),
        .. RollingPages(), .. SteamPages(), .. RailPages(), .. RockPages(), .. StainlessPages(), .. IcePages(), .. EarthenPages(), .. MachineToolPages(), .. BagPages(), .. StuffPages(),
        .. BerryPages(), .. MushroomPages(), .. ShroomFarmPages()];
}
