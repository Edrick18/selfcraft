using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Industrie, Gruppe „Dampf“ (<see cref="Steam"/>): Kessel, Leitungen und wer daraus Dampf bekommt, zweimal je Sekunde mit der Mechanik
/// (<see cref="ComputeSteam"/>). Den Dampfhammer schlägt GameServer.Steam.Hammer.cs, die Räume heizt GameServer.Steam.Heat.cs. Der Druck eines
/// Kessels steht in seinem Behälter (Timer, 0 bis 1), das offene Ventil in Phase.
/// </summary>
public sealed partial class GameServer
{
    // ---------------- Hinstellen, Öffnen, Abbauen ----------------

    /// <summary>Rechtsklick auf einen Block; <c>true</c>, wenn hier etwas geschah. Kommt für jeden Block dran, also zuerst prüfen, ob er oder das Ding in der Hand gemeint ist.</summary>
    private bool UseSteam(PlayerSession s, BlockPos pos, ushort id, bool sneak)
    {
        if (Steam.IsBoiler(id))
        {
            UseContainer(s, Steam.BoilerFront(pos, id));
            return true;
        }
        if (Steam.IsHammer(id))
        {
            UseContainer(s, Steam.HammerFoot(pos, id));
            return true;
        }
        // Den Dampfhammer mit einem Klick auf den Amboss darüber stellen
        if (!Anvils.Is(id) || s.Inventory.SelectedStack.Id != BlockIds.SteamHammer) return false;
        var foot = pos.Offset(0, 1, 0);
        if (HammerPlace(foot, Doors.FacingFromYaw(s.Yaw), out string refusal) is not { } placed)
        {
            s.Conn.Send(new ChatMsg(ChatKind.Reply, refusal));
            return true;
        }
        s.Inventory.TakeOne(s.Inventory.Selected);
        SetPlant(foot, placed);
        EmitPlaced(foot, placed);
        SteamPlaced(s, foot, placed);
        SendInventory(s);
        return true;
    }

    /// <summary>Setzen: <c>true</c>, wenn die Gruppe selbst entscheidet (dann gilt <paramref name="id"/>, null mit <paramref name="refusal"/>).</summary>
    private bool PlaceSteam(PlayerSession s, BlockPos pos, ushort item, int look, byte face, ref ushort? id, ref string refusal)
    {
        switch (item)
        {
            case BlockIds.SteamBoiler:
                id = Steam.BoilerFacing(pos, look, SteamFree) is { } f ? Steam.Boiler(f, rear: false, lit: false) : null;
                refusal = "Der Dampfkessel braucht zwei freie Blöcke hintereinander.";
                return true;
            case BlockIds.SteamHammer:
                id = HammerPlace(pos, look, out refusal);
                return true;
            case BlockIds.Radiator:
            {
                int wall = face switch { 0 => 3, 1 => 1, 4 => 0, 5 => 2, _ => -1 };
                bool floor = Cables.Carries(_world, pos.Offset(0, -1, 0), side: false);
                foreach (int side in (int[])[wall, .. floor ? (int[])[] : [look, look + 1, look + 3, look + 2]])
                    if (side >= 0 && Cables.Carries(_world, PowerNet.Step(pos, PowerNet.FacingDir(side)), side: true, PowerNet.FacingDir(side)))
                    {
                        id = Steam.RadiatorBlock(side, standing: false, warm: false);
                        return true;
                    }
                id = floor ? Steam.RadiatorBlock(look, standing: true, warm: false) : null;
                refusal = "Heizkörper: braucht eine feste Wand oder festen Boden.";
                return true;
            }
        }
        return false;
    }

    /// <summary>Kann hier die zweite Hälfte eines Kessels oder Hammers hin (geladen, frei, und niemand steht darin)?</summary>
    private bool SteamFree(BlockPos p) => WorldConstants.IsInsideHeight(p.Y) && _world.HasChunk(p.Chunk) && BlockRegistry.Get(_world.GetBlock(p)).Replaceable
        && !_players.Values.Any(o => !Spectating(o) && PlayerBody.Intersects(o.Position, p));

