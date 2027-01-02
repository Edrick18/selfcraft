using Selfcraft.Core.Audio;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Blöcke mit Inhalt: Feuerstelle, Vorratsgefäß, Öfen. Rechtsklick öffnet sie; Anzünden, Brenngrube und Abstellen stehen in
/// GameServer.Fire.cs.
/// </summary>
public sealed partial class GameServer
{
    private readonly Dictionary<BlockPos, BlockContainer> _containers = new();
    private const double ContainerReach = 8;

    public int ContainerCount => _containers.Count;

    private void LoadContainers(WorldStorage storage)
    {
        foreach (var saved in storage.LoadContainers())
            if (saved.ToContainer() is { } c)
            {
                if (c.Kind == ContainerKind.CellStore) LoadCell(c); // Inhalt einer Speicherzelle (GameServer.Cells.Book.cs)
                else if (c.Kind == Content.PipeIds.CapsuleBox) LoadCapsule(c); // Rohrpost (Content/Pipeline)
                else _containers[c.Pos] = c;
            }
    }

    private List<SavedContainer> SaveContainers() =>
        _containers.Values.Where(c => !c.IsEmpty || c.Kind is ContainerKind.Henbox or ContainerKind.Trough or ContainerKind.LargeTrough or ContainerKind.TreasureChest or ContainerKind.Skep or ContainerKind.Battery or ContainerKind.Climate or Content.GardenIds.WellKind or Content.GardenIds.RainBarrelKind or Content.GardenIds.MailboxKind || c.Lit || c.MeltCopper + c.MeltTin + c.MeltBronze > 0 || c.Setting != 0 || c.Setting2 != 0
                                      || c.Kind == ContainerKind.ControlBox // seine Regel
                                      || c.Kind == ContainerKind.Freezer // auch leer: ihre Kälte
                                      || c.Kind == ContainerKind.Bucket || c.MeltProgress > 0 && c.Kind == ContainerKind.Barrel // der Eimer auch leer: er ist sein eigener Inhalt; Schneewasser
                                      || Bags.Is(c.Kind) // Tasche: ebenso
                                      || c.Text.Length > 0 // Schild
                                      || c.Game is not null // Paket Games
                                      || c.Kind == Content.StudioIds.WorksKind // auch leer: danach zeichnet das Spiel die Presse
                                      || c is { Kind: Content.SteelIds.ConverterKind, Phase: not 0 } // aufgerichtet, auch leer
                                      || c.Kind == Content.KilnIds.FurnaceKind && c.Setting > 0 // Glas im Hafen
                                      || c.Kind is Content.PipeIds.TapBox or Content.PipeIds.SenderBox or Content.PipeIds.ReceiverBox // auch leer: was eingestellt ist
                                      || c is { Kind: ContainerKind.WeaponBench, Setting: not 0 } // auch ohne Teile: der gewählte Bauplan
                                      || c.Temperature > Heat.Ambient + 1 || c.Timer > 0 // Glut hält auch in einem leeren Herd
                                      || c.Memory[0] is not null || c.Memory[1] is not null || c.Spill is not null)
            .Select(SavedContainer.From).Concat(SaveCells()).Concat(SaveCapsules()).ToList();

