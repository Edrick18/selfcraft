using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;

namespace Selfcraft.Core.World;

/// <summary>
/// Eine Gruppe von Blöcken, die keinen vollen Block füllen. <paramref name="Body"/> nennt ihre Körper (ein Satz Kästen; bei Rohren 64, je Maske der
/// verbundenen Nachbarn einer), null: Man geht hindurch, und <paramref name="Why"/> sagt, warum.
/// </summary>
public sealed record BulkGroup(string Name, Func<ushort, bool> Has, Func<ushort, GateBox[][]>? Body, string Why = "")
{
    /// <summary>Gilt für feste Blöcke (<see cref="BlockDef.Solid"/>), die trotzdem keinen vollen Block füllen.</summary>
    public bool Solid { get; init; }
}

/// <summary>
/// Körper der Dinge, die kein voller Block sind: Gefäße, Geräte, Achsen, Rohre, Betten, Haufen. <see cref="BlockDef.Solid"/> sagt bei ihnen, ob sie Halt geben,
/// Räume schließen und Monster tragen; ob man hindurchgehen kann, steht nur hier. Der Kasten kommt aus dem Blockverzeichnis (<see cref="BlockDef.Box"/>),
/// zugeschnitten auf das sichtbare Modell: So dreht er sich mit, und niemand stößt an Luft.
/// Jeder nicht feste Block gehört in genau eine Gruppe. Ein neuer ohne Gruppe hält nicht auf, und <c>BulkTests</c> nennt ihn.
/// </summary>
public static class Bulk
{
    private const string Growth = "Pflanzen streift man, sie halten nicht auf", Loose = "liegt lose am Boden, man tritt darüber", OnWall = "liegt oder hängt flach an Boden, Wand oder Decke";

