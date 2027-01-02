using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Fördern (Meilenstein 5): Trichter nehmen von oben und geben nach unten weiter, Förderbänder schieben liegende Gegenstände,
/// Greifer heben von hinten nach vorn. Schritt 6: In Rutschen rutschen Gegenstände durch die Schwerkraft hinab. Das Lagerhaus (Stufe 4) nimmt über Lagerzugänge an, hält Vorräte in Behältern daneben
/// und meldet über Lagermelder, wenn etwas knapp wird.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>Ab dieser Stufe des Lagerbretts arbeiten Lagerzugang und Lagermelder.</summary>
    private const int WarehouseTier = 4;

    /// <summary>
    /// Ein Stück an <paramref name="target"/> abgeben: in einen Behälter, über einen Lagerzugang ins Lager, oben auf ein
    /// Förderband oder (bei <paramref name="intoAir"/>) als Gegenstand in die Luft. Gibt den Rest zurück.
    /// <paramref name="from"/>: woher es kommt; die Archimedische Schraube nimmt nur von unten und von ihrem Anschluss.
    /// </summary>
    private ItemStack Deliver(BlockPos target, ItemStack stack, bool intoAir, BlockPos? from = null)
    {
        if (stack.IsEmpty || !Loaded(target)) return stack;
        ushort id = _world.GetBlock(target);
        if (Content.Thrown.ScrewLift.Is(id) && (from is not { } side || !Content.Thrown.ScrewLift.Takes(id, target, side))) return stack;
        if (StorageParts.Base(id) == BlockIds.StoragePort) // auch der Lagerzugang an der Leitung
        {
            var net = WarehouseAt(target);
            return net.TerminalTier >= WarehouseTier ? StoreInto(net, stack) : stack;
        }
        if (Belt.IsLane(id)) // Band oder Rolle einer Bahn
        {
            _entities.SpawnItem(new Vec3d(target.X + 0.5, target.Y + Belt.SurfaceAt(id, 0) + 0.02, target.Z + 0.5), stack, Vec3d.Zero, 0.5); // auf die obere Bahn des Riemens
            return ItemStack.Empty;
        }
        if (Chutes.Is(id))
        {
            // Schritt 6: hinten in die Rinne fallen lassen
            var (dx, dz) = Facings.Dir(Facings.Of(id));
            const double back = -0.3;
            var e = _entities.SpawnItem(new Vec3d(target.X + 0.5 + dx * back, target.Y + Chutes.Floor(back), target.Z + 0.5 + dz * back), stack, Vec3d.Zero, 0.5);
            e.InChute = true;
            return ItemStack.Empty;
        }
        if (ContainerRules.KindOf(id) != ContainerKind.None)
        {
            if (ContainerAt(target) is not { } c || c.Kind is ContainerKind.Carcass || c.Kind == ContainerKind.PitKiln && c.Lit) return stack;
            if (c.Kind == ContainerKind.Anvil) return FeedAnvil(c, stack); // vor einem Hammerwerk (GameServer.TripHammer.cs)
            if (c.Kind == ContainerKind.RollingMill) return FeedMill(c, stack); // Walzwerk (GameServer.Rolling.cs)
            if (Content.SteelIds.IsKind(c.Kind)) return FeedSteel(c, stack); // Puddelofen, Konverter (Content/Steel)
            if (c.Kind is ContainerKind.LogHive or ContainerKind.MagazineHive) return FeedHive(c, stack); // GameServer.Hives.cs
            if (c.Kind == ContainerKind.Extractor) return FeedExtractor(c, stack); // GameServer.Extractor.cs
            if (Content.StudioIds.IsKind(c.Kind)) return FeedStudio(c, stack); // Paket Writing
            if (Content.PreserveIds.IsKind(c.Kind)) return FeedPreserves(c, stack); // Paket Preserves
            if (Content.Wool.WoolIds.IsKind(c.Kind)) return FeedWool(c, stack); // GameServer.Wool.cs
            if (Content.KilnIds.IsKind(c.Kind)) return FeedKiln(c, stack); // Paket Kiln
            if (Content.GameIds.IsKind(c.Kind)) return stack; // Paket Games
            if (c.Kind == ContainerKind.Thresher) return FeedThresher(c, stack); // GameServer.Threshing.cs
            if (FeedDevice(c, stack) is { } unfit) return unfit; // Presse, Gestelle, Reuse (GameServer.Outlets.cs)
            if (!c.CanInsert(stack)) return stack;
            var rest = c.Insert(stack);
            if (rest.Count != stack.Count) UpdateViewers(c);
            return rest;
        }
        if (LoadWagon(target, stack) is { } left) return left; // Lorenbahn (GameServer.Wagons.cs)
        if (LoadBasket(target, stack) is { } over) return over; // Lastkorb der Seilbahn (Content/Spans)
        if (intoAir && id == BlockIds.Air)
        {
            _entities.SpawnItem(target.Center - new Vec3d(0, 0.3, 0), stack, Vec3d.Zero, 0.5);
            return ItemStack.Empty;
        }
        return stack;
    }

    /// <summary>Ein Stück aus einem Behälter nehmen (nur aus den Ergebnisfeldern) und abgeben. Gibt true zurück, wenn es geklappt hat.</summary>
    private bool MoveOne(BlockContainer from, int filter, BlockPos target, bool intoAir, BlockPos? via = null)
    {
        foreach (int i in OutputsOf(from))
        {
            var st = from.Slots[i];
            if (st.IsEmpty || filter != 0 && st.Id != filter) continue;
            // Erst herausnehmen, dann abgeben: über einen Lagerzugang kann das Stück in dieselbe Truhe zurückkommen
            from.Slots[i] = st.WithCount(st.Count - 1);
            if (!Deliver(target, HandedOut(from, st).WithCount(1), intoAir, via).IsEmpty)
            {
                from.Slots[i] = st;
                continue;
            }
            AfterTaking(from);
            return true;
        }
        return false;
    }

    // ---------------- Trichter ----------------

    private void TickHopper(BlockPos pos, ushort id)
    {
        if (ContainerAt(pos) is not { } c) return;
        var above = pos.Offset(0, 1, 0);
        bool changed = false;

        // Von oben: aus einem Behälter (ein Stück) oder was oben auf dem Trichter liegt. Nicht aus einer Archimedischen Schraube: die fördert nach oben.
        if (ContainerRules.KindOf(_world.GetBlock(above)) != ContainerKind.None && !Content.Thrown.ScrewLift.Is(_world.GetBlock(above)) && ContainerAt(above) is { } src)
        {
            foreach (int i in MachineMayReach(pos, src.Pos) ? OutputsOf(src) : [])
            {
                var st = src.Slots[i];
                if (st.IsEmpty || !c.CanInsert(HandedOut(src, st).WithCount(1))) continue;
                c.Insert(HandedOut(src, st).WithCount(1));
                src.Slots[i] = st.WithCount(st.Count - 1);
                AfterTaking(src);
                changed = true;
                break;
            }
        }
        else if (MachineMayReach(pos, above) && UnloadWagon(above, st => c.CanInsert(st) && c.Insert(st).IsEmpty)) changed = true; // Lore über dem Trichter
        else if (MachineMayReach(pos, above) && UnloadBasket(above, st => c.CanInsert(st) && c.Insert(st).IsEmpty)) changed = true; // Lastkorb ebenso
        else
            foreach (var e in _entities.All.ToList())
            {
                if (e.Kind != EntityKind.Item || e.Removed || e.PickupDelay > 0.3 || !Lies(e, above)) continue;
                var rest = c.Insert(e.Item);
                if (rest.Count == e.Item.Count) continue;
                changed = true;
                if (rest.IsEmpty) _entities.Remove(e);
                else e.Item = rest;
            }

        // Weiter nach unten.
        var target = HopperTarget(pos, id);
        for (int i = 0; i < c.Slots.Length; i++)
        {
            var st = c.Slots[i];
            if (st.IsEmpty) continue;
            if (!Deliver(target, st.WithCount(1), false, pos).IsEmpty) continue;
            c.Slots[i] = st.WithCount(st.Count - 1);
            changed = true;
            break;
        }
        if (changed) UpdateViewers(c);
    }

    /// <summary>Wohin der Trichter abgibt: nach unten.</summary>
    private static BlockPos HopperTarget(BlockPos pos, ushort id) => pos.Offset(0, -1, 0);

    // ---------------- Rutsche (Schritt 6) ----------------

    /// <summary>
    /// Jeden Takt: Gegenstände, die oben auf einer Rutsche liegen, fallen hinein; Gegenstände in der Rinne rutschen den Boden hinab
    /// (<see cref="Chutes"/>) und gehen am unteren Ende in einen Behälter davor oder eine Stufe tiefer, in die nächste, tiefer gesetzte
    /// Rutsche oder fallen hinaus. Ist vorn eine Wand, bleiben sie am Ende liegen, bis frei ist.
    /// </summary>
    private void TickChutes()
    {
        const double dt = 1.0 / TicksPerSecond;
        foreach (var e in _entities.All.ToList())
        {
            if (e.Kind != EntityKind.Item || e.Removed) continue;
            var p = e.Body.Position;
            if (!e.InChute)
            {
                var below = new BlockPos((int)System.Math.Floor(p.X), (int)System.Math.Floor(p.Y - 0.05), (int)System.Math.Floor(p.Z));
                if (!Loaded(below) || !Chutes.Is(_world.GetBlock(below)) || p.Y - (below.Y + 1) > 0.3 || p.Y < below.Y + 0.95) continue;
                e.InChute = true; // liegt obenauf: fällt in die Rinne
                e.SlideSpeed = 0;
                Slide(e, below, AlongIn(below, _world.GetBlock(below), p));
                continue;
            }
            var cell = new BlockPos((int)System.Math.Floor(p.X), (int)System.Math.Floor(p.Y), (int)System.Math.Floor(p.Z));
            ushort id = Loaded(cell) ? _world.GetBlock(cell) : BlockIds.Air;
            if (!Chutes.Is(id))
            {
                e.InChute = false; // Rutsche abgebaut: fällt wie jeder Gegenstand
                continue;
            }
            e.SlideSpeed = System.Math.Min(Chutes.MaxSpeed, e.SlideSpeed + Chutes.Acceleration * dt);
            double along = AlongIn(cell, id, p) + e.SlideSpeed * dt;
            const double edge = 0.5 - EntityManager.ItemHalf;
            if (along < edge)
            {
                Slide(e, cell, along);
                continue;
            }
            LeaveChute(e, cell, id);
        }
    }

    /// <summary>Wie weit die Stelle <paramref name="p"/> in der Rutsche nach vorn liegt (−0,5 hinten bis 0,5 vorn).</summary>
    private static double AlongIn(BlockPos cell, ushort id, Vec3d p)
    {
        var (dx, dz) = Facings.Dir(Facings.Of(id));
        return dx != 0 ? (p.X - cell.X - 0.5) * dx : (p.Z - cell.Z - 0.5) * dz;
    }

    /// <summary>Den Gegenstand an die Stelle <paramref name="along"/> auf den Boden der Rinne legen, quer zur Mitte gezogen.</summary>
    private void Slide(ServerEntity e, BlockPos cell, double along)
    {
        var (dx, dz) = Facings.Dir(Facings.Of(_world.GetBlock(cell)));
        var p = e.Body.Position;
        double x = dx != 0 ? cell.X + 0.5 + dx * along : p.X + (cell.X + 0.5 - p.X) * 0.3;
        double z = dz != 0 ? cell.Z + 0.5 + dz * along : p.Z + (cell.Z + 0.5 - p.Z) * 0.3;
        e.Body.Position = new Vec3d(x, cell.Y + Chutes.Floor(along), z);
        e.Body.Velocity = Vec3d.Zero;
    }

    /// <summary>Am unteren Ende: in einen Behälter, in die nächste Rutsche eine Stufe tiefer, hinaus ins Freie oder warten.</summary>
    private void LeaveChute(ServerEntity e, BlockPos cell, ushort id)
    {
        int facing = Facings.Of(id);
        var (dx, dz) = Facings.Dir(facing);
        var front = Step(cell, facing);
        var low = front.Offset(0, -1, 0);
        if (!Loaded(front) || !Loaded(low)) { Slide(e, cell, 0.5 - EntityManager.ItemHalf); return; }
        foreach (var t in new[] { front, low })
        {
            ushort tid = _world.GetBlock(t);
            if (StorageParts.Base(tid) != BlockIds.StoragePort && ContainerRules.KindOf(tid) == ContainerKind.None && !AtRail(t) && !AtBasketStop(t)) continue;
            var rest = Deliver(t, e.Item, false, cell);
            if (rest.IsEmpty) { _entities.Remove(e); return; }
            e.Item = rest;
        }
        ushort f = _world.GetBlock(front);
        if (!Chutes.Is(_world.GetBlock(low)) && (AtRail(front) || AtRail(low) || AtBasketStop(front) || AtBasketStop(low))) // wartet auf ein Fahrzeug
        {
            e.SlideSpeed = 0;
            Slide(e, cell, 0.5 - EntityManager.ItemHalf);
            return;
        }
        if (Chutes.Is(_world.GetBlock(low)) && !BlockRegistry.IsSolid(f))
        {
            // eine Stufe tiefer in die nächste Rinne, mit Schwung
            var edgePoint = new Vec3d(cell.X + 0.5 + dx * 0.5, low.Y + 1, cell.Z + 0.5 + dz * 0.5);
            Slide(e, low, System.Math.Max(-0.49, AlongIn(low, _world.GetBlock(low), edgePoint)));
            return;
        }
        if (!BlockRegistry.IsSolid(f))
        {
            // hinaus: fällt mit dem Schwung nach vorn
            e.InChute = false;
            e.Body.Position = new Vec3d(cell.X + 0.5 + dx * (0.5 + EntityManager.ItemHalf + 0.02), cell.Y + Chutes.FrontHeight, cell.Z + 0.5 + dz * (0.5 + EntityManager.ItemHalf + 0.02));
            e.Body.Velocity = new Vec3d(dx * e.SlideSpeed, 0, dz * e.SlideSpeed);
            return;
        }
        e.SlideSpeed = 0; // vorn ist zu: am Ende liegen bleiben
        Slide(e, cell, 0.5 - EntityManager.ItemHalf);
    }

    /// <summary>Schritt 6: Eine Rutsche aus einem alten Spielstand hatte fünf Felder; was darin lag, kommt in die Rinne.</summary>
    private void SpillOldChute(BlockPos pos, BlockContainer old)
    {
        foreach (var st in old.Slots)
            if (!st.IsEmpty) Deliver(pos, st, false);
    }

    /// <summary>Liegt der Gegenstand im Block <paramref name="cell"/> (unten auf dessen Boden)?</summary>
    private static bool Lies(ServerEntity e, BlockPos cell)
    {
        var p = e.Body.Position;
        return (int)System.Math.Floor(p.X) == cell.X && (int)System.Math.Floor(p.Z) == cell.Z && p.Y >= cell.Y - 0.05 && p.Y < cell.Y + Belt.Surface + 0.1; // bis über die Oberkante eines Bands (13 Pixel)
    }

    // ---------------- Greifer ----------------

    private void TickGrabber(BlockPos pos, ushort id)
    {
        if (ContainerAt(pos) is not { } c) return;
        double step = (double)MechanicsInterval / TicksPerSecond / Mechanics.TransferSeconds;
        c.Progress = System.Math.Min(1, c.Progress + RatioAt(pos) * step);
        if (c.Progress < 1) return;
        int facing = Facings.Of(id);
        var source = Step(pos, facing + 2);
        var target = Step(pos, facing);
        ushort srcId = _world.GetBlock(source);
        bool moved = false;
        if (StorageParts.Base(srcId) == BlockIds.StoragePort)
        {
            // Aus dem Lager: nur mit gewählter Sorte.
            var net = Only(WarehouseAt(source), p => MachineMayReach(pos, p));
            if (c.Setting != 0 && net.TerminalTier >= WarehouseTier)
                moved = MoveFromStorage(net, (ushort)c.Setting, 1, one => Deliver(target, one, true, pos)) > 0;
        }
        else if (ContainerRules.KindOf(srcId) != ContainerKind.None && ContainerAt(source) is { } from)
            moved = MachineMayReach(pos, from.Pos) && MoveOne(from, c.Setting, target, true, pos);
        else
            moved = MachineMayReach(pos, source) && UnloadWagon(source, st => (c.Setting == 0 || st.Id == c.Setting) && Deliver(target, st, true, pos).IsEmpty)
                || MachineMayReach(pos, source) && UnloadBasket(source, st => (c.Setting == 0 || st.Id == c.Setting) && Deliver(target, st, true, pos).IsEmpty) || GrabLoose(source, c.Setting, target, pos);
        if (moved) c.Progress = 0;
    }

    /// <summary>
    /// Schritt 6: Der Arm greift auch lose Gegenstände: was hinter ihm am Boden liegt oder oben auf dem Block dort (etwa am Ende eines
    /// Bands), ein Stück je Griff.
    /// </summary>
    private bool GrabLoose(BlockPos source, int filter, BlockPos target, BlockPos arm)
    {
        var above = source.Offset(0, 1, 0);
        foreach (var e in _entities.All.ToList())
        {
            if (e.Kind != EntityKind.Item || e.Removed || e.InChute || filter != 0 && e.Item.Id != filter) continue;
            if (!Lies(e, source) && !Lies(e, above) && !LiesOnBelt(e, source)) continue;
            if (Bags.IsFilled(e.Item)) continue; // nimmt niemand an; sie soll den Arm nicht aufhalten
            if (!Deliver(target, e.Item.WithCount(1), true, arm).IsEmpty) return false;
            if (e.Item.Count <= 1) _entities.Remove(e);
            else e.Item = e.Item.WithCount(e.Item.Count - 1);
            return true;
        }
        return false;
    }

    /// <summary>
    /// Stufe 2: Liegt der Gegenstand auf Band, Rolle oder Schräge in der Zelle <paramref name="cell"/>, auch wenn deren Oberfläche höher liegt als
    /// <see cref="Lies"/> reicht (Riemen 13 Pixel hoch, Schräge bis 23 Pixel, dann schon im Block darüber)? Höhe nach <see cref="BandProfile.Top"/>.
    /// </summary>
    private bool LiesOnBelt(ServerEntity e, BlockPos cell)
    {
        if (!Belt.IsLane(_world.GetBlock(cell))) return false;
        var p = e.Body.Position;
        double top = Belt.ProfileAt(_world, cell).Top / 16;
        return (int)System.Math.Floor(p.X) == cell.X && (int)System.Math.Floor(p.Z) == cell.Z && p.Y >= cell.Y - 0.05 && p.Y < cell.Y + top + 0.1;
    }

    // ---------------- Förderband ----------------

    /// <summary>Jeden Takt: Gegenstände auf laufenden Förderbändern schieben und vorn abgeben.</summary>
    private void TickConveyors()
    {
        foreach (var e in _entities.All.ToList())
        {
            if (e.Kind != EntityKind.Item || e.Removed) continue;
            e.OnBelt = false;
            var p = e.Body.Position;
            if (_itemTrace is not null) TraceItem(e);
            var cell = new BlockPos((int)System.Math.Floor(p.X), (int)System.Math.Floor(p.Y - 0.05), (int)System.Math.Floor(p.Z));
            if (!Loaded(cell)) continue;
            ushort id = _world.GetBlock(cell);
            if (!Belt.IsLane(id) && Belt.CellUnder(_world, cell) is { } under) { cell = under; id = _world.GetBlock(cell); } // Schräge: ihre Oberfläche reicht in den Block darüber
            if (!Belt.IsLane(id)) continue;
            double along0 = AlongIn(cell, id, p);
            if (Belt.RestAt(_world, cell, along0) is not { } rest0 || p.Y - (cell.Y + rest0) > 0.3) continue; // nur, was auf der oberen Bahn des Riemens liegt
            // Schritt 6: so schnell, wie der Riemen bei dieser Drehzahl läuft (dieselbe Rechnung trägt im Spiel den Spieler); die Bahn läuft mit
            // ihrer treibenden Rolle (ComputePower), ohne Rolle mit Kraft steht sie
            float laneSpin = _spin.GetValueOrDefault(cell);
            if (Belt.Speed(laneSpin) <= 0) continue;
            int facing = Facings.Of(id);
            var (dx, dz) = Facings.Dir(facing);
            // Stufe 3: Der Gegenstand läuft mit dem Tempo des Riemens entlang seiner Fläche (waagerecht der Anteil, den die Neigung dort lässt, Belt.CarryAt),
            // quer zur Bahn zur Mitte hin. Liegt er auf dem Riemen, wird er in diesem Takt gleich auf die Fläche an der neuen Stelle gesetzt (steigend, fallend
            // und um die Trommel): so schwebt er nie über der Fläche und stößt nie an sie, und es gibt keine Sprünge am Fuß und am Kopf einer Schräge. Fällt
            // er erst darauf zu, bekommt er nur die waagerechte Geschwindigkeit; hinter dem Ende der Fläche läuft er mit ihr weiter und fällt.
            var (cx, cz) = Belt.CarryAt(_world, cell, along0, laneSpin);
            double vx = cx + (dx != 0 ? 0 : (cell.X + 0.5 - p.X) * 4);
            double vz = cz + (dz != 0 ? 0 : (cell.Z + 0.5 - p.Z) * 4);
            if (p.Y - (cell.Y + rest0) <= RideBand)
            {
                double nx = p.X + vx * Dt, nz = p.Z + vz * Dt;
                if (!Belt.IsSlope(id) && (AtRail(Step(cell, facing)) || AtBasketStop(Step(cell, facing)))) // vor einem Gleis wartet es auf ein Fahrzeug, ehe die Trommel sich hinabwölbt
                {
                    const double most = 0.26;
                    if (dx != 0) nx = cell.X + 0.5 + dx * System.Math.Min((nx - cell.X - 0.5) * dx, most);
                    else nz = cell.Z + 0.5 + dz * System.Math.Min((nz - cell.Z - 0.5) * dz, most);
                }
                if (BeltRest(nx, nz, p.Y, cell.Y) is { } top)
                {
                    var to = new Vec3d(nx, top, nz);
                    if (!e.Body.Collides(_world, to))
                    {
                        e.Body.Position = to;
                        e.Body.Velocity = Vec3d.Zero;
                        e.OnBelt = true;
                    }
                }
                else e.Body.Velocity = new Vec3d(vx, e.Body.Velocity.Y, vz);
            }
            else e.Body.Velocity = new Vec3d(vx, e.Body.Velocity.Y, vz);

            // Vorn angekommen: in einen Behälter oder Lagerzugang davor (gleich hoch oder eins höher) oder hinten in eine Rutsche davor (gleich
            // hoch: ihre Rückwand ist niedriger als der Riemen, der Gegenstand fällt hinein).
            double along = dx != 0 ? (p.X - cell.X - 0.5) * dx : (p.Z - cell.Z - 0.5) * dz;
            if (along < 0.25 || Belt.IsSlope(id)) continue; // Stufe 2: eine Schräge gibt nichts ab, ihre Rolle am Ende tut es
            var front = Step(cell, facing);
            bool delivered = false;
            foreach (var t in new[] { front, front.Offset(0, 1, 0) })
            {
                ushort tid = _world.GetBlock(t);
                if (StorageParts.Base(tid) != BlockIds.StoragePort && ContainerRules.KindOf(tid) == ContainerKind.None && !(t == front && (Chutes.Is(tid) || AtRail(t) || AtBasketStop(t)))) continue;
                var rest = Deliver(t, e.Item, false, cell);
                if (rest.Count == e.Item.Count) continue;
                if (rest.IsEmpty) _entities.Remove(e);
                else e.Item = rest;
                delivered = true;
                break;
            }
            // Schritt 6: vor einem niedrigeren Modell (Greifer, Truhe …) bleibt es am Ende des Riemens liegen, statt über dessen
            // gedachte Blockkante weiterzurutschen; dort holt es etwa der Greifarm ab (Band und Rolle davor sind selbst niedrig, aber gehen weiter)
            ushort fid = _world.GetBlock(front);
            if (!delivered && !e.Removed && BlockRegistry.IsSolid(fid) && !Belt.IsLane(fid) && BlockRegistry.Get(fid).Box.Y1 < 16 && along > 0.5 - EntityManager.ItemHalf - 0.02)
            {
                double stop = 0.5 - EntityManager.ItemHalf - 0.02;
                var here = e.Body.Position;
                e.Body.Position = dx != 0 ? here with { X = cell.X + 0.5 + dx * stop } : here with { Z = cell.Z + 0.5 + dz * stop };
                e.Body.Velocity = dx != 0 ? e.Body.Velocity with { X = 0 } : e.Body.Velocity with { Z = 0 };
            }
        }
    }

    /// <summary>So hoch über der Fläche des Riemens liegt ein Gegenstand höchstens (Blöcke), damit er als aufliegend gilt und mitgesetzt wird.</summary>
    private const double RideBand = 0.04;

    /// <summary>
    /// Auf welcher Höhe ein Gegenstand an der Stelle (<paramref name="x"/>, <paramref name="z"/>) auf dem Riemen aufliegt: das Höchste, was alle Zellen
    /// von Bändern und Rollen, die sein Grundriss berührt (auch die darüber und darunter: die Bahn steigt und fällt), nach derselben Regel wie die Kollision
    /// (<see cref="Belt.SupportHeight"/>) tragen, im Abstand von höchstens 0,3 zu <paramref name="y"/>; null, wenn dort kein Riemen mehr ist.
    /// </summary>
    private double? BeltRest(double x, double z, double y, int cellY)
    {
        const double half = EntityManager.ItemHalf;
        double? best = null;
        for (int cx = (int)System.Math.Floor(x - half); cx <= (int)System.Math.Floor(x + half); cx++)
        for (int cz = (int)System.Math.Floor(z - half); cz <= (int)System.Math.Floor(z + half); cz++)
        foreach (int dy in new[] { 0, -1, 1 })
        {
            var q = new BlockPos(cx, cellY + dy, cz);
            if (!Loaded(q)) continue;
            ushort id = _world.GetBlock(q);
            if (!Belt.IsLane(id) || Belt.SupportHeight(_world, id, q.X, q.Y, q.Z, x - half, z - half, x + half, z + half) is not { } h) continue;
            double top = q.Y + h;
            if (System.Math.Abs(top - y) <= 0.3 && (best is null || top > best)) best = top;
        }
        return best;
    }

    // ---------------- Lagerhaus: Lagerzugang und Lagermelder ----------------

    /// <summary>Jede Sekunde: Lagerzugänge füllen Behälter daneben auf, Lagermelder prüfen ihre Grenze.</summary>
    private void TickWarehouse()
    {
        foreach (var p in _active.ToList())
        {
            ushort id = _world.GetBlock(p);
            ushort b = StorageParts.Base(id);
            if (b == BlockIds.StoragePort) KeepStock(p);
            else if (b is BlockIds.StorageAlarm or BlockIds.StorageAlarmOn) CheckAlarm(p, id);
        }
    }

    private void KeepStock(BlockPos pos)
    {
        if (ContainerAt(pos) is not { Setting: not 0 } port || !ItemRegistry.Exists((ushort)port.Setting)) return;
        ushort item = (ushort)port.Setting;
        StorageNet? net = null;
        ushort self = _world.GetBlock(pos);
        for (int dir = 0; dir < 6; dir++)
        {
            if (StorageParts.Is(self) && StorageParts.Face(self) != dir) continue; // an der Leitung: nur der Behälter vor dem Zugang
            var n = PowerNet.Step(pos, dir);
            ushort nid = _world.GetBlock(n);
            if (BlockRegistry.IsStorageNode(nid) || ContainerRules.KindOf(nid) == ContainerKind.None || ContainerAt(n) is not { } c) continue;
            if (c.Kind == ContainerKind.Hopper && HopperTarget(n, nid) == pos) continue; // liefert ohnehin ins Lager
            int missing = port.Setting2 - c.CountOf(item);
            if (missing <= 0 || !c.CanInsert(new ItemStack(item, 1))) continue;
            net ??= Only(WarehouseAt(pos), p => MachineMayReach(pos, p));
            if (net.TerminalTier < WarehouseTier) return;
            net.Chests.Remove(c); // ein Kühlschrank am Zugang, den auch das Funkbrett findet: nicht aus ihm in ihn selbst
            if (MoveFromStorage(net, item, System.Math.Min(missing, ItemRegistry.MaxStack(item)), c.Insert) > 0) UpdateViewers(c);
        }
    }

    private void CheckAlarm(BlockPos pos, ushort id)
    {
        if (ContainerAt(pos) is not { } c) return;
        bool low = false;
        long have = 0;
        if (c.Setting != 0 && ItemRegistry.Exists((ushort)c.Setting))
        {
            var net = WarehouseAt(pos);
            have = CountIn(net, (ushort)c.Setting);
            low = net.TerminalTier >= WarehouseTier && have < c.Setting2;
        }
        ushort want = low ? BlockIds.StorageAlarmOn : BlockIds.StorageAlarm;
        if (StorageParts.Is(id)) want = StorageParts.With(id, want); // Lagermelder an der Leitung
        if (want == id) return;
        _world.SetByPlayer(pos, want);
        BroadcastBlock(pos, want);
        if (low) Broadcast(ChatKind.System, $"Lagermelder: nur noch {have} × {ItemRegistry.Get((ushort)c.Setting).Name} im Lager (Grenze {c.Setting2}).");
        UpdateViewers(c);
    }

    private string WarehouseText(BlockPos pos)
    {
        var net = WarehouseAt(pos);
        return net.TerminalTier >= WarehouseTier
            ? $"Lagerhaus: {net.Chests.Count - net.Cells.Count} Truhen{(net.Cells.Count > 0 ? $" und {net.Cells.Count} Speicherzellen" : "")} im Lager"
            : "Wartet: kein Lagerhaus im Lager";
    }
}
