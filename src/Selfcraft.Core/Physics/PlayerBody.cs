using Selfcraft.Core.Content.Modes;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Physics;

/// <summary>
/// Eingaben für einen Bewegungsschritt. <paramref name="Guard"/>: Wer mit dem Schild blockt, schleicht nur mit diesem Anteil
/// des Schleichtempos.
/// </summary>
public readonly record struct MoveInput(double Forward, double Strafe, bool Jump, bool Sprint, bool Sneak, double Guard = 1, double Load = 0);

/// <summary>
/// Körper des Spielers: Quader 0,6 × 1,8 m, Schwerkraft, Springen, Schwimmen und Zusammenstöße mit Blöcken.
/// Position ist die Mitte der Fußfläche.
/// </summary>
public sealed partial class PlayerBody
{
    public const double HalfWidth = 0.3;
    public const double Height = 1.8;
    public const double EyeHeight = 1.62;

    public const double WalkSpeed = 4.3;
    public const double SprintSpeed = 6.2;
    public const double SneakSpeed = 1.6;
    public const double Gravity = 28.0;
    public const double JumpVelocity = 8.6;
    public const double MaxFallSpeed = 60.0;

    /// <summary>
    /// Umbau Schritt 7, Teil 2: so hoch steigt man beim Gehen von selbst auf eine Stufe (ein halber Block, 8 Würfel). Volle Blöcke
    /// bleiben Hindernisse, nur Treppen, Halbblöcke, gemeißelte Stufen und Kanten nimmt man im Gehen. Ebenso weit geht es hinunter, ohne zu fallen.
    /// </summary>
    public const double StepHeight = 0.5;

    /// <summary>
    /// Stufe 4: So hoch steigt der Körper auf der runden Fläche eines Förderbands (Rand der Trommel am Anfang oder Ende einer Bahn) je Takt höchstens (zwei Pixel); ist die Stelle höher, klettert er
    /// über mehrere Takte, statt in einem Takt auf sie zu springen. Ebenso weit holt er sich beim Bergab nach, um am Riemen zu bleiben; fällt die Fläche steiler ab (der Rand der Trommel am Ende), fällt er.
    /// Bei schnellem Gang (schnelles Band, Sprint) darf es auf einer Schräge von 45° mehr sein, nämlich so viel, wie die Fläche dort selbst steigt oder fällt (<see cref="FollowReach"/>): sie trägt dann immer.
    /// </summary>
    public const double ClimbPerTick = 2.0 / Chiseled.Size;

    /// <summary>Bis zu welchem Gefälle (Höhe je Weg) die Fläche eines Förderbands als Schräge gilt, der der Körper bei jedem Tempo folgt; die Schräge hat 1, der Rand der Trommel ist steiler.</summary>
    private const double FollowSlope = 1.05;

    /// <summary>
    /// So viel höher oder tiefer folgt der Körper der Fläche der Bahn <paramref name="lane"/> in einem Takt, in dem er <paramref name="travel"/> Blöcke waagerecht zurücklegt: mindestens
    /// <see cref="ClimbPerTick"/>, auf einer Schräge so viel, wie sie auf dem Weg selbst steigt oder fällt (an den steileren Stellen der Trommel bleibt es bei <see cref="ClimbPerTick"/>).
    /// </summary>
    private static double FollowReach(IBlockAccess world, BlockPos lane, Vec3d at, double travel)
    {
        var (fx, fz) = Facings.Dir(Facings.Of(world.GetBlock(lane.X, lane.Y, lane.Z)));
        double along = fx != 0 ? (at.X - lane.X - 0.5) * fx : (at.Z - lane.Z - 0.5) * fz;
        bool slope = System.Math.Abs(Items.Belt.GradeAt(world, lane, System.Math.Clamp(along, -0.5, 0.5))) <= FollowSlope;
        return System.Math.Max(ClimbPerTick, slope ? FollowSlope * travel : 0);
    }

    /// <summary>
    /// So hoch (fünfzehn Pixel) darf der Rand der Trommel einer Bahn über den Füßen liegen, damit man in Laufrichtung der Bahn hinaufklettert (die Stufe ohne Sprung sind sonst ein halber
    /// Block und ein Pixel): am Anfang und Ende einer Bahn liegt die Fläche des Riemens am Rand gut einen halben Block hoch und steigt auf der Wölbung der Trommel bis 13 Pixel.
    /// </summary>
    private const double ClimbReach = 15.0 / Chiseled.Size;

    // Womit ihn die Strömung gerade schiebt (Blöcke je Sekunde, Waters.PushAt)
    private Vec3d _swept;

    // Stufe 4: der Körper klettert gerade an der Trommel eines Förderbands hinauf: im nächsten Takt zählt er als stehend, damit er weiter steigt
    private bool _climbing;

    /// <summary>Regel „Lauftempo“ als Faktor auf Gehen, Rennen und Schleichen; Sprung, Leitern und Fallen bleiben gleich.</summary>
    public double Pace { get; set; } = 1;

    /// <summary>Kreativmodus: Tempo beim Gehen und Fliegen (F1 und F2), sonst 1.</summary>
    public double Boost { get; set; } = 1;

    /// <summary>Kreativmodus: schwerelos fliegen, auch durch Blöcke (<see cref="Soar"/>).</summary>
    public FlyMode Fly { get; set; }

