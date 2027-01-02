using Selfcraft.Core.Audio;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Paket Pantry: Geräte für Kaffee, Kakao, Zucker und Essig setzen, abbauen, bedienen, laufen lassen und zeigen. Was in einem Gerät ist, steht als dieselbe gepackte Zahl
/// in <see cref="BlockContainer.Setting"/>, die auch das Bild trägt (<see cref="PantryLook"/>); Sekunden und Stunden zählt <see cref="BlockContainer.Progress"/>,
/// <see cref="BlockContainer.Timer"/> ist die Spielstunde, bis zu der gerechnet ist, <see cref="BlockContainer.MeltTin"/> merkt sich das Gerät (Nummer + 1). So holen Gärkiste, Formen und Essigtopf nach, was in einem entladenen Chunk verging.
/// Pflanzen: GameServer.Pantry.Plants.cs, Becher und Schmelzen: GameServer.Pantry.Cups.cs.
/// </summary>
public sealed partial class GameServer
{
    // ---------------- Setzen und Abbauen ----------------

    /// <summary>Hält das Gerät hier? Kessel, Pfanne und Espressokocher auch auf Feuerstelle und Herd, alles andere auf festem Boden.</summary>
    private bool PantryHolds(BlockPos pos, ushort id)
    {
        var below = pos.Offset(0, -1, 0);
        ushort under = _world.GetBlock(below);
        return PantryIds.IsPlant(id) ? Soil.CanPlant(under) : Chiseled.Supports(_world, below) || PantryIds.IsCooker(id) && StillStand.Carries(id, under);
    }

    private ushort? PantryPlaceFor(PlayerSession s, BlockPos pos, ushort item, out string refusal)
    {
        refusal = PantryIds.IsPlant(item) ? "Das wächst nur auf Erde." : "Hier steht es nicht fest.";
        if (!PantryHolds(pos, item)) return null;
        return PantryIds.IsGear(item) ? (ushort)(PantryIds.FacingBase(item) + Doors.FacingFromYaw(s.Yaw)) : item;
    }

    /// <summary>Das Gerät steht: Was in der Hand darin war, ist wieder darin.</summary>
    private void PantryPlaced(BlockPos pos, ushort id, ItemStack stack)
    {
        if (!PantryIds.IsGear(id) || ContainerAt(pos) is not { } c) return;
        c.Timer = GameHours;
        if (PantryIds.Is(id, PantryGear.Kettle))
        {
            var (liters, until) = PantryRules.KettleOf(stack.Extra);
            c.Setting = System.Math.Min(liters, PantryRules.KettleLiters);
            double left = until - GameHours * 60;
            c.Temperature = c.Setting > 0 && left > 0 ? PantryRules.WarmFrom + (100 - PantryRules.WarmFrom) * System.Math.Min(1, left / PantryRules.HotMinutes) : 0;
        }
        else if (PantryIds.IsPortable(id))
        {
            c.Setting = stack.Extra & 0x7FFFFFF;
            if (PantryIds.IsFullMold(id))
            {
                c.Setting = stack.Extra & MoldBits;
                c.Progress = MoldLook.Of(c.Setting).Firm / (double)MoldLook.Done * MoldHours(id);
            }
        }
        ShowNow(c, PantryDisplay(c));
    }

    /// <summary>So viele Bits braucht <see cref="MoldLook"/>; darüber zählt eine Form im Kühlschrank ihre Minuten.</summary>
    private const int MoldBits = 0x7FF;

    private static double MoldHours(ushort mold) => PantryIds.Is(mold, PantryGear.LoafMoldFull) ? PantryRules.LoafHours : PantryRules.SetHours;

    /// <summary>Das Gerät als Gegenstand mit dem, was darin ist.</summary>
    private ItemStack PackPantry(BlockContainer c, ushort block)
    {
        ushort item = PantryIds.FacingBase(block);
        if (!PantryIds.Is(block, PantryGear.Kettle)) return new ItemStack(item, 1, 0, c.Setting);
        int until = c.Setting > 0 && c.Temperature > PantryRules.WarmFrom ? (int)(GameHours * 60 + (c.Temperature - PantryRules.WarmFrom) / (100 - PantryRules.WarmFrom) * PantryRules.HotMinutes) : 0;
        return new ItemStack(item, 1, 0, c.Setting == 0 ? 0 : PantryRules.PackKettle(c.Setting, until));
    }

    /// <summary>Beim Abbau: Pulver, Bohnen, Früchte und Zutaten fallen heraus, Flüssiges läuft aus, eine gefüllte Form fällt als Ganzes.</summary>
    private void DropPantry(BlockContainer c)
    {
        if (c.MeltTin <= 0) return; // das Kaffeegedeck: Was eingeschenkt war, ist verschüttet
        ushort block = PantryIds.Make((PantryGear)(c.MeltTin - 1));
        void Drop(ushort id, int n) { if (n > 0) DropFromBlock(c.Pos, new ItemStack(id, n)); }
        switch (PantryIds.GearOf(block))
        {
            case PantryGear.Jug or PantryGear.Moka or PantryGear.Brewer or PantryGear.BrewerOn:
                var b = BrewLook.Of(c.Setting);
                Drop((ushort)(PantryIds.GroundLight + b.PowderSort), b.Powder);
                Drop(PantryIds.Grounds, b.Grounds);
                break;
            case PantryGear.RoastPan or PantryGear.Drum or PantryGear.DrumLit when !c.Slots[0].IsEmpty:
                Drop(PantryRules.Roasted(c.Slots[0].Id, PantryRules.RoastStage(c.Progress, PantryIds.IsDrum(block))), c.Slots[0].Count);
                c.Slots[0] = ItemStack.Empty;
                break;
            case PantryGear.FermentBox when c.Setting > 0:
                if (FermentLook.Of(c.Setting).Stage >= FermentLook.Done) Drop(PantryIds.Fermented, FermentLook.Of(c.Setting).Pods * PantryRules.BeansPerPod);
                else Drop(PantryIds.Pod, FermentLook.Of(c.Setting).Pods);
                break;
            case PantryGear.Cauldron:
                var k = CauldronLook.Of(c.Setting);
                if (k.Stuff == CauldronStuff.None) Drop(PantryIds.CocoaMass, k.Mass);
                Drop(PantryIds.Sugar, k.Sugar);
                break;
            case PantryGear.BarMoldFull or PantryGear.PralineMoldFull or PantryGear.LoafMoldFull:
                DropFromBlock(c.Pos, PackPantry(c, block));
                break;
        }
        c.Setting = 0;
    }

