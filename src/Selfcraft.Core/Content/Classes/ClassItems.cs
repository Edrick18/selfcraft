using Selfcraft.Core.Content.Classes;
using Selfcraft.Core.Content.Thrown;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Items
{
    /// <summary>Gegenstände des Pakets Classes (23400–23599): was nur der Wächter fertigt (Vintage Story: „blackguard“).</summary>
    public static partial class ItemIds
    {
        public const ushort GuardBlade = 23400, GuardShield = 23401;
    }
}

namespace Selfcraft.Core.Content.Classes
{
    using Selfcraft.Core.Items;

    /// <summary>
    /// Welches Rezept nur für eine Klasse ist (wie in Vintage Story, abschaltbar mit der Regel „Klassenrezepte“). Gebunden ist nur, was Vintage Story auch
    /// bindet: die Schleuder und neue Wege. Was wärmt, stellt jede Klasse her, und die bisherigen Wege bleiben allen.
    /// </summary>
    public static class ClassRecipes
    {
        /// <summary>Nummern im Bereich des Pakets (<see cref="ContentPacks.RecipesFrom"/>).</summary>
        public static readonly int First = ContentPacks.RecipesFrom + (int)ContentId.Classes * ContentPacks.RecipesPerPack;

        /// <summary>Die neuen Wege des Jägers: Behelfsbogen, Kompositbogen, Steinpfeil ohne Feder.</summary>
        public static int SimpleBow => First;
        public static int CompositeBow => First + 1;
        public static int BareArrow => First + 2;
        public static int Blade => First + 3;
        public static int Shield => First + 4;

        /// <summary>Der neue Weg des Schneiders: Nähzeug ohne Knochennadel.</summary>
        public static int TailorKit => First + 5;

        /// <summary>So viel Haltbarkeit fehlt dem Behelfsbogen: Er hält wie der grobe Bogen in Vintage Story 180 statt 240 Schüsse.</summary>
        public const int CrudeBowWear = 60;

        /// <summary>Die Eigenschaft, die ein Rezept braucht, sonst null.</summary>
        public static TraitId? TraitFor(Recipe r) => TraitFor(r.Id, r.Output.Id);

        public static TraitId? TraitFor(int recipe, ushort output)
        {
            if (recipe == SimpleBow || recipe == CompositeBow || recipe == BareArrow) return TraitId.Bowyer;
            if (recipe == TailorKit) return TraitId.Clothier;
            if (output == ThrownItems.Sling) return TraitId.Improviser;
            return output is ItemIds.GuardBlade or ItemIds.GuardShield ? TraitId.Merciless : null;
        }

        /// <summary>Darf jemand dieser Klasse das in einer Welt mit diesen Regeln herstellen? Ohne Klassen oder ohne die Regel darf es jeder.</summary>
        public static bool Allowed(Recipe r, ClassId of, WorldSettings rules) =>
            !rules.CharacterClasses || !rules.ClassExclusiveRecipes || TraitFor(r) is not { } trait || CharacterClasses.Get(of).Has(trait);

        /// <summary>Die Rezepte des Pakets.</summary>
        internal static IEnumerable<Recipe> All()
        {
            ushort stick = ItemIds.Stick, cord = ItemIds.Cordage, sinew = ItemIds.FlaxString;
            // Bogen aus Stöcken und Zwirn, ohne Schnitzbock (Vintage Story: „bow-crude“, _ST/S_T/_ST)
            yield return new(SimpleBow, new ItemStack(ItemIds.SimpleBow, 1, CrudeBowWear), [stick, cord, stick, cord, stick, cord]) { Shape = "_##/#_#/_##" };
            // Vintage Story: „bow-recurve“ MFT/BLT/MFT mit Fleisch, Knochen, trockenem Stab und Leder
            yield return new(CompositeBow, new ItemStack(ItemIds.CompositeBow, 1),
                [ItemIds.RawMeat, ItemIds.Bone, sinew, ItemIds.SeasonedStave, ItemIds.Leather, sinew, ItemIds.RawMeat, ItemIds.Bone, sinew]) { Shape = "###/###/###" };
            // Vintage Story: „arrow-crude“, Spitze auf Stock ohne Feder; fliegt wie der Steinpfeil
            yield return new(BareArrow, new ItemStack(ItemIds.StoneArrow, 1), [ItemIds.StoneArrowhead, stick]) { Shape = "#/#" };
            // Vintage Story: „sewingkit“ FFS,FF_, nur Schneider: vier Zwirn und ein Stock. Das Rezept mit Knochennadel bleibt allen (Flicken, Rüstungsständer).
            yield return new(TailorKit, new ItemStack(ItemIds.SewingKit, 1), [cord, cord, stick, cord, cord]) { Shape = "###/##_" };
            // Vintage Story: „blade-blackguard-iron“ TC,S_ aus kurzer Klinge, Kohle und Stock
            yield return new(Blade, new ItemStack(ItemIds.GuardBlade, 1), [ItemIds.IronPlate, ItemIds.Charcoal, stick]) { Shape = "##/#_", Amounts = [2, 1, 1] };
            // Vintage Story: „shield-blackguard“ CPC/VBV/LVL aus Kohle, Blech, Brettern und Leder
            ushort coal = ItemIds.Charcoal, plate = ItemIds.IronPlate, leather = ItemIds.Leather, board = Recipes.AnyBoard;
            yield return new(Shield, new ItemStack(ItemIds.GuardShield, 1), [coal, plate, coal, board, plate, board, leather, board, leather]) { Shape = "###/###/###" };
        }
    }
}
