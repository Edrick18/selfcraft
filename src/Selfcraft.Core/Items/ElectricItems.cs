using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

public static partial class ItemIds
{
    // Strom (Epoche 7): 2300–2319 sind dafür reserviert
    public const ushort Coil = 2300, PowerDrill = 2301, Chainsaw = 2302, OverheadWire = 2303;
    public const ushort ElectricItemsFrom = 2300, ElectricItemsTo = 2319;
}

/// <summary>
/// Gegenstände und Rezepte der Epoche Strom. Die Werkstoffe sind die der Industrie (Kupferdraht aus der Drahtzieherei, Bleche,
/// Quarz); neu ist nur die Kupferspule. Elektrowerkzeuge zerbrechen nicht: Ist ihre Ladung leer, taugen sie so viel wie die bloße
/// Hand, bis die Ladestation sie wieder füllt. Die Ladung steht als Abnutzung im Stapel. Mengen vorläufig.
/// </summary>
public static class ElectricItems
{
    /// <summary>Ladung der Werkzeuge in Schlägen.</summary>
    public const int DrillCharge = 600, SawCharge = 400;

    /// <summary>So viele Schläge lädt die Ladestation je Sekunde bei vollem Strom.</summary>
    public const double ChargePerSecond = 10;

    public static IEnumerable<ItemDef> Defs() =>
    [
        new(ItemIds.Coil, "coil", "Kupferspule", Electrics.IconTile(ItemIds.Coil)),
        // Schneller als Stahl (Stufe 5), sonst dieselbe Aufgabe
        new(ItemIds.PowerDrill, "power_drill", "Bohrhammer", Electrics.IconTile(ItemIds.PowerDrill), Tool: new(ToolKind.Pickaxe, 17.5f, DrillCharge, 1.5f, Tier: 5, Form: ToolForm.PowerDrill)),
        new(ItemIds.Chainsaw, "chainsaw", "Kettensäge", Electrics.IconTile(ItemIds.Chainsaw), Tool: new(ToolKind.Axe, 17.5f, SawCharge, 3.2f, Tier: 5, Form: ToolForm.Chainsaw)),
        new(ItemIds.OverheadWire, "overhead_wire", "Freileitung", Electrics.IconTile(ItemIds.OverheadWire)),
    ];

    /// <summary>Werkzeug oder Gerät mit Ladung statt Haltbarkeit?</summary>
    public static bool IsPowered(ushort id) => id is ItemIds.PowerDrill or ItemIds.Chainsaw or ItemIds.HandTerminal || OutfitItems.IsPowered(id) || Content.EpochIds.IsPowered(id) || Content.LateIds.IsPowered(id);

    /// <summary>Ladung, die noch drin ist (Schläge).</summary>
    public static int ChargeOf(ItemStack s) => IsPowered(s.Id) ? System.Math.Max(0, ItemRegistry.Get(s.Id).Durability - 1 - s.Data) : 0;

    /// <summary>Volle Ladung (Schläge): Der letzte Punkt Haltbarkeit bleibt immer stehen, daran zerbricht es nie.</summary>
    public static int FullCharge(ushort id) => IsPowered(id) ? ItemRegistry.Get(id).Durability - 1 : 0;

    /// <summary>Ist das Elektrowerkzeug leer?</summary>
    public static bool IsEmpty(ItemStack s) => IsPowered(s.Id) && !s.IsEmpty && ChargeOf(s) == 0;

    /// <summary>Kurz für die Anzeige: „Ladung 62 %“ oder „leer“.</summary>
    public static string ChargeText(ItemStack s) =>
        IsEmpty(s) ? "leer" : $"Ladung {System.Math.Max(1, ChargeOf(s) * 100 / System.Math.Max(1, FullCharge(s.Id)))} %";

    /// <summary>Das Werkzeug mit so vielen Schlägen mehr Ladung, höchstens voll.</summary>
    public static ItemStack Charged(ItemStack s, int blows) => IsPowered(s.Id) ? s with { Data = System.Math.Max(0, s.Data - blows) } : s;

    // ---------------- Was sie Neues können (vorläufig, Entwurf von Claude) ----------------

    /// <summary>
    /// Bohrhammer: So viele Blöcke derselben Art nimmt er in Stoßrichtung hinter dem getroffenen mit heraus, wenn sie dort gewachsen sind.
    /// Mit Schleichen nur den getroffenen.
    /// </summary>
    public const int DrillDepth = 2;

    /// <summary>
    /// Kettensäge: So viele Bäume, die höchstens so viele Blöcke neben dem gefällten stehen, fallen im selben Zug mit. Mit Schleichen nur
    /// der getroffene.
    /// </summary>
    public const int SawTrees = 2, SawReach = 5;

    /// <summary>Fels oder Erz, durch das sich der Bohrhammer weiterbohrt (nichts Behauenes, nichts Gemauertes).</summary>
    public static bool Drills(ushort block) => BlockRegistry.IsRock(block) || Minerals.IsOre(block)
        || block is Glazing.QuartzVein or Glazing.GoldVein or Larder.RockSalt;

