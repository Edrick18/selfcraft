using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;

namespace Selfcraft.Core.Content.Thrown;

/// <summary>
/// Wurfwaffen und was dazu gehört, wie in Vintage Story: Schleuder, Bienengranate, Schneeball und Schneegranate, Strohpuppe, Steinanker und
/// Webleinen. Geworfen wird wie beim Speer: rechte Maustaste halten und loslassen.
/// </summary>
public static class ThrownItems
{
    private static ushort First => (ushort)(ItemIds.SecondRowFrom + (int)ContentId.Thrown * ContentPacks.ItemsPerPack);

    public static ushort Sling => First;
    public static ushort BeenadeOpen => (ushort)(First + 1);
    public static ushort Beenade => (ushort)(First + 2);
    public static ushort Snowball => (ushort)(First + 3);
    public static ushort StoneSnowball => (ushort)(First + 4);
    public static ushort SnowGrenade => (ushort)(First + 5);
    public static ushort StrawDummy => (ushort)(First + 6);
    public static ushort StoneAnchor => (ushort)(First + 7);
    public static ushort Ratlines => (ushort)(First + 8);

    /// <summary>Steinanker aus einem Block des Gesteins <paramref name="rock"/>; jedes Gestein hat sein eigenes Rezept.</summary>
    public static Recipe AnchorRecipe(int number, ushort rock) =>
        new(number, new ItemStack(StoneAnchor, 1), [ItemIds.Rope, ItemIds.Rope, rock, ItemIds.Rope, ItemIds.Firewood, ItemIds.Rope], ToolKind.Hammer)
        { More = [ToolKind.Chisel], Shape = "T##/T##/_##", Amounts = [3, 3, 1, 3, 2, 3] };
    /// <summary>Primitiver Pfeil (Vintage Story: arrow-crude) und Knochenpfeil (arrow-bone); geschossen wie andere Pfeile (<see cref="Hunting.Projectiles"/>).</summary>
    public static ushort CrudeArrow => (ushort)(First + 9);
    public static ushort BoneArrow => (ushort)(First + 10);

    /// <summary>
    /// Schaden und Bruch wie in Vintage Story (−0,75 und 0 zum Bogen, 30 % am Tier); am Block die Hälfte. Vom Huscher kommt wie dort vom
    /// Bogenschützen-Ungeheuer der Knochenpfeil, im Mittel so viele (vorläufig, Claude).
    /// </summary>
    public const float CrudeArrowDamage = -0.75f, BoneArrowDamage = 0;
    public const double ArrowBreaksOnCreature = 0.3, ArrowBreaksOnBlock = 0.15, BoneArrowDrop = 0.3;

    /// <summary>Wie oft die Schleuder wirft, bis sie reißt (Vintage Story).</summary>
    public const int SlingDurability = 300;

    /// <summary>Ein Stein aus der Schleuder (Vintage Story: 2,5 Schaden); er bleibt jedes zweite Mal heil und liegt dann da.</summary>
    public static readonly Hunting.ShotInfo SlingShot = new(30, 20, 2.5f, 0.4, 0.9, 1, 1);

    public const double SlingStoneSurvives = 0.5;

    /// <summary>So viele Spielstunden hält ein Schneeball im Warmen (Vintage Story: 3).</summary>
    public const double SnowballHours = 3;

    private static readonly Hunting.ShotInfo SnowShot = new(18, 20, 0.001f, Hunting.SpearMinDraw, Hunting.SpearFullDraw, 1, 1);
    private static readonly Hunting.ShotInfo IcedStoneShot = new(18, 20, 1, Hunting.SpearMinDraw, Hunting.SpearFullDraw, 1, 1);
    private static readonly Hunting.ShotInfo GrenadeShot = new(16, 20, 0.5f, Hunting.SpearMinDraw, Hunting.SpearFullDraw, 1, 1);

    /// <summary>Wird mit der Hand geworfen (nicht die Schleuder).</summary>
    public static bool IsThrowable(ushort id) => id == Snowball || id == StoneSnowball || id == Beenade || id == SnowGrenade;

    /// <summary>Schneeball, mit oder ohne Stein: Er trifft wie in Vintage Story auch Mitspieler.</summary>
    public static bool IsSnowball(ushort id) => id == Snowball || id == StoneSnowball;

    /// <summary>Halten und loslassen wie beim Speer: die Wurfsachen und die Schleuder.</summary>
    public static bool IsThrown(ushort id) => id == Sling || IsThrowable(id);

    public static Hunting.ShotInfo? ShotOf(ushort id) =>
        id == Sling ? SlingShot : id == Snowball ? SnowShot : id == StoneSnowball ? IcedStoneShot : id == Beenade || id == SnowGrenade ? GrenadeShot : null;
}

/// <summary>Was in der Welt steht oder schwirrt: die Strohpuppe und das wütende Volk aus der Bienengranate.</summary>
public static class ThrownKinds
{
    public const EntityKind Dummy = (EntityKind)190, BeeMob = (EntityKind)191;

    public static bool Is(EntityKind kind) => kind is Dummy or BeeMob;

    /// <summary>Halbe Breite und Höhe, um sie zu treffen; null für alles andere.</summary>
    public static (double Half, double Height)? Size(EntityKind kind) =>
        kind == Dummy ? (0.35, 2.0) : kind == BeeMob ? (0.3, 0.6) : null;

    /// <summary>Lebenspunkte der Strohpuppe (Vintage Story).</summary>
    public const float DummyHealth = 100;

    /// <summary>So lange (Sekunden) schwirrt das Volk, so weit sucht es, so schnell fliegt es (Blöcke je Sekunde), so oft und wie sehr sticht es.</summary>
    public const double BeeSeconds = 120, BeeSeeks = 15, BeeSpeed = 2.4, BeeStingEvery = 1.5;
    public const float BeeSting = 0.25f;

    /// <summary>So viele Sekunden sucht ein ausgeraubtes Volk den Dieb noch, wenn es ihn aus den Augen verloren hat (gesetzt).</summary>
    public const double BeesForget = 8;
}