    /// <summary>Nach dem Abbau: Steht darauf noch ein Kessel, der nur auf der Feuerstelle Halt hatte? Und Pflanzen gehen als Ganzes.</summary>
    private void RemovePantryPartner(BlockPos pos, ushort removed)
    {
        if (PantryIds.IsPlant(removed)) RemovePantryPlant(pos, removed);
        DropPantryAbove(pos);
    }

    private void DropPantryAbove(BlockPos gone)
    {
        var above = gone.Offset(0, 1, 0);
        ushort id = _world.GetBlock(above);
        if (PantryIds.IsPlant(id) && id != PantryIds.CocoaLeaves)
        {
            if (!Soil.CanPlant(_world.GetBlock(gone)) && !PantryIds.IsPlant(_world.GetBlock(gone))) { SetSteel(above, BlockIds.Air); RemovePantryPlant(above, id); }
            return;
        }
        if (!PantryIds.IsGear(id) || PantryHolds(above, id)) return;
        DropContainerContents(above);
        SetSteel(above, BlockIds.Air);
        if (BlockRegistry.Get(id).Drop is var drop and not 0) DropFromBlock(above, new ItemStack(drop, 1));
    }

    // ---------------- Anzünden ----------------

    private void IgniteDrum(PlayerSession s, BlockPos pos, ushort block)
    {
        if (ContainerAt(pos) is not { } c || !PantryIds.Is(block, PantryGear.Drum)) return;
        if (c.BurnLeft <= 0) { Reply(s, "In der Wanne unter der Trommel liegt kein Brennstoff."); return; }
        SetContainerBlock(c, (ushort)(block + 4));
        ShowNow(c, PantryDisplay(c));
    }

    // ---------------- Rechtsklick ----------------

    /// <summary>Aus <see cref="PantryPack.UseBlock"/>.</summary>
    internal bool PantryUse(int player, BlockPos pos, ushort block, bool sneak)
    {
        if (PlayerById(player) is not { } s) return false;
        var held = s.Inventory.SelectedStack;
        ushort hand = held.IsEmpty ? (ushort)0 : held.Id;
        if (PantryRules.Job(block, hand, sneak) is null) return !sneak && PantryIds.IsGear(block) && ContainerAt(pos) is { } seen && TellPantry(s, seen); // kein Fenster, nur der Stand
        if (PantryRules.Plants(hand) is { } plant && Soil.CanPlant(block)) return PlantPantry(s, pos, plant);
        if (PantryIds.IsPlant(block)) return HarvestPantry(s, pos, block);
        if (ContainerAt(pos) is not { } c) return true;
        if (PantryIds.IsCupSet(block)) UseCupSet(s, c, held);
        else if (sneak && PantryIds.IsPortable(block)) TakePantry(s, c, block);
        else
            switch (PantryIds.GearOf(block))
            {
                case PantryGear.Kettle: UseKettle(s, c, held); break;
                case PantryGear.RoastPan or PantryGear.Drum or PantryGear.DrumLit: UseRoaster(s, c, block, held, sneak); break;
                case PantryGear.Jug or PantryGear.Moka or PantryGear.Brewer or PantryGear.BrewerOn: UseBrewing(s, c, block, held); break;
                case PantryGear.FermentBox: UseFermentBox(s, c, held); break;
                case PantryGear.Cauldron: UseCauldron(s, c, held, sneak); break;
                case PantryGear.VinegarCrock: UseVinegarCrock(s, c, held); break;
                default: UseMold(s, c, block, held); break;
            }
        SendInventory(s);
        if (ContainerAt(pos) is { Kind: PantryIds.Kind } now) ShowNow(now, PantryDisplay(now));
        return true;
    }

    /// <summary>So viele Stück auf einmal: alles, was passt, mit Strg eines.</summary>
    private static int Pieces(PlayerSession s, int held, int room) => System.Math.Min(s.UseMany ? 1 : held, room);

    private bool TellPantry(PlayerSession s, BlockContainer c) => Reply(s, $"{ItemRegistry.Get(PantryIds.ItemOf(_world.GetBlock(c.Pos))).Name}: {PantryLook.Describe(_world.GetBlock(c.Pos), PantryShown(c)) ?? "Leer"}.");

    private void TakePantry(PlayerSession s, BlockContainer c, ushort block)
    {
        var item = PackPantry(c, block);
        _containers.Remove(c.Pos); // damit beim Entfernen nichts herausfällt
        SetSteel(c.Pos, BlockIds.Air);
        GiveOrDrop(s, item, c.Pos.Center, send: false);
        EmitPut(item.Id, c.Pos.Center, taken: true);
    }

    private void UseKettle(PlayerSession s, BlockContainer c, ItemStack held)
    {
        if (held.Id == ItemIds.BucketWater)
        {
            if (Larder.IsSeaWater(held)) { Reply(s, "Mit Meerwasser schmeckt kein Kaffee."); return; }
            int had = Barrels.LitersIn(held), pour = System.Math.Min(System.Math.Min(had, LitersPerClick(s)), PantryRules.KettleLiters - c.Setting);
            if (pour <= 0) { Reply(s, "Der Wasserkessel ist voll."); return; }
            double was = c.Temperature <= 0 ? 15 : c.Temperature;
            c.Temperature = (was * c.Setting + 15 * pour) / (c.Setting + pour);
            c.Setting += pour;
            SwapOneHeld(s, Barrels.Left(held, had - pour));
            EmitSound(Sound.Pour, c.Pos.Center, 0.9f, 1.15f);
        }
        else if (held.Id == ItemIds.Bucket)
        {
            if (c.Setting == 0) { Reply(s, "Der Wasserkessel ist leer."); return; }
            SwapOneHeld(s, Barrels.Bucket(ItemIds.WaterLiquid, c.Setting));
            (c.Setting, c.Temperature) = (0, 0);
            EmitSound(Sound.BucketFill, c.Pos.Center, 0.8f, 1.2f);
        }
        else TellPantry(s, c);
    }

    // ---------------- Rösten ----------------

