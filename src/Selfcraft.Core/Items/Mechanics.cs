using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

/// <summary>Was eine Maschine aus einem Stück macht und wie lange das bei voller Kraft dauert (Sekunden).</summary>
/// <param name="InputCount">So viele Stück Eingang verbraucht ein Durchgang (Elektroofen: Erzbrocken je Barren).</param>
/// <param name="Extra">Zweite Zutat (Elektroofen: Koks zum Quarz), 0 für keine.</param>
/// <param name="ExtraCount">So viele Stück davon.</param>
public sealed record MachineRecipe(ContainerKind Machine, ushort Input, ushort Output, int OutputCount, double Seconds, int InputCount = 1,
    ushort Extra = 0, int ExtraCount = 0);

/// <summary>
/// Mechanik und Industrie (Meilenstein 5): Kraft entsteht in Wasserrad, Windrad und Dampfmaschine und läuft über Achsen zu den
/// Maschinen. Welche Teile verbunden sind, regelt seit Vintage-Treue 5 <see cref="PowerNet"/> (Achsen nur an ihren Enden,
/// Winkelgetriebe für Ecken, Handmühle oben und unten). Brauchen die Maschinen
/// mehr Kraft, als erzeugt wird, laufen alle im Netz entsprechend langsamer. Werte vorläufig (Entwurf von Claude).
/// </summary>
public static class Mechanics
{
    // ---------------- Kraft ----------------
    // Wasserrad und Windrotor: siehe World.Rotors (Vintage-Treue 4).

    /// <summary>Dampfmaschine mit Feuer und Wasser.</summary>
    public const int SteamEnginePower = 24;

    /// <summary>Gehört der Block zu einem Kraftnetz (Achse, Quelle, Maschine, Bandrolle, Greifer)? Das Band selbst nicht: es läuft mit der Rolle seiner Bahn.</summary>
    public static bool IsMechanical(ushort id) => Draft.HasWorksShaft(id) || Content.PreserveIds.IsSeamer(id) || PowerNet.IsAxle(id) || PowerNet.IsSpur(id) || PowerNet.IsGear(id) || PowerNet.IsBrake(id) || PowerNet.IsTransmission(id)
        || id is BlockIds.LargeGear or BlockIds.Distributor || Rotors.Is(id) || Facings.Base(id) is BlockIds.SteamEngine or BlockIds.SteamEngineLit or BlockIds.Millstone
        or BlockIds.Sawmill or BlockIds.TripHammer or BlockIds.BlastFurnace or BlockIds.BlastFurnaceLit or BlockIds.WireDrawer or BlockIds.Pump
        or BlockIds.BeltRoller or Content.EpochIds.RubberRoller or BlockIds.Grabber || Stoves.Of(id) is { NeedsShaft: true } || Electrics.HasShaft(id) || Draft.IsGin(id) || Rolling.HasShaft(id) || MachineTools.HasShaft(id) || Hives.IsExtractor(id)
        || Content.ToolItems.IsWheel(id) || Content.Thrown.ScrewLift.Is(id) || Meadow.IsElevatorWinch(id) || Metalwork.IsLargeBellows(id) || Content.Wool.WoolIds.HasShaft(id) || Content.KilnIds.HasShaft(id) || Content.PipeIds.HasShaft(id) || Content.StudioIds.HasShaft(id) || PowerNet.HandGear(id) || FieldMachines.HasShaft(id) || Content.SpanIds.HasShaft(id) || Content.GameIds.HasShaft(id);

    /// <summary>Erzeugt der Block Kraft?</summary>
    public static bool IsSource(ushort id) => Rotors.Is(id) || Facings.Base(id) is BlockIds.SteamEngine or BlockIds.SteamEngineLit
        || Electrics.PartOf(id) == ElectricPart.Motor || Draft.IsGinFoot(id);

