using Selfcraft.Core.Items;
using Selfcraft.Core.Math;

namespace Selfcraft.Core.World;

/// <summary>
/// Umbau „Alles bewegt sich“, Teil 3: Maschinen mit Ausrichtung. Sägewerk, Drahtzieherei, Hochofen und Dampfmaschine nehmen Kraft
/// nur noch an ihrer Rückseite an (der Seite, die beim Setzen vom Spieler weg zeigt). Die alte Kennung ist die Richtung Norden
/// (zugleich der Gegenstand), die drei anderen Richtungen bekommen neue Kennungen am Ende (336–353). Teil 4: das Hammerwerk
/// ebenso (355–357, nach dem Verteilergetriebe 354); es nimmt Kraft aber quer über seine Nockenwelle an, nicht an der Rückseite.
/// Teil 5: der Blasebalg (358–360), damit seine Düse zum Ofen zeigt; er hat keinen Kraftanschluss.
/// </summary>
public static class MachineFacings
{
    public const ushort First = 336;

    /// <summary>Maschinen mit Ausrichtung, in der Reihenfolge ihrer neuen Kennungen (je drei: Osten, Süden, Westen).</summary>
    public static readonly ushort[] Bases =
    [
        BlockIds.Sawmill, BlockIds.WireDrawer, BlockIds.BlastFurnace, BlockIds.BlastFurnaceLit, BlockIds.SteamEngine, BlockIds.SteamEngineLit,
    ];

    public static readonly ushort Last = (ushort)(First + Bases.Length * 3 - 1);

    /// <summary>Teil 4: Hammerwerk nach Osten, Süden, Westen.</summary>
    public const ushort HammerFirst = 355;

    /// <summary>Gruppen neuer Kennungen: erste Kennung und Grundkennungen.</summary>
    /// <summary>Teil 5: Blasebalg nach Osten, Süden, Westen (die Düse zeigt in diese Richtung).</summary>
    public const ushort BellowsFirst = 358;

    /// <summary>Schritt 6, Teil 4: Pumpe nach Osten, Süden, Westen (der Auslauf zeigt in diese Richtung).</summary>
    public const ushort PumpFirst = 369;

    /// <summary>
    /// Truhen und Futtertrog drehen sich beim Setzen zum Spieler (14900–14911). Ihre Richtung ist die, in die die Rückseite zeigt:
    /// 0 ist der alte Block (Vorderseite nach Süden), so bleiben alte Welten, wie sie sind.
    /// </summary>
    public const ushort StorageFirst = 14900;

    private static readonly ushort[] StorageBoxes = [BlockIds.Chest, BlockIds.InputChest, BlockIds.OutputChest, BlockIds.Trough];

    private static readonly (ushort First, ushort[] Bases)[] Groups =
        [(First, Bases), (HammerFirst, [BlockIds.TripHammer]), (BellowsFirst, [BlockIds.Bellows]), (PumpFirst, [BlockIds.Pump]), (StorageFirst, StorageBoxes)];

    /// <summary>Truhe, Annahme- oder Ausgabetruhe oder Trog, in jeder Richtung.</summary>
    public static bool IsStorageBox(ushort id) => System.Array.IndexOf(StorageBoxes, Base(id)) >= 0;

    /// <summary>Der Block, den ein Spieler mit diesem Blick setzt: eine Truhe oder ein Trog gedreht, alles andere unverändert.</summary>
    public static ushort Placed(ushort id, int look) => IsStorageBox(id) ? Make(Base(id), look) : id;

    private static (ushort First, ushort[] Bases)? GroupOf(ushort id)
    {
        foreach (var g in Groups)
            if (id >= g.First && id < g.First + g.Bases.Length * 3) return g;
        return null;
    }

    public static bool IsExtra(ushort id) => GroupOf(id) is not null;

    public static bool IsBase(ushort id) => Groups.Any(g => System.Array.IndexOf(g.Bases, id) >= 0);

    public static bool Is(ushort id) => IsExtra(id) || IsBase(id);

    public static ushort Base(ushort id) => GroupOf(id) is { } g ? g.Bases[(id - g.First) / 3] : id;

    public static int Facing(ushort id) => GroupOf(id) is { } g ? (id - g.First) % 3 + 1 : 0;

    public static ushort Make(ushort baseId, int facing)
    {
        facing &= 3;
        foreach (var g in Groups)
        {
            int k = System.Array.IndexOf(g.Bases, baseId);
            if (k >= 0) return facing == 0 ? baseId : (ushort)(g.First + k * 3 + facing - 1);
        }
        return baseId;
    }