    /// <summary>Paket Explore: Der Gleitschirm ist offen (<see cref="Content.Explore.GliderFlight"/>).</summary>
    public bool Gliding { get; set; }

    /// <summary>Paket Dyeing: Der offene Schirm ist ein Fallschirm (<see cref="Content.ParachuteFlight"/>), nicht der Gleitschirm.</summary>
    public bool Parachute { get; set; }

    public Vec3d Position { get; set; }
    public Vec3d Velocity { get; set; }
    public bool OnGround { get; private set; }
    public bool InWater { get; private set; }

    /// <summary>Steckt mit den Füßen oder dem Bauch in Lava (Content/Modes).</summary>
    public bool InLava { get; private set; }

    /// <summary>Lava an den Füßen oder einen knappen Block darüber.</summary>
    public static bool TouchesLava(IBlockAccess world, Vec3d feet)
    {
        int x = (int)System.Math.Floor(feet.X), z = (int)System.Math.Floor(feet.Z);
        foreach (double up in (ReadOnlySpan<double>)[0.05, 0.9])
        {
            int y = (int)System.Math.Floor(feet.Y + up);
            ushort id = world.GetBlock(x, y, z);
            if (Content.Modes.ModeBlocks.IsLava(id) && feet.Y + up - y < Content.Modes.ModeBlocks.LavaHeight(id) / 16.0) return true;
        }
        return false;
    }

    /// <summary>Lief der Körper im letzten Schritt seitlich gegen einen Block?</summary>
    public bool BlockedSideways { get; private set; }

    /// <summary>
    /// So viel höher (oder tiefer) als der Körper ist der Blick noch: Beim Gehen über eine Stufe steht der Körper sofort oben, die Augen
    /// gleiten weich nach. Auf einer Treppe wird daraus eine gleichmäßige Fahrt ohne Ruckeln.
    /// </summary>
    public double EyeLag { get; private set; }

    private double _lagSpeed;

    /// <summary>Wie schnell die Augen einer Stufe nachkommen (je Sekunde): nach gut einer Fünftelsekunde ist der Blick oben.</summary>
    private const double EyeFollow = 22;

    /// <summary>Weiter als so viele Blöcke bleibt der Blick nie zurück.</summary>
    private const double EyeLagMost = 1.1;

    /// <summary>Die Augen dem Körper nachführen (gedämpfte Feder ohne Überschwingen, unabhängig von der Bildrate).</summary>
    private void FollowEye(double dt)
    {
        if (EyeLag == 0 && _lagSpeed == 0) return;
        double follow = _eyeFollow, push = (_lagSpeed + follow * EyeLag) * dt, fade = System.Math.Exp(-follow * dt);
        (EyeLag, _lagSpeed) = ((EyeLag + push) * fade, (_lagSpeed - follow * push) * fade);
        if (System.Math.Abs(EyeLag) < 1e-4 && System.Math.Abs(_lagSpeed) < 1e-3) EyeLag = _lagSpeed = 0;
    }

    private void Stepped(double height) => EyeLag = System.Math.Clamp(EyeLag - height, -EyeLagMost, EyeLagMost);

    /// <summary>Steiggeschwindigkeit, mit der man sich am Ufer aus dem Wasser zieht.</summary>
    public const double ClimbOutSpeed = 6.0;

    /// <summary>So weit (Blöcke) kommt die Körpermitte beim Steigen zur Wandseite hin, auch bei einer Leiter ohne Wand dahinter.</summary>
    private const double LadderStop = 0.2;

    /// <summary>Höchstens so schnell geht es auf einer Leiter seitwärts.</summary>
    private const double LadderSpeed = 3.0;

    /// <summary>Hängt oder steigt der Körper gerade an einer Leiter?</summary>
    public bool OnLadder { get; private set; }

    /// <summary>
    /// Schritt 6: Wie schnell der Block unter den Füßen den Spieler mitnimmt (Blöcke je Sekunde, waagerecht), etwa ein laufendes
    /// Förderband (<see cref="Items.Belt.Carry"/>); null oder (0, 0): gar nicht.
    /// </summary>
    public Func<BlockPos, (double X, double Z)>? Ground { get; set; }

    /// <summary>
    /// Stufe 3: Wie <see cref="Ground"/>, aber nach der genauen Stelle des Körpers (Mitte der Füße): auf einem Riemen, der steigt oder um die Trommel
    /// läuft, kommt je nach Neigung ein anderer Teil des Tempos waagerecht an (<see cref="Items.Belt.CarryAt"/>). Gesetzt, geht es <see cref="Ground"/> vor.
    /// </summary>
    public Func<Vec3d, (double X, double Z)>? Rider { get; set; }

    /// <summary>Blickrichtung um die senkrechte Achse in Bogenmaß, 0 = Blick nach -Z.</summary>
    public double Yaw { get; set; }

    /// <summary>Blick nach oben und unten in Bogenmaß.</summary>
    public double Pitch { get; set; }

    public Vec3d Eye => Position + new Vec3d(0, EyeHeight - EyeDrop + EyeLag, 0);

    /// <summary>So viel tiefer als im Stehen sind die Augen gerade (im Boot sitzt man).</summary>
    public double EyeDrop { get; set; }

