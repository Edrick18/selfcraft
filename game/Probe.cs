using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Automatischer Probelauf mit Fenster: startet eine Testwelt (oder tritt einem Server bei), wartet auf das Laden,
/// macht Fotos, baut einen Block ab und wieder auf, misst die Bildrate und beendet das Spiel.
/// Ergebnis steht in der Konsole (Zeilen mit „PROBE“) und in probe.txt.
/// </summary>
public partial class Probe : Node
{
    private readonly Main _main;
    private readonly string _dir;
    private readonly string? _join;
    private readonly List<string> _report = new();
    private bool _failed;

    /// <summary>Windräder sollen in den Proben drehen, auch wenn zur Probezeit Flaute wäre. Wer den Wind für sich verstellt, stellt das hier wieder her.</summary>
    private const double SteadyWind = 0.7;

    public Probe(Main main, string dir, string? join)
    {
        _main = main;
        _dir = dir;
        _join = join;
    }

    public override void _Ready() => _ = Run();

    /// <summary>Nur diese Schritte laufen lassen (<c>--only=FireAnimated,PowerTrain</c>), sonst alle.</summary>
    public string[]? Only { get; init; }

    /// <summary>Nach diesen Schritten hat der Lauf gefragt; was in <see cref="Only"/> steht und hier fehlt, gibt es nicht.</summary>
    private readonly HashSet<string> _asked = new(StringComparer.OrdinalIgnoreCase);

    private bool Want(string step)
    {
        _asked.Add(step);
        return Only is null || Only.Contains(step, StringComparer.OrdinalIgnoreCase);
    }

