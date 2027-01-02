using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

/// <summary>Reicht das Werkzeug in der Hand: <c>Free</c> braucht keins, <c>Ready</c> es reicht, <c>Missing</c> es reicht nicht.</summary>
public enum ToolFit : byte { Free, Ready, Missing }

/// <summary>Zeile „womit abbauen“ der Anzeige: der Text, das Werkzeug, dessen Bild daneben steht (0: keins), und ob das in der Hand reicht.</summary>
public readonly record struct ToolNeed(string Text, ushort Tool, ToolFit Fit);

/// <summary>Was die Anzeige oben in der Mitte über einen angeschauten Block sagt.</summary>
public static class BlockInfo
{
    /// <summary>Kurzer Name einer Werkzeugart.</summary>
    public static string ToolKindName(ToolKind kind) => kind switch
    {
        ToolKind.Pickaxe => "Spitzhacke",
        ToolKind.Axe => "Beil",
        ToolKind.Shovel => "Schaufel",
        ToolKind.Knife => "Messer",
        ToolKind.Spear => "Speer",
        ToolKind.Hoe => "Hacke",
        ToolKind.FireStarter => "Feuerbohrer",
        ToolKind.Sword => "Schwert",
        ToolKind.Hammer => "Hammer",
        ToolKind.GeoHammer => "Geologenhammer",
        Content.OreIds.ProspectingPick => "Prospektierhacke",
        ToolKind.Rammer => "Holzstampfer",
        ToolKind.BenchTool => "Bankwerkzeug",
        ToolKind.Saw => "Säge",
        ToolKind.Mold => "Gussform",
        ToolKind.Chisel => "Meißel",
        ToolKind.Bow => "Bogen",
        ToolKind.Crossbow => "Armbrust",
        _ => "Hand",
    };

    /// <summary>Das einfachste Werkzeug dieser Art ab der Stufe (das langsamste), etwa die Feuersteinspitzhacke.</summary>
    public static ItemDef? SimplestTool(ToolKind kind, int minTier = 1) =>
        ItemRegistry.All.Where(d => d.Tool is { Form: ToolForm.Standard } t && t.Kind == kind && t.Tier >= minTier)
            .OrderBy(d => d.Tool!.Tier).ThenBy(d => ToolMaterials.Of(d.Id) is (Metal.BismuthBronze, _)).ThenBy(d => d.Tool!.Speed).FirstOrDefault(); // Wismutbronze ist die Nebensorte der Bronze

    /// <summary>Ab dieser Härte lohnt es, das schnellere Werkzeug zu nennen; Blumen und lose Steine sind ohnehin sofort weg.</summary>
    private const float WorthTool = 0.3f;

    /// <summary>
    /// Womit man den Block abbaut: das einfachste Werkzeug, das reicht, mit seiner Stufe, oder dass die Hand genügt und was schneller geht.
    /// Steht immer da, nicht nur, wenn etwas fehlt (Wunsch des Nutzers).
    /// </summary>
    public static ToolNeed NeedOf(BlockDef def, ToolInfo? held)
    {
        if (!def.Breakable) return new("Nicht abbaubar", 0, ToolFit.Free);
        if (Content.RelicIds.IsFossil(def.Id)) return Content.Fossils.Need(Content.RelicIds.StageOf(def.Id)); // Paket Relics
        var kind = BlockDrops.BestTool(def.Material);
        if (def.NeedsTool) return AtLeast(kind, def.MinTier, BlockDrops.CanHarvest(def, held));
        var tool = kind == ToolKind.None ? null : SimplestTool(kind, System.Math.Max(1, def.MinTier));
        if (BlockDrops.OnlyCut(def.Id)) return new($"Von Hand · {ItemRegistry.Get(ItemIds.DryGrass).Name} nur mit {ToolKindName(kind)}", tool?.Id ?? 0, ToolFit.Free);
        if (tool is not null && IceItems.OnlyShoveled(def.Id)) return new($"Von Hand · {ItemRegistry.Get(ItemIds.Snow).Name} nur mit {ToolKindName(kind)} (Stufe {tool.Tool!.Tier})", tool.Id, ToolFit.Free);
        if (tool is not null && IceItems.IsIceBlock(def.Id)) return new($"Von Hand · schneller mit {tool.Name} (Stufe {tool.Tool!.Tier})", tool.Id, ToolFit.Free);
        bool faster = tool is not null && def.Hardness >= WorthTool && BlockDrops.BreakSeconds(def, tool.Tool) < BlockDrops.BreakSeconds(def, null);
        return faster ? new($"Von Hand · schneller mit {ToolKindName(kind)}", tool!.Id, ToolFit.Free) : new("Von Hand", 0, ToolFit.Free);
    }

