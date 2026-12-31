using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;
using Grid = Selfcraft.Core.Items.Recipes;

namespace Selfcraft.Core.Content;

/// <summary>
/// Paket House (28): Küche, Bad, Wohnen und Lampen. Küchenzeile, Geschirr, Waschbecken, Wanne, Dusche, Toilette, Spiegel, Waschmaschine, Sofa, Schränkchen, Uhren, Kamin,
/// Radio, Ventilatoren und elektrische Lampen. Kennungen in <see cref="HouseIds"/>, Formen in Models.House*.cs, Verhalten in GameServer.House*.cs.
/// </summary>
public sealed partial class HousePack : ContentPack
{
    public override ContentId Id => ContentId.House;

    // eigene Bereiche hinter denen der anderen Pakete
    public override ushort FirstItem => HouseIds.FirstItem;
    public override ushort FirstBlock => HouseIds.First;
    public override int FirstRecipe => HouseIds.FirstRecipe;
    public override int FirstProbe => HouseIds.FirstProbe;
    public override int ItemSpan => HouseIds.EndItem - HouseIds.FirstItem;
    public override int BlockSpan => HouseIds.End - HouseIds.First;
    public override int RecipeSpan => HouseIds.Recipes;

    public override IEnumerable<ItemDef> Items() =>
    [
        new(HouseIds.RawCeramic, "raw_sanitary_ceramic", "Ungebrannte Sanitärkeramik", BlockRegistry.TileFireClayFace),
        new(HouseIds.Ceramic, "sanitary_ceramic", "Sanitärkeramik", Tile(TileGlaze)),
    ];

    // ---------------- Namen ----------------

    private static string FrontKey(int front) => front < HouseIds.Lacquers ? HouseIds.Lacks[front].Key : HomeIds.WoodKey(HouseIds.FrontWoods[front - HouseIds.Lacquers]);

    /// <summary>Kennwort und Name einer Ausführung. Die Namen stehen aus, damit jeder eine englische Fassung findet.</summary>
    public static (string Key, string Name) Named(HouseKind k, int style)
    {
        bool painted = style < HouseIds.Lacquers, pink = style == HomeIds.Pink, rose = style == 2;
        string front = painted ? HouseIds.Lacks[style].Name : style < HouseIds.Fronts ? HomeIds.WoodName(HouseIds.FrontWoods[style - HouseIds.Lacquers]) : "",
            glaze = style < HouseIds.Ceramics.Length ? HouseIds.Ceramics[style].Name : "", cloth = style < Dyes.Count ? Dyes.Adjective((Dye)style) : "", wood = style < HomeIds.Woods ? HomeIds.WoodName(style) : "";
        string OfFront() => $"{k.Key}_{FrontKey(style)}";
        string OfGlaze() => $"{k.Key}_{HouseIds.Ceramics[style].Key}";
        string OfWood(int w) => $"{k.Key}_{HomeIds.WoodKey(w)}";
        string OfCloth(int c) => $"{k.Key}_{HomeIds.ClothKey(c)}";
        return k.Part switch
        {
            HousePart.Base => (OfFront(), painted ? $"{front}er Unterschrank" : $"Unterschrank aus {front}"),
            HousePart.Drawers => (OfFront(), painted ? $"{front}er Schubladenschrank" : $"Schubladenschrank aus {front}"),
            HousePart.Sink => (OfFront(), painted ? $"{front}er Spülschrank" : $"Spülschrank aus {front}"),
            HousePart.WallCabinet => (OfFront(), painted ? $"{front}er Hängeschrank" : $"Hängeschrank aus {front}"),
            HousePart.Crockery => HouseIds.Wares[style],
            HousePart.Basin => (OfGlaze(), rose ? "Rosa Waschbecken" : $"{glaze}es Waschbecken"),
            HousePart.Tub => (OfGlaze(), rose ? "Rosa Badewanne" : $"{glaze}e Badewanne"),
            HousePart.Shower => (k.Key, "Dusche"),
            HousePart.Toilet => (OfGlaze(), rose ? "Rosa Toilette" : $"{glaze}e Toilette"),
            HousePart.Mirror => HouseIds.Mirrors[style],
            HousePart.TowelRail => (OfCloth(style), pink ? "Rosa Handtuchhalter" : $"{cloth}er Handtuchhalter"),
            HousePart.Washer => (k.Key, "Waschmaschine"),
            HousePart.Sofa => style == HouseIds.LeatherSofa ? ($"{k.Key}_leather", "Ledersofa") : (OfCloth(style), pink ? "Rosa Sofa" : $"{cloth}es Sofa"),
            HousePart.Dresser => (OfWood(style), $"Kommode aus {wood}"),
            HousePart.Nightstand => (OfWood(style), $"Nachttisch aus {wood}"),
            HousePart.CoatRack => (OfWood(style), $"Garderobe aus {wood}"),
            HousePart.WallClock => HouseIds.Clocks[style],
            HousePart.TallClock => (OfWood(HouseIds.ClockWoods[style]), $"Standuhr aus {HomeIds.WoodName(HouseIds.ClockWoods[style])}"),
            HousePart.Fireplace => HouseIds.Hearths[style],
            HousePart.Radio => HouseIds.Radios[style],
            HousePart.CeilingFan => HouseIds.CeilingFans[style],
            HousePart.StandFan => (k.Key, "Standventilator"),
            HousePart.Tube => (k.Key, "Leuchtröhre"),
            HousePart.Spot => HouseIds.Spots[style],
            HousePart.ArcLamp => (k.Key, "Bogenlampe"),
            HousePart.TableLamp => (OfCloth(HouseIds.Shades[style]), HouseIds.Shades[style] == HomeIds.Pink ? "Rosa Tischlampe" : $"{Dyes.Adjective((Dye)HouseIds.Shades[style])}e Tischlampe"),
            HousePart.PathLight => (k.Key, "Wegleuchte"),
            HousePart.LampPost => HouseIds.Posts[style],
            HousePart.Fairy => HouseIds.Fairies[style],
            _ => HouseIds.WallLights[style],
        };
    }