    private async Task Run()
    {
        try
        {
            Directory.CreateDirectory(_dir);
            Selfcraft.Core.World.Rotors.HeldWind = SteadyWind;
            OS.AddLogger(_shaderWatch);
            if (_join is null && Only is not null && Want(nameof(MemoryParts))) TellParts("Vor dem Menü"); // Probe.MemoryParts.cs
            // Zuerst die Shader, die sonst erst mit der Welt übersetzt werden: Ein Fehler darin zeigt sich so sofort
            (_, _) = (Selfcraft.Game.World.BlockMaterials.Shoal, Selfcraft.Game.World.BlockMaterials.ShoalVeil);
            StopOnShaderError();
            _main.ShowMenu(null);
            await Seconds(1);
            Shot("0_menu");
            if (_join is null && Only is not null && Want(nameof(LanguageLook))) await LanguageMenu();
            if (Only is not null && Want("English")) UseEnglish(); // Probe.Language.cs: alle weiteren Schritte auf Englisch
            if (_join is null && Want(nameof(StartScreen))) await StartScreen();
            if (_join is null && Want(nameof(CharacterLook))) await CharacterMenu();
            if (_join is null && Want(nameof(WorldMap))) await WorldMapMenu();
            if (_join is null && Want("WorldRules")) await WorldRulesMenu();
            if (_join is null && Want("UiFont")) await UiFontPages();
            if (_join is null && Want(nameof(Settings))) await SettingsMenu();
            if (_join is null && Want(nameof(KeyBinding))) await KeyBindingMenu();
            if (_join is null && Only is not null && Want("Pad")) await PadMenu(); // Probe.Pad.cs
            if (_join is null && Want(nameof(WorldMemory))) await WorldMemory();
            if (_join is null && Only is not null && Want(nameof(MemoryParts))) await MemoryParts(); // Probe.MemoryParts.cs
            if (_join is null && Only is not null && Want(nameof(StartTime))) await StartTime();
            if (_join is null && Only is not null && Want(nameof(WindowOpening))) await WindowOpening();
            if (_join is null && Only is not null && Want(nameof(Together))) await Together(); // Probe.Together.cs
            if (_join is null && Only is not null && Want("Safety")) await SafetyMenu(); // Probe.Safety.cs
            if (_join is null && Only is not null && Want(nameof(ServerList))) await ServerList(); // Probe.Company.cs
            if (_join is null && Only is not null && Want(nameof(MusicLook))) await MusicWorlds();

            var start = DateTime.UtcNow;
            if (_join is null)
            {
                // Startzahl mit offener, ebener Wiese am Startpunkt: viele Schritte bauen dort ein paar Felder vor dem Spieler auf
                _main.StartLocal("probe", "Probewelt", 20261438, "Probe");
            }
            else
            {
                var parts = _join.Split(':');
                _main.Join(parts[0], parts.Length > 1 ? int.Parse(parts[1]) : Protocol.DefaultPort, "Gast");
                await Until(() => _main.Session is not null, 15, "beigetreten");
            }
            var s = _main.Session ?? throw new Exception("Welt wurde nicht gestartet");

            while (!s.Loaded)
            {
                if ((DateTime.UtcNow - start).TotalSeconds > 60) throw new Exception("Welt nach 60 s nicht geladen");
                await Frame();
            }
            Note($"Geladen nach {(DateTime.UtcNow - start).TotalSeconds:0.0} s, Position {s.Player.WorldPosition}");

            if (s.Server is not null) WearPacks(s);
            if (ClickCatchers() is { Count: > 0 } caught) Fail($"Kein Fenster ist offen, aber unsichtbar fängt etwas die Mausklicks ab: {string.Join(", ", caught)}");

            // Weiterladen lassen und dabei die Bildrate messen.
            await Seconds(4);
            Note($"Chunks geladen {s.Client.World.Count}, sichtbar {s.Renderer.MeshCount}, wartend {s.Renderer.DirtyCount}");
            await MeasureFps("Bildrate beim Umsehen", 3, t => s.Player.Body.Yaw += t * 0.8);

            s.Player.Body.Pitch = -0.15;
            await Seconds(0.5);
            Shot("1_vorwaerts");
            s.Player.Body.Yaw += Math.PI;
            await Seconds(0.5);
            Shot("2_rueckwaerts");

            s.Player.Body.Pitch = -1.1;
            await Seconds(0.5);
            // Pflanzen (hohes Gras) zuerst wegnehmen, damit ein fester Block anvisiert ist.
            for (int i = 0; i < 3 && s.Player.Target is { } plant && !BlockRegistry.IsOpaque(s.Client.World.GetBlock(plant.Block)); i++)
            {
                s.Client.RequestBreak(plant.Block);
                await Until(() => s.Client.World.GetBlock(plant.Block) == BlockIds.Air, 3, "Pflanze entfernen");
                await Seconds(0.2);
            }
            Shot("3_boden");
            if (s.Player.Target is { } hit)
            {
                // Am Startpunkt kann Ton oder Kies liegen, der keinen Block hergibt: hier zählt nur das Aufsammeln, also Gras hinlegen
                if (s.Server is { } own && !Soil.IsGrass(s.Client.World.GetBlock(hit.Block)))
                {
                    own.SetBlocks((hit.Block, Soil.Grass(2)));
                    await Until(() => Soil.IsGrass(s.Client.World.GetBlock(hit.Block)), 3, "Gras unter den Füßen");
                }
                ushort before = s.Client.World.GetBlock(hit.Block);
                s.Client.RequestBreak(hit.Block);
                await Until(() => s.Client.World.GetBlock(hit.Block) == BlockIds.Air, 3, "Block abbauen");
                Note($"Abgebaut: {BlockRegistry.Get(before).Name} bei {hit.Block}");
                // Der Block fällt als Gegenstand ins Loch; hineinsteigen sammelt ihn auf.
                await Until(() => s.Entities.Count >= 1 || HasBlockItem(s), 3, "Block fällt heraus");
                await Seconds(0.5);
                Shot("4_loch");
                var back = s.Player.WorldPosition;
                s.Player.Teleport(new Vec3d(hit.Block.X + 0.5, hit.Block.Y + 0.01, hit.Block.Z + 0.5));
                await Until(() => HasBlockItem(s), 3, "Block aufgesammelt");
                s.Player.Teleport(back);
                await Seconds(0.3);
                s.Client.SelectSlot(Enumerable.Range(0, Inventory.HotbarSize).First(i => !s.Client.Inventory[i].IsEmpty && s.Client.Inventory[i].Id < ItemIds.FirstItem));
                // Der Server kennt die neue Stelle erst nach dem nächsten Bewegungspaket; steht der Spieler für ihn noch im Loch,
                // lehnt er das Setzen ab. Deshalb bis zu dreimal versuchen.
                for (int attempt = 0; attempt < 3 && s.Client.World.GetBlock(hit.Block) == BlockIds.Air; attempt++)
                {
                    s.Client.RequestPlace(hit.Block);
                    for (double waited = 0; waited < 1.5 && s.Client.World.GetBlock(hit.Block) == BlockIds.Air; waited += 0.1) await Seconds(0.1);
                }
                await Until(() => s.Client.World.GetBlock(hit.Block) != BlockIds.Air, 1, "Block wieder setzen");
                Note("Wieder gesetzt.");
            }
            else Fail("Kein Block unter dem Spieler anvisiert");

            if (_join is not null)
            {
                await Seconds(1);
                Note($"Andere Spieler sichtbar: {s.Others.Count}");
            }

            s.Player.Body.Pitch = 0.25;
            await Seconds(0.5);
            Shot("5_himmel");
            if (s.Server is not null) await MowYard(s);

            if (s.Server is not null && Want(nameof(NightAndTorch))) await NightAndTorch(s);
            if (s.Server is not null && Want(nameof(Crafting))) await Crafting(s);
            if (s.Server is not null && Want(nameof(FireAndClay))) await FireAndClay(s);
            if (s.Server is not null && Want(nameof(FieldAndChickens))) await FieldAndChickens(s);
            if (s.Server is not null && Want(nameof(Feedback))) await Feedback(s);
            if (s.Server is not null && Want(nameof(NutrientsAndRemains))) await NutrientsAndRemains(s);
            if (s.Server is not null && Want(nameof(Survival))) await Survival(s);
            // Ab hier geht es nicht mehr um Tiere: Raubtiere fernhalten, damit kein Wolf die Figur mitten in einer Stufe tötet
            if (s.Server is not null)
            {
                s.Server.KeepPredatorsAwayForTest = true;
                // auch die eben herbeigerufenen, sofort: ein Biss stößt die Figur sonst in die Luft, und der nächste Schritt baut an der falschen Stelle
                s.Server.RemoveCreaturesNearForTest(s.Player.WorldPosition, 64);
                s.Client.SendChat("/heilen");
                await Seconds(1.5);
            }
            if (s.Server is not null && Want(nameof(MetalAndStorage))) await MetalAndStorage(s);
            if (s.Server is not null && Want(nameof(MechanicsAndIndustry))) await MechanicsAndIndustry(s);
            if (s.Server is not null && Want(nameof(StartWithoutPickaxe))) await StartWithoutPickaxe(s);
            if (s.Server is not null && Want(nameof(CrucibleAndCasting))) await CrucibleAndCasting(s);
            if (s.Server is not null && Want(nameof(SmithingOnAnvil))) await SmithingOnAnvil(s);
            if (s.Server is not null && Want(nameof(FurnaceStructures))) await FurnaceStructures(s);
            if (s.Server is not null && Want(nameof(StoneAgeStart))) await StoneAgeStart(s);
            if (s.Server is not null && Want(nameof(RotorsAndFirepit))) await RotorsAndFirepit(s);
            if (s.Server is not null && Want(nameof(VsRecipeModels))) await VsRecipeModels(s);
            if (s.Server is not null && Want(nameof(PowerTrain))) await PowerTrain(s);
            if (s.Server is not null && Want(nameof(FireVisible))) await FireVisible(s);
            if (s.Server is not null && Want(nameof(PowerParts))) await PowerParts(s);
            if (s.Server is not null && Want(nameof(FireClayAndBloomery))) await FireClayAndBloomery(s);
            if (s.Server is not null && Want(nameof(WorldAndLife))) await WorldAndLife(s);
            if (s.Server is not null && Want(nameof(FieldsAndTrees))) await FieldsAndTrees(s);
            if (s.Server is not null && Want(nameof(OresAndPan))) await OresAndPan(s);
            if (s.Server is not null && Want(nameof(HerdsAndOffspring))) await HerdsAndOffspring(s);
            if (s.Server is not null && Want(nameof(AnimalGallery))) await AnimalGallery(s);
            if (s.Server is not null && Want(nameof(AnimalActs))) await AnimalActs(s);
            if (s.Server is not null && Want(nameof(BeastLooks))) await BeastLooks(s);
            if (s.Server is not null && Want(nameof(BeastLife))) await BeastLife(s);
            if (s.Server is not null && Want(nameof(WolfLooks))) await WolfLooks(s);
            if (s.Server is not null && Want(nameof(DeerLooks))) await DeerLooks(s);
            if (s.Server is not null && Want(nameof(PigLooks))) await PigLooks(s);
            if (s.Server is not null && Want(nameof(SheepLooks))) await SheepLooks(s);
            if (s.Server is not null && Want(nameof(GoatLooks))) await GoatLooks(s);
            if (s.Server is not null && Want(nameof(CattleLooks))) await CattleLooks(s);
            if (s.Server is not null && Want(nameof(HareLooks))) await HareLooks(s);
            if (s.Server is not null && Want(nameof(DeerLife))) await DeerLife(s);
            if (s.Server is not null && Want(nameof(GrazerLife))) await GrazerLife(s);
            if (s.Server is not null && Want(nameof(MonsterActs))) await MonsterActs(s);
            if (s.Server is not null && Want(nameof(MonsterLight))) await MonsterLight(s);
            if (s.Server is not null && Want(nameof(NewMonsters))) await NewMonsters(s);
            if (s.Server is not null && Want(nameof(MonsterFights))) await MonsterFights(s);
            if (s.Server is not null && Want(nameof(SmallThings))) await SmallThings(s);
            if (s.Server is not null && Want(nameof(BarrelAndLime))) await BarrelAndLime(s);
            if (s.Server is not null && Want(nameof(AnvilModels))) await AnvilModels(s);
            if (s.Server is not null && Want(nameof(FireAnimated))) await FireAnimated(s);
            if (s.Server is not null && Want(nameof(MachinePorts))) await MachinePorts(s);
            if (s.Server is not null && Want(nameof(MachinesMoving))) await MachinesMoving(s);
            if (s.Server is not null && Want(nameof(PropsShowcase))) await PropsShowcase(s);
            if (s.Server is not null && Want(nameof(ItemsIn3D))) await ItemsIn3D(s);
            if (s.Server is not null && Want(nameof(LastBoxes))) await LastBoxes(s);
            if (s.Server is not null && Want(nameof(NoFlicker))) await NoFlicker(s);
            if (s.Server is not null && Want(nameof(NightModels))) await NightModels(s);
            if (s.Server is not null && Want(nameof(OthersHold))) await OthersHold(s);
            if (s.Server is not null && Want(nameof(CokeOven))) await CokeOven(s);
            if (s.Server is not null && Want(nameof(BlastFurnaceTower))) await BlastFurnaceTower(s);
            if (s.Server is not null && Want(nameof(SlagWorks))) await SlagWorks(s);
            if (s.Server is not null && Want(nameof(FineryAndCastIron))) await FineryAndCastIron(s);
            if (s.Server is not null && Want(nameof(ConveyorBelt))) await ConveyorBelt(s);
            if (s.Server is not null && Want(nameof(BeltSlope))) await BeltSlope(s);
            if (s.Server is not null && Want(nameof(LadderWall))) await LadderWall(s);
            if (s.Server is not null && Want(nameof(ChuteSlide))) await ChuteSlide(s);
            if (s.Server is not null && Want(nameof(GrabberArm))) await GrabberArm(s);
            if (s.Server is not null && Want(nameof(ForgeLine))) await ForgeLine(s);
            if (s.Server is not null && Want(nameof(WaterPipes))) await WaterPipes(s);
            if (s.Server is not null && Want(nameof(StorageBoardOnPipe))) await StorageBoardOnPipe(s);
            if (s.Server is not null && Want(nameof(Chiseling))) await Chiseling(s);
            if (s.Server is not null && Want(nameof(WalkThroughChiseled))) await WalkThroughChiseled(s);
            if (s.Server is not null && Want(nameof(WalkIntoThings))) await WalkIntoThings(s);
            if (s.Server is not null && Want(nameof(LightThroughChiseled))) await LightThroughChiseled(s);
            if (s.Server is not null && Want(nameof(WaterInChiseled))) await WaterInChiseled(s);
            if (s.Server is not null && Want(nameof(NewTreeKinds))) await NewTreeKinds(s);
            if (s.Server is not null && Want(nameof(GoatsAndPups))) await GoatsAndPups(s);
            if (s.Server is not null && Want(nameof(NewCrops))) await NewCrops(s);
            if (s.Server is not null && Want(nameof(ToolDurability))) await ToolDurability(s);
            if (s.Server is not null && Want(nameof(RulesLive))) await RulesLive(s);
            if (s.Server is not null && Want(nameof(ClayArmorAndPan))) await ClayArmorAndPan(s);
            if (s.Server is not null && Want(nameof(ToolsInHand))) await ToolsInHand(s);
            if (s.Server is not null && Only is not null && Want(nameof(HoldPoses))) await HoldPoses(s);
            if (s.Server is not null && Only is not null && Want(nameof(HeldThings))) await HeldThings(s);
            if (s.Server is not null && Only is not null && Want(nameof(BuildBlocksLook))) await BuildBlocksLook(s); // Probe.BuildBlocks.cs
            if (s.Server is not null && Only is not null && Want(nameof(Stone31Ruins))) await Stone31Ruins(s); // Probe.Stone31.cs: dasselbe in den Ruinen
            if (s.Server is not null && Only is not null && Want(nameof(Stone31Look))) await Stone31Look(s); // Probe.Stone31.cs: weitere Baustoffe aus Stein, Erde und Holz
            if (s.Server is not null && Only is not null && Want(nameof(OldWoodLook))) await OldWoodLook(s); // Probe.OldWood.cs: Möbel, Weg und Dach aus alten Brettern
            if (s.Server is not null && Only is not null && Want(nameof(WareRoofs))) await WareRoofs(s); // Probe.Wares.cs
            if (s.Server is not null && Only is not null && Want(nameof(WareClays))) await WareClays(s); // Probe.Wares.cs
            if (s.Server is not null && Only is not null && Want(nameof(WareSmall))) await WareSmall(s); // Probe.Wares.cs
            if (s.Server is not null && Only is not null && Want(nameof(WareLittle))) await WareLittle(s); // Probe.Wares.Little.cs: kleine Laternen, Roste, Reittiere, Korallenarmband
            if (s.Server is not null && Only is not null && Want(nameof(WoodLook))) await WoodLook(s); // Probe.WoodLook.cs: die Holzsorten-Möbel
            if (s.Server is not null && Only is not null && Want(nameof(MendWoods))) await MendWoods(s); // Probe.Mend.cs: behobene Mängel
            if (s.Server is not null && Only is not null && Want(nameof(MendMounts))) await MendMounts(s);
            if (s.Server is not null && Only is not null && Want(nameof(MendHot))) await MendHot(s);
            if (s.Server is not null && Only is not null && Want(nameof(MendTrain))) await MendTrain(s);
            if (s.Server is not null && Only is not null && Want(nameof(MendPick))) await MendPick(s);
            if (s.Server is not null && Only is not null && Want(nameof(MendGlacier))) await MendGlacier(s);
            if (s.Server is not null && Only is not null && Want(nameof(BigGatesLook))) await BigGatesLook(s); // Probe.BigGates.cs: die großen Holztore
            if (s.Server is not null && Only is not null && Want(nameof(MasonryLook))) await MasonryLook(s);
            if (s.Server is not null && Only is not null && Want(nameof(BuildHouse))) await BuildHouse(s); // Probe.BuildLook.cs: Fachwerkhaus mit Stube, Tafeln, die eigene Hand
            if (s.Server is not null && Only is not null && Want(nameof(BuildPanels))) await BuildPanels(s);
            if (s.Server is not null && Only is not null && Want(nameof(BuildHand))) await BuildHand(s);
            if (s.Server is not null && Only is not null && Want(nameof(RoomLight))) await RoomLight(s); // Probe.RoomLight.cs: wie hell Zimmer mit Fenstern sind
            if (s.Server is not null && Only is not null && Want(nameof(WallForms))) await WallForms(s);
            if (s.Server is not null && Only is not null && Want(nameof(GlazeworkLook))) await GlazeworkLook(s);
            if (s.Server is not null && Only is not null && Want(nameof(WinterLook))) await WinterLook(s); // Probe.Winter.cs: Kandare, Vieh im Frost, Hackmesser, Bienen
            if (s.Server is not null && Only is not null && Want(nameof(JoineryLook))) await JoineryLook(s);
            if (s.Server is not null && Only is not null && Want(nameof(FloraLook))) await FloraLook(s);
            if (s.Server is not null && Only is not null && Want(nameof(NatureLook))) await NatureLook(s); // Probe.Nature.cs: Riff, Ufer, Flechten, Funde
            if (s.Server is not null && Only is not null && Want(nameof(TimberworkLook))) await TimberworkLook(s);
            if (s.Server is not null && Only is not null && Want(nameof(SteelThings))) await SteelThings(s); // Probe.Steel.cs: Puddelofen, Konverter, Supraleiterkabel
            if (s.Server is not null && Only is not null && Want(nameof(SteelWork))) await SteelWork(s);
            if (s.Server is not null && Only is not null && Want(nameof(SteelStore))) await SteelStore(s);
            if (s.Server is not null && Want(nameof(Mills))) await Mills(s);
            if (s.Server is not null && Want(nameof(Kitchen))) await Kitchen(s);
            if (s.Server is not null && Want(nameof(Oven))) await Oven(s);
            if (s.Server is not null && Want(nameof(Board))) await Board(s);
            if (s.Server is not null && Want(nameof(Pie))) await Pie(s);
            if (s.Server is not null && Want(nameof(Drink))) await Drink(s);
            if (s.Server is not null && Want(nameof(SleepAndBeds))) await SleepAndBeds(s);
            if (s.Server is not null && Want(nameof(SleepByEpoch))) await SleepByEpoch(s);
            if (s.Server is not null && Want(nameof(SleepWork))) await SleepWork(s);
            if (s.Server is not null && Want(nameof(LampsByEpoch))) await LampsByEpoch(s);
            if (s.Server is not null && Want(nameof(StovesByEpoch))) await StovesByEpoch(s);
            if (s.Server is not null && Want(nameof(Electricity))) await Electricity(s);
            if (s.Server is not null && Want(nameof(PowerLines))) await PowerLines(s);
            if (s.Server is not null && Want(nameof(ConstructWalls))) await ConstructWalls(s);
            if (s.Server is not null && Want(nameof(Gates))) await Gates(s);
            if (s.Server is not null && Want(nameof(FenceRows))) await FenceRows(s);
            if (s.Server is not null && Want(nameof(FencePen))) await FencePen(s);
            if (s.Server is not null && Want(nameof(GlazingLook))) await GlazingLook(s);
            if (s.Server is not null && Want(nameof(ChipsLook))) await ChipsLook(s);
            if (s.Server is not null && Want(nameof(ControlsLook))) await ControlsLook(s);
            if (s.Server is not null && Want(nameof(EstateLook))) await EstateLook(s);
            if (s.Server is not null && Want(nameof(CellsLook))) await CellsLook(s);
            if (s.Server is not null && Want(nameof(OutfitLook))) await OutfitLook(s);
            if (s.Server is not null && Want(nameof(OreSearch))) await OreSearch(s);
            if (s.Server is not null && Want(nameof(MapMarks))) await MapMarks(s);
            if (s.Server is not null && Want(nameof(BoatsLook))) await BoatsLook(s);
            if (s.Server is not null && Want(nameof(BoatParade))) await BoatParade(s);
            if (s.Server is not null && Only is not null && Want(nameof(BoatLantern))) await BoatLantern(s); // Probe.BoatLantern.cs: Laterne am Mast
            if (s.Server is not null && Only is not null && Want(nameof(BoatLookout))) await BoatLookout(s); // Probe.BoatLookout.cs: Haltung im Ausguck
            if (s.Server is not null && Want(nameof(AnglingLook))) await AnglingLook(s);
            if (s.Server is not null && Want(nameof(FishesLook))) await FishesLook(s);
            if (s.Server is not null && Want(nameof(SpeciesLook))) await SpeciesLook(s);
            if (s.Server is not null && Want(nameof(SpeciesClose))) await SpeciesClose(s);
            if (s.Server is not null && Want(nameof(BoatEngineLook))) await BoatEngineLook(s);
            if (s.Server is not null && Want(nameof(BoatNetLook))) await BoatNetLook(s);
            if (s.Server is not null && Want(nameof(BoatIceLook))) await BoatIceLook(s);
            if (s.Server is not null && Want(nameof(BoatSounderLook))) await BoatSounderLook(s);
            if (s.Server is not null && Want(nameof(RodsLook))) await RodsLook(s);
            if (s.Server is not null && Want(nameof(CoreDrill))) await CoreDrill(s);
            if (s.Server is not null && Want(nameof(ScoopWheel))) await ScoopWheel(s);
            if (s.Server is not null && Want(nameof(Stamps))) await Stamps(s);
            if (s.Server is not null && Want(nameof(Gin))) await Gin(s);
            if (s.Server is not null && Want(nameof(Cattle))) await Cattle(s);
            if (s.Server is not null && Want(nameof(Halter))) await Halter(s);
            if (s.Server is not null && Want(nameof(Smoking))) await Smoking(s);
            if (s.Server is not null && Want(nameof(Drying))) await Drying(s);
            if (s.Server is not null && Want(nameof(BlockPictures))) await BlockPictures(s);
            if (s.Server is not null && Want(nameof(RockSalt))) await RockSalt(s);
            if (s.Server is not null && Want(nameof(PeatLook))) await PeatLook(s);
            if (s.Server is not null && Want(nameof(PeatFire))) await PeatFire(s);
            if (s.Server is not null && Want(nameof(TreeSeedLook))) await TreeSeedLook(s);
            if (s.Server is not null && Want(nameof(BerryStages))) await BerryStages(s);
            if (s.Server is not null && Want(nameof(BerryLooks))) await BerryLooks(s);
            if (s.Server is not null && Want(nameof(BerryLooksAll))) await BerryLooksAll(s);
            if (s.Server is not null && Want(nameof(BerryWood))) await BerryWood(s);
            if (s.Server is not null && Want(nameof(BerryWild))) await BerryWild(s);
            if (s.Server is not null && Want(nameof(BerryWork))) await BerryWork(s);
            if (s.Server is not null && Want(nameof(BerryCost))) await BerryCost(s);
            if (s.Server is not null && Want(nameof(Curing))) await Curing(s);
            if (s.Server is not null && Want(nameof(RecipeTimes))) await RecipeTimes(s);
            if (s.Server is not null && Want(nameof(MealsLook))) await MealsLook(s);
            if (s.Server is not null && Want(nameof(CharcoalPit))) await CharcoalPit(s);
            if (s.Server is not null && Want(nameof(WildFire))) await WildFire(s);
            if (s.Server is not null && Want(nameof(Falling))) await Falling(s);
            if (s.Server is not null && Want(nameof(Plow))) await Plow(s);
            if (s.Server is not null && Want(nameof(Felling))) await Felling(s);
            if (s.Server is not null && Want(nameof(AutoWorkLook))) await AutoWorkLook(s);
            if (s.Server is not null && Want(nameof(HoldKnapLook))) await HoldKnapLook(s);
            if (s.Server is not null && Want(nameof(WorkMenuLook))) await WorkMenuLook(s);
            if (s.Server is not null && Want(nameof(BowyerWork))) await BowyerWork(s);
            if (s.Server is not null && Want(nameof(BowyerLook))) await BowyerLook(s);
            if (s.Server is not null && Want(nameof(BowyerBench))) await BowyerBench(s);
            if (s.Server is not null && Want(nameof(QuenchLook))) await QuenchLook(s);
            if (s.Server is not null && Want(nameof(RoomHeatLook))) await RoomHeatLook(s);
            if (s.Server is not null && Want(nameof(RoomSmokeLook))) await RoomSmokeLook(s);
            if (s.Server is not null && Want(nameof(ChimneyLook))) await ChimneyLook(s);
            if (s.Server is not null && Want(nameof(ChimneyKinds))) await ChimneyKinds(s);
            if (s.Server is not null && Want(nameof(ChimneyFires))) await ChimneyFires(s);
            if (s.Server is not null && Want(nameof(WorldCraftLogs))) await WorldCraftLogs(s); // In der Welt herstellen (Probe.WorldCraft.cs)
            if (s.Server is not null && Want(nameof(WorldCraftSaw))) await WorldCraftSaw(s);
            if (s.Server is not null && Want(nameof(WorldCraftGround))) await WorldCraftGround(s);
            if (s.Server is not null && Want(nameof(WorldCraftHeaps))) await WorldCraftHeaps(s);
            if (s.Server is not null && Want(nameof(WorldCraftKitchen))) await WorldCraftKitchen(s); // Probe.WorldCraft.Kitchen.cs
            if (s.Server is not null && Want(nameof(WorldCraftPages))) await WorldCraftPages(s);
            if (s.Server is not null && Want(nameof(ShroomFarmLooks))) await ShroomFarmLooks(s); // Pilzzucht (Probe.ShroomFarm.cs)
            if (s.Server is not null && Want(nameof(ShroomFarmDeeds))) await ShroomFarmDeeds(s);
            if (s.Server is not null && Want(nameof(ShroomFarmGrows))) await ShroomFarmGrows(s);
            if (s.Server is not null && Want(nameof(ShroomFarmBags))) await ShroomFarmBags(s); // Probe.ShroomFarm.Bags.cs
            if (s.Server is not null && Want(nameof(EarthStages))) await EarthStages(s);
            if (s.Server is not null && Want(nameof(EarthHouse))) await EarthHouse(s);
            if (s.Server is not null && Want(nameof(RammerLook))) await RammerLook(s);
            if (s.Server is not null && Want(nameof(EarthPages))) await EarthPages(s);
            if (s.Server is not null && Want(nameof(UprightSlabs))) await UprightSlabs(s);
            if (s.Server is not null && Want(nameof(TreeParade))) await TreeParade(s);
            if (s.Server is not null && Want(nameof(Saplings))) await Saplings(s);
            if (s.Server is not null && Want(nameof(GiantByHand))) await GiantByHand(s);
            if (s.Server is not null && Want(nameof(Lexicon))) await Lexicon(s);
            if (s.Server is not null && Want(nameof(TorchHolders))) await TorchHolders(s);
            if (s.Server is not null && Want(nameof(TorchLook))) await TorchLook(s);
            if (s.Server is not null && Want(nameof(CharacterLook))) await CharacterLook(s);
            if (s.Server is not null && Only is not null && Want(nameof(Company))) await Company(s); // Probe.Company.cs
            if (s.Server is not null && Want(nameof(GearLook))) await GearLook(s);
            if (s.Server is not null && Want(nameof(HelmLook))) await HelmLook(s);
            if (s.Server is not null && Want(nameof(ArmorStandLook))) await ArmorStandLook(s);
            if (s.Server is not null && Want(nameof(ArmorFormsLook))) await ArmorFormsLook(s);
            if (s.Server is not null && Want(nameof(ArmorTypesLook))) await ArmorTypesLook(s);
            if (s.Server is not null && Want(nameof(ShieldBlocking))) await ShieldBlocking(s);
            if (s.Server is not null && Want(nameof(BowAndSpear))) await BowAndSpear(s);
            if (s.Server is not null && Want(nameof(Arsenal))) await Arsenal(s);
            if (s.Server is not null && Want(nameof(GunBenchLook))) await GunBenchLook(s);
            if (s.Server is not null && Want(nameof(GunsLook))) await GunsLook(s);
            if (s.Server is not null && Want(nameof(GunsIndustry))) await GunsIndustry(s);
            if (s.Server is not null && Want(nameof(GunsElectric))) await GunsElectric(s);
            if (s.Server is not null && Want(nameof(GunsModern))) await GunsModern(s);
            if (s.Server is not null && Want(nameof(GunModsLook))) await GunModsLook(s);
            if (s.Server is not null && Want(nameof(GunMachinesLook))) await GunMachinesLook(s);
            if (s.Server is not null && Want(nameof(GunBenchLater))) await GunBenchLater(s);
            if (s.Server is not null && Want(nameof(GunOthersLook))) await GunOthersLook(s);
            if (s.Server is not null && Want(nameof(MonsterLoot))) await MonsterLoot(s);
            if (s.Server is not null && Want(nameof(SecondForms))) await SecondForms(s);
            if (s.Server is not null && Want(nameof(Warfare))) await Warfare(s);
            if (s.Server is not null && Want(nameof(Noises))) await Noises(s);
            if (s.Server is not null && Want(nameof(NatureSound))) await NatureSound(s);
            if (s.Server is not null && Only is not null && Want(nameof(SoundCheck))) await Tried(nameof(SoundCheck), () => SoundCheck(s));
            if (s.Server is not null && Only is not null && Want(nameof(SoundDeeds))) await Tried(nameof(SoundDeeds), () => SoundDeeds(s));
            if (s.Server is not null && Only is not null && Want(nameof(SoundBeasts))) await Tried(nameof(SoundBeasts), () => SoundBeasts(s));
            if (s.Server is not null && Only is not null && Want(nameof(SoundGrowl))) await Tried(nameof(SoundGrowl), () => SoundGrowl(s));
            if (s.Server is not null && Only is not null && Want(nameof(SoundScenes))) await Tried(nameof(SoundScenes), () => SoundScenes(s));
            if (s.Server is not null && Only is not null && Want(nameof(RainRings))) await Tried(nameof(RainRings), () => RainRings(s));
            if (s.Server is not null && Only is not null && Want(nameof(RoomSwitch))) await Tried(nameof(RoomSwitch), () => RoomSwitch(s));
            if (s.Server is not null && Only is not null && Want(nameof(SoundPrice))) await Tried(nameof(SoundPrice), () => SoundPrices(s)); // steckt auch in SoundScenes
            if (s.Server is not null && Only is not null && Want(nameof(MusicLook))) await MusicLook(s);
            if (s.Server is not null && Only is not null && Want(nameof(MusicCost))) await MusicCost(s);
            if (s.Server is not null && Want(nameof(RuinsLook))) await RuinsLook(s);
            if (s.Server is not null && Only is not null && Want(nameof(RuinsMine))) await RuinsMine(s); // nur auf Wunsch, RuinsLook zeigt ihn mit
            if (s.Server is not null && Want(nameof(RuinsRealLook))) await RuinsRealLook(s);
            if (s.Server is not null && Only is not null && Want(nameof(MeadowHerbs))) await MeadowHerbs(s); // nur auf Wunsch
            if (s.Server is not null && Only is not null && Want(nameof(MeadowChurn))) await MeadowChurn(s); // nur auf Wunsch
            if (s.Server is not null && Only is not null && Want(nameof(MeadowFloor))) await MeadowFloor(s); // nur auf Wunsch
            if (s.Server is not null && Only is not null && Want(nameof(MeadowThings))) await MeadowThings(s); // nur auf Wunsch
            if (s.Server is not null && Only is not null && Want(nameof(MeadowElevator))) await MeadowElevator(s); // nur auf Wunsch
            if (s.Server is not null && Only is not null && Want(nameof(MetalFigures))) await MetalFigures(s); // nur auf Wunsch
            if (s.Server is not null && Only is not null && Want(nameof(MetalThings))) await MetalThings(s); // nur auf Wunsch
            if (s.Server is not null && Only is not null && Want(nameof(MetalBellows))) await MetalBellows(s); // nur auf Wunsch
            if (s.Server is not null && Only is not null && Want(nameof(ClutterShow))) await ClutterShow(s); // nur auf Wunsch
            if (s.Server is not null && Only is not null && Want(nameof(ClutterItems))) await ClutterItems(s); // nur auf Wunsch
            if (s.Server is not null && Only is not null && Want(nameof(ClutterPlaces))) await ClutterPlaces(s); // nur auf Wunsch
            if (s.Server is not null && Only is not null && Want(nameof(LandShow))) await Tried(nameof(LandShow), () => LandShow(s)); // nur auf Wunsch
            if (s.Server is not null && Only is not null && Want(nameof(LandPlaces))) await Tried(nameof(LandPlaces), () => LandPlaces(s)); // nur auf Wunsch
            if (s.Server is not null && Only is not null && Want(nameof(LandFarOpen))) await Tried(nameof(LandFarOpen), () => LandFarOpen(s)); // nur auf Wunsch
            if (s.Server is not null && Only is not null && Want(nameof(LandHoles))) await Tried(nameof(LandHoles), () => LandHoles(s)); // nur auf Wunsch
            if (s.Server is not null && Only is not null && Want(nameof(LandRocks))) await Tried(nameof(LandRocks), () => LandRocks(s)); // nur auf Wunsch
            if (s.Server is not null && Only is not null && Want(nameof(LandTreehouse))) await Tried(nameof(LandTreehouse), () => LandTreehouse(s)); // nur auf Wunsch
            if (s.Server is not null && Only is not null && Want(nameof(WallShow))) await Tried(nameof(WallShow), () => WallShow(s)); // nur auf Wunsch
            if (s.Server is not null && Only is not null && Want(nameof(WallItems))) await Tried(nameof(WallItems), () => WallItems(s)); // nur auf Wunsch
            if (s.Server is not null && Only is not null && Want(nameof(WallWork))) await Tried(nameof(WallWork), () => WallWork(s)); // nur auf Wunsch
            if (s.Server is not null && Only is not null && Want(nameof(WallPlaces))) await Tried(nameof(WallPlaces), () => WallPlaces(s)); // nur auf Wunsch
            if (s.Server is not null && Only is not null && Want(nameof(FindsShow))) await FindsShow(s); // nur auf Wunsch
            if (s.Server is not null && Only is not null && Want(nameof(FindsItems))) await FindsItems(s); // nur auf Wunsch
            if (s.Server is not null && Only is not null && Want(nameof(FindsPlaces))) await FindsPlaces(s); // nur auf Wunsch
            if (s.Server is not null && Only is not null && Want(nameof(DepthsSites))) await Tried(nameof(DepthsSites), () => DepthsSites(s)); // nur auf Wunsch
            if (s.Server is not null && Only is not null && Want(nameof(DepthsMusic))) await Tried(nameof(DepthsMusic), () => DepthsMusic(s)); // nur auf Wunsch
            if (s.Server is not null && Only is not null && Want(nameof(DepthsCamps))) await Tried(nameof(DepthsCamps), () => DepthsCamps(s)); // nur auf Wunsch
            if (s.Server is not null && Only is not null && Want(nameof(GraveShow))) await Tried(nameof(GraveShow), () => GraveShow(s)); // nur auf Wunsch
            if (s.Server is not null && Only is not null && Want(nameof(GraveItems))) await Tried(nameof(GraveItems), () => GraveItems(s)); // nur auf Wunsch
            if (s.Server is not null && Only is not null && Want(nameof(SiteLook))) await Tried(nameof(SiteLook), () => SiteLook(s)); // nur auf Wunsch
            if (s.Server is not null && Only is not null && Want(nameof(SiteClimates))) await Tried(nameof(SiteClimates), () => SiteClimates(s)); // nur auf Wunsch
            if (s.Server is not null && Only is not null && Want(nameof(SiteSmall))) await Tried(nameof(SiteSmall), () => SiteSmall(s)); // nur auf Wunsch
            if (s.Server is not null && Only is not null && Want(nameof(FurnishShow))) await FurnishShow(s); // nur auf Wunsch
            if (s.Server is not null && Only is not null && Want(nameof(FurnishPictures))) await FurnishPictures(s); // nur auf Wunsch
            if (s.Server is not null && Only is not null && Want(nameof(FurnishItems))) await FurnishItems(s); // nur auf Wunsch
            if (s.Server is not null && Only is not null && Want(nameof(FurnishPlaces))) await FurnishPlaces(s); // nur auf Wunsch
            if (s.Server is not null && Only is not null && Want(nameof(HomeRoom))) await HomeRoom(s); // nur auf Wunsch
            if (s.Server is not null && Only is not null && Want(nameof(HomeSorts))) await HomeSorts(s); // nur auf Wunsch
            if (s.Server is not null && Only is not null && Want(nameof(HomeBlankets))) await HomeBlankets(s); // nur auf Wunsch
            if (s.Server is not null && Only is not null && Want(nameof(HomeItems))) await HomeItems(s); // nur auf Wunsch
            if (s.Server is not null && Only is not null && Want(nameof(HandCabinets))) await HandCabinets(s); // nur auf Wunsch
            if (s.Server is not null && Only is not null && Want(nameof(HandDoors))) await HandDoors(s); // nur auf Wunsch
            if (s.Server is not null && Only is not null && Want(nameof(WindowShow))) await WindowShow(s); // nur auf Wunsch
            if (s.Server is not null && Only is not null && Want(nameof(WindowRooms))) await WindowRooms(s); // nur auf Wunsch
            if (s.Server is not null && Only is not null && Want(nameof(WindowInfo))) await WindowInfo(s); // nur auf Wunsch
            if (s.Server is not null && Only is not null && Want(nameof(HandWalls))) await HandWalls(s); // nur auf Wunsch
            if (s.Server is not null && Only is not null && Want(nameof(HandCuts))) await HandCuts(s); // nur auf Wunsch
            if (s.Server is not null && Only is not null && Want(nameof(HandBeams))) await HandBeams(s); // nur auf Wunsch
            if (s.Server is not null && Only is not null && Want(nameof(HandItems))) await HandItems(s); // nur auf Wunsch
            if (s.Server is not null && Only is not null && Want(nameof(LateThings))) await LateThings(s); // nur auf Wunsch
            if (s.Server is not null && Only is not null && Want(nameof(LateFigures))) await LateFigures(s); // nur auf Wunsch
            if (s.Server is not null && Only is not null && Want(nameof(LatePlaces))) await LatePlaces(s); // nur auf Wunsch
            if (s.Server is not null && Only is not null && Want(nameof(LateBoats))) await LateBoats(s); // nur auf Wunsch
            if (s.Server is not null && Only is not null && Want(nameof(LateTexts))) await LateTexts(s); // nur auf Wunsch
            if (s.Server is not null && Only is not null && Want(nameof(VariantThings))) await VariantThings(s); // nur auf Wunsch
            if (s.Server is not null && Only is not null && Want(nameof(VariantBernd))) await VariantBernd(s); // nur auf Wunsch
            if (s.Server is not null && Only is not null && Want(nameof(VariantRooms))) await VariantRooms(s); // nur auf Wunsch
            if (s.Server is not null && Only is not null && Want(nameof(VariantWork))) await VariantWork(s); // nur auf Wunsch
            if (s.Server is not null && Only is not null && Want(nameof(VariantTexts))) await VariantTexts(s); // nur auf Wunsch
            if (s.Server is not null && Only is not null && Want(nameof(VariantRods))) await VariantRods(s); // nur auf Wunsch
            if (s.Server is not null && Only is not null && Want(nameof(HouseKitchen))) await HouseKitchen(s); // nur auf Wunsch
            if (s.Server is not null && Only is not null && Want(nameof(HouseBath))) await HouseBath(s); // nur auf Wunsch
            if (s.Server is not null && Only is not null && Want(nameof(HouseLiving))) await HouseLiving(s); // nur auf Wunsch
            if (s.Server is not null && Only is not null && Want(nameof(HouseLamps))) await HouseLamps(s); // nur auf Wunsch
            if (s.Server is not null && Only is not null && Want(nameof(HouseSorts))) await HouseSorts(s); // nur auf Wunsch
            if (s.Server is not null && Only is not null && Want(nameof(HouseItems))) await HouseItems(s); // nur auf Wunsch
            if (s.Server is not null && Only is not null && Want(nameof(GardenYard))) await GardenYard(s); // nur auf Wunsch
            if (s.Server is not null && Only is not null && Want(nameof(GardenConcrete))) await GardenConcrete(s); // nur auf Wunsch
            if (s.Server is not null && Only is not null && Want(nameof(GardenDoors))) await GardenDoors(s); // nur auf Wunsch
            if (s.Server is not null && Only is not null && Want(nameof(GardenSorts))) await GardenSorts(s); // nur auf Wunsch
            if (s.Server is not null && Only is not null && Want(nameof(GardenItems))) await GardenItems(s); // nur auf Wunsch
            if (s.Server is not null && Only is not null && Want(nameof(LeisureFountains))) await LeisureFountains(s); // nur auf Wunsch (Probe.Leisure.cs)
            if (s.Server is not null && Only is not null && Want(nameof(LeisureTanks))) await LeisureTanks(s); // nur auf Wunsch (Probe.Leisure.cs)
            if (s.Server is not null && Only is not null && Want(nameof(LeisureSnow))) await LeisureSnow(s); // nur auf Wunsch (Probe.Leisure.cs)
            if (s.Server is not null && Only is not null && Want(nameof(LeisureFireworks))) await LeisureFireworks(s); // nur auf Wunsch (Probe.Leisure.cs)
            if (s.Server is not null && Only is not null && Want(nameof(LeisureGarden))) await LeisureGarden(s); // nur auf Wunsch (Probe.Leisure.cs)
            if (s.Server is not null && Only is not null && Want(nameof(LeisureItems))) await LeisureItems(s); // nur auf Wunsch (Probe.Leisure.cs)
            if (s.Server is not null && Only is not null && Want(nameof(PantryGearShow))) await Tried(nameof(PantryGearShow), () => PantryGearShow(s)); // nur auf Wunsch (Probe.Pantry.cs)
            if (s.Server is not null && Only is not null && Want(nameof(PantryWork))) await Tried(nameof(PantryWork), () => PantryWork(s)); // nur auf Wunsch (Probe.Pantry.cs)
            if (s.Server is not null && Only is not null && Want(nameof(PantryGrowth))) await Tried(nameof(PantryGrowth), () => PantryGrowth(s)); // nur auf Wunsch (Probe.Pantry.cs)
            if (s.Server is not null && Only is not null && Want(nameof(PantryThings))) await Tried(nameof(PantryThings), () => PantryThings(s)); // nur auf Wunsch (Probe.Pantry.cs)
            if (s.Server is not null && Only is not null && Want(nameof(DyeWork))) await Tried(nameof(DyeWork), () => DyeWork(s)); // nur auf Wunsch (Probe.Dyeing.cs)
            if (s.Server is not null && Only is not null && Want(nameof(DyeSilk))) await Tried(nameof(DyeSilk), () => DyeSilk(s)); // nur auf Wunsch (Probe.Dyeing.cs)
            if (s.Server is not null && Only is not null && Want(nameof(DyeSoap))) await Tried(nameof(DyeSoap), () => DyeSoap(s)); // nur auf Wunsch (Probe.Dyeing.cs)
            if (s.Server is not null && Only is not null && Want(nameof(DyeFields))) await Tried(nameof(DyeFields), () => DyeFields(s)); // nur auf Wunsch (Probe.Dyeing.cs)
            if (s.Server is not null && Only is not null && Want(nameof(DyeChute))) await Tried(nameof(DyeChute), () => DyeChute(s)); // nur auf Wunsch (Probe.Dyeing.cs)
            if (s.Server is not null && Only is not null && Want(nameof(DyeThings))) await Tried(nameof(DyeThings), () => DyeThings(s)); // nur auf Wunsch (Probe.Dyeing.cs)
            if (s.Server is not null && Only is not null && Want(nameof(PreservesJars))) await PreservesJars(s); // nur auf Wunsch (Probe.Preserves.cs)
            if (s.Server is not null && Only is not null && Want(nameof(PreservesKettles))) await PreservesKettles(s); // nur auf Wunsch (Probe.Preserves.cs)
            if (s.Server is not null && Only is not null && Want(nameof(PreservesLine))) await PreservesLine(s); // nur auf Wunsch (Probe.Preserves.cs)
            if (s.Server is not null && Only is not null && Want(nameof(PreservesShelf))) await PreservesShelf(s); // nur auf Wunsch (Probe.Preserves.cs)
            if (s.Server is not null && Only is not null && Want(nameof(PreservesItems))) await PreservesItems(s); // nur auf Wunsch (Probe.Preserves.cs)
            if (s.Server is not null && Only is not null && Want(nameof(RelicsWrecks))) await Tried(nameof(RelicsWrecks), () => RelicsWrecks(s)); // nur auf Wunsch (Probe.Relics.cs)
            if (s.Server is not null && Only is not null && Want(nameof(RelicsIce))) await Tried(nameof(RelicsIce), () => RelicsIce(s)); // nur auf Wunsch (Probe.Relics.cs)
            if (s.Server is not null && Only is not null && Want(nameof(RelicsTemples))) await Tried(nameof(RelicsTemples), () => RelicsTemples(s)); // nur auf Wunsch (Probe.Relics.cs)
            if (s.Server is not null && Only is not null && Want(nameof(RelicsFossils))) await Tried(nameof(RelicsFossils), () => RelicsFossils(s)); // nur auf Wunsch (Probe.Relics.cs)
            if (s.Server is not null && Only is not null && Want(nameof(RelicsItems))) await Tried(nameof(RelicsItems), () => RelicsItems(s)); // nur auf Wunsch (Probe.Relics.cs)
            if (s.Server is not null && Only is not null && Want(nameof(EpochFigures))) await Tried(nameof(EpochFigures), () => EpochFigures(s)); // nur auf Wunsch
            if (s.Server is not null && Only is not null && Want(nameof(EpochThings))) await Tried(nameof(EpochThings), () => EpochThings(s)); // nur auf Wunsch
            if (s.Server is not null && Only is not null && Want(nameof(EpochWork))) await Tried(nameof(EpochWork), () => EpochWork(s)); // nur auf Wunsch
            if (s.Server is not null && Only is not null && Want(nameof(WoolSheep))) await Tried(nameof(WoolSheep), () => WoolSheep(s)); // nur auf Wunsch
            if (s.Server is not null && Only is not null && Want(nameof(WoolRoom))) await Tried(nameof(WoolRoom), () => WoolRoom(s)); // nur auf Wunsch
            if (s.Server is not null && Only is not null && Want(nameof(WoolThings))) await Tried(nameof(WoolThings), () => WoolThings(s)); // nur auf Wunsch
            if (s.Server is not null && Only is not null && Want(nameof(WoolWear))) await Tried(nameof(WoolWear), () => WoolWear(s)); // nur auf Wunsch
            if (s.Server is not null && Only is not null && Want(nameof(WoolBook))) await Tried(nameof(WoolBook), () => WoolBook(s)); // nur auf Wunsch
            if (s.Server is not null && Only is not null && Want(nameof(HerdLineup))) await Tried(nameof(HerdLineup), () => HerdLineup(s)); // nur auf Wunsch
            if (s.Server is not null && Only is not null && Want(nameof(HerdRide))) await Tried(nameof(HerdRide), () => HerdRide(s)); // nur auf Wunsch
            if (s.Server is not null && Only is not null && Want(nameof(HerdThings))) await Tried(nameof(HerdThings), () => HerdThings(s)); // nur auf Wunsch
            if (s.Server is not null && Only is not null && Want(nameof(HerdTaken))) await Tried(nameof(HerdTaken), () => HerdTaken(s)); // nur auf Wunsch
            if (s.Server is not null && Only is not null && Want(nameof(HerdVoices))) await Tried(nameof(HerdVoices), () => HerdVoices(s)); // nur auf Wunsch
            if (s.Server is not null && Only is not null && Want(nameof(HerdBook))) await Tried(nameof(HerdBook), () => HerdBook(s)); // nur auf Wunsch
            if (s.Server is not null && Want(nameof(WrecksFirst))) await WrecksFirst(s);
            if (s.Server is not null && Want(nameof(WrecksMachines))) await WrecksMachines(s);
            if (s.Server is not null && Want(nameof(WrecksSmall))) await WrecksSmall(s);
            if (s.Server is not null && Want(nameof(WrecksInside))) await WrecksInside(s);
            if (s.Server is not null && Only is not null && Want(nameof(WrecksElsewhere))) await WrecksElsewhere(s); // nur auf Wunsch
            if (s.Server is not null && Only is not null && Want(nameof(WrecksHeld))) await WrecksHeld(s); // nur auf Wunsch
            if (s.Server is not null && Want(nameof(HealingLook))) await HealingLook(s);
            if (s.Server is not null && Want(nameof(HealOthersLook))) await HealOthersLook(s);
            if (s.Server is not null && Want(nameof(FormsFood))) await FormsFood(s);
            if (s.Server is not null && Want(nameof(FormsVessel))) await FormsVessel(s);
            if (s.Server is not null && Want(nameof(FormsMaterial))) await FormsMaterial(s);
            if (s.Server is not null && Want(nameof(FormsArmor))) await FormsArmor(s);
            if (s.Server is not null && Want(nameof(FormsPlant))) await FormsPlant(s);
            if (s.Server is not null && Only is not null && Want(nameof(SymbolSheets))) await SymbolSheets(s); // nur auf Wunsch
            if (s.Server is not null && Want(nameof(LandscapeLook))) await LandscapeLook(s);
            if (s.Server is not null && Want(nameof(RiversLook))) await RiversLook(s);
            if (s.Server is not null && Want(nameof(CoastLook))) await CoastLook(s);
            if (s.Server is not null && Only is not null && Want(nameof(FrameCost))) await FrameCost(s);
            if (s.Server is not null && Only is not null && Want(nameof(Settings))) await Settings(s);
            if (s.Server is not null && Only is not null && Want(nameof(SettingsLevels))) await SettingsLevels(s);
            if (s.Server is not null && Only is not null && Want(nameof(LanguageLook))) await LanguageLook(s);
            if (s.Server is not null && Only is not null && Want(nameof(SettingsLevelsFar))) await SettingsLevelsFar(s);
            if (s.Server is not null && Only is not null && Want(nameof(SightLook))) await SightLook(s);
            if (s.Server is not null && Only is not null && Want(nameof(GrassLook))) await GrassLook(s);
            if (s.Server is not null && Only is not null && Want(nameof(GrassKin))) await GrassKin(s);
            if (s.Server is not null && Only is not null && Want(nameof(GrassShade))) await GrassShade(s);
            if (s.Server is not null && Only is not null && Want(nameof(HorizonLook))) await HorizonLook(s);
            if (s.Server is not null && Only is not null && Want(nameof(HorizonSeasons))) await HorizonSeasons(s);
            if (s.Server is not null && Only is not null && Want(nameof(HorizonFlight))) await HorizonFlight(s);
            if (s.Server is not null && Only is not null && Want(nameof(FarLandMemory))) await FarLandMemory(s);
            if (s.Server is not null && Only is not null && Want(nameof(FarLandOff))) await FarLandOff(s);
            if (s.Server is not null && Only is not null && Want(nameof(FarLandLook))) await FarLandLook(s);
            if (s.Server is not null && Only is not null && Want(nameof(FarLandCost))) await FarLandCost(s);
            if (s.Server is not null && Only is not null && Want(nameof(FarLandSeam))) await FarLandSeam(s);
            if (s.Server is not null && Only is not null && Want(nameof(FarLandPeak))) await FarLandPeak(s);
            if (s.Server is not null && Only is not null && Want(nameof(FarLandMove))) await FarLandMove(s);
            if (s.Server is not null && Only is not null && Want(nameof(FarLandDetail))) await FarLandDetail(s);
            if (s.Server is not null && Only is not null && Want(nameof(FarLandSwap))) await FarLandSwap(s);
            if (s.Server is not null && Only is not null && Want(nameof(FarLandAir))) await FarLandAir(s);
            if (s.Server is not null && Only is not null && Want(nameof(FarLandSun))) await FarLandSun(s);
            if (s.Server is not null && Only is not null && Want(nameof(FarLandFlight))) await FarLandFlight(s);
            if (s.Server is not null && Only is not null && Want(nameof(FarLandHoles))) await FarLandHoles(s);
            if (s.Server is not null && Only is not null && Want(nameof(FarLandWalk))) await FarLandWalk(s);
            if (s.Server is not null && Only is not null && Want(nameof(FarLandShore))) await FarLandShore(s);
            if (s.Server is not null && Only is not null && Want(nameof(FarLandSkies))) await FarLandSkies(s); // nur auf Wunsch
            if (s.Server is not null && Only is not null && Want(nameof(FarLandRain))) await FarLandRain(s);
            if (s.Server is not null && Only is not null && Want(nameof(TideLook))) await TideLook(s); // Paket Himmel (Probe.Himmel.cs)
            if (s.Server is not null && Only is not null && Want(nameof(StarLook))) await StarLook(s); // Probe.Sterne.cs
            if (s.Server is not null && Only is not null && Want(nameof(SandLook))) await SandLook(s);
            if (s.Server is not null && Only is not null && Want(nameof(FarLandBuilt))) s = await FarLandBuilt(s); // startet die Welt neu
            if (s.Server is not null && Want(nameof(WaterworldLook))) await WaterworldLook(s);
            if (s.Server is not null && Want(nameof(WaterPlantsLook))) await WaterPlantsLook(s);
            if (s.Server is not null && Want(nameof(WaterAnimals))) await WaterAnimals(s);
            if (s.Server is not null && Want(nameof(SeaLifeLook))) await SeaLifeLook(s);
            if (s.Server is not null && Only is not null && Want(nameof(DayLook))) await DayLook(s); // Probe.DayLook.cs
            if (s.Server is not null && Only is not null && Want(nameof(RainLook))) await RainLook(s); // Probe.DayLook.cs
            if (s.Server is not null && Only is not null && Want(nameof(LookCost))) await LookCost(s); // Probe.DayLook.cs
            if (s.Server is not null && Only is not null && Want(nameof(WaterLook))) await WaterLook(s); // Probe.DayLook.cs
            if (s.Server is not null && Only is not null && Want(nameof(FireLook))) await FireLook(s); // Probe.DayLook.cs; zuletzt, sein Haus steht sonst im Bild
            if (s.Server is not null && Want(nameof(ForestLook))) await ForestLook(s);
            if (s.Server is not null && Want(nameof(BoulderLook))) await BoulderLook(s);
            if (s.Server is not null && Want(nameof(SeasonsAndWildlife))) await SeasonsAndWildlife(s);
            if (s.Server is not null && Want(nameof(GraphicsSeries))) await GraphicsSeries(s);
            if (s.Server is not null && Want(nameof(WeatherSeries))) await WeatherSeries(s);
            if (s.Server is not null && Want(nameof(WorldMap))) await WorldMap(s);
            if (s.Server is not null && Want("WorldRules")) await WorldRulesPage(s);
            if (s.Server is not null && Want(nameof(ShapesLook))) await ShapesLook(s);
            if (s.Server is not null && Want(nameof(RoofsLook))) await RoofsLook(s);
            if (s.Server is not null && Want(nameof(MasonryLook))) await MasonryLook(s);
            if (s.Server is not null && Want(nameof(RocksLook))) await RocksLook(s);
            if (s.Server is not null && Want(nameof(StoneLook))) await StoneLook(s);
            if (s.Server is not null && Want(nameof(LookInfo))) await LookInfo(s);
            if (s.Server is not null && Want(nameof(ToolBounce))) await ToolBounce(s);
            if (s.Server is not null && Want(nameof(StyleWood))) await StyleWood(s);
            if (s.Server is not null && Want(nameof(StyleWall))) await StyleWall(s);
            if (s.Server is not null && Want(nameof(StyleOre))) await StyleOre(s);
            if (s.Server is not null && Want(nameof(StyleMetal))) await StyleMetal(s);
            if (s.Server is not null && Want(nameof(StyleCloth))) await StyleCloth(s);
            if (s.Server is not null && Want(nameof(UiStyle))) await UiStyle(s);
            if (s.Server is not null && Want(nameof(UiAnzeige))) await UiAnzeige(s);
            if (s.Server is not null && Want(nameof(UiBooks))) await UiBooks(s);
            if (s.Server is not null && Want(nameof(UiInventar))) await UiInventar(s);
            if (s.Server is not null && Only is not null && Want(nameof(ComfortLook))) await ComfortLook(s); // nur auf Wunsch (Probe.Comfort.cs)
            if (s.Server is not null && Only is not null && Want(nameof(InfoBoardLook))) await InfoBoardLook(s); // nur auf Wunsch (Probe.InfoBoard.cs)
            if (s.Server is not null && Only is not null && Want(nameof(DekoGlazeLook))) await DekoGlazeLook(s); // nur auf Wunsch (Probe.DekoGlaze.cs)
            if (s.Server is not null && Only is not null && Want(nameof(DekoQuartzLook))) await DekoQuartzLook(s); // nur auf Wunsch
            if (s.Server is not null && Want(nameof(DecorLook))) await DecorLook(s);
            if (s.Server is not null && Want(nameof(RecipeLook))) await RecipeLook(s);
            if (s.Server is not null && Want(nameof(FurnitureLook))) await FurnitureLook(s);
            if (s.Server is not null && Want(nameof(ShelvesLook))) await ShelvesLook(s);
            if (s.Server is not null && Only is not null && Want(nameof(PerfShelves))) await PerfShelves(s); // nur auf Wunsch (Probe.ShelfPerf.cs)
            if (s.Server is not null && Want(nameof(ShelfSpace))) await ShelfSpace(s); // Probe.ShelfSpace.cs
            if (s.Server is not null && Want(nameof(RollingMill))) await RollingMill(s);
            if (s.Server is not null && Want(nameof(MachineToolsLook))) await MachineToolsLook(s);
            if (s.Server is not null && Want(nameof(MachineToolsUse))) await MachineToolsUse(s);
            if (s.Server is not null && Want(nameof(MachineToolsThings))) await MachineToolsThings(s);
            if (s.Server is not null && Want(nameof(HivesLook))) await HivesLook(s);
            if (s.Server is not null && Want(nameof(ApiaryLook))) await ApiaryLook(s);
            if (s.Server is not null && Only is not null && Want(nameof(WaxClothLook))) await WaxClothLook(s); // steckt schon in ApiaryLook
            if (s.Server is not null && Want(nameof(SteamWorks))) await SteamWorks(s);
            if (s.Server is not null && Want(nameof(StainlessLook))) await StainlessLook(s);
            if (s.Server is not null && Want(nameof(IceboxLook))) await IceboxLook(s);
            if (s.Server is not null && Want(nameof(HandFedLook))) await HandFedLook(s);
            if (s.Server is not null && Want(nameof(RailTrack))) await RailTrack(s);
            if (s.Server is not null && Want(nameof(RailWagons))) await RailWagons(s);
            if (s.Server is not null && Want(nameof(DoorsLook))) await DoorsLook(s);
            if (s.Server is not null && Want(nameof(VsBoxesLook))) await VsBoxesLook(s);
            if (s.Server is not null && Want(nameof(StrikeThroughGrass))) await StrikeThroughGrass(s);
            if (s.Server is not null && Want(nameof(CombatLook))) await CombatLook(s);
            if (s.Server is not null && Want(nameof(HouseLook))) await HouseLook(s);
            if (s.Server is not null && Want(nameof(MineralsLook))) await MineralsLook(s);
            if (s.Server is not null && Want(nameof(MineralsLumps))) await MineralsLumps(s);
            if (s.Server is not null && Want(nameof(MineralsMelt))) await MineralsMelt(s);
            if (s.Server is not null && Only is not null && Want(nameof(OreSurface))) await OreSurface(s); // nur auf Wunsch
            if (s.Server is not null && Want(nameof(ChromiteLook))) await ChromiteLook(s);
            if (s.Server is not null && Want(nameof(LeadSulfurLook))) await LeadSulfurLook(s);
            if (s.Server is not null && Want(nameof(BagsLook))) await BagsLook(s);
            if (s.Server is not null && Want(nameof(RefitLook))) await RefitLook(s);
            if (s.Server is not null && Want(nameof(WindowsLook))) await WindowsLook(s);
            if (s.Server is not null && Want(nameof(CharacterWindowLook))) await CharacterWindowLook(s);
            if (s.Server is not null && Want(nameof(BucketTrench))) await BucketTrench(s); // Probe.VintageThree.cs
            if (s.Server is not null && Want(nameof(FieldRaiders))) await FieldRaiders(s);
            if (s.Server is not null && Want(nameof(WetAndDry))) await WetAndDry(s);
            if (s.Server is not null && Want(nameof(PilesLook))) await PilesLook(s);
            if (s.Server is not null && Want(nameof(PileSizes))) await PileSizes(s);
            if (s.Server is not null && Only is not null && Want(nameof(AblageLook))) await AblageLook(s); // nur auf Wunsch
            if (s.Server is not null && Want(nameof(TemplatesLook))) await TemplatesLook(s);
            if (s.Server is not null && Want(nameof(TemplatesCost))) await TemplatesCost(s);
            if (s.Server is not null && Want(nameof(SunkItemsLook))) await SunkItemsLook(s);
            if (s.Server is not null && Want(nameof(StuffsLook))) await StuffsLook(s);
            if (s.Server is not null && Want(nameof(MushroomsLook))) await MushroomsLook(s);
            if (s.Server is not null && Want(nameof(KeyBinding))) await KeyBinding(s);
            if (s.Server is not null && Only is not null && Want(nameof(NewKeys))) await NewKeys(s); // Probe.NewKeys.cs
            if (s.Server is not null && Only is not null && Want(nameof(PlayerComfort))) await PlayerComfort(s); // nur auf Wunsch
            if (s.Server is not null && Only is not null && Want("Pad")) await PadPlay(s); // Probe.Pad.cs
            if (s.Server is not null && Only is not null && Want(nameof(PadWindows))) await PadWindows(s); // Probe.PadWindows.cs
            if (s.Server is not null && Only is not null && Want(nameof(PadNew))) await PadNew(s); // Probe.PadNew.cs
            if (s.Server is not null && Only is not null && Want(nameof(ShroomSecrets))) s = await ShroomSecrets(s); // wechselt zweimal die Welt
            if (s.Server is not null && Only is not null && Want(nameof(PerfBaseline))) s = await PerfBaseline(s); // nur auf Wunsch (Probe.PerfBaseline.cs), wechselt zweimal die Welt
            if (s.Server is not null && Only is not null && Want(nameof(FarSight))) s = await FarSight(s); // nur auf Wunsch (Probe.FarSight.cs)
            if (s.Server is not null && Only is not null && Want(nameof(FieldThings))) await Tried(nameof(FieldThings), () => FieldThings(s)); // nur auf Wunsch
            if (s.Server is not null && Only is not null && Want(nameof(FieldTeams))) await Tried(nameof(FieldTeams), () => FieldTeams(s)); // nur auf Wunsch
            if (s.Server is not null && Only is not null && Want(nameof(FieldWorks))) await Tried(nameof(FieldWorks), () => FieldWorks(s)); // nur auf Wunsch
            if (s.Server is not null && Only is not null && Want(nameof(SpansBridge))) await Tried(nameof(SpansBridge), () => SpansBridge(s)); // nur auf Wunsch (Probe.Spans.cs)
            if (s.Server is not null && Only is not null && Want(nameof(SpansDraw))) await Tried(nameof(SpansDraw), () => SpansDraw(s)); // nur auf Wunsch (Probe.Spans.cs)
            if (s.Server is not null && Only is not null && Want(nameof(SpansCable))) await Tried(nameof(SpansCable), () => SpansCable(s)); // nur auf Wunsch (Probe.Spans.cs)
            if (s.Server is not null && Only is not null && Want(nameof(SpansHook))) await Tried(nameof(SpansHook), () => SpansHook(s)); // nur auf Wunsch (Probe.Spans.cs)
            if (s.Server is not null && Only is not null && Want(nameof(KilnWheel))) await Tried(nameof(KilnWheel), () => KilnWheel(s)); // nur auf Wunsch (content/Probe.Kiln.cs)
            if (s.Server is not null && Only is not null && Want(nameof(KilnRounds))) await Tried(nameof(KilnRounds), () => KilnRounds(s)); // nur auf Wunsch (content/Probe.Kiln.cs)
            if (s.Server is not null && Only is not null && Want(nameof(KilnGlass))) await Tried(nameof(KilnGlass), () => KilnGlass(s)); // nur auf Wunsch (content/Probe.Kiln.cs)
            if (s.Server is not null && Only is not null && Want(nameof(KilnThings))) await Tried(nameof(KilnThings), () => KilnThings(s)); // nur auf Wunsch (content/Probe.Kiln.cs)
            if (s.Server is not null && Only is not null && Want(nameof(KilnBook))) await Tried(nameof(KilnBook), () => KilnBook(s)); // nur auf Wunsch (content/Probe.Kiln.cs)
            if (s.Server is not null && Only is not null && Want(nameof(HearthStove))) await Tried(nameof(HearthStove), () => HearthStove(s)); // nur auf Wunsch (content/Probe.Hearth.cs)
            if (s.Server is not null && Only is not null && Want(nameof(HearthParquet))) await Tried(nameof(HearthParquet), () => HearthParquet(s)); // nur auf Wunsch (content/Probe.Hearth.cs)
            if (s.Server is not null && Only is not null && Want(nameof(HearthMosaic))) await Tried(nameof(HearthMosaic), () => HearthMosaic(s)); // nur auf Wunsch (content/Probe.Hearth.cs)
            if (s.Server is not null && Only is not null && Want(nameof(HearthThings))) await Tried(nameof(HearthThings), () => HearthThings(s)); // nur auf Wunsch (content/Probe.Hearth.cs)
            if (s.Server is not null && Only is not null && Want(nameof(PipeTubes))) await Tried(nameof(PipeTubes), () => PipeTubes(s)); // nur auf Wunsch (content/Probe.Pipeline.cs)
            if (s.Server is not null && Only is not null && Want(nameof(PipeStore))) await Tried(nameof(PipeStore), () => PipeStore(s)); // nur auf Wunsch (content/Probe.Pipeline.cs)
            if (s.Server is not null && Only is not null && Want(nameof(PipeThings))) await Tried(nameof(PipeThings), () => PipeThings(s)); // nur auf Wunsch (content/Probe.Pipeline.cs)
            if (s.Server is not null && Only is not null && Want(nameof(PipeBook))) await Tried(nameof(PipeBook), () => PipeBook(s)); // nur auf Wunsch (content/Probe.Pipeline.cs)
            if (s.Server is not null && Only is not null && Want(nameof(SpansThings))) await Tried(nameof(SpansThings), () => SpansThings(s)); // nur auf Wunsch (Probe.Spans.cs)
            if (s.Server is not null && Only is not null && Want(nameof(TravelBalloon))) await Tried(nameof(TravelBalloon), () => TravelBalloon(s)); // nur auf Wunsch (Probe.Travel.cs)
            if (s.Server is not null && Only is not null && Want(nameof(TravelSkis))) await Tried(nameof(TravelSkis), () => TravelSkis(s)); // nur auf Wunsch (Probe.Travel.cs)
            if (s.Server is not null && Only is not null && Want(nameof(TravelThings))) await Tried(nameof(TravelThings), () => TravelThings(s)); // nur auf Wunsch (Probe.Travel.cs)
            if (s.Server is not null && Only is not null && Want(nameof(TravelFar))) await Tried(nameof(TravelFar), () => TravelFar(s)); // nur auf Wunsch (Probe.Travel.cs)
            if (s.Server is not null && Only is not null && Want(nameof(NatureScenes))) await Tried(nameof(NatureScenes), () => NatureScenes(s)); // nur auf Wunsch (Probe.NatureScenes.cs)
            if (s.Server is not null && Only is not null && Want(nameof(SlopeScenes))) s = await SlopeScenes(s); // nur auf Wunsch (Probe.Slopes.cs), wechselt die Welt
            if (s.Server is not null && Only is not null && Want(nameof(PerfNature))) await Tried(nameof(PerfNature), () => PerfNature(s)); // nur auf Wunsch (Probe.NatureScenes.cs)
            if (s.Server is not null && Only is not null && Want(nameof(GamesBoards))) await Tried(nameof(GamesBoards), () => GamesBoards(s)); // nur auf Wunsch (content/Probe.Games.cs)
            if (s.Server is not null && Only is not null && Want(nameof(GamesLane))) await Tried(nameof(GamesLane), () => GamesLane(s)); // nur auf Wunsch (content/Probe.Games.cs)
            if (s.Server is not null && Only is not null && Want(nameof(GamesTargets))) await Tried(nameof(GamesTargets), () => GamesTargets(s)); // nur auf Wunsch (content/Probe.Games.cs)
            if (s.Server is not null && Only is not null && Want(nameof(GamesThings))) await Tried(nameof(GamesThings), () => GamesThings(s)); // nur auf Wunsch (content/Probe.Games.cs)
            if (s.Server is not null && Only is not null && Want(nameof(GamesBook))) await Tried(nameof(GamesBook), () => GamesBook(s)); // nur auf Wunsch (content/Probe.Games.cs)

            if (s.Server is not null && Only is not null && Want("Safety")) await SafetyPause(s); // öffnet die Welt, deshalb zuletzt

            foreach (var (step, run) in ContentSteps()) // Inhaltspakete (game/content/)
                if (s.Server is not null && Want(step)) await run(s);

            Note("Klänge: " + string.Join(", ", s.Audio.Played.OrderBy(k => k.Key).Select(k => $"{k.Key} {k.Value}")));
            s.SetPaused(true);
            await Seconds(0.5);
            Shot("6_pause");
            s.SetPaused(false);
        }
        catch (Exception e)
        {
            Fail(e.Message);
        }
        finally
        {
            if (Only is not null && Want("English")) NoteOpenTexts();
            if (MeasuresTexts) NoteMisfits();
            var lone = LoneNodes(); // Probe.WorldMemory.cs; hier nur zur Kenntnis, in der laufenden Welt kann ein Teil gerade auf seinen Platz warten
            if (lone.Count > 0) Note($"Knoten ohne Eltern am Ende: {CountByType(lone)}");
            foreach (string step in Only ?? []) // ein vertippter Name liefe sonst als „OK“ durch
                if (!_asked.Contains(step)) Fail($"Den Schritt {step} hat dieser Lauf nicht ausgeführt");
            string drawn = $"Zeichenstücke: höchstens {_mostDrawn} bei {DrawnLimit} Plätzen";
            if (_mostDrawn > DrawnLimit * 0.7) Fail(drawn);
            else if (_mostDrawn > 0) Note(drawn);
            Note(_failed ? "ERGEBNIS: FEHLER" : "ERGEBNIS: OK");
            File.WriteAllLines(Path.Combine(_dir, "probe.txt"), _report);
            _main.Session?.Shutdown();
            GetTree().Quit(_failed ? 1 : 0);
        }
    }

