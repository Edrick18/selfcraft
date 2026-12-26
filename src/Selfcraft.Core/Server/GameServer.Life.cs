using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Vintage-Treue 6, Teil 4: Sense (mäht bis zu sechs Pflanzen auf einmal) und gefühlte Temperatur (Kleidung, Raum, Feuer in der Nähe).
/// </summary>
public sealed partial class GameServer
{
    // ---------------- Sense ----------------

    /// <summary>Was die Sense mäht: hohes Gras und Feldfrüchte jeder Stufe (Vintage Story: Gras, Schilf, Feldfrüchte).</summary>
    public static bool Mowable(ushort id) => id is BlockIds.TallGrass or BlockIds.SavannaGrass || BlockIds.IsReed(id) && !WildStuffs.IsCutCattail(id) || Farming.CropOf(id) is not null;

    /// <summary>
    /// Ein Schwung mit der Sense: der getroffene Block ist schon ab, dazu bis zu fünf weitere in einem Feld von 3 × 2 Blöcken
    /// (quer zur Blickrichtung drei, in Blickrichtung zwei tief) auf derselben Höhe. Jede Pflanze kostet einen Punkt Haltbarkeit.
    /// </summary>
    private void Mow(PlayerSession s, BlockPos hit, ushort hitBlock, ToolInfo tool)
    {
        WearSelected(s); // für die getroffene Pflanze (zu weich, um sonst abzunutzen)
        var (fx, fz) = Facings.Dir(Doors.FacingFromYaw(s.Yaw));
        int sx = -fz, sz = fx;
        int mown = 1;
        for (int row = 0; row <= 1; row++)
        foreach (int side in (int[])[0, -1, 1])
        {
            if (row == 0 && side == 0) continue;
            if (mown >= Metals.ScytheReach || ItemRegistry.Tool(s.Inventory.SelectedStack.Id)?.Kind != ToolKind.Scythe) return;
            var p = new BlockPos(hit.X + fx * row + sx * side, hit.Y, hit.Z + fz * row + sz * side);
            ushort id = _world.GetBlock(p);
            if (!Mowable(id)) continue;
            _world.SetByPlayer(p, BlockIds.Air);
            BroadcastBlock(p, BlockIds.Air);
            foreach (var drop in Farming.CropOf(id) is not null ? RollCropDrops(p, id) : BlockDrops.Roll(id, tool, _rng))
                DropFromBlock(p, drop);
            CutGrass(p, id, tool);
            CutCattail(p, id);
            WearSelected(s);
            mown++;
        }
    }

    // ---------------- Gefühlte Temperatur ----------------

    /// <summary>Feuer, die wärmen (Vintage Story: Feuerstelle, Esse, Rennofen, Brenngrube, Glut; Fackeln nicht).</summary>
    public static bool IsHeatSource(ushort id) => Facings.Base(id) is BlockIds.ClayOvenLit or BlockIds.ClayOvenHot or BlockIds.CampfireLit or BlockIds.PitKilnLit or BlockIds.SmelterLit or BlockIds.BloomeryLit
        or BlockIds.ForgeLit or BlockIds.BlastHearthLit or BlockIds.FineryForgeLit or BlockIds.SteamEngineLit or BlockIds.CementationFurnaceLit or BlockIds.CokeOvenDoorLit or BlockIds.CharcoalPitLit or BlockIds.PitFire
        or BlockIds.CampfireEmbers || Stoves.IsLit(id) || Steam.IsBoiler(id) && Modern.IsOn(id);

    /// <summary>So weit wärmt ein Feuer (Blöcke); in einem geschlossenen Raum dreimal so weit (Vintage Story).</summary>
    public const int HeatRange = 3;

    /// <summary>Für Tests und den Probelauf: feste Lufttemperatur statt Klima, null = Klima.</summary>
    public double? AirTemperatureForTest { get; set; }