    public Vec3d LookDirection => new(
        -System.Math.Sin(Yaw) * System.Math.Cos(Pitch),
        System.Math.Sin(Pitch),
        -System.Math.Cos(Yaw) * System.Math.Cos(Pitch));

    public void Step(IBlockAccess world, MoveInput input, double dt)
    {
        // Ein Restschritt aus der Zeitscheibenrechnung (0,1 s sind nicht genau sechs Sechzigstel) bewegt nichts, nähme aber den Boden unter den Füßen:
        // bei sehr niedriger Bildrate konnte man dann nicht springen
        if (dt < 1e-9) return;
        // Solange die Welt um den Spieler nicht geladen ist, bleibt er stehen. Das gilt auch für das Land unter ihm: Auf einer langsamen Leitung kommt es
        // manchmal nach dem eigenen Chunk, und er fiele durch die Lücke und steckte danach im Gestein.
        int cellX = (int)System.Math.Floor(Position.X), cellZ = (int)System.Math.Floor(Position.Z);
        if (!world.IsLoaded(cellX, (int)System.Math.Floor(Position.Y), cellZ) || Fly == FlyMode.Off && !world.IsLoaded(cellX, (int)System.Math.Floor(Position.Y - 1), cellZ))
        {
            Velocity = Vec3d.Zero;
            return;
        }

        if (Fly != FlyMode.Off)
        {
            Soar(world, input, dt);
            return;
        }
        if (RideCable(world, input, dt)) return; // Laufrolle (Content/Spans)
        if (WorkFree(world, dt)) return;
        ClearFlap(world);
        RideDeck(world); // Aufzug (MovingDeck.cs)
        StepOut(world);

        input = Stumbling(input, dt); // gestürzt (Content/Travel)
        InWater = IsInLiquid(world);
        InLava = TouchesLava(world, Position);
        bool wet = InWater || InLava; // in Lava schwimmt man wie im Wasser, nur viel zäher
        double speed = input.Sneak ? SneakSpeed * (input.Guard > 0 ? input.Guard : 1) : input.Sprint ? SprintSpeed : WalkSpeed;
        speed *= Pace * Boost;
        speed *= 1 - System.Math.Clamp(input.Load, 0, 0.5); // schwere Rüstung bremst (ArmorRules.Load)
        if (InLava) speed *= 0.25;
        else if (InWater) speed *= 0.55;
        speed *= BerryBushes.PaceAt(world, Position); // Brombeeren und Himbeeren halten einen fest
        speed *= Footing.Pace(world, Position); // Schnee bremst, Wege beschleunigen
        speed *= Content.Skimming.WalkShare(Gear); // mit Kufen oder Ski an den Füßen stakst man
        // Leitern: wer in der Luft ist, hält sich auch noch knapp über der obersten Sprosse
        var ladder = wet ? null : Ladders.At(world, Position, below: !OnGround);
        OnLadder = ladder is not null;
        if (ladder is not null && !OnGround) speed = System.Math.Min(speed, LadderSpeed);

        double sin = System.Math.Sin(Yaw), cos = System.Math.Cos(Yaw);
        double wx = -sin * input.Forward + cos * input.Strafe;
        double wz = -cos * input.Forward - sin * input.Strafe;
        double len = System.Math.Sqrt(wx * wx + wz * wz);
        if (len > 1) { wx /= len; wz /= len; }

        double accel = OnGround || wet || ladder is not null ? 14.0 : 3.0;
        double t = System.Math.Min(1, accel * dt);
        double vx = Velocity.X + (wx * speed - Velocity.X) * t;
        double vz = Velocity.Z + (wz * speed - Velocity.Z) * t;
        double vy = Velocity.Y;
        bool skims = Skim(world, input, speed, wet || ladder is not null || Gliding && !OnGround, dt, ref vx, ref vz); // Ski und Schlittschuhe (Content/Travel)

        // Am Ufer herausziehen: im oder knapp über dem Wasser, Sprungtaste gedrückt und gegen die Kante gelaufen.
        // Ohne das hängt man an einer Uferkante fest, die einen Block über der Wasserfläche liegt.
        bool climbOut = input.Jump && BlockedSideways && (wet || NearLiquidBelow(world));
        // Leiter (Vintage Story): hineinlaufen oder springen steigt (springen etwas schneller), schleichen klettert hinab, sonst hält man sich fest
        bool push = false;
        if (ladder is { } held)
        {
            var (fx, fz) = Facings.Dir(held.Facing);
            push = wx * fx + wz * fz > 0.35;
        }
        if (climbOut)
        {
            vy = System.Math.Max(vy, ClimbOutSpeed);
        }
        else if (wet)
        {
            vy -= Gravity * 0.25 * dt;
            if (input.Jump) vy = System.Math.Min(vy + 30 * dt, InLava ? 1.6 : 3.5);
            vy = System.Math.Max(vy, InLava ? -1.2 : -4.0);
        }
        else if (ladder is { } rung)
        {
            double up = Ladders.Speed(rung.Kind);
            bool top = Position.Y >= rung.Pos.Y + 1.02; // über der obersten Sprosse: hier steht man wie auf einer Stufe
            if (top && input.Jump) vy = JumpVelocity;
            else if ((push || input.Jump) && !top) vy = input.Jump ? up * 1.15 : up;
            else if (input.Sneak) vy = -up;
            // über der obersten Sprosse: liegt ihr Holm unter den Füßen, setzt man sich darauf, sonst hält man sich daran fest
            else if (!OnGround) vy = top && vy > 0 ? System.Math.Max(0, vy - Gravity * dt) : top && Collides(world, Position with { Y = rung.Pos.Y + 0.99 }) ? vy - Gravity * dt : 0;
            else vy -= Gravity * dt;
        }
        else if (Gliding && !OnGround)
        {
            (vx, vy, vz) = Parachute ? Content.ParachuteFlight.Step(new Vec3d(Velocity.X, vy, Velocity.Z), vx, vz, dt) // vx, vz: wohin die Tasten wollen
                : Content.Explore.GliderFlight.Step(new Vec3d(Velocity.X, vy, Velocity.Z), Yaw, Pitch, dt); // Paket Explore: die Tasten lenken nicht, nur der Blick
        }
        else
        {
            vy -= Gravity * dt;
            if (input.Jump && OnGround) vy = JumpVelocity;
            vy = System.Math.Max(vy, -MaxFallSpeed);
        }

        // Stufe 4: kletternd (an der Trommel eines Förderbands) gilt er als stehend, ohne Fallgeschwindigkeit
        bool climbing = _climbing;
        _climbing = false;
        if (climbing && vy < 0) vy = 0; // (ein Sprung geht dabei weiter)
        var before = Position;
        MoveAxis(world, 1, vy * dt, out bool hitY);
        OnGround = hitY && vy < 0 || climbing;
        FindDeck();
        if (hitY) vy = 0;

        double dx = vx * dt, dz = vz * dt;
        // Auf einem Zaun findet niemand Halt: Wer von oben darauf fällt, rutscht zur nächsten freien Seite hinunter
        bool slides = false;
        if (OnGround && Fences.Over(world, Position) && Fences.WayOff(world, Position) is { } off)
        {
            slides = true;
            (dx, dz) = (off.X * Fences.SlideSpeed * dt, off.Z * Fences.SlideSpeed * dt);
        }
        if (OnGround && (Rider is not null || Ground is not null))
        {
            // Schritt 6: das Band darunter trägt mit (die eigene Geschwindigkeit bleibt davon unberührt)
            var (gx, gz) = Rider is { } rider
                ? rider(Position)
                : Ground!(new BlockPos((int)System.Math.Floor(Position.X), (int)System.Math.Floor(Position.Y - 0.05), (int)System.Math.Floor(Position.Z)));
            dx += gx * dt;
            dz += gz * dt;
        }
        // Die Strömung nimmt mit; die eigene Geschwindigkeit gilt gegenüber dem Wasser. Wer an der Fläche wippt und kurz auftaucht, behält den Schub
        if (InWater) _swept = Waters.PushAt(world, Position with { Y = Position.Y + 0.4 }, OnGround);
        else if (OnGround || ladder is not null) _swept = Vec3d.Zero;
        dx += _swept.X * dt;
        dz += _swept.Z * dt;
        // wie an einer Wand stehen bleiben, auch wenn hinter der Leiter keine ist; über der obersten Sprosse geht es weiter (auf die Kante)
        if (push && ladder is { } toward && Position.Y < toward.Pos.Y + 1)
        {
            var (fx, fz) = Facings.Dir(toward.Facing);
            if (dx * fx > 0) dx = System.Math.Min(dx * fx, System.Math.Max(0, LadderStop - (Position.X - toward.Pos.X - 0.5) * fx)) * fx;
            if (dz * fz > 0) dz = System.Math.Min(dz * fz, System.Math.Max(0, LadderStop - (Position.Z - toward.Pos.Z - 0.5) * fz)) * fz;
        }
        double level = Position.Y;
        bool sneakGuard = input.Sneak && OnGround && !slides && !skims;
        MoveAxis(world, 0, dx, out bool hitX, step: OnGround);
        if (sneakGuard && !HasGroundBelow(world) && Ladders.At(world, Position, below: true) is null) { Position = Position with { X = before.X }; hitX = true; }
        MoveAxis(world, 2, dz, out bool hitZ, step: OnGround);
        if (sneakGuard && !HasGroundBelow(world) && Ladders.At(world, Position, below: true) is null) { Position = Position with { Z = before.Z }; hitZ = true; }
        double stepped = Position.Y - level;
        // Stufe 2: auf einer Förderband-Schräge bergab am Riemen bleiben (sonst schwebte man nach jedem Schritt kurz und fiele nach)
        if (OnGround && !_climbing && (dx != 0 || dz != 0) && Items.Belt.CellUnder(world, new BlockPos((int)System.Math.Floor(Position.X), (int)System.Math.Floor(Position.Y - 0.05), (int)System.Math.Floor(Position.Z))) is { } lane
            && Items.Belt.OnIncline(world, lane))
            Lower(world, FollowReach(world, lane, Position, System.Math.Sqrt(dx * dx + dz * dz)));
        // Treppen und Halbblöcke hinab: die Stufe gehen, statt an jeder Kante kurz zu fallen (Bänder haben ihre eigene Regel)
        else if (OnGround && !_climbing && !InWater && ladder is null && (dx != 0 || dz != 0) && !OnBelt(world, before) && !OnBelt(world, Position))
            Stepped(-Lower(world, skims ? Content.Skimming.FollowDown : StepHeight + StepSlack));
        if (skims) Skimmed(stepped, hitX, hitZ, ref vx, ref vz);
        FollowEye(dt);
        BlockedSideways = (hitX || hitZ) && (wx != 0 || wz != 0);
        if (hitX) vx = 0;
        if (hitZ) vz = 0;

        Velocity = new Vec3d(vx, vy, vz);
    }

