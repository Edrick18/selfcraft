using Selfcraft.Core.Content.Wool;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;
using DipStop = Selfcraft.Core.Content.DyeKettle.DipStop;
using TrayStage = Selfcraft.Core.Content.Silkworms.Stage;
using MouldStage = Selfcraft.Core.Content.SoapWorks.Stage;

namespace Selfcraft.Core.Content;

/// <summary>Was man dem Kessel ansieht. <paramref name="Percent"/>: wie weit der laufende Gang (Sud, Farbstufe, Wäsche, Seife) ist.</summary>
public readonly record struct KettleView(KettleState State, ItemStack Goods, ItemStack Matter, int Temperature, int Percent, bool Fire, DipStop Stop);

public readonly record struct VatView(WoadVat.State State, ItemStack Goods, bool Ready, int Percent)
{
    /// <summary>Angesetzt, aber der Farbstoff ist verbraucht.</summary>
    public bool Spent => Ready && State.Left <= 0;
}

public readonly record struct TrayView(TrayStage Stage, int Clutches, int Leaves, int Cocoons, int Percent, bool Cold, bool Hungry);

/// <summary>Warum die Haspel steht. Nur hinten anfügen.</summary>
public enum ReelStop : byte { None, NoKettle, NoWater, NoCocoons, Cold, Full }

public readonly record struct ReelView(ItemStack Silk, int Percent, ReelStop Stop);

public readonly record struct MouldView(MouldStage Stage, int Scent, int Bars, int Percent);

/// <summary>
/// Zwischen Server und Spiel: Der Server schickt je Gerät seine Felder und dahinter Merkstücke, die in <see cref="ItemStack.Extra"/> den Stand tragen; hier wird beides gepackt,
/// gelesen und in Worte gefasst. Dazu, was ein Klick mit dem Gehaltenen tut.
/// </summary>
public static class DyeWorks
{
    /// <summary>Ein Merkstück: nie im Inventar, nur in der Anzeige.</summary>
    public static ItemStack Mark(int state) => new(DyeingIds.Kettle, 1, 0, state);

    private static ItemStack At(ItemStack[]? shown, int i) => shown is not null && i < shown.Length ? shown[i] : ItemStack.Empty;

    // ---------------- Packen und lesen ----------------

    public static ItemStack[] Show(KettleView v) =>
        [v.Goods, v.Matter, Mark(v.State.Pack()), Mark(System.Math.Clamp(v.Temperature, 0, 100) / 5 | v.Percent / 5 << 5 | (v.Fire ? 1 << 10 : 0) | (int)v.Stop << 11)];

    public static KettleView Kettle(ItemStack[]? shown)
    {
        int run = At(shown, 3).Extra;
        return new(KettleState.Unpack(At(shown, 2).Extra), At(shown, 0), At(shown, 1), (run & 31) * 5, (run >> 5 & 31) * 5, (run >> 10 & 1) != 0, (DipStop)(run >> 11 & 7));
    }

    public static ItemStack[] Show(VatView v) => [v.Goods, Mark(v.State.Pack()), Mark(v.Percent / 4 | (v.Ready ? 128 : 0))];

    public static VatView Vat(ItemStack[]? shown) => new(WoadVat.State.Unpack(At(shown, 1).Extra), At(shown, 0), (At(shown, 2).Extra & 128) != 0, (At(shown, 2).Extra & 127) * 4);

    public static ItemStack[] Show(TrayView v) =>
        [Mark((int)v.Stage | v.Clutches << 4 | v.Leaves << 8 | v.Cocoons << 16 | (v.Cold ? 1 << 24 : 0) | (v.Hungry ? 1 << 25 : 0)), Mark(v.Percent / 5)];

    public static TrayView Tray(ItemStack[]? shown) => At(shown, 0).Extra is var s
        ? new((TrayStage)(s & 15), s >> 4 & 15, s >> 8 & 255, s >> 16 & 255, At(shown, 1).Extra * 5, (s >> 24 & 1) != 0, (s >> 25 & 1) != 0) : default;

    public static ItemStack[] Show(ReelView v) => [v.Silk, Mark(v.Percent / 5 | (int)v.Stop << 8)];

    /// <summary>Ohne Anzeige steht nichts bereit: kein Kessel.</summary>
    public static ReelView Reel(ItemStack[]? shown) => shown is not { Length: 2 } ? new(ItemStack.Empty, 0, ReelStop.NoKettle) : new(shown[0], (shown[1].Extra & 255) * 5, (ReelStop)(shown[1].Extra >> 8));

    public static ItemStack[] Show(MouldView v) => [Mark((int)v.Stage | v.Scent << 4 | v.Bars << 8 | v.Percent / 5 << 16)];

    public static MouldView Mould(ItemStack[]? shown) => At(shown, 0).Extra is var s ? new((MouldStage)(s & 15), s >> 4 & 15, s >> 8 & 255, (s >> 16) * 5) : default;

    // ---------------- Was ein Klick tut ----------------

    /// <summary>Die eine Arbeit, bei der man die Taste hält.</summary>
    public const string Crank = "haspeln (halten)";