    private void UseRoaster(PlayerSession s, BlockContainer c, ushort block, ItemStack held, bool sneak)
    {
        bool drum = PantryIds.IsDrum(block);
        var beans = c.Slots[0];
        int stage = beans.IsEmpty ? 0 : PantryRules.RoastStage(c.Progress, drum), room = drum ? PantryRules.DrumRoom : PantryRules.PanRoom;
        if (PantryRules.IsRoastable(held.Id))
        {
            if (!beans.IsEmpty && (beans.Id != held.Id || stage > 0)) { Reply(s, "Erst das Geröstete herausnehmen."); return; }
            int put = Pieces(s, held.Count, room - (beans.IsEmpty ? 0 : beans.Count));
            if (put <= 0) { Reply(s, drum ? "Die Trommel ist voll." : "Die Pfanne ist voll."); return; }
            int had = beans.IsEmpty ? 0 : beans.Count;
            c.Progress = c.Progress * had / (had + put); // die kalten Bohnen halten die warmen auf
            c.Slots[0] = held.WithCount(had + put);
            TakeHeld(s, put);
            EmitSound(Sound.PlaceGravel, c.Pos.Center, 0.6f, 1.5f);
            return;
        }
        if (drum && PantryRules.FeedsDrum(held.Id))
        {
            double each = FireRules.FuelSeconds(held.Id);
            int put = Pieces(s, held.Count, (int)System.Math.Ceiling((PantryRules.DrumFuelRoom - c.BurnLeft) / each));
            if (put <= 0) { Reply(s, "Die Wanne ist voll."); return; }
            c.BurnLeft += put * each;
            TakeHeld(s, put);
            EmitPut(held.Id, c.Pos.Center);
            return;
        }
        if (!held.IsEmpty) return;
        if (PantryIds.Is(block, PantryGear.DrumLit) && !sneak && !beans.IsEmpty) return; // drehen: HandleGrind
        if (beans.IsEmpty) { TellPantry(s, c); return; }
        var done = new ItemStack(PantryRules.Roasted(beans.Id, stage), beans.Count, stage == 0 ? beans.Data : 0);
        c.Slots[0] = ItemStack.Empty;
        c.Progress = 0;
        GiveOrDrop(s, done, c.Pos.Center, send: false);
        EmitPut(done.Id, c.Pos.Center, taken: true);
    }

    // ---------------- Brühen ----------------

    private void UseBrewing(PlayerSession s, BlockContainer c, ushort block, ItemStack held)
    {
        var gear = PantryIds.GearOf(block);
        var b = BrewLook.Of(c.Setting);
        int most = PantryRules.CupsOf(gear);
        if (PantryIds.IsGround(held.Id))
        {
            int sort = PantryRules.SortOf(held.Id);
            if (b.Grounds > 0) { Reply(s, "Im Sieb steckt noch alter Kaffeesatz. Mit leerer Hand ausklopfen."); return; }
            if (b.Powder > 0 && b.PowderSort != sort || b.Cups > 0 && b.Sort != sort && gear != PantryGear.Moka || b.Cups > 0 && b.Sort == PantryRules.WithMilk) { Reply(s, "Darin ist schon anderer Kaffee."); return; }
            int put = Pieces(s, held.Count, most - b.Powder - b.Cups);
            if (put <= 0) { Reply(s, b.Cups > 0 ? "Erst ausschenken." : "Das Sieb ist voll."); return; }
            b = b with { Powder = b.Powder + put, PowderSort = sort };
            TakeHeld(s, put);
            EmitSound(Sound.PlaceSand, c.Pos.Center, 0.5f, 1.5f);
        }
        else if (gear == PantryGear.Jug && PantryIds.Is(held.Id, PantryGear.Kettle))
        {
            var (liters, until) = PantryRules.KettleOf(held.Extra);
            if (liters == 0) { Reply(s, "Der Wasserkessel ist leer."); return; }
            if (until <= GameHours * 60) { Reply(s, "Das Wasser ist nicht mehr heiß genug."); return; }
            if (b.Powder == 0) { Reply(s, "Erst Kaffeepulver in den Filter geben."); return; }
            int pour = System.Math.Min(liters, b.Powder - b.Water);
            if (pour <= 0) { Reply(s, "Der Filter steht schon voll Wasser."); return; }
            b = b with { Water = b.Water + pour, Runs = true };
            s.Inventory.SetSlot(s.Inventory.Selected, held with { Extra = liters == pour ? 0 : PantryRules.PackKettle(liters - pour, until) });
            EmitSound(Sound.Pour, c.Pos.Center, 0.8f, 1.35f);
        }
        else if (held.Id == ItemIds.BucketWater)
        {
            if (Larder.IsSeaWater(held)) { Reply(s, "Mit Meerwasser schmeckt kein Kaffee."); return; }
            int had = Barrels.LitersIn(held), pour = System.Math.Min(System.Math.Min(had, LitersPerClick(s)), most - b.Water - b.Cups);
            if (pour <= 0) { Reply(s, b.Cups > 0 ? "Erst ausschenken." : "Mehr Wasser passt nicht hinein."); return; }
            b = b with { Water = b.Water + pour };
            SwapOneHeld(s, Barrels.Left(held, had - pour));
            EmitSound(Sound.Pour, c.Pos.Center, 0.8f, 1.2f);
        }
        else if (held.Id == ItemIds.BucketMilk)
        {
            if (b.Cups == 0 || b.Runs) { Reply(s, "Erst brühen, dann die Milch."); return; }
            if (b.Sort == PantryRules.WithMilk) { Reply(s, "Da ist schon Milch darin."); return; }
            b = b with { Sort = PantryRules.WithMilk };
            SwapOneHeld(s, Barrels.Left(held, Barrels.LitersIn(held) - 1));
            EmitSound(Sound.Pour, c.Pos.Center, 0.7f, 1.3f);
        }
        else if (held.Id == ItemIds.Cup)
        {
            if (b.Cups == 0) { Reply(s, b.Runs ? "Er ist noch nicht durch." : "Darin ist kein Kaffee."); return; }
            SwapOneHeld(s, new ItemStack(PantryRules.CupFrom(gear, b.Sort), 1));
            b = b with { Cups = b.Cups - 1, Sort = b.Cups == 1 ? 0 : b.Sort };
            EmitSound(Sound.Pour, c.Pos.Center, 0.6f, 1.5f);
        }
        else if (PantryIds.IsBrewer(block) && b.Grounds == 0)
        {
            bool on = gear == PantryGear.Brewer;
            if (on && (b.Water == 0 || b.Powder == 0)) { TellPantry(s, c); return; }
            SetContainerBlock(c, (ushort)(block + (on ? 4 : -4)));
            if (!on) b = b with { Runs = false };
            EmitSound(Sound.SwitchClick, c.Pos.Center, 0.7f, on ? 1.05f : 0.92f);
        }
        else if (b.Grounds > 0 && !b.Runs)
        {
            GiveOrDrop(s, new ItemStack(PantryIds.Grounds, b.Grounds), c.Pos.Center, send: false);
            b = b with { Grounds = 0 };
            EmitSound(Sound.PlaceDirt, c.Pos.Center, 0.6f, 1.3f);
        }
        else { TellPantry(s, c); return; }
        c.Setting = b.Pack();
    }

