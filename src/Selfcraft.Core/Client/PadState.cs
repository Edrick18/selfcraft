namespace Selfcraft.Core.Client;

/// <summary>Was mit einem Knopf geschah: gedrückt, noch gehalten (in Abständen), losgelassen, oder lange gehalten (nur View).</summary>
public enum PadPhase : byte { Down, Repeat, Up, Long }

public readonly record struct PadPress(PadBind Bind, PadPhase Phase);

/// <summary>
/// Macht aus rohen Meldungen des Gamepads Drücke mit Ebene. LB und RB gehalten heben alle anderen Knöpfe auf eine andere Ebene, allein angetippt sind sie selbst
/// ein Druck, der erst beim Loslassen kommt; ebenso View, das lange gehalten <see cref="PadPhase.Long"/> meldet. Ein gehaltener Knopf bleibt auf der Ebene, auf
/// der er gedrückt wurde.
/// </summary>
public sealed class PadState
{
    /// <summary>Kürzer ist ein Antippen, so lange hält man View für das Fenster „Aktionen“ (Sekunden).</summary>
    public const double TapTime = 0.4;

    /// <summary>Bis zur ersten Wiederholung eines gehaltenen Knopfs und zwischen zweien (Sekunden).</summary>
    public const double RepeatAfter = 0.4, RepeatEvery = 0.1;

    /// <summary>Ab hier gilt ein Trigger als gedrückt und darunter wieder als los.</summary>
    public const double TriggerOn = 0.45, TriggerOff = 0.25;

    private struct Key
    {
        public bool Down, Used;
        public PadLayer Layer;
        public double Age, Next;
    }

    private readonly Key[] _keys = new Key[(int)PadButton.Menu + 1];
    private readonly List<PadPress> _out = [];

    public (double X, double Y) LeftStick { get; private set; }
    public (double X, double Y) RightStick { get; private set; }

    public PadLayer Layer => (_keys[(int)PadButton.LB].Down ? PadLayer.LB : 0) | (_keys[(int)PadButton.RB].Down ? PadLayer.RB : 0);

    /// <summary>Ist der Knopf unten, egal auf welcher Ebene?</summary>
    public bool IsDown(PadButton button) => button != PadButton.None && _keys[(int)button].Down;

    /// <summary>Ist genau diese Belegung gehalten?</summary>
    public bool IsHeld(PadBind bind) => IsDown(bind.Button) && !PadTable.Late(bind) && _keys[(int)bind.Button].Layer == bind.Layer;

    public void SetLeft(double x, double y) => LeftStick = (x, y);

    public void SetRight(double x, double y) => RightStick = (x, y);

    public void SetTrigger(PadButton trigger, double value)
    {
        if (value >= TriggerOn) Set(trigger, true);
        else if (value <= TriggerOff) Set(trigger, false);
    }

    public void Set(PadButton button, bool down)
    {
        if (button is <= PadButton.None or > PadButton.Menu) return;
        ref var key = ref _keys[(int)button];
        if (key.Down == down) return;
        if (down)
        {
            // Wer schon eine Schultertaste hält und noch etwas drückt, meint die Ebene
            var layer = Layer;
            _keys[(int)PadButton.LB].Used |= layer.HasFlag(PadLayer.LB);
            _keys[(int)PadButton.RB].Used |= layer.HasFlag(PadLayer.RB);
            bool shoulder = button is PadButton.LB or PadButton.RB;
            key = new Key { Down = true, Layer = shoulder ? PadLayer.None : layer, Next = RepeatAfter, Used = shoulder && layer != PadLayer.None };
            var bind = new PadBind(button, key.Layer);
            if (!PadTable.Late(bind)) _out.Add(new(bind, PadPhase.Down));
            return;
        }
        key.Down = false;
        var now = new PadBind(button, key.Layer);
        if (!PadTable.Late(now)) _out.Add(new(now, PadPhase.Up));
        else if (!key.Used && key.Age < TapTime)
        {
            _out.Add(new(now, PadPhase.Down));
            _out.Add(new(now, PadPhase.Up));
        }
    }

