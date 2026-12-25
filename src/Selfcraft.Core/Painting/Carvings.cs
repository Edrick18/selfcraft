namespace Selfcraft.Core.Painting;

/// <summary>Zustand eines Knopfs.</summary>
public enum Press : byte { Normal, Hover, Down, Chosen, Off }

/// <summary>Zustand eines Felds, dieselben wie in <c>UiTheme.Slot…</c>.</summary>
public enum Hold : byte { Plain, Hover, Drag, Chosen, Pinned, Missing, Empty, Ore, Ammo, Tools, Herbs } // die letzten vier: Plätze, in die nur eine Sorte passt

/// <summary>
/// Was man anfasst: Knöpfe sind einzelne Bretter mit Dicke, alles andere ist aus dem Holz gestemmt (Felder, Rillen für Text, Rollbalken und Schieber).
/// Welcher Zustand gerade gilt, sagt immer die Farbe des Holzes und der Strich mit Ocker oder Rötel, nie ein Leuchten.
/// </summary>
public static class Carvings
{
    // ---------------- Knöpfe ----------------

    /// <summary>So weit reicht ein Knopf über sein Rechteck hinaus (Schatten).</summary>
    public const int ButtonOver = 2;

    /// <summary>Ein Knopf. Größe und Startzahl legen das Brett fest, der Zustand ändert nur Ton, Lage und Bemalung: Es bleibt dasselbe Brett.</summary>
    /// <param name="whole">Auch hoch ein einziges Brett, ohne Fuge.</param>
    public static Sheet Button(int w, int h, Press state, uint seed, bool whole = false)
    {
        const int o = ButtonOver;
        var s = new Sheet(w + 2 * o, h + 2 * o);
        var d = new Dice(seed ^ (uint)(w * 53 + h * 389));
        bool low = state is Press.Down or Press.Chosen;
        var (wood, tone, grain) = state switch
        {
            Press.Hover => (Stuff.Wood, 8, 70),
            Press.Down => (Stuff.Wood, 5, 80),
            Press.Chosen => (Stuff.RubbedWood, 8, 45),
            Press.Off => (Stuff.DullWood, 5, 45),
            _ => (Stuff.Wood, 7, 70),
        };
        int front = low ? 1 : state == Press.Off ? 0 : 2, top = o + (low ? 1 : 0), high = h - 2;
        // Hohe Knöpfe sind aus mehreren Brettern gefügt
        int boards = whole ? 1 : System.Math.Max(1, (high + 8) / 24);
        for (int k = 0, y = top; k < boards; k++)
        {
            int thick = k == boards - 1 ? top + high - y : high / boards + d.Range(-2, 2);
            Boards.Plank(s, o - 1, y, w + 2, thick, new Timber(wood, tone, Rough: 2, Grain: grain, Knots: 40, Calm: true), d);
            y += thick;
        }
        int broad = high < 17 ? 2 : 4; // auf niedrigen Knöpfen reicht die Schrift sonst in den Strich
        if (state == Press.Chosen) Stroke(s, o + 1, top + high - 1 - broad, w - 2, broad, Stuff.Ochre, 6, tone, d);
        if (state == Press.Hover) Glow(s);
        // Dicke des Bretts
        if (front > 0)
            for (int x = 0; x < s.W; x++)
            {
                int y = s.H - 1;
                while (y > 0 && !s.Has(x, y)) y--;
                if (y == 0) continue;
                for (int k = 1; k <= front; k++) s.Put(x, y + k, wood, k == 1 ? tone - 3 : tone - 4);
            }
        s.Outline();
        s.Cast(state == Press.Off ? 4 : 10, low ? 1 : 2);
        return s;
    }

    /// <summary>Unter der Maus: die obere und die linke Kante wie frisch abgerieben.</summary>
    private static void Glow(Sheet s)
    {
        for (int y = 0; y < s.H; y++)
        for (int x = 0; x < s.W; x++)
            if (s.Has(x, y) && !s.Has(x, y - 1)) (s.Tone[y * s.W + x], s.What[y * s.W + x]) = (10, Stuff.RubbedWood);
            else if (s.Has(x, y) && !s.Has(x - 1, y)) s.Tone[y * s.W + x] = 10;
    }

