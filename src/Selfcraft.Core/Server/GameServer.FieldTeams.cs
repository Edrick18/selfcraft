using Selfcraft.Core.Audio;
using Selfcraft.Core.Content;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Sämaschine und Mähmaschine hinter dem Rind (<see cref="FieldMachines"/>). Anhängen, Gehen und Bahnhalten sind dieselben wie beim Pflug (GameServer.Draft.Plow.cs); hier
/// steht, was unter der Maschine geschieht: Körner fallen in den Acker, reife Halme werden zu Garben.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>
    /// Rechtsklick auf ein Tier vor einer dieser Maschinen, bevor sie abgehängt wird: Saatgut in der Hand füllt den Kasten, die leere Hand nimmt zuerst die Garben vom Tisch.
    /// </summary>
    private bool UseFieldTeam(PlayerSession s, ServerEntity e, DraftGear g, bool shift)
    {
        var held = s.Inventory.SelectedStack;
        if (g.Plow.Id == FieldItems.Drill && FieldMachines.DrillCrop(held.Id) is not null)
        {
            if (!g.Load.IsEmpty && g.Load.Id != held.Id) return Reply(s, $"Im Kasten sind noch {ItemRegistry.Get(g.Load.Id).Name}.");
            int have = g.Load.IsEmpty ? 0 : g.Load.Count, n = System.Math.Min(held.Count, FieldMachines.SeedBox - have);
            if (n <= 0) return Reply(s, "Der Saatkasten ist voll.");
            s.Inventory.SetSlot(s.Inventory.Selected, held.WithCount(held.Count - n));
            SendInventory(s);
            SetLoad(e, g, held.WithCount(have + n));
            EmitSound(Sound.Strew, e.Body.Position + new Vec3d(0, 0.8, 0));
            return true;
        }
        if (g.Plow.Id == FieldItems.Reaper && held.IsEmpty && !shift && e.LedBy == s.Id && !g.Load.IsEmpty)
        {
            var sheaves = g.Load;
            SetLoad(e, g, ItemStack.Empty);
            GiveOrDrop(s, sheaves, s.Position);
            EmitSound(Sound.Reap, e.Body.Position, 0.7f, 0.9f);
            return true;
        }
        return false;
    }

    private void SetLoad(ServerEntity e, DraftGear g, ItemStack load)
    {
        g.Load = load;
        SendToKnowing(e.Id, LoadOf(e));
    }

    private static FieldLoadMsg LoadOf(ServerEntity e) => e.Gear?.Load is { IsEmpty: false } load ? new(e.Id, load.Id, (ushort)load.Count) : new(e.Id, 0, 0);

    /// <summary>Was die Schar, die Säschare oder der Messerbalken in dieser Spalte zu tun fänden: das Feld (der Boden), auf Höhe der Füße, eine Stufe höher oder tiefer.</summary>
    private BlockPos? WorkFor(DraftGear g, int x, int z, double feetY)
    {
        if (g.Plow.Id == ItemIds.Plow) return Furrow(x, z, feetY);
        int y = (int)System.Math.Floor(feetY + 0.3) - 1;
        foreach (int dy in FurrowSteps)
        {
            var p = new BlockPos(x, y + dy, z);
            ushort above = _world.GetBlock(p.Offset(0, 1, 0));
            if (g.Plow.Id == FieldItems.Drill ? FieldMachines.Sowable(_world.GetBlock(p), above) : FieldMachines.Reapable(above)) return p;
        }
        return null;
    }

    /// <summary>
    /// Ein Stück weiter mit Säen oder Mähen, je Feld einen Punkt Abnutzung. Fremdes Land und alles hinter einem Zaun bleibt unberührt, ebenso die Felder neben der Bahn. Gibt
    /// zurück, ob etwas geschehen ist.
    /// </summary>
    private bool WorkField(ServerEntity e, DraftGear g, PlayerSession p, Vec3d share, Vec3d right)
    {
        bool drill = g.Plow.Id == FieldItems.Drill, worked = false;
        if (drill && g.Load.IsEmpty) return false;
        for (int i = 0; i < FieldMachines.Rows && !g.Plow.IsEmpty; i++)
        {
            var c = share + right * (i - (FieldMachines.Rows - 1) / 2.0);
            if (WorkFor(g, (int)System.Math.Floor(c.X), (int)System.Math.Floor(c.Z), e.Body.Position.Y) is not { } ground || !OpenGround(e.Body.Position, ground)
                || !ClaimAllows(p, ground, ClaimRight.All)) continue;
            if (drill ? !SowUnder(e, g, ground) : !ReapUnder(e, g, ground)) continue;
            g.Plow = Worn(g.Plow);
            worked = true;
        }
        return worked;
    }

    private bool SowUnder(ServerEntity e, DraftGear g, BlockPos ground)
    {
        var plant = ground.Offset(0, 1, 0);
        if (g.Load.IsEmpty || FieldMachines.DrillCrop(g.Load.Id) is not { } crop || !SowsNow(crop, plant)) return false;
        SetPlant(plant, crop.FirstStage);
        SoilSown(ground);
        SetLoad(e, g, g.Load.WithCount(g.Load.Count - 1));
        return true;
    }

    /// <summary>Gedeiht die Pflanze dort bei diesem Wetter? Sonst bliebe das Korn besser im Kasten.</summary>
    private bool SowsNow(CropDef crop, BlockPos plant) =>
        !_info.Settings.SeasonalWeather() || PlantTemperature(plant) is var t && Farming.CanGrow(crop, t) && !Farming.Damaging(crop, t);

    private bool ReapUnder(ServerEntity e, DraftGear g, BlockPos ground)
    {
        var plant = ground.Offset(0, 1, 0);
        if (Mown(plant) is not { IsEmpty: false } sheaves) return false;
        if (!FieldItems.IsSheaf(sheaves.Id)) // verkümmert: nur Halme
        {
            DropFromBlock(plant, sheaves);
            return true;
        }
        if (!g.Load.IsEmpty && (g.Load.Id != sheaves.Id || g.Load.Count + sheaves.Count > FieldMachines.TableSheaves)) ThrowBundle(e, g);
        SetLoad(e, g, sheaves.WithCount(sheaves.Count + (g.Load.IsEmpty ? 0 : g.Load.Count)));
        if (g.Load.Count >= FieldMachines.TableSheaves) ThrowBundle(e, g);
        return true;
    }

    /// <summary>Der volle Tisch: Das Bündel rutscht hinter der Maschine auf die Stoppeln. Wer hinterher geht, hebt es auf.</summary>
    private void ThrowBundle(ServerEntity e, DraftGear g)
    {
        var at = e.Body.Position - Draft.Ahead(g.Heading) * (Draft.ShareBehind(e.Body.HalfWidth) + 0.8);
        SpawnDroppedItem(at + new Vec3d(0, 0.5, 0), g.Load, Draft.Ahead(g.Heading) * -0.6, 0.6);
        SetLoad(e, g, ItemStack.Empty);
    }

    /// <summary>Schneidet eine reife Pflanze mit Halm: eine Garbe, neben Bienen (<see cref="PollinatedYield"/>) manchmal eine mehr. Leer, wenn dort nichts Reifes steht.</summary>
    private ItemStack Mown(BlockPos plant)
    {
        ushort id = _world.GetBlock(plant);
        if (!FieldMachines.Reapable(id)) return ItemStack.Empty;
        var crop = Farming.CropOf(id)!;
        var ground = plant.Offset(0, -1, 0);
        double yield = PollinatedYield(plant);
        if (!Soil.IsFarmland(_world.GetBlock(ground))) yield *= Farming.WildYield;
        else if (_soil.TryGetValue(ground, out var st))
        {
            // Kälte und Hitze kosten auch hier: Verkümmertes Korn füllt keine ganze Garbe
            if (_info.Settings.HarshWinters)
            {
                if (st.RipeCold) yield *= crop.ColdRipeMul;
                if (st.Stunted) yield *= crop.StuntMul;
            }
            SoilSown(ground);
        }
        SetPlant(plant, BlockIds.Air);
        int sheaves = BlockDrops.Amount(_rng, yield);
        return sheaves <= 0 ? new ItemStack(ItemIds.DryGrass, 1) : new ItemStack(FieldItems.SheafOf(crop), sheaves);
    }

    // ---------------- Für Tests und den Probelauf ----------------

    /// <summary>Was auf der Maschine hinter diesem Tier liegt.</summary>
    public ItemStack FieldLoadForTest(int entity)
    {
        var load = ItemStack.Empty;
        RunOnTick(() => load = _entities.Get(entity)?.Gear?.Load ?? ItemStack.Empty);
        return load;
    }

    public void SetFieldLoadForTest(int entity, ItemStack load) => RunOnTick(() =>
    {
        if (_entities.Get(entity) is { Gear: { } g } e) SetLoad(e, g, load);
    });
}
