using Selfcraft.Core.Audio;
using Selfcraft.Core.Items;
using Selfcraft.Core.Net;

namespace Selfcraft.Core.Effects;

/// <summary>
/// Wie die Hand ein Heilmittel anwendet: kauen, trinken, einen Verband wickeln, eine Salbe verstreichen, einen Umschlag andrücken, aus dem Verbandskasten
/// nehmen (<see cref="Kit"/>: die linke Hand hält den Kasten am Griff, die rechte öffnet den Deckel). Wirkung und Klang folgen weiter der Art des Heilmittels
/// (<see cref="UseMotion.StyleOf(ItemDef)"/>: der Kasten ist ein Verband), nur die Haltung der Hände ist eine eigene (<see cref="UseMotion.HandStyleOf"/>).
/// </summary>
public enum UseStyle : byte { Eat, Sip, Wrap, Smear, Press, Kit }

/// <summary>
/// Lage des Gegenstands beim Anwenden, im Kameraraum (Drehung als Euler YXZ wie in Godot, Rad) und als Maßstab gegenüber der Ruhe (1 = wie sonst in der Faust).
/// Der Gegenstand hängt an der Faust und dreht sich dort; wohin er blickt, ist damit unabhängig von der Haltung des Arms.
/// </summary>
public readonly record struct UseItem(float Pitch, float Yaw, float Roll, float Scale);

/// <summary>
/// Die Ich-Sicht der Hand beim Anwenden, ohne Godot: wo Faust und Gegenstand im Kameraraum liegen und wo sie im Bild landen. Die Maße sind die von
/// <c>PlayerController</c> (Schulter in Ruhe: Drehung 0,32 / 0,18, Lage (0,4 | −0,52 | −0,12); Handgelenk 0,46 vor der Schulter; flache Gegenstände
/// 0,36 breit, mit der Unterkante in der Faust) und das Sichtfeld der Kamera (75 Grad senkrecht). Ändert sich dort etwas, muss es hier mit.
/// </summary>
public static class UseView
{
    /// <summary>Senkrechtes Sichtfeld der Kamera in Grad.</summary>
    public const float Fov = 75;

    public const float RestPitch = 0.32f, RestYaw = 0.18f;
    public static readonly (float X, float Y, float Z) ShoulderAt = (0.4f, -0.52f, -0.12f);
    public static readonly (float X, float Y, float Z) OffShoulderAt = (-0.4f, -0.52f, -0.12f);

    /// <summary>Handgelenk im Rahmen der Schulter.</summary>
    public static readonly (float X, float Y, float Z) WristAt = (0, 0, -0.46f);

    /// <summary>Mitte der Faust im Rahmen des Handgelenks: hier hält sie den Gegenstand.</summary>
    public static readonly (float X, float Y, float Z) Grip = (0, -0.005f, -0.04f);

    /// <summary>Kantenlänge eines flachen Gegenstands in der Faust bei Maßstab 1, und wie hoch seine Mitte dann über der Faust liegt.</summary>
    public const float PlateSize = 0.36f, PlateUp = 0.135f;

    /// <summary>Brennweite in Bildpunkten für ein Bild dieser Höhe.</summary>
    public static float Focal(int height) => height / 2f / MathF.Tan(Fov * MathF.PI / 360f);

    /// <summary>Ein Punkt des Kameraraums (X rechts, Y oben, −Z nach vorn) im Bild; Bildpunkte von links oben.</summary>
    public static (float X, float Y) Project((float X, float Y, float Z) p, int width = 1600, int height = 900)
    {
        float depth = System.Math.Max(0.02f, -p.Z), f = Focal(height);
        return (width / 2f + f * p.X / depth, height / 2f - f * p.Y / depth);
    }

    /// <summary>Der Punkt im Kameraraum, der bei Tiefe <paramref name="depth"/> an diesem Bildpunkt liegt.</summary>
    public static (float X, float Y, float Z) Unproject(float sx, float sy, float depth, int width = 1600, int height = 900)
    {
        float f = Focal(height);
        return ((sx - width / 2f) * depth / f, -(sy - height / 2f) * depth / f, -depth);
    }

    /// <summary>Die Faust im Kameraraum.</summary>
    public static (float X, float Y, float Z) GripAt(HandPose pose)
    {
        var (s, _) = Arm(pose);
        return Add(ShoulderPos(pose), Mul(s, Add(WristAt, Mul(RotX(pose.Wrist), Grip))));
    }

