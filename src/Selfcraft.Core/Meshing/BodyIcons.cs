using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Bilder im Inventar: Blöcke und die meisten Gegenstände stehen im Fach als der Körper, den man in der Hand hält, wie in Minecraft und
/// Vintage Story von schräg oben gesehen: Oberseite hell, links halb, rechts dunkel. Gezeichnet aus <see cref="Models.IconBody"/>, feiner
/// aufgelöst als eine Kachel, sonst wären Steine und Bretter an den schrägen Seiten nur Rauschen. Blöcke stehen über Eck, für Gegenstände
/// richtet <see cref="ViewOf"/> den Blick nach ihrer Form. Seine gemalte Kachel behält, was keinen Körper hat (Blumen, Weinrebe) oder schon
/// schräg aus seinem Körper gemalt ist (Werkzeug und Waffen, die Gruppen in <see cref="Modern"/> außer den Mahlzeiten, die neben den
/// alten Töpfen und Schüsseln stehen).
/// </summary>
public static class BodyIcons
{
    /// <summary>Kantenlänge des Bildes in Bildpunkten.</summary>
    public const int Size = 64;

    /// <summary>Je Bildpunkt so viele Proben in jeder Richtung.</summary>
    private const int Samples = 3;

    /// <summary>Freier Rand um einen vollen Würfel, und wie viel größer als im Würfel ein kleiner Block oder Gegenstand höchstens gezeigt wird.</summary>
    private const float Margin = 1.5f, LargestZoom = 1.9f, LargestItemZoom = 2.6f;

    /// <summary>Licht auf die Flächen: oben, vorn links (+Z), vorn rechts (+X), unten.</summary>
    private const float Top = 1.12f, Left = 0.88f, Right = 0.64f, Bottom = 0.5f;

    private const float Cos30 = 0.8660254f, Sin30 = 0.5f, Cos45 = 0.70710677f;

    /// <summary>Höhe eines vollen Würfels über Eck, 30° von oben (Blöcke).</summary>
    private const float CubeHigh = Cos30 + 2 * Cos45 * Sin30;

    /// <summary>
    /// Steht dieser Block oder Gegenstand im Fach als Körper? Die Weinrebe nicht: Ihr gemaltes Bild zeigt die Trauben, über Eck wäre sie nur
    /// ein Busch. Pilze schon: Ihre Kachel ist nur die Haut des Huts. Lose Funde zeigen den Haufen, der am Boden liegt, sonst sähen die Steine jedes Gesteins gleich aus. Die Gussform für Scheiben auch, obwohl ihre Gruppe gemalte Bilder hat: Sie steht neben den anderen Formen.
    /// </summary>
    public static bool Is(ushort itemId) => BlockRegistry.Exists(itemId)
        ? itemId is not (BlockIds.GrapeVine or BlockIds.GrapeVineRipe) && (BlockRegistry.IsLoose(itemId) || BlockIds.IsCrystal(itemId) || Mushrooms.Is(itemId) || Content.SkyIds.IsFlotsam(itemId) || Models.LookOf(itemId) != ItemLook.Flat || BlockRegistry.Get(itemId).Render == RenderKind.Rotor)
        : ItemRegistry.Exists(itemId) && (Modern.GroupOf(itemId) is null or ModernGroup.Meals || itemId is ItemIds.RawPaneMold or ItemIds.PaneMold ? Models.Tool(itemId) is null : Modern.ShowsBodies(Modern.GroupOf(itemId)!.Value)) && Models.HasForm(itemId);