    /// <summary>
    /// Fliegen im Kreativmodus: Springen steigt, Schleichen sinkt, Rennen ist doppelt so schnell. Nichts zieht nach unten; durch Blöcke
    /// geht es ohne jeden Zusammenstoß.
    /// </summary>
    private void Soar(IBlockAccess world, MoveInput input, double dt)
    {
        InWater = false;
        OnLadder = false;
        _climbing = _through = false;
        _swept = Vec3d.Zero;
        double speed = System.Math.Min(Flying.Fastest, Flying.BaseSpeed * Boost * (input.Sprint ? Flying.SprintFactor : 1));
        double sin = System.Math.Sin(Yaw), cos = System.Math.Cos(Yaw);
        double wx = -sin * input.Forward + cos * input.Strafe;
        double wz = -cos * input.Forward - sin * input.Strafe;
        double len = System.Math.Sqrt(wx * wx + wz * wz);
        if (len > 1) { wx /= len; wz /= len; }
        double up = (input.Jump ? 1 : 0) - (input.Sneak ? 1 : 0);
        double t = System.Math.Min(1, 12 * dt);
        double vx = Velocity.X + (wx * speed - Velocity.X) * t;
        double vy = Velocity.Y + (up * speed - Velocity.Y) * t;
        double vz = Velocity.Z + (wz * speed - Velocity.Z) * t;
        double dy = System.Math.Clamp(Position.Y + vy * dt, Flying.Lowest, Flying.Highest) - Position.Y;
        if (Fly == FlyMode.NoClip)
        {
            OnGround = BlockedSideways = false;
            Position = new Vec3d(Position.X + vx * dt, Position.Y + dy, Position.Z + vz * dt);
        }
        else
        {
            MoveAxis(world, 1, dy, out bool hitY);
            OnGround = hitY && vy < 0;
            if (hitY) vy = 0;
            MoveAxis(world, 0, vx * dt, out bool hitX);
            MoveAxis(world, 2, vz * dt, out bool hitZ);
            BlockedSideways = (hitX || hitZ) && (wx != 0 || wz != 0);
            if (hitX) vx = 0;
            if (hitZ) vz = 0;
        }
        FollowEye(dt);
        Velocity = new Vec3d(vx, vy, vz);
    }

