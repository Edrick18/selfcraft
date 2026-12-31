namespace Selfcraft.Core.Painting;

/// <summary>
/// Kleine Zeichen der Anzeige und der Regelliste, mit Kreide, Kohle und Rötel gezogen: Fadenkreuz, Punkte, Siegel, Striche unter einer Zeile. Dazu der Rahmen
/// der kleinen Karte und die Bretterwand hinter dem Laden.
/// </summary>
public static partial class Glyphs
{
    // ---------------- Punkt für Punkt gesetzt ----------------

    /// <summary>Zeichen aus einem Raster: Ziffern und a, b sind Helligkeitsstufen (a = 10, b = 11), „:“ ist Schatten, alles andere bleibt frei.</summary>
    private static Sheet Stamp(Stuff what, params string[] rows)
    {
        var s = new Sheet(rows[0].Length, rows.Length);
        for (int y = 0; y < s.H; y++)
        for (int x = 0; x < s.W; x++)
        {
            char c = rows[y][x];
            if (c == ':') s.Dim(x, y, 9);
            else if (char.IsAsciiHexDigitLower(c)) s.Put(x, y, what, char.IsAsciiDigit(c) ? c - '0' : c - 'a' + 10);
        }
        return s;
    }

    /// <summary>Fadenkreuz aus zwei Kreidestrichen; der dunkle Saum hält es vor Schnee und Himmel sichtbar.</summary>
    public static Sheet Cross() => Stamp(Stuff.Chalk,
        "....:::....",
        "....:a:....",
        "....:b:....",
        "....:a:....",
        ":::::b:::::",
        ":9aabbbaa9:",
        ":::::b:::::",
        "....:a:....",
        "....:a:....",
        "....:9:....",
        "....:::....");

    /// <summary>
    /// Einer der vier Striche des Fadenkreuzes, <paramref name="upright"/> der obere und der untere, sonst der linke und der rechte: Beim Zielen mit Bogen,
    /// Armbrust und Speer rücken sie auseinander, dazwischen landet der Schuss.
    /// </summary>
    public static Sheet CrossArm(bool upright) => upright
        ? Stamp(Stuff.Chalk, ":::", ":a:", ":b:", ":a:", ":a:", ":9:", ":::")
        : Stamp(Stuff.Chalk, ":::::::", ":9aaba:", ":::::::");

    /// <summary>Dickes Pluszeichen aus Kreide, wird beim Zeichnen gefärbt.</summary>
    public static Sheet Plus() => Stamp(Stuff.Chalk,
        "..::::..",
        "..:ba:..",
        ":::ba:::",
        ":bbbbaa:",
        ":aaaa99:",
        ":::a9:::",
        "..:98:..",
        "..::::..");

    /// <summary>Pfeil im Bogen zurück: auf die Vorgabe.</summary>
    public static Sheet Undo(bool lit) => Stamp(lit ? Stuff.RedChalk : Stuff.Leather,
        "...5.......",
        "..55.......",
        ".55555555..",
        "..55...555.",
        "...5.....55",
        ".........55",
        ".........55",
        "........55.",
        "...555555..",
        "....5555...");

    /// <summary>Vorhängeschloss: steht fest, seit es die Welt gibt.</summary>
    public static Sheet Lock() => Stamp(Stuff.Leather,
        ".6776.",
        "67..65",
        "6....5",
        "777776",
        "766665",
        "762265",
        "766265",
        "655554");

    /// <summary>Eine Stufe in der Reihe: Tupfer, die Vorgabe als Ring, die gewählte groß (<paramref name="own"/>: weicht ab, in Rötel).</summary>
    public static Sheet Step(bool chosen, bool normal, bool own) => chosen
        ? Stamp(own ? Stuff.RedChalk : Stuff.Wood, own ? [".555.", "56555", "55554", "55544", ".444."] : [".222.", "23222", "22221", "22211", ".111."])
        : normal ? Stamp(Stuff.Leather, ".555.", "5...5", "5...5", "5...5", ".555.")
        : Stamp(Stuff.Leather, ".....", ".....", "..77.", "..76.", ".....");

    /// <summary>Kohletupfer auf dem Zettel zum Geologenhammer: eine Probe, geschlagen oder noch offen.</summary>
    public static Sheet Dab(bool full) => full
        ? Stamp(Stuff.Wood, "..222..", ".22322.", "2232222", "2322221", "2222211", ".22111.", "..111..")
        : Stamp(Stuff.Leather, "..555..", ".5...5.", "5.....5", "5.....5", "5.....5", ".5...5.", "..555..");

    /// <summary>Kästchen auf demselben Zettel: eine Stufe des Vorkommens.</summary>
    public static Sheet Tally(bool full) => full
        ? Stamp(Stuff.Wood, "32222", "22322", "23221", "22211", "22111")
        : Stamp(Stuff.Leather, "66666", "6...6", "6...6", "6...6", "66667");

    // ---------------- Auf dem Pergament ----------------