    /// <summary>Inhalt des Blocks an dieser Stelle; legt ihn bei Bedarf an. Null, wenn dort kein Block mit Inhalt steht.</summary>
    private BlockContainer? ContainerAt(BlockPos pos)
    {
        // Ein nicht geladener Chunk liest sich wie Luft: Der Inhalt bleibt dann, wie er ist (etwa das Nest, das sich eine Henne gemerkt hat)
        if (!_world.IsLoaded(pos.X, pos.Y, pos.Z)) return null;
        ushort block = _world.GetBlock(pos);
        if (Draft.IsStampTop(block)) return ContainerAt(Draft.StampFoot(pos, block)); // Pochwerk: der Trog gehört zur unteren Hälfte
        if (Rolling.IsTop(block)) return ContainerAt(Rolling.Foot(pos, block)); // Walzwerk: ebenso
        if (Hives.IsTop(block)) return Hives.IsMagazine(_world.GetBlock(pos.Offset(0, -1, 0))) ? ContainerAt(pos.Offset(0, -1, 0)) : null; // Magazinbeute: ebenso
        if (MachineTools.Is(block) && !MachineTools.IsMain(block)) return MachineTools.IsMain(_world.GetBlock(MachineTools.Main(pos, block))) ? ContainerAt(MachineTools.Main(pos, block)) : null; // Werkzeugmaschinen: der Teil unten links
        if (Content.Wool.WoolIds.Is(block) && !Content.Wool.WoolIds.IsMain(block)) // Paket Wool: Vorrat und Tuch gehören zum Feld unten links
            return Content.Wool.WoolIds.Main(pos, block) is var spun && Content.Wool.WoolIds.IsMain(_world.GetBlock(spun)) ? ContainerAt(spun) : null;
        if (Steam.IsBoilerRear(block)) return Steam.IsBoilerFront(_world.GetBlock(Steam.BoilerOther(pos, block))) ? ContainerAt(Steam.BoilerOther(pos, block)) : null; // Dampfkessel: gefeuert wird vorn
        if (Steam.IsHammerTop(block)) return Steam.IsHammer(_world.GetBlock(pos.Offset(0, -1, 0))) ? ContainerAt(pos.Offset(0, -1, 0)) : null;
        if (Stowage.IsRight(block)) return Stowage.IsPair(block, _world.GetBlock(Stowage.OtherHalf(pos, block))) ? ContainerAt(Stowage.OtherHalf(pos, block)) : null; // Paket Chests
        if (Content.FurnishIds.IsTroughRight(block)) return Content.FurnishIds.IsTroughPair(block, _world.GetBlock(Content.FurnishIds.TroughOther(pos, block))) ? ContainerAt(Content.FurnishIds.TroughOther(pos, block)) : null; // Paket Furnish
        if (Content.FurnishIds.IsDummyTop(block)) return Content.FurnishIds.IsDummy(_world.GetBlock(pos.Offset(0, -1, 0))) && !Content.FurnishIds.IsDummyTop(_world.GetBlock(pos.Offset(0, -1, 0))) ? ContainerAt(pos.Offset(0, -1, 0)) : null;
        if (Stainless.IsFreezerRight(block)) return Stainless.IsFreezerPair(pos, block, _world.GetBlock(Stainless.FreezerOther(pos, block))) ? ContainerAt(Stainless.FreezerOther(pos, block)) : null;
        if (Stainless.IsTankTop(block)) return Stainless.IsTank(_world.GetBlock(pos.Offset(0, -1, 0))) ? ContainerAt(pos.Offset(0, -1, 0)) : null;
        if (Icebox.IsCabinetTop(block)) return Icebox.IsPair(_world.GetBlock(pos.Offset(0, -1, 0)), block) ? ContainerAt(pos.Offset(0, -1, 0)) : null;
        if (Content.StudioIds.IsWorks(block) && !Content.StudioIds.IsMain(block)) return Content.StudioIds.Main(pos, block) is var table && Content.StudioIds.IsMain(_world.GetBlock(table)) ? ContainerAt(table) : null; // Paket Writing
        if (Content.StudioIds.IsFiller(block)) return Content.StudioIds.WallMain(_world.GetBlock, pos, block) is { } hung ? ContainerAt(hung) : null;
        if (Content.SteelIds.Is(block) && !Content.SteelIds.IsMain(block)) return SteelMain(pos, block) is { } main ? ContainerAt(main) : null; // Paket Steel: Herd, Birne
        if (Content.LeisureIds.IsSnowmanTop(block)) return Content.LeisureIds.IsSnowman(_world.GetBlock(pos.Offset(0, -1, 0))) && !Content.LeisureIds.IsSnowmanTop(_world.GetBlock(pos.Offset(0, -1, 0))) ? ContainerAt(pos.Offset(0, -1, 0)) : null; // Paket Leisure
        if (Content.KilnIds.IsTop(block)) return Content.KilnIds.IsFurnace(_world.GetBlock(pos.Offset(0, -1, 0))) && !Content.KilnIds.IsTop(_world.GetBlock(pos.Offset(0, -1, 0))) ? ContainerAt(pos.Offset(0, -1, 0)) : null; // Paket Kiln: der Ofen brennt unten
        if (RuinChests.Is(block)) return null; // alte Truhe: noch nicht geöffnet, kein Behälter (GameServer.Structures.cs)
        // Steinsarg: Beide Hälften sind ein Behälter, der in der einen liegt (CoffinFurnace.Core)
        if (CoffinFurnace.IsCoffin(block) && CoffinFurnace.Core(_world.GetBlock, pos) is var core && core != pos) return ContainerAt(core);
        var kind = ContainerRules.KindOf(block);
        if (_containers.TryGetValue(pos, out var c))
        {
            if (c.Kind == kind && (!Bags.Is(kind) || c.Setting == Bags.OfBlock(block)!.Id))
            {
                c.Station = Stoves.Of(block); // welcher Herd, für seine Felder und Grenzen
                return c;
            }
            _containers.Remove(pos);
        }
        if (kind == ContainerKind.None) return null;
        c = Bags.OfBlock(block) is { } bag ? new BlockContainer(pos, bag) : new BlockContainer(pos, kind) { Station = Stoves.Of(block) };
        if (kind == ContainerKind.Freezer) c.Temperature = StoreClimate(pos).Temperature; // frisch hingestellt ist sie so warm wie die Luft
        if (kind == ContainerKind.TreasureChest) FillTreasure(c, block); // Paket Furnish
        _containers[pos] = c;
        return c;
    }

