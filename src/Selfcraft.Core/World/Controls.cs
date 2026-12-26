using Selfcraft.Core.Items;
using Selfcraft.Core.Math;

namespace Selfcraft.Core.World;

public static partial class BlockIds
{
    /// <summary>Steuerkasten: je Bedingung zweimal (trifft nicht zu, trifft zu), darin aus und an, darin die vier Richtungen.</summary>
    public const ushort ControlBox = ControlsFrom;
    public const int ControlBoxStates = 96;

    /// <summary>Beregner: je Grund, aus dem er steht (<see cref="SprinklerWant"/>), aus und an.</summary>
    public const ushort Sprinkler = ControlsFrom + ControlBoxStates;
    public const int SprinklerStates = 8;
}

/// <summary>Worauf der Fühler im Steuerkasten achtet. Die Reihenfolge steckt in den Kennungen und in der gespeicherten Regel.</summary>
public enum ControlCondition : byte
{
    Light,
    Moisture,
    Temperature,
    Stock,
    Clock,
    Motion,
}

/// <summary>Was der Spieler im Fenster des Steuerkastens ändert (<see cref="Net.ControlEditMsg"/>).</summary>
public enum ControlField : byte
{
    Condition = 0, // Wert: Bedingung × 2, dazu 1 für die andere Seite (hell, feucht, wärmer, mehr)
    ThenOff = 1,   // Wert: 0 „dann an“, 1 „dann aus“
    Item = 2,      // Wert: Gegenstand, auf dessen Vorrat er achtet
    Number = 3,    // Wert: Schritt der (ersten) Zahl
    Until = 4,     // Wert: Schritt der zweiten Uhrzeit
}

/// <summary>Warum ein Beregner steht.</summary>
public enum SprinklerWant : byte
{
    Power,
    Water,
    MoreWater,
    Warmth,
}