    /// <summary>
    /// So viel Kraft braucht der Block, während er arbeitet. Vintage Story nennt Widerstände: Handmühle 0,1 und Hammerwerk 0,125, mal
    /// <see cref="PowerNet.ResistanceScale"/> = 4 und 5; die eigenen Maschinen sind geschätzt.
    /// </summary>
    public static int Demand(ushort id) => Facings.Base(id) switch
    {
        BlockIds.Millstone or BlockIds.Sawmill or BlockIds.WireDrawer => 4,
        BlockIds.TripHammer => 5,
        BlockIds.BlastFurnace or BlockIds.BlastFurnaceLit => 6,
        BlockIds.Pump => 3,
        BlockIds.BeltRoller or Content.EpochIds.RubberRoller => 2, // nur die Rolle braucht Kraft, das Band daneben nichts
        BlockIds.Grabber => 2,
        _ when Stoves.Of(id) is { NeedsShaft: true } => 2, // Herd mit Bratenwender
        _ when Draft.HasWorksShaft(id) => Draft.WorksDemand(id), // Schöpfrad, Pochwerk
        _ when Rolling.HasShaft(id) => Rolling.Demand,
        _ when MachineTools.HasShaft(id) => MachineTools.Demand(id), // Drehbank, Hülsenpresse
        _ when Hives.IsExtractor(id) => Extracting.Demand,
        _ when Content.ToolItems.IsWheel(id) => 2, // Paket Tools: Schleifrad
        _ when Content.Thrown.ScrewLift.Is(id) => Content.Thrown.ScrewLift.Demand,
        _ when Meadow.IsElevatorWinch(id) => Elevators.Demand,
        _ when Metalwork.IsLargeBellows(id) => Blowing.Demand,
        _ when Content.Wool.WoolIds.HasShaft(id) => Content.Wool.WoolIds.Demand(id), // Paket Wool: Spinnerei und Weberei
        _ when Content.KilnIds.HasShaft(id) => Content.KilnIds.Demand(id), // Paket Kiln
        _ when Content.PipeIds.HasShaft(id) => Content.Tubes.ShaftDemand, // Paket Pipeline: Gebläse
        _ when Content.StudioIds.HasShaft(id) => Content.StudioIds.Demand(id), // Paket Writing: Schnellpresse
        _ when PowerNet.HandGear(id) => PowerNet.HandGearDemand, // Obstpresse, Butterfass
        _ when FieldMachines.HasShaft(id) => FieldMachines.Demand(id),
        _ when Content.SpanIds.HasShaft(id) => Content.SpanIds.Demand(id), // Paket Spans: Brückenwinde, Seilbahnantrieb
        _ when Content.PreserveIds.IsSeamer(id) => Content.CanLine.Demand, // Paket Preserves: Falzmaschine
        _ when Content.GameIds.HasShaft(id) => Content.GameIds.Demand(id), // Paket Games: Kegelaufsteller
        _ => 0,
    };

    /// <summary>Gehört der Block zu einem Wassernetz (Pumpe, Schöpfrad, Rohr, Dampfmaschine, Rieselrohr, Holzrinne)?</summary>
    public static bool IsWaterNode(ushort id) => Draft.IsScoop(id) || Draft.IsFlume(id) || Facings.Base(id) is BlockIds.WaterPipe or BlockIds.Pump or BlockIds.SteamEngine or BlockIds.SteamEngineLit
        or BlockIds.Irrigator or BlockIds.IrrigatorWet || Stoves.Of(id) is { Steam: true }
        || Controls.IsSprinkler(id) || Steam.IsBoilerRear(id) || Content.HouseIds.HasWater(id) || Content.LeisureShapes.Ports(id) != 0 || Content.PipeIds.IsTap(id) && Content.PipeIds.TapOf(id) != Content.TapKind.Link;

    /// <summary>Blöcke, die der Server von sich aus laufen lässt (Kraft, Wasser, Fördern, Lager Stufe 4).</summary>
    public static bool IsTicked(ushort id) => !PowerNet.IsAxle(id) && !PowerNet.IsSpur(id) && !PowerNet.IsGear(id) && !PowerNet.IsBrake(id) && !PowerNet.IsTransmission(id)
        && id != BlockIds.LargeGear && id != BlockIds.Distributor && id != BlockIds.WaterPipe && (IsMechanical(id) || IsWaterNode(id)
        || Steam.IsTicked(id) || Facings.Base(id) == BlockIds.Chute || id is BlockIds.Hopper || Electrics.IsDevice(id)
        || StorageParts.Base(id) is BlockIds.StoragePort or BlockIds.StorageAlarm or BlockIds.StorageAlarmOn
        || Content.SteelIds.IsMain(id) // Puddelofen, Konverter, Kokille
        || Content.Animals.PastureIds.IsSolar(id) // Solar-Weidezaungerät (das andere ist ein Gerät am Netz)
        || Content.LeisureIds.IsTicked(id) // Springbrunnen, Vogelbad, Schneemann, Glasbecken
        || Content.KilnIds.Burns(id) && Content.KilnIds.IsMain(id) // Glasmacherofen, Kühlofen
        || Content.HearthIds.IsFirebox(id) // Kachelofen
        || Content.PantryIds.IsGear(id) // Paket Pantry: Röster, Kessel, Formen, Essigtopf
        || Content.DyeingIds.IsWork(id) // Färbekessel, Küpe, Leine, Raupengestell, Haspel, Seifenform
        || Content.PipeIds.IsStation(id) || Content.PipeIds.IsTap(id) // Rohrpost, Ein- und Auslass am Lager
        || Electrics.PartOf(id) == ElectricPart.Relay); // Steuerkasten: prüft auch, wenn nichts an ihm hängt