    // ---------------- Blöcke ----------------

    public override IEnumerable<BlockDef> Blocks()
    {
        foreach (var k in HouseIds.Kinds)
            for (int n = 0; n < k.Count; n++)
            {
                ushort id = (ushort)(k.First + n);
                var s = HouseIds.Of(id);
                var (key, name) = Named(k, s.Style);
                int within = n % k.PerStyle, tile = TileFor(s);
                bool lit = k.IsPowered && k.Light > 0 && s.Phase == HouseIds.On && s.Half == k.LitHalf || k.Part == HousePart.Fireplace && s.Phase == 1;
                yield return new BlockDef(id, within == 0 ? key : $"{key}_{within}", name, HouseShapes.Joins(id) ? RenderKind.Pipe : RenderKind.Model, HouseShapes.IsSolid(k.Part), Hardness(k.Part),
                    HouseIds.ItemOf(id), tile, tile, tile)
                {
                    Material = MaterialOf(k.Part), Interactable = IsUsable(s), Box = BoxOf(s), LightEmission = lit ? k.Light : (byte)0,
                };
            }
    }

    /// <summary>Kachel für Splitter und Schritte; das Bild im Fach ist das Modell selbst.</summary>
    private static int TileFor(HouseSpot s) => s.Kind.Part switch
    {
        HousePart.Base or HousePart.Drawers or HousePart.Sink or HousePart.WallCabinet => s.Style < HouseIds.Lacquers ? Tile(TileLacquer + s.Style) : HomeIds.WoodTile(HouseIds.FrontWoods[s.Style - HouseIds.Lacquers]),
        HousePart.Crockery => s.Style is 5 or HouseIds.WareBowl ? HomeIds.WoodTile(5) : Tile(TilePorcelain),
        HousePart.Basin or HousePart.Tub or HousePart.Toilet => Tile(TileGlaze + s.Style),
        HousePart.Shower => Tile(TileTiles),
        HousePart.Mirror => Tile(TileMirror),
        HousePart.TowelRail => Tile(TileTowel + s.Style),
        HousePart.Washer => Tile(TileLacquer),
        HousePart.Sofa => Tile(TileCover + s.Style),
        HousePart.Dresser or HousePart.Nightstand or HousePart.CoatRack => HomeIds.WoodTile(s.Style),
        HousePart.TallClock => HomeIds.WoodTile(HouseIds.ClockWoods[s.Style]),
        HousePart.WallClock => Tile(TileFace + s.Style),
        HousePart.Fireplace => Tile(s.Style switch { 0 => TileBrickwork, 1 => TileRubble, _ => TileMarble }),
        HousePart.Radio => Tile(s.Style == 0 ? TileBakelite : TileGlaze + 1),
        HousePart.TableLamp => Tile(TileShade + s.Style),
        _ => Tile(TileSteel),
    };

