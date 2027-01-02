namespace Selfcraft.Core.Content;

/// <summary>Die Noten selbst, in Buchstabenschrift (<see cref="Piece"/>). Sie liegen beim Ton, weil hier nichts zu übersetzen ist; Titel und Herkunft stehen in Content/Music/Scores.cs.</summary>
public static partial class Scores
{
    private const string SharpOrder = "FCGDAEB";

    private const string GreenA = "c2 d e3/2 f/2 e | d2 B G3/2 A/2 B | c2 A A3/2 ^G/2 A | B2 ^G E2 A | c2 d e3/2 f/2 e | d2 B G3/2 A/2 B | c3/2 B/2 A ^G3/2 ^F/2 ^G |";
    private const string GreenB = "g3 g3/2 f/2 e | d2 B G3/2 A/2 B | c2 A A3/2 ^G/2 A | B2 ^G E3 | g3 g3/2 f/2 e | d2 B G3/2 A/2 B | c3/2 B/2 A ^G3/2 ^F/2 ^G | A6 |";
    private const string Jacob = "C2 D2 E2 C2 | C2 D2 E2 C2 | E2 F2 G4 | E2 F2 G4 | G A G F E2 C2 | G A G F E2 C2 | C2 G,2 C4 | C2 G,2 C4 |";
    private const string Maman = "C C G G | A A G2 | F F E E | D D C2 | G G F F | E E D2 | G G F F | E E D2 | C C G G | A A G2 | F F E E | D D C2 |";
    private const string MamanRun = "C/2 D/2 E/2 C/2 G/2 A/2 G/2 E/2 | A/2 B/2 c/2 A/2 G2 | F/2 G/2 A/2 F/2 E/2 F/2 G/2 E/2 | D/2 E/2 F/2 D/2 C2 | G/2 A/2 G/2 E/2 F/2 G/2 F/2 D/2 | E/2 F/2 E/2 C/2 D2 |"
        + " G/2 A/2 G/2 E/2 F/2 G/2 F/2 D/2 | E/2 F/2 E/2 C/2 D2 | C/2 D/2 E/2 C/2 G/2 A/2 G/2 E/2 | A/2 B/2 c/2 A/2 G2 | F/2 G/2 A/2 F/2 E/2 F/2 G/2 E/2 | D/2 E/2 D/2 B,/2 C2 |";
    private const string MamanChords = "C | F C | F C | G C | C F | C G | C F | C G | C | F C | F C | G C |";
    private const string OdeA = "F F G A | A G F E | D D E F | F3/2 E/2 E2 | F F G A | A G F E | D D E F | E3/2 D/2 D2 |";
    private const string OdeB = "E E F D | E F/2 G/2 F D | E F/2 G/2 F E | D E A,2 | F F G A | A G F E | D D E F | E3/2 D/2 D2 |";
    private const string OdeAChords = "D | D A | D | D A | D | D A | D | A D |", OdeBChords = "A D | A D | A D | D A | D | D A | D | A D |";
    private const string MinuetA = "d2 G A B c | d2 G2 G2 | e2 c d e f | g2 G2 G2 | c2 d c B A | B2 c B A G | F2 G A B G | A6 | d2 G A B c | d2 G2 G2 | e2 c d e f | g2 G2 G2 | c2 d c B A | B2 c B A G | A2 B A G F | G6 |";
    private const string MinuetB = "b2 g a b g | a2 d e f d | g2 e f g d | ^c2 B c A2 | A B ^c d e f | g2 f2 e2 | f2 A2 ^c2 | d6 | d2 G F G2 | e2 G F G2 | d2 c2 B2 | A G F G A2 | D E F G A B | c2 B2 A2 | B d G2 F2 | G6 |";
    private const string MinuetABass = "G,4 A,2 | B,6 | C6 | B,6 | A,6 | G,6 | D2 B,2 G,2 | D2 D, C B, A, | B,4 A,2 | G,2 B,2 G,2 | C6 | B,2 C B, A, G, | A,4 F,2 | G,4 B,2 | C2 D2 D,2 | G,6 |";
    private const string MinuetBBass = "G,6 | F,6 | E,2 G,2 E,2 | A,6 | A,6 | B,2 D2 ^C2 | D2 F,2 A,2 | D2 D,2 =C2 | B,4 B,2 | C4 C2 | B,2 A,2 G,2 | D6 | D,4 F,2 | E,2 G,2 F,2 | G,2 B,,2 D,2 | G,6 |";
    private const string MinuetChords = "G | G | C | G | Am | G | D | D | G | G | C | G | Am | G | D | G | G | D | Em | A | A | Em A | D A | D | G | C | G | D | D | Am D | G D | G |";
    private const string EliseA = "e ^d e B =d c | A2 z C E A | B2 z E ^G B | c2 z E e ^d | e ^d e B =d c | A2 z C E A | B2 z E c B |";
    private const string EliseABass = "z6 | A,, E, A, z3 | E,, E, ^G, z3 | A,, E, A, z3 | z6 | A,, E, A, z3 | E,, E, ^G, z3 |";
    private const string EliseAChords = "Am | Am | E | Am | Am | Am | E |";
    private const string CanonSteps = "f2 e2 | d2 c2 | B2 A2 | B2 c2 |", CanonFalls = "d2 c2 | B2 A2 | G2 F2 | G2 E2 |", CanonWalk = "D F A G | F D F E | D B, D A | G B A G |",
        CanonRun = "a/2 f/4 g/4 a/2 f/4 g/4 a/4 A/4 B/4 c/4 d/4 e/4 f/4 g/4 | f/2 d/4 e/4 f/2 F/4 G/4 A/4 B/4 A/4 G/4 A/4 F/4 G/4 A/4 |"
            + " G/2 B/4 A/4 G/2 F/4 E/4 F/4 E/4 D/4 E/4 F/4 G/4 A/4 B/4 | G/2 B/4 A/4 B/2 c/4 d/4 A/4 B/4 c/4 d/4 e/4 f/4 g/4 a/4 |",
        CanonChords = "D A | Bm F#m | G D | G A |";
    private const string SailorA = "A2 A A A2 A A | A2 D2 F2 A2 | G2 G G G2 G G | G2 C2 E2 G2 | A2 A A A2 A A | A2 B2 c2 d2 | c2 A2 G2 E2 | D4 D4 |";
    private const string SailorB = "A4 A4 | A2 D2 F2 A2 | G4 G4 | G2 C2 E2 G2 | A4 A4 | A2 B2 c2 d2 | c2 A2 G2 E2 | D4 D4 |";
    private const string SailorChords = "Dm | Dm | C | C | Dm | Dm | C | Dm |";
    private const string AugustinA = "G3/2 A/2 G/2 F/2 | E C C | D G, G, | E C C | G3/2 A/2 G/2 F/2 | E C C | D G, G, | C3 |", AugustinB = "D G, G, | E C C | D G, G, | E C C | G3/2 A/2 G/2 F/2 | E C C | D G, G, | C3 |";
    private const string NightTune = "G3/2 A/2 G E3 | G3/2 A/2 G E3 | d2 d B3 | c2 c G3 | A2 A c3/2 B/2 A | G3/2 A/2 G E3 | A2 A c3/2 B/2 A | G3/2 A/2 G E3 | d2 d f3/2 d/2 B | c3 e3 | c3/2 G/2 E G3/2 F/2 D | C6 |";
    private const string NightChords = "C | C | G | C | F | C | F | C | G | C | C G | C |";
    private const string DanceA = "G2 B d g2 f e | d2 B G A4 | G2 B d g2 f e | d B A F G4 |", DanceB = "e2 e f g2 f e | d2 d e d2 B G | c2 c B A2 A B | c2 A2 d4 | e2 e f g2 f e | d2 d e d2 B G | c B A G F A D F | G4 G4 |";
    private const string DanceBars = "C | G | Am | Am D | C | G | Am D | G |";