    /// <summary>Die neuen Kennungen einer Gruppe als Abbild der Grundkennung (gleiche Werte, eigener Schlüssel).</summary>
    internal static IEnumerable<BlockDef> Defs(IReadOnlyList<BlockDef> defs, int group)
    {
        var (first, bases) = Groups[group];
        for (int k = 0; k < bases.Length; k++)
        for (int f = 1; f <= 3; f++)
        {
            var b = defs[bases[k]];
            // quer gedreht liegt auch der Kasten quer (Futtertrog)
            var box = first == StorageFirst && f % 2 == 1 ? (b.Box.Z0, b.Box.Y0, b.Box.X0, b.Box.Z1, b.Box.Y1, b.Box.X1) : b.Box;
            yield return b with { Id = (ushort)(first + k * 3 + f - 1), Key = $"{b.Key}_{f}", Box = box };
        }
    }
}

/// <summary>
/// Alles bewegt sich, Teil 4: Bewegung des Hammerwerks (Vintage Story: Schwanzhammer). Die Nockenwelle trägt <see cref="Cams"/> Nocken;
/// jede hebt den langen Stiel an, bis sie abgleitet, dann fällt der Kopf auf das Stück. Wie oft das geschieht, hängt nur davon ab, wie
/// schnell die Welle dreht; Server und Spiel rechnen beide hiermit.
/// </summary>
public static class HelveMotion
{
    /// <summary>Nocken auf der Welle: so viele Schläge je Umdrehung.</summary>
    public const int Cams = 4;

    /// <summary>Höchster Ausschlag des Stiels (Grad).</summary>
    public const float MaxTilt = 12f;

    /// <summary>Anteil einer Nocken-Periode, in dem der Stiel gehoben wird; danach fällt er.</summary>
    public const float RiseShare = 0.7f, FallShare = 0.08f;

    /// <summary>Schläge je Sekunde bei dieser Wellendrehzahl (Bogenmaß je Sekunde).</summary>
    public static double StrikesPerSecond(double speed) => System.Math.Max(0, speed) * Cams / (2 * System.Math.PI);

    /// <summary>Wie weit der Stiel bei diesem Wellenwinkel gehoben ist (0 liegt auf, 1 ganz oben).</summary>
    public static float Lift(float shaftAngle)
    {
        float p = shaftAngle * Cams / (2 * System.MathF.PI);
        p -= System.MathF.Floor(p);
        if (p < RiseShare) return p / RiseShare;
        if (p < RiseShare + FallShare)
        {
            float t = (p - RiseShare) / FallShare;
            return 1 - t * t; // fällt beschleunigt
        }
        return 0;
    }

    /// <summary>Ausschlag des Stiels in Grad.</summary>
    public static float Tilt(float shaftAngle) => Lift(shaftAngle) * MaxTilt;

    /// <summary>
    /// Der wievielte Aufschlag dieser Wellenwinkel hinter sich hat (0 bis 7, nach zwei Umdrehungen von vorn): die Zahl springt genau
    /// dann, wenn der Kopf aufschlägt.
    /// </summary>
    public static int Beat(float shaftAngle)
    {
        int n = (int)System.MathF.Floor(shaftAngle * Cams / (2 * System.MathF.PI) - (RiseShare + FallShare));
        return (n % (2 * Cams) + 2 * Cams) % (2 * Cams);
    }
}

public static partial class PowerNet
{
    /// <summary>PowerNet-Richtung zu einer Blickrichtung (0 Norden −Z, 1 Osten +X, 2 Süden +Z, 3 Westen −X).</summary>
    public static int FacingDir(int facing) => (facing & 3) switch { 0 => 5, 1 => 0, 2 => 4, _ => 1 };

    /// <summary>Nimmt die Maschine Kraft nur an der Rückseite an (Sägewerk, Drahtzieherei, Hochofen, Dampfmaschine)?</summary>
    public static bool BackDriven(ushort id) => MachineFacings.Is(id) && System.Array.IndexOf(MachineFacings.Bases, MachineFacings.Base(id)) >= 0;

    /// <summary>Teil 4: ist das ein Hammerwerk (in einer seiner vier Richtungen)?</summary>
    public static bool IsHammer(ushort id) => Facings.Base(id) == BlockIds.TripHammer;

    /// <summary>
    /// Teil 4: Richtung der Nockenwelle eines Hammerwerks, als Plusseite (0 = entlang X, 4 = entlang Z): quer zum Stiel, der zum Amboss
    /// zeigt.
    /// </summary>
    public static int HammerShaftDir(ushort id) => AxisOf(FacingDir(Facings.Of(id))) == 0 ? 4 : 0;