    /// <summary>Die Zeit weiterstellen und abholen, was seit dem letzten Mal geschah, in der Reihenfolge der Drücke.</summary>
    public PadPress[] Step(double delta)
    {
        for (var button = PadButton.A; button <= PadButton.Menu; button++)
        {
            ref var key = ref _keys[(int)button];
            if (!key.Down) continue;
            key.Age += delta;
            var bind = new PadBind(button, key.Layer);
            if (PadTable.Late(bind))
            {
                if (button != PadButton.View || key.Used || key.Age < TapTime) continue;
                key.Used = true;
                _out.Add(new(bind, PadPhase.Long));
            }
            else if (key.Age >= key.Next)
            {
                key.Next = key.Next + RepeatEvery is var due && due > key.Age ? due : key.Age + RepeatEvery; // nach einem langen Bild nicht nachholen
                _out.Add(new(bind, PadPhase.Repeat));
            }
        }
        if (_out.Count == 0) return [];
        PadPress[] all = [.. _out];
        _out.Clear();
        return all;
    }

    /// <summary>Alles loslassen: Gerät weg, anderes Programm vorn. Was gedrückt war, meldet sich ab; ein Antippen wird nicht daraus.</summary>
    public void Release()
    {
        for (var button = PadButton.A; button <= PadButton.Menu; button++)
        {
            _keys[(int)button].Used = true;
            Set(button, false);
        }
        (LeftStick, RightStick) = ((0, 0), (0, 0));
    }
}

/// <summary>Was ein Stick bedeutet, wenn tote Zone und Kennlinie abgezogen sind.</summary>
public static class PadStick
{
    /// <summary>So nah am Rand zählt der Stick schon als ganz ausgelenkt; kaum einer erreicht in jeder Richtung die Eins.</summary>
    private const double Rim = 0.97;

    /// <summary>
    /// Runde tote Zone: Darunter ist nichts, dahinter beginnt es wieder bei null. <paramref name="curve"/> 1 ist gerade, mehr macht kleine Ausschläge feiner.
    /// Die Richtung bleibt immer, wie sie ist.
    /// </summary>
    public static (double X, double Y) Shape(double x, double y, double dead, double curve)
    {
        double length = System.Math.Sqrt(x * x + y * y);
        if (!(length > dead) || dead >= Rim) return (0, 0);
        double strength = System.Math.Pow(System.Math.Min(1, (length - dead) / (Rim - dead)), curve);
        return (x / length * strength, y / length * strength);
    }
}

/// <summary>
/// Rennen und Schleichen am Gamepad. Der Daumen kann den Stick nicht zugleich drücken und schieben: Ein Druck lässt rennen, bis man stehen bleibt. Und wer
/// schleicht, braucht den rechten Daumen zum Umsehen: Kurz angetippt bleibt das Schleichen an, bis man wieder tippt; gehalten gilt es, solange man hält.
/// </summary>
public sealed class PadGait
{
    private const double Tap = 0.25, StandTime = 0.15, Moves = 0.3;

    private bool _sneakLatched, _sprintLatched, _sneakWas, _sprintWas, _letGo;
    private double _sneakAge, _standing;

    public bool Sneak { get; private set; }
    public bool Sprint { get; private set; }

    /// <param name="stick">Wie weit der linke Stick ausgelenkt ist (0 bis 1).</param>
    /// <param name="tapSneaks">Einstellung „Schleichen durch Antippen“; falsch auch im Boot und im Sattel, wo Schleichen aussteigen heißt.</param>
    /// <param name="latchSprint">Falsch, wenn „Rennen per Antippen“ an ist: Dann schaltet das Spiel selbst um.</param>
    public void Step(double delta, bool sneakDown, bool sprintDown, double stick, bool tapSneaks, bool latchSprint)
    {
        if (!tapSneaks) _sneakLatched = false;
        if (sneakDown && !_sneakWas) (_sneakAge, _letGo) = (0, _sneakLatched || !tapSneaks); // wer damit eben ausstieg, schleicht danach nicht
        if (sneakDown) _sneakAge += delta;
        else if (_sneakWas && tapSneaks) _sneakLatched = !_letGo && _sneakAge < Tap;
        _sneakWas = sneakDown;
        Sneak = sneakDown || _sneakLatched;

        _standing = stick < Moves ? _standing + delta : 0;
        if (!latchSprint) _sprintLatched = false;
        else if (sprintDown && !_sprintWas) _sprintLatched = !_sprintLatched;
        if (_standing > StandTime && !sprintDown) _sprintLatched = false;
        _sprintWas = sprintDown;
        Sprint = latchSprint ? _sprintLatched || sprintDown && _standing > 0 : sprintDown;
    }