    /// <summary>Ein Kadaver lässt sich nur mit einem Messer ausnehmen.</summary>
    public static ToolNeed ButcherNeed(ushort held) => AtLeast(ToolKind.Knife, 1, Entities.Remains.CanButcher(held));

    private static ToolNeed AtLeast(ToolKind kind, int tier, bool fits) => SimplestTool(kind, tier) is { } tool
        ? new($"Mindestens {tool.Name} (Stufe {tool.Tool!.Tier})", tool.Id, fits ? ToolFit.Ready : ToolFit.Missing)
        : new($"Braucht {ToolKindName(kind)} (Stufe {tier})", 0, fits ? ToolFit.Ready : ToolFit.Missing);

    /// <summary>
    /// Was am Boden abgestellt ist, zeigt sich selbst: Name und Bild des Stücks, bei Verschiedenem das erste Bild und darunter alle Namen.
    /// Null: Es steht nichts da.
    /// </summary>
    public static (string Name, ushort Item, string State)? OnGround(IReadOnlyList<ItemStack>? shown, double? nowMinutes = null)
    {
        if (Content.Canning.OnGround(shown, nowMinutes) is { } canned) return canned; // Paket Preserves: Inhalt und Restzeit je Glas
        if (shown?.Take(ContainerRules.GroundSlots).Where(s => !s.IsEmpty).ToArray() is [var only] && SpawnItems.State(only) is { } inside) // Steintopf mit Pilzbrut: was darin ist
            return (ItemRegistry.Get(only.Id).Name, only.Id, inside);
        var things = shown?.Take(ContainerRules.GroundSlots).Where(s => !s.IsEmpty).GroupBy(s => s.Id).Select(g => (Id: g.Key, Count: g.Sum(s => s.Count))).ToArray() ?? [];
        string Text((ushort Id, int Count) t) => (t.Count > 1 ? $"{t.Count} × " : "") + ItemRegistry.Get(t.Id).Name;
        return things.Length switch
        {
            0 => null,
            1 => (Text(things[0]), things[0].Id, ""),
            _ => (BlockRegistry.Get(BlockIds.GroundStorage).Name, things[0].Id, string.Join(", ", things.Select(Text))),
        };
    }

    /// <summary>Wie viele Anschlüsse eines Kraftteils schon verbunden sind.</summary>
    private static string LinkState(IBlockAccess world, BlockPos pos, ushort id) => PowerNet.LinkedPorts(world, pos, id) switch
    {
        0 => "nicht verbunden",
        1 when System.Numerics.BitOperations.PopCount((uint)PowerNet.Ports(id)) == 1 => "verbunden",
        1 => "eine Seite verbunden",
        2 when System.Numerics.BitOperations.PopCount((uint)PowerNet.Ports(id)) == 2 => "beide Seiten verbunden",
        var n => $"{n} Seiten verbunden",
    };

    /// <summary><see cref="LinkState"/> als Nachsatz in Klammern.</summary>
    private static string LinkNote(IBlockAccess world, BlockPos pos, ushort id) => $" ({LinkState(world, pos, id)})";

