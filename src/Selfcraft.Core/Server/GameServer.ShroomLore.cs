using Selfcraft.Core.Items;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Namen und Wirkung der Pilze sind in jeder Welt neu gemischt (<see cref="ShroomLore"/>). Die Wahrheit liegt nur hier; ein Spieler erfährt die Wirkung einer Art, sobald er sie
/// gegessen hat, und behält sie für immer.
/// </summary>
public sealed partial class GameServer
{
    private ShroomLore _shrooms = ShroomLore.None;

    /// <summary>Beim Laden der Welt, bevor jemand beitritt.</summary>
    private void MixShrooms() => _shrooms = ShroomLore.Of(_info.Seed);

    private static void LoadTasted(PlayerSession s, string[]? keys)
    {
        foreach (var kind in Mushrooms.All)
            if (keys?.Contains(kind.Key) == true) s.Tasted.Add(kind.Index);
    }

    private static string[]? SaveTasted(PlayerSession s) => s.Tasted.Count == 0 ? null : [.. s.Tasted.Order().Select(i => Mushrooms.All[i].Key)];

    private void SendShrooms(PlayerSession s)
    {
        s.Shrooms = _shrooms.Seen(s.Tasted);
        s.Conn.Send(ShroomsMsg.Of(s.Shrooms));
    }

    /// <summary>
    /// Wer Pilze isst, roh oder im Gericht, spürt ihre Wirkung gleich und kennt von da an jede Art, die darin war, auch wenn er daran stirbt. <paramref name="share"/>: welcher Teil
    /// davon gegessen ist.
    /// </summary>
    private void TasteShrooms(PlayerSession s, ItemStack food, float share = 1)
    {
        bool learned = false;
        foreach (var kind in Cooking.Shrooms(food)) learned |= s.Tasted.Add(kind.Index);
        if (learned) SendShrooms(s);
        var (harm, high) = Cooking.Effect(food, _shrooms);
        if (harm > 0) s.Vitals.ApplyPoison(harm * share, Mushrooms.EffectSeconds);
        s.Vitals.Drunk = System.Math.Min(1, s.Vitals.Drunk + high * share);
    }

    /// <summary>Für Tests und Probeläufe: die ganze Wahrheit dieser Welt.</summary>
    public ShroomLore ShroomsForTest => _shrooms;
}