    /// <summary>Ein Punkt der Platte (u, v von −0,5 bis 0,5, v nach oben) im Kameraraum, mit der Hand in dieser Lage und dem Gegenstand in jener.</summary>
    public static (float X, float Y, float Z) PlatePoint(HandPose pose, UseItem item, float u, float v) => ItemPoint(PlateCenter(pose, item), item, (u, v, 0));

    /// <summary>Die Mitte des Gegenstands im Kameraraum, wenn die Faust ihn hält: <see cref="PlateUp"/> über der Faust, in seiner Richtung.</summary>
    public static (float X, float Y, float Z) PlateCenter(HandPose pose, UseItem item) =>
        Add(GripAt(pose), Mul(Euler(item.Pitch, item.Yaw, item.Roll), (0, PlateUp * item.Scale, 0)));

    /// <summary>
    /// Ein Punkt der Form (<paramref name="mesh"/> in Blöcken um ihre Mitte, wie das Netz von <c>Models.Item</c>) im Kameraraum, wenn die Mitte bei
    /// <paramref name="center"/> liegt und der Gegenstand wie <paramref name="item"/> gedreht und vergrößert ist (ein Block des Netzes ist <see cref="PlateSize"/> mal Maßstab groß).
    /// </summary>
    public static (float X, float Y, float Z) ItemPoint((float X, float Y, float Z) center, UseItem item, (float X, float Y, float Z) mesh)
    {
        float size = PlateSize * item.Scale;
        return Add(center, Mul(Euler(item.Pitch, item.Yaw, item.Roll), (mesh.X * size, mesh.Y * size, mesh.Z * size)));
    }

    /// <summary>Lage der Schulter eines Arms (Drehung Euler YXZ, Handgelenk gerade), dessen Faust bei <paramref name="fist"/> liegt.</summary>
    public static (float X, float Y, float Z) ShoulderForFist((float X, float Y, float Z) fist, (float Pitch, float Yaw, float Roll) arm) =>
        Sub(fist, Mul(Euler(arm.Pitch, arm.Yaw, arm.Roll), Add(WristAt, Grip)));

    private static (Mat3 Shoulder, Mat3 Wrist) Arm(HandPose pose)
    {
        var s = Euler(RestPitch + pose.Pitch, RestYaw + pose.Yaw, pose.Roll);
        return (s, s * RotX(pose.Wrist));
    }

    private static (float X, float Y, float Z) ShoulderPos(HandPose pose) => (ShoulderAt.X + pose.X, ShoulderAt.Y + pose.Y, ShoulderAt.Z + pose.Z);

    /// <summary>
    /// Die Pose der Hand so, dass die Mitte der Platte bei <paramref name="plate"/> liegt, wenn der Arm mit den Gesamtwinkeln <paramref name="arm"/>
    /// (Drehung um die Schulter) steht, das Handgelenk <paramref name="wrist"/> kippt und der Gegenstand <paramref name="item"/> zeigt.
    /// </summary>
    public static HandPose Solve((float X, float Y, float Z) plate, (float Pitch, float Yaw, float Roll) arm, float wrist, UseItem item)
    {
        var grip = Sub(plate, Mul(Euler(item.Pitch, item.Yaw, item.Roll), (0, PlateUp * item.Scale, 0)));
        var rs = Euler(arm.Pitch, arm.Yaw, arm.Roll);
        var shoulder = Sub(grip, Mul(rs, Add(WristAt, Mul(RotX(wrist), Grip))));
        return new HandPose(shoulder.X - ShoulderAt.X, shoulder.Y - ShoulderAt.Y, shoulder.Z - ShoulderAt.Z, arm.Pitch - RestPitch, arm.Yaw - RestYaw, arm.Roll, wrist);
    }

    /// <summary>Wie weit der Ärmel des linken Arms hinter die Schulter reicht (<c>DressedArm</c> in <c>PlayerController</c>): so bleibt sein Ende außerhalb des Bildes.</summary>
    public const float OffSleeveBack = 0.5f;

