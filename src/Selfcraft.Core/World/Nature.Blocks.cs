using Selfcraft.Core.Content;

namespace Selfcraft.Core.World;

// Die Blöcke der Gruppe Natur und ihre Kacheln (gemalt in TextureAtlas.Nature.cs, Körper in Models.Nature.cs)
public static partial class Nature
{
    // ---------------- Kacheln ----------------

    public const int TileMilfoil = 0, TileSeaLace = 6, TileIrishMoss = 7, TileEelgrass = 8, TileCoral = 11, TileDead = 34, TileSponge = 41, TileArms = 49, TileFoot = 59,
        TileCrust = 69, TileRibbon = 75, TileFringe = 79, TileShroom = 85, TileWormFan = 89, TileWormRed = 90, TileWormTube = 91, TileRock = 92, TileCobble = 95,
        TileMat = 96, TileLichen = 100, TileHaySide = 104, TileHayEnd = 105, TileHide = 106, TileOldBone = 107, TileTuleStalk = 108, TileTuleSpike = 109, TileTuleRoot = 110,
        TileThatch = 111, TileBracelet = 112, TileBranchy = 113, TileCount = TileBranchy + 13;

    public static int Tile(int k) => BlockRegistry.TileNature0 + k;

    public static bool IsTile(int tile) => tile >= BlockRegistry.TileNature0 && tile < BlockRegistry.TileNature0 + TileCount;

    /// <summary>Kachel des bleichen Skeletts je Wuchs; der Tisch ist aus demselben Stoff wie der Teller, alle Schwämme teilen sich eine.</summary>
    public static int DeadTile(ReefForm form) => Tile(TileDead + (form >= ReefForm.Lump ? 6 : form == ReefForm.Table ? (int)ReefForm.Plate : (int)form));

    /// <summary>Steinflächen, die der Mesher drehen und spiegeln darf (<c>TextureAtlas.Orientation</c>).</summary>
    public static int? Turns(int tile) => !IsTile(tile) ? null : tile - Tile(0) is >= TileRock and < TileLichen or >= TileBranchy ? 2 : 0;

    // ---------------- Blöcke ----------------

    private static BlockDef Wet(ushort id, string key, string name, int tile, float hardness, byte high, BlockMaterial material, byte inset = 1) =>
        new(id, key, name, RenderKind.Model, false, hardness, ItemOf(id), Tile(tile), Tile(tile), Tile(tile))
        {
            LightOpacity = BlockDef.WaterOpacity, NeedsSupport = true, Material = material, Replaceable = material == BlockMaterial.Plant,
            Box = (inset, 0, inset, (byte)(16 - inset), high, (byte)(16 - inset)),
        };

    private static BlockDef Dry(ushort id, string key, string name, int tile, float hardness, byte high, BlockMaterial material, byte inset = 1) =>
        new(id, key, name, RenderKind.Model, false, hardness, ItemOf(id), Tile(tile), Tile(tile), Tile(tile))
            { NeedsSupport = true, Material = material, Box = (inset, 0, inset, (byte)(16 - inset), high, (byte)(16 - inset)) };

    private static BlockDef Full(ushort id, string key, string name, int top, int side, float hardness, BlockMaterial material) =>
        new(id, key, name, RenderKind.Opaque, true, hardness, ItemOf(id), Tile(top), Tile(side), Tile(top)) { Material = material };

    private static byte HighOf(ReefForm form) => form switch { ReefForm.Brain or ReefForm.Lump => 9, ReefForm.Plate or ReefForm.Table => 12, _ => 14 };