    /// <summary>
    /// Anschlüsse eigener Maschinen (Teil 3): Rückseite bei <see cref="BackDriven"/>; Pumpe und Greifer von oben; die Bandrolle an
    /// den beiden Seiten quer zur Bahn (dort sitzt ihre Welle; das Band selbst nimmt keine Kraft an). Null für
    /// andere Blöcke.
    /// </summary>
    private static int? MachinePorts(ushort id)
    {
        if (BackDriven(id)) return 1 << FacingDir(MachineFacings.Facing(id));
        if (Electrics.HasShaft(id)) return 1 << FacingDir(Facings.Of(id)); // Dynamo, Dampfgenerator, Elektromotor: Welle an der Rückseite
        ushort b = Facings.Base(id);
        if (b is BlockIds.Pump or BlockIds.Grabber) return 1 << 2;
        if (b is BlockIds.BeltRoller or Content.EpochIds.RubberRoller) return Belt.ShaftPorts(id); // die Welle quer zur Bahn; das Band hat keinen Anschluss
        if (b == BlockIds.TripHammer) return 3 << HammerShaftDir(id); // Teil 4: die Nockenwelle läuft quer durch, an beiden Enden
        if (Stoves.Of(id) is { NeedsShaft: true }) // Herd mit Bratenwender: Rückseite und Seiten, nicht die Feuerluke vorn
        {
            int f = Facings.Of(id);
            return 1 << FacingDir(f) | 1 << FacingDir((f + 1) & 3) | 1 << FacingDir((f + 3) & 3);
        }
        if (Draft.HasWorksShaft(id)) return Draft.WorksPorts(id); // Schöpfrad und Pochwerk: die Welle geht durch
        if (Rolling.HasShaft(id)) return Rolling.Ports(id); // Walzwerk: ebenso
        if (MachineTools.HasShaft(id)) return MachineTools.Ports(id); // Drehbank und Hülsenpresse
        if (Hives.IsExtractor(id)) return 1 << 2; // Honigschleuder: die Welle kommt von oben und dreht den Korb
        if (Content.StudioIds.HasShaft(id)) return Content.StudioIds.Ports(id); // Paket Writing: Schnellpresse
        if (Content.Wool.WoolIds.HasShaft(id)) return Content.Wool.WoolIds.Ports(id); // Paket Wool: die Welle geht unten quer durch
        if (Content.KilnIds.HasShaft(id)) return Content.KilnIds.Ports(id); // Paket Kiln: Töpferscheibe mit Riemen
        if (Content.PipeIds.HasShaft(id)) return Content.PipeIds.Ports(id); // Paket Pipeline: Gebläse
        if (Content.GameIds.HasShaft(id)) return Content.GameIds.Ports(id); // Paket Games: Kegelaufsteller, Welle rechts
        if (Meadow.IsElevatorWinch(id)) return 1 << FacingDir(Meadow.ElevatorFacing(id)); // Aufzugswinde: nur dort, wohin sie zeigt
        if (Content.PreserveIds.IsSeamer(id)) return 1 << FacingDir(Facings.Of(id)); // Paket Preserves: Falzmaschine, Welle hinten
        if (Metalwork.IsLargeBellows(id)) return 3 << Metalwork.ShaftDir(id); // großer Blasebalg: die Welle geht quer durch
        if (FieldMachines.HasShaft(id)) return 3 << FieldMachines.ShaftDir(id); // Dreschmaschine und Feldwinde ebenso
        if (Content.SpanIds.HasShaft(id)) return 1 << FacingDir(Content.SpanIds.ShaftFacing(id)); // Paket Spans: Brückenwinde, Seilbahnantrieb
        if (IsPress(id)) return 1 << 2; // Obstpresse: die Welle kommt von oben auf die Spindel
        if (Meadow.IsChurn(id)) return 1 << 0 | 1 << 1 | 1 << 4 | 1 << 5; // Butterfass: von jeder Seite an die Kurbelscheibe
        return null;
    }

    /// <summary>
    /// Richtung einer Maschine mit Rückseiten-Anschluss beim Setzen: zeigt sie vom Spieler weg und sitzt dort schon ein Teil mit
    /// passendem Anschluss, bleibt es dabei; sonst dreht sie sich zum ersten Nachbarn, der Kraft geben kann; ohne solchen vom Spieler weg.
    /// </summary>
    public static ushort MachineFor(IBlockAccess w, BlockPos pos, ushort baseId, int lookFacing)
    {
        for (int i = 0; i < 4; i++)
        {
            int f = (lookFacing + i) & 3;
            int d = FacingDir(f);
            var n = Step(pos, d);
            ushort nb = w.GetBlock(n.X, n.Y, n.Z);
            if (nb != BlockIds.Air && !BackDriven(nb) && HasPort(nb, Opposite(d))) return MachineFacings.Make(baseId, f);
        }
        return MachineFacings.Make(baseId, lookFacing);
    }

