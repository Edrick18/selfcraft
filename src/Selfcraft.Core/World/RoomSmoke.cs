using Selfcraft.Core.Items;
using Selfcraft.Core.Math;

namespace Selfcraft.Core.World;

/// <summary>
/// Rauch im geschlossenen Raum (Wunsch des Nutzers): Jedes Feuer raucht, der Rauch sammelt sich unter der Decke und sinkt tiefer, je mehr es wird. Steckt
/// der Kopf darin, geht die Atemluft aus wie beim Tauchen. Durch Ritzen entweicht immer etwas, durch einen Schornstein (<see cref="Flues"/>) der Rest.
/// Gemessen wird in Blöcken: so viele Blöcke Luft sind voller Rauch. Werte vorläufig (Claude).
/// </summary>
public static class RoomSmoke
{
    /// <summary>So viele Blöcke Rauch macht ein Feuer je Sekunde: Feuerstelle, Herd und Pfanne; Öfen der Metalle; Kessel; Fackel.</summary>
    public const double HearthRate = 0.3, KilnRate = 0.6, BoilerRate = 0.9, TorchRate = 0.02;

    /// <summary>Glut raucht nur noch mit diesem Anteil.</summary>
    public const double EmberShare = 0.2;

    /// <summary>So viel mal mehr raucht ein Feuer mit diesem Brennstoff: Torf qualmt, alles andere zählt gleich.</summary>
    public static double FuelTimes(ushort fuel) => fuel == Items.ItemIds.PeatPiece ? Peat.SmokeTimes : 1;

    /// <summary>So viel entweicht aus jedem Raum immer (zwei Fackeln), und so viele Sekunden braucht der Rest, um sich zu verziehen.</summary>
    public const double Cracks = 2 * TorchRate, FadeSeconds = 300;

    /// <summary>So viel zieht durch einen Schornstein ab, der nicht über dem Feuer steht: etwas mehr, als eine Feuerstelle macht.</summary>
    public const double FlueRate = 0.35;

    /// <summary>Weniger Rauch als so viele Blöcke sieht und spürt man nicht.</summary>
    public const double Least = 0.25;

    /// <summary>Kann dieser Block je rauchen (Herde auch kalt: ihrer Glut sieht man nichts an)?</summary>
    public static bool IsSmoky(ushort id) => Rate(id) > 0 || Stoves.Of(id) is { HasFire: true } || Content.HearthIds.IsFirebox(id);

    /// <summary>Was der Block gerade an Rauch macht, ohne die Glut in Herden. Kerzen, Öllampen, Dampf und Strom rauchen nicht.</summary>
    public static double Rate(ushort id)
    {
        if (Lamps.TorchState(id) == BlockIds.Torch) return TorchRate;
        if (Stoves.Is(id)) return Stoves.IsLit(id) && Stoves.Of(id)!.HasFire ? HearthRate : 0;
        if (Steam.IsBoiler(id)) return Steam.IsBoilerRear(id) && Modern.IsOn(id) ? BoilerRate : 0; // hinten sitzt sein Rohr
        if (Content.SteelIds.IsFlue(id)) return Content.SteelIds.IsHot(id) ? BoilerRate : 0; // Puddelofen: der Rauch kommt aus dem Fuchs
        if (Content.KilnIds.Burns(id)) return Content.KilnIds.IsLit(id) && (Content.KilnIds.IsTop(id) || Content.KilnIds.IsLehr(id)) ? KilnRate : 0; // Paket Kiln: oben aus dem Abzug
        if (Content.HearthIds.IsFirebox(id)) return Content.HearthIds.IsLit(id) ? HearthRate : 0; // Paket Hearth: Kachelofen
        return Facings.Base(id) switch
        {
            BlockIds.CampfireLit or BlockIds.PitKilnLit or BlockIds.PitFire or BlockIds.ClayOvenLit or BlockIds.SmokePanLit => HearthRate,
            BlockIds.CampfireEmbers or BlockIds.ClayOvenHot => HearthRate * EmberShare,
            BlockIds.SmelterLit or BlockIds.BloomeryLit or BlockIds.ForgeLit or BlockIds.FineryForgeLit or BlockIds.CementationFurnaceLit or Content.OreIds.StoneCoffinLit or BlockIds.CokeOvenDoorLit or Content.OreIds.OpenHatchLit
                or BlockIds.CharcoalPitLit => KilnRate,
            BlockIds.BlastHearthLit or BlockIds.SteamEngineLit => BoilerRate,
            _ => 0,
        };
    }

    /// <summary>
    /// Rauch im Raum nach so vielen Sekunden: <paramref name="rate"/> kommt je Sekunde dazu, <paramref name="flues"/> Schornsteine ziehen, und mehr als der
    /// Raum fasst (<paramref name="cells"/>), geht nicht hinein. <paramref name="leak"/> zieht je Sekunde durch undichte Fenster ab.
    /// </summary>
    public static double After(double smoke, double rate, int flues, int cells, double seconds, double leak = 0)
    {
        if (seconds <= 0) return smoke;
        double rest = (rate - Cracks - leak - flues * FlueRate) * FadeSeconds; // dorthin strebt er
        return System.Math.Clamp(rest + (smoke - rest) * System.Math.Exp(-seconds / FadeSeconds), 0, cells);
    }

    /// <summary>Freie Blöcke des Raums je Höhe, von oben nach unten, und die Höhe der obersten Lage.</summary>
    public static (int Top, int[] Levels) LevelsOf(IReadOnlyCollection<BlockPos> cells)
    {
        if (cells.Count == 0) return (0, []);
        int top = cells.Max(c => c.Y), low = cells.Min(c => c.Y);
        var levels = new int[top - low + 1];
        foreach (var c in cells) levels[top - c.Y]++;
        return (top, levels);
    }

    /// <summary>So tief hängt der Rauch: seine Unterseite als Höhe in der Welt. Er füllt den Raum von der Decke her, Lage für Lage.</summary>
    public static double Bottom(int top, int[] levels, double smoke)
    {
        double y = top + 1;
        foreach (int n in levels)
        {
            if (smoke < n) return y - smoke / n;
            smoke -= n;
            y--;
        }
        return y;
    }

    /// <summary>Sekunden, bis der Rauch in einem leeren Raum mit ebener Decke auf <paramref name="eye"/> Blöcke über dem Boden gesunken ist; unendlich, wenn nie.</summary>
    public static double SecondsTo(double eye, int area, int height, double rate, int flues)
    {
        double need = (height - eye) * area, rest = (rate - Cracks - flues * FlueRate) * FadeSeconds;
        return need <= 0 ? 0 : rest <= need ? double.PositiveInfinity : -FadeSeconds * System.Math.Log(1 - need / rest);
    }
}
