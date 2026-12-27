using Selfcraft.Core.Net;
using Selfcraft.Core.Time;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Client;

/// <summary>Wetter in der Ferne beim Spieler: die Klimakarte anfragen und was der Server über die Wetterlage sagt.</summary>
public sealed partial class GameClient
{
    /// <summary>So lange (Millisekunden) wartet das Spiel auf eine angefragte Karte, ehe es noch einmal fragt.</summary>
    public const int ClimateMapRetry = 5000;

    /// <summary>So viele Punktabstände darf der Spieler von der Mitte der Karte weg sein, bis eine neue kommt.</summary>
    public const int ClimateMapSlack = 4;

    private long _climateAsked;
    private int _climateReach;
    private bool _climatePending;

    /// <summary>Zuletzt gekommene Klimakarte, null solange keine da ist.</summary>
    public ClimateMap? ClimateMap { get; private set; }

    /// <summary>Folgt das Wetter der Zeit (sonst ist es ohne /wetter immer klar) und was ist mit /wetter erzwungen.</summary>
    public bool NaturalWeather { get; private set; }
    public WeatherForce ForcedWeather { get; private set; }

    /// <summary>Wie stark gerade eine Hitzewelle (bis 1) oder ein Kälteeinbruch (bis −1) ist.</summary>
    public double WeatherSpell { get; private set; }

    /// <summary>So viele Wünsche nach Klimakarten gingen hinaus (für Tests).</summary>
    public int ClimateMapWishes { get; private set; }

    /// <summary>
    /// Einmal je Bild rufen: fragt eine Klimakarte an, wenn keine da ist, sich die Weite <paramref name="reach"/> geändert hat oder der Spieler
    /// an (<paramref name="x"/>, <paramref name="z"/>) zu weit von ihrer Mitte weg ist.
    /// </summary>
    public void WishClimateMap(int reach, double x, double z)
    {
        reach = System.Math.Min(reach, System.Math.Min(FarLimit, Server.GameServer.ClimateMapReach));
        if (reach <= 0 || ClimateMap is { } map && map.Step == ClimateMap.StepFor(reach) && (map.Size - 1) * map.Step >= 2 * reach
            && System.Math.Abs(x - map.CenterX) <= map.Step * ClimateMapSlack && System.Math.Abs(z - map.CenterZ) <= map.Step * ClimateMapSlack) return;
        // Ist eine unterwegs, warten; kam eben eine, die nicht passt (der Server war noch beim alten Wunsch), nicht in jedem Bild fragen
        long now = Environment.TickCount64;
        if (reach == _climateReach && now - _climateAsked < (_climatePending ? ClimateMapRetry : 500)) return;
        (_climateAsked, _climateReach, _climatePending) = (now, reach, true);
        ClimateMapWishes++;
        _conn.Send(new ClimateMapWishMsg(reach));
    }

    private void TakeClimateMap(ClimateMapMsg msg) => (ClimateMap, _climatePending) = (msg.Map, false);
}