    // ---------------- Maschinen ----------------

    /// <summary>
    /// Hochofen (eigene Erfindung, in Vintage Story nicht vorhanden): so viele Sekunden je Barren bei voller Kraft; je Barren
    /// <see cref="OrePerBlastIngot"/> Erzbrocken (halb so viel wie im Rennofen), je <see cref="OrePerFlux"/> Barren ein Branntkalk.
    /// </summary>
    public const double BlastSeconds = 8;

    /// <summary>
    /// Hochofen-Weg B, Teil 3 (Werte vorläufig, Claude): Der Frischherd frischt ab <see cref="FineryWorkTemperature"/> °C, also nur mit Wind
    /// vom Gebläse (Holzkohle allein 1300 °C). Je Roheisen bei voller Kraft: zu Stahl <see cref="FinerySteelSeconds"/>, zu Schmiedeeisen
    /// doppelt so lange (mehr Kohlenstoff verbrennt).
    /// </summary>
    public const double FineryWorkTemperature = 1400, FinerySteelSeconds = 15, FineryIronSeconds = 30;

    /// <summary>Was der Frischherd aus Roheisen macht: Ziel 1 Stahl (Blasenstahl, am Amboss auszuschmieden), sonst Schmiedeeisen (Luppe).</summary>
    public static ushort FineryProduct(int target) => target == 1 ? ItemIds.BlisterSteel : ItemIds.Bloom;

    public static double FinerySeconds(int target) => target == 1 ? FinerySteelSeconds : FineryIronSeconds;
    public const int OrePerFlux = 4, OrePerBlastIngot = 10;

    /// <summary>
    /// Hochofen-Weg B, Teil 2 (Werte vorläufig, Claude): Koks allein bringt den Herd auf 1340 °C; der Wind des Gebläses heizt bei voller
    /// Kraft um bis zu <see cref="BlowerHeat"/> darüber. Erst ab <see cref="BlastWorkTemperature"/> schmilzt das Erz zu Roheisen, also bei
    /// gut sechs Zehnteln der Kraft. Je Roheisen fällt eine Schlacke an; was nicht mehr ins Feld passt, läuft ab.
    /// </summary>
    public const double BlowerHeat = 260, BlastWorkTemperature = 1500;

    /// <summary>Teil 2: das Gebläse des Hochofens (die alten Hochofen-Kennungen in jeder Richtung).</summary>
    public static bool IsBlower(ushort id) => Facings.Base(id) is BlockIds.BlastFurnace or BlockIds.BlastFurnaceLit;

    /// <summary>Zuschlag für den Hochofen: Kalkstein, Kreide, Marmor, gemahlener Kalk oder Branntkalk.</summary>
    public static bool IsBlastFlux(ushort id) => id is ItemIds.Lime or ItemIds.Quicklime || Rocks.IsLime(id);

    /// <summary>Trichter, Rutsche und Greifer bewegen so oft ein Stück (Sekunden).</summary>
    public const double TransferSeconds = 0.5;

    /// <summary>So viel Kalk gibt ein gemahlener Block (Vintage Story: rund zweieinhalb Steinchen je Block, jedes ein Kalk).</summary>
    public const int LimePerBlock = 3;