/// <summary>
/// Die eine Regel eines Steuerkastens: „Wenn …, dann an, sonst aus.“ Sie liegt gepackt in den beiden Einstellungen seines Behälters;
/// zweimal 0 ist die Regel beim Setzen, der Dämmerungsschalter: „Wenn es dunkel ist, dann an.“
/// </summary>
/// <param name="More">Die andere Seite der Bedingung: hell statt dunkel, feucht statt trocken, wärmer, mehr.</param>
/// <param name="ThenOff">„dann aus, sonst an“.</param>
/// <param name="Item">Gegenstand beim Vorrat (0: noch keiner gewählt); bleibt gemerkt, solange eine andere Bedingung gilt.</param>
/// <param name="Number">°C, Stück oder der Anfang der Uhrzeit in halben Stunden.</param>
/// <param name="Until">Ende der Uhrzeit in halben Stunden.</param>
public readonly record struct ControlRule(ControlCondition Condition, bool More = false, bool ThenOff = false, ushort Item = 0, int Number = 0, int Until = 0)
{
    public const int MinTemperature = -40, MaxTemperature = 60, MaxStock = 99_999, HalfHours = 48;

    /// <summary>So groß darf ein Schritt in einer Nachricht höchstens sein.</summary>
    public const int MaxStep = 100;

    public int Setting => (int)Condition | (More ? 8 : 0) | (ThenOff ? 16 : 0) | Item << 16;
    public int Setting2 => Condition == ControlCondition.Clock ? Number | Until << 8 : Number;

    /// <summary>Aus dem Behälter; was nicht passt (verdorbener Spielstand), wird zur nächsten gültigen Regel.</summary>
    public static ControlRule Of(int setting, int setting2)
    {
        int condition = setting & 7;
        if (condition > (int)ControlCondition.Motion) return default;
        var r = new ControlRule((ControlCondition)condition, (setting & 8) != 0, (setting & 16) != 0, (ushort)(setting >>> 16), setting2);
        if (r.Item != 0 && !ItemRegistry.Exists(r.Item)) r = r with { Item = 0 };
        return r.Condition switch
        {
            ControlCondition.Temperature => r with { Number = System.Math.Clamp(r.Number, MinTemperature, MaxTemperature) },
            ControlCondition.Stock => r with { Number = System.Math.Clamp(r.Number, 0, MaxStock) },
            ControlCondition.Clock => r with { More = false, Number = (setting2 & 255) % HalfHours, Until = (setting2 >> 8 & 255) % HalfHours },
            ControlCondition.Motion => r with { More = false, Number = 0 },
            _ => r with { Number = 0 },
        };
    }

    /// <summary>
    /// Die Regel nach einer Änderung aus dem Fenster, oder null, wenn die Änderung keinen Sinn ergibt (unbekanntes Feld, Wert außerhalb,
    /// Gegenstand ohne Vorrat-Bedingung …). Eine neue Bedingung bringt ihre eigenen Zahlen mit; nur die andere Seite behält sie.
    /// </summary>
    public ControlRule? With(ControlField field, int value)
    {
        switch (field)
        {
            case ControlField.Condition:
            {
                if (value < 0 || value >> 1 > (int)ControlCondition.Motion) return null;
                var condition = (ControlCondition)(value >> 1);
                bool more = (value & 1) != 0;
                if (more && condition is ControlCondition.Clock or ControlCondition.Motion) return null;
                if (condition == Condition) return this with { More = more };
                return new ControlRule(condition, more, ThenOff, Item, condition switch
                {
                    ControlCondition.Temperature => more ? 25 : 10,
                    ControlCondition.Stock => ItemRegistry.MaxStack(Item), // ein Stapel davon
                    ControlCondition.Clock => 18 * 2,
                    _ => 0,
                }, condition == ControlCondition.Clock ? 6 * 2 : 0);
            }
            case ControlField.ThenOff:
                return value is 0 or 1 ? this with { ThenOff = value == 1 } : null;
            case ControlField.Item:
                return Condition == ControlCondition.Stock && value is > 0 and <= ushort.MaxValue && ItemRegistry.Exists((ushort)value)
                    ? this with { Item = (ushort)value, Number = Number == ItemRegistry.MaxStack(Item) ? ItemRegistry.MaxStack((ushort)value) : Number } : null; // wer die Zahl noch nicht geändert hat, bleibt bei einem Stapel
            case ControlField.Number or ControlField.Until:
            {
                if (value == 0 || System.Math.Abs((long)value) > MaxStep) return null;
                if (field == ControlField.Until) return Condition == ControlCondition.Clock ? this with { Until = Wrap(Until + value) } : null;
                return Condition switch
                {
                    ControlCondition.Temperature => this with { Number = System.Math.Clamp(Number + value, MinTemperature, MaxTemperature) },
                    ControlCondition.Stock => this with { Number = System.Math.Clamp(Number + value, 0, MaxStock) },
                    ControlCondition.Clock => this with { Number = Wrap(Number + value) },
                    _ => null,
                };
            }
            default:
                return null;
        }
        static int Wrap(int halves) => (halves % HalfHours + HalfHours) % HalfHours;
    }

    // ---------------- Als Satz ----------------

    /// <summary>Uhrzeit aus halben Stunden, etwa „18:30“.</summary>
    public static string Time(int halves) => $"{halves / 2}:{halves % 2 * 30:00}";

    /// <summary>Die Bedingung bis zur ersten Zahl („es kälter als“), ohne Zahl schon ganz („es dunkel ist“).</summary>
    public static string Head(ControlCondition condition, bool more) => condition switch
    {
        ControlCondition.Light => more ? "es hell ist" : "es dunkel ist",
        ControlCondition.Moisture => more ? "der Acker feucht ist" : "der Acker trocken ist",
        ControlCondition.Temperature => more ? "es wärmer als" : "es kälter als",
        ControlCondition.Stock => more ? "mehr als" : "weniger als",
        ControlCondition.Clock => "die Uhr zwischen",
        _ => "jemand in der Nähe ist",
    };

    /// <summary>Was hinter der letzten Zahl noch folgt.</summary>
    public static string Tail(ControlCondition condition) => condition switch
    {
        ControlCondition.Temperature => "ist",
        ControlCondition.Stock => "da sind",
        ControlCondition.Clock => "zeigt",
        _ => "",
    };

    /// <summary>Die ganze Regel als Satz, so wie sie im Fenster steht.</summary>
    public string Sentence()
    {
        string middle = Condition switch
        {
            ControlCondition.Temperature => $" {Number} °C ",
            ControlCondition.Stock => $" {Number} × {(Item == 0 ? "…" : ItemRegistry.Get(Item).Name)} ",
            ControlCondition.Clock => $" {Time(Number)} und {Time(Until)} ",
            _ => "",
        };
        return $"Wenn {Head(Condition, More)}{middle}{Tail(Condition)}, dann {(ThenOff ? "aus, sonst an" : "an, sonst aus")}.";
    }
}