    public static IEnumerable<Recipe> Recipes()
    {
        static Recipe R(int id, ushort output, int count, string shape, params (ushort Item, int Count)[] parts) =>
            new(id, new ItemStack(output, count), [.. parts.Select(p => p.Item)]) { Shape = shape, Amounts = [.. parts.Select(p => p.Count)] };

        ushort wire = ItemIds.CopperWire, cu = ItemIds.CopperPlate, br = ItemIds.BronzePlate, fe = ItemIds.IronPlate, st = ItemIds.SteelPlate, coil = ItemIds.Coil,
            tin = Metals.Ingot(Metal.Tin), boards = Items.Recipes.AnyBoard, gear = Items.Recipes.AnyGear, axle = BlockIds.Axle, quartz = ItemIds.Quartz,
            linen = ItemIds.Linen, tallow = ItemIds.Tallow, brick = ItemIds.Brick, fire = ItemIds.FireBrick, pipe = ItemIds.CastIronPipe;
        ushort bare = Cables.Kinds[0].First, cloth = Cables.Kinds[1].First, heavy = Cables.Kinds[2].First, bulb = ElectricLamps.Kinds[0].First;
        yield return R(1200, coil, 1, "#/#", (wire, 4), (fe, 1));
        // Der Einstieg ist billig: ein Dynamo ans Rad, das schon steht
        yield return R(1201, BlockIds.Dynamo, 1, "###", (coil, 2), (axle, 1), (fe, 2));
        yield return R(1202, BlockIds.SteamGenerator, 1, "##/##", (coil, 6), (ItemIds.CastIronGear, 2), (st, 4), (axle, 1));
        yield return R(1203, bare, 8, "##", (wire, 2), (ItemIds.Stick, 1));
        yield return R(1204, cloth, 6, "###", (bare, 6), (linen, 1), (tallow, 1));
        yield return R(1205, heavy, 4, "###", (cloth, 4), (wire, 4), (st, 1));
        yield return R(1206, BlockIds.CableDuct, 2, "##", (brick, 4), (wire, 2));
        yield return R(1207, BlockIds.PowerSwitch, 1, "###", (boards, 1), (cu, 1), (wire, 1));
        yield return R(1208, BlockIds.Battery, 1, "##/##", (cu, 3), (tin, 3), (boards, 2), (wire, 2));
        yield return R(1209, BlockIds.ElectricMotor, 1, "##/##", (coil, 2), (axle, 1), (fe, 2), (gear, 1));
        yield return R(1210, bulb, 2, "#/#/#", (quartz, 1), (wire, 1), (cu, 1));
        yield return R(1211, ElectricLamps.Kinds[1].First, 1, "#/#/#", (wire, 1), (br, 2), (bulb, 3));
        yield return R(1212, ElectricLamps.Kinds[2].First, 1, "#/#/#", (linen, 1), (bulb, 1), (fe, 2));
        yield return R(1213, ElectricLamps.Kinds[3].First, 1, "#/#/#", (bulb, 2), (wire, 2), (st, 3));
        yield return R(1214, BlockIds.DoorDrive, 1, "###", (coil, 1), (gear, 1), (br, 1));
        yield return R(1215, BlockIds.ElectricFurnace, 1, "##/##", (st, 4), (coil, 2), (fire, 6), (wire, 4));
        yield return R(1216, BlockIds.Fridge, 1, "##/##", (st, 4), (BlockIds.ElectricMotor, 1), (pipe, 2), (boards, 4));
        yield return R(1217, BlockIds.Charger, 1, "##/##", (cu, 2), (coil, 1), (boards, 2), (wire, 2));
        yield return R(1218, BlockIds.RadioBoard, 1, "##/##", (BlockIds.Terminal4, 1), (coil, 2), (quartz, 1), (wire, 4));
        yield return R(1219, BlockIds.ElectricStove, 1, "##/##", (st, 4), (coil, 2), (fire, 4), (cu, 2));
        yield return R(1220, ItemIds.PowerDrill, 1, "##/##", (st, 3), (coil, 2), (gear, 1), (tin, 1));
        yield return R(1222, BlockIds.Construct, 4, "##", (boards, 2), (ItemIds.Stick, 4));
        yield return R(1221, ItemIds.Chainsaw, 1, "##/##", (st, 2), (coil, 2), (ArmorParts.Platelets(Metal.Steel), 4), (tin, 1)); // die Sägekette aus flachen Gliedern, ein Barren
        // Freileitung: je Block viel weniger Kupfer als ein Kabel, dafür braucht sie Masten
        yield return R(1223, ItemIds.OverheadWire, 4, "##", (wire, 4), (st, 1));
        yield return R(1224, BlockIds.PowerPole, 1, "#/#/#", (BlockIds.Insulator, 1), (fe, 1), (Items.Recipes.AnyLog, 3));
        yield return R(1225, BlockIds.Insulator, 2, "#/#", (quartz, 1), (fe, 1));
    }
}