    public void Clear() => _sneakLatched = _sprintLatched = false;
}

/// <summary>Ein Rechteck auf dem Bild, für die Wege des Zeigers.</summary>
public readonly record struct PadArea(double X, double Y, double Width, double Height)
{
    public double Right => X + Width;
    public double Bottom => Y + Height;
    public (double X, double Y) Center => (X + Width / 2, Y + Height / 2);
    public bool Has(double x, double y) => x >= X && x < Right && y >= Y && y < Bottom;
}

/// <summary>Wohin der Zeiger springt und wo er einrastet; reine Geometrie, damit es für jedes Fenster gleich geht.</summary>
public static class PadNav
{
    /// <summary>Breiter oder höher als das: kein Feld, sondern eine Zeile oder ein breiter Knopf.</summary>
    private const double Field = 100;

    /// <summary>
    /// Das nächste Feld in dieser Richtung, −1: keines. Was in derselben Reihe oder Spalte liegt, geht vor; schräg liegende kommen erst, wenn sie deutlich
    /// näher sind. <paramref name="from"/> ist das Feld, auf dem der Zeiger steht, oder ein Punkt.
    /// </summary>
    public static int Next(PadArea from, IReadOnlyList<PadArea> fields, int dx, int dy)
    {
        int best = -1;
        double least = double.MaxValue;
        for (int i = 0; i < fields.Count; i++)
        {
            var to = fields[i];
            if (to == from) continue;
            double way = (to.Center.X - from.Center.X) * dx + (to.Center.Y - from.Center.Y) * dy;
            if (way < 2) continue;
            double gap = dx != 0 ? (dx > 0 ? to.X - from.Right : from.X - to.Right) : dy > 0 ? to.Y - from.Bottom : from.Y - to.Bottom;
            // liegt es halb im Feld selbst (Knopf in einer Zeile), zählt der Abstand der Mitten
            double ahead = gap >= -2 ? System.Math.Max(0, gap) : way + 40;
            double aside = dx != 0 ? Apart(from.Y, from.Bottom, to.Y, to.Bottom) : Apart(from.X, from.Right, to.X, to.Right);
            double offset = dx != 0 ? System.Math.Abs(to.Center.Y - from.Center.Y) : System.Math.Abs(to.Center.X - from.Center.X);
            double cost = ahead + aside * 2.5 + System.Math.Min(offset, 400) * 0.15;
            if (cost >= least) continue;
            (least, best) = (cost, i);
        }
        return best;
    }

    private static double Apart(double a0, double a1, double b0, double b1) => System.Math.Max(0, System.Math.Max(b0 - a1, a0 - b1));

    /// <summary>Wo der Zeiger auf einem Feld steht: in der Mitte, auf einer breiten Zeile im rechten Teil, damit er die Schrift nicht verdeckt.</summary>
    public static (double X, double Y) Rest(PadArea on) => (on.Width > Field ? on.X + on.Width * 0.8 : on.Center.X, on.Y + on.Height * (on.Height > Field ? 0.5 : on.Width > Field ? 0.6 : 0.5));

    /// <summary>
    /// Wo ein losgelassener Zeiger einrastet: in der Mitte des kleinsten Felds unter ihm, sonst auf dem nächsten im Umkreis <paramref name="reach"/>; auf einer
    /// breiten Zeile bleibt er, wo er quer dazu steht. Null: Hier ist nichts, er bleibt stehen.
    /// </summary>
    public static (int Field, double X, double Y)? Snap(double x, double y, IReadOnlyList<PadArea> fields, double reach)
    {
        int best = -1;
        double least = double.MaxValue;
        for (int i = 0; i < fields.Count; i++)
        {
            var f = fields[i];
            double dx = System.Math.Max(0, System.Math.Max(f.X - x, x - f.Right)), dy = System.Math.Max(0, System.Math.Max(f.Y - y, y - f.Bottom));
            double away = System.Math.Sqrt(dx * dx + dy * dy);
            if (away > reach) continue;
            double cost = away > 0 ? 1e7 + away : f.Width * f.Height;
            if (cost < least) (least, best) = (cost, i);
        }
        if (best < 0) return null;
        var on = fields[best];
        return (best, Along(x, on.X, on.Width), Along(y, on.Y, on.Height));

        static double Along(double at, double start, double size) => size <= Field ? start + size / 2 : System.Math.Clamp(at, start + 12, start + size - 12);
    }
}