    /// <summary>
    /// Welcher Block im Bild steht, auch für einen angeschauten Block in der Welt: Gedrehtes, Offenes und Angebautes in der Fassung aus dem
    /// Rucksack, sonst sähe man eine gedrehte Truhe von hinten. Volle Würfel und alles mit eigenem Bild (brennende Öfen) zeigen sich selbst.
    /// Lose Funde auch: Sie sind nicht das, was man beim Aufheben bekommt. Was anders heißt als der Gegenstand (brennt, läuft, mit Fackel),
    /// zeigt seinen Zustand, Gemeißeltes seinen Baustoff. 0: das gemalte Bild.
    /// </summary>
    public static ushort Subject(ushort id)
    {
        if (WoodVariants.Of(id) > 0) return Is(id) ? WoodVariants.Like(id, Subject(WoodVariants.Oak(id))) : (ushort)0; // wie in Eiche, im eigenen Holz
        if (Clays.Of(id) > 0) return Clays.Like(id, Subject(Clays.Base(id))); // farbige Keramik ebenso
        if (Content.SnuffedLamps.Is(id)) return Subject(Content.SnuffedLamps.Lit(id));
        if (Lanterns.Has(id)) return Lamps.Of(id)!.First; // angebracht wie stehend, im eigenen Metall
        if (BigGates.Is(id)) return BigGates.Item(BigGates.WoodOf(id), BigGates.IsHinge(id) ? BigGates.SizeOf(id) : GateSize.Square); // das ganze Tor (ein Teil weiß seine Größe nicht: BigGates.Seen)
        if (id != BlockIds.Construct && Chiseled.Is(id)) return Subject(Chiseled.MaterialOf(id));
        if (Clutter.PieceOf(id) is { } thing) // Ruinen-Zierat: jedes Stück in seiner Form; nur bei Lampen sieht man, ob sie heil sind
            return Clutter.Make(Clutter.IndexOf(id), thing.Light == 0 || Clutter.IsRepaired(id));
        if (LaidLogs.Is(id) || LaidLogs.IsPeeled(id)) return LaidLogs.ItemOf(id); // liegender Stamm: derselbe Gegenstand
        if (CarvedLogs.Is(id)) return CarvedLogs.ItemOf(id);
        if (Blazes.Is(id)) return BlockIds.Blaze; // an welcher Seite es brennt, sieht man in der Welt
        if (Hives.IsTop(id)) return BlockIds.MagazineHive; // die obere Hälfte hat keine eigene Form
        if (BerryBushes.KindOf(id) is { } kind) return BerryBushes.StageOf(id) == BushStage.Cutting ? BerryItems.CuttingOf(kind, BushTraits.None).Id : BerryItems.BerryOf(kind); // am Strauch zählt die Beere
        if (Content.SteelIds.Is(id) && Content.SteelIds.ItemOf(id) is var works && works != id) return works; // Puddelofen, Konverter, Kokille: heiß wie kalt
        if (Content.LeisureIds.Is(id) && Content.LeisureIds.ItemOf(id) is var fun && fun != id) return fun; // Springbrunnen, Eisfigur, Feuerrad: wie der Gegenstand
        if (Content.MusicIds.Is(id) && Content.MusicIds.ItemOf(id) is var music && music != id) return music; // Paket Music: jedes Feld zeigt das ganze Stück
        if (Content.KilnIds.Is(id) && Content.KilnIds.ItemOf(id) is var kiln && kiln != id) return kiln; // Öfen heiß wie kalt, obere Hälfte
        if (Content.HearthIds.Is(id) && Content.HearthIds.ItemOf(id) is var hearth && hearth != id) return hearth; // Kachelofen: in jeder Richtung, heiß wie kalt
        if (Content.PantryIds.Is(id) && Content.PantryIds.PageOf(id) is var gear && gear != id) return gear; // Paket Pantry
        if (Content.DyeingIds.Is(id) && Content.DyeingIds.ItemOf(id) is var dyes && dyes != id) return dyes; // Kessel, Haspel, Leine, Seidenvorhang
        if (Content.PreserveIds.Is(id) && Content.PreserveIds.ItemOf(id) is var kept && kept != id) return kept; // Kessel und Falzmaschine ebenso
        if (Content.PipeIds.Is(id) && Content.PipeIds.ItemOf(id) is var tube && tube != id) return tube; // Paket Pipeline
        if (Content.GameIds.Is(id) && Content.GameIds.ItemOf(id) is var game && game != id) return game; // Paket Games
        if (Content.RelicIds.IsShowpiece(id)) return Content.RelicIds.ItemOf(id); // Paket Relics
        if (Content.StudioIds.IsFiller(id)) return Content.StudioIds.Frame(0, 1); // die übrigen Felder eines großen Bilds
        if (!Is(id)) return 0;
        if (!BlockRegistry.Exists(id) || Models.LookOf(id) == ItemLook.Cube || BlockRegistry.IsLoose(id)) return id;
        var def = BlockRegistry.Get(id);
        ushort item = Built.Is(id) ? Built.ItemOf(id) : Help.Lexicon.ItemFor(id);
        bool fits = Is(item) && BlockRegistry.Get(item).ItemTile == def.ItemTile;
        if (fits && (BlockRegistry.Get(item).TableName == def.TableName || def.Render == RenderKind.Rotor || PowerNet.IsGear(id))) return item;
        ushort turned = Facings.Base(id);
        if (turned != id && Is(turned) && BlockRegistry.Get(turned).ItemTile == def.ItemTile && BlockRegistry.Get(turned).TableName == def.TableName) return Subject(turned);
        return fits && FirstOf[(def.TableName, def.ItemTile)] is var first && Is(first) ? first : id; // sonst eine eigene Form: Tropfsteine, Kakteen, junge Kürbisse
    }