    /// <summary>Ein Punkt <paramref name="local"/> im Rahmen eines Arms (Schulter bei <paramref name="shoulder"/>, gedreht um <paramref name="turn"/>) im Kameraraum.</summary>
    public static (float X, float Y, float Z) ArmPoint((float X, float Y, float Z) shoulder, (float Pitch, float Yaw, float Roll) turn, (float X, float Y, float Z) local) =>
        Add(shoulder, Mul(Euler(turn.Pitch, turn.Yaw, turn.Roll), local));

    /// <summary>Lage der Schulter des anderen Arms, so dass sein Handgelenk bei <paramref name="wrist"/> liegt (Drehung Euler YXZ).</summary>
    public static (float X, float Y, float Z) OffShoulderFor((float X, float Y, float Z) wrist, (float Pitch, float Yaw, float Roll) arm) =>
        Sub(wrist, Mul(Euler(arm.Pitch, arm.Yaw, arm.Roll), WristAt));

    // ---------------- kleine Rechnung mit Dreh-Matrizen ----------------

    private readonly record struct Mat3(float A, float B, float C, float D, float E, float F, float G, float H, float I)
    {
        public static Mat3 operator *(Mat3 m, Mat3 n) => new(
            m.A * n.A + m.B * n.D + m.C * n.G, m.A * n.B + m.B * n.E + m.C * n.H, m.A * n.C + m.B * n.F + m.C * n.I,
            m.D * n.A + m.E * n.D + m.F * n.G, m.D * n.B + m.E * n.E + m.F * n.H, m.D * n.C + m.E * n.F + m.F * n.I,
            m.G * n.A + m.H * n.D + m.I * n.G, m.G * n.B + m.H * n.E + m.I * n.H, m.G * n.C + m.H * n.F + m.I * n.I);
    }

    private static (float X, float Y, float Z) Mul(Mat3 m, (float X, float Y, float Z) v) =>
        (m.A * v.X + m.B * v.Y + m.C * v.Z, m.D * v.X + m.E * v.Y + m.F * v.Z, m.G * v.X + m.H * v.Y + m.I * v.Z);

    private static (float X, float Y, float Z) Add((float X, float Y, float Z) a, (float X, float Y, float Z) b) => (a.X + b.X, a.Y + b.Y, a.Z + b.Z);

    private static (float X, float Y, float Z) Sub((float X, float Y, float Z) a, (float X, float Y, float Z) b) => (a.X - b.X, a.Y - b.Y, a.Z - b.Z);

    private static Mat3 RotX(float t) => new(1, 0, 0, 0, MathF.Cos(t), -MathF.Sin(t), 0, MathF.Sin(t), MathF.Cos(t));

    private static Mat3 RotY(float t) => new(MathF.Cos(t), 0, MathF.Sin(t), 0, 1, 0, -MathF.Sin(t), 0, MathF.Cos(t));

    private static Mat3 RotZ(float t) => new(MathF.Cos(t), -MathF.Sin(t), 0, MathF.Sin(t), MathF.Cos(t), 0, 0, 0, 1);

    /// <summary>Wie <c>Basis.FromEuler</c> in Godot (Reihenfolge YXZ): erst um Z, dann um X, zuletzt um Y.</summary>
    private static Mat3 Euler(float x, float y, float z) => RotY(y) * RotX(x) * RotZ(z);
}

/// <summary>
/// Die Hand beim Anwenden eines Heilmittels (rechte Taste halten), ohne Godot, damit sich die Bewegung prüfen lässt. Tee, Tinkturen und Tränke hebt
/// man vor dem Körper zur Bildmitte unten und kippt sie sacht; Kräuter hält man dort und kaut; Verband und Umschlag wickelt oder drückt die Hand
/// auf den linken Unterarm, der dafür ins Bild kommt, Salben tupft und streicht sie darauf. Gilt die Anwendung einem anderen Spieler, streckt sich die
/// Hand nach vorn zu ihm hin und streicht dort auf Brusthöhe (kein Unterarm im Bild).
/// Alle Lagen sind Abweichungen von der Ruhelage wie bei <see cref="Motion.Hand(SwingStyle, float, double, float, float)"/>, gerechnet aus dem, was im
/// Bild stehen soll (<see cref="UseView"/>): Mitte des Gegenstands in Bildpunkten (Bild 1600 × 900), Tiefe, Armwinkel, Lage des Gegenstands.
/// </summary>
public static class UseMotion
{
    /// <summary>Welche Bewegung zu diesem Heilmittel gehört: dieselbe Wahl wie beim Klang (<see cref="Healing.SoundOf"/>), ein Umschlag wird aber angedrückt.</summary>
    public static UseStyle StyleOf(ItemDef def)
    {
        if (IsSipped(def)) return UseStyle.Sip;
        var style = StyleOf(Healing.SoundOf(def));
        bool poultice = def.Name.Contains("umschlag", System.StringComparison.OrdinalIgnoreCase) || def.Key.Contains("poultice", System.StringComparison.OrdinalIgnoreCase);
        return style == UseStyle.Smear && poultice ? UseStyle.Press : style;
    }