    private ushort? HammerPlace(BlockPos foot, int look, out string refusal)
    {
        refusal = "Der Dampfhammer steht über einem Amboss.";
        ushort anvil = _world.GetBlock(Steam.HammerAnvil(foot));
        if (!Anvils.Is(anvil)) return null;
        refusal = "Der Dampfhammer braucht über dem Amboss zwei freie Blöcke.";
        return SteamFree(foot) && SteamFree(foot.Offset(0, 1, 0)) ? Facings.Make(BlockIds.SteamHammer, Steam.HammerFacing(Anvils.Facing(anvil), look)) : null;
    }

    /// <summary>Der Block steht; weitere Teile dazusetzen.</summary>
    private void SteamPlaced(PlayerSession s, BlockPos pos, ushort id)
    {
        int facing = Modern.FacingOf(id);
        if (Steam.IsBoilerFront(id)) SetSteamBlock(Steam.BoilerOther(pos, id), Steam.Boiler(facing, rear: true, lit: false));
        else if (Steam.IsHammer(id) && !Steam.IsHammerTop(id)) SetSteamBlock(pos.Offset(0, 1, 0), (ushort)(BlockIds.SteamHammerTop + facing));
    }

    private void SetSteamBlock(BlockPos pos, ushort id)
    {
        _world.SetByPlayer(pos, id);
        BroadcastBlock(pos, id);
    }

    /// <summary>Eine Hälfte des Kessels oder Hammers ist weg: Die andere geht mit (ohne eigenen Fund), und was darin lag, fällt heraus.</summary>
    private void SteamRemoved(BlockPos pos, ushort removed)
    {
        bool boiler = Steam.IsBoiler(removed), hammer = Steam.IsHammer(removed);
        if (boiler || hammer)
        {
            var other = boiler ? Steam.BoilerOther(pos, removed) : pos.Offset(0, Steam.IsHammerTop(removed) ? -1 : 1, 0);
            ushort id = _world.GetBlock(other);
            bool pair = boiler ? Steam.IsBoiler(id) && Steam.BoilerOther(other, id) == pos : Steam.IsHammer(id) && Steam.IsHammerTop(id) != Steam.IsHammerTop(removed);
            if (pair) SetSteamBlock(other, BlockIds.Air);
            DropContainerContents(boiler ? Steam.BoilerFront(pos, removed) : Steam.HammerFoot(pos, removed));
        }
        else if (Steam.IsRadiator(removed)) _containers.Remove(pos);
    }

    /// <summary>In jedem Takt.</summary>
    private void TickSteam() { }

    // ---------------- Kessel und Netz ----------------

    /// <summary>Wer gerade Dampf aus einer Leitung bekommt.</summary>
    private readonly HashSet<BlockPos> _steamed = new();

    /// <summary>Kessel → das Netz, an dem er hängt, wie es zuletzt stand.</summary>
    private readonly Dictionary<BlockPos, SteamBalance> _steamNets = new();

    /// <summary>Was die Spieler zuletzt über Druck und Schläge wissen (<see cref="Steam.GaugeCode"/>).</summary>
    private readonly Dictionary<BlockPos, ushort> _steamShown = new();

    /// <summary>Hat der Kessel Wasser: neben einer seiner Hälften oder über ein Wassernetz an seinem Stutzen hinten?</summary>
    private bool BoilerHasWater(BlockPos front) => _world.GetBlock(front) is var id && Steam.IsBoilerFront(id) && Steam.BoilerOther(front, id) is var rear
        && (_wet.Contains(rear) || NextToLiquid(front) || NextToLiquid(rear));

    /// <summary>Ein Takt Feuer im Kessel: Der Zugregler bestimmt, wie viel es verbrennt.</summary>
    private bool TickBoilerFire(BlockContainer c, double dt) => !BurnFurnace(c, dt * Steam.BoilerFuel * Steam.Stoke(c.Timer, BoilerHasWater(c.Pos)));