    /// <summary>Rechtsklick auf einen Block mit Inhalt.</summary>
    private void UseContainer(PlayerSession s, BlockPos pos)
    {
        WakeRuinChest(pos); // eine alte Truhe wird beim ersten Öffnen gefüllt und zur gewöhnlichen Truhe
        if (ContainerAt(pos) is not { } c || c.Kind == ContainerKind.CastingMold) return;
        if (c.Kind is >= Content.DyeingIds.KettleKind and <= Content.DyeingIds.MouldKind or ContainerKind.PitKiln or ContainerKind.GroundStorage or ContainerKind.FirepitBuild or ContainerKind.FirewoodPile
            or ContainerKind.CharcoalPile or ContainerKind.MoldRack or ContainerKind.BookShelf or ContainerKind.ScrollRack or ContainerKind.BeehiveKiln or ContainerKind.ScrewLift or ContainerKind.Dummy or ContainerKind.Gomoku or ContainerKind.HouseDisplay or Content.PreserveIds.KettleKind or Content.PreserveIds.SeamerKind or Content.GardenIds.GrillKind or Content.GardenIds.RainBarrelKind or Content.GardenIds.WellKind or Content.SteelIds.PuddlingKind or Content.SteelIds.ConverterKind or Content.SteelIds.MoldKind or Content.LeisureIds.TankKind or Content.LeisureIds.SnowmanKind or Content.PantryIds.Kind || c.Kind == Content.GardenIds.MailboxKind && !OwnsMailbox(s, c) || Content.StudioIds.IsKind(c.Kind) || HandFed.Is(c.Kind) || Content.Wool.WoolIds.IsKind(c.Kind) || Content.KilnIds.IsKind(c.Kind) || c.Kind == Content.MusicIds.PlayerKind || Content.GameIds.IsKind(c.Kind)) return; // ohne Fenster, siehe UseFire und UseHandFed
        if (c.Kind == ContainerKind.Coffin && CoffinCovered(c.Pos))
        {
            Reply(s, CoffinInfo(c)); // unter Deckeln kommt man an nichts heran, auch nicht mit bloßem Benutzungsrecht
            return;
        }
        CloseTerminal(s);
        ReturnOldForgeSlots(s, c);
        if (c.Kind == ContainerKind.LargeChest) pos = Stowage.MainHalf(pos, _world.GetBlock(pos)); // Paket Chests: Änderungen gehen an die linke Hälfte
        s.OpenContainer = pos;
        OpenLid(pos, c.Kind); // GameServer.Sound.cs
        ShowMain(s, () => ContainerState(c)); // GameServer.Windows.cs
    }