    /// <summary>Ein Pinselstrich mit trockener Farbe: waagerecht, zum Ende hin dünner, die Fasern schauen durch.</summary>
    public static void Stroke(Sheet s, int x, int y, int run, int thick, Stuff paint, int tone, int ground, Dice d)
    {
        for (int c = 0; c < thick; c++)
        {
            int from = x + d.Range(0, 3), to = x + run - d.Range(0, 3), hole = from + d.Range(10, 40);
            for (int a = from; a < to; a++)
            {
                if (a >= hole)
                {
                    int gap = d.Range(1, c == 0 || c == thick - 1 ? 6 : 2);
                    a += gap;
                    hole = a + d.Range(8, 44);
                    if (a >= to) break;
                }
                bool dry = a > to - run / 5 && d.Chance(35);
                if (!dry) s.Smear(a, y + c, paint, tone + (c == 0 ? 1 : c == thick - 1 ? -1 : 0), ground);
            }
        }
    }

    /// <summary>Mit Kreide oder Ocker freihändig um etwas herum gezogen: der Tastaturfokus. Innen durchsichtig.</summary>
    public static Sheet Ring(int w, int h, Stuff paint, uint seed)
    {
        var s = new Sheet(w + 4, h + 4);
        var d = new Dice(seed ^ (uint)(w * 11 + h * 211));
        Loop(s, 0, 0, w + 4, h + 4, paint, 8, d);
        return s;
    }

    /// <summary>
    /// Freihändiger Strich um ein Rechteck: meist zwei Bildpunkte stark, streckenweise nur einer oder nach innen versetzt. Die zweite Reihe läuft immer durch, damit kein Muster aus Punkten entsteht.
    /// </summary>
    private static void Loop(Sheet s, int x, int y, int w, int h, Stuff paint, int tone, Dice d)
    {
        for (int side = 0; side < 4; side++)
        {
            bool flat = side < 2;
            int run = flat ? w : h, turn = 0, off = 0, thick = 2, by = 0;
            for (int a = 0; a < run; a++)
            {
                if (a >= turn)
                {
                    turn = a + d.Range(9, 30);
                    (off, thick) = d.Below(6) switch { 0 => (1, 1), 1 => (1, 2), _ => (0, 2) };
                    by = d.Range(-1, 0);
                }
                for (int k = 0; k < thick; k++)
                {
                    int c = side % 2 == 0 ? off + k : (flat ? h : w) - 1 - off - k;
                    s.Put(x + (flat ? a : c), y + (flat ? c : a), paint, tone + by - k * 2);
                }
            }
        }
    }

    // ---------------- Mulden ----------------

    /// <summary>
    /// Eine ausgestemmte Mulde: ungleicher Rand, oben und links der Schatten der Kante, unten und rechts fängt sie Licht, am Grund die Spuren des Stechbeitels.
    /// </summary>
    private static void Hollow(Sheet s, int x, int y, int w, int h, Stuff wood, int ground, int lip, Dice d, int marks = 100, bool plain = false)
    {
        if (w < 1 || h < 1) return;
        if (plain && System.Math.Min(w, h) is > 6 and <= Tight)
        {
            Notch(s, x, y, w, h, wood, ground, lip, d);
            return;
        }
        int round = System.Math.Min(w, h) >= 16 ? 2 : 1;
        int[] left = Wobble(h, d), right = Wobble(h, d), top = Wobble(w, d), bottom = Wobble(w, d);
        Span<int> corner = [d.Range(1, round + 1), d.Range(1, round + 1), d.Range(1, round + 1), d.Range(1, round + 1)];
        for (int b = 0; b < h; b++)
        for (int a = 0; a < w; a++)
        {
            int l = a - left[b], r = w - 1 - a - right[b], t = b - top[a], u = h - 1 - b - bottom[a];
            if (l < 0 || r < 0 || t < 0 || u < 0) continue;
            if (a + b < corner[0] || w - 1 - a + b < corner[1] || a + h - 1 - b < corner[2] || w - 1 - a + h - 1 - b < corner[3]) continue;
            int near = System.Math.Min(System.Math.Min(l, r), System.Math.Min(t, u));
            bool shade = t == near || l == near;
            int tone = near switch
            {
                0 => shade ? lip - 3 : lip,
                1 => shade ? ground - 3 : lip - 2,
                2 => shade ? ground - 2 : ground + 1,
                3 => shade ? ground - 1 : ground,
                _ => ground,
            };
            if (near == 0 && d.Chance(12)) tone--;
            s.Put(x + a, y + b, wood, tone);
        }
        for (int k = w * h * marks / 4200; k > 0; k--)
        {
            int a = d.Range(3, System.Math.Max(3, w - 9)), b = d.Range(4, System.Math.Max(4, h - 4)), run = d.Range(3, 7), by = d.Chance(60) ? -1 : 1;
            for (int j = 0; j < run && a + j < w - 3; j++) if (b < h - 3) s.Shade(x + a + j, y + b, by);
        }
    }