    /// <summary>
    /// Alle Dampfnetze rechnen: was die Kessel hergeben, wer davon satt wird (<see cref="Steam.Serve"/>), und wie sich der Druck dabei ändert. Danach
    /// richten sich Dampfmaschinen ohne eigenes Feuer, Heizkörper und die Anzeigen.
    /// </summary>
    private void ComputeSteam(double dt)
    {
        _steamed.Clear();
        _steamNets.Clear();
        var active = _active.ToList();
        foreach (var start in active)
        {
            if (_steamNets.ContainsKey(start) || !Steam.IsBoilerFront(_world.GetBlock(start))) continue;
            var net = Steam.Trace(_world, start, MaxMachineNet);
            var boilers = net.Boilers.Select(ContainerAt).OfType<BlockContainer>().ToList();
            double supply = boilers.Sum(b => Steam.Supply(b.Timer));
            var balance = Steam.Serve(supply, net.Pipes, [.. net.Users.Select(u => new SteamLoad(u.Pos, SteamWant(u.Pos), u.Distance))]);
            _steamed.UnionWith(balance.Served);
            foreach (var b in boilers)
            {
                double drawn = supply > 0 ? balance.Drawn * Steam.Supply(b.Timer) / supply : 0;
                (b.Timer, bool blowing) = Steam.Step(b.Timer, b.Phase == 1, Steam.Made(b.Timer, b.Lit, BoilerHasWater(b.Pos)), drawn, dt);
                b.Phase = blowing ? 1 : 0;
                _steamNets[b.Pos] = balance;
                MatchBoilerRear(b.Pos);
                if (_workTick % TicksPerSecond == 0) UpdateViewers(b);
            }
        }
        foreach (var p in active)
        {
            ushort id = _world.GetBlock(p);
            if (Facings.Base(id) is BlockIds.SteamEngine or BlockIds.SteamEngineLit) RunOnPipedSteam(p, id);
            else if (Steam.IsRadiator(id)) HeatRoom(p, id);
        }
        ShowSteam(active);
    }

    /// <summary>So viel Dampf will der Abnehmer gerade aus der Leitung.</summary>
    private double SteamWant(BlockPos p)
    {
        ushort id = _world.GetBlock(p);
        if (Steam.IsHammer(id)) return SteamHammerState(p) == Items.TripState.Works ? Steam.HammerSteam : 0;
        if (Steam.IsRadiator(id)) return RadiatorWants(p) ? Steam.RadiatorSteam : 0;
        if (Content.SteelIds.IsStand(id)) return StandSteam(p); // Wind für den Konverter
        if (Stoves.Of(id) is { Steam: true }) return Steam.StoveSteam;
        return _containers.TryGetValue(p, out var c) && c.Lit ? 0 : Steam.EngineSteam; // mit eigenem Feuer braucht die Maschine keinen
    }

    /// <summary>Die hintere Hälfte zeigt dasselbe Feuer wie die vordere.</summary>
    private void MatchBoilerRear(BlockPos front)
    {
        ushort id = _world.GetBlock(front);
        var rear = Steam.BoilerOther(front, id);
        ushort there = _world.GetBlock(rear), want = Modern.With(there, Modern.IsOn(id));
        if (Steam.IsBoilerRear(there) && there != want) SetSteamBlock(rear, want);
    }

    /// <summary>
    /// Eine Dampfmaschine ohne eigenes Feuer läuft, solange die Leitung sie versorgt, und sieht dann aus wie eine laufende. Setting 1 an ihrem
    /// Behälter heißt: Sie läuft nur deshalb.
    /// </summary>
    private void RunOnPipedSteam(BlockPos p, ushort id)
    {
        bool steam = _steamed.Contains(p);
        if (!steam && !(_containers.TryGetValue(p, out var known) && known.Setting != 0)) return;
        if (ContainerAt(p) is not { } c) return;
        bool runs = steam && !c.Lit;
        if (runs == (c.Setting != 0) && (!runs || Facings.Base(id) == BlockIds.SteamEngineLit)) return;
        c.Setting = runs ? 1 : 0;
        if (!c.Lit) SetContainerBlock(c, LitBlock(c, runs));
        UpdateViewers(c);
    }

    /// <summary>Läuft diese Dampfmaschine mit Dampf aus der Leitung, also ohne Feuer und Wasser?</summary>
    private bool OnPipedSteam(BlockPos engine) => _containers.TryGetValue(engine, out var c) && c is { Kind: ContainerKind.SteamEngine, Setting: not 0, Lit: false };