    public static readonly BulkGroup[] Groups =
    [
        // ---------------- mit Körper ----------------
        new("Stirnrad", PowerNet.IsSpur, id => One(PowerNet.SpurDir(id) switch // Rad und Wellenstummel
        {
            0 => [new(5, 0, 0, 11, 16, 16), new(11, 5, 5, 16, 11, 11)],
            1 => [new(5, 0, 0, 11, 16, 16), new(0, 5, 5, 5, 11, 11)],
            2 => [new(0, 5, 0, 16, 11, 16), new(5, 11, 5, 11, 16, 11)],
            3 => [new(0, 5, 0, 16, 11, 16), new(5, 0, 5, 11, 5, 11)],
            4 => [new(0, 0, 5, 16, 16, 11), new(5, 5, 11, 11, 11, 16)],
            _ => [new(0, 0, 5, 16, 16, 11), new(5, 5, 0, 11, 11, 5)],
        })),
        new("Großer Trog, Schatztruhen und Schneiderpuppen", id => Content.FurnishIds.IsLargeTrough(id) || Content.FurnishIds.IsTreasure(id) || Content.FurnishIds.IsDummy(id), id => One(Fit(id))),
        new("Gefäße und Körbe", id => Clays.Base(id) is BlockIds.Vessel or BlockIds.ReedBasket, id => One(Fit(id))),
        new("Bienenkörbe und wilde Stöcke", id => Facings.Base(id) is BlockIds.WildHive or BlockIds.Skep or BlockIds.SkepBees or BlockIds.SkepFull, id => One(Fit(id))),
        new("Trog und Legenest", id => MachineFacings.Base(id) == BlockIds.Trough || id == BlockIds.Henbox, id => One(Fit(id))),
        new("Grabplatten und Steinbänke", id => Graves.IsBench(id) || Graves.IsStone(id) && Graves.FormOf(id) == GraveForm.Slab, id => One(Fit(id))) { Solid = true },
        new("Butterfass", Meadow.IsChurn, id => One(Fit(id))) { Solid = true },
        new("Kamera, Dunkelkammertisch und Druckerpressen", Content.StudioIds.IsWorks, id => One(Fit(id))), // Paket Writing
        new("Spinnrad, Webstühle und Textilmaschinen", Content.Wool.WoolIds.Is, id => One(Fit(id))), // Paket Wool
        new("Rohrpost: Rohre, Stationen, Gebläse", id => Content.PipeIds.IsTube(id) || Content.PipeIds.IsMachine(id), id => One(Fit(id))), // Paket Pipeline
        new("Rohrpostweiche", Content.PipeIds.IsSwitch, _ => Pipe(4, Every, new GateBox(2, 2, 2, 14, 14, 14))),
        new("Töpferscheiben, Glashütte, Ton- und Glasware", Content.KilnIds.Is, id => One(Fit(id))), // Paket Kiln
        new("Kachelöfen", Content.HearthIds.IsStove, id => !Content.HearthIds.IsElbow(id) ? One(Fit(id)) : One(new(4, 0, 4, 12, 12, 12), Content.HearthIds.FacingOf(id) switch // Knie: von unten und zur Seite
        {
            0 => new(4, 4, 0, 12, 12, 8),
            1 => new(8, 4, 4, 16, 12, 12),
            2 => new(4, 4, 8, 12, 12, 16),
            _ => new(0, 4, 4, 8, 12, 12),
        })), // Paket Hearth
        new("Instrumente, Plattenspieler, Glocke", id => Content.MusicIds.Is(id) && !Content.MusicIds.IsRope(id), id => One(Fit(id))), // Paket Music
        new("Presse, Destille und Brotbrett", id => Facings.Base(id) is BlockIds.FruitPress or BlockIds.FruitPressHalf or BlockIds.FruitPressDown or BlockIds.Still
            or BlockIds.StillBoiling or BlockIds.BreadBoard, id => One(Fit(id))),
        new("Kristalle", BlockIds.IsCrystal, id => One(Fit(id))),
        new("Geröll", BlockIds.IsRubble, id => One(Fit(id))),
        new("Dünne Tropfsteine", BlockIds.IsDripstone, id => One(Fit(id))),
        new("Kürbisse", id => id is >= BlockIds.PumpkinFruit0 and < BlockIds.PumpkinFruit0 + 4, id => One(Fit(id))),
        new("Hängematten", id => Sleeping.Of(id) is { Hanging: true }, id => One(Seen(id))),
        new("Betten und Schlafsäcke", Sleeping.Is, id => One(Fit(id))),
        new("Achsen", PowerNet.IsAxle, id => One(Fit(id))),
        new("Großes Zahnrad", id => id == BlockIds.LargeGear, _ => One(new(6, 0, 6, 10, 16, 10), new(0, 10, 0, 16, 14, 16))), // Welle und Scheibe; das Rad ist drei Blöcke breit, aufhalten kann nur sein eigener
        new("Getriebe, Bremse, Kupplung und Übertragung", id => PowerNet.IsGear(id) || id == BlockIds.Distributor || PowerNet.IsBrake(id) || PowerNet.IsTransmission(id) || PowerNet.IsClutch(id),
            id => One(Fit(id))),
        new("Polsterhocker und Blumenkästen", id => Content.HomeIds.IsPouf(id) || Content.HomeIds.IsFlowerBox(id), id => One(Fit(id))), // Paket Homeware
        new("Hängeschränke, Waschbecken, Toiletten, Standuhren, Ventilatoren und Stehlampen", Content.HousePack.IsBulky, id => One(Fit(id))), // Paket House
        new("Garten: Möbel, Hecken, Brunnen, Rankgitter (Paket Garden)", id => Content.GardenIds.HasBody(id) && !Content.GardenIds.IsPergola(id) && !Content.GardenIds.IsParasol(id), id => One(Content.GardenRules.Body(id))),
        new("Lagerbock des Konverters und Kokille", id => Content.SteelIds.IsStand(id) || Content.SteelIds.IsMold(id), id => One(Fit(id))) { Solid = true }, // Paket Steel
        new("Färbekessel, Waidküpe, Raupengestell, Seidenhaspel und Seifenform", id => Content.DyeingIds.IsWork(id) && !Content.DyeingIds.IsLine(id), id => One(Fit(id))), // Paket Dyeing
        new("Brunnenbecken", Content.LeisureIds.IsBasin, _ => [.. Enumerable.Range(0, 64).Select(Content.LeisureRules.PoolBody)]), // Paket Leisure: Boden und Rand, darin watet man
        new("Springbrunnen, Glasbecken, Schneemann, Eisfiguren, Feuerwerk, Sonnenuhr und Vogelbad", Content.LeisureRules.HasBody, id => One(Content.LeisureRules.Body(id))),
        new("Rösttrommel, Kaffeemaschine, Gärkiste, Kupferkessel, Zuckerhutform und Essigtopf", Content.PantryRules.HasBody, id => One(Fit(id))), // Paket Pantry
        new("Einkochkessel, Druckkessel, Falzmaschine und Dosenlaterne", Content.PreserveIds.Is, id => One(Fit(id))), // Paket Preserves
        new("Spielbretter, Kegelbahn und Zielscheiben", id => Content.GameIds.Is(id) && !Content.GameIds.IsScore(id), id => One(Fit(id))), // Paket Games
        new("Skelettteile auf dem Sockel", Content.RelicIds.IsPart, id => One(Fit(id))), // Paket Relics
        new("Pergola und Sonnenschirm", id => Content.GardenIds.IsPergola(id) || Content.GardenIds.IsParasol(id), id => One(Content.GardenRules.Body(id))), // nur Pfosten und Balken; Sparren, Laub und Tuch ragen darüber hinaus
        new("Geländer", Content.HomeIds.IsRailing, id => [.. Enumerable.Range(-1, 5).Select(climb => Content.HomeShapes.BoxesOf(id, climb).ToArray())]), // eben, dann über einer Treppe nach N, O, S, W
        new("Isolatoren", Overheads.IsInsulator, id => One(Fit(id))),
        new("Lagerleitung und Wasserrohr", id => id is BlockIds.StoragePipe or BlockIds.WaterPipe, _ => Pipe(2, Every)),
        new("Lagerleitung mit Platte", StorageParts.Is, id => Pipe(2, Every, Clip(Plate(StorageParts.Face(id)), Seen(id)))),
        new("Dampfleitung", Steam.IsMain, _ => Pipe(3, Every)),
        new("Rieselrohr", id => id is BlockIds.Irrigator or BlockIds.IrrigatorWet, id => Riser(Fit(id))),
        new("Beregner", Controls.IsSprinkler, _ => Pipe(2, Level, new GateBox(4, 0, 4, 12, 2, 12), new GateBox(5, 2, 5, 11, 14, 11))), // Fuß und Säule mit Motor; der Kopf dreht sich darüber
        new("Holzrinne", Draft.IsFlume, _ => Flume()),
        new("Brenngruben", id => id is BlockIds.PitKiln or BlockIds.PitKilnLit or BlockIds.KilnGrass or BlockIds.KilnSticks, id => One(Fit(id))),
        new("Gussformen", id => id is BlockIds.CastingMold or BlockIds.CastingMoldHot, id => One(Fit(id))),
        new("Stehende Lampen", StandingLamp, id => One(Fit(id))),
        new("Schilder auf Pfosten", Signs.OnPost, id => One([.. Shelves.BoxesOf(id)])),
        new("Tierfallen", Content.Riding.Traps.Is, id => One(Fit(id))), // wie Korb- und Kistenfalle der Vorlage
        new("Sprengkörper", id => Content.Blasting.Bombs.Of(id) is not null, id => One(Fit(id))),
        new("Obstbaumholz", id => Content.Orchard.FruitTrees.IsWood(id) && Content.Orchard.FruitTrees.FormOf(id) <= Content.Orchard.FruitForm.AlongZ, id => One(Fit(id))),
        new("Kakaostamm", Content.PantryIds.IsCocoaTrunk, id => One(Fit(id))), // Paket Pantry
        new("Wegweiser", Content.WritingIds.IsSignpost, id => One(BoxOf(id))),
        new("Steinsargdeckel", id => id == Content.OreIds.StoneCoffinLid, id => One(BoxOf(id))),
        new("Leitern", Ladders.Is, id => One(BoxOf(id))), // Vintage Story: 3 dick an der Wand, oben darauf steht man, klettern geht davor (Ladders)

        new("Aufzugsschienen und Rufschalter", Meadow.OnElevatorWall, null, OnWall),

        // ---------------- fest, aber kleiner als ein Block ----------------
        new("Brückenpfosten, Kettenrollen und Seilstützen", id => Content.SpanIds.IsPost(id) || Content.SpanIds.IsPulley(id) || Content.SpanIds.IsSupport(id), id => One(BoxOf(id))) { Solid = true }, // Paket Spans
        new("Bambusrohr", id => id is BlockIds.GreenBamboo or BlockIds.BrownBamboo, _ => One(new GateBox(2, 0, 2, 14, 16, 14))) { Solid = true }, // Vintage Story: 12 breit
        new("Feuerholz und Holzkohle", id => Charring.HeightOf(id) > 0, id => One(new GateBox(0, 0, 0, 16, (byte)Charring.HeightOf(id), 16))) { Solid = true }, // so hoch, wie sie liegen
        new("Haufen am Boden", GroundPiles.Is, id => id == GroundPiles.From ? One() : One(BoxOf(id))) { Solid = true }, // die niedrigste Stufe, zwei Pixel und oft nur ein paar Stücke, hält nicht auf
        new("Abgestellte Taschen und Eimer", id => id == BlockIds.StandingBucket || Items.Bags.OfBlock(id) is not null, id => One(Items.Bags.OfBlock(id) is null ? BoxOf(id) : Bundle(BoxOf(id)))) { Solid = true },
        new("Strohbeet und Pilzkasten", id => ShroomBeds.IsBed(id) || id == BlockIds.ShroomBox, id => One(BoxOf(id))) { Solid = true }, // das Beet je Füllstand so hoch, wie es liegt; über dem Kasten nur die Pilze

        new("Morsche Stämme und ausgeräumte Termitenhügel", id => Content.Forage.ForageIds.IsRotten(id) || Content.Forage.ForageIds.IsHarvested(id), id => One(BoxOf(id))) { Solid = true },

        new("Scherenstuhl und Sitzsack", id => Modern.ItemOf(id) is Content.VariantIds.FoldingStool or Content.VariantIds.BeanBag, id => One(BoxOf(id))) { Solid = true }, // Content/Variants

        // ---------------- ohne Körper ----------------
        new("Glockenseil", Content.MusicIds.IsRope, null, "ein Seil, das nachgibt"), // Paket Music
        new("Wedel, Blätter und Ranken (Paket Flora)", id => id is Content.FloraIds.TreeFernCrown or Content.FloraIds.TreeFernCrownYoung or Content.FloraIds.TallFern
            or Content.FloraIds.Rafflesia or Content.FloraIds.RafflesiaBrown or Content.FloraIds.Papyrus or Content.FloraIds.PapyrusInWater or Content.FloraIds.PapyrusCut
            or Content.FloraIds.PapyrusCutInWater || Content.FloraIds.IsCroton(id) || Content.FloraIds.IsWildVine(id), null, Growth),
        new("Muscheln, Schädel und Gerippe (Paket Flora)", id => Content.FloraIds.IsShell(id) || Content.FloraIds.FacingBase(id) is Content.FloraIds.CowSkull or Content.FloraIds.Ribcage, null, Loose),
        new("Obstlaub, Stecklinge und Edelreiser", Content.Orchard.FruitTrees.Is, null, "Laub und junges Holz streift man"),
        new("Kaffeestrauch, Zuckerrohr, Kakaosetzling und Zuckerrübe", id => Content.PantryIds.IsPlant(id) && id != Content.PantryIds.CocoaLeaves && !Content.PantryIds.IsCocoaTrunk(id) || Content.PantryIds.IsBeet(id), null, Growth), // Paket Pantry
        new("Flechten und Teichbinse (Gruppe Natur)", id => Nature.IsLichen(id) || Nature.IsTule(id) || id == BlockIds.TuleRoot, null, Growth),
        new("Kräuter und ihre Bündel (Gruppe Wiese)", id => Content.Herbs.Is(id) || Meadow.IsBundle(id), null, Growth),
        new("Tote Korallen und trockene Kadaver (Gruppe Natur)", id => Nature.IsDead(id) || Nature.IsCarcass(id), null, Loose),
        new("Bambusschösslinge", Content.Forage.ForageIds.IsShoot, null, Growth),
        new("Feuerstellen", id => id is BlockIds.Campfire or BlockIds.CampfireLit or BlockIds.CampfireEmbers || Firepits.BuildStage(id) >= 0, null,
            "man läuft hindurch, in der brennenden verbrennt man sich"), // Vintage Story
        new("Luft und Wasser", id => BlockRegistry.Get(id).Render is RenderKind.Invisible or RenderKind.Liquid, null, "nichts, wogegen man stößt"),
        new("Gras, Kraut und Setzlinge", id => BlockRegistry.Get(id).Render == RenderKind.Plant, null, Growth),
        new("Weinrebe", id => id is BlockIds.GrapeVine or BlockIds.GrapeVineRipe, null, Growth),
        new("Schilf und Seerosen", id => BlockIds.IsReed(id) || id is BlockIds.WaterLily or BlockIds.WaterLilyBloom or BlockIds.Pondweed, null, Growth),
        new("Sträucher und Gräser der Klimazonen", id => id is >= BlockIds.DryShrub and <= BlockIds.Lichen or BlockIds.DryGrassTuft or BlockIds.SavannaGrass, null, Growth),
        new("Wasserpflanzen und Riffe", id => Waterlife.Is(id) || Waterlife.IsAfloat(id), null, "Bewuchs im Wasser, man schwimmt hindurch"),
        new("Leuchtpilz und Glühwürmchen", BlockIds.IsCaveGlow, null, Growth),
        new("Lava und rostige Spitzen", id => Content.Modes.ModeBlocks.IsLava(id) || id == Content.Explore.ExploreIds.Spikes, null, "man gerät hinein und verletzt sich"),
        new("Hundehütte und Körbchen", id => Content.Animals.PetIds.IsBed(id), id => Content.Animals.PetIds.IsKennel(id) ? One(Content.Animals.PetIds.Walls(id)) : One(new GateBox(1, 0, 1, 15, 2, 15))), // Paket Animals
        new("Weidezaungerät", Content.Animals.PastureIds.IsDevice, id => One(BoxOf(id))),
        new("Futternapf und Mausefalle", id => Content.Animals.PetIds.IsBowl(id) || Content.Animals.PetIds.IsTrap(id), null, Loose),
        new("Dornenstreu", id => id == Content.MonsterLoot.Caltrops, null, "man gerät hinein, wird langsam und verletzt sich"),
        new("Lose Steine und Stöcke", id => BlockRegistry.Get(id).Render == RenderKind.Pebble, null, Loose),
        new("Reisig, Äste, Muscheln und Kiesel", id => id is BlockIds.BrushPile or BlockIds.FallenBranch or BlockIds.Shells or BlockIds.Driftwood or BlockIds.Pebbles or BlockIds.Molehill, null, Loose),
        new("Stocklage (Paket Joinery)", Content.JoineryIds.IsStickLayer, null, Loose),
        new("Werkstück am Boden", id => BlockRegistry.Get(id).Render == RenderKind.Workpiece, null, Loose),
        new("Abgelegte Einzelstücke", id => id == BlockIds.GroundStorage || GroundPiles.IsPlace(id) && !GroundPiles.Is(id), null, Loose),
        new("Angewehter Sand", Content.SkyIds.IsDrift, null, "eine dünne Lage, man geht darüber"),
        new("Sternkarte an der Wand", Content.SkyIds.IsStarMap, null, OnWall),
        new("Fossil an der Wand", Content.RelicIds.IsWall, null, OnWall), // Paket Relics
        new("Schneedecke", id => id == BlockIds.SnowLayer, null, "man sinkt ein"),
        new("Grabkranz und Grablicht", id => id is >= Graves.Wreath and <= Graves.CandleLit, null, Loose),
        new("Kleiner Zierat", Clutter.Is, null, "klein oder flach, liegt oder hängt: man geht daran vorbei"),
        new("Tiefer Schnee", SnowLayers.Deep, id => One(new GateBox(0, 0, 0, 16, (byte)SnowLayers.BodyHeight(SnowLayers.Of(id)), 16))), // Vintage Story: man sinkt ein Stück ein
        new("Holzweg", Paths.IsWood, null, "eine dünne Bohlenlage, man geht darüber"),
        new("Fackeln und Fackelhalter", id => BlockRegistry.Get(id).Render == RenderKind.Torch || TorchHolders.Is(id), null, "dünn, man streift daran vorbei"),
        new("Lampen an Wand und Decke", id => Lamps.Is(id) || Lamps.IsOilMounted(id) || ElectricLamps.Is(id), null, OnWall),
        new("Hebel", id => id is BlockIds.Lever or BlockIds.LeverOn, null, "klein, man greift nur danach"),
        new("Kabel, Schalter und Wandgeräte", id => Cables.Is(id) || Facings.Base(id) == BlockIds.PowerSwitch || Electrics.PartOf(id) is ElectricPart.Switch || id is >= BlockIds.DoorDrive and < BlockIds.DoorDrive + 8
            || Controls.IsBox(id), null, OnWall),
        new("Teppiche, Bilder und Wandschmuck", Decor.HasBody, null, OnWall),
        new("Schild an der Wand", Shelves.IsSign, null, OnWall),
        new("Metalltafeln, Gemälde und Wandteppiche", id => Content.FurnishIds.IsPlaque(id) || Content.Hangings.Is(id), null, OnWall),
        new("Gewebte Teppiche, Vorhänge und Fensterläden", id => Content.HomeIds.IsRug(id) || Content.HomeIds.IsCurtain(id) || Content.HomeIds.IsShutter(id), null, OnWall), // Paket Homeware
        new("Sitzkissen", Content.HomeIds.IsCushion, null, Loose),
        new("Spiegel, Handtuchhalter, Garderoben, Uhren, Lampen und Ventilatoren an Wand und Decke", Content.HouseIds.IsFlat, null, OnWall), // Paket House
        new("Geschirr, Tischlampen und Radios", id => Content.HouseIds.IsLoose(id) || Content.LateIds.IsCutlery(id), null, Loose),
        new("Jalousien, Dachrinnen und Fallrohre", id => Content.GardenIds.IsBlind(id) || Content.GardenIds.IsGutter(id) || Content.GardenIds.IsDownpipe(id), null, OnWall), // Paket Garden
        new("Thermometer", Content.VariantIds.IsThermometer, null, OnWall), // Content/Variants
        new("Wetterfahne", Content.VariantIds.IsVane, null, "dünne Stange und Blech"),
        new("Wäscheleinen", Content.DyeingIds.IsLine, null, "dünne Pfosten und ein Seil"), // Paket Dyeing
        new("Ergebnistafel", Content.GameIds.IsScore, null, OnWall), // Paket Games
        new("Feuerrad und Windspiel", id => Content.LeisureIds.IsWheel(id) || Content.LeisureIds.IsChime(id), null, OnWall), // Paket Leisure
        new("Raketen, Böller und Zündschnur", id => Content.LeisureIds.IsRocket(id) || id == Content.LeisureIds.Banger || Content.LeisureIds.IsCord(id), null, Loose),
        new("Wasserkessel, Röstpfanne, Kannen und flache Formen", id => Content.PantryIds.IsGear(id) && !Content.PantryRules.HasBody(id), null, Loose), // Paket Pantry
        new("Schrotthaufen und Spielbrett", id => Content.FurnishIds.IsScrap(id) || Content.FurnishIds.IsGomoku(id), null, Loose),
        new("Bilderrahmen und angeheftete Blätter", Content.StudioIds.IsWall, null, OnWall), // Paket Writing
        new("Banner und Tapeten", id => Content.TimberworkPack.IsBanner(id) || Content.TimberworkPack.IsCover(id), null, "Tuch an dünner Stange und eine Schicht auf der Wand"), // Paket Timberwork
        new("Gleise", id => Rails.Is(id) || Estate.IsRail(id) || Wrecks.Is(id, WreckKind.Rail), null, "darauf fährt und geht man"),
        new("Flammen", id => Blazes.Is(id) || id == BlockIds.PitFire, null, "Feuer hält nicht auf, es brennt"),
        new("Bienenschwarm", id => id == BlockIds.BeeSwarm, null, "Bienen weichen aus"),
        new("Offene Türen, Tore und Klappen", id => Doors.IsDoor(id) || Gates.Is(id) || BigGates.Is(id), null, "offen heißt offen (Doors, Gates, BigGates)"),
    ];