    private static readonly MachineRecipe[] All_ =
    [
        // Vintage-Treue 6: Handmühle wie in Vintage Story nur für Mahlgut (Getreide, Knochen, Kalkstein); kein Stein
        new(ContainerKind.Mill, ItemIds.Wheat, ItemIds.Flour, 1, 4),
        new(ContainerKind.Mill, ItemIds.Rye, ItemIds.RyeFlour, 1, 4),
        new(ContainerKind.Mill, ItemIds.FlaxGrain, ItemIds.FlaxFlour, 1, 4),
        new(ContainerKind.Mill, ItemIds.Amaranth, ItemIds.AmaranthFlour, 1, 4),
        new(ContainerKind.Mill, ItemIds.Rice, ItemIds.RiceFlour, 1, 4),
        new(ContainerKind.Mill, ItemIds.Cassava, ItemIds.CassavaFlour, 1, 4), // geschälter Maniok
        new(ContainerKind.Mill, ItemIds.Sunflower, ItemIds.SunflowerFlour, 1, 4),
        new(ContainerKind.Mill, ItemIds.Bone, ItemIds.BoneMeal, 1, 4),
        new(ContainerKind.Mill, ItemIds.FishBones, ItemIds.BoneMeal, 1, 3),
        new(ContainerKind.Mill, ItemIds.Antler, ItemIds.BoneMeal, 1, 4), // Vintage Story: je nach Größe 1 bis 4
        new(ContainerKind.Mill, BlockIds.Limestone, ItemIds.Lime, LimePerBlock, 4),
        new(ContainerKind.Mill, BlockIds.Shells, ItemIds.Lime, 2, 4), // Vintage Story: eine Muschel gibt 2 Kalk
        new(ContainerKind.Mill, Rocks.Chalk, ItemIds.Lime, LimePerBlock, 4), // Gestein: Kreide und Marmor sind auch Kalk
        new(ContainerKind.Mill, Rocks.Marble, ItemIds.Lime, LimePerBlock, 4),
        new(ContainerKind.Mill, ItemIds.CalcinedFlint, ItemIds.FlintPowder, 1, 4),
        new(ContainerKind.Mill, ItemIds.Slag, ItemIds.ThomasMeal, 1, 4), // Thomasmehl: phosphorhaltige Schlacke, zu Dünger gemahlen
        // jede Baumart mit Brettern, Vintage-Treue 8, Teil 1: Bretter ihrer Holzart (der Crimson-King-Ahorn hat Ahornholz). Das Sägewerk holt doppelt so viel aus dem Stamm wie die Handsäge
        .. Trees.All.Where(t => t.Planks != 0).DistinctBy(t => t.Log).Select(t => new MachineRecipe(ContainerKind.Sawmill, t.Log, Boards.OfLog(t.Log), 2 * Boards.PerLog, 3)),
        .. LaidLogs.PeeledItems.Select(l => new MachineRecipe(ContainerKind.Sawmill, l, Boards.OfPlanks(Trees.PlanksOf(l)), 2 * Boards.PerLog, 3)),
        .. Trees.AllPlanks.Select(p => new MachineRecipe(ContainerKind.Sawmill, p, ItemIds.Stick, 4, 2)),
        .. Boards.All.Select(b => new MachineRecipe(ContainerKind.Sawmill, b, ItemIds.Stick, 1, 0.5)),
        // Das Hammerwerk ist seit Amboss-Umbau, Teil E kein Behälter mehr: es schlägt das Stück auf dem Amboss darunter
        new(ContainerKind.WireDrawer, Metals.Ingot(Metal.Copper), ItemIds.CopperWire, 3, 4),
        .. ChipsItems.MachineRecipes(), // Moderne: Silizium, Siliziumscheiben, Golddraht
        // Elektroofen: von allein, ohne Tiegel, Gussform und Kohle, aber nicht ergiebiger als Tiegel, Rennofen und Amboss; der Hochofen
        // holt aus demselben Eisenerz weiter das Doppelte. Klumpen und Kristallerz brauchen erst den Hammer, Bronze den Tiegel. Erzbrocken stehen mit
        // ihrer Hauptsorte da, die anderen Sorten zählen mit. Zeiten vorläufig
        new(ContainerKind.ElectricFurnace, ItemIds.CopperNugget, Metals.Ingot(Metal.Copper), 1, 12, Casting.UnitsPerIngot / Casting.UnitsPerNugget),
        new(ContainerKind.ElectricFurnace, ItemIds.Cassiterite, Metals.Ingot(Metal.Tin), 1, 12, Casting.UnitsPerIngot / Casting.UnitsPerNugget),
        new(ContainerKind.ElectricFurnace, ItemIds.IronOreChunk, Metals.Ingot(Metal.Iron), 1, 24, Smithing.OrePerBloom),
        new(ContainerKind.ElectricFurnace, ItemIds.PigIron, Metals.Ingot(Metal.Iron), 1, 15),
        new(ContainerKind.ElectricFurnace, ItemIds.Bloom, Metals.Ingot(Metal.Iron), 1, 15),
        new(ContainerKind.ElectricFurnace, ItemIds.BlisterSteel, Metals.Ingot(Metal.Steel), 1, 15),
        .. GlazingItems.FurnaceRecipes(), // Moderne: Glas und Gold
        .. LarderItems.MillRecipes(), // Vorrat: Steinsalz zu Salz
        .. StainlessItems.MachineRecipes(), // Moderne: Ferrochrom und Edelstahl
        .. MachiningItems.MachineRecipes(), // Werkzeugmaschinen: Späne einschmelzen
        .. GunItems.MillRecipes(), // Fernwaffen: Pulversatz mahlen
        .. MineralItems.FurnaceRecipes(), // Erze: Blei
        .. BagItems.MachineRecipes(), // Moderne: Kunstfaser
        .. Content.Blasting.BlastingItems.MillRecipes(), // Sprengen: Eisenoxidpulver
        .. Content.Chemistry.ChemistryItems.MachineRecipes(), // Paket Chemistry: Pulver und Zerstoßenes
        .. Content.FloraPack.MillRecipes(), // Paket Flora: Muscheln zu Kalk
        .. MetalItems.FurnaceRecipes(), // Gruppe Metall: Bruch aus Eisen und Stahl
        .. Content.GardenPack.MillRecipes(), // Paket Garden: Zement
        .. Content.EpochPack.MachineRecipes(), // Paket Epochs: Schleifkorn, Flussmittel, Gummi, Manganstahl, Keramik
        .. Content.LateItems.MachineRecipes(), // Zweite Ausführungen: Titanschwamm, Titanblech, Nickelstahl
        .. Content.Animals.AntlerGrowth.MillRecipes(), // Paket Animals: die Geweihe der größeren Hirsche
        .. Content.Animals.AnimalPack.WireRecipes(), // Paket Animals: Zaundraht
        .. Content.PantryRules.MillRecipes(), // Paket Pantry: Kaffee, Kakao, Zucker
    ];