    private static float Hardness(HousePart part) => part switch
    {
        HousePart.Crockery => 0.2f,
        HousePart.TowelRail or HousePart.WallClock or HousePart.Fairy or HousePart.TableLamp or HousePart.Radio or HousePart.CoatRack => 0.4f,
        HousePart.Mirror or HousePart.Tube or HousePart.Spot or HousePart.WallLight or HousePart.PathLight => 0.5f,
        HousePart.Fireplace => 1.6f,
        HousePart.LampPost or HousePart.Washer or HousePart.Tub => 1.4f,
        _ => 1,
    };

    private static BlockMaterial MaterialOf(HousePart part) => part switch
    {
        HousePart.Base or HousePart.Drawers or HousePart.Sink or HousePart.WallCabinet or HousePart.Sofa or HousePart.Dresser or HousePart.Nightstand or HousePart.CoatRack or HousePart.TallClock => BlockMaterial.Wood,
        HousePart.Tub or HousePart.Basin or HousePart.Toilet or HousePart.Shower or HousePart.Washer or HousePart.Fireplace or HousePart.LampPost or HousePart.PathLight or HousePart.StandFan or HousePart.CeilingFan => BlockMaterial.Stone,
        _ => BlockMaterial.None,
    };

    /// <summary>Tut ein Rechtsklick etwas? Bei Geschirr nur auf dem Teller und in der Obstschale.</summary>
    private static bool IsUsable(HouseSpot s) => s.Kind.Part != HousePart.Crockery || s.Style is HouseIds.WarePlate or HouseIds.WareBowl;

    private static readonly byte[] WareHeights = [6, 2, 8, 5, 11, 13, 5, 9];

    private static (byte, byte, byte, byte, byte, byte) BoxOf(HouseSpot s)
    {
        (byte, byte, byte, byte, byte, byte) At(int x0, int y0, int z0, int x1, int y1, int z1)
        {
            var (ax, az, bx, bz) = Anvils.TurnRect(s.Facing, x0, z0, x1, z1);
            return ((byte)ax, (byte)y0, (byte)az, (byte)bx, (byte)y1, (byte)bz);
        }
        return s.Kind.Part switch
        {
            HousePart.WallCabinet => At(0, 0, 0, 16, 16, 8),
            HousePart.Crockery => At(1, 0, 3, 15, WareHeights[s.Style], 13),
            HousePart.Basin => At(1, 2, 0, 15, 15, 12),
            HousePart.Toilet => At(3, 0, 0, 13, 15, 14),
            HousePart.Mirror => At(0, 0, 0, 16, 16, s.Style == 2 ? 5 : 2),
            HousePart.TowelRail => At(0, 1, 0, 16, 14, 4),
            HousePart.CoatRack => At(0, 10, 0, 16, 16, 7),
            HousePart.WallClock => At(1, 1, 0, 15, 15, 3),
            HousePart.TallClock => At(2, 0, 0, 14, 16, 13),
            HousePart.Radio => At(1, 0, 4, 15, 10, 12),
            HousePart.CeilingFan => At(4, 4, 4, 12, 16, 12),
            HousePart.StandFan => At(3, 0, 3, 13, 16, 12),
            HousePart.Tube => s.Mount == Mount.Ceiling ? At(0, 12, 4, 16, 16, 12) : At(0, 8, 0, 16, 16, 4),
            HousePart.Spot => s.Mount switch { Mount.Ceiling => At(4, 6, 4, 12, 16, 12), Mount.Wall => At(4, 4, 0, 12, 13, 12), _ => At(4, 0, 3, 12, 10, 12) },
            HousePart.ArcLamp => s.Half == 0 ? At(5, 0, 0, 11, 16, 7) : At(4, 0, 3, 12, 14, 16),
            HousePart.TableLamp => At(3, 0, 3, 13, 15, 13),
            HousePart.PathLight => At(5, 0, 5, 11, 13, 11),
            HousePart.LampPost => s.Half == 1 ? (s.Style == 0 ? At(3, 0, 6, 13, 16, 10) : At(6, 0, 6, 10, 16, 10)) : s.Half == 0 ? At(4, 0, 4, 12, 16, 12) : s.Style == 0 ? At(3, 0, 6, 13, 16, 10) : At(5, 0, 6, 11, 13, 16),
            HousePart.Fairy => s.Mount == Mount.Ceiling ? At(0, 8, 6, 16, 16, 10) : At(0, 6, 0, 16, 14, 3),
            HousePart.WallLight => At(5, 2, 0, 11, 14, 8),
            _ => (0, 0, 0, 16, 16, 16),
        };
    }

