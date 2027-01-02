namespace Selfcraft.Core.World;

/// <summary>
/// Teile an der Lagerleitung (wie Terminal, Import-Bus und Level-Emitter an einem Kabel in Minecraft-Modpacks): Lagerbrett, Lagerbuch,
/// Lagerkontor und Lagerhaus, dazu Lagerzugang und Lagermelder, werden nicht mehr als eigener Block gesetzt, sondern mit Rechtsklick auf
/// eine Seite einer Lagerleitung. Die Leitung läuft im selben Block weiter. Leitung, Teil und Seite stecken in der Blockkennung
/// (Bau-Muster): je Teil sechs Kennungen ab <see cref="First"/>, in der Reihenfolge der PowerNet-Richtungen (0 Osten, 1 Westen, 2 oben,
/// 3 unten, 4 Süden, 5 Norden). Der leuchtende Lagermelder ist ein eigenes Teil. Die alten Blöcke bleiben in alten Spielständen stehen und
/// arbeiten weiter.
/// </summary>
public static class StorageParts
{
    public const ushort First = 372;

    /// <summary>
    /// Die Teile in der Reihenfolge ihrer Kennungen, jeweils als der Block, dessen Regeln sie haben: vier Lagerbretter (372–395),
    /// Lagerzugang (396–401), Lagermelder (402–407) und leuchtender Lagermelder (408–413).
    /// </summary>
    public static readonly ushort[] Parts =
    [
        BlockIds.Terminal1, BlockIds.Terminal2, BlockIds.Terminal3, BlockIds.Terminal4, BlockIds.StoragePort, BlockIds.StorageAlarm,
        BlockIds.StorageAlarmOn,
    ];

    public static readonly ushort Last = (ushort)(First + Parts.Length * 6 - 1);

    /// <summary>Die Gegenstände der vier Stufen des Lagerbretts.</summary>
    public static readonly ushort[] Terminals = [BlockIds.Terminal1, BlockIds.Terminal2, BlockIds.Terminal3, BlockIds.Terminal4];

    /// <summary>Auch die Anschlüsse für Flüssigkeiten (<see cref="Content.PipeIds.IsTap"/>): Sie haben eigene Kennungen und ihre eigenen Regeln, der Gegenstand ist die erste davon.</summary>
    public static bool Is(ushort id) => id >= First && id <= Last || Content.PipeIds.IsTap(id);

    /// <summary>Der Block, dessen Regeln das Teil hat (Lagerbrett … leuchtender Lagermelder).</summary>
    public static ushort Attached(ushort id) => Content.PipeIds.IsTap(id) ? Content.PipeIds.ItemOf(id) : Parts[(id - First) / 6];

    /// <summary>Bei einem Teil an der Leitung der Block, dessen Regeln es hat, sonst der Block selbst.</summary>
    public static ushort Base(ushort id) => Is(id) ? Attached(id) : id;

    /// <summary>Stufe 1–4 einer Lagerbrett-Platte (0 für andere Teile und Blöcke).</summary>
    public static int Tier(ushort id) => Is(id) ? TierOfItem(Attached(id)) : 0;

    /// <summary>Seite des Teils als PowerNet-Richtung.</summary>
    public static int Face(ushort id) => Content.PipeIds.IsTap(id) ? (id - Content.PipeIds.Taps) % 6 : (id - First) % 6;

    /// <summary>Leitung mit dem Teil <paramref name="part"/> (einer der <see cref="Parts"/>) an der Seite <paramref name="face"/>.</summary>
    public static ushort MakeFor(ushort part, int face) => Content.PipeIds.IsTap(part) ? (ushort)(Content.PipeIds.ItemOf(part) + face) : (ushort)(First + System.Array.IndexOf(Parts, part) * 6 + face);

    /// <summary>Leitung mit Lagerbrett der Stufe <paramref name="tier"/> an der Seite <paramref name="face"/>.</summary>
    public static ushort Make(int tier, int face) => MakeFor(Terminals[tier - 1], face);

    /// <summary>Dasselbe Teil an derselben Seite, aber mit den Regeln von <paramref name="part"/> (Lagermelder an und aus).</summary>
    public static ushort With(ushort id, ushort part) => MakeFor(part, Face(id));

    /// <summary>Der Gegenstand, der beim Abnehmen herausfällt (der leuchtende Lagermelder gibt den Lagermelder).</summary>
    public static ushort ItemOf(ushort id) => Attached(id) == BlockIds.StorageAlarmOn ? BlockIds.StorageAlarm : Attached(id);

    /// <summary>Lässt sich der Gegenstand an eine Leitung stecken?</summary>
    public static bool Attachable(ushort item) => Content.PipeIds.IsTap(item) && item == Content.PipeIds.ItemOf(item) || item != BlockIds.StorageAlarmOn && System.Array.IndexOf(Parts, item) >= 0;

    /// <summary>Stufe eines Lagerbrett-Gegenstands (1–4), 0 für andere.</summary>
    public static int TierOfItem(ushort item) => System.Array.IndexOf(Terminals, item) + 1;

    /// <summary>PowerNet-Richtung zu einer Flächennormale (aus dem Blickstrahl), −1 bei keiner.</summary>
    public static int FaceOf(int nx, int ny, int nz) => (nx, ny, nz) switch
    {
        (1, 0, 0) => 0, (-1, 0, 0) => 1, (0, 1, 0) => 2, (0, -1, 0) => 3, (0, 0, 1) => 4, (0, 0, -1) => 5, _ => -1,
    };

    internal static IEnumerable<BlockDef> Defs(BlockDef pipe, IReadOnlyList<BlockDef> defs)
    {
        foreach (ushort part in Parts)
        {
            var def = defs[part];
            for (int face = 0; face < 6; face++)
                yield return pipe with
                {
                    Id = MakeFor(part, face), Key = $"{pipe.Key}_{def.Key}_{face}", Name = $"Lagerleitung mit {def.Name}", Interactable = true,
                    LightEmission = def.LightEmission,
                };
        }
    }
}