/// <summary>Moderne, Gruppe „Steuerungen“: Steuerkasten mit Fühlern, Beregner. Kennungen ab <see cref="BlockIds.ControlsFrom"/>. Alle Zahlen vorläufig (Entwurf von Claude).</summary>
public static class Controls
{
    // ---------------- Steuerkasten ----------------

    /// <summary>So viel braucht der Steuerkasten selbst, Tag und Nacht.</summary>
    public const double BoxWatts = 1;

    /// <summary>
    /// Tageslicht (von 15), bis zu dem es für den Fühler dunkel ist, und ab dem es wieder hell ist. Dunkel heißt dasselbe wie für Monster
    /// (<see cref="Entities.Darkness.MaxLight"/>). Lampen zählen nicht, sonst ginge die Hoflampe an ihrem eigenen Licht wieder aus.
    /// </summary>
    public const double DarkUpTo = Entities.Darkness.MaxLight, BrightFrom = DarkUpTo + 2;

    /// <summary>So weit (Blöcke, auch schräg) fühlt der Kasten die Feuchte von Äckern, und so weit darunter und darüber.</summary>
    public const int SoilRadius = 6, SoilHeight = 3;

    /// <summary>Feuchte (0–1), unter der ein Acker trocken ist, und ab der er wieder feucht ist. Es zählt, wie feucht die meisten sind.</summary>
    public const double DryBelow = 0.4, MoistFrom = 0.7;

    /// <summary>Um so viele °C muss es über die Grenze zurück, bis der Kasten umschaltet.</summary>
    public const double TemperatureBand = 1;

    /// <summary>Vorrat: Um diesen Anteil der Grenze (mindestens ein Stück) muss er zurück, bis der Kasten umschaltet.</summary>
    public const double StockBand = 0.1;

    /// <summary>Bewegung: so weit (Blöcke) reicht der Fühler, und so lange (Sekunden) bleibt er wach, nachdem niemand mehr da ist.</summary>
    public const double MotionRange = 6, MotionSeconds = 4;

    /// <summary>
    /// Trifft die Bedingung zu, wenn der Fühler <paramref name="value"/> misst? Liegt der Wert zwischen den beiden Grenzen, bleibt es, wie es
    /// war (<paramref name="was"/>); deshalb flackert nichts. Uhrzeit in halben Stunden, Bewegung in Sekunden seit der letzten.
    /// </summary>
    public static bool Holds(ControlRule rule, double value, bool was)
    {
        // Unter „low“ gilt die kleine Seite, ab „high“ die große; dazwischen gilt weiter, was galt
        bool Band(double low, double high) => rule.More ? value >= high || was && value > low : value <= low || was && value < high;
        switch (rule.Condition)
        {
            case ControlCondition.Light:
                return Band(DarkUpTo, BrightFrom);
            case ControlCondition.Moisture:
                return Band(DryBelow, MoistFrom);
            case ControlCondition.Temperature:
                // genau auf der Zahl ist es weder kälter noch wärmer
                return rule.More ? value > rule.Number || was && value > rule.Number - TemperatureBand : value < rule.Number || was && value < rule.Number + TemperatureBand;
            case ControlCondition.Stock:
                double band = System.Math.Max(1, System.Math.Floor(rule.Number * StockBand));
                return rule.More ? value > rule.Number || was && value > rule.Number - band && value > 0 : value < rule.Number || was && value < rule.Number + band;
            case ControlCondition.Clock:
                // über Mitternacht hinweg; gleiche Zeiten heißen: rund um die Uhr
                return rule.Number < rule.Until ? value >= rule.Number && value < rule.Until : value >= rule.Number || value < rule.Until;
            default:
                return value <= MotionSeconds;
        }
    }

    public static bool IsBox(ushort id) => id >= BlockIds.ControlBox && id < BlockIds.ControlBox + BlockIds.ControlBoxStates;

    public static ushort Box(ControlCondition condition, bool met, bool on, int facing) =>
        (ushort)(BlockIds.ControlBox + ((int)condition * 2 + (met ? 1 : 0)) * 8 + (on ? 4 : 0) + (facing & 3));