    /// <summary>
    /// Eine abgestellte Tasche hält wie in Vintage Story nur als flaches Bündel auf (8 breit, 6 hoch): Man steigt darüber, keine versperrt den Weg.
    /// Anfassen kann man die ganze Tasche (BlockDef.Box).
    /// </summary>
    private static GateBox Bundle(GateBox b) => new(System.Math.Max(b.X0, (byte)4), b.Y0, System.Math.Max(b.Z0, (byte)4),
        System.Math.Min(b.X1, (byte)12), System.Math.Min(b.Y1, (byte)6), System.Math.Min(b.Z1, (byte)12));

    /// <summary>Stehende Lampen, auch Mast und Kopf der hohen.</summary>
    private static bool StandingLamp(ushort id) => Clays.Base(id) == BlockIds.OilLamp || Lamps.Is(id) && Lamps.Placement(id).Mount == Mount.Floor
        || ElectricLamps.Is(id) && ElectricLamps.Placement(id).Mount == Mount.Floor || Content.SnuffedLamps.Is(id) && StandingLamp(Content.SnuffedLamps.Lit(id));

    /// <summary>In welche Gruppe der Block gehört; null bei vollen Blöcken und bei neuen, die noch niemand eingeordnet hat.</summary>
    public static BulkGroup? GroupOf(ushort id)
    {
        bool solid = BlockRegistry.IsSolid(id);
        foreach (var g in Groups)
            if (g.Solid == solid && g.Has(id)) return g;
        return null;
    }