    /// <summary>
    /// Teil 4: Richtung eines Hammerwerks beim Setzen: der Hammerkopf zeigt auf einen Amboss daneben (zuerst in Blickrichtung, dann im
    /// Uhrzeigersinn); ohne Amboss vom Spieler weg.
    /// </summary>
    public static ushort HammerFor(IBlockAccess w, BlockPos pos, int lookFacing)
    {
        for (int i = 0; i < 4; i++)
        {
            int f = (lookFacing + i) & 3;
            var n = Step(pos, FacingDir(f));
            if (Anvils.Is(w.GetBlock(n.X, n.Y, n.Z))) return MachineFacings.Make(BlockIds.TripHammer, f);
        }
        return MachineFacings.Make(BlockIds.TripHammer, lookFacing);
    }

    /// <summary>
    /// Teil 5: Richtung eines Blasebalgs beim Setzen: die Düse zum ersten Nachbarn mit Feuer (Esse, Ofen, Feuerstelle), sonst vom
    /// Spieler weg.
    /// </summary>
    public static ushort BellowsFor(IBlockAccess w, BlockPos pos, int lookFacing, ushort bellows = BlockIds.Bellows)
    {
        for (int i = 0; i < 4; i++)
        {
            int f = (lookFacing + i) & 3;
            var n = Step(pos, FacingDir(f));
            if (ContainerRules.HasFire(ContainerRules.KindOf(w.GetBlock(n.X, n.Y, n.Z)))) return Facings.Make(bellows, f);
        }
        return Facings.Make(bellows, lookFacing);
    }

    /// <summary>Teil 4: der Amboss, auf den ein Hammerwerk schlägt (der Block, auf den sein Kopf zeigt).</summary>
    public static BlockPos HammerAnvil(BlockPos hammer, ushort id) => Step(hammer, FacingDir(Facings.Of(id)));

    // ---------------- Drehrichtung ----------------

    /// <summary>
    /// Wie ein Block an seinem Anschluss <paramref name="dir"/> dreht, bezogen auf seine Bezugsdrehung (±1). Gezählt wird die Drehung
    /// um den Pfeil, der aus dem Block hinaus zur Seite zeigt. Bei allem, was eine durchgehende Welle hat (Achse, Bremse, Rad,
    /// Maschine), dreht das andere Ende gegenläufig gezählt (gleiche Welle, Pfeil umgedreht); beim Winkelgetriebe dreht das zweite Rad
    /// ebenso; beim großen Zahnrad greift der Rand gegenläufig zur oberen Welle. Im Verteilergetriebe sitzt das Tellerrad über den vier
    /// Seitenrädern; jedes Seitenrad dreht deshalb um seinen Pfeil gegenläufig zur oberen Welle (wie beim Winkelgetriebe).
    /// </summary>
    public static int PortSign(ushort id, int dir)
    {
        if (IsGear(id)) return dir == GearDirs(id).A ? 1 : -1;
        if (id is BlockIds.LargeGear or BlockIds.Distributor) return dir == 2 ? 1 : -1;
        return (dir & 1) == 0 ? 1 : -1; // Bezug: die Seite in Pluswinkel jeder Achse
    }

    /// <summary>
    /// Drehrichtung jedes Teils eines Netzes (±1 bezogen auf <see cref="PortSign"/>): von einer Quelle aus weitergegeben. Zwei verbundene
    /// Teile teilen sich die Welle; um die Pfeile ihrer Anschlüsse gezählt drehen sie also entgegengesetzt.
    /// </summary>
    public static Dictionary<BlockPos, int> Turning(IBlockAccess w, IReadOnlyList<BlockPos> net)
    {
        var result = new Dictionary<BlockPos, int>();
        if (net.Count == 0) return result;
        var inNet = new HashSet<BlockPos>(net);
        var start = net.FirstOrDefault(p => Mechanics.IsSource(w.GetBlock(p.X, p.Y, p.Z)));
        if (!inNet.Contains(start)) start = net[0];
        var queue = new Queue<BlockPos>();
        result[start] = 1;
        queue.Enqueue(start);
        while (queue.Count > 0)
        {
            var p = queue.Dequeue();
            ushort id = w.GetBlock(p.X, p.Y, p.Z);
            for (int d = 0; d < 6; d++)
            {
                if (!HasPort(id, d) && !IsSpur(id)) continue;
                var q = Step(p, d);
                if (result.ContainsKey(q) || !inNet.Contains(q)) continue;
                ushort qid = w.GetBlock(q.X, q.Y, q.Z);
                if (Meshes(id, d, qid)) // Zahn in Zahn drehen Stirnräder gegeneinander
                {
                    result[q] = -result[p];
                    queue.Enqueue(q);
                    continue;
                }
                if (!Links(id, d, qid)) continue;
                int here = result[p] * PortSign(id, d);
                result[q] = -here * PortSign(qid, Opposite(d));
                queue.Enqueue(q);
            }
        }
        foreach (var p in net) result.TryAdd(p, 1);
        return result;
    }
}
