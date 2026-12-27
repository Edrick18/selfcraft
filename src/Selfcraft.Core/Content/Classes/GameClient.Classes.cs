using Selfcraft.Core.Content.Classes;
using Selfcraft.Core.Items;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Client;

// Die Klasse in der Welt des Spiels (Paket Classes): was der Server sagt, und was das Spiel darum bittet.
public sealed partial class GameClient
{
    /// <summary>Die gewählte Klasse, so wie sie der Server kennt; ob sie wirkt, sagt <see cref="ClassStats"/>.</summary>
    public ClassId ChosenClass { get; private set; }

    /// <summary>Darf man (noch) wählen?</summary>
    public bool MayChooseClass { get; private set; }

    /// <summary>Die Werte, die gerade gelten: in einer Welt ohne Klassen die des Bürgers.</summary>
    public ClassStats ClassStats => Rules.CharacterClasses ? ClassStats.Of(ChosenClass) : ClassStats.Commoner;

    /// <summary>Darf man das Rezept herstellen (Regel „Klassenrezepte“)?</summary>
    public bool MayCraft(Recipe r) => ClassRecipes.Allowed(r, ChosenClass, Rules);

    /// <summary>Die Rüstungslast samt Klasse (<see cref="ClassStats.Burden"/>).</summary>
    public Burden ClassBurden(Burden armor) => ClassStats.Burden(armor);

    /// <summary>Faktor auf das Abbautempo an diesem Block: Die Klasse zählt nur bei Stein und Erz.</summary>
    public double ClassMining(BlockDef block) => block.Material == BlockMaterial.Stone ? ClassStats.Factor(ClassStat.Mining) : 1;

    internal void ApplyClasses(ContentMsg msg)
    {
        if (msg is ClassMsg m) (ChosenClass, MayChooseClass) = (m.Class, m.Choosing);
    }

    public void ChooseClass(ClassId id) => SendContent(new ChooseClassMsg(id));
}
