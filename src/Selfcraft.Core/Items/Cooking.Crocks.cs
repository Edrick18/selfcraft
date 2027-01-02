using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

/// <summary>
/// Aufheben und Aufteilen von Mahlzeiten wie in Vintage Story: Aus der Schüssel isst man nur, bis man satt ist, der Rest bleibt darin. In den
/// Steintopf gehen <see cref="CrockServings"/> Portionen aus dem Kochtopf; mit Bienenwachs oder Fett versiegelt hält die Mahlzeit
/// <see cref="SealedKeeps"/>-mal so lange. Portionen und Frist stehen im Steintopf wie im Kochtopf (<see cref="PackPot"/>). Werte vorläufig.
/// </summary>
public static partial class Cooking
{
    // ---------------- Reste in der Schüssel ----------------

    /// <summary>Eine Portion hat so viele Bissen; wie viele davon gegessen sind, steht in fünf Bits über den Zutaten in <see cref="ItemStack.Extra"/>.</summary>
    public const int Bites = 32;

    private const int EatenShift = 25, EatenMask = Bites - 1; // Bit 24 ist die Brotscheibe, Bit 30 das Rührei auf dem Brot (Sandwiches)

    /// <summary>Weniger als so viele Bissen lohnen das Aufheben nicht und werden mitgegessen.</summary>
    public const int SmallestRest = 3;

    /// <summary>Wie viele Bissen aus dieser Schüssel schon gegessen sind.</summary>
    public static int EatenOf(ItemStack bowl) => IsBowlMeal(bowl.Id) ? bowl.Extra >> EatenShift & EatenMask : 0;

    /// <summary>
    /// Isst aus der Schüssel, bis <paramref name="room"/> Sättigung gefüllt sind, mindestens einen Bissen: was das bringt und die Schüssel danach
    /// (mit dem Rest oder leer).
    /// </summary>
    public static (Nourishment Eaten, ItemStack Bowl) EatFrom(ItemStack bowl, float room)
    {
        int before = EatenOf(bowl), left = Bites - before;
        var full = NourishmentOf(bowl with { Extra = bowl.Extra & ~(EatenMask << EatenShift) });
        int bites = full.Satiety <= 0 ? left : System.Math.Clamp((int)System.Math.Ceiling(room / full.Satiety * Bites), 1, left);
        if (left - bites < SmallestRest) bites = left;
        var rest = bites == left ? Clays.Like(bowl, new ItemStack(ItemIds.Bowl, 1)) : bowl with { Extra = bowl.Extra & ~(EatenMask << EatenShift) | before + bites << EatenShift };
        return (Share(full, bites), rest);
    }

    /// <summary>Welcher Teil einer Portion zwischen zwei Ständen derselben Schüssel gegessen wurde, 0 bis 1.</summary>
    public static float ShareEaten(ItemStack before, ItemStack after) => ((IsBowlMeal(after.Id) ? EatenOf(after) : Bites) - EatenOf(before)) / (float)Bites;

    /// <summary>So viele Bissen von einer Portion.</summary>
    private static Nourishment Share(Nourishment full, int bites) =>
        new(full.Satiety * bites / Bites, [.. full.Groups.Select(g => g * bites / Bites)]);

    // ---------------- Steintopf ----------------

    /// <summary>So viele Portionen fasst der Steintopf (Vintage Story: 4).</summary>
    public const int CrockServings = 4;

    /// <summary>Versiegelt hält eine Mahlzeit so vielmal länger (Vintage Story: 10).</summary>
    public const int SealedKeeps = 10;

    /// <summary>Steintopf mit dieser Mahlzeit, offen oder versiegelt. Tee kommt nicht hinein.</summary>
    public static ushort CrockMeal(MealKind k, bool seal = false) =>
        k == MealKind.HerbTea ? throw new ArgumentOutOfRangeException(nameof(k)) : (ushort)((seal ? ItemIds.SealedCrock0 : ItemIds.CrockMeal0) + (int)k);

    public static bool IsSealed(ushort id) => IsCrock(id, ItemIds.SealedCrock0);
    public static bool IsCrockMeal(ushort id) => IsCrock(id, ItemIds.CrockMeal0) || IsSealed(id);

    private static bool IsCrock(ushort id, ushort first) => id >= first && id <= first + (int)MealKind.Compote && id != first + (int)MealKind.HerbTea;