    /// <summary>Die erste freie Stelle an oder über <paramref name="pos"/>: für den, der nach dem Fliegen durch Blöcke im Stein steckt.</summary>
    public static Vec3d FreeAbove(IBlockAccess world, Vec3d pos)
    {
        while (Collides(world, pos) && pos.Y < Flying.Highest) pos = pos with { Y = System.Math.Floor(pos.Y * 2 + 1) / 2 };
        return pos;
    }

    /// <summary>Steckt der Körper in einem Block, kommt er nach oben ins Freie.</summary>
    public void Unstick(IBlockAccess world)
    {
        var free = FreeAbove(world, Position);
        if (free == Position) return;
        Position = free;
        Velocity = Vec3d.Zero;
    }

    /// <summary>So schnell (Blöcke je Sekunde) drückt es einen aus Sand und Kies heraus, die auf einen gefallen sind.</summary>
    private const double WorkFreeSpeed = 4.0;

    /// <summary>
    /// Steckt der Körper in Sand oder Kies, der auf ihn gefallen ist, kommt er sanft wieder frei: zur Seite, wenn er nur am Rand darin steht,
    /// sonst nach oben auf den Block, solange dort Platz ist. Wer tiefer verschüttet ist, muss sich freigraben. Wahr, solange er darin steckt.
    /// </summary>
    private bool WorkFree(IBlockAccess world, double dt)
    {
        if (!InLoose(world, Position) || !Collides(world, Position)) return false;
        Velocity = Vec3d.Zero;
        OnGround = true;
        BlockedSideways = false;
        FollowEye(dt);
        double step = WorkFreeSpeed * dt;
        double cx = System.Math.Floor(Position.X), cz = System.Math.Floor(Position.Z);
        // Der Körper ist schmaler als ein Block: Höchstens zur nächsten Kante seines eigenen Felds muss er rücken
        double inX = System.Math.Clamp(Position.X, cx + HalfWidth, cx + 1 - HalfWidth), inZ = System.Math.Clamp(Position.Z, cz + HalfWidth, cz + 1 - HalfWidth);
        foreach (var free in new[] { Position with { X = inX }, Position with { Z = inZ }, Position with { X = inX, Z = inZ } })
        {
            if (Collides(world, free)) continue;
            Position = new Vec3d(Toward(Position.X, free.X, step), Position.Y, Toward(Position.Z, free.Z, step));
            return true;
        }
        var top = Position with { Y = System.Math.Floor(Position.Y) + 1 };
        if (!Collides(world, top)) Position = Position with { Y = Toward(Position.Y, top.Y, step) };
        return true;
    }

    /// <summary>Steht er in einem Ding, das kein fester Block ist (<see cref="Bulk"/>), geht er hindurch, bis er frei ist.</summary>
    private bool _through;

