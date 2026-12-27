namespace Selfcraft.Core.Content;

/// <summary>
/// Paket Wildlife (2): Fuchs, Waschbär, Hyäne, Gazelle und Wapiti (<see cref="NewAnimals"/>). Die Arten hängen an den gemeinsamen Tabellen (Arten, Nachwuchs,
/// Wesen, Vorkommen, Fallen); hier stehen ihre Artikel im Lexikon.
/// </summary>
public sealed class WildlifePack : ContentPack
{
    public override ContentId Id => ContentId.Wildlife;

    public override IEnumerable<Selfcraft.Core.Help.LexiconPage> Pages() => WildlifePages.All();
}