    // ---------------- Stapel ----------------

    private static ushort[] Of(params HousePart[] parts) => [.. parts.SelectMany(HouseIds.Items)];

    public override IEnumerable<(int Size, ushort[] Items)> StackRows() =>
    [
        (1, Of(HousePart.Tub, HousePart.Shower, HousePart.Washer, HousePart.TallClock, HousePart.Fireplace)),
        (4, Of(HousePart.Basin, HousePart.Toilet, HousePart.Sofa, HousePart.StandFan, HousePart.CeilingFan, HousePart.Radio, HousePart.ArcLamp, HousePart.LampPost, HousePart.Dresser)),
        (16, Of(HousePart.Base, HousePart.Drawers, HousePart.Sink, HousePart.WallCabinet, HousePart.Crockery, HousePart.Mirror, HousePart.TowelRail, HousePart.Nightstand, HousePart.CoatRack, HousePart.WallClock)),
        (32, Of(HousePart.Tube, HousePart.Spot, HousePart.TableLamp, HousePart.PathLight, HousePart.Fairy, HousePart.WallLight)),
    ];

    public override IEnumerable<ushort> WholeStacks() => [HouseIds.RawCeramic, HouseIds.Ceramic];

    // ---------------- Rezepte ----------------

    public override IEnumerable<Recipe> Recipes()
    {
        const ushort board = Grid.AnyBoard, gear = Grid.AnyGear, rockWall = Grid.AnyRockWall, ceramic = HouseIds.Ceramic, sheet = ItemIds.StainlessSheet, brass = ItemIds.BrassSheet, screws = ItemIds.Screws,
            rod = ItemIds.SteelRod, steel = ItemIds.SteelPlate, iron = ItemIds.IronPlate, wire = ItemIds.CopperWire, coil = ItemIds.Coil, pipe = BlockIds.WaterPipe, glass = ItemIds.Glass,
            motor = BlockIds.ElectricMotor, chip = ItemIds.ControlBoard, plastic = ItemIds.SyntheticFiber, resin = ItemIds.Resin, brick = ItemIds.Brick, fireBrick = ItemIds.FireBrick, linen = ItemIds.Linen,
            feather = ItemIds.Feather, stick = ItemIds.Stick;
        ushort bulb = ElectricLamps.Kinds[0].First;
        static ushort Color(Dye d) => ItemIds.DyeOf(d);
        static ushort It(HousePart part, int style = 0) => HouseIds.Make(part, style);
        static Recipe R(int id, ushort output, int count, string shape, params (ushort Item, int Count)[] parts) =>
            new(id, new ItemStack(output, count), [.. parts.Select(p => p.Item)]) { Shape = shape, Amounts = [.. parts.Select(p => p.Count)], Exact = true };

        int no = FirstRecipe;
        // Keramik: Feuerton mit Glasgemenge für die Glasur, dann in die Brenngrube
        yield return R(no, HouseIds.RawCeramic, 2, "##/##", (ItemIds.FireClay, 2), (ItemIds.FireClay, 2), (ItemIds.FireClay, 2), (ItemIds.GlassBatch, 1));

        // Küche: Front aus lackierten Brettern oder aus dem Holz selbst, dieses geölt mit Harz
        for (int f = 0; f < HouseIds.Fronts; f++)
        {
            bool lacquer = f < HouseIds.Lacquers;
            ushort wood = lacquer ? board : Boards.Of(HouseIds.FrontWoods[f - HouseIds.Lacquers]), finish = lacquer ? Color(FrontDyes[f]) : resin;
            yield return R(no + 10 + f, It(HousePart.Base, f), 2, "###/###/###", (wood, 2), (wood, 2), (wood, 2), (wood, 1), (finish, 1), (wood, 1), (wood, 1), (screws, 1), (wood, 1));
            yield return R(no + 20 + f, It(HousePart.Drawers, f), 1, "#/#/#", (screws, 1), (It(HousePart.Base, f), 1), (board, 2));
            yield return R(no + 30 + f, It(HousePart.Sink, f), 1, "#/#/#", (sheet, 1), (It(HousePart.Base, f), 1), (pipe, 1));
            yield return R(no + 40 + f, It(HousePart.WallCabinet, f), 2, "###/###", (wood, 2), (wood, 2), (wood, 2), (screws, 1), (finish, 1), (screws, 1));
        }
        no = FirstRecipe + 50;
        yield return R(no, It(HousePart.Crockery, 0), 2, "#/#", (ceramic, 2), (ceramic, 1));
        yield return R(no + 1, It(HousePart.Crockery, 1), 4, "##", (ceramic, 1), (sheet, 1));
        yield return R(no + 2, It(HousePart.Crockery, 2), 2, "##/_#", (ceramic, 1), (Color(Dye.Blue), 1), (ceramic, 1));
        yield return R(no + 3, It(HousePart.Crockery, 3), 4, "#_#/#_#", (glass, 1), (glass, 1), (glass, 1), (glass, 1));
        yield return R(no + 4, It(HousePart.Crockery, 4), 2, "_#_/#_#/_#_", (glass, 1), (glass, 1), (glass, 1), (glass, 1));
        yield return R(no + 5, It(HousePart.Crockery, 5), 1, "##/##", (steel, 1), (plastic, 1), (board, 2), (board, 2));
        yield return new(no + 6, new ItemStack(It(HousePart.Crockery, HouseIds.WareBowl), 1), [board, board, board, board, board], ToolKind.Knife) { Shape = "#T#/###", Exact = true };
        yield return R(no + 7, It(HousePart.Crockery, 7), 1, "#_#/###", (rod, 1), (rod, 1), (rod, 1), (sheet, 1), (rod, 1));

        // Bad
        no = FirstRecipe + 70;
        for (int c = 0; c < HouseIds.Ceramics.Length; c++)
        {
            ushort glaze = Color(CeramicDyes[c]);
            yield return R(no + c, It(HousePart.Basin, c), 1, "###/_#_", (ceramic, 1), (glaze, 1), (ceramic, 1), (pipe, 1));
            yield return R(no + 5 + c, It(HousePart.Tub, c), 1, "#_#/###/#_#", (ceramic, 2), (pipe, 1), (ceramic, 3), (glaze, 1), (ceramic, 3), (brass, 1), (brass, 1));
            yield return R(no + 10 + c, It(HousePart.Toilet, c), 1, "#_/##/#_", (ceramic, 1), (ceramic, 2), (glaze, 1), (pipe, 1));
        }
        yield return R(no + 15, It(HousePart.Shower), 1, "###/###/###", (glass, 2), (sheet, 1), (glass, 2), (glass, 2), (pipe, 2), (glass, 2), (ceramic, 1), (sheet, 1), (ceramic, 1));
        yield return R(no + 16, It(HousePart.Mirror, 0), 1, "_#_/###/_#_", (board, 1), (board, 1), (glass, 2), (board, 1), (sheet, 1));
        yield return R(no + 17, It(HousePart.Mirror, 1), 1, "#/#/#", (brass, 1), (glass, 2), (sheet, 1));
        yield return R(no + 18, It(HousePart.Mirror, 2), 1, "#/#/#", (It(HousePart.Mirror, 0), 1), (board, 3), (screws, 1));
        for (int c = 0; c < HomeIds.Cloths; c++)
            yield return R(no + 20 + c, It(HousePart.TowelRail, c), 2, "###/_#_", (screws, 1), (rod, 1), (screws, 1), (HomeIds.LinenOf(c), 2));
        yield return R(no + 35, It(HousePart.Washer), 1, "###/###/###", (steel, 2), (chip, 1), (steel, 2), (pipe, 1), (motor, 1), (glass, 1), (sheet, 1), (steel, 2), (sheet, 1));

        // Wohnen
        no = FirstRecipe + 120;
        for (int c = 0; c <= HouseIds.LeatherSofa; c++)
        {
            ushort cover = c == HouseIds.LeatherSofa ? ItemIds.Leather : HomeIds.LinenOf(c);
            yield return R(no + c, It(HousePart.Sofa, c), 1, "###/###", (cover, 2), (feather, 8), (cover, 2), (board, 2), (screws, 1), (board, 2));
        }
        no = FirstRecipe + 140;
        for (int w = 0; w < HomeIds.Woods; w++)
        {
            ushort p = Boards.Of(w);
            yield return R(no + w, It(HousePart.Dresser, w), 1, "###/###/###", (p, 2), (p, 2), (p, 2), (p, 1), (brass, 1), (p, 1), (p, 1), (p, 2), (p, 1));
            yield return R(no + 15 + w, It(HousePart.Nightstand, w), 1, "###/###/#_#", (p, 1), (p, 2), (p, 1), (p, 1), (brass, 1), (p, 1), (stick, 1), (stick, 1));
            yield return R(no + 30 + w, It(HousePart.CoatRack, w), 1, "###/_#_", (p, 1), (p, 1), (p, 1), (brass, 1));
        }
        no = FirstRecipe + 190;
        yield return R(no, It(HousePart.WallClock, 0), 1, "_#_/###", (glass, 1), (ceramic, 1), (gear, 1), (screws, 1));
        yield return R(no + 1, It(HousePart.WallClock, 1), 1, "_#_/###", (glass, 1), (steel, 1), (gear, 1), (screws, 1));
        yield return R(no + 2, It(HousePart.WallClock, 2), 1, "_#_/###", (glass, 1), (board, 2), (gear, 1), (brass, 1));
        for (int i = 0; i < HouseIds.ClockWoods.Length; i++)
        {
            ushort p = Boards.Of(HouseIds.ClockWoods[i]);
            yield return R(no + 5 + i, It(HousePart.TallClock, i), 1, "###/###/###", (p, 2), (glass, 1), (p, 2), (p, 2), (gear, 2), (p, 2), (p, 2), (brass, 2), (p, 2));
        }
        yield return R(no + 15, It(HousePart.Fireplace, 0), 1, "###/#_#/###", (brick, 4), (brick, 4), (brick, 4), (brick, 4), (brick, 4), (fireBrick, 4), (iron, 1), (fireBrick, 4));
        yield return R(no + 16, It(HousePart.Fireplace, 1), 1, "###/#_#/###", (rockWall, 1), (board, 4), (rockWall, 1), (rockWall, 1), (rockWall, 1), (fireBrick, 4), (iron, 1), (fireBrick, 4));
        yield return R(no + 17, It(HousePart.Fireplace, 2), 1, "###/#_#/###", (ceramic, 2), (Color(Dye.White), 1), (ceramic, 2), (brick, 4), (brick, 4), (fireBrick, 4), (iron, 1), (fireBrick, 4));

        // Geräte
        no = FirstRecipe + 220;
        yield return R(no, It(HousePart.Radio, 0), 1, "###/###", (resin, 4), (glass, 1), (resin, 4), (linen, 1), (chip, 1), (coil, 1));
        yield return R(no + 1, It(HousePart.Radio, 1), 1, "###/###", (plastic, 2), (glass, 1), (plastic, 2), (sheet, 1), (chip, 1), (coil, 1));
        yield return R(no + 2, It(HousePart.CeilingFan, 0), 1, "_#_/###", (rod, 1), (board, 2), (motor, 1), (board, 2));
        yield return R(no + 3, It(HousePart.CeilingFan, 1), 1, "_#_/###", (rod, 1), (sheet, 1), (motor, 1), (sheet, 1));
        yield return R(no + 4, It(HousePart.StandFan), 1, "#/#/#", (motor, 1), (rod, 2), (sheet, 1));

        // Lampen
        no = FirstRecipe + 230;
        yield return R(no, It(HousePart.Tube), 2, "###/_#_", (steel, 1), (wire, 1), (steel, 1), (glass, 2));
        yield return R(no + 1, It(HousePart.Spot, 0), 2, "_#_/###", (rod, 1), (sheet, 1), (bulb, 2), (sheet, 1));
        yield return R(no + 2, It(HousePart.Spot, 1), 1, "##", (It(HousePart.Spot, 0), 1), (Color(Dye.White), 1));
        yield return R(no + 3, It(HousePart.ArcLamp), 1, "##/#_/#_", (rod, 1), (bulb, 1), (rod, 1), (rockWall, 1));
        for (int i = 0; i < HouseIds.Shades.Length; i++)
            yield return R(no + 5 + i, It(HousePart.TableLamp, i), 1, "#/#/#", (HomeIds.LinenOf(HouseIds.Shades[i]), 1), (bulb, 1), (ceramic, 1));
        yield return R(no + 12, It(HousePart.PathLight), 2, "#/#/#", (sheet, 1), (bulb, 2), (steel, 1));
        yield return R(no + 13, It(HousePart.LampPost, 0), 1, "###/_#_/_#_", (glass, 1), (bulb, 2), (glass, 1), (iron, 2), (iron, 3));
        yield return R(no + 14, It(HousePart.LampPost, 1), 1, "##/_#/_#", (sheet, 1), (bulb, 2), (rod, 4), (steel, 1));
        yield return R(no + 15, It(HousePart.Fairy, 0), 4, "###", (wire, 2), (bulb, 1), (wire, 2));
        yield return R(no + 16, It(HousePart.Fairy, 1), 4, "###/###", (wire, 2), (bulb, 1), (wire, 2), (Color(Dye.Red), 1), (Color(Dye.Green), 1), (Color(Dye.Blue), 1));
        yield return R(no + 17, It(HousePart.WallLight, 0), 2, "#/#/#", (glass, 1), (bulb, 2), (brass, 1));
        yield return R(no + 18, It(HousePart.WallLight, 1), 2, "#/#/#", (glass, 1), (bulb, 2), (sheet, 1));
    }

    private static readonly Dye[] FrontDyes = [Dye.White, Dye.Gray, Dye.Red, Dye.Green, Dye.Blue], CeramicDyes = [Dye.White, Dye.Green, Dye.Red];

    /// <summary>Die Glasur (Farbe) zu einer der Badfarben.</summary>
    internal static ushort GlazeOf(int ceramic) => ItemIds.DyeOf(CeramicDyes[ceramic]);

    // ---------------- Formen und Rechtsklick ----------------

    public override IReadOnlyList<ModelBox>? BlockModel(ushort id) => Models.HouseBlock(id);

    public override IReadOnlyList<ModelBox>? ItemForm(ushort id) => Models.HouseItem(id);

    public override void Tick(GameServer server) => server.HouseTick();

    public override bool UseBlock(GameServer server, int player, BlockPos pos, ushort block, bool sneak) => server.HouseUse(player, pos, block, sneak);
}