    /// <summary>
    /// Steckt der Körper in einem Kürbis, der dort wuchs, in einem Haufen, auf den jemand legte, oder nach dem Schlafen im Bett? Dann stellt er sich darauf;
    /// ist darüber kein Platz, geht er einfach hinaus.
    /// </summary>
    private void StepOut(IBlockAccess world)
    {
        _through = false;
        if (!Collides(world, Position) || Touches(world, Position, false)) return;
        for (int k = 1; k <= Chiseled.Size; k++)
        {
            double h = (double)k / Chiseled.Size + 1e-6;
            if (Collides(world, Position with { Y = Position.Y + h })) continue;
            Position = Position with { Y = Position.Y + h };
            Stepped(h);
            return;
        }
        _through = true;
    }

    private static double Toward(double from, double to, double most) => from + System.Math.Clamp(to - from, -most, most);

    /// <summary>Überschneidet der Körper hier einen Block Sand oder Kies?</summary>
    private static bool InLoose(IBlockAccess world, Vec3d pos)
    {
        int x0 = (int)System.Math.Floor(pos.X - HalfWidth), x1 = (int)System.Math.Floor(pos.X + HalfWidth - 1e-9);
        int y0 = (int)System.Math.Floor(pos.Y), y1 = (int)System.Math.Floor(pos.Y + Height - 1e-9);
        int z0 = (int)System.Math.Floor(pos.Z - HalfWidth), z1 = (int)System.Math.Floor(pos.Z + HalfWidth - 1e-9);
        for (int y = y0; y <= y1; y++)
        for (int z = z0; z <= z1; z++)
        for (int x = x0; x <= x1; x++)
            if (Falling.IsLoose(world.GetBlock(x, y, z))) return true;
        return false;
    }

    /// <summary>Spiel beim Hinuntergehen: der Körper steht eine Haaresbreite über dem Boden.</summary>
    private const double StepSlack = 0.01;

    /// <summary>Steht oder schwebt der Körper an dieser Stelle knapp über einem Förderband?</summary>
    private static bool OnBelt(IBlockAccess world, Vec3d at) =>
        Items.Belt.CellUnder(world, new BlockPos((int)System.Math.Floor(at.X), (int)System.Math.Floor(at.Y - 0.05), (int)System.Math.Floor(at.Z))) is not null;

    /// <summary>
    /// Den Körper bis zu <paramref name="reach"/> senkrecht auf den Boden darunter absetzen: auf der Fläche eines Förderbands und auf Stufen
    /// hinab. Liegt der Boden tiefer, bleibt der Körper, wo er ist, und fällt. Gibt zurück, wie weit es hinunterging.
    /// </summary>
    private double Lower(IBlockAccess world, double reach)
    {
        // schon aufgesetzt (bis auf eine Haaresbreite): nichts zu tun. Ein größerer Abstand als der Fall eines Taktes (0,12 Pixel) würde sonst als Luft gelten und zum Fallen führen
        if (Hits(world, Position with { Y = Position.Y - 0.001 })) return 0;
        for (int k = 1; (k - 1) / 16.0 < reach - 1e-9; k++)
        {
            if (!Hits(world, Position with { Y = Position.Y - k / 16.0 })) continue;
            double lo = (k - 1) / 16.0, hi = k / 16.0;
            for (int i = 0; i < 8; i++)
            {
                double mid = (lo + hi) / 2;
                if (Hits(world, Position with { Y = Position.Y - mid })) hi = mid; else lo = mid;
            }
            if (lo > reach + 1e-9) return 0;
            Position = Position with { Y = Position.Y - lo };
            return lo;
        }
        return 0;
    }

    /// <summary>Würde der Körper an dieser Stelle einen festen Block berühren?</summary>
    public static bool Collides(IBlockAccess world, Vec3d pos) => Touches(world, pos, true);

    private bool Hits(IBlockAccess world, Vec3d pos) => Touches(world, pos, !_through) || HitsDeck(pos);

    private static bool Touches(IBlockAccess world, Vec3d pos, bool bulk)
    {
        int x0 = (int)System.Math.Floor(pos.X - HalfWidth), x1 = (int)System.Math.Floor(pos.X + HalfWidth - 1e-9);
        int y0 = (int)System.Math.Floor(pos.Y), y1 = (int)System.Math.Floor(pos.Y + Height - 1e-9);
        int z0 = (int)System.Math.Floor(pos.Z - HalfWidth), z1 = (int)System.Math.Floor(pos.Z + HalfWidth - 1e-9);
        for (int y = y0; y <= y1; y++)
        for (int z = z0; z <= z1; z++)
        for (int x = x0; x <= x1; x++)
        {
            if (y < 0) return true;
            // Umbau Schritt 7, Teil 2: gemeißelte Blöcke nur mit ihren stehenden Würfeln
            if (Chiseled.SolidIn(world, x, y, z, pos.X - HalfWidth, pos.Y, pos.Z - HalfWidth, pos.X + HalfWidth, pos.Y + Height, pos.Z + HalfWidth, bulk))
                return true;
        }
        // Stufe 2: der Überstand einer Förderband-Schräge liegt im Block darüber, also in der Reihe unter den Füßen nachsehen
        for (int z = z0; z <= z1; z++)
        for (int x = x0; x <= x1; x++)
            if (y0 > 0 && Chiseled.SlopeSpillIn(world, x, y0 - 1, z, pos.X - HalfWidth, pos.Y, pos.Z - HalfWidth, pos.X + HalfWidth, pos.Y + Height, pos.Z + HalfWidth))
                return true;
        return AtRail(world, pos); // Hängebrücke
    }