    /// <summary>Bis zu dieser Kantenlänge wird ein Feld schlicht: In der Gegenstandsliste stehen über hundert dicht an dicht.</summary>
    private const int Tight = 21;

    /// <summary>Schlichte kleine Mulde: ebener Grund, oben und links eine Schattenkante, unten und rechts eine schwache helle, nur die Ecken sind verschieden.</summary>
    private static void Notch(Sheet s, int x, int y, int w, int h, Stuff wood, int ground, int lip, Dice d)
    {
        Span<int> corner = [d.Range(1, 2), d.Range(1, 2), d.Range(1, 2), d.Range(1, 2)];
        for (int b = 0; b < h; b++)
        for (int a = 0; a < w; a++)
        {
            if (a + b < corner[0] || w - 1 - a + b < corner[1] || a + h - 1 - b < corner[2] || w - 1 - a + h - 1 - b < corner[3]) continue;
            bool shade = a == 0 || b == 0, light = a == w - 1 || b == h - 1;
            s.Put(x + a, y + b, wood, light ? lip - 2 : shade ? ground - 3 : a == 1 || b == 1 ? ground - 1 : ground);
        }
        for (int k = d.Range(0, 2); k > 0; k--)
            for (int a = d.Range(2, w / 2), run = d.Range(3, 6), b = d.Range(3, h - 3); run > 0 && a < w - 2; run--, a++) s.Shade(x + a, y + b, -1);
    }

    private static int[] Wobble(int length, Dice d)
    {
        var cut = new int[length];
        for (int a = 0; a < length;)
        {
            int run = d.Range(4, 14), at = d.Chance(35) ? 1 : 0;
            for (int k = 0; k < run && a < length; k++, a++) cut[a] = at;
        }
        return cut;
    }

    /// <summary>Ein Feld für einen Gegenstand.</summary>
    public static Sheet Slot(int w, int h, Hold state, uint seed)
    {
        var s = new Sheet(w, h);
        var d = new Dice(seed ^ (uint)(w * 97 + h * 13));
        switch (state)
        {
            case Hold.Hover: Hollow(s, 0, 0, w, h, Stuff.Wood, 4, 11, d, 40, true); break;
            case Hold.Drag:
                Hollow(s, 0, 0, w, h, Stuff.Ochre, 3, 9, d, 60, true);
                Loop(s, 0, 0, w, h, Stuff.Ochre, 9, d);
                break;
            case Hold.Chosen:
                Hollow(s, 0, 0, w, h, Stuff.Wood, 4, 8, d, 40, true);
                Loop(s, 0, 0, w, h, Stuff.Ochre, 9, d);
                break;
            case Hold.Pinned:
                Hollow(s, 0, 0, w, h, Stuff.Wood, 3, 7, d, 45, true);
                foreach (bool right in (ReadOnlySpan<bool>)[false, true])
                foreach (bool low in (ReadOnlySpan<bool>)[false, true])
                    for (int k = 0, run = d.Range(4, 6); k < run; k++)
                    {
                        s.Put(right ? w - 1 - k : k, low ? h - 1 : 0, Stuff.Ochre, 8);
                        s.Put(right ? w - 1 : 0, low ? h - 1 - k : k, Stuff.Ochre, 7);
                        if (k < 3) s.Put(right ? w - 2 : 1, low ? h - 2 - k : k + 1, Stuff.Ochre, 5);
                    }
                break;
            case Hold.Missing:
                Hollow(s, 0, 0, w, h, Stuff.RedChalk, 3, 7, d, 60, true);
                Loop(s, 0, 0, w, h, Stuff.RedChalk, 7, d);
                break;
            case Hold.Empty:
                // nur angerissen, noch nicht ausgestemmt
                for (int y = 1; y < h - 1; y++)
                for (int x = 1; x < w - 1; x++) s.Dim(x, y, 5);
                Loop(s, 0, 0, w, h, Stuff.Wood, 5, d);
                break;
            // eingelassen in farbigen Grund: grauer Stein, ockerfarbenes Leder, Blau aus Waid, Moosgrün
            case Hold.Ore: Hollow(s, 0, 0, w, h, Stuff.Iron, 4, 10, d, 45, true); break;
            case Hold.Ammo: Hollow(s, 0, 0, w, h, Stuff.Ochre, 0, 4, d, 45, true); break;
            case Hold.Tools: Hollow(s, 0, 0, w, h, Stuff.Woad, 3, 8, d, 45, true); break;
            case Hold.Herbs: Hollow(s, 0, 0, w, h, Stuff.Moss, 3, 8, d, 45, true); break;
            default: Hollow(s, 0, 0, w, h, Stuff.Wood, 2, 7, d, 45, true); break; // so dunkel, dass sich auch Basalt und Kohle abheben
        }
        return s;
    }