    /// <summary>Gefäße, in denen mehrere Portionen stehen: in <see cref="ItemStack.Data"/> unten ihre Zahl, darüber die Frist.</summary>
    public static bool HoldsServings(ushort id) => IsPotMeal(id) || IsCrockMeal(id);

    /// <summary>Womit man einen Steintopf versiegelt: ein Stück Bienenwachs oder Fett.</summary>
    public static bool IsSealant(ushort id) => id is ItemIds.Beeswax or ItemIds.Tallow;

    /// <summary>
    /// Lässt sich mit <paramref name="held"/> aus diesem Gefäß schöpfen? Mit der leeren Schüssel (Tee: dem Becher) eine Portion aus Kochtopf oder
    /// Steintopf, mit dem Steintopf aus dem Kochtopf so viel, wie noch hineingeht.
    /// </summary>
    public static bool CanDraw(ItemStack from, ItemStack held) =>
        HoldsServings(from.Id) && !held.IsEmpty && (held.Id == ServingVessel(from.Id) || held.Id == Content.PreserveIds.TinCup && ServingVessel(from.Id) == ItemIds.Cup || CrockRoom(from, held) > 0);

    /// <summary>So viele Portionen aus diesem Kochtopf passen noch in den Steintopf: in den leeren vier, in den offenen nur dasselbe Gericht.</summary>
    private static int CrockRoom(ItemStack pot, ItemStack crock)
    {
        if (!IsPotMeal(pot.Id) || pot.Id == ItemIds.HerbTeaPot) return 0;
        if (crock.Id == ItemIds.Crock) return CrockServings;
        return IsCrockMeal(crock.Id) && !IsSealed(crock.Id) && MealOf(crock.Id) == MealOf(pot.Id) && crock.Extra == pot.Extra ? CrockServings - Servings(crock) : 0;
    }

    /// <summary>
    /// Schöpft (siehe <see cref="CanDraw"/>): das Gefäß danach und was man in der Hand hat. Ein versiegelter Steintopf ist danach offen,
    /// <paramref name="nowMinutes"/> braucht es für seine Frist.
    /// </summary>
    public static (ItemStack From, ItemStack Taken) Draw(ItemStack from, ItemStack held, double nowMinutes)
    {
        int room = CrockRoom(from, held);
        if (room <= 0)
        {
            var (rest, portion) = Serve(IsSealed(from.Id) ? Unseal(from, nowMinutes) : from);
            return (rest, Content.TinCups.Like(held, Clays.Like(held, portion))); // die Schüssel bleibt, wie sie ist
        }
        int had = Servings(held), n = System.Math.Min(room, Servings(from)), a = held.Data & ~7, b = from.Data & ~7;
        // Zusammengeschüttet gilt die Frist nach Portionen gemittelt, wie bei Stapeln
        int spoil = had == 0 || a == 0 ? b : b == 0 ? a : (int)(((long)a * had + (long)b * n) / (had + n));
        return (WithServings(from, Servings(from) - n), Clays.Like(held, new ItemStack(CrockMeal(MealOf(from.Id)), 1, spoil & ~7 | had + n, from.Extra)));
    }

    /// <summary>Versiegelt einen gefüllten Steintopf: Was er noch hält, zählt ab jetzt <see cref="SealedKeeps"/>-fach.</summary>
    public static ItemStack Seal(ItemStack crock, double nowMinutes) => Stretch(crock, CrockMeal(MealOf(crock.Id), seal: true), nowMinutes, SealedKeeps);

    /// <summary>Bricht das Siegel: Ab jetzt verdirbt es wieder so schnell wie sonst.</summary>
    public static ItemStack Unseal(ItemStack crock, double nowMinutes) => Stretch(crock, CrockMeal(MealOf(crock.Id)), nowMinutes, 1.0 / SealedKeeps);

    private static ItemStack Stretch(ItemStack crock, ushort id, double nowMinutes, double factor)
    {
        if (!Farming.IsStamped(crock)) return crock with { Id = id }; // bekommt seine Frist beim nächsten Verderb-Takt
        double until = System.Math.Clamp(nowMinutes + System.Math.Max(0, (crock.Data & ~7) - nowMinutes) * factor, 8, int.MaxValue - 8);
        return crock with { Id = id, Data = (int)until & ~7 | crock.Data & 7 };
    }
}