    /// <summary>Becher für Becher: Wasser und Pulver werden zu Kaffee und Satz.</summary>
    private void RunBrewing(BlockContainer c, PantryGear gear, bool heat, double dt)
    {
        var b = BrewLook.Of(c.Setting);
        bool runs = heat && b.Water > 0 && b.Powder > 0 && b.Cups < PantryRules.CupsOf(gear);
        if (runs)
        {
            c.Progress += dt;
            double each = PantryRules.SecondsPerCup(gear);
            while (c.Progress >= each && b.Water > 0 && b.Powder > 0)
            {
                c.Progress -= each;
                b = b with { Cups = b.Cups + 1, Sort = b.Cups == 0 ? b.PowderSort : b.Sort, Water = b.Water - 1, Powder = b.Powder - 1, Grounds = b.Grounds + 1 };
                if (b.Water == 0 || b.Powder == 0) EmitSound(Sound.Pour, c.Pos.Center, 0.5f, 1.6f); // der letzte Rest läuft durch
            }
            runs = b.Water > 0 && b.Powder > 0;
        }
        if (!runs) c.Progress = 0;
        c.Setting = (b with { Runs = runs }).Pack();
    }

    // ---------------- Gärkiste ----------------

    private void UseFermentBox(PlayerSession s, BlockContainer c, ItemStack held)
    {
        var f = FermentLook.Of(c.Setting);
        if (held.Id == PantryIds.Pod)
        {
            if (f.Stage > 0) { Reply(s, "Was darin ist, gärt schon. Neue Früchte erst danach."); return; }
            int put = Pieces(s, held.Count, PantryRules.BoxPods - f.Pods);
            if (put <= 0) { Reply(s, "Die Gärkiste ist voll."); return; }
            c.Progress = c.Progress * f.Pods / (f.Pods + put);
            c.Progress2 = c.Progress;
            c.Timer = GameHours;
            c.Setting = (f with { Pods = f.Pods + put }).Pack();
            TakeHeld(s, put);
            EmitSound(Sound.BreakWood, c.Pos.Center, 0.5f, 1.3f);
        }
        else if (f.Pods > 0 && f.Stage >= FermentLook.Done)
        {
            GiveOrDrop(s, new ItemStack(PantryIds.Fermented, f.Pods * PantryRules.BeansPerPod), c.Pos.Center, send: false);
            (c.Setting, c.Progress, c.Progress2) = (0, 0, 0);
            EmitPut(PantryIds.Fermented, c.Pos.Center, taken: true);
        }
        else if (f.Turn)
        {
            c.Progress += PantryRules.TurnGains;
            c.Progress2 = 0;
            c.Setting = Fermented(f, c).Pack();
            EmitSound(Sound.PlaceLeaves, c.Pos.Center, 0.9f, 0.8f);
            Reply(s, "Du wendest die Bohnen. Mit Luft geht es schneller.");
        }
        else TellPantry(s, c);
    }

    private static FermentLook Fermented(FermentLook f, BlockContainer c) => f.Pods == 0 ? default : f with
    {
        Stage = System.Math.Min(FermentLook.Done, (int)(c.Progress / PantryRules.FermentHours * FermentLook.Done)), Turn = c.Progress < PantryRules.FermentHours && c.Progress2 >= PantryRules.TurnFrom,
    };

    // ---------------- Kupferkessel ----------------

