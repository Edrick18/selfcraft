namespace Selfcraft.Core.Content;

/// <summary>Die Kacheln des Pakets Relics (gemalt in <c>TextureAtlas.Relics.cs</c>).</summary>
public static class RelicTiles
{
    /// <summary>Baustoffe der Wracks in der Reihenfolge ihrer Kennungen ab <see cref="RelicIds.ShipPlanks"/>.</summary>
    public const int Stuff = 0;

    /// <summary>Sockel: Holz, Stein, Marmor, je Seite und Oberseite.</summary>
    public const int Plinth = 8;

    /// <summary>Gestein, aus dem ein Fossil schaut: Gestein · 3 + Art.</summary>
    public const int Buried = 14;

    public const int Bone = Buried + RelicIds.HostCount * RelicIds.Families, DustyBone = Bone + 1, Shell = Bone + 2, Carbon = Bone + 3, Mother = Bone + 4, Dark = Bone + 5, Hair = Bone + 6;

    /// <summary>Platten mit Abdruck: Farn, Fisch, Libelle, Blatt.</summary>
    public const int Print = Bone + 7;

    public const int Count = Print + 4;

    /// <summary>Ohne im Verzeichnis nachzuschlagen: auch während die Blockliste entsteht.</summary>
    public static int Tile(int k) => World.BlockRegistry.TileContent0 + ContentPacks.TileOffset(ContentId.Relics) + k;

    public static bool IsTile(int tile) => tile >= Tile(0) && tile < Tile(Count);
}