    /// <summary>Große Vertiefung hinter einem Raster, einer Karte oder einer Figur.</summary>
    public static Sheet Pit(int w, int h, uint seed)
    {
        var s = new Sheet(w, h);
        Hollow(s, 0, 0, w, h, Stuff.Wood, 2, 7, new Dice(seed ^ (uint)(w * 3 + h * 5)), 130);
        return s;
    }

    /// <summary>Rille, in der Text steht: Eingabefeld.</summary>
    public static Sheet Groove(int w, int h, uint seed)
    {
        var s = new Sheet(w, h);
        Hollow(s, 0, 0, w, h, Stuff.Wood, 2, 8, new Dice(seed ^ (uint)(w * 7 + h * 19)), 45);
        return s;
    }

    // ---------------- Schieben und Kippen ----------------

    /// <summary>Schmale Rinne für Rollbalken und Schieberegler.</summary>
    public static Sheet Track(int w, int h, uint seed)
    {
        var s = new Sheet(w, h);
        Hollow(s, 0, 0, w, h, Stuff.Wood, 1, 5, new Dice(seed ^ (uint)(w * 23 + h * 41)), 40);
        return s;
    }

    /// <summary>Die Farbe in einer Rinne (Schieberegler, Balken); ringsum bleibt <paramref name="gap"/> frei.</summary>
    public static Sheet Paint(int w, int h, Stuff paint, uint seed, int gap = 1)
    {
        var s = new Sheet(w, h);
        Fill(s, gap, gap, w - 2 * gap, h - 2 * gap, paint, seed);
        return s;
    }

    /// <summary>
    /// Farbe in einer Rinne: Pinselzüge der Länge nach, oben hell, unten dunkel, an den Enden ausgelassen. Jede Reihe würfelt für sich, damit das Muster stehen
    /// bleibt, wenn der Balken wächst.
    /// </summary>
    private static void Fill(Sheet s, int x, int y, int w, int h, Stuff paint, uint seed)
    {
        for (int b = 0; b < h; b++)
        {
            var d = new Dice(seed + (uint)b * 977);
            for (int a = 0, turn = 0, by = 0; a < w; a++)
            {
                if (a >= turn) (turn, by) = (a + d.Range(4, 18), d.Range(-1, 1));
                bool dab = d.Chance(75);
                if (a == w - 1 && (b * 7 + w) % 5 < 2) continue;
                s.Put(x + a, y + b, paint, (b == 0 ? 8 : b == h - 1 ? 4 : 6) + (dab ? by : 0));
            }
        }
    }

    /// <summary>Griff im Rollbalken und am Schieberegler: ein Holzklotz mit drei Kerben quer zur Laufrichtung.</summary>
    public static Sheet Grip(int w, int h, Press state, uint seed)
    {
        var s = new Sheet(w, h);
        var d = new Dice(seed ^ (uint)(w * 61 + h * 7));
        bool upright = h >= w;
        var (wood, tone) = state switch { Press.Hover => (Stuff.RubbedWood, 8), Press.Down => (Stuff.Ochre, 7), Press.Off => (Stuff.DullWood, 5), _ => (Stuff.RubbedWood, 6) };
        Boards.Plank(s, 0, 0, upright ? h : w, upright ? w : h, new Timber(wood, tone, upright, 1, 70, 0), d);
        int middle = (upright ? h : w) / 2, across = upright ? w : h;
        if ((upright ? h : w) >= 12)
            for (int k = -1; k <= 1; k++)
            for (int c = 1; c < across - 1; c++)
            {
                int a = middle + k * 3;
                s.Shade(upright ? c : a, upright ? a : c, -4);
                s.Shade(upright ? c : a + 1, upright ? a + 1 : c, 2);
            }
        s.Outline();
        return s;
    }