    /// <summary>Schnellleiste in den Rucksack räumen (Umschalt+Klick), damit neue Dinge vorne landen.</summary>
    private async Task ClearHotbar(GameSession s)
    {
        for (int i = 0; i < Inventory.HotbarSize; i++)
            if (!s.Client.Inventory[i].IsEmpty) s.Client.ClickSlot(SlotArea.Inventory, i, 2);
        await Until(() => Enumerable.Range(0, Inventory.HotbarSize).All(i => s.Client.Inventory[i].IsEmpty), 3, "Schnellleiste leer");
    }

    private static bool HasBlockItem(GameSession s) =>
        Enumerable.Range(0, Inventory.HotbarSize).Any(i => !s.Client.Inventory[i].IsEmpty && s.Client.Inventory[i].Id < ItemIds.FirstItem);

    /// <summary>Steinzeit: Zutaten holen, im Inventarfenster Flachszwirn herstellen und das Beil aus Beilkopf über dem Stock zusammenstecken.</summary>
    private async Task Crafting(GameSession s)
    {
        s.Client.SendChat("/gib beilkopf 1");
        s.Client.SendChat("/gib stock 3");
        s.Client.SendChat("/gib flax_fibers 6");
        await Until(() => s.Client.Inventory.CountOf(ItemIds.FlaxFibers) == 6 && s.Client.Inventory.CountOf(ItemIds.Stick) == 3, 3, "Zutaten bekommen");
        s.SetInventoryOpen(true);
        s.Client.FillRecipe(2);
        await Until(() => s.Client.GridRecipe?.Output.Id == ItemIds.Cordage, 3, "Schnur-Rezept eingelegt");
        await Seconds(0.4);
        Shot("15_inventar_schnur");
        s.Client.ClickSlot(Selfcraft.Core.Net.SlotArea.Output, 0, 2);
        await Until(() => s.Client.Inventory.CountOf(ItemIds.Cordage) >= 1, 3, "Schnur hergestellt");
        s.Client.FillRecipe(4);
        await Until(() => s.Client.GridRecipe?.Output.Id == ItemIds.FlintAxe, 3, "Beil-Rezept eingelegt");
        s.Client.ClickSlot(Selfcraft.Core.Net.SlotArea.Output, 0, 0);
        await Until(() => s.Client.Cursor.Id == ItemIds.FlintAxe, 3, "Beil am Mauszeiger");
        await Seconds(0.4);
        Shot("16_inventar_beil");
        s.Client.ClickSlot(Selfcraft.Core.Net.SlotArea.Inventory, 0, 0);
        await Until(() => s.Client.Inventory[0].Id == ItemIds.FlintAxe, 3, "Beil in Feld 1");
        s.SetInventoryOpen(false);
        s.Client.SelectSlot(0);
        await Seconds(0.3);
        Note($"Hergestellt: {s.Client.Inventory.CountOf(ItemIds.FlintAxe)} Beil, {s.Client.Inventory.CountOf(ItemIds.Cordage)} Schnur übrig");
        s.Player.Body.Pitch = -0.3;
        await Seconds(0.4);
        Shot("17_beil");
    }