    // ---------------- Anzeige ----------------

    /// <summary>Meldet allen, wenn sich der Druck eines Kessels ändert, sein Ventil öffnet oder schließt oder ein Dampfhammer anfängt oder aufhört.</summary>
    private void ShowSteam(List<BlockPos> active)
    {
        if (_catchingUp) return; // die nächste Runde danach holt es nach
        var now = new Dictionary<BlockPos, ushort>();
        foreach (var p in active)
        {
            ushort id = _world.GetBlock(p);
            if (Steam.IsBoilerFront(id) && _containers.TryGetValue(p, out var c)) now[p] = Steam.GaugeCode(c.Timer, c.Phase == 1);
            else if (Steam.IsHammer(id) && _steamed.Contains(p)) now[p] = 1000;
        }
        foreach (var p in _steamShown.Keys.Where(p => now.GetValueOrDefault(p) == 0).ToList()) Show(p, 0);
        foreach (var (p, code) in now) Show(p, code);

        void Show(BlockPos p, ushort code)
        {
            if (_steamShown.GetValueOrDefault(p) == code) return;
            if (code == 0) _steamShown.Remove(p);
            else _steamShown[p] = code;
            SendToAll(new WorksRateMsg(p, code));
        }
    }

    /// <summary>Wer neu dazukommt, erfährt, wie es an Kesseln und Dampfhämmern steht.</summary>
    private void SendSteam(PlayerSession s)
    {
        foreach (var (p, code) in _steamShown) s.Conn.Send(new WorksRateMsg(p, code));
    }

    private string BoilerInfo(BlockContainer c)
    {
        ushort id = _world.GetBlock(c.Pos);
        var rear = Steam.BoilerOther(c.Pos, id);
        string water = NextToLiquid(c.Pos) || NextToLiquid(rear) ? "Wasser: daneben"
            : _water.TryGetValue(rear, out var w) && _wet.Contains(rear) ? (c.Lit ? $"Wasser: {Litres(w.Got)} über Rohre" : "Wasser: über Rohre bereit")
            : _water.TryGetValue(rear, out w) ? $"Wasser fehlt: das Netz gibt {Litres(w.Supply)}, alle bräuchten {Litres(w.Demand)}"
            : "Wasser fehlt";
        string steam = _steamNets.TryGetValue(c.Pos, out var n) && n.Supply > 0
            ? $"Dampf: {n.Supply:0} da, {n.Wanted + n.Loss:0.#} gebraucht" + (n.Loss > 0 ? $" (davon {n.Loss:0.#} Verlust der Leitung)" : "")
            : "Noch zu wenig Druck für die Leitung";
        return JoinInfo(Steam.PressureText(c.Timer) + (c.Phase == 1 ? ", Ventil offen" : ""), water) + "\n" + steam;
    }

    // ---------------- Für Tests ----------------

    /// <summary>Für Tests und den Probelauf: Druck des Kessels an dieser Stelle (beide Hälften) und ob sein Ventil offen ist.</summary>
    public (double Pressure, bool Blowing) BoilerForTest(BlockPos pos)
    {
        (double, bool) result = default;
        RunOnTick(() => { if (ContainerAt(pos) is { Kind: ContainerKind.SteamBoiler } c) result = (c.Timer, c.Phase == 1); });
        return result;
    }

    /// <summary>Für Tests und den Probelauf: Druck setzen, statt eine Minute zu heizen.</summary>
    public void SetPressureForTest(BlockPos pos, double pressure) => RunOnTick(() =>
    {
        if (ContainerAt(pos) is { Kind: ContainerKind.SteamBoiler } c) (c.Timer, c.Phase) = (pressure, 0);
    });

    /// <summary>Für Tests: das Netz, an dem dieser Kessel hängt.</summary>
    public SteamBalance? SteamNetForTest(BlockPos boiler)
    {
        SteamBalance? result = null;
        RunOnTick(() => result = _steamNets.TryGetValue(boiler, out var n) ? n : null);
        return result;
    }
}