    /// <summary>Was Rechtsklick mit dem Gehaltenen an diesem Gerät tut; null: nichts von hier, dann gilt das Übliche (setzen, essen).</summary>
    public static string? Job(ushort block, ItemStack held, bool sneak, ItemStack[]? shown)
    {
        ushort h = held.IsEmpty ? (ushort)0 : held.Id;
        if (DyeingIds.IsKettle(block)) return KettleJob(Kettle(shown), held, h, sneak);
        if (block == DyeingIds.Vat) return VatJob(Vat(shown), h, sneak);
        if (DyeingIds.IsLine(block)) return h == 0 ? shown is { Length: > 0 } ? "abnehmen" : null : DyeGoods.Takes(h) ? "aufhängen" : null;
        if (DyeingIds.IsTray(block))
        {
            var t = Tray(shown);
            return h == DyeingIds.SilkEggs ? "Eier auslegen" : h == DyeingIds.MulberryLeaves ? "Laub streuen"
                : h != 0 ? null : t.Stage == TrayStage.Cocoons ? "Kokons abnehmen" : sneak && t.Leaves > 0 ? "Laub abnehmen" : t.Stage == TrayStage.Eggs ? "Eier abnehmen" : null;
        }
        if (DyeingIds.IsReel(block)) return h == 0 && Reel(shown) is var r ? r.Stop == ReelStop.None && !(sneak && !r.Silk.IsEmpty) ? Crank : r.Silk.IsEmpty ? null : "Rohseide abnehmen" : null;
        if (!DyeingIds.IsMould(block)) return null;
        var m = Mould(shown);
        return h == DyeingIds.BucketSoap ? "eingießen" : ItemRegistry.Tool(held)?.Kind == ToolKind.Knife ? m.Stage == MouldStage.Firm ? "schneiden" : null : h == 0 && m.Bars > 0 ? "herausnehmen" : null;
    }

    private static string? KettleJob(KettleView v, ItemStack held, ushort h, bool sneak)
    {
        if (h == 0) return sneak && v.Goods.IsEmpty && v.State.Brew != KettleBrew.Empty ? "ausleeren" : !v.Goods.IsEmpty || !v.Matter.IsEmpty ? "herausnehmen" : null;
        if (h == ItemIds.Bucket) return v.State.Liters > 0 ? "ausschöpfen" : null;
        if (Barrels.LiquidIn(h) is ItemIds.WaterLiquid or DyeingIds.Lye) return "eingießen";
        if (DyeKettle.IsAlum(h)) return "Alaun hineingeben";
        if (DyeingIds.IsSoap(h)) return "Seifenlauge ansetzen";
        if (SoapWorks.ScentFrom(h) > 0 && v.State.Brew is KettleBrew.Lye or KettleBrew.Soap) return "Duft hineingeben";
        if (DyeKettle.Of(h) is not null || DyeKettle.IsFat(h) || h == DyeingIds.Cocoon) return "hineingeben";
        return DyeGoods.Takes(h) ? "einlegen" : null;
    }

    private static string? VatJob(VatView v, ushort h, bool sneak)
    {
        if (h == 0) return !v.Goods.IsEmpty ? sneak && v.State.Step == WoadVat.VatStep.Done ? "noch einmal eintauchen" : "herausnehmen" : sneak && v.State.Liters > 0 ? "ausleeren" : null;
        if (Barrels.LiquidIn(h) is ItemIds.WaterLiquid or DyeingIds.Lye) return "eingießen";
        if (h == DyeingIds.WoadBall || WoadVat.IsAlkali(h)) return "hineingeben";
        return DyeGoods.Takes(h) ? "eintauchen" : null;
    }

    // ---------------- In Worten ----------------

    /// <summary>Für das Infofeld beim Anschauen.</summary>
    public static string Line(ushort block, IReadOnlyList<ItemStack>? items)
    {
        var shown = items as ItemStack[] ?? [.. items ?? []];
        return DyeingIds.IsKettle(block) ? KettleLine(Kettle(shown)) : block == DyeingIds.Vat ? VatLine(Vat(shown)) : DyeingIds.IsLine(block) ? LineLine(shown)
            : DyeingIds.IsTray(block) ? TrayLine(Tray(shown)) : DyeingIds.IsReel(block) ? ReelLine(Reel(shown)) : DyeingIds.IsMould(block) ? MouldLine(Mould(shown)) : "";
    }

    private static string Count(ItemStack s) => $"{s.Count} {ItemRegistry.Describe(s)}";