    private static IEnumerable<BlockDef> Defs()
    {
        // ---------------- im Wasser ----------------
        BlockDef Weed(ushort id, string key, string name, int tile) => Wet(id, key, name, tile, 0.1f, 16, BlockMaterial.Plant, 2);
        yield return Weed(BlockIds.SpikedMilfoil, "spiked_milfoil", "Ähriges Tausendblatt", TileMilfoil);
        yield return Weed(BlockIds.NorthernMilfoil, "northern_milfoil", "Nordisches Tausendblatt", TileMilfoil + 2);
        yield return Weed(BlockIds.ParrotFeather, "parrot_feather", "Brasilianisches Tausendblatt", TileMilfoil + 4);
        yield return Weed(BlockIds.SeaLace, "sea_lace", "Meersaite", TileSeaLace);
        yield return Weed(BlockIds.IrishMoss, "irish_moss", "Knorpeltang", TileIrishMoss);
        (string Key, string Name)[] grass = [("yellow", "gelb"), ("orange", "orange"), ("red", "rot")];
        for (int c = 0; c < grass.Length; c++)
            yield return Weed((ushort)(BlockIds.ColouredEelgrass + c), "eelgrass_" + grass[c].Key, $"Seegras, {grass[c].Name}", TileEelgrass + c);
        for (int i = 0; i < Corals.Length; i++)
            yield return Wet(Coral(i), "coral_" + Corals[i].Key, Corals[i].Name, TileCoral + i, 0.8f, HighOf(Corals[i].Form), BlockMaterial.Stone);
        (string Key, string Name)[] sponges = [("lump", "Knollenschwamm"), ("smooth", "Glattschwamm"), ("vase", "Kelchschwamm")];
        for (int s = 0; s < 3; s++)
        for (int c = 0; c < SpongeColours.Length; c++)
            yield return Wet(Sponge(s, c), $"sponge_{sponges[s].Key}_{SpongeColours[c].Key}", $"{sponges[s].Name}, {SpongeColours[c].Name}", TileSponge + (s == 1 ? 4 : 0) + c, 0.4f,
                (byte)(s == 0 ? 8 : s == 1 ? 11 : 13), BlockMaterial.Stone);
        for (int i = 0; i < Anemones.Length; i++)
            yield return Wet((ushort)(BlockIds.MoreAnemone0 + i), "sea_anemone_" + Anemones[i].Key, $"Seeanemone, {Anemones[i].Name}", TileArms + i, 0.4f, 9, BlockMaterial.Stone);
        for (int i = 0; i < CrustColours.Length; i++)
            yield return Wet((ushort)(BlockIds.ReefCrust0 + i), "reef_crust_" + CrustColours[i].Key, $"Korallenkruste, {CrustColours[i].Name}", TileCrust + i, 0.4f, 3, BlockMaterial.Stone);
        for (int i = 0; i < RibbonColours.Length; i++)
            yield return Wet((ushort)(BlockIds.ReefRibbon0 + i), "reef_ribbon_" + RibbonColours[i].Key, $"Riffrüschen, {RibbonColours[i].Name}", TileRibbon + i, 0.2f, 6, BlockMaterial.Plant);
        for (int i = 0; i < FringeColours.Length; i++)
            yield return Wet((ushort)(BlockIds.ReefFringe0 + i), "reef_fringe_" + FringeColours[i].Key, $"Rifffransen, {FringeColours[i].Name}", TileFringe + i, 0.2f, 7, BlockMaterial.Plant);
        for (int i = 0; i < ShroomColours.Length; i++)
            yield return Wet((ushort)(BlockIds.WaterShroom0 + i), "water_shroom_" + ShroomColours[i].Key, $"Pilzkorallen, {ShroomColours[i].Name}", TileShroom + i, 0.3f, 6, BlockMaterial.Stone);
        yield return Wet(BlockIds.FanWorms, "fan_worms", "Fächerwürmer", TileWormFan, 0.3f, 9, BlockMaterial.Stone);
        yield return Wet(BlockIds.BoneWorms, "bone_worms", "Knochenwürmer", TileWormRed, 0.3f, 6, BlockMaterial.Stone);
        for (int f = 0; f < DeadForms.Length; f++)
        {
            int tile = DeadTile((ReefForm)f) - Tile(0);
            yield return Wet(Dead((ReefForm)f, true), $"dead_{DeadForms[f].Key}_water", DeadForms[f].Name, tile, 0.6f, HighOf((ReefForm)f), BlockMaterial.Stone);
        }

        // ---------------- an Land ----------------
        for (int f = 0; f < DeadForms.Length; f++)
            yield return Dry(Dead((ReefForm)f), "dead_" + DeadForms[f].Key, DeadForms[f].Name, DeadTile((ReefForm)f) - Tile(0), 0.6f, HighOf((ReefForm)f), BlockMaterial.Stone);
        for (int c = 0; c < RockColours.Length; c++)
            yield return Full((ushort)(BlockIds.MoreReefRock + c), "reef_rock_" + RockColours[c].Key, $"Korallenfels, {RockColours[c].Name}", TileRock + c, TileRock + c, 1.6f, BlockMaterial.Stone);
        yield return Full(BlockIds.CoralCobble, "coral_cobble", "Korallen-Bruchstein", TileCobble, TileCobble, 2f, BlockMaterial.Stone) with { NeedsTool = true, MinTier = BlockRegistry.RockTier };
        yield return new BlockDef(BlockIds.CoralFence, "coral_fence", "Korallenzaun", RenderKind.Pipe, true, 1.5f, BlockIds.CoralFence, Tile(TileCobble), Tile(TileCobble), Tile(TileCobble))
            { Material = BlockMaterial.Stone };
        for (int m = 0; m < Mats.Length; m++)
            yield return Full(Mat(m), $"bacterial_mat_{Mats[m].Celsius}", $"Bakterienmatte, {Mats[m].Colour} ({Mats[m].Celsius} °C)", TileMat + m, TileMat + m, 0.6f, BlockMaterial.Soil);
        yield return Dry(BlockIds.BeardLichen, "beard_lichen", "Bartflechte", TileLichen, 0.2f, 16, BlockMaterial.Plant, 4) with { NeedsSupport = false };
        yield return Dry(BlockIds.LaceLichen, "lace_lichen", "Spitzenflechte", TileLichen + 2, 0.2f, 16, BlockMaterial.Plant, 4) with { NeedsSupport = false };
        for (int axis = 0; axis < 3; axis++)
            yield return Full((ushort)(BlockIds.OldHay + axis), "old_hay" + (axis == 0 ? "" : "_" + axis), "Altes Heu", TileHayEnd, TileHaySide, 0.25f, BlockMaterial.Plant);
        for (int k = 0; k < Carcasses.Length; k++)
        for (int f = 0; f < 4; f++)
            yield return Dry(Carcass(k, f), $"dry_carcass_{Carcasses[k].Key}{(f == 0 ? "" : "_" + f)}", Carcasses[k].Name, TileHide, 0.6f, Carcasses[k].High, BlockMaterial.None);
        yield return Dry(BlockIds.Tule, "tule", "Teichbinse", TileTuleStalk, 0.25f, 16, BlockMaterial.Plant, 2) with { Replaceable = true };
        yield return Dry(BlockIds.TuleCut, "tule_cut", "Geschnittene Teichbinse", TileTuleStalk, 0.15f, 5, BlockMaterial.Plant, 2) with { Replaceable = true };
        yield return Dry(BlockIds.TuleRoot, "tule_root", "Teichbinsenwurzel", TileTuleRoot, 0.15f, 5, BlockMaterial.Plant, 3);
        for (int i = 0; i < BranchyKinds.Length; i++)
        {
            string leaf = BranchyKinds[i] switch
            {
                TreeKind.Birch => "Verzweigtes Birkenlaub", TreeKind.Pine => "Verzweigte Kiefernnadeln", TreeKind.Maple => "Verzweigtes Ahornlaub",
                TreeKind.Larch => "Verzweigte Lärchennadeln", TreeKind.Walnut => "Verzweigtes Walnusslaub", TreeKind.Acacia => "Verzweigtes Akazienlaub",
                TreeKind.BaldCypress => "Verzweigte Sumpfzypressennadeln", TreeKind.MedCypress => "Verzweigtes Mittelmeerzypressenlaub",
                TreeKind.Redwood => "Verzweigte Mammutbaumnadeln", TreeKind.Kapok => "Verzweigtes Kapoklaub", TreeKind.Ebony => "Verzweigtes Ebenholzlaub",
                TreeKind.Purpleheart => "Verzweigtes Purpurherzlaub", _ => "Verzweigtes Crimson-King-Ahornlaub",
            };
            int t = Tile(TileBranchy + i);
            yield return new BlockDef(Branchy(BranchyKinds[i]), "leaves_branchy_" + BranchyKinds[i].ToString().ToLowerInvariant(), leaf, RenderKind.Opaque, true, 0.56f, BlockIds.Air, t, t, t)
                { LightOpacity = BlockDef.LeafOpacity, SeasonTinted = Tinted(BranchyKinds[i]), Material = BlockMaterial.Leaves };
        }
    }

    /// <summary>Färbt sich das Laub dieser Art mit den Jahreszeiten? Wie sein gewöhnliches Laub (<c>Blocks.Life.cs</c>, <c>Blocks.Woods.cs</c>).</summary>
    private static bool Tinted(TreeKind kind) => kind is TreeKind.Birch or TreeKind.Maple or TreeKind.Larch or TreeKind.Walnut or TreeKind.BaldCypress;

    /// <summary>Hängt an <paramref name="all"/> die Blöcke der Gruppe an, mit Lücken dazwischen.</summary>
    internal static BlockDef[] Append(BlockDef[] all, BlockDef gap)
    {
        var list = new List<BlockDef>(all);
        foreach (var def in Defs())
        {
            if (list.Count > def.Id) throw new InvalidOperationException($"Naturblock {def.Key} überschneidet sich");
            while (list.Count < def.Id) list.Add(gap);
            list.Add(def);
        }
        return [.. list];
    }
}
