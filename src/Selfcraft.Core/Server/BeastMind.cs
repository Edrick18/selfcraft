using Selfcraft.Core.Entities;
using Selfcraft.Core.Math;

namespace Selfcraft.Core.Server;

/// <summary>
/// Was ein Tier über Hunger, Menschen, Beute und Mutter weiß (GameServer.Temper.cs, GameServer.Beasts.cs). Zeitpunkte in Sekunden seit
/// Serverstart, Dauern in Sekunden.
/// </summary>
internal sealed class BeastMind
{
    // Hunger (Entities.Hunger): wer von Hand gesetzt wird, ist eher satt
    public double Fed { get; set; } = 0.8;
    public double RestUntil { get; set; }         // satt: liegt so lange

    // Verhalten gegenüber Menschen (Entities.Temper)
    public Act Act { get; set; }
    public double Since { get; set; } = 60;        // tut das schon so lange; ein neues Tier ist längst zur Ruhe gekommen
    public Mood Mood { get; set; }
    public int? Person { get; set; }              // um diesen Spieler geht es
    public Vec3d PersonAt { get; set; }           // dort war er bei der letzten Entscheidung
    public int? Foe { get; set; }                 // dieser Spieler hat es oder seine Herde getroffen
    public double BluffedUntil { get; set; }      // so lange weiß der Mensch noch, was der Scheinangriff hieß
    public int Young { get; set; } = -1;          // das Junge, dem er am nächsten ist
    public double PersonRange { get; set; } = 15; // so weit folgt es Menschen gerade (Entities.Hunger)
    public double ChasedFor { get; set; }         // rennt schon so lange hinter jemandem her, ohne ihn zu erwischen
    public double LeaveUntil { get; set; }        // hat aufgegeben und lässt so lange in Ruhe:
    public int Left { get; set; } = -1;           // diesen Spieler
    public double Balked { get; set; }            // kommt schon so lange nicht an ihn heran
    public int Circled { get; set; }              // so oft lief es deshalb um ihn herum
    public Vec3d? CircleTo { get; set; }          // gerade dorthin, höchstens noch so lange:
    public double CircleFor { get; set; }
    public bool Spooked { get; set; }             // läuft gerade vor einem Raubtier oder mit der Herde, nicht vor diesem Menschen
    public int Lead { get; set; } = -1;           // Leittier auf der Flucht
    public double Landed { get; set; }            // da kam es zuletzt auf
    public double StoodAt { get; set; } = double.PositiveInfinity; // in dieser Höhe hatte es zuletzt Boden oder Wasser unter sich

    // Pflanzenfresser (GameServer.Grazers.cs, GameServer.Sparring.cs)
    public (double X, double Z)? Way { get; set; } // dort geht es bergauf
    public double GuardUntil { get; set; }        // so lange steht es bei den Kälbern,
    public Vec3d GuardFrom { get; set; }          // mit den Hörnern dorthin,
    public Vec3d? Post { get; set; }              // an dieser Stelle im Ring
    public Vec3d Ring { get; set; }               // und in seiner Mitte die Kälber
    public Duel? Duel { get; set; }
    public double NextDuel { get; set; }          // bis dahin mag es sich nicht messen,
    public double SeeksRival { get; set; }        // und erst dann sieht es sich wieder um

    // Wegkommen: drückt es gegen eine Wand, versucht es eine Seite
    public double Stuck { get; set; }
    public double VeerUntil { get; set; }
    public int VeerSide { get; set; } = 1;
    public double CorneredUntil { get; set; }

    // Umherstreifen (GameServer.Straying.cs)
    public double Pushing { get; set; }           // drückt schon so lange gegen eine Stufe
    public int Detours { get; set; }              // so oft geht es noch woandershin statt zur Herde
    public Vec3d? Haunt { get; set; }             // von hier kam es zuletzt nicht weg,
    public double HauntFor { get; set; }          // seit so vielen Sekunden,
    public int Tries { get; set; }                // bei so vielen Versuchen,
    public int Balks { get; set; }                // und so viele scheiterten an Wand oder Kante
    public double? HungrySince { get; set; }      // hungrig und ohne Beute
    public double? Heading { get; set; }          // in diese Richtung zieht es weiter (Bogenmaß)
    public double? Trek { get; set; }             // in diese führt es seine Herde (Bogenmaß)

    // Bleiben oder verschwinden (GameServer.Pens.cs)
    public double? SeenAt { get; set; }           // da war zuletzt ein Spieler in Sichtweite
    public bool? Penned { get; set; }             // kommt von hier nicht weg; null: Das weiß noch niemand
    public long PenLook { get; set; } = -100_000; // in diesem Takt wurde zuletzt nachgesehen
    public bool Leaving { get; set; }             // niemand achtet mehr darauf: Es verschwindet, wenn es frei ist

    // Jagd und Fressen
    public int Prey { get; set; } = -1;
    public double HuntSince { get; set; }
    public double RushSince { get; set; }         // 0: schleicht noch
    public double Breath { get; set; }            // so lange reicht diesmal der Atem
    public double NoHuntUntil { get; set; }
    public int Food { get; set; } = -1;           // Kadaver oder Stück am Boden
    public double FoodSince { get; set; }
    public double Chewed { get; set; }            // kaut schon so lange am nächsten Stück

    // Draht- und Weidezäune (Content/Animals/Pasture)
    public double Lesson { get; set; }            // so gut kennt es den Schlag der Litze (0 bis 1),
    public double LessonDay { get; set; }         // und an diesem Tag wusste es so viel
    public double ShockedUntil { get; set; }      // so lange trifft es kein weiterer Schlag
    public double ProbeUntil { get; set; }        // so lange prüft es, ob die Litze noch beißt
    public double BarbedUntil { get; set; }       // so lange kratzt der Stacheldraht nicht wieder
    public double SqueezeUntil { get; set; }      // so lange zwängt es sich hindurch

    // Honig am Boden (Content/Wildlife/GameServer.SweetTooth.cs)
    public int Honey { get; set; } = -1;          // zu diesem Stück will der Bär
    public double HoneySince { get; set; }
    public double NextHoney { get; set; }         // bis dahin sucht er keinen
    public double NextLook { get; set; }          // sieht sich erst dann wieder nach Fressbarem um
    public double NextSniff { get; set; }         // sucht erst dann wieder nach Kadavern und Fleisch
    public double Portions { get; set; }          // Mahlzeiten, die es als Haltungstier schon hatte (GameServer.Herds.cs)

    // Jungtiere
    public int Mother { get; set; } = -1;

    // Stürze (GameServer.Falls.cs)
    public double? FallTop { get; set; }          // höchster Punkt, seit es keinen Boden mehr hat
    public double EdgeSpeed { get; set; } = double.PositiveInfinity; // so gebremst ging es über die Kante; das gilt bis zur Landung
    public double NextCall { get; set; }
    public double HitAt { get; set; } = double.NegativeInfinity; // da traf es zuletzt ein Spieler
}