    private void UseCauldron(PlayerSession s, BlockContainer c, ItemStack held, bool sneak)
    {
        var k = CauldronLook.Of(c.Setting);
        bool raw = k.Stuff == CauldronStuff.None, bare = raw && k.Mass == 0 && k.Sugar == 0 && k.Milk == 0 && k.Flavor == 0;
        if (sneak)
        {
            if (!raw || k.Mass + k.Sugar + k.Flavor == 0) { TellPantry(s, c); return; }
            if (k.Mass > 0) GiveOrDrop(s, new ItemStack(PantryIds.CocoaMass, k.Mass), c.Pos.Center, send: false);
            if (k.Sugar > 0) GiveOrDrop(s, new ItemStack(PantryIds.Sugar, k.Sugar), c.Pos.Center, send: false);
            if (!c.Slots[0].IsEmpty) GiveOrDrop(s, c.Slots[0], c.Pos.Center, send: false);
            c.Slots[0] = ItemStack.Empty;
            c.Progress = 0;
            k = k with { Mass = 0, Sugar = 0, Flavor = 0, Part = 0 };
            EmitPut(PantryIds.Sugar, c.Pos.Center, taken: true);
        }
        else if (held.Id is PantryIds.BucketSap or PantryIds.BucketSyrup)
        {
            var stuff = held.Id == PantryIds.BucketSap ? CauldronStuff.Sap : CauldronStuff.Syrup;
            if (!bare && k.Stuff != stuff) { Reply(s, "Erst muss der Kupferkessel leer sein."); return; }
            int had = Barrels.LitersIn(held), most = (stuff == CauldronStuff.Sap ? PantryRules.SapPerBatch : PantryRules.SyrupPerBatch) * PantryRules.CauldronBatches;
            int pour = System.Math.Min(System.Math.Min(had, LitersPerClick(s)), most - k.Amount);
            if (pour <= 0) { Reply(s, "Der Kupferkessel ist voll."); return; }
            k = k with { Stuff = stuff, Amount = k.Amount + pour };
            SwapOneHeld(s, Barrels.Left(held, had - pour));
            EmitSound(Sound.HoneyRun, c.Pos.Center, 0.9f, stuff == CauldronStuff.Sap ? 1.4f : 1);
        }
        else if (held.Id == ItemIds.BucketMilk)
        {
            if (!raw || k.Flavor != 0) { Reply(s, "Dazu passt keine Milch."); return; }
            int had = Barrels.LitersIn(held), pour = System.Math.Min(System.Math.Min(had, LitersPerClick(s)), (k.Mass > 0 ? System.Math.Min(k.Mass, PantryRules.MilkRoom) : PantryRules.MilkRoom) - k.Milk);
            if (pour <= 0) { Reply(s, "Mehr Milch braucht es dafür nicht."); return; }
            k = k with { Milk = k.Milk + pour };
            SwapOneHeld(s, Barrels.Left(held, had - pour));
            EmitSound(Sound.Pour, c.Pos.Center);
        }
        else if (held.Id is PantryIds.CocoaMass or PantryIds.Sugar)
        {
            bool sugar = held.Id == PantryIds.Sugar;
            if (!raw || k.Flavor != 0) { Reply(s, k.Flavor != 0 ? "Die Zutaten sind schon abgemessen." : "Erst muss der Kupferkessel leer sein."); return; }
            int put = Pieces(s, held.Count, sugar ? PantryRules.SugarRoom - k.Sugar : PantryRules.MassRoom - k.Mass);
            if (put <= 0) { Reply(s, "Davon passt nicht mehr hinein."); return; }
            k = sugar ? k with { Sugar = k.Sugar + put } : k with { Mass = k.Mass + put };
            c.Progress = 0;
            TakeHeld(s, put);
            EmitSound(sugar ? Sound.PlaceSand : Sound.PlaceGravel, c.Pos.Center, 0.6f, 1.4f);
        }
        else if (held.Id is PantryIds.MoltenDark or PantryIds.MoltenMilk) // in der Sonne geschmolzene Tafeln: wieder in Form bringen
        {
            var stuff = held.Id == PantryIds.MoltenDark ? CauldronStuff.Dark : CauldronStuff.Milk;
            if (!bare && k.Stuff != stuff) { Reply(s, "Erst muss der Kupferkessel leer sein."); return; }
            if (held.Count < PantryRules.BarsPerPortion) { Reply(s, $"Für eine Form braucht es {PantryRules.BarsPerPortion} davon."); return; }
            if (k.Amount >= PantryRules.CauldronBatches) { Reply(s, "Der Kupferkessel ist voll."); return; }
            k = k with { Stuff = stuff, Amount = k.Amount + 1 };
            TakeHeld(s, PantryRules.BarsPerPortion);
            EmitSound(Sound.HoneyRun, c.Pos.Center, 0.7f, 1.2f);
        }
        else if (PantryRules.CandyOf(held.Id) is { } candy)
        {
            if (!raw || k.Mass > 0 || k.Milk > 0 || k.Flavor > 0) { Reply(s, k.Mass > 0 ? "Nüsse, Obst und Karamell kommen erst in die Form." : "Das gehört nicht dazu."); return; }
            if (k.Sugar < PantryRules.SugarPerCandy) { Reply(s, $"Erst Zucker hinein, {PantryRules.SugarPerCandy} je Form."); return; }
            int need = k.Sugar / PantryRules.SugarPerCandy;
            if (held.Count < need) { Reply(s, $"Für {k.Sugar} Zucker braucht es {need} davon."); return; }
            c.Slots[0] = held.WithCount(need);
            TakeHeld(s, need);
            c.Progress = 0;
            if (k.Sugar % PantryRules.SugarPerCandy is var over and > 0) GiveOrDrop(s, new ItemStack(PantryIds.Sugar, over), c.Pos.Center, send: false);
            k = k with { Flavor = candy - CauldronStuff.Caramel + 1, Sugar = need * PantryRules.SugarPerCandy };
            EmitPut(held.Id, c.Pos.Center);
        }
        else if (held.Id == ItemIds.Cup)
        {
            if (k.Stuff != CauldronStuff.Drink) { Reply(s, "Das ist nichts zum Trinken."); return; }
            SwapOneHeld(s, new ItemStack(PantryIds.CupChocolate, 1));
            k = Less(k, 1);
            EmitSound(Sound.Pour, c.Pos.Center, 0.6f, 1.3f);
        }
        else if (held.Id == ItemIds.Bucket)
        {
            ushort liquid = k.Stuff switch { CauldronStuff.Sap => PantryIds.SapLiquid, CauldronStuff.Syrup => PantryIds.SyrupLiquid, CauldronStuff.None when k.Milk > 0 => ItemIds.MilkLiquid, _ => 0 };
            if (liquid == 0) { Reply(s, bare ? "Der Kupferkessel ist leer." : "Das lässt sich nicht schöpfen."); return; }
            int take = System.Math.Min(LitersPerClick(s), liquid == ItemIds.MilkLiquid ? k.Milk : k.Amount);
            SwapOneHeld(s, Barrels.Bucket(liquid, take));
            k = liquid == ItemIds.MilkLiquid ? k with { Milk = k.Milk - take } : Less(k, take);
            if (k.Stuff == CauldronStuff.None) c.Progress = 0;
            EmitSound(Sound.BucketFill, c.Pos.Center, 0.8f, 0.9f);
        }
        else if (PantryIds.IsMold(held.Id))
        {
            var mold = PantryIds.GearOf(held.Id);
            if (raw || k.Stuff is CauldronStuff.Sap or CauldronStuff.Syrup or CauldronStuff.Charred or CauldronStuff.Drink) { Reply(s, "Zum Ausgießen ist noch nichts fertig."); return; }
            if (!PantryRules.Fits(mold, k.Stuff)) { Reply(s, k.Stuff == CauldronStuff.Massecuite ? "Zuckermasse kommt in die Zuckerhutform." : k.Stuff >= CauldronStuff.Caramel ? "Bonbons gießt man in die Pralinenform." : "Schokolade kommt in die Tafel- oder Pralinenform."); return; }
            int melt = MoldLook.Of(held.Extra).Molasses;
            SwapOneHeld(s, new ItemStack(PantryIds.MoldWith(held.Id, true), 1, 0, new MoldLook(PantryRules.MoldSort(k.Stuff), 0, 0, melt).Pack()));
            k = Less(k, 1);
            if (k.Stuff == CauldronStuff.None) c.Progress = 0;
            EmitSound(Sound.HoneyRun, c.Pos.Center, 0.8f, 1.1f);
        }
        else if (k.Stuff == CauldronStuff.Charred)
        {
            k = k with { Stuff = CauldronStuff.None, Amount = 0 };
            c.Progress = 0;
            EmitSound(Sound.SaltScrape, c.Pos.Center);
            Reply(s, "Du kratzt den verbrannten Zucker heraus.");
        }
        else { if (!PantryRules.Cranks(_world.GetBlock(c.Pos), PantryShown(c))) TellPantry(s, c); return; }
        c.Setting = k.Pack();
    }