    /// <summary><see cref="LinkState"/> als ganze Zeile.</summary>
    private static string LinkLine(IBlockAccess world, BlockPos pos, ushort id)
    {
        string state = LinkState(world, pos, id);
        return char.ToUpperInvariant(state[0]) + state[1..];
    }

    /// <summary>Förderband als Bahn: wohin es zeigt, wie viele Stücke und Rollen die Bahn hat und ob sie steht.</summary>
    private static string BeltNote(IBlockAccess world, BlockPos pos, ushort id)
    {
        var lane = Belt.Lane(world, pos);
        int rollers = lane.Count(p => Belt.IsRoller(world.GetBlock(p.X, p.Y, p.Z)));
        string reach = lane.Count >= Belt.KindOf(id)!.MaxLane ? " (Höchstlänge)" : "";
        string line = $"Zeigt nach {Facings.Name(Facings.Of(id))} · Bahn aus {lane.Count} {(lane.Count == 1 ? "Stück" : "Stücken")}{reach}";
        if (Belt.IsRoller(id)) return line + LinkNote(world, pos, id);
        return rollers == 0 ? $"{line} ohne Rolle, steht still" : $"{line}, {rollers} {(rollers == 1 ? "Rolle" : "Rollen")}";
    }

    /// <summary>Zustand, falls es einen gibt: Acker feucht oder trocken, Feldfrucht wächst oder ist reif. Wie etwas geht, steht im Lexikon.</summary>
    public static string StateText(IBlockAccess world, BlockPos pos, ushort id)
    {
        string state = OwnState(world, pos, id);
        if (id != BlockIds.Construct && !Constructs.Covered(world, pos, id)) return state;
        string frame = ConstructText(world, pos, id);
        return state == "" ? frame : state + "\n" + frame;
    }

    /// <summary>Was in einem Konstruktionsblock steckt; bei einem verkleideten sieht man es ihm nicht an.</summary>
    private static string ConstructText(IBlockAccess world, BlockPos pos, ushort id)
    {
        string head = id == BlockIds.Construct ? "" : "Konstruktionsblock · ";
        if (Constructs.CableAt(world, pos) is not { } cable) return head + (head == "" ? "Ohne Kabel" : "ohne Kabel");
        ushort at = Electrics.At(world, pos);
        string state = Constructs.IsCut(at) ? " · vom Schalter getrennt" : PowerGrid.Links(world, pos, at).Count() switch
        {
            0 => " · nicht verbunden",
            1 => " · nur an einer Seite verbunden",
            _ => "",
        };
        return $"{head}{cable.Name} · bis {cable.MaxWatts:0} W{state}";
    }

