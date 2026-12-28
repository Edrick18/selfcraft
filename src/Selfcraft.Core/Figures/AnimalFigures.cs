using System.Collections.Concurrent;
using System.Numerics;
using Selfcraft.Core.Entities;

namespace Selfcraft.Core.Figures;

/// <summary>
/// Tiere und Monster als kantige Figuren aus Quadern mit Gelenken, je Art, Variante (Männchen, Weibchen, Junges) und Rasse eine. Vorn ist −Z, die Füße stehen auf y = 0.
/// Die Maße richten sich nach dem Körper auf dem Server (<see cref="CreatureDef.Height"/>), damit Treffer sitzen, wo man das Tier sieht.
/// </summary>
public static partial class AnimalFigures
{
    private static readonly ConcurrentDictionary<(EntityKind, byte, byte), Figure?> Made = new();

    /// <summary>Die Figur einer Art, oder null, wenn sie keine hat (Karren). Einmal gebaut, danach aus dem Speicher.</summary>
    public static Figure? Of(EntityKind kind, byte variant = 0, byte breed = 0) => Made.GetOrAdd((kind, variant, breed), k => Make(k.Item1, k.Item2, k.Item3));

    /// <summary>Alle Figuren im Voraus bauen (im Hintergrund), damit das erste Tier nicht stockt.</summary>
    public static void Prepare()
    {
        foreach (var kind in Enum.GetValues<EntityKind>())
            for (byte breed = 0; breed < Breeds.Count(kind); breed++)
                for (byte variant = 0; variant < Variants(kind); variant++) Of(kind, variant, breed);
    }

    /// <summary>Wie viele Varianten eine Tierart hat: Männchen, Weibchen, Junge; beim Huhn fünf, beim Hasen Sommer- und Winterkleid.</summary>
    public static int Variants(EntityKind kind) => kind == EntityKind.Chicken ? 5 : kind == EntityKind.Hare ? Livestock.WinterCoat + Livestock.BabyFemale + 1 : Livestock.HasVariants(kind) ? 4 : WaterCreatures.Variants(kind);

    private static Figure? Make(EntityKind kind, byte variant, byte breed) => kind switch
    {
        EntityKind.Deer => variant == Livestock.BabyFemale ? Of(kind, Livestock.Baby, breed) : Deer(variant, breed),
        EntityKind.Pig => Pig(variant, breed),
        EntityKind.Wolf => Wolf(variant, breed),
        EntityKind.Bear => variant == Livestock.BabyFemale ? Of(kind, Livestock.Baby, breed) : Bear(variant, breed),
        EntityKind.Hare => HareLook(variant, breed) is var look && look != variant ? Of(kind, look, breed) : Hare(variant, breed),
        EntityKind.Chicken => Chicken(variant),
        EntityKind.Sheep => Sheep(variant, breed),
        EntityKind.Goat => Goat(variant, breed),
        EntityKind.Cattle => Cattle(variant, breed),
        EntityKind.Mudwalker => Mudwalker(),
        EntityKind.Crawler => Crawler(),
        EntityKind.Spitter => Spitter(),
        EntityKind.Scurrier => Scurrier(),
        EntityKind.Hulk => Hulk(),
        EntityKind.Crayfish => Crayfish(),
        EntityKind.ShoreCrab => ShoreCrab(),
        EntityKind.Frog => Frog(),
        EntityKind.Duck => Duck(variant == WaterCreatures.Drake),
        EntityKind.Jellyfish => Jellyfish(),
        EntityKind.Dolphin => Dolphin(), // AnimalFigures.Sea.cs
        EntityKind.Seal => Seal(),
        EntityKind.SeaTurtle => SeaTurtle(),
        EntityKind.Ray => Ray(),
        EntityKind.Octopus => Octopus(),
        EntityKind.ReefShark => ReefShark(),
        EntityKind.Whale => Whale(),
        EntityKind.Gull => Gull(), // AnimalFigures.ShoreBirds.cs
        EntityKind.Heron => Heron(),
        EntityKind.Wapiti => variant == Livestock.BabyFemale ? Of(kind, Livestock.Baby, breed) : Deer(variant, Breeds.RedDeer, DeerLook.Elk),
        EntityKind.Gazelle => variant == Livestock.BabyFemale ? Of(kind, Livestock.Baby, breed) : Deer(variant, 0, DeerLook.Gazelle),
        EntityKind.Fox => variant == Livestock.BabyFemale ? Of(kind, Livestock.Baby, breed) : Fox(variant, breed), // Content/Wildlife
        EntityKind.Raccoon => variant == Livestock.BabyFemale ? Of(kind, Livestock.Baby, breed) : Raccoon(variant),
        EntityKind.Hyena => variant == Livestock.BabyFemale ? Of(kind, Livestock.Baby, breed) : Hyena(variant),
        _ => null,
    };