    // ---------------- Tabelle ----------------

    /// <summary>Die Kästen eines Blocks; gerechnet erst, wenn zum ersten Mal jemand daran stößt, denn dafür braucht es das Modell.</summary>
    private sealed class Form(BulkGroup group, ushort id)
    {
        private GateBox[][]? _boxes;
        public GateBox[][] Boxes => _boxes ??= group.Body!(id);
    }

    private static readonly Form?[] Forms = Build();

    private static Form?[] Build()
    {
        var forms = new Form?[BlockRegistry.All.Max(d => d.Id) + 1];
        foreach (var def in BlockRegistry.All)
            if (GroupOf(def.Id) is { Body: not null } g) forms[def.Id] = new Form(g, def.Id);
        return forms;
    }

    /// <summary>Hält dieser Block mit einem eigenen Körper auf? Nur ein Blick in eine Tabelle, denn jede Bewegung fragt für jeden berührten Block, auch für Luft.</summary>
    public static bool Has(ushort id) => id < Forms.Length && Forms[id] is not null;

    /// <summary>Woran der Block an dieser Stelle aufhält, in Pixeln (nur für Blöcke mit <see cref="Has"/>).</summary>
    public static IReadOnlyList<GateBox> Boxes(IBlockAccess world, int x, int y, int z, ushort id) => At(world, x, y, z, id);