    private void SetContainerBlock(BlockContainer c, ushort id)
    {
        // Teil 3: angezündet oder ausgegangen bleibt die Maschine so ausgerichtet, wie sie stand
        if (Facings.Has(id)) id = Facings.Make(Facings.Base(id), Facings.Of(_world.GetBlock(c.Pos)));
        _world.SetByPlayer(c.Pos, id);
        BroadcastBlock(c.Pos, id);
    }

    /// <summary>Feuer brennen lassen, braten und brennen. Läuft jeden Takt.</summary>
    private void TickContainers()
    {
        if (_containers.Count == 0) return;
        double dt = _options.FireSpeed / TicksPerSecond;
        bool sendProgress = _workTick % 5 == 0;
        foreach (var c in _containers.Values.ToList())
        {
            bool crucible = Casting.HasCrucible(c.Kind);
            bool cement = c.Kind is ContainerKind.Cementation or ContainerKind.Coffin or ContainerKind.CokeOven or ContainerKind.BlastFurnace or ContainerKind.Finery && (c.Lit || c.Temperature > Heat.Ambient + 1);
            bool embers = c.Kind == ContainerKind.Campfire && c.Timer > 0;
            bool barrel = c.Kind == ContainerKind.Barrel;
            bool oven = c.Kind == ContainerKind.Oven && (c.Lit || c.Temperature > Heat.Ambient);
            bool press = c.Kind == ContainerKind.FruitPress;
            bool still = c.Kind == ContainerKind.Still, saltPan = c.Kind == ContainerKind.SaltPan, kettle = c.Kind == Content.PreserveIds.KettleKind;
            bool skep = c.Kind == ContainerKind.Skep && !_catchingUp && _tickCount % (TicksPerSecond * SkepCheckSeconds) == 0;
            bool stove = c.Kind == ContainerKind.Stove; // auch kalt: Automatik, Dampf und alter Inhalt
            if (!c.Lit && !(crucible && IsWarm(c)) && !cement && !embers && !barrel && !oven && !press && !still && !saltPan && !kettle && !skep && !stove
                || !_world.IsLoaded(c.Pos.X, c.Pos.Y, c.Pos.Z)) continue;
            if (ContainerRules.KindOf(_world.GetBlock(c.Pos)) != c.Kind)
            {
                _containers.Remove(c.Pos);
                continue;
            }
            if (c.Kind == ContainerKind.Stove) c.Station = Stoves.Of(_world.GetBlock(c.Pos));
            bool changed = skep ? TickSkep(c) : saltPan ? TickSaltPan(c, dt) : kettle ? TickCanner(c, dt) : still ? TickStill(c, dt) : press ? TickPress(c) : oven ? TickOven(c, dt) : barrel ? TickBarrel(c) : cement ? c.Kind switch
            {
                ContainerKind.CokeOven => TickCokeOven(c, dt),
                ContainerKind.BlastFurnace => TickBlast(c, dt),
                ContainerKind.Finery => TickFinery(c, dt),
                    ContainerKind.Coffin => TickCoffin(c, dt),
                    _ => TickCementation(c, dt),
            } : c.Kind == ContainerKind.Campfire ? TickCampfire(c, dt) : stove ? TickStove(c, dt) : !c.Lit ? false : c.Kind switch
            {
                ContainerKind.PitKiln => TickKiln(c, dt),
                ContainerKind.BeehiveKiln => TickBeehive(c, dt),
                ContainerKind.FirewoodPile => TickPile(c, dt),
                ContainerKind.Smelter => TickSmelter(c, dt),
                ContainerKind.Bloomery => TickBloomery(c, dt),
                ContainerKind.Forge => TickForge(c, dt),
                ContainerKind.BlastFurnace => TickBlast(c, dt),
                ContainerKind.SteamEngine => !BurnFurnace(c, dt),
                ContainerKind.SteamBoiler => TickBoilerFire(c, dt),
                _ => false,
            };
            // Feuerstelle und Esse: Temperatur des Feuers und Tiegel, auch noch beim Abkühlen
            if (crucible) changed |= TickCrucible(c, dt);
            if (changed || sendProgress) UpdateViewers(c);
        }

        // Wer sich zu weit entfernt hat, dessen Fenster schließt sich.
        if (!_catchingUp && _tickCount % TicksPerSecond == 0)
            foreach (var s in _players.Values)
            {
                if (s.OpenContainer is { } p && ((p.Center - s.Position).Length > ContainerReach || ContainerAt(p) is null || !PlayerMayReach(s, p)))
                    CloseContainer(s);
                else if (s.OpenLoot is { } id && !ReachesLoot(s, id)) CloseContainer(s);
                CheckSides(s); // GameServer.Windows.cs
            }
    }

