using Selfcraft.Core.World;

namespace Selfcraft.Core.Content.Explore;

/// <summary>Die Beutekrüge, je nach Fundort mit anderem Inhalt.</summary>
public enum JarKind : byte { Supply, Craft, Ore, Treasure, Tech, Tool, Farm }

/// <summary>Zustand eines Versetzers: kaputt (0 bis 2 Reparaturschritte getan), instand ohne Ladung oder bereit.</summary>
public enum VersetzerState : byte { Broken, Plates, Coils, Idle, Ready }

/// <summary>
/// Kennungen des Pakets Explore (docs/BEREICHE.md). Als Konstanten, weil Blöcke beim Aufbau der Blockliste entstehen.
/// </summary>
public static class ExploreIds
{
    private const int FirstItem = Items.ItemIds.SecondRowFrom + (int)ContentId.Explore * ContentPacks.ItemsPerPack;
    private const int FirstBlock = BlockIds.ContentFrom + (int)ContentId.Explore * ContentPacks.BlocksPerPack;

    public const ushort GliderPlan = (ushort)(FirstItem + 0);
    public const ushort Glider = (ushort)(FirstItem + 1);
    public const ushort TreasureMap = (ushort)(FirstItem + 2);
    public const ushort ResonanceCore = (ushort)(FirstItem + 3);

    /// <summary>Krüge in der Reihenfolge von <see cref="JarKind"/>.</summary>
    public const ushort JarFrom = (ushort)(FirstBlock + 0);
    public const ushort JarEnd = (ushort)(JarFrom + 7);

    /// <summary>Versetzer in der Reihenfolge von <see cref="VersetzerState"/>.</summary>
    public const ushort VersetzerFrom = (ushort)(FirstBlock + 10);
    public const ushort VersetzerEnd = (ushort)(VersetzerFrom + 5);

    /// <summary>
    /// Der Körper des Versetzers: eine Platte, so hoch wie gezeichnet. Man geht ohne Sprung darauf und steht dann in seiner Zelle; als ganzer Block
    /// hielte er einen davor auf und trüge nie jemanden.
    /// </summary>
    public static readonly GateBox[] Plate = [new(0, 0, 0, 16, 4, 16)];

    /// <summary>Morsche Steinplatten über einer Grube: brechen unter den Füßen.</summary>
    public const ushort BrittleFloor = (ushort)(FirstBlock + 20);
    /// <summary>Rostige Spitzen am Grund einer Grube.</summary>
    public const ushort Spikes = (ushort)(FirstBlock + 21);

    /// <summary>Name der Markierung, die eine Schatzkarte setzt.</summary>
    public const string MarkName = "Verschüttete Anlage";

    public static ushort Jar(JarKind kind) => (ushort)(JarFrom + (int)kind);
    public static bool IsJar(ushort id) => id >= JarFrom && id < JarEnd;
    public static JarKind KindOf(ushort id) => (JarKind)(id - JarFrom);

    public static ushort Versetzer(VersetzerState state) => (ushort)(VersetzerFrom + (int)state);
    public static bool IsVersetzer(ushort id) => id >= VersetzerFrom && id < VersetzerEnd;
    public static VersetzerState StateOf(ushort id) => (VersetzerState)(id - VersetzerFrom);

    /// <summary>Hängt der Versetzer am Stromnetz (instandgesetzt)?</summary>
    public static bool IsPowered(ushort id) => IsVersetzer(id) && StateOf(id) >= VersetzerState.Idle;
}