    private static GateBox[] At(IBlockAccess world, int x, int y, int z, ushort id)
    {
        var forms = Forms[id]!.Boxes;
        return forms.Length == 1 ? forms[0] : forms[Content.HomeIds.IsRailing(id) ? Content.HomeShapes.Climb(world.GetBlock(x, y - 1, z)) + 1 : Content.LeisureIds.IsBasin(id) ? Content.LeisureShapes.Mask(id, (dx, dy, dz) => world.GetBlock(x + dx, y + dy, z + dz)) & 63 : Joins(world, x, y, z, id)];
    }

    /// <summary>Zu welchen Seiten ein Rohr weitergeht (Reihenfolge wie <see cref="PowerNet.Dirs"/> und <see cref="Models.ConnectSides"/>).</summary>
    private static int Joins(IBlockAccess world, int x, int y, int z, ushort id)
    {
        int mask = 0;
        for (int s = 0; s < 6; s++)
        {
            var (dx, dy, dz) = PowerNet.Dirs[s];
            if (BlockRegistry.PipeConnects(id, world.GetBlock(x + dx, y + dy, z + dz), s)) mask |= 1 << s;
        }
        return mask;
    }

    /// <summary>Berührt der Quader (Weltkoordinaten, Grenzen ausschließlich) den Körper dieses Blocks?</summary>
    public static bool SolidIn(IBlockAccess world, ushort id, int x, int y, int z, double minX, double minY, double minZ, double maxX, double maxY, double maxZ)
    {
        foreach (var b in At(world, x, y, z, id))
            if (Gates.Touches(b, x, y, z, minX, minY, minZ, maxX, maxY, maxZ)) return true;
        return false;
    }