    /// <summary>Der erste Block mit diesem Namen und Symbol: dieselbe Sache in der Richtung, in der sie im Rucksack steht.</summary>
    private static readonly Dictionary<(string Name, int Tile), ushort> FirstOf = BlockRegistry.All.Where(b => b is not null)
        .GroupBy(b => (b!.TableName, b.ItemTile)).ToDictionary(g => g.Key, g => g.Min(b => b!.Id));

    private static readonly System.Collections.Concurrent.ConcurrentDictionary<ushort, System.Lazy<byte[]>> Images = new();

    /// <summary>Das fertige Bild (<see cref="Render"/>), einmal gezeichnet und gepackt behalten: Es sind rund 7000, ungepackt 110 MB.</summary>
    public static byte[] Image(ushort itemId) => Packed.Unpack(Drawn(itemId), Size * Size * 4);

    private static byte[] Drawn(ushort itemId) => Images.GetOrAdd(itemId, id => new(() => Packed.Pack(Render(id)))).Value;

    /// <summary>Ist dieses Bild schon gezeichnet? Dann kostet <see cref="Image"/> nichts mehr.</summary>
    public static bool IsDrawn(ushort itemId) => Images.TryGetValue(itemId, out var image) && image.IsValueCreated;

    /// <summary>Zeichnet alle Bilder im Voraus (im Hintergrund), sonst stockte der erste Blick in den Rucksack.</summary>
    public static void Prepare()
    {
        foreach (var item in ItemCatalog.Listed)
            if (Is(item.Id)) Drawn(item.Id);
        foreach (var block in BlockRegistry.All)
            if (block is not null && Subject(block.Id) is not 0 and var seen) Drawn(seen); // nicht alles im Rucksack, aber beim Anschauen
    }

    /// <summary>Das Bild als RGBA, <see cref="Size"/> mal <see cref="Size"/>, der Hintergrund durchsichtig.</summary>
    public static byte[] Render(ushort itemId) => Render(itemId, ViewOf(itemId));

    /// <summary>Dasselbe Bild für ein glühendes Stück (<see cref="Hardening.Look"/>), nicht gemerkt.</summary>
    public static byte[] Render(ushort itemId, byte look) => Render(itemId, ViewOf(itemId), Models.Item(itemId, look));