    /// <summary>Welcher Fühler im Kasten steckt.</summary>
    public static ControlCondition ConditionOf(ushort box) => (ControlCondition)((box - BlockIds.ControlBox) / 16);

    /// <summary>Trifft seine Bedingung gerade zu (das Lämpchen)? Ohne Strom nie.</summary>
    public static bool IsMet(ushort box) => (box - BlockIds.ControlBox) / 8 % 2 == 1;

    public static string SensorName(ControlCondition c) => c switch
    {
        ControlCondition.Light => "Lichtfühler",
        ControlCondition.Moisture => "Feuchtefühler",
        ControlCondition.Temperature => "Thermometer",
        ControlCondition.Stock => "Zählwerk",
        ControlCondition.Clock => "Schaltuhr",
        _ => "Bewegungsmelder",
    };

    // ---------------- Beregner ----------------

    /// <summary>So viel braucht der laufende Beregner: Strom für den Kopf, Wasser in Litern je Minute.</summary>
    public const double SprinklerWatts = 40, SprinklerUse = 20;

    /// <summary>So weit (Blöcke, auch schräg) beregnet er, so tief darunter und so hoch darüber darf ein Beet liegen.</summary>
    public const int SprinklerRadius = 5, SprinklerBelow = 3, SprinklerAbove = 1;

    /// <summary>So lange (Sekunden) braucht er, bis ein ganz trockener Acker nass ist.</summary>
    public const double SprinklerSeconds = 60;

    /// <summary>Bis zu dieser Temperatur (°C) bleibt er aus, das Wasser fröre im Kopf.</summary>
    public const double SprinklerFrost = 0;

    /// <summary>
    /// Ein Feld, das ein Beregner in den letzten so vielen Spieltagen gegossen hat, gilt auch in der Zeit als versorgt, in der niemand in
    /// der Nähe war: Seine Feuchte fällt beim Nachholen nicht unter diesen Wert.
    /// </summary>
    public const double KeptDays = 3, KeptMoisture = 0.6;

    public static bool IsSprinkler(ushort id) => id >= BlockIds.Sprinkler && id < BlockIds.Sprinkler + BlockIds.SprinklerStates;

    public static bool IsRaining(ushort id) => IsSprinkler(id) && Modern.IsOn(id);

    public static ushort SprinklerState(bool on, SprinklerWant want) => (ushort)(BlockIds.Sprinkler + (on ? 1 : (int)want * 2));

    public static SprinklerWant WantOf(ushort sprinkler) => (SprinklerWant)((sprinkler - BlockIds.Sprinkler) / 2);

    /// <summary>Steht etwas Festes über Kopfhöhe zwischen dem Beregner und dieser Säule (sie selbst zählt nicht)?</summary>
    public static bool Shadowed(IBlockAccess world, BlockPos sprinkler, int dx, int dz)
    {
        int steps = System.Math.Max(System.Math.Abs(dx), System.Math.Abs(dz)) * 4, lastX = 0, lastZ = 0;
        for (int i = 1; i < steps; i++)
        {
            // von Mitte zu Mitte, viermal je Block
            int x = (int)System.Math.Floor(0.5 + dx * (double)i / steps), z = (int)System.Math.Floor(0.5 + dz * (double)i / steps);
            if (x == lastX && z == lastZ || x == 0 && z == 0 || x == dx && z == dz) continue;
            (lastX, lastZ) = (x, z);
            if (BlockRegistry.IsSolid(world.GetBlock(sprinkler.X + x, sprinkler.Y + 1, sprinkler.Z + z))) return true;
        }
        return false;
    }

    /// <summary>Der Block, auf den das Wasser in dieser Säule fällt: der oberste feste neben oder unter dem Kopf; null, wenn nichts da ist.</summary>
    public static BlockPos? LandsOn(IBlockAccess world, BlockPos sprinkler, int dx, int dz)
    {
        for (int dy = SprinklerAbove; dy >= -SprinklerBelow; dy--)
        {
            var p = sprinkler.Offset(dx, dy, dz);
            if (BlockRegistry.IsSolid(world.GetBlock(p.X, p.Y, p.Z))) return p;
        }
        return null;
    }