    /// <summary>Kommt man an dem Block nicht mit einem Schritt vorbei (höher als ein halber Block oder hängend)? Dann gehen Monster herum oder springen darüber.</summary>
    public static bool InWay(ushort id) => Has(id) && Forms[id]!.Boxes[0].Any(b => b.Y1 > Physics.PlayerBody.StepHeight * 16);

    /// <summary>Sucht sich dieses Ding beim Setzen selbst Boden, Wand oder Decke? Ob es dort aufhält, steht erst danach fest.</summary>
    public static bool FindsPlace(ushort item) => Lamps.Is(item) || Clays.Base(item) == BlockIds.OilLamp || ElectricLamps.Is(item) || Ladders.Is(item) || Content.HomeIds.PlacesItself(item) || Content.HouseIds.Is(item) || Content.GardenIds.PlacesItself(item) || Content.LeisureIds.PlacesItself(item) || Content.PantryIds.IsGear(item) || Content.DyeingIds.PlacesItself(item);

    /// <summary>Oberkante des Körpers in der Mitte dieses Blocks, 0 ohne Körper; die Leiter steht nur am Rand.</summary>
    public static double TopAt(IBlockAccess world, BlockPos p) =>
        world.GetBlock(p.X, p.Y, p.Z) is var id && Has(id) && !Ladders.Is(id) ? At(world, p.X, p.Y, p.Z, id).Select(b => (int)b.Y1).DefaultIfEmpty().Max() / 16.0 : 0;