    private static CauldronLook Less(CauldronLook k, int n) => k.Amount > n ? k with { Amount = k.Amount - n } : k with { Stuff = CauldronStuff.None, Amount = 0, Part = 0 };

    /// <summary>Saft wird Sirup, Sirup Zuckermasse, vergessene Zuckermasse brennt an; Schokolade wird beim Rühren glatt, Bonbonmasse schmilzt von selbst.</summary>
    private void TickCauldron(BlockContainer c, double dt, bool stirred)
    {
        var k = CauldronLook.Of(c.Setting);
        bool fire = FireUnder(c.Pos);
        double need = 0;
        switch (k.Stuff)
        {
            case CauldronStuff.None:
                var (makes, portions, _) = PantryCook.Evaluate(k.Mass, k.Sugar, k.Milk, k.Flavor);
                if (makes == CauldronStuff.None) { c.Progress = 0; break; }
                need = PantryRules.Stirred(makes) ? PantryRules.StirSeconds : PantryRules.CandySeconds;
                if (fire && (stirred || !PantryRules.Stirred(makes))) c.Progress += dt;
                if (c.Progress < need) break;
                c.Slots[0] = ItemStack.Empty;
                k = k with { Stuff = makes, Amount = portions, Mass = 0, Flavor = 0, Sugar = k.Sugar - PantryCook.SugarFor(makes, portions), Milk = k.Milk - PantryCook.MilkFor(makes, portions) };
                c.Progress = 0;
                break;
            case CauldronStuff.Sap when k.Amount >= PantryRules.SapPerBatch:
                need = PantryRules.SyrupSeconds * k.Amount / PantryRules.SapPerBatch;
                if (fire) c.Progress += dt;
                if (c.Progress < need) break;
                k = k with { Stuff = CauldronStuff.Syrup, Amount = k.Amount * PantryRules.SyrupPerBatch / PantryRules.SapPerBatch };
                c.Progress = 0;
                break;
            case CauldronStuff.Syrup when k.Amount >= PantryRules.SyrupPerBatch:
                need = PantryRules.MasseSeconds * k.Amount / PantryRules.SyrupPerBatch;
                if (fire) c.Progress += dt;
                if (c.Progress < need) break;
                k = k with { Stuff = CauldronStuff.Massecuite, Amount = k.Amount / PantryRules.SyrupPerBatch };
                c.Progress = 0;
                break;
            case CauldronStuff.Massecuite:
                need = PantryRules.CharSeconds;
                if (fire) c.Progress += dt;
                if (c.Progress < need) break;
                k = k with { Stuff = CauldronStuff.Charred, Amount = 1 };
                c.Progress = 0;
                EmitSound(Sound.SaltScrape, c.Pos.Center, 0.7f, 0.7f);
                break;
        }
        c.Setting = (k with { Hot = fire, Part = need > 0 && c.Progress > 0 ? System.Math.Min(7, 1 + (int)(c.Progress / need * 7)) : 0 }).Pack();
    }

    // ---------------- Formen ----------------

    private void UseMold(PlayerSession s, BlockContainer c, ushort block, ItemStack held)
    {
        var m = MoldLook.Of(c.Setting);
        var gear = PantryIds.GearOf(block);
        if (held.Id is ItemIds.Bucket or PantryIds.BucketMolasses)
        {
            int had = held.Id == ItemIds.Bucket ? 0 : Barrels.LitersIn(held), take = System.Math.Min(m.Molasses, Barrels.BucketLiters - had);
            if (take <= 0) { Reply(s, m.Molasses == 0 ? "Im Untersatz steht noch keine Melasse." : "Der Eimer ist voll."); return; }
            SwapOneHeld(s, Barrels.Bucket(PantryIds.MolassesLiquid, had + take));
            c.Setting = (m with { Molasses = m.Molasses - take }).Pack();
            EmitSound(Sound.HoneyRun, c.Pos.Center, 0.8f, 0.9f);
            return;
        }
        if (gear == PantryGear.PralineMoldFull && PantryRules.FillingOf(held.Id) is var filling and > 0)
        {
            if (m.Sort > 1) { Reply(s, "Bonbons bekommen keine Füllung."); return; }
            if (m.Filling > 0 || m.Firm > 2) { Reply(s, m.Filling > 0 ? "Sie sind schon gefüllt." : "Die Schokolade ist schon zu fest."); return; }
            TakeHeld(s, 1);
            c.Setting = (m with { Filling = filling }).Pack();
            EmitPut(held.Id, c.Pos.Center);
            return;
        }
        if (!held.IsEmpty || gear == PantryGear.LoafMold || m.Firm < MoldLook.Done) { TellPantry(s, c); return; }
        GiveOrDrop(s, PantryLook.Unmolded(gear, m), c.Pos.Center, send: false);
        c.Setting = new MoldLook(0, 0, 0, m.Molasses).Pack();
        c.Progress = 0;
        SetContainerBlock(c, PantryIds.MoldWith(block, false));
        EmitSound(gear == PantryGear.LoafMoldFull ? Sound.PlaceClay : Sound.ItemMetal, c.Pos.Center, 0.8f, 1.2f);
    }

    private void TickMold(BlockContainer c, ushort block, double hours)
    {
        var m = MoldLook.Of(c.Setting);
        if (m.Firm >= MoldLook.Done && m.Sort > 1) return;
        bool loaf = PantryIds.Is(block, PantryGear.LoafMoldFull), chocolate = !loaf && m.Sort <= 1;
        double t = StoreClimate(c.Pos).Temperature, need = MoldHours(block);
        if (!chocolate || t < PantryRules.SetBelow) c.Progress = System.Math.Min(need, c.Progress + hours);
        else if (t >= PantryRules.MeltsFrom) c.Progress = System.Math.Max(0, c.Progress - hours);
        int firm = (int)(c.Progress / need * MoldLook.Done + 1e-6);
        if (loaf && firm >= MoldLook.Done && m.Firm < MoldLook.Done) m = m with { Molasses = System.Math.Min(PantryRules.TrayLiters, m.Molasses + PantryRules.MolassesPerLoaf) };
        c.Setting = (m with { Firm = firm }).Pack();
    }