    /// <summary>Überschneidet der Körper an <paramref name="pos"/> den Block <paramref name="block"/>?</summary>
    public static bool Intersects(Vec3d pos, BlockPos block) =>
        pos.X + HalfWidth > block.X && pos.X - HalfWidth < block.X + 1 &&
        pos.Y + Height > block.Y && pos.Y < block.Y + 1 &&
        pos.Z + HalfWidth > block.Z && pos.Z - HalfWidth < block.Z + 1;

    /// <summary>Nimmt dieser Block dem Körper an <paramref name="pos"/> den Platz, wenn er nach <paramref name="block"/> kommt? Alles, was aufhält, setzt man nicht auf jemanden.</summary>
    public static bool InWayOf(Vec3d pos, BlockPos block, ushort id) => Ladders.Is(id) ? IntersectsLadder(pos, block, Ladders.Facing(id))
        : Content.HomeIds.IsRailing(id) ? Content.HomeShapes.BoxesOf(id, -1).Any(b => Gates.Touches(b, block.X, block.Y, block.Z, pos.X - HalfWidth, pos.Y, pos.Z - HalfWidth, pos.X + HalfWidth, pos.Y + Height, pos.Z + HalfWidth)) // dünn an der Kante
        : Content.HouseShapes.HasBoxes(id) ? Content.HouseShapes.BoxesOf(id, 0).Any(b => Gates.Touches(b, block.X, block.Y, block.Z, pos.X - HalfWidth, pos.Y, pos.Z - HalfWidth, pos.X + HalfWidth, pos.Y + Height, pos.Z + HalfWidth)) // Paket House
        : (BlockRegistry.IsSolid(id) || Bulk.Has(id)) && Intersects(pos, block);

    /// <summary>Die Leiter ist dünn: In ihr Feld darf man sie setzen, solange man nicht genau an der Wand steht.</summary>
    private static bool IntersectsLadder(Vec3d pos, BlockPos block, int facing)
    {
        var (x0, y0, z0, x1, y1, z1) = Ladders.Box(facing);
        return Gates.Touches(new GateBox(x0, y0, z0, x1, y1, z1), block.X, block.Y, block.Z, pos.X - HalfWidth, pos.Y, pos.Z - HalfWidth, pos.X + HalfWidth, pos.Y + Height, pos.Z + HalfWidth);
    }

    /// <summary>Stünde der Körper an <paramref name="pos"/> in dieser Treppe oder diesem Halbblock (noch ohne Ecke), wenn sie nach <paramref name="block"/> kämen?</summary>
    public static bool IntersectsShape(Vec3d pos, BlockPos block, ushort shape)
    {
        foreach (var b in Shapes.BoxesOf(Shapes.Octants(shape)))
            if (Gates.Touches(b, block.X, block.Y, block.Z, pos.X - HalfWidth, pos.Y, pos.Z - HalfWidth, pos.X + HalfWidth, pos.Y + Height, pos.Z + HalfWidth)) return true;
        return false;
    }

    /// <summary>
    /// Kommt der Körper auf dieser Achse nicht dorthin? Weil dort ein Block ist, oder seitlich, weil er über einen Zaun müsste, der für ihn höher reicht,
    /// als er springt (<see cref="Fences.Over"/>). Wer schon über dem Zaun ist, weil er von weiter oben kam, kann sich noch bewegen.
    /// </summary>
    private bool Stops(IBlockAccess world, Vec3d at, int axis) => Hits(world, at) || axis != 1 && Fences.Over(world, at) && !Fences.Over(world, Position);

    private void MoveAxis(IBlockAccess world, int axis, double delta, out bool hit, bool step = false)
    {
        hit = false;
        if (delta == 0) return;
        // In kleinen Schritten bewegen, damit auch schnelle Stürze nicht durch Blöcke fallen.
        int steps = (int)System.Math.Ceiling(System.Math.Abs(delta) / 0.25);
        double part = delta / steps;
        for (int i = 0; i < steps; i++)
        {
            var next = axis switch
            {
                0 => Position with { X = Position.X + part },
                1 => Position with { Y = Position.Y + part },
                _ => Position with { Z = Position.Z + part },
            };
            if (Stops(world, next, axis))
            {
                // Teil 2: auf dem Boden waagerecht gegen eine niedrige Kante: in Würfelschritten bis zu einem halben Block hinauf
                if (step && axis != 1 && StepUp(world, next, axis) is { } lifted)
                {
                    if (!lifted.Climbing && !OnBelt(world, lifted.Pos)) Stepped(lifted.Pos.Y - Position.Y);
                    Position = lifted.Pos;
                    if (!lifted.Climbing) continue;
                    // Stufe 4: erst ein Stück hinauf, die Stelle selbst im nächsten Takt: der Rest des Schritts bleibt liegen
                    _climbing = true;
                    return;
                }
                hit = true;
                Position = SnapToContact(world, axis, part);
                return;
            }
            Position = next;
        }
    }