    /// <summary>Einmal je Sekunde: Raum, Feuer in der Nähe und gefühlte Temperatur des Spielers.</summary>
    private void UpdateFelt(PlayerSession s, BlockPos feet)
    {
        if (AirTemperatureForTest is { } t) s.Temperature = (float)t;
        s.Outside = s.Temperature;
        var room = new HashSet<BlockPos>();
        var found = Rooms.Find(_world, feet, room);
        s.InRoom = found.IsRoom;
        // Moderne: Klimagerät und Gewächshaus geben dem Raum seine eigene Luft; ein Kühlraum ist auch drinnen so kalt, wie er eingestellt ist
        var kept = s.InRoom ? RoomWith(feet) : null;
        double? keptAir = KeptClimate(kept, s.Temperature);
        if (keptAir is { } inside) s.Temperature = (float)inside;
        // Info-Tafel: was ein Fühler hier mäße. Der Körper rechnet im ungeheizten Keller weiter mit der Luft draußen
        // „Keller“ heißt er erst, wenn er überwiegend aus Erde und Stein ist, wie an der Truhe: Sonst wäre jede kleine Holzhütte einer
        s.Place = !s.InRoom ? RoomKind.Outdoors : kept is { Greenhouse: true } ? RoomKind.Greenhouse : found is { IsCellar: true, SoilWeight: > 0.5 } ? RoomKind.Cellar : RoomKind.Room;
        s.Inside = s.InRoom ? (float)(keptAir ?? UnkeptRoomAir(s.Outside, found, room)) : s.Outside;
        bool freezer = kept is { Units.Count: > 0 } && s.Temperature < Vitals.RoomMinimum;
        // Ab der Eisenzeit wärmt der Herd das ganze Haus, egal wie weit man von ihm weg ist
        bool house = s.InRoom && room.Any(HeatsRoom);
        int r = s.InRoom ? HeatRange * 3 : HeatRange;
        bool near = house;
        for (int dy = -r; dy <= r && !near; dy++)
        for (int dz = -r; dz <= r && !near; dz++)
        for (int dx = -r; dx <= r && !near; dx++)
        {
            var at = new BlockPos(feet.X + dx, feet.Y + dy, feet.Z + dz);
            ushort id = _world.GetBlock(at);
            near = IsHeatSource(id) || Stoves.Is(id) && EmbersAt(at); // Glut wärmt auch im Herd
        }
        s.NearHeat = near;
        double felt = Vitals.FeltTemperature(s.Temperature, ArmorRules.Warmth(s.Armor, _armorBook), s.InRoom && !freezer, near) - WetRules.Chill(s.Vitals.Wetness);
        if (house) felt = System.Math.Max(felt, Vitals.HeatedHouseMinimum);
        s.Felt = felt + (s.SleepPos is { } bed && Outfit.Heats(_world.GetBlock(bed)) ? Outfit.HeatedWarmth : s.SleepSpot?.Warmth ?? 0);
    }

    /// <summary>Steht hier ein Herd, der das Haus heizt, und brennt er, glimmt er oder steht er unter Dampf oder Strom?</summary>
    private bool HeatsRoom(BlockPos at)
    {
        ushort id = _world.GetBlock(at);
        return Stoves.Of(id) is { HeatsHouse: true } && (Stoves.IsLit(id) || EmbersAt(at));
    }

    /// <summary>Für Tests: Körpertemperatur, gefühlte Temperatur, Feuer in der Nähe, im Raum.</summary>
    public (float Body, double Felt, bool NearHeat, bool InRoom)? BodyForTest(string name) =>
        _players.Values.FirstOrDefault(p => p.Name == name) is { } s ? (s.Vitals.BodyTemperature, s.Felt, s.NearHeat, s.InRoom) : null;

    /// <summary>Für den Probelauf: Inventar und Rüstung leeren (nach vielen Schritten ist es voll, die Bronzerüstung belegt die Felder).</summary>
    public void ClearInventoryForTest(string name) => RunOnTick(() =>
    {
        if (_players.Values.FirstOrDefault(p => p.Name == name) is not { } s) return;
        var worn = KeepBagsForTest ? Enumerable.Range(Inventory.FirstBag, Inventory.BagSlots).Select(i => s.Inventory[i].Id).ToArray() : [];
        s.Inventory.Clear();
        for (int i = 0; i < worn.Length; i++)
            if (worn[i] != 0) s.Inventory.SwapBag(Inventory.FirstBag + i, new ItemStack(worn[i], 1));
        Array.Fill(s.Armor, ItemStack.Empty);
        s.OffHand = s.Cursor = ItemStack.Empty; // auch was am Mauszeiger und im Raster liegt: Sonst fällt es beim Schließen des Fensters noch zu Boden
        Array.Fill(s.Grid, ItemStack.Empty);
        SendInventory(s);
    });

    /// <summary>Für Tests und den Probelauf: ein Feld für Rüstung oder Kleidung setzen (0 = leer).</summary>
    public void SetArmorForTest(string name, int slot, ushort id) => RunOnTick(() =>
    {
        if (_players.Values.FirstOrDefault(p => p.Name == name) is not { } s) return;
        s.Armor[slot] = id == 0 ? ItemStack.Empty : new ItemStack(id, 1);
        SendInventory(s);
    });

    /// <summary>Für Tests: ein Inventarfeld setzen (etwa eine fast leer gewaschene Pfanne).</summary>
    public void SetSlotForTest(string name, int slot, ItemStack stack) => RunOnTick(() =>
    {
        if (_players.Values.FirstOrDefault(p => p.Name == name) is not { } s) return;
        s.Inventory.SetSlot(slot, stack);
        SendInventory(s);
    });

    /// <summary>Für Tests: wie warm der Körper ist.</summary>
    public float BodyTemperatureForTest(string name) => _players.Values.FirstOrDefault(p => p.Name == name)?.Vitals.BodyTemperature ?? -1;

    /// <summary>Für Tests: Körpertemperatur setzen.</summary>
    public void SetBodyTemperatureForTest(string name, float value)
    {
        if (_players.Values.FirstOrDefault(p => p.Name == name) is { } s) s.Vitals.BodyTemperature = value;
    }
}