    /// <summary>
    /// Wie weit das Ding vor dem Zeichnen um die Hochachse gedreht wird (45°: die Vorderseite genau zum Auge) und wie steil der Blick von oben kommt (Grad).
    /// <paramref name="Tip"/> kippt es vorher nach hinten (90: flach hingelegt, die Vorderseite oben), <paramref name="Roll"/> dreht das fertige Bild (negativ:
    /// im Uhrzeigersinn, Aufrechtes zeigt dann nach oben rechts).
    /// </summary>
    internal readonly record struct View(float Turn, float Pitch, float Roll = 0, float Tip = 0);

    /// <summary>
    /// Der Blick auf ein Ding: Blöcke und Klumpiges über Eck. Kleidung und Rüstung fast von vorn, sonst sähe man vor allem in den Halsausschnitt.
    /// Dünnes, das aufrecht steht (Fell, Feder, Blech, Klinge, Schild), zeigt seine Fläche, Flaches wie eine Gussform den Blick hinein, Langes
    /// (Stock, Knochen) liegt quer durchs Bild.
    /// </summary>
    internal static View ViewOf(ushort itemId)
    {
        itemId = HiveLooks.ItemOf(itemId);
        if (GunState.Has(itemId) || GunParts.Of(itemId) is not null) return new(45, 0); // schon richtig gedreht (Models.GunIcon)
        if (Decor.IsOnWall(itemId)) return new(32, 18); // hängt flach an der Wand: fast von vorn
        if (Content.Wardrobe.Info(itemId) is { Slot: Content.Wardrobe.EmblemSlot } pin) return pin.Cut == Content.GarbCut.Butterfly ? new(45, 76, Tip: 90) : new(40, 12); // Anstecker von vorn
        if (Content.Wardrobe.Info(itemId) is { Slot: Content.Wardrobe.WaistSlot }) return new(25, 28);
        if (Entities.Butterflies.SpeciesOf(itemId) is not null) return new(45, 76, Tip: 90); // ein Falter von oben, die Flügel ausgebreitet
        if (BigGates.Is(itemId)) return new(32, 18); // das Blatt fast von vorn, über Eck wäre ein hohes Tor nur ein Strich
        if (Content.GameIds.IsBoard(itemId)) return new(25, 56); // Spielbretter von oben, sonst sähe man vom Muster nichts
        if (BlockRegistry.Exists(itemId)) return new(0, 30);
        if (ArmorParts.Info(itemId) is { Form: ArmorForm.Crest, Stuff: not ArmorStuff.Bone }) return new(-45, 25); // der Kamm steht längs auf dem Helm
        if (ArmorParts.Info(itemId) is not null || ArmorParts.IsAssembled(itemId) || ItemRegistry.Armor(itemId) is not null) return new(25, 22);
        // Klingen und Köpfe aus Stein mit der Fläche zum Auge: Klinge, Spaten und Speer schräg wie die Werkzeugbilder, Beil und Hacke aufrecht
        int knapped = itemId >= ItemIds.FlintHead0 && itemId < ItemIds.FlintHead0 + 5 ? itemId - ItemIds.FlintHead0
            : itemId >= ItemIds.StoneHead0 && itemId < ItemIds.StoneHead0 + 5 ? itemId - ItemIds.StoneHead0 : -1;
        if (knapped >= 0) return (FlintHead)knapped is FlintHead.Axe or FlintHead.Hoe ? new(20, 15) : new(30, 15, Roll: -45);
        if (Boards.BlockOf(itemId) != 0) return new(90, 35, Tip: 90); // ein Brett liegt da, von links unten nach rechts oben
        if (ToolMaterials.Of(itemId) is { Part: MaterialPart.Plate } || itemId is ItemIds.StainlessSheet or ItemIds.BrassSheet) return new(0, 35, Tip: 90); // Bleche liegen flach
        if (Nails.Is(itemId)) return new(30, 20, Roll: -40); // Nägel und Bänder schräg, sonst stünden sie wie ein Gitter
        if (DeadWoodItems.IsFirewood(itemId)) return new(108, 28); // das Scheit mit dem Ende voran: Jahresringe unten links, Spaltfläche oben
        if (itemId == ItemIds.OakSeed) return new(45, 15); // die liegende Eichel von der Seite
        if (itemId is ItemIds.RawMeat or ItemIds.CookedMeat or ItemIds.RawBushmeat or ItemIds.CookedBushmeat or ItemIds.CuredBushmeat) return new(20, 45); // die Scheibe von schräg oben, mit ihrem Fettrand
        if (itemId == ItemIds.PineappleSlice) return new(20, 55); // von oben: alle drei Löcher
        if (Boards.BladeMetal(itemId) is not null) return new(45, 10, Roll: 40); // das lange Sägeblatt schräg, so ist es am größten
        // Schindeln, Dachziegel und Schieferplatten liegen, sie stehen nicht
        if (itemId is ItemIds.WoodShingle or ItemIds.SlatePlate || Content.DecoRoofIds.IsRoofTile(itemId)) return new(25, 40, Tip: 90);
        // Pfeilspitzen mit dem Blatt zum Auge, sonst wären sie nur Stäbchen
        if (ToolMaterials.Of(itemId) is { Part: MaterialPart.Arrowhead } || itemId is ItemIds.FlintArrowhead or ItemIds.StoneArrowhead) return new(40, 12);
        if (itemId is FieldItems.Drill or FieldItems.Reaper) return new(14, 26); // breit, aber mit einem Rad zum Auge
        var at = Models.IconBody(itemId).Positions;
        float Span(int axis)
        {
            float low = float.MaxValue, high = float.MinValue;
            for (int i = axis; i < at.Count; i += 3) (low, high) = (MathF.Min(low, at[i]), MathF.Max(high, at[i]));
            return high - low;
        }
        float w = Span(0), h = Span(1), d = Span(2);
        if (h < 0.3f * MathF.Min(w, d)) return new(20, 50);
        if (d < 0.35f * MathF.Min(w, h)) return new(32, 20);
        return w > 2 * MathF.Max(h, d) ? new(90, 30) : new(0, 30);
    }

