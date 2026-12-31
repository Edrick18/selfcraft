using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>Ein Boot auf dem Server (an <see cref="ServerEntity.Boat"/>). Den Laderaum trägt <see cref="ServerEntity.Loot"/>.</summary>
internal sealed class BoatRide(BoatDef def)
{
    public BoatDef Def { get; } = def;

    /// <summary>Bewegung, solange niemand fährt; mit Fahrer steht hier, was er zuletzt gemeldet hat.</summary>
    public BoatBody Hull { get; } = new(def);

    /// <summary>Stellplätze, Schilde und angebundene Tiere (Content/Animals).</summary>
    public BoatFit Fit { get; } = new(def.Kind);

    /// <summary>Spieler je Platz, 0 ist frei. Platz 0 fährt.</summary>
    public int[] Riders { get; } = new int[def.Places];

    public BoatFlags Flags { get; set; }

    /// <summary>Fertige Bauschritte und Stücke im laufenden (<see cref="BoatDef.Steps"/>).</summary>
    public int Step { get; set; }
    public int Added { get; set; }
    public bool Finished => Step >= Def.Steps.Length;

    /// <summary>Was der Antrieb gerade hergibt, als Anteil vom Reisetempo.</summary>
    public double Power { get; set; } = 1;

    /// <summary>Vorrat des Antriebs: Brenndauer in Sekunden oder Ladung in Wattsekunden.</summary>
    public double Fuel { get; set; }

    /// <summary>Dampf im Kessel (0 bis 1); er baut sich erst auf, wenn das Feuer brennt.</summary>
    public double Pressure { get; set; }

    // Antrieb (GameServer.Boats.Engine.cs)
    /// <summary>So lange glimmt die Glut noch ohne Brennstoff (Sekunden); wer den Kessel gerade anzündet, und seit wann.</summary>
    public double Embers { get; set; } = BoatEngine.EmberSeconds;
    public (int Player, double Time)? Kindling { get; set; }

    /// <summary>Schub des Antriebs, geglättet aus dem Tempo (0 bis 1), und das Tempo im letzten Takt.</summary>
    public double Push { get; set; }
    public double SpeedBefore { get; set; }

    /// <summary>So schnell darf der Fahrer sein Boot mit diesem Antrieb melden (Blöcke je Sekunde).</summary>
    public double Top { get; set; } = BoatEngine.TopSpeed(def, 0);

    /// <summary>Ladesäule, an der es hängt.</summary>
    public BlockPos? Cable { get; set; }

    /// <summary>Stand des Antriebs, wie ihn die Spiele zuletzt erfuhren.</summary>
    public (BoatFlags Flags, double Power, double Fuel, BlockPos? Cable) EngineSent { get; set; } = (0, -1, -1, null);

    /// <summary>Womit ein Eisbrecher durchs Eis kommt (<c>GameServer.Boats.Ice.cs</c>).</summary>
    public IceTrack Ice { get; } = new();

    /// <summary>Was gerade im Schleppnetz ist, und wie voll es davon ist (0 bis 1).</summary>
    public List<ItemStack> Catch { get; } = [];
    public double Load { get; set; }
    public NetState Net { get; } = new();
    public HoldState Hold { get; } = new();

    /// <summary>Was beim Bauen ans Boot kam, nach Sorten (welches Holz): Beim Zerlegen kommt genau das zurück.</summary>
    public List<ItemStack> Parts { get; } = [];

    /// <summary>Sitzt niemand am Steuer, rechnet der Server; ein fertiges Boot mit Fahrer rechnet dessen Spiel.</summary>
    public bool Driven => Finished && Riders[0] != 0;

    /// <summary>Stelle im Ruderzug und Ausschlag des Ruders, wie der Fahrer sie meldet (nur fürs Bild).</summary>
    public float Stroke { get; set; }
    public float Rudder { get; set; }

    /// <summary>Strecke, die der Fahrer noch zurücklegen darf (wächst je Takt um das Höchsttempo), und Takte seit seiner letzten Meldung.</summary>
    public double Allowance { get; set; }
    public int Silent { get; set; }

    /// <summary>Wie eifrig gerade gerudert wird: 0 gar nicht, 1 in ruhigen Zügen, darüber kräftig.</summary>
    public double Effort { get; set; }

    /// <summary>So viele Takte liegt es schon still; dann ruht es, bis sich am Wasser etwas ändert.</summary>
    public int Still { get; set; }

    /// <summary>Zuletzt verschickt.</summary>
    public BoatMoveMsg? Sent { get; set; }
}

/// <summary>Was ein Fisch gerade tut.</summary>
internal enum FishMood : byte
{
    Roam,    // schwimmt umher, im Schwarm
    Flee,    // weg von Spieler, Boot oder Lärm
    Curious, // hat den Köder gesehen und kommt näher
    Nibble,  // zupft am Köder
    Hooked,  // hängt an der Schnur
}

/// <summary>
/// Ein Fisch auf dem Server (an <see cref="ServerEntity.Fish"/>). Umherschwimmen und Fliehen entscheidet <c>GameServer.Fishes.cs</c>. Solange
/// <see cref="LuredBy"/> gesetzt ist, bestimmt die Angel (<c>GameServer.Angling.cs</c>) Stimmung, Ziel und Tempo; schwimmen lässt ihn immer
/// <c>GameServer.Fishes.cs</c>, damit er nie durch Wände oder aus dem Wasser kommt.
/// </summary>
internal sealed class FishState(FishDef def, double size)
{
    public FishDef Def { get; } = def;

    /// <summary>Größe, 1 ist mittel (etwa 0,7 bis 1,5); davon hängen Bild, Zug und Filets ab.</summary>
    public double Size { get; } = size;

    /// <summary>Was ihn noch vom Tod trennt, wenn ihn Speer, Pfeil oder Klinge treffen (<see cref="FishDef.Health"/>).</summary>
    public float Health { get; set; } = def.Health;
    public FishMood Mood { get; set; }

    /// <summary>Wohin er will und wie schnell (Blöcke je Sekunde).</summary>
    public Vec3d Goal { get; set; }
    public double Pace { get; set; }

    /// <summary>Der Spieler, dessen Angel ihn gerade beschäftigt.</summary>
    public int? LuredBy { get; set; }

    /// <summary>Schwarm; 0 schwimmt allein.</summary>
    public int Shoal { get; set; }

    /// <summary>Was nur das Schwimmen angeht.</summary>
    public FishMind Mind { get; } = new();
}

/// <summary>Der Schwimmer einer Angel (an <see cref="ServerEntity.Bobber"/>).</summary>
internal sealed class BobberState(int playerId, RodDef rod, BaitKind bait)
{
    public int PlayerId { get; } = playerId;
    public RodDef Rod { get; } = rod;
    public BaitKind Bait { get; set; } = bait;

    /// <summary>Fliegt er gerade? Dann wird jeder Takt gemeldet, sonst jeder zweite.</summary>
    public bool InAir { get; set; }

    /// <summary>An Land gezogen: Dieser Fisch hängt zappelnd an der Schnur.</summary>
    public FishKind? Catch { get; set; }
    public double CatchSize { get; set; } = 1;

    /// <summary>Was das Spiel zeichnet (<see cref="Angling.LookOf"/>).</summary>
    public ushort Look => Angling.LookOf(Bait, Catch, CatchSize);
}