    private static string OwnState(IBlockAccess world, BlockPos pos, ushort id)
    {
        if (Glazing.IsGlazed(id)) return Content.EpochWindows.Info(world, pos, id); // wie gut ein Fenster hält
        if (Clutter.IsBrittle(id)) return "Morsch: zerfällt beim Abbauen · mit Pechleim wiederherstellen";
        // beide haben eine Richtung, aber keinen Zustand
        if (Ladders.Is(id) || ContainerRules.KindOf(id) == ContainerKind.BreadBoard) return "";
        if (BigGates.Is(id))
            return (BigGates.IsOpen(id) ? "Offen" : "Zu")
                   + (BigGates.Whole(world, pos) is { } big && BigGates.SizeOf(big.Id) is var size ? $" · {BigGates.Width(size)} × {BigGates.Height(size)} Blöcke" : "");
        if (Gates.Is(id))
            return (Gates.IsOpen(id) ? "Offen" : "Zu") + (Gates.GroupAt(world, pos) is { } gate ? $" · {gate.Width} × {gate.Height} Blöcke" : "");
        if (Soil.IsFarmland(id)) return (Farming.WaterDistance(world, pos) > 0 || Controls.IsWatered(world, pos) ? "Feucht" : "Trocknet aus") + FertilityNote(id);
        if (Soil.GroundTier(id) is var ground and >= 0) return $"Fruchtbarkeit {Soil.Percent(ground)} %";
        if (BerryBushes.Is(id)) return BerryBushes.InfoText(id, null);
        if (Farming.CropOf(id) is { } crop)
        {
            if (id == crop.RipeStage) return crop == Farming.Pumpkin ? "Ausgewachsen" : "Reif";
            int stage = id - crop.FirstStage + 1;
            var soil = pos.Offset(0, -1, 0);
            ushort soilId = world.GetBlock(soil.X, soil.Y, soil.Z);
            bool dry = Soil.IsFarmland(soilId) && !Farming.IsHydrated(world, soil) && !Controls.IsWatered(world, soil);
            if (!Soil.IsFarmland(soilId)) return $"Wild (Stufe {stage} von {crop.Stages})";
            return $"Wächst (Stufe {stage} von {crop.Stages})" + (dry ? ", Acker trocknet aus" : "");
        }
        // Vintage-Treue 8, Teil 3: Kürbisranken und Kürbisse
        if (Pumpkins.IsVine(id))
            return id switch
            {
                Pumpkins.VineBlooming => "Blüht",
                Pumpkins.VineWithered => "Verwelkt",
                _ => $"Wächst (Stufe {Pumpkins.VineStage(id)} von 3)",
            };
        if (Pumpkins.IsFruit(id))
            return id == Pumpkins.FruitRipe ? "Reif" : $"Wächst (Größe {id - BlockIds.PumpkinFruit0 + 1} von 4)";
        if (Modern.Is(id)) return Modern.Info(world, pos, id);
        if (Content.PipeIds.IsPost(id)) return Content.PipeIds.HasShaft(id) ? $"Welle: {PowerNet.DirName(PowerNet.FacingDir(Content.PipeIds.FacingOf(id)))}" + LinkNote(world, pos, id) : ""; // Paket Pipeline
        if (Content.KilnIds.Is(id)) return Content.KilnIds.HasShaft(id) ? "Welle: links" + LinkNote(world, pos, id) : ""; // Paket Kiln
        if (Content.GameIds.Is(id)) return Content.GameIds.HasShaft(id) ? "Welle: rechts" + LinkNote(world, pos, id) : ""; // Paket Games
        if (Electrics.Is(id)) return ElectricText(world, pos, id);
        if (PowerNet.BackDriven(id))
            return $"Antrieb: {PowerNet.DirName(PowerNet.FacingDir(Facings.Of(id)))}" + LinkNote(world, pos, id)
                   + (Facings.Base(id) is BlockIds.SteamEngine or BlockIds.SteamEngineLit // Schritt 6, Teil 4
                       ? $" · Stutzen für Wasser oder Dampf: {PowerNet.DirName(WaterNet.FeedDir(id))}" : "");
        if (Metalwork.IsBellows(id)) // Alles bewegt sich, Teil 5
            return $"Düse nach {Facings.Name(Facings.Of(id))}"
                   + (PowerNet.Step(pos, PowerNet.FacingDir(Facings.Of(id))) is var n && ContainerRules.HasFire(ContainerRules.KindOf(world.GetBlock(n.X, n.Y, n.Z)))
                       ? " ins Feuer" : ", kein Ofen davor")
                   + (Metalwork.IsLargeBellows(id) ? $" · Welle {PowerNet.DirName(Metalwork.ShaftDir(id))}–{PowerNet.DirName(Metalwork.ShaftDir(id) + 1)}" + LinkNote(world, pos, id) : "");
        if (FieldMachines.HasShaft(id)) return $"Welle {PowerNet.DirName(FieldMachines.ShaftDir(id))}–{PowerNet.DirName(FieldMachines.ShaftDir(id) + 1)}" + LinkNote(world, pos, id);
        if (PowerNet.IsHammer(id)) // Alles bewegt sich, Teil 4
            return $"Kopf nach {Facings.Name(Facings.Of(id))}" + (PowerNet.HammerAnvil(pos, id) is var anvil && Anvils.Is(world.GetBlock(anvil.X, anvil.Y, anvil.Z)) ? " auf den Amboss" : ", kein Amboss davor")
                   + $" · Welle {PowerNet.DirName(PowerNet.HammerShaftDir(id))}–{PowerNet.DirName(PowerNet.HammerShaftDir(id) + 1)}" + LinkNote(world, pos, id);
        if (Facings.Base(id) == BlockIds.Pump) // Schritt 6, Teil 4
            return $"Auslauf nach {Facings.Name(Facings.Of(id))} · Antrieb: oben" + LinkNote(world, pos, id);
        if (Facings.Base(id) == BlockIds.Grabber && !Facings.Has(id))
            return "Antrieb: oben" + LinkNote(world, pos, id);
        if (Facings.Base(id) == BlockIds.Grabber)
            return $"Zeigt nach {Facings.Name(Facings.Of(id))} · Antrieb: oben" + LinkNote(world, pos, id);
        if (Chutes.Is(id)) // Schritt 6
            return $"Fällt nach {Facings.Name(Facings.Of(id))} ab";
        if (Belt.IsLane(id)) // Förderband als Bahn: nur die Rolle nimmt Kraft an, die ganze Reihe läuft mit
            return BeltNote(world, pos, id);
        if (ContainerRules.KindOf(id) == ContainerKind.Bloomery) return Smithing.HasChimney(world, pos) ? "" : "Kein Kamin auf dem Ofen.";
        if (ContainerRules.KindOf(id) == ContainerKind.Oven) return $"Öffnung nach {Facings.Name((Facings.Of(id) + 2) & 3)}";
        if (Stoves.Of(id) is { Faced: true } stove)
            return $"Vorderseite nach {Facings.Name((Facings.Of(id) + 2) & 3)}"
                   + (stove.NeedsShaft ? " · Welle: hinten oder seitlich" + LinkNote(world, pos, id)
                       : stove.Steam ? $" · Dampfrohr: {PowerNet.DirName(PowerNet.FacingDir(Facings.Of(id)))}" : "");
        if (Stowage.Is(id)) return Stowage.Info(id); // Paket Chests
        if (Content.PreserveIds.IsSeamer(id)) return "Welle: hinten" + LinkNote(world, pos, id); // Paket Preserves
        if (Content.RelicIds.IsPart(id)) return Content.Fossils.Info(p => world.GetBlock(p.X, p.Y, p.Z), pos, id); // Paket Relics
        if (Content.RelicIds.Is(id)) return Content.RelicIds.IsFossil(id) ? Content.Fossils.Info(Content.RelicIds.StageOf(id)) : "";
        if (Content.Animals.PetIds.Is(id)) return Content.Animals.PetIds.InfoOf(id); // Paket Animals
        if (Content.Animals.PastureIds.IsDevice(id)) return Content.Animals.PastureBlocks.Info(id);
        if (Content.TrophyIds.IsMount(id) || Content.FurnishIds.FacingBase(id) != 0 || Content.HomeIds.Is(id) || Content.Cabinets.Is(id) || Content.HouseIds.Is(id) || Content.GardenIds.FacingBase(id) != 0 || Content.SteelIds.FacingBase(id) != 0 || Content.SpanIds.FacingBase(id) != 0 && !Content.SpanIds.HasShaft(id) || Content.LeisureIds.FacingBase(id) != 0 || Content.HearthIds.FacingBase(id) != 0 || Content.PantryIds.FacingBase(id) != 0 || Content.DyeingIds.FacingBase(id) != 0 || Content.SkyIds.FacingBase(id) != 0) return ""; // Paket Deko und Furnish: die Richtung sieht man
        if (Content.StudioIds.Is(id)) return Content.StudioIds.HasShaft(id) ? "Welle: links oder rechts" + LinkNote(world, pos, id) : ""; // Paket Writing: Schnellpresse
        if (Content.Wool.WoolIds.Is(id)) return Content.Wool.WoolIds.Of(id).Kind.HasShaft ? "Welle: links oder rechts" + LinkNote(world, Content.Wool.WoolIds.Of(id).Row == 0 ? pos : pos.Offset(0, -1, 0), Content.Wool.WoolIds.Of(id).Row == 0 ? id : world.GetBlock(pos.X, pos.Y - 1, pos.Z)) : ""; // Paket Wool
        if (Content.SpanIds.HasShaft(id)) return $"Welle: {PowerNet.DirName(PowerNet.FacingDir(Content.SpanIds.ShaftFacing(id)))}" + LinkNote(world, pos, id); // Paket Spans
        if (PowerNet.IsSpur(id)) return $"Welle nach {PowerNet.DirName(PowerNet.SpurDir(id))}" + LinkNote(world, pos, id);
        if (Facings.Has(id) && !MachineFacings.IsStorageBox(id)) return $"Zeigt nach {Facings.Name(Facings.Of(id))}";
        if (PowerNet.IsAxle(id))
            return PowerNet.AxleAxis(id) switch { 0 => "Ost–West", 1 => "Senkrecht", _ => "Nord–Süd" } + LinkNote(world, pos, id);
        if (PowerNet.IsGear(id))
        {
            var (a, b) = PowerNet.GearDirs(id);
            return $"Verbindet {PowerNet.DirName(a)} und {PowerNet.DirName(b)}" + LinkNote(world, pos, id);
        }
        if (Content.Querns.Is(id))
        {
            double eff = Mechanics.MillEfficiency(world, pos);
            return eff < 1 ? $"Seitlich verbaut: {eff * 100:0} %" : "";
        }
        if (id == BlockIds.LargeGear || id == BlockIds.Distributor)
            return LinkLine(world, pos, id);
        if (PowerNet.IsBrake(id))
            return (PowerNet.BrakeEngaged(id) ? "Angezogen: das Netz steht still" : "Gelöst") + LinkNote(world, pos, id);
        if (PowerNet.IsTransmission(id))
            return PowerNet.TransmissionLinked(id) ? "Verbunden (Kupplung eingerückt)" + LinkNote(world, pos, id)
                : "Getrennt: keine eingerückte Kupplung daneben";
        if (PowerNet.IsClutch(id))
            return id == BlockIds.ClutchEngaged ? "Eingerückt" : "Ausgerückt";
        return id switch
        {
            BlockIds.Lever => "Aus",
            BlockIds.LeverOn => "An",
            BlockIds.Irrigator => $"Trocken: braucht {WaterNet.IrrigatorUse:0} l/min Wasser",
            BlockIds.IrrigatorWet => $"Versprüht {WaterNet.IrrigatorUse:0} l/min",
            BlockIds.DeadCrop => "Durch Kälte oder Hitze abgestorben",
            _ => "",
        };
    }