    /// <summary>
    /// Das Bild eines bestimmten Stücks: eine Schusswaffe mit ihren Teilen, ein Schaft in seinem Holz, ein volles Rähmchen (<see cref="HeldLook"/>). Wird nicht behalten.
    /// </summary>
    public static byte[] Render(ItemStack s, GunBook? book) =>
        HiveLooks.IdOf(s) is var hive && HiveLooks.Is(hive) ? Render(hive, ViewOf(hive)) : Render(s.Id, ViewOf(s.Id), Models.GunIcon(s, book) ?? (Content.PreserveIds.IsFilled(s.Id) || Content.TinCups.IsFull(s) || Models.HerdbookItem(s) is not null || Models.WoodOf(s) > 0 || Content.Wardrobe.DyeOf(s) is not null || Clays.HueOf(s) != ClayHue.Plain && Clays.Carries(s.Id) ? Models.Item(s, book) : Models.IconBody(s.Id)));

    internal static byte[] Render(ushort itemId, View view) => Render(itemId, view, Models.IconBody(itemId));

    private static byte[] Render(ushort itemId, View view, MeshData mesh)
    {
        const int n = Size * Samples;
        var angles = Angles(view);
        var (sin, cos) = angles.Pitch;
        int count = mesh.VertexCount;
        var px = new float[count];
        var py = new float[count];
        var depth = new float[count];
        float x0 = float.MaxValue, x1 = float.MinValue, y0 = float.MaxValue, y1 = float.MinValue;
        for (int i = 0; i < count; i++)
        {
            var (x, y, z) = Turned(mesh.Positions[i * 3], mesh.Positions[i * 3 + 1], mesh.Positions[i * 3 + 2], angles);
            (px[i], py[i]) = Projected(x, y, z, angles);
            depth[i] = (x + z) * Cos45 * cos + y * sin; // größer ist näher am Auge
            (x0, x1, y0, y1) = (MathF.Min(x0, px[i]), MathF.Max(x1, px[i]), MathF.Min(y0, py[i]), MathF.Max(y1, py[i]));
        }
        float room = n - 2 * Margin * Samples, cube = room / CubeHigh, most = cube * (BlockRegistry.Exists(itemId) ? LargestZoom : LargestItemZoom);
        float scale = MathF.Min(room / MathF.Max(x1 - x0, y1 - y0), most);
        if (Models.SizedLike(itemId) is var like && like != itemId) scale = MathF.Min(scale, room / Spread(Models.IconBody(like), view)); // Klumpen: je besser das Erz, desto größer auch im Fach
        float midX = (x0 + x1) / 2, midY = (y0 + y1) / 2;
        for (int i = 0; i < count; i++) (px[i], py[i]) = (n / 2f + (px[i] - midX) * scale, n / 2f - (py[i] - midY) * scale);

        if (!Canvases.TryTake(out var canvas)) canvas = new Canvas(n);
        var (near, color, pane, paneTile) = (canvas.Near, canvas.Color, canvas.Pane, canvas.PaneTile);
        System.Array.Fill(near, float.MinValue);
        System.Array.Clear(color);
        System.Array.Clear(pane);
        var tiles = new Dictionary<int, byte[]>();
        foreach (bool glass in (bool[])[false, true])
            for (int t = 0; t < mesh.Indices.Count; t += 3)
            {
                int a = mesh.Indices[t], b = mesh.Indices[t + 1], c = mesh.Indices[t + 2], tile = (int)mesh.Layers[a];
                if (Glazing.IsGlassTile(tile) != glass) continue;
                float area = (px[b] - px[a]) * (py[c] - py[a]) - (px[c] - px[a]) * (py[b] - py[a]);
                if (MathF.Abs(area) < 1e-4f) continue; // von der Kante gesehen
                if (!tiles.TryGetValue(tile, out var rgba)) tiles[tile] = rgba = TextureAtlas.BuildTileRgba(tile);
                var (nx, ny, nz) = Turned(mesh.Normals[a * 3], mesh.Normals[a * 3 + 1], mesh.Normals[a * 3 + 2], angles);
                float light = Models.TileGlows(tile) || tile == BlockRegistry.TileLampFlame ? 1.15f : LightOn(nx, ny, nz);
                int fromX = System.Math.Max(0, (int)MathF.Min(px[a], MathF.Min(px[b], px[c]))), toX = System.Math.Min(n - 1, (int)MathF.Max(px[a], MathF.Max(px[b], px[c])));
                int fromY = System.Math.Max(0, (int)MathF.Min(py[a], MathF.Min(py[b], py[c]))), toY = System.Math.Min(n - 1, (int)MathF.Max(py[a], MathF.Max(py[b], py[c])));
                for (int y = fromY; y <= toY; y++)
                for (int x = fromX; x <= toX; x++)
                {
                    float sx = x + 0.5f, sy = y + 0.5f;
                    float wb = ((sx - px[a]) * (py[c] - py[a]) - (px[c] - px[a]) * (sy - py[a])) / area;
                    float wc = ((px[b] - px[a]) * (sy - py[a]) - (sx - px[a]) * (py[b] - py[a])) / area;
                    float wa = 1 - wb - wc;
                    if (wa < -1e-4f || wb < -1e-4f || wc < -1e-4f) continue;
                    int at = y * n + x;
                    float d = depth[a] * wa + depth[b] * wb + depth[c] * wc;
                    if (d <= near[at]) continue;
                    if (glass)
                    {
                        (near[at], pane[at], paneTile[at]) = (d, light, tile);
                        continue;
                    }
                    float u = mesh.Uvs[a * 2] * wa + mesh.Uvs[b * 2] * wb + mesh.Uvs[c * 2] * wc;
                    float v = mesh.Uvs[a * 2 + 1] * wa + mesh.Uvs[b * 2 + 1] * wb + mesh.Uvs[c * 2 + 1] * wc;
                    int s = (Texel(v) * TextureAtlas.TileSize + Texel(u)) * 4;
                    if (rgba[s + 3] < 128) continue; // Lücke im Laub
                    near[at] = d;
                    for (int k = 0; k < 3; k++) color[at * 4 + k] = rgba[s + k] * light;
                    if (a < mesh.Covers.Count && mesh.Covers[a] is > 0 and var over) // geschnitzter Stamm: das Muster liegt darüber
                    {
                        if (!tiles.TryGetValue((int)over, out var laid)) tiles[(int)over] = laid = ChunkMesher.CoverImage((int)over);
                        for (int k = 0; k < 3; k++) color[at * 4 + k] += (laid[s + k] * light - color[at * 4 + k]) * laid[s + 3] / 255;
                    }
                    color[at * 4 + 3] = 1;
                }
            }
        for (int at = 0; at < pane.Length; at++)
        {
            if (pane[at] <= 0) continue;
            // Echtes Glas sähe man auf dem dunklen Fach nicht: hier mit Farbe und einem schrägen Glanz
            var (r, g, b, _) = TextureAtlas.GlassInIcon(Content.DecoPack.IsGlazeGlassTile(paneTile[at]) || Content.HandcraftPack.IsGlassTile(paneTile[at]) || Content.GlassworksTiles.IsGlass(paneTile[at]) ? paneTile[at] : -1, at % n / Samples / 2, at / n / Samples / 2);
            float share = color[at * 4 + 3] > 0 ? 0.35f : 0.75f;
            color[at * 4] = color[at * 4] * (1 - share) + r * share * pane[at];
            color[at * 4 + 1] = color[at * 4 + 1] * (1 - share) + g * share * pane[at];
            color[at * 4 + 2] = color[at * 4 + 2] * (1 - share) + b * share * pane[at];
            color[at * 4 + 3] += (1 - color[at * 4 + 3]) * share;
        }
        var image = Shrink(color, n, Models.LookOf(itemId) == ItemLook.Cube ? (78, 0.6f) : (100, 0.7f));
        if (Canvases.Count < 2) Canvases.Add(canvas);
        return image;
    }