    /// <summary>Feuerstelle, Brenngrube, Vorratsgefäß und Lehmbau vor den Spieler stellen, Feuer anzünden, bei Tag und Nacht fotografieren.</summary>
    /// <summary>
    /// Anzünden wie in Vintage Story: Fackel in die Hand und die rechte Maustaste halten (der Probelauf schickt Beginn und Ende selbst).
    /// Die Fackel gelingt immer, der Feuerbohrer nur in einem Viertel der Versuche.
    /// </summary>
    private async Task HoldIgnite(GameSession s, BlockPos pos)
    {
        int Slot() => Array.FindIndex(s.Client.Inventory.Snapshot(), x => x.Id == BlockIds.Torch);
        if (Slot() < 0)
        {
            s.Client.SendChat("/gib torch 1");
            await Until(() => Slot() >= 0, 3, "Fackel zum Anzünden");
        }
        if (Slot() >= Inventory.HotbarSize)
        {
            // mit dem letzten Feld der Schnellleiste tauschen (über den Mauszeiger)
            int from = Slot(), last = Inventory.HotbarSize - 1;
            s.Client.ClickSlot(SlotArea.Inventory, from, 0);
            s.Client.ClickSlot(SlotArea.Inventory, last, 0);
            s.Client.ClickSlot(SlotArea.Inventory, from, 0);
            await Until(() => Slot() is >= 0 and < Inventory.HotbarSize, 3, "Fackel in der Schnellleiste");
        }
        s.Client.SelectSlot(Slot());
        await Seconds(0.1);
        s.Client.Ignite(pos, false);
        await Seconds(Selfcraft.Core.Server.GameServer.IgniteSeconds(s.Client.World.GetBlock(pos)) + 0.2);
        s.Client.Ignite(pos, true);
    }