    /// <summary>
    /// Strom: was man dem Block von außen ansieht. Watt je Netz kennt nur der Server (sie stehen im Fenster); hier steht, ob etwas
    /// angeschlossen ist und ob es läuft.
    /// </summary>
    private static string ElectricText(IBlockAccess world, BlockPos pos, ushort id)
    {
        if (Overheads.Is(id)) return OverheadText(world, pos, id);
        int links = PowerGrid.Links(world, pos, id).Count();
        bool on = Electrics.IsOn(id);
        string state = Electrics.PartOf(id) switch
        {
            ElectricPart.Cable or ElectricPart.Duct => $"Bis {Cables.MaxWatts(id):0} W" + links switch
            {
                0 => " · nicht verbunden",
                1 => " · nur an einer Seite verbunden",
                _ => "",
            },
            ElectricPart.Switch => on ? "An: der Strom geht durch" : "Aus: die Leitung ist getrennt",
            ElectricPart.Dynamo or ElectricPart.SteamGenerator => $"Welle: {PowerNet.DirName(PowerNet.FacingDir(Facings.Of(id)))}" + LinkNote(world, pos, id),
            ElectricPart.Motor => $"{(on ? "Läuft" : "Kein Strom")} · Welle: {PowerNet.DirName(PowerNet.FacingDir(Facings.Of(id)))}" + LinkNote(world, pos, id),
            ElectricPart.Battery => (id - BlockIds.Battery) switch { 0 => "Leer", 1 => "Bis zu einem Viertel voll", 2 => "Bis zur Hälfte voll", 3 => "Bis zu drei Vierteln voll", _ => "Fast oder ganz voll" },
            // Diese wollen nur Strom, wenn sie etwas zu tun haben: „aus“ heißt hier nicht, dass er fehlt
            ElectricPart.Furnace => on ? "Heizt" : "Aus",
            ElectricPart.Stove => (on ? "Heizt" : "Aus") + $" · Vorderseite nach {Facings.Name((Facings.Of(id) + 2) & 3)}",
            ElectricPart.Charger => on ? "Lädt" : "Aus",
            ElectricPart.DoorDrive => (on ? "Wach" : "Kein Strom") + (DoorNear(world, pos) ? "" : ", keine Tür daneben"),
            ElectricPart.Fridge => on ? "Kühlt" : "Kein Strom",
            ElectricPart.Device when Content.Explore.ExploreIds.IsVersetzer(id) => Content.ExplorePack.Look(id), // Content/Explore
            _ => on ? "An" : "Kein Strom", // Lampen, Funkbrett
        };
        bool joined = links > 0 || Electrics.PartOf(id) is ElectricPart.Cable or ElectricPart.Duct
                      || ElectricLamps.Is(id) && ElectricLamps.Placement(id).Top; // am Kopf der Hoflampe sitzt nie ein Kabel
        return joined ? state : state + " · nicht angeschlossen";
    }