    /// <summary>Zeichenflächen für das nächste Bild: Zusammen sind sie ein Megabyte groß, für jedes der 7000 Bilder neue hielten die Speicherbereinigung auf Trab.</summary>
    private static readonly System.Collections.Concurrent.ConcurrentBag<Canvas> Canvases = [];

    private sealed class Canvas(int n)
    {
        public readonly float[] Near = new float[n * n], Color = new float[n * n * 4];
        /// <summary>Licht auf der vordersten Scheibe, 0 ohne Glas davor.</summary>
        public readonly float[] Pane = new float[n * n];
        /// <summary>Und ihre Kachel, für die Farbe; gilt nur, wo <see cref="Pane"/> nicht 0 ist.</summary>
        public readonly int[] PaneTile = new int[n * n];
    }

    /// <summary>Breite oder Höhe eines Körpers im Bild (Blöcke), was größer ist.</summary>
    private static float Spread(MeshData mesh, View view)
    {
        var angles = Angles(view);
        float x0 = float.MaxValue, x1 = float.MinValue, y0 = float.MaxValue, y1 = float.MinValue;
        for (int i = 0; i < mesh.VertexCount; i++)
        {
            var (x, y, z) = Turned(mesh.Positions[i * 3], mesh.Positions[i * 3 + 1], mesh.Positions[i * 3 + 2], angles);
            var (px, py) = Projected(x, y, z, angles);
            (x0, x1, y0, y1) = (MathF.Min(x0, px), MathF.Max(x1, px), MathF.Min(y0, py), MathF.Max(y1, py));
        }
        return MathF.Max(x1 - x0, y1 - y0);
    }