    /// <summary>Wird ein Block mit Inhalt abgebaut, fällt der Inhalt heraus.</summary>
    private void DropContainerContents(BlockPos pos)
    {
        DropWork(pos);
        if (!_containers.Remove(pos, out var c)) return;
        CloseViewers(pos);
        if (c.Kind == ContainerKind.BreadBoard)
        {
            DropBoard(pos, c);
            return;
        }
        if (c.Kind is ContainerKind.LogHive or ContainerKind.MagazineHive)
        {
            DropHive(pos, c); // GameServer.Hives.cs
            return;
        }
        if (ShroomFarm.IsHost(c.Kind))
        {
            DropShroomFarm(pos, c); // GameServer.ShroomFarm.cs
            return;
        }
        if (c.Kind == ContainerKind.AutoHive)
        {
            _hiveSites.Remove(pos);
            for (int i = 0; i < AutoHives.Combs; i++) c.Slots[i] = ItemStack.Empty; // die Waben gehören zum Gehäuse
        }
        if (c.Kind == ContainerKind.Bucket)
        {
            DropFromBlock(pos, PackBucket(c)); // der Eimer mit allem, was darin ist (GameServer.IceVessels.cs)
            return;
        }
        if (Bags.Is(c.Kind))
        {
            DropFromBlock(pos, PackBag(c)); // die Tasche mit allem, was darin ist (GameServer.Bags.cs)
            foreach (var stack in c.Spill ?? []) DropFromBlock(pos, stack);
            return;
        }
        if (c.Kind == ContainerKind.Coffin) QuenchCoffins(pos); // die andere Hälfte brennt nicht allein weiter
        if (c.Kind == ContainerKind.BeehiveKiln) QuenchKiln(pos); // ohne Tür glühen die Klappen nicht weiter
        if (c.Kind == ContainerKind.CastingMold) DropCast(c); // zuerst: Der Guss fällt heraus, sein Inhalt ist kein Gegenstand
        if (Content.KilnIds.IsKind(c.Kind)) DropKiln(c); // Paket Kiln: zuerst, denn unfertiges Glas springt
        if (Content.GameIds.IsKind(c.Kind)) DropGames(c); // Paket Games
        if (c.Kind == Content.PantryIds.Kind) DropPantry(c); // Paket Pantry: zuerst, halb Geröstetes ist kein Rohkaffee mehr
        foreach (var stack in c.Slots) if (!stack.IsEmpty && !Barrels.IsLiquid(stack.Id)) DropFromBlock(pos, Baking.Taken(stack)); // Flüssigkeit läuft aus
        foreach (var stack in c.Spill ?? []) DropFromBlock(pos, stack);
        if (c.Kind == ContainerKind.Smelter) DropMelt(c);
        if (Content.SteelIds.IsKind(c.Kind)) DropSteel(c); // Paket Steel: was flüssig darin war
        if (Content.LeisureIds.IsKind(c.Kind)) DropLeisure(c); // Paket Leisure: Schneebälle
        if (c.Kind == ContainerKind.Anvil) CloseSmithAt(pos);
    }

    /// <summary>Was der Spieler gerade offen hat: Block mit Inhalt oder Ausbeute eines Kadavers.</summary>
    private BlockContainer? Opened(PlayerSession s)
    {
        if (s.OpenContainer is { } pos) return ContainerAt(pos);
        if (s.OpenLoot is { } id && Holding(id) is { Removed: false, Loot: { } loot }) return loot;
        return null;
    }