    /// <summary>Kippschalter: Rinne mit einem Klotz, eingeschaltet liegt er rechts und die Rinne ist mit Ocker ausgemalt.</summary>
    public static Sheet Switch(int w, int h, bool on, bool off, uint seed)
    {
        var s = new Sheet(w, h);
        var d = new Dice(seed);
        Hollow(s, 0, 0, w, h, off ? Stuff.DullWood : Stuff.Wood, 2, 7, d, plain: true);
        if (on) Fill(s, 2, 2, w - 4, h - 4, off ? Stuff.DullWood : Stuff.Ochre, seed);
        int wide = h, x = on ? w - wide : 0;
        for (int b = 1; b < h - 1; b++) s.Shade(on ? x - 1 : x + wide, b, -3);
        Boards.Plank(s, x, 0, h, wide, new Timber(off ? Stuff.DullWood : Stuff.RubbedWood, off ? 5 : 7, true, 1, 80, 0), d);
        for (int k = -1; k <= 1; k++)
        for (int b = 3; b < h - 3; b++)
        {
            s.Shade(x + wide / 2 + k * 2, b, -4);
        }
        s.Outline();
        return s;
    }

    /// <summary>Kleine Pfeilspitze nach unten, ins Holz geschnitten: dunkel mit heller Unterkante.</summary>
    public static Sheet Arrow()
    {
        var s = new Sheet(9, 6);
        for (int y = 0; y < 5; y++)
        for (int x = y; x < 9 - y; x++)
        {
            s.Put(x, y, Stuff.Wood, y == 0 ? 0 : 1);
            if (x >= 8 - y) s.Put(x, y + 1, Stuff.Wood, 10);
        }
        return s;
    }

    /// <summary>
    /// Pfeil zwischen Zutaten und Ergebnis. Leer ist er nur ins Holz gebrannt, voll mit Ocker ausgemalt; für den Fortschritt zeigt man vom vollen das linke Stück
    /// über dem leeren. Beide haben denselben Umriss.
    /// </summary>
    public static Sheet Pointer(int w, int h, bool full, uint seed)
    {
        var s = new Sheet(w, h);
        var d = new Dice(seed ^ (uint)(w * 5 + h));
        int head = h * 9 / 10, neck = w - head, half = h / 2;
        var top = Wobble(w, d);
        var bottom = Wobble(w, d);
        for (int x = 0; x < w; x++)
        {
            int reach = x < neck ? System.Math.Max(1, h / 6) : (w - x) * half / head;
            for (int y = half - reach + (reach > 2 ? top[x] : 0); y <= half + reach - (reach > 2 ? bottom[x] : 0); y++) s.Put(x, y, Stuff.Wood, 1);
        }
        for (int x = 0; x < d.Range(2, 3); x++) // Ansatz des Pinsels, ausgefranst
        for (int y = 0; y < h; y++)
            if (d.Chance(45) && s.Has(x, y)) s.What[y * w + x] = Stuff.None;
        var shape = (Stuff[])s.What.Clone();
        bool In(int x, int y) => (uint)x < (uint)w && (uint)y < (uint)h && shape[y * w + x] != Stuff.None;
        for (int y = 0; y < h; y++)
        {
            var row = new Dice(seed + (uint)y * 131);
            for (int x = 0, turn = 0, by = 0; x < w; x++)
            {
                if (x >= turn) (turn, by) = (x + row.Range(4, 12), row.Range(-1, 1));
                if (!In(x, y)) continue;
                bool edge = !In(x - 1, y) || !In(x + 1, y) || !In(x, y - 1) || !In(x, y + 1);
                if (full) s.Put(x, y, Stuff.Ochre, edge ? 4 : 6 + by);
                else s.Put(x, y, Stuff.Wood, edge ? (In(x, y + 1) ? 0 : 6) : 1);
            }
        }
        return s;
    }

    // ---------------- Auswahlliste ----------------

    /// <summary>Grund der aufgeklappten Liste: ein paar dunkle Bretter. Bleibt in seinem Rechteck, denn das kleine Fenster darum schneidet alles ab.</summary>
    public static Sheet Tray(int w, int h, uint seed)
    {
        var s = new Sheet(w, h);
        Shells.Wall(s, 0, 0, w - 1, h - 1, 4, new Dice(seed ^ (uint)(w * 13 + h * 71)), 2);
        for (int x = 0; x < w; x++) s.Shade(x, 1, 1);
        s.Outline();
        s.Cast(8, 1);
        return s;
    }