    /// <summary>Sinus und Kosinus der Winkel eines Blicks.</summary>
    private static ((float Sin, float Cos) Turn, (float Sin, float Cos) Pitch, (float Sin, float Cos) Roll, (float Sin, float Cos) Tip) Angles(View v) =>
        (MathF.SinCos(v.Turn * MathF.PI / 180), MathF.SinCos(v.Pitch * MathF.PI / 180), MathF.SinCos(v.Roll * MathF.PI / 180), MathF.SinCos(v.Tip * MathF.PI / 180));

    /// <summary>Wohin ein Punkt oder eine Richtung des Körpers für diesen Blick rückt: erst gekippt, dann um die Hochachse gedreht.</summary>
    private static (float X, float Y, float Z) Turned(float x, float y, float z, ((float Sin, float Cos) Turn, (float Sin, float Cos) Pitch, (float Sin, float Cos) Roll, (float Sin, float Cos) Tip) a)
    {
        (y, z) = (y * a.Tip.Cos + z * a.Tip.Sin, z * a.Tip.Cos - y * a.Tip.Sin);
        return (x * a.Turn.Cos + z * a.Turn.Sin, y, z * a.Turn.Cos - x * a.Turn.Sin);
    }

    /// <summary>Wo ein gedrehter Punkt im Bild liegt (y nach oben).</summary>
    private static (float X, float Y) Projected(float x, float y, float z, ((float Sin, float Cos) Turn, (float Sin, float Cos) Pitch, (float Sin, float Cos) Roll, (float Sin, float Cos) Tip) a)
    {
        float right = (x - z) * Cos45, up = y * a.Pitch.Cos - (x + z) * Cos45 * a.Pitch.Sin;
        return (right * a.Roll.Cos - up * a.Roll.Sin, right * a.Roll.Sin + up * a.Roll.Cos);
    }