    // ---------------- Essigtopf ----------------

    private void UseVinegarCrock(PlayerSession s, BlockContainer c, ItemStack held)
    {
        var inside = c.Slots[0];
        int have = inside.IsEmpty ? 0 : inside.Count;
        if (held.IsEmpty) { TellPantry(s, c); return; }
        if (held.Id == ItemIds.Bucket)
        {
            if (have == 0) { Reply(s, "Der Essigtopf ist leer."); return; }
            int take = System.Math.Min(LitersPerClick(s), have);
            SwapOneHeld(s, Barrels.Drawn(inside, take));
            c.Slots[0] = inside.WithCount(have - take);
            if (have == take) c.Progress = 0;
            EmitSound(Sound.BucketFill, c.Pos.Center, 0.9f, 1.1f);
            return;
        }
        ushort liquid = Barrels.LiquidIn(held.Id);
        int had = Barrels.LitersIn(held), pour = System.Math.Min(System.Math.Min(had, LitersPerClick(s)), PantryRules.CrockLiters - have);
        if (pour <= 0) { Reply(s, "Der Essigtopf ist voll."); return; }
        if (have > 0 && inside.Id != liquid && inside.Id != PantryIds.VinegarLiquid && liquid != PantryIds.VinegarLiquid) { Reply(s, "Darin steht schon etwas anderes."); return; }
        if (have > 0 && inside.Id != liquid) // ein Rest Essig impft den Wein
        {
            c.Phase = 1;
            var wine = liquid == PantryIds.VinegarLiquid ? inside : new ItemStack(liquid, 0, Barrels.SpoilStamp(held));
            c.Progress = PantryRules.VinegarHours * (liquid == PantryIds.VinegarLiquid ? pour : have) / (have + pour);
            c.Slots[0] = wine with { Count = have + pour };
        }
        else
        {
            c.Progress = c.Progress * have / (have + pour);
            c.Slots[0] = Barrels.Filled(inside, held, pour);
        }
        if (liquid != PantryIds.VinegarLiquid) c.Setting2 = IsRedWine(liquid) ? 1 : 0;
        c.Timer = GameHours;
        SwapOneHeld(s, Barrels.Left(held, had - pour));
        EmitSound(Sound.Pour, c.Pos.Center);
    }

    private static bool IsRedWine(ushort liquid) => liquid is ItemIds.GrapeWineLiquid or ItemIds.BerryWineLiquid;

    private void TickVinegarCrock(BlockContainer c, double hours)
    {
        var inside = c.Slots[0];
        if (inside.IsEmpty || inside.Id == PantryIds.VinegarLiquid) return;
        double t = StoreClimate(c.Pos).Temperature, pace = System.Math.Clamp((t - PantryRules.VinegarCold) / (PantryRules.VinegarWarm - PantryRules.VinegarCold), 0, 1.5);
        c.Progress += hours * pace * (c.Phase == 1 ? PantryRules.MotherFactor : 1);
        if (c.Progress >= PantryRules.VinegarHours) SourCrock(c);
    }

    private static void SourCrock(BlockContainer c)
    {
        c.Slots[0] = new ItemStack(PantryIds.VinegarLiquid, c.Slots[0].Count);
        c.Progress = 0;
        c.Phase = 1; // die Essigmutter bleibt im Topf
    }

    // ---------------- Takt ----------------

    /// <summary>Im Takt der Maschinen (<see cref="TickMechanics"/>), zweimal je Sekunde; <paramref name="dt"/>: Sekunden am Feuer.</summary>
    private void TickPantry(BlockPos p, ushort id, double dt)
    {
        if (!PantryIds.IsGear(id) || !_containers.TryGetValue(p, out var c) || c.Kind != PantryIds.Kind) return;
        double now = GameHours, hours = c.Timer > 0 ? System.Math.Max(0, now - c.Timer) : 0;
        c.Timer = now;
        switch (PantryIds.GearOf(id))
        {
            case PantryGear.Kettle:
                if (c.Setting == 0) { c.Temperature = 0; break; }
                double was = c.Temperature <= 0 ? 15 : c.Temperature;
                c.Temperature = FireUnder(p) ? System.Math.Min(100, was + dt * 85 / (PantryRules.KettleSecondsPerLiter * c.Setting)) : System.Math.Max(15, was - hours * 60 * (100 - PantryRules.WarmFrom) / PantryRules.HotMinutes);
                break;
            case PantryGear.RoastPan:
                if (!c.Slots[0].IsEmpty && FireUnder(p)) c.Progress += dt;
                break;
            case PantryGear.DrumLit:
                if (!c.Slots[0].IsEmpty && HandTurned(p)) c.Progress += dt;
                c.BurnLeft -= dt;
                if (c.BurnLeft > 0) break;
                c.BurnLeft = 0;
                SetContainerBlock(c, (ushort)(id - 4));
                break;
            case PantryGear.Jug: RunBrewing(c, PantryGear.Jug, true, dt); break;
            case PantryGear.Moka: RunBrewing(c, PantryGear.Moka, FireUnder(p), dt); break;
            case PantryGear.FermentBox:
                var f = FermentLook.Of(c.Setting);
                if (f.Pods == 0 || StoreClimate(p).Temperature < PantryRules.FermentCold) break;
                c.Progress += hours;
                c.Progress2 += hours;
                c.Setting = Fermented(f, c).Pack();
                break;
            case PantryGear.Cauldron: TickCauldron(c, dt, HandTurned(p)); break;
            case PantryGear.BarMoldFull or PantryGear.PralineMoldFull or PantryGear.LoafMoldFull: TickMold(c, id, hours); break;
            case PantryGear.VinegarCrock: TickVinegarCrock(c, hours); break;
        }
        ShowNow(c, PantryDisplay(c));
    }