    private static string JacobHarmony => Times("C | C | C | C | C | C | C | C |", 3);
    private static string SailorHarmony => Times(SailorChords, 4);
    private static string AugustinHarmony => Times("C | C | G | C | C | C | G | C | G | C | G | C | C | C | G | C |", 2);
    private static string GreenMelody => "A | " + GreenA + " A3 A2 A | " + GreenA + " A6 | " + GreenB + GreenB;
    private static string GreenHarmony => "- | " + Times("Am | G | Am | E | Am | G | Am E | Am |", 2) + Times("C | G | Am | E | C | G | Am E | Am |", 2);
    private static string SakuraMelody => "A A B2 | A A B2 | A B c B | A B/2 A/2 F2 | E C E F | E E/2 C/2 B,2 | A B c B | A B/2 A/2 F2 | E C E F | E E/2 C/2 B,2 | A A B2 | A A B2 | E F B/2 A/2 F | E4 |";
    private static string SakuraHarmony => "A5 | A5 | A5 | D5 | A5 | E5 | A5 | D5 | A5 | E5 | A5 | A5 | D5 | E5 |";
    private static string EliseMelody => "e ^d | " + EliseA + " A2 z2 e ^d | " + EliseA + " A2 z B c d | e3 G f e | d3 F e d | c3 E d c | B2 z E e z | z e e' z z ^d | e z z ^d e ^d | " + EliseA + " A6 |";
    private static string EliseHarmony => "- | " + EliseAChords + " Am | " + EliseAChords + " Am | C | G | Am | E | E | E | " + EliseAChords + " Am |";
    private static string EliseLow => "z2 | " + EliseABass + " A,, E, A, z3 | " + EliseABass + " A,, E, A, z3 | C, G, C z3 | G,, G, B, z3 | A,, E, A, z3 | E,, E, E z3 | z6 | z6 | " + EliseABass + " A,, E, A, z3 |";
    private static string LullabyMelody => "E E | G3 E E2 | G4 E G | c2 B3 A | A2 G2 D E | F2 D2 D E | F4 D F | B A G2 B2 | c4 C C | c4 A F | G4 E C | F2 G2 A2 | G4 C C | c4 A F | G4 E C | F2 E2 D2 | C6 |";
    private static string LullabyHarmony => "- | C | C | C | G | G | G | G | C | F | C | F G | C | F | C | G | C |";
    private static string AuldMelody => "C | F3/2 F/2 F A | G3/2 F/2 G A | F3/2 F/2 A c | d3 d | c3/2 A/2 A F | G3/2 F/2 G A | F3/2 D/2 D C | F3 d | c3/2 A/2 A F | G3/2 F/2 G d | c3/2 A/2 A c | d3 d | c3/2 A/2 A F | G3/2 F/2 G A | F3/2 D/2 D C | F4 |";
    private static string AuldHarmony => "- | F | C | F | Bb | F | C | Bb C | F | F | C | F | Bb | F | C | Bb C | F |";
    private static string CanonMelody => CanonSteps + CanonFalls + CanonWalk + CanonRun + CanonSteps + " d4 |";
    private static string CanonHarmony => Times(CanonChords, 5) + " D |";
    private static string FireMelody => "A4 c2 d2 | e4 d2 c2 | A4 G2 E2 | A8 | A4 c2 d2 | e2 g2 e2 d2 | c2 d2 e2 G2 | A8 | e4 e2 g2 | a4 g2 e2 | d4 e2 d2 | c4 A4 | c2 d2 e2 d2 | c2 A2 G2 E2 | G4 A2 G2 | A8 |";
    private static string FireHarmony => "Am | Am | Em | Am | Am | Am | C | Am | Am | Am | G | Am | C | Am | Em | Am |";
    private static string DanceHarmony => Times("G | G D | G | D G |", 2) + DanceBars + "G | G D | G | D G | " + DanceBars;
}