    /// <summary>
    /// Vintage-Treue 1: Feuerstelle aus Trockengras und Feuerholz, Fleisch von außen hineinlegen, mit der Fackel anzünden;
    /// Brenngrube in einem Loch aus abgestellten Schüsseln, Gras, Stöcken und Feuerholz; Kochtopf mit Fleischeintopf, Schüssel, Meilerstapel.
    /// </summary>
    private async Task FireAndClay(GameSession s)
    {
        var server = s.Server!;
        await ClearHotbar(s);
        foreach (var cmd in new[] { "dry_grass 16", "firewood 16", "stick 8", "meat 2", "raw_bowl 2", "cooking_pot", "bowl 1", "torch 1" })
            s.Client.SendChat("/gib " + cmd);
        await Until(() => s.Client.Inventory.CountOf(BlockIds.Torch) >= 1 && s.Client.Inventory.CountOf(ItemIds.DryGrass) >= 16, 3, "Steinzeit-Dinge bekommen");
        int Slot(ushort id) => Array.FindIndex(s.Client.Inventory.Snapshot(), x => x.Id == id);
        async Task Hold(ushort id)
        {
            if (Slot(id) >= Inventory.HotbarSize)
            {
                s.Client.ClickSlot(SlotArea.Inventory, Slot(id), 2); // aus dem Rucksack in die Schnellleiste
                await Until(() => Slot(id) is >= 0 and < Inventory.HotbarSize, 3, ItemRegistry.Get(id).Name + " in die Schnellleiste");
            }
            s.Client.SelectSlot(Slot(id));
            await Seconds(0.1);
        }

        // Ebener Granitboden vor dem Spieler; links ein Loch für die Brenngrube
        s.Player.Body.Yaw = 0; // Blick nach -Z
        s.Player.Body.Pitch = -0.5;
        var feet = s.Player.WorldPosition.ToBlockPos();
        var build = new System.Collections.Generic.List<(BlockPos, ushort)>();
        for (int dz = -5; dz <= -1; dz++)
        for (int dx = -3; dx <= 3; dx++)
        {
            build.Add((feet.Offset(dx, -1, dz), BlockIds.Granite));
            for (int dy = 0; dy <= 2; dy++) build.Add((feet.Offset(dx, dy, dz), BlockIds.Air));
        }
        var fire = feet.Offset(0, 0, -3);
        // Brenngrube wie in Vintage Story: ein Loch im Boden, ringsum und darunter fester Stein
        var kiln = feet.Offset(-1, -1, -2); // nah genug, um hineinzusehen
        build.Add((kiln, BlockIds.Air));
        build.Add((kiln.Offset(0, -1, 0), BlockIds.Granite));
        server.SetBlocks(build.ToArray());
        await Until(() => s.Client.World.GetBlock(fire.Offset(0, -1, 0)) == BlockIds.Granite && s.Client.World.GetBlock(kiln) == BlockIds.Air,
            3, "Boden und Grube");

        // Feuerstelle: Umschalt + Rechtsklick mit Trockengras, dann Feuerholz
        await Hold(ItemIds.DryGrass);
        s.Client.UseBlock(fire.Offset(0, -1, 0), sneak: true);
        await Until(() => s.Client.World.GetBlock(fire) == BlockIds.FirepitBuild, 3, "Feuerstelle begonnen");
        await Hold(ItemIds.Firewood);
        s.Client.UseBlock(fire);
        s.Client.UseBlock(fire);
        await Seconds(0.8);
        Shot("62_feuerstelle_bau");
        s.Client.UseBlock(fire);
        s.Client.UseBlock(fire);
        await Until(() => s.Client.World.GetBlock(fire) == BlockIds.Campfire, 3, "Feuerstelle fertig");
        await Hold(ItemIds.RawMeat);
        s.Client.UseBlock(fire, sneak: true);
        s.Client.UseBlock(fire, sneak: true);
        await Until(() => s.Client.Inventory.CountOf(ItemIds.RawMeat) == 0, 3, "Fleisch von außen hineingelegt");
        await HoldIgnite(s, fire);
        await Until(() => s.Client.World.GetBlock(fire) == BlockIds.CampfireLit, 3, "Feuer angezündet");
        server.SetFireTemperatureForTest(fire, 650); // statt eine Minute aufzuheizen
        s.Client.UseBlock(fire);
        await Until(() => s.InventoryScreen.IsOpen && s.Client.Container?.Kind == ContainerKind.Campfire, 3, "Feuerstelle offen");
        await Until(() => s.Client.Container is { } c && c.Slots[ContainerRules.OutputSlot] is { Id: ItemIds.CookedMeat, Count: 2 }, 40, "beide Fleischstücke zusammen gegart");
        Note($"Feuerstelle: {s.Client.Container!.Info}");
        Shot("18_feuerstelle");
        s.Client.ClickSlot(SlotArea.Container, ContainerRules.OutputSlot, 2);

        // Kochtopf: in das Feld „Garen“, je zwei Fleisch und Geflügel darunter: zwei Portionen Fleischeintopf
        s.Client.SendChat("/gib meat 2");
        s.Client.SendChat("/gib poultry 2");
        await Until(() => s.Client.Inventory.CountOf(ItemIds.RawPoultry) == 2 && s.Client.Inventory.CountOf(ItemIds.RawMeat) == 2, 3, "Zutaten");
        foreach (var id in new[] { ItemIds.CookingPot, ItemIds.RawMeat, ItemIds.RawPoultry })
        {
            int had = s.Client.Inventory.CountOf(id);
            s.Client.ClickSlot(SlotArea.Inventory, Slot(id), 2);
            await Until(() => s.Client.Inventory.CountOf(id) < had, 3, ItemRegistry.Get(id).Name + " in die Feuerstelle");
        }
        await Until(() => s.Client.Container!.Info.Contains("Fleischeintopf"), 3, "Mahlzeit erkannt");
        await Seconds(0.5);
        Note($"Kochtopf: {s.Client.Container!.Info}");
        Shot("63_kochtopf");
        server.SetProgressForTest(fire, 0.97); // statt 40 Sekunden zu kochen
        await Until(() => s.Client.Container?.Slots[ContainerRules.OutputSlot] is { } pot && Cooking.IsPotMeal(pot.Id) && Cooking.Servings(pot) == 2, 5,
            "zwei Portionen Fleischeintopf");
        s.SetInventoryOpen(false);
        await Hold(ItemIds.Bowl);
        s.Client.UseBlock(fire);
        await Until(() => s.Client.Inventory.CountOf(Cooking.BowlMeal(MealKind.MeatStew)) == 1, 3, "eine Portion in die Schüssel");
        await Hold(Cooking.BowlMeal(MealKind.MeatStew));
        await Seconds(0.4);
        Shot("64_schuessel_eintopf");
        s.Client.SendChat("/satt 400");
        await Seconds(0.3);
        s.Client.Eat();
        await Until(() => s.Client.Inventory.CountOf(ItemIds.Bowl) == 1, 3, "gegessen, die Schüssel bleibt");

        // Brenngrube im Loch: zwei rohe Schüsseln abstellen, 10 Trockengras, 8 Stöcke, 4 Feuerholz, anzünden
        await Hold(ItemIds.RawBowl);
        s.Client.UseBlock(kiln.Offset(0, -1, 0), sneak: true);
        await Until(() => s.Client.World.GetBlock(kiln) == BlockIds.GroundStorage, 3, "Schüssel abgestellt");
        s.Client.UseBlock(kiln, sneak: true);
        await Hold(ItemIds.DryGrass);
        for (int i = 0; i < 5; i++) s.Client.UseBlock(kiln, sneak: true);
        await Until(() => s.Client.World.GetBlock(kiln) == BlockIds.KilnGrass, 3, "Trockengras in der Grube");
        await Hold(ItemIds.Stick);
        s.Client.UseBlock(kiln, sneak: true);
        s.Client.UseBlock(kiln, sneak: true);
        await Until(() => s.Client.World.GetBlock(kiln) == BlockIds.KilnSticks, 3, "Stöcke darauf");
        await Hold(ItemIds.Firewood);
        for (int i = 0; i < 4; i++) s.Client.UseBlock(kiln, sneak: true);
        await Until(() => s.Client.World.GetBlock(kiln) == BlockIds.PitKiln, 3, "Feuerholz darauf: bereit");

        // Feuerholzstapel für einen Meiler daneben, Gefäß und Lehmbau
        var pile = feet.Offset(2, 0, -3);
        s.Client.UseBlock(pile.Offset(0, -1, 0), sneak: true);
        await Until(() => Piles.Is(s.Client.World.GetBlock(pile)), 3, "Feuerholzstapel");
        for (int i = 0; i < 5; i++) s.Client.UseBlock(pile, sneak: true);
        foreach (var (id, dx, dz) in new[] { (BlockIds.Vessel, 2, -4), (BlockIds.MudBrick, -1, -4), (BlockIds.WattleDaub, 1, -4) })
        {
            var p = feet.Offset(dx, 0, dz);
            s.Client.SendChat("/gib " + BlockRegistry.Get(id).Key);
            await Until(() => Slot(id) >= 0, 3, BlockRegistry.Get(id).Name + " bekommen");
            await Hold(id);
            s.Client.RequestPlace(p);
            await Until(() => s.Client.World.GetBlock(p) == id, 3, BlockRegistry.Get(id).Name + " setzen");
        }
        await AimAt(s, kiln, 8, 4, 8);
        await Seconds(0.5);
        Shot("65_brenngrube_bereit");

        await HoldIgnite(s, kiln);
        await Until(() => s.Client.World.GetBlock(kiln) == BlockIds.PitKilnLit, 3, "Brenngrube brennt");
        s.Player.Body.Yaw = 0.25;
        s.Player.Body.Pitch = -0.6;
        await Seconds(0.5);
        Shot("19_feuer_tag");

        s.Client.SendChat("/zeit 22");
        await Until(() => Math.Abs(s.Client.Calendar.HourOfDay - 22) < 0.2, 3, "Zeit auf 22 Uhr");
        await Seconds(1.5);
        Shot("20_feuer_nacht");
        Note($"Feuerstelle: {s.Client.World.GetBlock(fire)}, Blöcke mit Inhalt am Server: {server.ContainerCount}");
        s.Client.SendChat("/zeit 12");
        await Seconds(0.3);

        // Ausgebrannt: nur die gebrannten Schüsseln bleiben stehen
        server.SetProgressForTest(kiln, 0.999);
        await Until(() => s.Client.World.GetBlock(kiln) == BlockIds.GroundStorage, 5, "Brenngrube ausgebrannt");
        var fired = server.ContainerSlotsForTest(kiln);
        Note("Nach dem Brennen: " + string.Join(", ", fired.Where(x => !x.IsEmpty).Select(x => $"{x.Count} × {ItemRegistry.Get(x.Id).Name}")));
        if (fired.Sum(x => x.Id == ItemIds.Bowl ? x.Count : 0) != 2) Fail("Brenngrube hat die Schüsseln nicht gebrannt");
        await AimAt(s, kiln, 8, 2, 8);
        await Seconds(0.4);
        Shot("66_gebrannt");
        s.Player.Body.Yaw = 0;
        s.Player.Body.Pitch = -0.5;
    }