    /// <summary>Mast und Isolator: wie viele Drähte daran hängen und ob ein Kabel angeschlossen ist.</summary>
    private static string OverheadText(IBlockAccess world, BlockPos pos, ushort id)
    {
        int wires = Overheads.EndOf(world, pos) is { } end && world is IWireAccess all ? all.WiresAt(end).Count : 0;
        var foot = pos; // beim Mast sitzt das Kabel am Fuß, egal welchen Teil man ansieht
        ushort at = id;
        for (int i = 1; i < Overheads.PoleHeight && Overheads.IsPole(at) && Overheads.PolePart(at) != 0; i++)
        {
            foot = foot.Offset(0, -1, 0);
            at = world.GetBlock(foot.X, foot.Y, foot.Z);
        }
        bool cable = PowerGrid.Links(world, foot, at).Any(p => !Overheads.IsPole(world.GetBlock(p.X, p.Y, p.Z)));
        return (wires switch { 0 => "Keine Freileitung", 1 => "Eine Freileitung", _ => $"{wires} Freileitungen" }) + (cable ? " · Kabel angeschlossen" : "");
    }

    /// <summary>Steht im Würfel 3 × 3 × 3 um den Türantrieb eine Tür, eine Falltür oder ein Tor?</summary>
    private static bool DoorNear(IBlockAccess world, BlockPos pos)
    {
        for (int dy = -1; dy <= 1; dy++)
        for (int dz = -1; dz <= 1; dz++)
        for (int dx = -1; dx <= 1; dx++)
            if (world.GetBlock(pos.X + dx, pos.Y + dy, pos.Z + dz) is var n && (Doors.IsDoor(n) || Gates.Is(n) || BigGates.Is(n))) return true;
        return false;
    }

    private static string FertilityNote(ushort id)
    {
        int tier = Soil.Tier(id);
        return $", Fruchtbarkeit {Soil.Percent(tier)} %";
    }
}