    // ---------------- Formen ----------------

    private static GateBox[][] One(params GateBox[] boxes) => [boxes];

    private static GateBox BoxOf(ushort id)
    {
        var b = BlockRegistry.Get(id).Box;
        return new(b.X0, b.Y0, b.Z0, b.X1, b.Y1, b.Z1);
    }

    /// <summary>Der Kasten des Blocks, zugeschnitten auf sein Modell; höchstens <paramref name="top"/> Pixel hoch.</summary>
    private static GateBox Fit(ushort id, byte top = 16)
    {
        var b = Clip(BoxOf(id), Seen(id));
        return b with { Y1 = System.Math.Min(b.Y1, top) };
    }

    /// <summary>Was beiden Kästen gemeinsam ist.</summary>
    private static GateBox Clip(GateBox a, GateBox b) => new(System.Math.Max(a.X0, b.X0), System.Math.Max(a.Y0, b.Y0), System.Math.Max(a.Z0, b.Z0),
        System.Math.Min(a.X1, b.X1), System.Math.Min(a.Y1, b.Y1), System.Math.Min(a.Z1, b.Z1));

    /// <summary>
    /// Grenzen des sichtbaren Modells in vollen Pixeln, soweit es im eigenen Block liegt. Gibt es ein Ding in mehreren Abwandlungen (Kristalle, Geröll),
    /// zählt, was alle ausfüllen: Lieber geht man einen Fingerbreit hinein als gegen Luft.
    /// </summary>
    private static GateBox Seen(ushort id)
    {
        float x0 = 0, y0 = 0, z0 = 0, x1 = 16, y1 = 16, z1 = 16;
        foreach (var look in Looks(id))
        {
            x0 = System.Math.Max(x0, look.X0); y0 = System.Math.Max(y0, look.Y0); z0 = System.Math.Max(z0, look.Z0);
            x1 = System.Math.Min(x1, look.X1); y1 = System.Math.Min(y1, look.Y1); z1 = System.Math.Min(z1, look.Z1);
        }
        static byte Low(float v) => (byte)System.Math.Floor(v + 0.25f);
        static byte High(float v) => (byte)System.Math.Ceiling(v - 0.25f);
        return new(Low(x0), Low(y0), Low(z0), High(x1), High(y1), High(z1));
    }