    // ---------------- Gemeinsame Teile ----------------

    /// <summary>Gelenk der Seite: <paramref name="left"/> für −1, sonst das nächste (rechte).</summary>
    private static Joint Of(int side, Joint left) => side < 0 ? left : left + 1;

    /// <summary>Die Gelenke für Rumpf, Hals, Kopf, Kiefer, Augen, Ohren und Schwanz.</summary>
    private static void Spine(FigureBuilder b, Vector3 body, Vector3 neck, Vector3 head, Vector3 jaw, Vector3 eyes, Vector3 ear, Vector3 tail, Vector3 tailTip)
    {
        void P(Joint j, Joint? parent, Vector3 at) => b.Pivot(j, parent, at.X, at.Y, at.Z);
        P(Joint.Body, null, body);
        P(Joint.Neck, Joint.Body, neck);
        P(Joint.Head, Joint.Neck, head);
        P(Joint.Jaw, Joint.Head, jaw);
        P(Joint.Eyes, Joint.Head, eyes);
        P(Joint.EarLeft, Joint.Head, ear with { X = -ear.X });
        P(Joint.EarRight, Joint.Head, ear);
        P(Joint.Tail, Joint.Body, tail);
        P(Joint.TailTip, Joint.Tail, tailTip);
    }

    /// <summary>Die Gelenke eines Beinpaars: Schulter oder Hüfte, Knie oder Sprunggelenk, Fuß.</summary>
    private static void LegPivots(FigureBuilder b, Joint left, Vector3 hip, Vector3 knee, Vector3 foot) => FigureBuilder.Both(s =>
    {
        b.Pivot(Of(s, left), Joint.Body, s * hip.X, hip.Y, hip.Z);
        b.Pivot(Of(s, left + 4), Of(s, left), s * knee.X, knee.Y, knee.Z);
        b.Pivot(Of(s, left + 8), Of(s, left + 4), s * foot.X, foot.Y, foot.Z);
    });

    /// <summary>
    /// Augen als dunkle Vierecke seitlich am Kopf mit einem Glanzpunkt vorn oben; <paramref name="size"/> ist Länge und Höhe,
    /// <paramref name="iris"/> färbt den hinteren Teil (Wolf, Ziege).
    /// </summary>
    private static void SquareEyes(FigureBuilder b, Vector3 at, Vector2 size, Vector3? iris = null)
    {
        int texels = b.Texels;
        b.Texels = 80;
        FigureBuilder.Both(s => b.Box(Joint.Eyes, at with { X = s * at.X }, new Vector3(0.012f, size.Y, size.X), (p, _) =>
        {
            float z = (p.Z - at.Z) / size.X, y = (p.Y - at.Y) / size.Y;
            if (z < -0.2f && y > 0.2f) return Coat.Rgb(0xA3A8A6);
            return iris is { } i && z > -0.1f ? i : Coat.Rgb(0x100D0B);
        }));
        b.Texels = texels;
    }
}