    /// <summary>Zeile einer Liste: unten ein Kohlestrich, unter der Maus blass getönt, mit der Tastatur gewählt ein Strich ringsum.</summary>
    public static Sheet Line(int w, int h, bool lit, bool ring, uint seed)
    {
        var s = ring ? Carvings.Ring(w - 4, h - 4, Stuff.Ochre, seed) : new Sheet(w, h);
        var d = new Dice(seed ^ (uint)(w * 37 + h * 101));
        if (ring) // auf hellem Grund dunkler
            for (int i = 0; i < s.Tone.Length; i++) s.Tone[i] -= 4;
        else
            for (int x = d.Range(0, 3), turn = 0, tone = 6; x < w; x++)
            {
                if (x >= turn)
                {
                    if (d.Chance(20)) x += d.Range(1, 3);
                    (turn, tone) = (x + d.Range(12, 60), d.Range(6, 7));
                }
                s.Put(x, h - 1, Stuff.Paper, tone);
            }
        if (!lit && !ring) return s;
        // mit dem Handballen verwischte Kohle: nach den Seiten hin ausgefranst
        for (int y = 1; y < h - 1; y++)
        {
            int from = d.Range(1, 5), to = w - d.Range(1, 5);
            for (int x = from, turn = 0, tone = 8; x < to; x++)
            {
                if (x >= turn) (turn, tone) = (x + d.Range(10, 50), d.Chance(30) ? 7 : 8);
                if (!s.Has(x, y)) s.Put(x, y, Stuff.Paper, tone);
            }
        }
        return s;
    }

    /// <summary>Senkrechter Rötelstrich vor einer Zeile: Hier steht etwas anderes als die Vorgabe.</summary>
    public static Sheet Mark(int w, int h, uint seed)
    {
        var s = new Sheet(w, h);
        var d = new Dice(seed ^ (uint)(w * 5 + h * 43));
        for (int x = 0; x < w; x++)
        {
            int from = d.Range(1, 3), to = h - d.Range(2, 5);
            for (int y = from; y < to; y++)
                if (x == 0 || !d.Chance(y > to - h / 4 ? 45 : 12)) s.Put(x, y, Stuff.RedChalk, 5 + (d.Chance(25) ? 1 : 0) - (x == w - 1 ? 1 : 0));
        }
        return s;
    }

    /// <summary>Siegel aus rotem Wachs, darauf steht eine Zahl.</summary>
    public static Sheet Seal(int w, int h, uint seed)
    {
        var s = new Sheet(w, h);
        var d = new Dice(seed ^ (uint)(w * 67 + h * 31));
        double cx = (w - 1) / 2.0, cy = (h - 2) / 2.0;
        for (int y = 0; y < h - 1; y++)
        for (int x = 0; x < w; x++)
        {
            // abgerundetes Viereck, der Rand ist ungleich gelaufen
            double a = System.Math.Abs(x - cx) / System.Math.Max(1, cx), b = System.Math.Abs(y - cy) / System.Math.Max(1, cy), far = a * a * a + b * b * b;
            if (far > 1.35) continue;
            bool rim = far > 0.85;
            s.Put(x, y, Stuff.RedChalk, rim ? (x + y < cx + cy ? 7 : 3) : 5 - (d.Chance(10) ? 1 : 0));
        }
        s.Outline();
        s.Cast(5, 1);
        return s;
    }

    // ---------------- Holz ----------------

    /// <summary>So weit steht der Rahmen der kleinen Karte über.</summary>
    public const int BorderOver = 1;

    /// <summary>Vier schmale Leisten um eine Öffnung, an den Ecken übereinandergelegt und mit Schnur gebunden: der Rahmen der kleinen Karte.</summary>
    public static Sheet Border(int w, int h, uint seed)
    {
        const int thick = 5;
        var s = new Sheet(w + 2 * BorderOver, h + 2 * BorderOver);
        var d = new Dice(seed ^ (uint)(w * 83 + h * 7));
        if (System.Math.Min(s.W, s.H) < 4 * thick) return s;
        Lath(0, true);
        Lath(s.W - thick - 1, true);
        Lath(0, false);
        Lath(s.H - thick - 1, false);
        s.Outline();
        foreach (int x in (ReadOnlySpan<int>)[0, s.W - thick - 1])
        foreach (int y in (ReadOnlySpan<int>)[0, s.H - thick - 1]) Tie(x, y);
        s.Cast(8, 1);
        return s;

        void Lath(int across, bool upright)
        {
            var look = new Timber(d.Chance(30) ? Stuff.GreyWood : Stuff.Wood, 6, upright, 1, 90, 0);
            if (upright) Boards.Plank(s, across, 0, s.H - 1, thick, look, d);
            else Boards.Plank(s, 0, across, s.W - 1, thick, look, d);
        }

        // Schnur über Kreuz
        void Tie(int x, int y)
        {
            for (int k = 0; k < thick; k++)
            {
                s.Put(x + k, y + thick - 1 - k, Stuff.Cord, 5);
                s.Shade(x + k + 1, y + thick - 1 - k, -2);
            }
            for (int k = 0; k < thick; k++)
            {
                s.Put(x + k, y + k, Stuff.Cord, k == thick / 2 ? 9 : 7);
                s.Shade(x + k, y + k + 1, -2);
            }
        }
    }

    /// <summary>So weit reicht die Bretterwand über den Bildschirm hinaus, damit man kein Brettende sieht.</summary>
    public const int BackdropOver = 5;

    /// <summary>Dunkle Bretterwand über den ganzen Bildschirm, davor steht „Welt wird geladen …“.</summary>
    public static Sheet Backdrop(int w, int h, uint seed)
    {
        var s = new Sheet(w + 2 * BackdropOver, h + 2 * BackdropOver);
        Shells.Wall(s, 0, 0, s.W, s.H, 3, new Dice(seed ^ (uint)(w * 7 + h * 11)), 1);
        return s;
    }
}