    /// <summary>
    /// Ein Becher mit Getränk (Saft, Wein, Bier, Wodka, Met) oder eine Schüssel mit Mahlzeit (kein Heilmittel) führt man wie einen Becher Tee zum Mund: die Öffnung blickt schräg zur
    /// Kamera, Spiegel und Inhalt bleiben zu sehen (<see cref="UseStyle.Sip"/>). Die Hand zeigt das aber erst, wenn der Spielstand sie für diesen Gegenstand einblendet
    /// (<c>PlayerController.UsePose</c> tut es bisher nur für Heilmittel).
    /// </summary>
    public static bool IsSipped(ItemDef def) => Drinks.ByCup(def.Id) is not null || Cooking.IsBowlMeal(def.Id);

    /// <summary>Ist es der Verbandskasten (Schlüssel oder Name)?</summary>
    public static bool IsKit(ItemDef def) =>
        def.Key.Contains("first_aid_kit", System.StringComparison.OrdinalIgnoreCase) || def.Name.Contains("verbandskasten", System.StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Wie die Hände ihn zeigen: wie <see cref="StyleOf(ItemDef)"/>, nur der Verbandskasten hat eine eigene Haltung (<see cref="UseStyle.Kit"/>), solange die linke Hand frei ist,
    /// um ihn zu halten (<paramref name="offHandFree"/>); sonst wird er wie ein Verband gewickelt. Wirkung, Klang und Anlegen bei anderen richten sich nach <see cref="StyleOf(ItemDef)"/>.
    /// </summary>
    public static UseStyle HandStyleOf(ItemDef def, bool offHandFree = true) => IsKit(def) && offHandFree ? UseStyle.Kit : StyleOf(def);

    public static UseStyle StyleOf(Sound sound) => sound switch
    {
        Sound.Bandage => UseStyle.Wrap,
        Sound.Salve or Sound.Spray => UseStyle.Smear, // die Dose fährt über die Wunde wie die Hand mit der Salbe
        Sound.Drink => UseStyle.Sip,
        _ => UseStyle.Eat,
    };

    /// <summary>
    /// Streicht die Hand über den eigenen linken Unterarm (dann ist er im Bild zu sehen)? Bei einem anderen Spieler (<paramref name="onOther"/>) nie: dann
    /// streckt sich die Hand nach vorn.
    /// </summary>
    public static bool ShowsForearm(UseStyle style, bool onOther = false) => !onOther && style is UseStyle.Wrap or UseStyle.Smear or UseStyle.Press;

    /// <summary>
    /// Der linke Unterarm für Verband, Salbe und Umschlag: Lage der Schulter und Drehung (Euler YXZ) im Kameraraum. Er liegt von links unten schräg ins Bild,
    /// das Handgelenk etwas rechts der Bildmitte unter der Hand mit dem Verband; sein Ärmel reicht aus dem Bild.
    /// </summary>
    public static ((float X, float Y, float Z) Shoulder, (float Pitch, float Yaw, float Roll) Turn) Forearm()
    {
        var turn = (Pitch: 0.32f, Yaw: -1.3f, Roll: 0f);
        return (UseView.OffShoulderFor(UseView.Unproject(800, 625, 0.62f), turn), turn);
    }

    // ---------------- Verbandskasten: links am Griff gehalten, rechts am Deckel ----------------

    /// <summary>Der Griffbügel des Kastens in Blöcken um die Mitte der Form (<c>Models.HealingForm</c>): hier fasst die linke Faust zu.</summary>
    public static readonly (float X, float Y, float Z) KitHandle = (0, 0.4f, 0);

    /// <summary>Wo die rechte Faust den Deckel fasst, in Blöcken um die Mitte der Form: vorn rechts über der Schließe; beim Öffnen hebt sie sich und weicht zurück.</summary>
    public static readonly (float X, float Y, float Z) KitLid = (0.28f, 0.29f, 0.25f);

    /// <summary>Der Kasten im Bild: Mitte (Bildpunkt und Tiefe) und Lage. Er hängt vor der Brust, ein wenig links vom Fadenkreuz; bei einem anderen Spieler wird er zur Seite gehalten.</summary>
    private static (float Sx, float Sy, float Depth, UseItem Item) KitSpot(float progress, bool onOther)
    {
        float once = (float)System.Math.Sin(System.Math.Clamp(progress, 0, 1) * System.Math.PI);
        return onOther
            ? (440, 610, 0.60f, new UseItem(0.20f, 0.45f, -0.20f, 0.72f))
            : (680, 545, 0.60f, new UseItem(0.30f - 0.04f * once, 0.15f, -0.04f, 0.90f));
    }

    /// <summary>
    /// Der linke Arm mit dem Kasten: Lage der Schulter und Drehung (Euler YXZ) im Kameraraum. Er kommt von links ins Bild, fast waagerecht auf Höhe des Griffs, die Faust
    /// umfasst den Bügel; der Ärmel reicht aus dem Bild. Bei einem anderen Spieler (<paramref name="onOther"/>) hängt der Kasten tiefer links.
    /// </summary>
    public static ((float X, float Y, float Z) Shoulder, (float Pitch, float Yaw, float Roll) Turn) KitArm(float progress, bool onOther = false)
    {
        var turn = onOther ? (Pitch: 0.30f, Yaw: -1.15f, Roll: 0f) : (Pitch: -0.10f, Yaw: -1.25f, Roll: 0f);
        var fist = ItemPoint(UseStyle.Kit, progress, onOther, KitHandle);
        return (UseView.ShoulderForFist(fist, turn), turn);
    }

    /// <summary>Wohin die rechte Faust beim Anwenden am Kasten greift: erst am Deckel, dann hebt sie ihn (eine Bewegung hin und zurück, Anfang und Ende gleich).</summary>
    private static (float X, float Y, float Z) KitFist(float progress)
    {
        float once = (float)System.Math.Sin(System.Math.Clamp(progress, 0, 1) * System.Math.PI);
        float lift = once * once;
        return (KitLid.X - 0.03f * lift, KitLid.Y + 0.17f * lift, KitLid.Z - 0.12f * lift);
    }

    private static HandPose KitHand(float progress, bool onOther)
    {
        // bei einem anderen Spieler streckt sich die (leere) rechte Hand nach vorn wie beim Verband, der Kasten hängt links
        if (onOther) return Hand(UseStyle.Wrap, progress, true);
        var fist = ItemPoint(UseStyle.Kit, progress, false, KitFist(progress));
        return UseView.Solve(fist, (0.42f, 0.55f, 0f), 0.05f, new UseItem(0, 0, 0, 0));
    }

    /// <summary>
    /// Die Hand nach <paramref name="progress"/> (0 bis 1, so weit ist die Anwendung). Am Anfang und am Ende gleich, damit die Bewegung ohne Sprung
    /// von vorn anfängt, wenn man die Taste weiter hält; die Haltung selbst kommt mit der Einblendung (<see cref="Scaled"/>).
    /// </summary>
    public static HandPose Hand(UseStyle style, float progress, bool onOther = false)
    {
        if (style == UseStyle.Kit) return KitHand(progress, onOther);
        var l = Layout(style, progress, onOther);
        return UseView.Solve(UseView.Unproject(l.Sx, l.Sy, l.Depth), l.Arm, l.Wrist, l.Item);
    }

    /// <summary>Der Gegenstand in der Hand nach <paramref name="progress"/>: wohin er blickt und wie groß er ist (der Kameraraum, nicht die Hand).</summary>
    public static UseItem Item(UseStyle style, float progress, bool onOther = false) =>
        style == UseStyle.Kit ? KitSpot(progress, onOther).Item : Layout(style, progress, onOther).Item;

    /// <summary>
    /// Die Mitte des Gegenstands im Kameraraum nach <paramref name="progress"/>: bei allen Arten über der Faust der rechten Hand (<see cref="UseView.PlateCenter"/>), beim
    /// Verbandskasten (<see cref="UseStyle.Kit"/>) dort, wo ihn die linke Hand hält.
    /// </summary>
    public static (float X, float Y, float Z) ItemCenter(UseStyle style, float progress, bool onOther = false)
    {
        if (style == UseStyle.Kit)
        {
            var spot = KitSpot(progress, onOther);
            return UseView.Unproject(spot.Sx, spot.Sy, spot.Depth);
        }
        return UseView.PlateCenter(Hand(style, progress, onOther), Item(style, progress, onOther));
    }

    /// <summary>Ein Punkt der Form des Gegenstands (<paramref name="mesh"/> in Blöcken um die Mitte) im Kameraraum nach <paramref name="progress"/>.</summary>
    public static (float X, float Y, float Z) ItemPoint(UseStyle style, float progress, bool onOther, (float X, float Y, float Z) mesh) =>
        UseView.ItemPoint(ItemCenter(style, progress, onOther), Item(style, progress, onOther), mesh);

    /// <summary>Die Lage zu einem Anteil <paramref name="k"/> (0 = Ruhe, 1 = ganz): so kommt die Hand herein und geht wieder.</summary>
    public static HandPose Scaled(HandPose p, float k) => new(p.X * k, p.Y * k, p.Z * k, p.Pitch * k, p.Yaw * k, p.Roll * k, p.Wrist * k);

    /// <summary>Zwischen zwei Lagen blenden (0 = <paramref name="a"/>, 1 = <paramref name="b"/>), etwa vom eigenen Unterarm zum anderen Spieler.</summary>
    public static HandPose Mix(HandPose a, HandPose b, float k) => k <= 0 ? a : k >= 1 ? b : new(a.X + (b.X - a.X) * k, a.Y + (b.Y - a.Y) * k, a.Z + (b.Z - a.Z) * k,
        a.Pitch + (b.Pitch - a.Pitch) * k, a.Yaw + (b.Yaw - a.Yaw) * k, a.Roll + (b.Roll - a.Roll) * k, a.Wrist + (b.Wrist - a.Wrist) * k);

    public static UseItem Mix(UseItem a, UseItem b, float k) => k <= 0 ? a : k >= 1 ? b : new(a.Pitch + (b.Pitch - a.Pitch) * k, a.Yaw + (b.Yaw - a.Yaw) * k, a.Roll + (b.Roll - a.Roll) * k,
        a.Scale + (b.Scale - a.Scale) * k);

    /// <summary>Was im Bild stehen soll: Mitte der Platte in Bildpunkten und Tiefe, Armwinkel (gesamt), Handgelenk, Gegenstand.</summary>
    private readonly record struct Spot(float Sx, float Sy, float Depth, (float Pitch, float Yaw, float Roll) Arm, float Wrist, UseItem Item);

    private static float Smooth(float a, float b, float x)
    {
        float t = System.Math.Clamp((x - a) / (b - a), 0, 1);
        return t * t * (3 - 2 * t);
    }

    private static Spot Layout(UseStyle style, float progress, bool onOther)
    {
        float p = System.Math.Clamp(progress, 0, 1);
        float once = (float)System.Math.Sin(p * System.Math.PI);                       // 0 → 1 → 0
        float wind = (float)(System.Math.PI * 4 * p);                                  // zwei Runden
        float turn = (float)System.Math.Sin(wind), lap = (float)System.Math.Cos(wind);
        float stroke = (float)System.Math.Sin(p * System.Math.PI * 2);                 // ein Strich hin und zurück
        float dab = (float)System.Math.Abs(System.Math.Sin(p * System.Math.PI * 3));   // drei Tupfer
        float chew = (float)System.Math.Pow(System.Math.Sin(p * System.Math.PI * 4), 2);
        float press = Smooth(0.12f, 0.3f, p) * (1 - Smooth(0.72f, 0.9f, p));          // aufdrücken, halten, lösen
        var forward = (Pitch: 0.3f, Yaw: 0.12f, Roll: 0f);                              // Arm nach vorn zum anderen hin
        var across = (Pitch: 0.55f, Yaw: 0.9f, Roll: -0.1f);                            // Arm quer über den Körper nach links

        if (onOther && style is UseStyle.Wrap or UseStyle.Smear or UseStyle.Press)
            return style switch
            {
                // auf Brusthöhe zum anderen hin, dort kreisen, streichen oder andrücken
                UseStyle.Wrap => new(810 + 40 * turn, 560 + 22 * lap, 0.85f, forward, 0, new(-0.1f, -0.2f, 0.1f * turn, 0.9f)),
                UseStyle.Smear => new(810 + 45 * stroke, 560, 0.85f - 0.06f * dab, (0.42f, 0.12f, 0f), 0, new(0.7f, -0.2f, 0, 0.9f)), // der Arm etwas steiler: die Schale blickt schräg hinein, sein Ende bleibt unten außerhalb
                _ => new(815, 565, 0.85f - 0.12f * press, forward, 0, new(-0.1f, -0.2f, 0, 0.9f)),
            };

        return style switch
        {
            // Becher zur Bildmitte unten, hebt sich ein wenig und kippt sacht zum Mund
            // (der Becher blickt schräg von oben hinein: die Oberkante kippt zur Kamera, beim Trinken noch weiter; so bleibt der Spiegel zu sehen)
            // Maßstab 0,60: der Tonbecher ist 7,2 Pixel breit, so wirkt er in der Hand etwa so groß wie früher der quadratische von 9,4 Pixel (Breite im Bild 125 bis 140 Punkte, die Schüssel 154 bis 165)
            UseStyle.Sip => new(800 - 12 * once, 548 - 24 * once, 0.60f - 0.03f * once, (0.62f, 0.55f, 0), 0.10f + 0.2f * once, new(0.55f + 0.3f * once, -0.28f + 0.08f * once, 0.4f * once, 0.60f)),
            // Kräuter und Speisen vor den Mund, kleine Kaubewegung (die Form von Brot, Fleisch oder Käse ist ein Körper, kein flaches Bild: ein Stück tiefer und mit der Oberseite
            // zur Kamera gekippt, damit auch flach Liegendes erkennbar bleibt und nichts über das Fadenkreuz ragt; geprüft in ItemFormsFoodTests)
            UseStyle.Eat => new(790, 598 - 14 * chew, 0.56f - 0.015f * chew, (0.62f, 0.5f, 0), 0.15f, new(0.30f, -0.3f, 0.05f + 0.1f * chew, 0.80f)),
            // über dem Unterarm zwei Runden um ihn herum, dabei ein Stück zum Handgelenk hin
            UseStyle.Wrap => new(620 + 60 * (1 - (float)System.Math.Cos(p * System.Math.PI * 2)) / 2, 530 + 30 * turn, 0.60f + 0.05f * lap, across, 0, new(0, -0.25f + 0.1f * turn, 0.12f * lap, 0.8f)),
            // dicht über dem Unterarm tupfen und streichen
            // (die Schale liegt schräg von oben im Blick: Rand und Salbe sind zu sehen)
            UseStyle.Smear => new(600 + 45 * stroke, 520 + 45 * dab, 0.60f, across, 0, new(0.75f - 0.15f * dab, -0.25f, 0, 0.56f)),
            // erst über dem Unterarm, dann flach daraufdrücken und halten
            UseStyle.Press => new(600 + 20 * press, 520 + 65 * press, 0.60f - 0.02f * press, (0.5f, 0.9f, -0.1f), 0, new(-0.2f - 0.5f * press, -0.25f * (1 - press), 0, 0.75f)),
            _ => default,
        };
    }
}

/// <summary>Das ruhige Zeichen an der Lebensleiste, solange eine Heilung läuft: kein Text, nur ein sanft pulsierendes grünes Kreuz.</summary>
public static class HealingSign
{
    /// <summary>Ab so viel ausstehender Heilung (Lebenspunkte) gilt sie als laufend.</summary>
    public const float Above = 0.05f;

    /// <summary>Dauer eines Pulses in Sekunden.</summary>
    public const double Period = 2.4;

    public static bool Shown(PlayerStatsMsg? stats) => stats is { Regen: > Above };

    /// <summary>Wie hell das Zeichen zur Zeit <paramref name="seconds"/> ist, 0 bis 1 (ein weiches Auf und Ab).</summary>
    public static float Pulse(double seconds) => 0.5f - 0.5f * (float)System.Math.Cos(seconds * 2 * System.Math.PI / Period);
}