    /// <summary>Die Zeile unter der Maus: ein blank geriebener Streifen.</summary>
    public static Sheet Mark(int w, int h, uint seed)
    {
        var s = new Sheet(w, h);
        Boards.Plank(s, 0, 0, w, h, new Timber(Stuff.RubbedWood, 7, Rough: 3, Grain: 45, Knots: 0), new Dice(seed ^ (uint)(w * 19 + h * 3)));
        return s;
    }

    /// <summary>Bohrloch vor einer Zeile; das der gewählten ist mit Ocker ausgemalt.</summary>
    public static Sheet Tick(bool on)
    {
        var s = new Sheet(8, 7);
        for (int y = 0; y < 7; y++)
        for (int x = 0; x < 7; x++)
        {
            int far = (x - 3) * (x - 3) + (y - 3) * (y - 3);
            if (far > 11) continue;
            if (far > 5) s.Put(x, y, Stuff.Wood, x + y < 6 ? 0 : 8);
            else s.Put(x, y, on ? Stuff.Ochre : Stuff.Wood, on ? (y < 3 ? 9 : 7) : 1);
        }
        return s;
    }

    // ---------------- Leder ----------------

    /// <summary>Ein Stück dunkles Leder mit Naht: Kurztext am Mauszeiger. Bleibt in seinem Rechteck, denn das kleine Fenster darum schneidet alles ab.</summary>
    public static Sheet Patch(int w, int h, uint seed)
    {
        var s = new Sheet(w, h);
        (w, h) = (w - 1, h - 1); // rechts und unten der Schatten
        var d = new Dice(seed ^ (uint)(w * 17 + h * 29));
        int[] left = Wobble(h, d), right = Wobble(h, d), top = Wobble(w, d), bottom = Wobble(w, d);
        for (int b = 0; b < h; b++)
        for (int a = 0; a < w; a++)
        {
            int l = a - left[b], r = w - 1 - a - right[b], t = b - top[a], u = h - 1 - b - bottom[a];
            int near = System.Math.Min(System.Math.Min(l, r), System.Math.Min(t, u));
            if (near < 0 || a + b < 2 || w - 1 - a + b < 2 || a + h - 1 - b < 2 || w - 1 - a + h - 1 - b < 2) continue;
            int tone = near == 0 ? (t == 0 || l == 0 ? 6 : 1) : near == 1 && (t == 1 || l == 1) ? 4 : 2 + (d.Chance(9) ? 1 : 0) - (d.Chance(9) ? 1 : 0);
            s.Put(a, b, Stuff.Leather, tone);
        }
        // Naht: zwei Stiche, eine Lücke
        for (int a = 4; a < w - 4; a++)
            if (a % 4 < 2)
            {
                Stitch(a, 2 + top[a]);
                Stitch(a, h - 3 - bottom[a]);
            }
        for (int b = 4; b < h - 4; b++)
            if (b % 4 < 2)
            {
                Stitch(2 + left[b], b);
                Stitch(w - 3 - right[b], b);
            }
        s.Outline();
        s.Cast(7, 1);
        return s;

        void Stitch(int a, int b)
        {
            s.Put(a, b, Stuff.Cord, 6);
            s.Shade(a, b + 1, -2);
        }
    }

    // ---------------- Anzeige im Spiel ----------------

    /// <summary>Schmales Brett mit einer Kerbe für einen Balken; die Füllung ist ein eigenes Bild (<see cref="Paint"/>).</summary>
    public static Sheet Bar(int w, int h, uint seed)
    {
        const int o = 1;
        var s = new Sheet(w + 2 * o, h + 2 * o);
        var d = new Dice(seed ^ (uint)(w * 5 + h * 3));
        Boards.Plank(s, 0, 0, w + 2, h + 1, new Timber(Stuff.Wood, 6, Rough: 2, Knots: 0), d);
        s.Outline();
        Hollow(s, 3, 2, w - 4, h - 3, Stuff.Wood, 1, 5, d, 40);
        s.Cast(7, 1);
        return s;
    }

    /// <summary>Das Brett unter der Schnellleiste.</summary>
    public static Sheet Shelf(int w, int h, uint seed)
    {
        const int o = 2;
        var s = new Sheet(w + 2 * o, h + 2 * o);
        var d = new Dice(seed ^ (uint)(w * 41 + h * 3));
        Boards.Plank(s, 0, 0, w + 2 * o, h + 2, new Timber(Stuff.Wood, 5, Rough: 3, Grain: 90, Knots: 60, Calm: true), d);
        s.Outline();
        s.Cast(8, 2);
        return s;
    }
}