    /// <summary>Grenzen jeder Abwandlung des Modells samt dem, was sich daran dreht, in Pixeln.</summary>
    public static IEnumerable<(float X0, float Y0, float Z0, float X1, float Y1, float Z1)> Looks(ushort id)
    {
        if (BlockIds.IsCrystal(id))
            for (int v = 0; v < Models.CrystalVariants; v++) yield return Pixels(Models.Bounds(Models.Crystal(id, v)));
        else if (Rocks.IsRubble(id))
            for (int v = 0; v < Models.RubbleVariants; v++) yield return Pixels(Models.Bounds(Models.Rubble(id, v)));
        else if (BlockIds.IsWild(id))
            for (int v = 0; v < Models.WildVariants(id); v++) yield return Pixels(Models.Bounds(Models.Wild(id, v)!));
        else
        {
            var all = (X0: float.MaxValue, Y0: float.MaxValue, Z0: float.MaxValue, X1: float.MinValue, Y1: float.MinValue, Z1: float.MinValue);
            void Add((float X0, float Y0, float Z0, float X1, float Y1, float Z1) b, float shift) =>
                all = (System.Math.Min(all.X0, b.X0 + shift), System.Math.Min(all.Y0, b.Y0 + shift), System.Math.Min(all.Z0, b.Z0 + shift),
                    System.Math.Max(all.X1, b.X1 + shift), System.Math.Max(all.Y1, b.Y1 + shift), System.Math.Max(all.Z1, b.Z1 + shift));
            var still = BlockRegistry.Get(id).Render == RenderKind.Pipe ? Models.Connected(id, 0) : Models.Block(id);
            if (still is { Count: > 0 }) Add(Pixels(Models.Bounds(still)), 0);
            foreach (var part in Models.Spinning(id)) Add(Pixels(Models.Bounds(part.Boxes, part.Dir)), 8); // Drehteile zählen ab der Blockmitte
            if (all.X0 <= all.X1) yield return all;
        }
    }

    private static (float, float, float, float, float, float) Pixels((float X0, float Y0, float Z0, float X1, float Y1, float Z1) b) =>
        (b.X0 * 16, b.Y0 * 16, b.Z0 * 16, b.X1 * 16, b.Y1 * 16, b.Z1 * 16);

    /// <summary>Die Seiten, zu denen ein Rohr führen kann: alle, oder nur die vier waagerechten.</summary>
    private const int Every = 0b111111, Level = 0b110011;

    /// <summary>
    /// Rohr mit dem halben Durchmesser <paramref name="r"/>: ein Stück in der Mitte, eines zu jeder verbundenen Seite aus <paramref name="sides"/>, dazu
    /// <paramref name="core"/>.
    /// </summary>
    private static GateBox[][] Pipe(byte r, int sides, params GateBox[] core)
    {
        byte lo = (byte)(8 - r), hi = (byte)(8 + r);
        var forms = new GateBox[64][];
        for (int mask = 0; mask < 64; mask++)
        {
            var list = new List<GateBox>(core) { new(lo, lo, lo, hi, hi, hi) };
            for (int s = 0; s < 6; s++)
                if (((mask & sides) >> s & 1) != 0) list.Add(Arm(s, lo, hi, lo, hi, hi));
            forms[mask] = [.. list];
        }
        return forms;
    }

    /// <summary>Rieselrohr: allein nur der niedrige Fuß; hängt es an einem Rohr, steigt es bis dorthin auf.</summary>
    private static GateBox[][] Riser(GateBox foot)
    {
        const byte lo = 6, hi = 10;
        var forms = new GateBox[64][];
        for (int mask = 0; mask < 64; mask++)
        {
            var list = new List<GateBox> { foot };
            bool up = (mask & 0b100) != 0;
            if (up || (mask & Level) != 0) list.Add(new(lo, foot.Y1, lo, hi, up ? (byte)16 : hi, hi));
            foreach (int s in (int[])[0, 1, 4, 5])
                if ((mask >> s & 1) != 0) list.Add(Arm(s, lo, hi, lo, hi, hi));
            forms[mask] = [.. list];
        }
        return forms;
    }

    /// <summary>Ein Arm von <paramref name="from"/> Pixeln ab der gegenüberliegenden Seite bis an den Rand, quer von a0 bis a1 breit, von b0 bis b1 hoch.</summary>
    private static GateBox Arm(int side, byte a0, byte a1, byte b0, byte b1, byte from)
    {
        var (lo, hi) = side % 2 == 0 ? (from, (byte)16) : ((byte)0, (byte)(16 - from));
        return (side / 2) switch
        {
            0 => new(lo, b0, a0, hi, b1, a1),
            1 => new(a0, lo, a0, a1, hi, a1),
            _ => new(a0, b0, lo, a1, b1, hi),
        };
    }

    /// <summary>Lagerbrett, Lagerzugang oder Melder an der Seite <paramref name="face"/> der Leitung.</summary>
    private static GateBox Plate(int face) => Arm(face, 1, 15, 1, 15, 13);

    /// <summary>Holzrinne: der Trog in der Mitte und ein Stück zu jeder offenen Seite, alles niedrig genug für einen Schritt.</summary>
    private static GateBox[][] Flume()
    {
        const byte lo = 3, hi = 13, top = 6;
        var forms = new GateBox[64][];
        for (int mask = 0; mask < 64; mask++)
        {
            var list = new List<GateBox> { new(lo, 0, lo, hi, top, hi) };
            foreach (int s in (int[])[0, 1, 4, 5])
                if ((mask >> s & 1) != 0) list.Add(Arm(s, lo, hi, 0, top, hi));
            forms[mask] = [.. list];
        }
        return forms;
    }
}