    /// <summary>Braucht das Gerät auf diesem Herd gerade Hitze? Dann geht er nicht im Leerlauf aus.</summary>
    private bool PantryWantsHeat(BlockPos pos)
    {
        ushort id = _world.GetBlock(pos);
        if (!PantryIds.IsCooker(id) || !_containers.TryGetValue(pos, out var c)) return false;
        if (PantryIds.Is(id, PantryGear.Kettle)) return c.Setting > 0;
        if (PantryIds.Is(id, PantryGear.RoastPan)) return !c.Slots[0].IsEmpty;
        if (PantryIds.Is(id, PantryGear.Moka)) return BrewLook.Of(c.Setting) is { Water: > 0, Powder: > 0 };
        return CauldronLook.Of(c.Setting) is var k && (k.Stuff is CauldronStuff.Sap or CauldronStuff.Syrup or CauldronStuff.Massecuite || PantryCook.Evaluate(k.Mass, k.Sugar, k.Milk, k.Flavor).Makes != CauldronStuff.None);
    }

    // ---------------- Strom ----------------

    private double BrewerWatts(BlockPos p, ushort id) => PantryIds.Is(id, PantryGear.BrewerOn) && _containers.TryGetValue(p, out var c) && BrewLook.Of(c.Setting) is { Water: > 0, Powder: > 0 } ? PantryRules.BrewerWatts : 0;

    private void ServeBrewer(BlockPos p, ushort id, GridShare share, double dt)
    {
        if (!PantryIds.Is(id, PantryGear.BrewerOn) || ContainerAt(p) is not { } c) return;
        RunBrewing(c, PantryGear.Brewer, share.Want > 0 && share.Enough, dt);
        if (BrewLook.Of(c.Setting) is { Water: 0 } or { Powder: 0 })
        {
            SetContainerBlock(c, (ushort)(id - 4)); // durchgelaufen: schaltet sich ab
            EmitSound(Sound.SwitchClick, p.Center, 0.6f, 0.92f);
        }
        ShowNow(c, PantryDisplay(c));
    }

    // ---------------- Anzeige ----------------

    /// <summary>Die Zahl für das Bild (<see cref="PantryLook"/>).</summary>
    private int PantryShown(BlockContainer c)
    {
        ushort id = _world.GetBlock(c.Pos);
        if (!PantryIds.IsGear(id)) return c.Setting;
        switch (PantryIds.GearOf(id))
        {
            case PantryGear.Kettle: return new KettleLook(c.Setting, c.Setting == 0 ? 0 : c.Temperature >= PantryRules.Boiling ? 2 : c.Temperature >= PantryRules.WarmFrom ? 1 : 0).Pack();
            case PantryGear.RoastPan or PantryGear.Drum or PantryGear.DrumLit:
                var beans = c.Slots[0];
                return new RoastLook(beans.IsEmpty ? 0 : beans.Count, beans.Id == PantryIds.CocoaBeans, beans.IsEmpty ? 0 : PantryRules.RoastStage(c.Progress, PantryIds.IsDrum(id)), c.BurnLeft > 0, HandTurned(c.Pos)).Pack();
            case PantryGear.Cauldron: return (CauldronLook.Of(c.Setting) with { Stirs = HandTurned(c.Pos) }).Pack();
            case PantryGear.VinegarCrock:
                var wine = c.Slots[0];
                bool sour = wine.Id == PantryIds.VinegarLiquid;
                return new VinegarLook(wine.IsEmpty ? 0 : wine.Count, sour ? 4 : System.Math.Min(3, (int)(c.Progress / PantryRules.VinegarHours * 4)), sour, c.Setting2 == 1, c.Phase == 1).Pack();
            default: return c.Setting;
        }
    }

    private ItemStack[] PantryDisplay(BlockContainer c)
    {
        c.MeltTin = PantryIds.IsGear(_world.GetBlock(c.Pos)) ? (int)PantryIds.GearOf(_world.GetBlock(c.Pos)) + 1 : 0; // beim Abbau ist der Block schon fort
        int look = PantryShown(c);
        return look == 0 && !PantryIds.IsFullMold(_world.GetBlock(c.Pos)) ? [] : [new ItemStack(PantryIds.ItemOf(_world.GetBlock(c.Pos)), 1, 0, look)];
    }

    // ---------------- Für Tests und den Probelauf ----------------

    /// <summary>Für Tests und den Probelauf: die Zahl fürs Bild und der Fortschritt.</summary>
    public (int Look, double Progress, double Temperature, ItemStack First)? PantryForTest(BlockPos pos)
    {
        (int, double, double, ItemStack)? found = null;
        RunOnTick(() => found = ContainerAt(pos) is { Kind: PantryIds.Kind } c ? (PantryShown(c), c.Progress, c.Temperature, c.Slots[0]) : null);
        return found;
    }

    /// <summary>Für Tests und den Probelauf: setzt Stand, Fortschritt, erstes Feld und Brennstoff. Was null ist, bleibt.</summary>
    public void SetPantryForTest(BlockPos pos, int? setting = null, double? progress = null, ItemStack? first = null, double? burn = null, double? temperature = null, int? phase = null, int? red = null) => RunOnTick(() =>
    {
        if (ContainerAt(pos) is not { Kind: PantryIds.Kind } c) return;
        (c.Setting, c.Progress, c.BurnLeft, c.Temperature, c.Phase, c.Setting2) = (setting ?? c.Setting, progress ?? c.Progress, burn ?? c.BurnLeft, temperature ?? c.Temperature, phase ?? c.Phase, red ?? c.Setting2);
        if (first is { } stack) c.Slots[0] = stack;
        c.Timer = GameHours;
        ShowNow(c, PantryDisplay(c));
    });

    /// <summary>Für Tests: so viele Sekunden am Feuer, dabei gedreht oder gerührt, und so viele Spielstunden später.</summary>
    public void RunPantryForTest(BlockPos pos, double seconds, bool turned = false, double hours = 0) => RunOnTick(() =>
    {
        for (double done = 0; done < seconds || done == 0; done += 0.5)
        {
            if (ContainerAt(pos) is not { Kind: PantryIds.Kind } c) return;
            if (turned) _handTurned[pos] = _workTick;
            c.Timer = GameHours - (done == 0 ? hours : 0);
            TickPantry(pos, _world.GetBlock(pos), System.Math.Min(0.5, seconds));
            if (seconds <= 0) return;
        }
    });
}