    /// <summary>Alle Äcker, die ein Beregner an dieser Stelle erreicht.</summary>
    public static List<BlockPos> Watered(IBlockAccess world, BlockPos sprinkler)
    {
        var fields = new List<BlockPos>();
        for (int dz = -SprinklerRadius; dz <= SprinklerRadius; dz++)
        for (int dx = -SprinklerRadius; dx <= SprinklerRadius; dx++)
            if (LandsOn(world, sprinkler, dx, dz) is { } p && Soil.IsFarmland(world.GetBlock(p.X, p.Y, p.Z)) && !Shadowed(world, sprinkler, dx, dz)) fields.Add(p);
        return fields;
    }

    /// <summary>Gießt gerade ein laufender Beregner diesen Acker?</summary>
    public static bool IsWatered(IBlockAccess world, BlockPos field)
    {
        for (int dy = -SprinklerAbove; dy <= SprinklerBelow; dy++)
        for (int dz = -SprinklerRadius; dz <= SprinklerRadius; dz++)
        for (int dx = -SprinklerRadius; dx <= SprinklerRadius; dx++)
        {
            var p = field.Offset(dx, dy, dz);
            if (IsRaining(world.GetBlock(p.X, p.Y, p.Z)) && LandsOn(world, p, -dx, -dz) == field && !Shadowed(world, p, -dx, -dz)) return true;
        }
        return false;
    }

    // ---------------- Blöcke ----------------

    public static readonly ModernKind[] Kinds =
    [
        new(BlockIds.ControlBox, "control_box", "Steuerkasten")
        {
            Faced = true, HasOn = true, Extra = BlockIds.ControlBoxStates, Part = ElectricPart.Relay, Container = ContainerKind.ControlBox, Hangs = true,
            Solid = false, Hardness = 0.8f, Tile = TileCase, Box = n => OnWall(n & 3, 2, 1, 5, 14, 15),
        },
        new(BlockIds.Sprinkler, "sprinkler", "Beregner")
        {
            HasOn = true, Extra = BlockIds.SprinklerStates, Part = ElectricPart.Device, Interactable = false,
            Render = RenderKind.Pipe, Solid = false, Hardness = 0.8f, Tile = TileCast, Box = _ => (3, 0, 3, 13, 16, 13),
        },
    ];

    /// <summary>Kasten an der Wand in Richtung <paramref name="facing"/>, quer zur Wand von x0 bis x1 (wie beim Stromschalter).</summary>
    private static (byte, byte, byte, byte, byte, byte) OnWall(int facing, byte x0, byte y0, byte depth, byte x1, byte y1) => PowerNet.FacingDir(facing) switch
    {
        0 => ((byte)(16 - depth), y0, x0, 16, y1, x1),
        1 => (0, y0, x0, depth, y1, x1),
        4 => (x0, y0, (byte)(16 - depth), x1, y1, 16),
        _ => (x0, y0, 0, x1, y1, depth),
    };

    // ---------------- Kacheln ----------------

    public const int TileCase = 0, TileRim = 1, TilePanel = 2, TileLampOff = 3, TileLampOn = 4, TileFlagOff = 5, TileFlagOn = 6, TilePhoto = 7, TileDrop = 8,
        TileScale = 9, TileMercury = 10, TileDigits = 11, TileClock = 12, TileDome = 13, TileGlass = 14,
        TileCast = 20, TileHead = 21, TileNozzle = 22, TileRime = 23;

    public static int Tile(int k) => Modern.Tile(ModernGroup.Controls, k);

    // ---------------- Texte ----------------

    /// <summary>Zustand beim Anschauen, leer, wenn es nichts zu sagen gibt.</summary>
    public static string Info(IBlockAccess world, BlockPos pos, ushort id)
    {
        if (IsBox(id)) return $"{(Modern.IsOn(id) ? "An" : "Aus")} · {SensorName(ConditionOf(id))}" + (PowerGrid.Links(world, pos, id).Any() ? "" : " · nicht angeschlossen");
        if (!IsSprinkler(id)) return "";
        if (Modern.IsOn(id)) return $"Läuft mit {SprinklerUse:0} l/min";
        return WantOf(id) switch
        {
            SprinklerWant.Water => "Kein Wasser",
            SprinklerWant.MoreWater => "Zu wenig Wasser",
            SprinklerWant.Warmth => "Frost: bleibt aus",
            _ => PowerGrid.Links(world, pos, id).Any() ? "Kein Strom" : "Nicht angeschlossen",
        };
    }
}