    private static int Texel(float at) => (int)MathF.Floor((at - MathF.Floor(at)) * TextureAtlas.TileSize) % TextureAtlas.TileSize;

    /// <summary>Licht auf einer Fläche; von hinten gesehene (das Innere von Laub) zählen wie ihre Vorderseite.</summary>
    private static float LightOn(float x, float y, float z)
    {
        if ((x + z) * Cos45 * Cos30 + y * Sin30 < 0) (x, y, z) = (-x, -y, -z);
        return x * x * Right + z * z * Left + y * y * (y > 0 ? Top : Bottom);
    }

    /// <summary>Fasst die Proben zu Bildpunkten zusammen. Dunkles wird aufgehellt, sonst verschwände es auf den dunklen Fächern.</summary>
    private static byte[] Shrink(float[] color, int n, (float Until, float Share) dark)
    {
        double sum = 0, seen = 0;
        for (int i = 0; i < n * n; i++)
        {
            sum += color[i * 4] + color[i * 4 + 1] + color[i * 4 + 2];
            seen += color[i * 4 + 3];
        }
        float lift = seen > 0 ? MathF.Max(0, dark.Until - (float)(sum / 3 / seen)) * dark.Share : 0;
        var data = new byte[Size * Size * 4];
        for (int y = 0; y < Size; y++)
        for (int x = 0; x < Size; x++)
        {
            float r = 0, g = 0, b = 0, a = 0;
            for (int sy = 0; sy < Samples; sy++)
            for (int sx = 0; sx < Samples; sx++)
            {
                int s = ((y * Samples + sy) * n + x * Samples + sx) * 4;
                r += color[s]; g += color[s + 1]; b += color[s + 2]; a += color[s + 3];
            }
            if (a <= 0) continue;
            int o = (y * Size + x) * 4;
            data[o] = Channel(r / a + lift); data[o + 1] = Channel(g / a + lift); data[o + 2] = Channel(b / a + lift);
            data[o + 3] = Channel(a / (Samples * Samples) * 255);
        }
        return data;
    }

    private static byte Channel(float v) => (byte)System.Math.Clamp(v + 0.5f, 0, 255);
}