    /// <summary>Hinter dem Spieler einen kleinen Acker anlegen (hacken, säen, reife Pflanzen zum Vergleich), Hühner füttern.</summary>
    /// <summary>
    /// Mäht den Platz um den Startpunkt frei: die Schritte bauen ein paar Felder vor dem Spieler auf und zielen mit dem Fadenkreuz darauf,
    /// hohes Gras oder ein loser Stein dazwischen würde das Ziel verdecken.
    /// </summary>
    private async Task MowYard(GameSession s, int reach = 8)
    {
        var feet = s.Player.WorldPosition.ToBlockPos();
        var clear = new List<(BlockPos, ushort)>();
        for (int dy = -3; dy <= 4; dy++)
        for (int dz = -reach; dz <= reach; dz++)
        for (int dx = -reach; dx <= reach; dx++)
        {
            var pos = feet.Offset(dx, dy, dz);
            var def = BlockRegistry.Get(s.Client.World.GetBlock(pos));
            if (def.Render is RenderKind.Plant or RenderKind.Pebble || BlockIds.IsWild(def.Id) && !def.Solid && !BlockRegistry.IsLiquid(def.Id)) clear.Add((pos, BlockIds.Air));
        }
        if (clear.Count > 0) s.Server!.SetBlocks([.. clear]);
        await Seconds(0.5);
        Note($"Platz freigemäht: {clear.Count} Pflanzen und lose Steine");
    }

