using Selfcraft.Core.Math;

namespace Selfcraft.Core.World;

/// <summary>
/// Schritt 6, Teil 4: Wassernetze mit Anschlüssen und Mengen. Rohre verbinden sich nach allen Seiten, die Maschinen nur an ihren
/// Anschlüssen: die Pumpe an ihrem Auslauf (in ihrer Blickrichtung), die Dampfmaschine an ihrem Speisewasserstutzen auf der Kesselseite
/// gegenüber dem Schwungrad, das Rieselrohr oben und an den vier Seiten (unten steht es auf dem Boden). Eine Pumpe fördert bei voller
/// Kraft <see cref="PumpFlow"/> Liter je Minute, bei weniger Kraft entsprechend weniger; die Abnehmer bekommen der Reihe nach Wasser, die
/// nächsten zuerst, bei gleichem Abstand die Dampfmaschine vor dem Rieselrohr. Wer nicht mehr satt wird, bleibt trocken.
/// </summary>
public static class WaterNet
{
    /// <summary>Liter je Minute einer Pumpe bei voller Kraft.</summary>
    public const double PumpFlow = 60;

    /// <summary>Liter je Minute, die eine brennende Dampfmaschine verdampft (kalt braucht sie nichts).</summary>
    public const double SteamEngineUse = 20;

    /// <summary>Liter je Minute, die ein Rieselrohr versprüht.</summary>
    public const double IrrigatorUse = 10;

    /// <summary>Seite des Speisewasserstutzens einer Dampfmaschine (PowerNet-Richtung): lokal −X, gegenüber dem Schwungrad.</summary>
    public static int FeedDir(ushort engine) => PowerNet.FacingDir(Facings.Of(engine)) switch { 0 => 4, 1 => 5, 4 => 1, _ => 0 };

    /// <summary>Wasseranschlüsse des Blocks als Bitmaske der PowerNet-Richtungen (0 für Blöcke ohne Wasser).</summary>
    public static int Ports(ushort id) => Facings.Base(id) switch
    {
        BlockIds.WaterPipe => 0b111111,
        BlockIds.Pump => 1 << PowerNet.FacingDir(Facings.Of(id)),
        BlockIds.SteamEngine or BlockIds.SteamEngineLit => 1 << FeedDir(id),
        BlockIds.Irrigator or BlockIds.IrrigatorWet => 0b110111,
        _ when Draft.IsFlume(id) => 0b111111, // Holzrinne: nach oben nimmt sie nur auf (GameServer.Mechanics.cs); das Schöpfrad gießt von schräg oben hinein
        _ when Stoves.Of(id) is { Steam: true } => 1 << PowerNet.FacingDir(Facings.Of(id)), // Dampfherd: der Stutzen hinten
        _ when Steam.IsBoilerRear(id) => 1 << PowerNet.FacingDir(Facings.Of(id)), // Dampfkessel: der Speisewasserstutzen hinten
        _ when Controls.IsSprinkler(id) => 0b111011, // Beregner: überall außer oben, dort dreht sich der Kopf
        // Automatikbeute und Edelstahltank: der Stutzen hinten, für Honig in trockenen Rohren (GameServer.AutoHive.cs); weiter geht es dort nicht
        _ when AutoHives.Is(id) => 1 << AutoHives.PipeDir(id),
        _ when Stainless.IsTank(id) && !Stainless.IsTankTop(id) => 1 << PowerNet.FacingDir(Modern.FacingOf(id)),
        _ when Content.HouseIds.HasWater(id) => 1 << PowerNet.FacingDir(Content.HouseIds.Facing(id)) | 1 << 3, // Paket House: hinten aus der Wand oder unten aus dem Boden
        _ when Content.LeisureIds.Is(id) => Content.LeisureShapes.Ports(id), // Paket Leisure: Springbrunnen
        _ when Content.PipeIds.IsTap(id) && Content.PipeIds.TapOf(id) != Content.TapKind.Link => 1 << StorageParts.Face(id), // Paket Pipeline: Ein- und Auslass am Lager
        _ => 0,
    };

    /// <summary>Fließt Wasser von <paramref name="a"/> in Richtung <paramref name="dir"/> in den Nachbarn <paramref name="b"/>?</summary>
    public static bool Connects(ushort a, int dir, ushort b) =>
        (Ports(a) >> dir & 1) != 0 && (Ports(b) >> PowerNet.Opposite(dir) & 1) != 0;

    /// <summary>Nimmt der Block Wasser ab (Dampfmaschine, Rieselrohr)?</summary>
    public static bool IsConsumer(ushort id) => Facings.Base(id) is BlockIds.SteamEngine or BlockIds.SteamEngineLit or BlockIds.Irrigator or BlockIds.IrrigatorWet
        || Controls.IsSprinkler(id) || Draft.IsFlume(id) || Steam.IsBoilerRear(id) || Content.HouseIds.HasWater(id) || Content.LeisureShapes.Ports(id) != 0 || Content.PipeIds.IsTap(id) && Content.PipeIds.TapOf(id) == Content.TapKind.Intake;

    /// <summary>So viel Wasser braucht der Abnehmer gerade (Liter je Minute).</summary>
    public static double Use(ushort id) => Facings.Base(id) switch
    {
        BlockIds.SteamEngineLit => SteamEngineUse,
        BlockIds.Irrigator or BlockIds.IrrigatorWet => IrrigatorUse,
        _ when Draft.IsFlume(id) => Draft.FlumeUse,
        _ when Steam.IsBoilerRear(id) => Modern.IsOn(id) ? Steam.BoilerWater : 0,
        _ when Controls.IsSprinkler(id) => Controls.SprinklerUse, // ohne Strom nichts (GameServer.Controls.cs)
        _ when Content.HouseIds.HasWater(id) => Content.HouseIds.WaterUse(id), // Paket House
        _ when Content.LeisureIds.Is(id) => Content.LeisureShapes.Use(id), // Paket Leisure
        _ => 0,
    };

    /// <summary>
    /// Richtung einer Pumpe beim Setzen: der Auslauf zeigt vom Spieler weg, wenn dort ein Rohr oder ein Anschluss wartet; sonst zum ersten
    /// Nachbarn, der Wasser annimmt; ohne solchen vom Spieler weg.
    /// </summary>
    public static ushort PumpFor(IBlockAccess w, BlockPos pos, int lookFacing)
    {
        for (int k = 0; k < 4; k++)
        {
            int f = (lookFacing + k) & 3, d = PowerNet.FacingDir(f);
            var n = PowerNet.Step(pos, d);
            ushort pump = Facings.Make(BlockIds.Pump, f), there = w.GetBlock(n.X, n.Y, n.Z);
            // Ein Dampfherd nimmt kein Wasser ab: nach ihm richtet sich die Pumpe nicht
            if (!Stoves.Is(there) && Connects(pump, d, there)) return pump;
        }
        return Facings.Make(BlockIds.Pump, lookFacing);
    }
}

/// <summary>Wasser an einem Block eines Netzes: was alle Pumpen fördern, was alle Abnehmer bräuchten, was dieser bekommt (Liter je Minute).</summary>
public readonly record struct WaterShare(double Supply, double Demand, double Got);