    private static string KettleLine(KettleView v)
    {
        var k = v.State;
        if (k.Brew == KettleBrew.Empty && v.Goods.IsEmpty && v.Matter.IsEmpty) return "Leer. Wasser oder Lauge mit dem Eimer eingießen.";
        var lines = new List<string> { k.Brew == KettleBrew.Empty ? "Kein Wasser" : $"{k.Liters} l {DyeKettle.BrewName(k)}, {v.Temperature} °C" };
        if (!v.Matter.IsEmpty) lines.Add($"Darin: {Count(v.Matter)}");
        if (!v.Goods.IsEmpty) lines.Add($"Eingelegt: {Count(v.Goods)}");
        bool cooks = !v.Matter.IsEmpty && v.Matter.Id != DyeingIds.Cocoon;
        if (v.Percent > 0) lines.Add($"{(cooks ? k.Brew == KettleBrew.Lye ? "Seife siedet" : "Sud kocht" : k.Brew == KettleBrew.Suds ? "Wäsche" : "Farbe zieht ein")}: {v.Percent} %");
        if (v.Stop != DipStop.None && v.Stop != DipStop.NotDye) lines.Add(DyeKettle.Why(v.Stop, k));
        else if (!v.Fire && v.Temperature < DyeKettle.Works && (cooks || !v.Goods.IsEmpty)) lines.Add("Darunter muss Feuer brennen.");
        return string.Join("\n", lines);
    }

    private static string VatLine(VatView v)
    {
        var s = v.State;
        if (s.Liters == 0) return "Leer. Wasser oder Lauge mit dem Eimer eingießen.";
        var lines = new List<string>();
        if (v.Spent) lines.Add("Die Küpe ist verbraucht. Mit Umschalt ausleeren.");
        else if (v.Ready) lines.Add($"Küpe angesetzt, Farbe für {s.Left} Stück Stoff");
        else if (s.IsSet) lines.Add($"Gärt: {v.Percent} %");
        else
        {
            lines.Add($"{s.Liters} l {(s.Lye ? "Lauge" : "Wasser")}, {s.Balls} von {WoadVat.BallsNeeded} Waidkugeln");
            if (!s.Lye) lines.Add($"Es fehlt Lauge: {WoadVat.AshNeeded} Pottasche, Soda oder Holzasche");
            if (s.Liters < WoadVat.Liters) lines.Add($"Es fehlen {WoadVat.Liters - s.Liters} l");
        }
        if (!v.Goods.IsEmpty)
            lines.Add(s.Step switch
            {
                WoadVat.VatStep.Dipping => $"Eingetaucht: {v.Goods.Count} Stück, {v.Percent} %", WoadVat.VatStep.Airing => $"An der Luft wird es blau: {v.Percent} %",
                _ => $"Fertig: {Count(v.Goods)}. Mit Umschalt noch einmal eintauchen.",
            });
        return string.Join("\n", lines);
    }

    private static string LineLine(ItemStack[] shown)
    {
        var hung = shown.Where(s => !s.IsEmpty).ToList();
        return hung.Count == 0 ? "Leer" : string.Join("\n", hung.Select(Count)) + (hung.All(s => DyeGoods.WetOf(s) == 0) ? "\nAlles ist trocken." : "");
    }

    private static string TrayLine(TrayView v)
    {
        if (v.Stage == TrayStage.Empty) return v.Leaves > 0 ? $"{v.Leaves} Maulbeerblätter. Es fehlen Seidenspinnereier." : "Leer. Seidenspinnereier auslegen.";
        string first = v.Stage == TrayStage.Cocoons ? $"{v.Cocoons} fertige Kokons" : $"{v.Clutches} Gelege: {Silkworms.StageName(v.Stage)}, {v.Percent} %";
        string food = Silkworms.IsWorm(v.Stage) || v.Leaves > 0 ? $"\n{v.Leaves} Maulbeerblätter" : "";
        return first + food + (v.Hungry ? "\nDas Laub ist alle. Die Raupen warten." : v.Cold ? "\nIhnen ist zu kalt, sie ruhen." : v.Stage == TrayStage.Cocoons ? "\nBleiben sie liegen, schlüpfen Falter und legen Eier." : "");
    }

    public static string Why(ReelStop stop) => stop switch
    {
        ReelStop.NoKettle => "Sie braucht vorn einen Färbekessel.",
        ReelStop.NoWater => "Im Kessel davor fehlt Wasser.",
        ReelStop.NoCocoons => $"Im Kessel davor fehlen Kokons, mindestens {Silkworms.PerSkein}.",
        ReelStop.Cold => $"Das Wasser im Kessel muss über {Silkworms.HotEnough:0} °C heiß sein.",
        ReelStop.Full => "Das Rad ist voll.",
        _ => "",
    };

    private static string ReelLine(ReelView v) =>
        (v.Silk.IsEmpty ? "" : $"{v.Silk.Count} Rohseide auf dem Rad\n") + (v.Stop == ReelStop.None ? v.Percent > 0 ? $"{v.Percent} %" : "Die Fäden sind angelegt." : Why(v.Stop));

    private static string MouldLine(MouldView v) => v.Stage switch
    {
        MouldStage.Poured => $"Seifenmasse wird fest: {v.Percent} %",
        MouldStage.Firm => "Fest. Mit dem Messer schneiden.",
        MouldStage.Cut => $"{v.Bars} frische {SoapWorks.Scents[v.Scent].Name}, reift: {v.Percent} %",
        MouldStage.Ripe => $"{v.Bars} {SoapWorks.Scents[v.Scent].Name}, reif",
        _ => $"Leer. Nimmt {SoapWorks.Liters} l Seifenmasse.",
    };
}