    private async Task FieldAndChickens(GameSession s)
    {
        await ClearHotbar(s);
        foreach (var cmd in new[] { "flint_hoe", "wheat_seeds 6", "carrot_seeds 3", "wheat_plant_3 2", "carrot_plant_3 2" })
            s.Client.SendChat("/gib " + cmd);
        await Until(() => s.Client.Inventory.CountOf((ushort)(BlockIds.Carrot0 + 3)) == 2, 3, "Acker-Dinge bekommen");
        int Slot(ushort id) => Array.FindIndex(s.Client.Inventory.Snapshot(), x => x.Id == id);
        if (Slot(ItemIds.FlintHoe) >= Inventory.HotbarSize || Slot(ItemIds.WheatSeeds) >= Inventory.HotbarSize)
            Note("Hacke oder Samen nicht in der Schnellleiste");

        s.Player.Body.Yaw = Math.PI; // Blick nach +Z
        s.Player.Body.Pitch = -0.6;
        var feet = s.Player.WorldPosition.ToBlockPos();
        var tilled = new List<BlockPos>();
        for (int dz = 2; dz <= 4; dz++)
        for (int dx = -2; dx <= 1; dx++)
        {
            for (int dy = 1; dy >= -3; dy--)
            {
                var p = feet.Offset(dx, dy, dz);
                ushort id = s.Client.World.GetBlock(p);
                ushort above = s.Client.World.GetBlock(p.Offset(0, 1, 0));
                if ((Soil.IsGrass(id) || Soil.IsDirt(id)) && Soil.Tier(id) > 0 && (above == BlockIds.Air || above == BlockIds.TallGrass))
                {
                    s.Client.SelectSlot(Slot(ItemIds.FlintHoe));
                    await Seconds(0.05);
                    s.Client.UseBlock(p);
                    await Until(() => Soil.IsFarmland(s.Client.World.GetBlock(p)), 3, "Acker hacken");
                    tilled.Add(p);
                    break;
                }
                if (id != BlockIds.Air && id != BlockIds.TallGrass) break;
            }
        }
        Note($"Acker: {tilled.Count} Felder gehackt");
        ushort[] plants = [ItemIds.WheatSeeds, ItemIds.WheatSeeds, ItemIds.CarrotSeeds, ItemIds.CarrotSeeds,
            (ushort)(BlockIds.Wheat0 + 3), (ushort)(BlockIds.Wheat0 + 3), (ushort)(BlockIds.Carrot0 + 3), (ushort)(BlockIds.Carrot0 + 3)];
        for (int i = 0; i < tilled.Count && i < plants.Length; i++)
        {
            if (Slot(plants[i]) < 0) continue;
            s.Client.SelectSlot(Slot(plants[i]));
            await Seconds(0.05);
            var top = tilled[i].Offset(0, 1, 0);
            if (plants[i] < ItemIds.FirstItem) s.Client.RequestPlace(top);
            else s.Client.UseBlock(tilled[i]);
            await Until(() => Farming.CropOf(s.Client.World.GetBlock(top)) is not null, 3, "säen oder pflanzen");
        }

        // Wasser neben dem ersten Feld: Feuchte wie in Vintage Story (bis 3 Blöcke auf gleicher Höhe)
        var server = s.Server!;
        if (tilled.Count > 0)
        {
            var water = tilled[0].Offset(-1, 0, 0);
            server.SetBlocks((water.Offset(0, -1, 0), BlockIds.Stone), (water, BlockIds.Water));
            await Seconds(1.5);
            Note($"Acker neben Wasser: {(server.SoilDetailsAt(tilled[0]) is { } d ? $"Feuchte {d.Moisture * 100:0} %" : "kein Eintrag")}");
            if (tilled.Count > 3 && server.SoilDetailsAt(tilled[^1]) is { } far)
                Note($"Acker weiter weg: Feuchte {far.Moisture * 100:0} %");
            if (tilled.Count > 1)
            {
                server.SetBlockForTest(tilled[1].Offset(0, 1, 0), BlockIds.DeadCrop);
                await Until(() => s.Client.World.GetBlock(tilled[1].Offset(0, 1, 0)) == BlockIds.DeadCrop, 3, "abgestorbene Pflanze");
            }
        }

        // Hühnerhof davor: Futtertrog mit Körnern, Legenest, Henne, Hahn und Küken. Aus der Hand fressen sie nicht.
        int Surface(int dx, int dz)
        {
            for (int dy = 3; dy >= -4; dy--)
                if (BlockRegistry.Get(s.Client.World.GetBlock(feet.Offset(dx, dy - 1, dz))).Solid && s.Client.World.GetBlock(feet.Offset(dx, dy, dz)) is BlockIds.Air or BlockIds.TallGrass)
                    return dy;
            return 0;
        }
        var trough = feet.Offset(-2, Surface(-2, 6), 6);
        var nest = feet.Offset(1, Surface(1, 6), 6);
        server.SetBlocks((trough, BlockIds.Trough), (nest, BlockIds.Henbox));
        await Until(() => s.Client.World.GetBlock(nest) == BlockIds.Henbox && s.Client.World.GetBlock(trough) == BlockIds.Trough, 3, "Trog und Nest stehen");
        server.PutInContainerForTest(trough, 0, new ItemStack(ItemIds.Wheat, 8));
        var yard = s.Player.WorldPosition + new Vec3d(0, 0.5, 5);
        int hen = server.SpawnChickenForTest(yard, Selfcraft.Core.Entities.Chickens.Hen);
        int rooster = server.SpawnChickenForTest(yard + new Vec3d(1, 0, 0), Selfcraft.Core.Entities.Chickens.Rooster);
        server.SpawnChickenForTest(yard + new Vec3d(-1, 0, 0.5), Selfcraft.Core.Entities.Chickens.Chick, generation: 1);
        server.SpawnChickenForTest(yard + new Vec3d(-0.5, 0, -0.5), Selfcraft.Core.Entities.Chickens.HenPoult, generation: 1);
        server.SetChickenForTest(hen, portions: 0);
        await Until(() => server.ContainerSlotsForTest(trough)[0].Count < 8, 30, "Henne frisst aus dem Trog");
        Note($"Henne: {server.ChickenInfo(hen)}; Trog noch {server.ContainerSlotsForTest(trough)[0].Count} Körner");
        server.SetChickenForTest(hen, portions: 4, layInHours: 0);
        await Until(() => server.ContainerSlotsForTest(nest).Any(x => !x.IsEmpty), 40, "Ei im Legenest");
        var eggs = server.ContainerSlotsForTest(nest).Where(x => !x.IsEmpty).ToList();
        Note($"Legenest: {string.Join(", ", eggs.Select(x => ItemRegistry.Get(x.Id).Name))} (Hahn {rooster} in der Nähe)");
        if (eggs.All(x => x.Id != ItemIds.FertileEgg)) Fail("mit Hahn in der Nähe sollte das Ei befruchtet sein");
        s.Player.Body.Pitch = -0.35;
        await Seconds(1.0);
        Shot("21_acker_huehner");
        if (tilled.Count > 0)
        {
            await AimAt(s, tilled[0], 8, 16, 8);
            await Seconds(0.5);
            Note("Blickziel: " + s.Hud.LookAtText);
            if (!s.Hud.LookAtText.Contains("Feuchte")) Fail("Blickziel zeigt die Feuchte des Ackers nicht");
            Shot("68_acker_feuchte");
        }
        Note($"Gehaltene Tiere: {server.TameAnimalCount}");

        // Keller tief unter dem Spieler: Steinhülle 5 × 4 × 5, innen ein Vorratsgefäß; daneben eines unter freiem Himmel
        var cellar = feet.Offset(0, -12, 0);
        var walls = new List<(BlockPos, ushort)>();
        for (int x = -2; x <= 2; x++)
        for (int y = -1; y <= 2; y++)
        for (int z = -2; z <= 2; z++)
            walls.Add((cellar.Offset(x, y, z), Math.Abs(x) == 2 || Math.Abs(z) == 2 || y == -1 || y == 2 ? BlockIds.Stone : BlockIds.Air));
        walls.Add((cellar, BlockIds.Vessel));
        server.SetBlocks(walls.ToArray());
        await Seconds(0.5);
        if (server.StoreClimateAt(cellar) is { } inside)
            Note($"Keller: Raum {inside.Room.IsRoom}, Keller {inside.Room.IsCellar}, {inside.Room.Cells} Zellen, {inside.Temperature:0.0} °C, verdirbt × {inside.Rate:0.00}");
        if (server.StoreClimateAt(nest) is { } open)
            Note($"Draußen am Nest: {open.Temperature:0.0} °C, verdirbt × {open.Rate:0.00}");
        server.SetBlocks(walls.Select(w => (w.Item1, BlockIds.Stone)).ToArray());
    }

    /// <summary>
    /// Rückmeldungen aus dem ersten Probespielen: Markierung in der Schnellleiste, Anzeige des angeschauten Blocks,
    /// Gegenstandsliste mit Rezept und Suche, fließendes Wasser, Erde verschiedener Fruchtbarkeit.
    /// </summary>
    private async Task Feedback(GameSession s)
    {
        // Schnellleiste: Feld 4 wählen, die Markierung muss mitgehen.
        s.Client.SelectSlot(3);
        await Seconds(0.3);
        if (!s.Hud.HotbarMarked(3) || s.Hud.HotbarMarked(0)) Fail("Schnellleiste zeigt die Auswahl nicht");
        Shot("22_schnellleiste");

        // Gegenstandsliste: Beil anklicken (Schnur fehlt), dann nach Erde suchen
        s.SetInventoryOpen(true);
        await Seconds(0.2);
        s.InventoryScreen.ShowRecipeOf(ItemIds.FlintAxe);
        await Seconds(0.4);
        Note($"Liste: {s.InventoryScreen.ListedCount} Einträge, Beil: {s.InventoryScreen.MissingMarks} Zutaten rot, Knopf {(s.InventoryScreen.FillButtonEnabled ? "an" : "aus")}");
        Shot("23_liste_rezept");
        s.InventoryScreen.SetSearch("erde");
        s.InventoryScreen.ShowRecipeOf(Soil.Dirt(4));
        await Seconds(0.4);
        if (s.InventoryScreen.ListedCount != Soil.Tiers + 1) Fail($"Suche nach Erde zeigt {s.InventoryScreen.ListedCount} statt {Soil.Tiers + 1}"); // dazu die Pflanzerde
        Shot("24_suche_erde");
        s.InventoryScreen.SetSearch("");
        s.SetInventoryOpen(false);

        // Graben in Augenhöhe vor dem Spieler, Wasser hinein; daneben Erde aller Stufen
        s.Player.Body.Yaw = 0; // Blick nach -Z
        s.Player.Body.Pitch = -0.55;
        var feet = s.Player.WorldPosition.ToBlockPos();
        var o = feet.Offset(-4, -1, -4);
        var build = new List<(BlockPos, ushort)>();
        for (int x = -1; x <= 9; x++)
        for (int z = -1; z <= 1; z++)
        {
            build.Add((o.Offset(x, -1, z), BlockIds.Stone));
            build.Add((o.Offset(x, 0, z), z != 0 || x is -1 or 9 ? BlockIds.Stone : BlockIds.Air));
            build.Add((o.Offset(x, 1, z), BlockIds.Air));
        }
        for (int t = 0; t < Soil.Tiers; t++) build.Add((o.Offset(t * 2, 1, -3), Soil.Dirt(t)));
        s.Server!.SetBlocks(build.ToArray());
        await Until(() => s.Client.World.GetBlock(o.Offset(9, 0, 0)) == BlockIds.Stone, 3, "Graben gebaut");
        s.Server.SetBlocks((o, BlockIds.Water));
        await Until(() => BlockRegistry.FlowLevel(s.Client.World.GetBlock(o.Offset(7, 0, 0))) == 7, 6, "Wasser bis ans Ende geflossen");
        await Seconds(0.8);
        Shot("25_wasser_fliesst");

        // Einen Erdblock der besten Sorte (80 % wie in Vintage Story) direkt vor die Augen setzen und anschauen
        s.Server.SetBlocks((feet.Offset(0, 1, -2), Soil.Dirt(4)));
        await Until(() => s.Client.World.GetBlock(feet.Offset(0, 1, -2)) == Soil.Dirt(4), 3, "Erde gesetzt");
        s.Player.Body.Pitch = 0;
        await Seconds(0.4);
        Note("Blickziel: " + s.Hud.LookAtText);
        if (!s.Hud.LookAtText.Contains("80 %")) Fail("Blickziel zeigt die Fruchtbarkeit nicht");
        Shot("26_blickziel_erde");

        // Stein anschauen: braucht eine Spitzhacke
        s.Server.SetBlocks((feet.Offset(0, 1, -2), BlockIds.Stone));
        await Until(() => s.Client.World.GetBlock(feet.Offset(0, 1, -2)) == BlockIds.Stone, 3, "Stein gesetzt");
        await Seconds(0.3);
        Note("Blickziel: " + s.Hud.LookAtText);
        if (!s.Hud.LookAtText.Contains("spitzhacke", StringComparison.OrdinalIgnoreCase)) Fail("Blickziel zeigt das nötige Werkzeug nicht");
        Shot("27_blickziel_stein");

        // Aufräumen: Wasserquelle weg, Bauten weg
        s.Server.SetBlocks((o, BlockIds.Air), (feet.Offset(0, 1, -2), BlockIds.Air));
        await Seconds(2.5);
        s.Server.SetBlocks(build.Where(b => b.Item1 != feet.Offset(0, 1, -2)).Select(b => (b.Item1, BlockIds.Air)).ToArray());
        await Seconds(0.3);
    }