    /// <summary>Nach einer Änderung im offenen Fenster: alle, die es offen haben, sehen den neuen Inhalt.</summary>
    private void ContainerChanged(PlayerSession s, BlockContainer c)
    {
        if (LootOwner(s, c) is { Id: < 0 } cargo) LootChanged(cargo); // an Bord (Content/Animals)
        else if (c.Kind is ContainerKind.Carcass or ContainerKind.Cart or ContainerKind.BoatHold or ContainerKind.MineCart or ContainerKind.MineLoco or ContainerKind.SaddleBags)
        {
            if (LootOwner(s, c) is { } e) LootChanged(e);
        }
        else UpdateViewers(c);
    }

    private void ClickContainer(PlayerSession s, BlockContainer c, int slot, int button)
    {
        if (slot >= c.Slots.Length || c.Kind == ContainerKind.Crafter) return; // Fertiger: nur Anzeige
        if (c.Kind == ContainerKind.ArmorStand)
        {
            if (slot == ArmorParts.WholeSlot)
            {
                ClickWholeSlot(s, c);
                return;
            }
            if (StandCovered(s, c, slot)) return; // erst das Äußere abnehmen
        }
        var garen = c.Kind == ContainerKind.Stove ? (c.Slots[Stoves.PotInputA], c.Slots[Stoves.PotInputB]) : default;
        if (button == 2)
        {
            if (c.VesselLocked(slot)) return; // wie beim Klick: ein Gefäß mit Inhalt bleibt im Feuer
            int rest = s.Inventory.AddFromStore(c.Slots[slot]);
            c.Slots[slot] = c.Slots[slot].WithCount(rest);
        }
        else if (!RefusesHot(s, c, s.Cursor)) c.Click(slot, ref s.Cursor, button == 1); // GameServer.MachineTools.cs
        if (c.Kind == ContainerKind.Stove)
        {
            ForgetTaken(c, 0, garen.Item1);
            ForgetTaken(c, 1, garen.Item2);
        }
        ContainerChanged(s, c);
    }

    /// <summary>
    /// Umschalt+Klick im Inventar, während ein Block offen ist: hinein, soweit es passt. Sind mehrere offen, zuerst in den zuletzt angefassten, der Rest in
    /// die anderen.
    /// </summary>
    private bool QuickMoveIntoContainer(PlayerSession s, int slot)
    {
        var open = Windows(s);
        foreach (var c in open)
        {
            if (c.Kind == ContainerKind.Carcass) continue;
            if (c.Kind == ContainerKind.ArmorStand)
            {
                QuickMoveOntoStand(s, c, slot);
                continue;
            }
            var stack = s.Inventory[slot];
            if (stack.IsEmpty || RefusesHot(s, c, stack)) continue;
            s.Inventory.SetSlot(slot, c.Insert(stack));
            ContainerChanged(s, c);
        }
        return open.Count > 0;
    }

    private static void CloseContainer(PlayerSession s)
    {
        if (s.OpenContainer is null && s.OpenLoot is null) return;
        s.OpenContainer = null;
        s.OpenLoot = null;
        s.Conn.Send(ContainerMsg.Closed);
    }

    private ContainerMsg ContainerState(BlockContainer c) => new(
        c.Kind, c.Pos, (ItemStack[])c.Slots.Clone(), c.Lit,
        c.BurnTotal > 0 ? (float)System.Math.Clamp(c.BurnLeft / c.BurnTotal, 0, 1) : 0,
        (float)System.Math.Clamp(ShownProgress(c), 0, 1), PipeLabel(c), ContainerInfo(c), c.Setting, c.Setting2, ContainerGaugesOf(c));

    private void SendContainer(PlayerSession s, BlockContainer c) => s.Conn.Send(ContainerState(c));

    private void UpdateViewers(BlockContainer c)
    {
        if (CellsTouched(c)) return;
        c.TakeUpSpill();
        if (_timeRate > 1) { _lateViewers.Add(c.Pos); return; } // im Zeitraffer gebündelt (SendLate)
        ContainerMsg? msg = null;
        foreach (var s in _players.Values)
        {
            if (s.OpenContainer == c.Pos) s.Conn.Send(msg ??= ContainerState(c));
            UpdateSides(s, c.Pos, () => msg ??= ContainerState(c));
        }
    }
}
