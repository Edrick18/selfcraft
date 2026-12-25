using Selfcraft.Core.Math;

namespace Selfcraft.Core.Server;

/// <summary>Was ein Fisch sich zum Umherschwimmen merkt (<c>GameServer.Fishes.cs</c>); die Angel braucht davon nichts.</summary>
internal sealed class FishMind
{
    /// <summary>Tempo, mit dem er gerade voranschwimmt (Blöcke je Sekunde).</summary>
    public double Speed { get; set; }

    /// <summary>
    /// Er rechnet nur in jedem wievielten Takt und wird entsprechend seltener gemeldet: 1 nah bei einem Spieler und auf der Flucht, 2 und 4 weiter weg
    /// (<c>GameServer.PaceFish</c>).
    /// </summary>
    public int Every { get; set; } = 1;

    /// <summary>So lange jagt er noch einem kleinen Fisch nach (Sekunden), und welchem.</summary>
    public double HuntTime { get; set; }
    public int Prey { get; set; }

    /// <summary>Die Seeanemone, bei der er bleibt.</summary>
    public BlockPos? Home { get; set; }

    /// <summary>Eine Elritze aus einem Tümpel oder flachen Bach (<see cref="World.FishHabitat.PuddleArea"/>).</summary>
    public bool Puddle { get; set; }

    /// <summary>So lange gilt sein Ziel noch (Sekunden).</summary>
    public double GoalTime { get; set; }

    /// <summary>So lange flieht er noch, und wovor.</summary>
    public double FleeTime { get; set; }
    public Vec3d FleeFrom { get; set; }

    /// <summary>So weit unter der Fläche zieht er gerade (Blöcke); 0: in der Tiefe, die seine Art mag; negativ: noch nicht entschieden.</summary>
    public double Cruise { get; set; } = -1;

    /// <summary>Sein Platz im Schwarm, vom Führenden aus.</summary>
    public Vec3d Place { get; set; }

    /// <summary>So lange sucht er seinen eigenen Weg, weil er nicht zum Schwarm durchkommt.</summary>
    public double Alone { get; set; }

    /// <summary>So lange liegt er schon auf dem Trockenen (Sekunden).</summary>
    public double Dry { get; set; }

    /// <summary>So lange liegt er am Trockenen noch still, bis er wieder hochschnellt (Sekunden).</summary>
    public double Rest { get; set; }

    /// <summary>In diesem Takt sieht er frühestens wieder nach einem Köder.</summary>
    public long NextLook { get; set; }

    /// <summary>Dahin rettet er sich, wenn es um ihn zu eng geworden ist.</summary>
    public Vec3d? Room { get; set; }
}