    /// <summary>
    /// Die niedrigste Stelle bis <see cref="StepHeight"/> über <paramref name="next"/>, an der man frei steht, oder null. Landet man dabei auf einer geneigten
    /// oder runden Fläche eines Förderbands, nicht in Würfelschritten, sondern genau auf ihr (Stufe 3: sonst schwebte man nach jedem Schritt bis zu einem
    /// Würfel über dem Riemen und müsste jedes Mal nachfallen). Auf dieser Fläche zählt ein Pixel mehr: der Rand der Trommel liegt am Anfang einer Bahn gerade einen halben
    /// Block über dem Boden (8,2 Pixel mit dem Fenster der Kollision), und dort soll man ohne Sprung auftreten können.
    /// </summary>
    private (Vec3d Pos, bool Climbing)? StepUp(IBlockAccess world, Vec3d next, int axis)
    {
        int whole = (int)(_stepTop * Chiseled.Size);
        for (int k = 1; k <= (int)System.Math.Round(System.Math.Max(ClimbReach, _stepTop) * Chiseled.Size); k++)
        {
            double h = (double)k / Chiseled.Size + 1e-6;
            if (Hits(world, Position with { Y = Position.Y + h })) return null; // darüber ist kein Platz
            var up = next with { Y = next.Y + h };
            if (Stops(world, up, axis)) continue;
            var lane = Items.Belt.CellUnder(world, new BlockPos((int)System.Math.Floor(up.X), (int)System.Math.Floor(up.Y - 0.05), (int)System.Math.Floor(up.Z)));
            bool round = lane is { } cell && Items.Belt.OnIncline(world, cell);
            if (!round) return k > whole ? null : (up, false);
            // Stufe 4: über den Rand der Trommel steigt man nur in Richtung der Bahn hinauf (von der Seite her bleibt der Riemen eine Wand), und dort auch höher als eine Stufe
            var (dx, dz) = Facings.Dir(Facings.Of(world.GetBlock(lane!.Value.X, lane.Value.Y, lane.Value.Z)));
            if (k > whole + 1 && axis != (dx != 0 ? 0 : 2)) return null;
            double lo = (double)(k - 1) / Chiseled.Size, hi = h;
            for (int i = 0; i < 12; i++)
            {
                double mid = (lo + hi) / 2;
                if (Hits(world, next with { Y = next.Y + mid })) lo = mid; else hi = mid;
            }
            if (hi <= FollowReach(world, lane!.Value, next, System.Math.Sqrt((next.X - Position.X) * (next.X - Position.X) + (next.Z - Position.Z) * (next.Z - Position.Z))) + 1e-6) return (next with { Y = next.Y + hi }, false);
            // zu hoch für einen Takt: zwei Pixel hinauf, an Ort und Stelle; der Rest in den nächsten Takten
            var rise = Position with { Y = Position.Y + ClimbPerTick };
            return Hits(world, rise) ? null : (rise, true);
        }
        return null;
    }

    /// <summary>Schiebt den Körper bis knapp an die Blockkante heran.</summary>
    private Vec3d SnapToContact(IBlockAccess world, int axis, double part)
    {
        double lo = 0, hi = part;
        for (int i = 0; i < 12; i++)
        {
            double mid = (lo + hi) / 2;
            var p = axis switch
            {
                0 => Position with { X = Position.X + mid },
                1 => Position with { Y = Position.Y + mid },
                _ => Position with { Z = Position.Z + mid },
            };
            if (Stops(world, p, axis)) hi = mid; else lo = mid;
        }
        return axis switch
        {
            0 => Position with { X = Position.X + lo },
            1 => Position with { Y = Position.Y + lo },
            _ => Position with { Z = Position.Z + lo },
        };
    }

    /// <summary>Boden unter den Füßen oder höchstens eine Stufe tiefer: Weiter geht es beim Schleichen nicht über eine Kante.</summary>
    private bool HasGroundBelow(IBlockAccess world) => Hits(world, Position with { Y = Position.Y - StepHeight - StepSlack });

    private bool IsInLiquid(IBlockAccess world) => InLiquid(world, Position);

    /// <summary>Ab so viel Wasser über den Füßen schwimmt man (zwei Drittel der Körpergröße); darunter watet man.</summary>
    public const double SwimDepth = Height * 0.66;

    /// <summary>Steht oder schwimmt jemand, dessen Füße hier sind, im Wasser? Mit <paramref name="depth"/>: Reicht es so hoch?</summary>
    public static bool InLiquid(IBlockAccess world, Vec3d feet, double depth = 0.4)
    {
        double y = feet.Y + depth;
        var p = new Vec3d(feet.X, y, feet.Z).ToBlockPos();
        // Flaches, fließendes Wasser und das Meer bei Ebbe tragen nur, wenn man unter ihrer Oberfläche ist.
        return y - p.Y < Waters.Fill(world, p.X, p.Y, p.Z);
    }

    /// <summary>Wasser an den Füßen oder bis gut einen Block darunter (beim Herausklettern).</summary>
    private bool NearLiquidBelow(IBlockAccess world)
    {
        int x = (int)System.Math.Floor(Position.X), z = (int)System.Math.Floor(Position.Z);
        for (int i = 0; i <= 1; i++)
        {
            int y = (int)System.Math.Floor(Position.Y - 1.3 * i);
            if (Waters.IsWet(world, x, y, z)) return true;
        }
        return false;
    }
}