    /// <summary>
    /// Nährstoffe im Acker (Balken in der Blickziel-Anzeige), Kadaver und Knochen erlegter Tiere.
    /// </summary>
    private async Task NutrientsAndRemains(GameSession s)
    {
        // Ein Stück Acker mit Wasser daneben und Weizen darauf, zwei Blöcke vor dem Spieler
        s.Player.Body.Yaw = 0; // Blick nach -Z
        var feet = s.Player.WorldPosition.ToBlockPos();
        var field = feet.Offset(0, -1, -2);
        var build = new List<(BlockPos, ushort)>();
        for (int x = -1; x <= 1; x++)
        {
            build.Add((field.Offset(x, 0, 0), x == -1 ? BlockIds.Water : Soil.Farmland(3)));
            build.Add((field.Offset(x, 1, 0), x == 0 ? (ushort)(BlockIds.Wheat0 + 1) : BlockIds.Air));
            build.Add((field.Offset(x, -1, 0), BlockIds.Stone));
        }
        s.Server!.SetBlocks(build.ToArray());
        s.Server.SetSoilNutrients(field, new SoilNutrients(35, 80, 60));
        await Until(() => s.Client.World.GetBlock(field) == Soil.Farmland(3), 3, "Acker gebaut");
        s.Player.Body.Pitch = -0.75;
        await Seconds(1.5);
        Note("Blickziel: " + s.Hud.LookAtText);
        Shot("28_acker_naehrstoffe");
        if (!s.Hud.LookAtText.Contains("Stickstoff 35")) Fail("Nährstoffbalken am Acker fehlen");

        // Kadaver eines Rehs und eines Hasen, Knochen eines Wolfs, hinter dem Spieler auf der Wiese
        var at = s.Player.WorldPosition;
        s.Player.Body.Yaw = MathF.PI; // Blick nach +Z
        // Dort eine ebene, freie Wiese: das Gelände am Start ändert sich mit der Welterzeugung, die Blickwinkel unten brauchen
        // festen Boden auf Fußhöhe
        var flat = new List<(BlockPos, ushort)>();
        for (int x = -3; x <= 3; x++)
        for (int z = 1; z <= 6; z++)
        {
            flat.Add((feet.Offset(x, -1, z), Soil.Grass(2)));
            for (int y = 0; y <= 2; y++) flat.Add((feet.Offset(x, y, z), BlockIds.Air));
        }
        s.Server.SetBlocks(flat.ToArray());
        await Until(() => s.Client.World.GetBlock(feet.Offset(3, -1, 6)) == Soil.Grass(2), 3, "Wiese für die Kadaver");
        s.Server.SpawnRemainsForTest(Selfcraft.Core.Entities.EntityKind.Carcass, Selfcraft.Core.Entities.EntityKind.Deer, at + new Vec3d(1.3, 0.6, 2.3));
        s.Server.SpawnRemainsForTest(Selfcraft.Core.Entities.EntityKind.Carcass, Selfcraft.Core.Entities.EntityKind.Hare, at + new Vec3d(-0.4, 0.6, 3.3));
        s.Server.SpawnRemainsForTest(Selfcraft.Core.Entities.EntityKind.Bones, Selfcraft.Core.Entities.EntityKind.Wolf, at + new Vec3d(-1.9, 0.6, 2.4));
        await Until(() => s.Client.Entities.Values.Count(e => Selfcraft.Core.Entities.Remains.Is(e.Kind)) >= 3, 3, "Kadaver und Knochen im Spiel");
        s.Player.Body.Pitch = -0.32;
        await Seconds(1.2);
        foreach (var r in s.Client.Entities.Values.Where(e => Selfcraft.Core.Entities.Remains.Is(e.Kind)))
        {
            var d = r.Position - s.Player.WorldPosition;
            Note($"{r.Kind} ({(Selfcraft.Core.Entities.EntityKind)r.ItemId}) bei {d.X:0.0} {d.Y:0.0} {d.Z:0.0}");
        }
        Note($"Sichtbare Dinge im Renderer: {s.Entities.Count}");
        Shot("29_kadaver_knochen");

        // Den Rehkadaver anschauen (vorher laufende Tiere weg, damit keins davor steht)
        s.Server.RemoveCreaturesNearForTest(at, 8);
        await Seconds(0.3);
        s.Player.Body.Yaw = (float)Math.Atan2(-1.3, -2.3);
        s.Player.Body.Pitch = -0.45;
        await Until(() => s.Hud.LookAtText.Contains("Kadaver"), 3, "Blickziel zeigt den Kadaver");
        await Seconds(0.3);
        Note("Blickziel: " + s.Hud.LookAtText);
        Shot("30_blickziel_kadaver");

        // Messer in die Hand, rechte Maustaste halten: Fortschritt, dann das Fenster mit der Ausbeute
        s.Client.SendChat("/gib flint_knife");
        await Until(() => s.Client.Inventory.CountOf(ItemIds.FlintKnife) == 1, 3, "Messer bekommen");
        int knife = Enumerable.Range(0, Inventory.HotbarSize).First(i => s.Client.Inventory[i].Id == ItemIds.FlintKnife);
        s.Client.SelectSlot(knife);
        await Seconds(0.3);
        Input.ParseInputEvent(new InputEventMouseButton { Device = MouseCapture.ProbeDevice, ButtonIndex = MouseButton.Right, Pressed = true });
        await Seconds(1.6);
        Note($"Ausnehmen: Fortschritt {s.Player.ButcherProgress:0.00} nach 1,6 s");
        if (s.Player.ButcherProgress <= 0.2) Fail("Halten der rechten Maustaste nimmt nicht aus");
        Shot("31_ausnehmen");
        await Until(() => s.Client.Container is { Kind: ContainerKind.Carcass }, 6, "Ausbeute-Fenster offen (5 s wie in Vintage Story)");
        Input.ParseInputEvent(new InputEventMouseButton { Device = MouseCapture.ProbeDevice, ButtonIndex = MouseButton.Right, Pressed = false });
        await Seconds(0.5);
        var lootWindow = s.Client.Container!;
        Note($"Ausbeute ({lootWindow.Label}): {string.Join(", ", lootWindow.Slots.Where(x => !x.IsEmpty).Select(x => $"{x.Count} × {ItemRegistry.Get(x.Id).Name}"))}");
        Shot("32_ausbeute");
        s.SetInventoryOpen(false);
        await Seconds(0.5);
        Note("Blickziel: " + s.Hud.LookAtText);
        Shot("33_ausgenommen");

        // Aufräumen: Acker weg (Kadaver und Knochen bleiben liegen)
        s.Server.SetBlocks(build.Select(b => (b.Item1, b.Item1.Y == field.Y ? Soil.Dirt(2) : b.Item1.Y == field.Y - 1 ? BlockIds.Stone : BlockIds.Air)).ToArray());
        s.Player.Body.Yaw = 0;
        s.Player.Body.Pitch = 0;
        await Seconds(0.3);
    }

    /// <summary>Fackel aufstellen, Nacht und Morgen fotografieren (nur mit eigenem Server, wegen der Rechte).</summary>
    private async Task NightAndTorch(GameSession s)
    {
        s.Client.SendChat("/gib fackel 4");
        await Until(() => Enumerable.Range(0, Inventory.HotbarSize).Any(i => s.Client.Inventory[i].Id == BlockIds.Torch), 3, "Fackeln bekommen");
        int slot = Enumerable.Range(0, Inventory.HotbarSize).First(i => s.Client.Inventory[i].Id == BlockIds.Torch);
        s.Client.SelectSlot(slot);

        s.Player.Body.Pitch = -0.75;
        await Seconds(0.3);
        if (s.Player.Target is { } t)
        {
            var pos = s.Player.PlaceTarget(t);
            s.Client.RequestPlace(pos);
            await Until(() => s.Client.World.GetBlock(pos) == BlockIds.Torch, 3, "Fackel aufstellen");
            Note($"Fackel steht bei {pos}");
        }
        else Fail("Kein Platz für die Fackel");

        s.Client.SendChat("/zeit 22");
        await Until(() => Math.Abs(s.Client.Calendar.HourOfDay - 22) < 0.2, 3, "Zeit auf 22 Uhr");
        await Seconds(1.5);
        s.Player.Body.Pitch = -0.45;
        await Seconds(0.3);
        Shot("7_nacht_fackel");
        s.Player.Body.Yaw += Math.PI;
        s.Player.Body.Pitch = 0.15;
        await Seconds(0.3);
        Shot("8_nacht");
        s.Player.Body.Yaw += Math.PI;

        s.Client.SendChat("/zeit 6");
        await Until(() => Math.Abs(s.Client.Calendar.HourOfDay - 6) < 0.2, 3, "Zeit auf 6 Uhr");
        await Seconds(0.5);
        s.Player.Body.Yaw = Math.PI / 2; // nach Osten zur aufgehenden Sonne (+X)
        s.Player.Body.Pitch = 0.1;
        await Seconds(0.3);
        Shot("9_morgen");

        s.Client.SendChat("/zeit");
        await Seconds(0.5);
        s.Client.SendChat("/zeit 12");
        await Seconds(0.3);
    }

    /// <summary>Lebenswerte, geworfene Gegenstände, Tiere, Monster und Tod.</summary>
    private async Task Survival(GameSession s)
    {
        s.Client.SendChat("/gib beeren 6");
        await Until(() => s.Client.Inventory.Snapshot().Any(x => x.Id == ItemIds.Berries), 3, "Beeren bekommen");
        s.Client.SelectSlot(Array.FindIndex(s.Client.Inventory.Snapshot(), x => x.Id == ItemIds.Berries));
        s.Player.Body.Pitch = -0.35;
        await Seconds(0.2);
        s.Client.Drop(wholeStack: true);
        await Until(() => s.Entities.Count >= 1, 3, "Beeren liegen");
        await Seconds(0.8);
        Shot("10_gegenstand");

        s.Client.SendChat("/satt 600");
        s.Client.SendChat("/schaden 5");
        await Until(() => s.Client.Stats is { } st && st.Health < st.MaxHealth - 4, 3, "Schaden");
        await Seconds(0.1);
        Shot("11_leben");
        Note($"Leben {s.Client.Stats!.Health:0.0}/{s.Client.Stats.MaxHealth:0.0}, Sättigung {s.Client.Stats.Satiety:0}, {s.Client.Stats.Temperature:0} °C");

        s.Player.Body.Pitch = -0.2;
        await Seconds(0.2);
        foreach (var cmd in new[] { "/tier hase", "/tier huhn 2", "/tier reh" }) s.Client.SendChat(cmd);
        await Until(() => s.Entities.Count >= 5, 3, "Tiere erscheinen");
        await Seconds(1.2);
        Shot("12_tiere");
        await MeasureFps("Bildrate mit Tieren", 2, _ => { });

        s.Client.SendChat("/zeit 22");
        await Until(() => Math.Abs(s.Client.Calendar.HourOfDay - 22) < 0.2, 3, "Zeit auf 22 Uhr");
        foreach (var cmd in new[] { "/tier schlickgänger", "/tier klüftling", "/tier wolf", "/tier bär" }) s.Client.SendChat(cmd);
        await Seconds(1.0);
        s.Client.SendChat("/heilen");
        await Seconds(0.3);
        Shot("13_monster_nacht");
        Note($"Dinge in der Welt: {s.Entities.Count}, Server-Takt {s.Server!.AverageTickMs:0.00} ms");

        s.Client.SendChat("/schaden 100");
        await Until(() => s.Hud.DeathVisible, 3, "Todesbildschirm");
        await Seconds(0.4);
        Shot("14_tod");
        s.Client.Respawn();
        await Until(() => !s.Hud.DeathVisible, 3, "Wiederbeleben");
        Note("Gestorben und wiederbelebt.");
        s.Client.SendChat("/zeit 12");
        await Seconds(0.5);
    }

    private void Note(string text)
    {
        GD.Print("PROBE " + text);
        _report.Add(text);
    }

    private void Fail(string text)
    {
        _failed = true;
        Note("FEHLER " + text);
        // Lage festhalten: Foto, Standort, Blickziel und Hand
        Shot($"fehler_{++_failures}");
        if (_main.Session is not { } s) return;
        string seen = s.Player.Target is { } t ? $"{BlockRegistry.Get(s.Client.World.GetBlock(t.Block)).Name} bei {t.Block}" : "nichts";
        Note($"  Lage: Füße {s.Player.WorldPosition}, Blick auf {seen}, Lebewesen {s.Player.TargetCreature}, Hand {s.Client.Inventory.SelectedStack}, Fenster offen {s.WorkScreen.IsOpen}");
        if (s.Server is { } server) Note($"  Server: {server.StateForTest("Probe")}");
    }

    private int _failures;

    /// <summary>So viele Zeichenstücke standen beim vollsten Foto in der Szene. Jedes kann 16 Plätze für Werte je Stück belegen; sind alle weg, stimmt das Licht der übrigen nicht.</summary>
    private int _mostDrawn;

    private static int DrawnLimit => (int)ProjectSettings.GetSetting("rendering/limits/global_shader_variables/buffer_size") / 16;

    private void Shot(string name)
    {
        _mostDrawn = System.Math.Max(_mostDrawn, AllBelow(GetTree().Root).OfType<GeometryInstance3D>().Count());
        if (MeasuresTexts) MeasureTexts(name); // Probe.TextFit.cs
        var img = GetViewport().GetTexture().GetImage();
        string path = Path.Combine(_dir, name + ".png");
        // Selten (etwa eines von tausend) kommt eine Datei mit falscher Prüfsumme heraus, die kein Bildprogramm öffnet: nachlesen und neu schreiben
        int tries = 0;
        while (img.SavePng(path) != Error.Ok || !PngIsWhole(path))
            if (++tries >= 3) { Fail($"Foto {path} ist beschädigt"); return; }
        Note($"Foto {path}{(tries > 0 ? $" ({tries + 1}. Versuch)" : "")}");
    }

    /// <summary>Liest eine PNG-Datei bis zum Ende und entpackt sie: vollständig, und die Prüfsumme der Bilddaten stimmt?</summary>
    private static bool PngIsWhole(string path)
    {
        byte[] file = File.ReadAllBytes(path);
        using var data = new MemoryStream();
        bool end = false;
        for (int at = 8; at + 12 <= file.Length && !end;)
        {
            int length = System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(file.AsSpan(at));
            if (length < 0 || at + 12 + length > file.Length) return false;
            var kind = file.AsSpan(at + 4, 4);
            if (kind.SequenceEqual("IDAT"u8)) data.Write(file, at + 8, length);
            end = kind.SequenceEqual("IEND"u8);
            at += 12 + length;
        }
        if (!end || data.Length < 6) return false;
        // Der Entpacker prüft die Summe nicht in jeder Fassung selbst, darum hier noch einmal (Adler-32, letzte vier Bytes)
        uint wanted = System.Buffers.Binary.BinaryPrimitives.ReadUInt32BigEndian(data.GetBuffer().AsSpan((int)data.Length - 4, 4)), a = 1, b = 0;
        try
        {
            data.Position = 0;
            using var pixels = new System.IO.Compression.ZLibStream(data, System.IO.Compression.CompressionMode.Decompress);
            var part = new byte[4096];
            for (int n; (n = pixels.Read(part)) > 0;)
            {
                for (int i = 0; i < n; i++) b += a += part[i];
                a %= 65521;
                b %= 65521;
            }
        }
        catch (InvalidDataException) { return false; }
        return (b << 16 | a) == wanted;
    }

    private async Task MeasureFps(string what, double seconds, Action<double> perFrame)
    {
        var times = new List<double>();
        double elapsed = 0;
        ulong last = Time.GetTicksUsec();
        while (elapsed < seconds)
        {
            await Frame();
            ulong now = Time.GetTicksUsec();
            double dt = (now - last) / 1e6;
            last = now;
            times.Add(dt);
            elapsed += dt;
            perFrame(dt);
        }
        double avg = times.Count / elapsed;
        double worst = times.Max() * 1000;
        int over25 = times.Count(t => t > 0.025);
        Note($"{what}: {avg:0} Bilder/s im Mittel, längstes Bild {worst:0.0} ms, {over25} Bilder über 25 ms");
    }

    /// <summary>Was in der Mitte des Bilds Mausklicks an sich nimmt, statt sie ins Spiel zu lassen. Ohne offenes Fenster darf das nichts sein.</summary>
    private List<string> ClickCatchers()
    {
        var found = new List<string>();
        var middle = GetViewport().GetVisibleRect().GetCenter();
        void Look(Node node)
        {
            if (node is Control c && c.IsVisibleInTree() && c.MouseFilter != Control.MouseFilterEnum.Ignore && c.GetGlobalRect().HasPoint(middle))
                found.Add($"{c.GetType().Name} in {c.GetParent()?.GetType().Name}");
            foreach (var child in node.GetChildren()) Look(child);
        }
        Look(GetTree().Root);
        return found;
    }

    private async Task Until(Func<bool> condition, double seconds, string what)
    {
        var end = DateTime.UtcNow.AddSeconds(seconds);
        while (!condition())
        {
            if (DateTime.UtcNow > end) throw new Exception($"{what}: nach {seconds} s nicht erfüllt");
            await Frame();
        }
    }

    private async Task Seconds(double s)
    {
        var end = DateTime.UtcNow.AddSeconds(s);
        while (DateTime.UtcNow < end) await Frame();
    }

    private async Task Frame()
    {
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        StopOnShaderError();
    }
}