    /// <summary>Das Pochwerk übernimmt, was die Mühle an Hartem mahlt, auch was später dazukommt (<see cref="DraftItems.StampRecipes"/>).</summary>
    static Mechanics() => All_ = [.. All_, .. DraftItems.StampRecipes(All_)];

    public static IReadOnlyList<MachineRecipe> Recipes => All_;

    /// <summary>Vintage Story: jeder Block an einer Seite der Handmühle kostet ein Viertel (vier Seiten: sie steht).</summary>
    public const double MillSideLoss = 0.25;

    /// <summary>Wie gut die Handmühle mahlt: 1 frei, je fester Block an den vier Seiten ein Viertel weniger.</summary>
    public static double MillEfficiency(IBlockAccess w, Math.BlockPos pos)
    {
        int blocked = 0;
        foreach (var (dx, dz) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
            if (BlockRegistry.IsSolid(w.GetBlock(pos.X + dx, pos.Y, pos.Z + dz))) blocked++;
        return System.Math.Max(0, 1 - MillSideLoss * blocked);
    }

    /// <summary>Was die Maschine daraus macht. Für Erzbrocken steht nur die Hauptsorte in der Liste, jede andere zählt genauso (<see cref="Ores.MainChunk"/>).</summary>
    public static MachineRecipe? RecipeFor(ContainerKind machine, ushort input)
    {
        ushort main = Ores.MainChunk(input);
        return All_.FirstOrDefault(r => r.Machine == machine && r.Input == main);
    }

    /// <summary>Gehört das in dieser Maschine zu einer Zutat dazu (Koks zum Quarz)?</summary>
    public static bool IsExtra(ContainerKind machine, ushort id) => All_.Any(r => r.Machine == machine && r.ExtraCount > 0 && r.Extra == id);


    /// <summary>Die Maschine (Block) zu einer Maschinenart.</summary>
    public static ushort MachineBlock(ContainerKind kind) => kind switch
    {
        ContainerKind.Mill => BlockIds.Millstone,
        ContainerKind.Sawmill => BlockIds.Sawmill,
        ContainerKind.TripHammer => BlockIds.TripHammer,
        ContainerKind.WireDrawer => BlockIds.WireDrawer,
        ContainerKind.StampMill => BlockIds.StampMill,
        ContainerKind.ElectricFurnace => BlockIds.ElectricFurnace,
        ContainerKind.BlastFurnace => BlockIds.BlastHearth, // Teil 2: der Herd im Bauwerk
        ContainerKind.SteamEngine => BlockIds.SteamEngine,
        _ => BlockIds.Air,
    };
}
