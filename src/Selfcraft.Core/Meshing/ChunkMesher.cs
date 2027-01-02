using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>Dreiecksdaten einer Fläche, fertig zum Hochladen auf die Grafikkarte.</summary>
public sealed class MeshData
{
    public readonly List<float> Positions = new();   // x, y, z
    public readonly List<float> Normals = new();     // x, y, z
    public readonly List<float> Uvs = new();         // u, v innerhalb der Kachel (0..1)
    public readonly List<float> Layers = new();      // Nummer der Kachel (den Texturstapel dazu wählt der Shader, TileStacks)
    public readonly List<float> Tints = new();       // 1 = färbt sich mit der Jahreszeit
    public readonly List<float> Shades = new();      // Seiten- und Eckenschatten 0..1
    public readonly List<float> SkyLight = new();    // Himmelslicht 0..1 (wird mit der Tageshelligkeit verrechnet)
    public readonly List<float> BlockLight = new();  // Licht von Fackeln 0..1
    public readonly List<float> Cool = new();        // Anteil kühlen Lichts daran 0..1 (Leuchtpilze, Glühwürmchen); darf kürzer sein, meist leer
    public readonly List<float> Steady = new();      // Anteil elektrischen Lichts daran 0..1 (brennt ruhig, Feuer flackert); darf kürzer sein, meist leer
    public readonly List<float> Stain = new();       // Färbung des Himmelslichts durch Fenster: −1 grünlich bis 1 gelblich; darf kürzer sein, meist leer
    public readonly List<float> Wind = new();        // Grafik-Plan, Teil 4: wie stark die Ecke im Wind schwingt (0 fest); darf kürzer sein
    public readonly List<float> Covers = new();      // Erz: Kachel, die durchsichtig über der eigentlichen liegt (Minerals.Cover), 0 keine; darf kürzer sein, meist leer
    public readonly List<int> Indices = new();

    public int VertexCount => Positions.Count / 3;

    // Wasser für sich: Aus einem gemeinsamen Vorrat nahm mit der Zeit jedes Netz einmal das Land auf, und alle hielten so viel Platz wie das größte
    private static readonly System.Collections.Concurrent.ConcurrentBag<MeshData> Spare = new(), SpareLiquid = new();
    private bool _liquid;

    /// <summary>Ein leeres Netz, dessen Listen vom letzten Mal schon groß genug sind: Wachsende Listen waren der größte Teil des Speichers, der beim Netzbau anfiel.</summary>
    /// <param name="liquid">Für Wasser; das sind wenige Ecken.</param>
    internal static MeshData Rent(bool liquid = false) => (liquid ? SpareLiquid : Spare).TryTake(out var m) ? m : new MeshData { _liquid = liquid };

    /// <summary>Für Prüfungen: wie viele Netze bereitliegen.</summary>
    public static (int Land, int Liquid) SpareForTest => (Spare.Count, SpareLiquid.Count);

    /// <summary>Gibt den Vorrat her, wenn keine Welt mehr offen ist.</summary>
    public static void DropSpare()
    {
        Spare.Clear();
        SpareLiquid.Clear();
    }

    /// <summary>So viele Netze entstehen höchstens zugleich; mehr aufzuheben, kostet nur Speicher.</summary>
    public static readonly int MostSpare = System.Math.Clamp(System.Environment.ProcessorCount / 3, 4, 10);

    /// <summary>
    /// Ein ungewöhnlich großes Netz (Ecken) wird nicht aufgehoben, es hielte seinen Platz für immer. Die Listen wachsen in Verdoppelungen,
    /// darum erst oberhalb von viermal so vielen Zahlen: Bis dahin reicht der Platz für ein Netz mit so vielen Ecken. Vorher fielen schon
    /// Netze ab 87 000 Ecken heraus, und das nächste Netz wuchs wieder von null (beim Fliegen der größte Teil des Speichers).
    /// </summary>
    private const int TooBig = 150_000;

    /// <summary>Gibt ein Netz zurück, das niemand mehr liest.</summary>
    public void Recycle()
    {
        var spare = _liquid ? SpareLiquid : Spare;
        if (spare.Count >= MostSpare || Positions.Capacity > TooBig * 4) return;
        foreach (var list in (ReadOnlySpan<List<float>>)[Positions, Normals, Uvs, Layers, Tints, Shades, SkyLight, BlockLight, Cool, Steady, Stain, Wind, Covers]) list.Clear();
        Indices.Clear();
        spare.Add(this);
    }
    /// <summary>Gibt den Platz frei, den die Listen auf Vorrat haben: für Netze, die für immer bleiben.</summary>
    internal void Trim()
    {
        foreach (var list in (ReadOnlySpan<List<float>>)[Positions, Normals, Uvs, Layers, Tints, Shades, SkyLight, BlockLight, Cool, Steady, Stain, Wind, Covers]) list.TrimExcess();
        Indices.TrimExcess();
    }

    public bool IsEmpty => Indices.Count == 0;

    /// <summary>
    /// Trennt Glas und Kristall (<see cref="Glazing.IsClearTile"/>) vom Rest: Es wird durchsichtig gezeichnet, nach allem anderen und mit eigenem
    /// Material. Ohne Glas kommt dasselbe Netz zurück. Jede Fläche hat ihre eigenen Ecken, darum entscheidet die erste Ecke des Dreiecks.
    /// </summary>
    public (MeshData Solid, MeshData Glass) SplitGlass()
    {
        bool any = false;
        foreach (float layer in Layers)
            if (Glazing.IsClearTile((int)layer)) { any = true; break; }
        return any ? (Part(glass: false), Part(glass: true)) : (this, new MeshData());
    }

    private MeshData Part(bool glass)
    {
        var part = new MeshData();
        var at = new int[VertexCount];
        for (int i = 0; i < at.Length; i++)
        {
            if (Glazing.IsClearTile((int)Layers[i]) != glass) { at[i] = -1; continue; }
            int n = at[i] = part.VertexCount;
            for (int k = 0; k < 3; k++) { part.Positions.Add(Positions[i * 3 + k]); part.Normals.Add(Normals[i * 3 + k]); }
            part.Uvs.Add(Uvs[i * 2]);
            part.Uvs.Add(Uvs[i * 2 + 1]);
            part.Layers.Add(Layers[i]);
            part.Tints.Add(Tints[i]);
            part.Shades.Add(Shades[i]);
            part.SkyLight.Add(SkyLight[i]);
            part.BlockLight.Add(BlockLight[i]);
            Share(Cool, part.Cool, i, n);
            Share(Steady, part.Steady, i, n);
            Share(Stain, part.Stain, i, n);
            Share(Wind, part.Wind, i, n);
            Share(Covers, part.Covers, i, n);
        }
        for (int i = 0; i < Indices.Count; i += 3)
            if (at[Indices[i]] >= 0)
                for (int k = 0; k < 3; k++) part.Indices.Add(at[Indices[i + k]]);
        return part;
    }

    /// <summary>Listen, die kürzer sein dürfen als die Ecken: nur auffüllen, wenn dort etwas steht.</summary>
    private static void Share(List<float> from, List<float> to, int i, int n)
    {
        if (i >= from.Count || from[i] == 0) return;
        while (to.Count < n) to.Add(0);
        to.Add(from[i]);
    }
}

public sealed class ChunkMeshResult
{
    public required ChunkPos Pos { get; init; }
    public required MeshData Opaque { get; init; }
    public required MeshData Liquid { get; init; }

    /// <summary>Durchsichtiges Glas, aus <see cref="Opaque"/> herausgenommen.</summary>
    public MeshData Glass { get; init; } = new();

    /// <summary>Das Licht, mit dem gebaut wurde; null, wenn keines gebraucht wurde.</summary>
    public LightRegion? Light { get; init; }

    public bool IsEmpty => Opaque.IsEmpty && Liquid.IsEmpty && Glass.IsEmpty;
}

/// <summary>
/// Baut aus einem Chunk die sichtbaren Flächen samt Licht. Arbeitet auf einer Kopie der Umgebung
/// (Chunk plus 16 Blöcke Rand, siehe <see cref="LightRegion"/>), damit es ohne Sperren auf einem Hintergrund-Thread laufen kann.
/// </summary>
public static partial class ChunkMesher
{
    private const int S = WorldConstants.ChunkSize;
    private const int Off = LightRegion.Margin + 1;   // 16: Rand des Ausschnitts um den Chunk
    private const int R = S + 2 * Off;                // 64: Kantenlänge des Ausschnitts

    /// <summary>Kopiert die Umgebung und baut die Flächen. Fehlende Chunks zählen als Luft.</summary>
    public static ChunkMeshResult Build(IChunkSource source, ChunkPos pos) => Build(pos, Region(source, pos), source);

    /// <summary>Kopie der Umgebung: Was sich danach in der Welt ändert, sieht dieser Bau nicht mehr.</summary>
    public static LightRegion Region(IChunkSource source, ChunkPos pos)
    {
        var o = pos.Origin;
        return LightRegion.Copy(source, o.X - Off, o.Y - Off, o.Z - Off, R, R, R);
    }

    // Flächen: Normale, vier Ecken gegen den Uhrzeigersinn von außen, Helligkeit der Seite.
    internal static readonly (int Nx, int Ny, int Nz, int[] Corners, float Shade)[] Faces =
    [
        (0, 1, 0, [0, 1, 0, 0, 1, 1, 1, 1, 1, 1, 1, 0], 1.00f),  // oben
        (0, -1, 0, [0, 0, 0, 1, 0, 0, 1, 0, 1, 0, 0, 1], 0.55f), // unten
        (1, 0, 0, [1, 0, 0, 1, 1, 0, 1, 1, 1, 1, 0, 1], 0.80f),  // +X
        (-1, 0, 0, [0, 0, 0, 0, 0, 1, 0, 1, 1, 0, 1, 0], 0.80f), // -X
        (0, 0, 1, [0, 0, 1, 1, 0, 1, 1, 1, 1, 0, 1, 1], 0.70f),  // +Z
        (0, 0, -1, [0, 0, 0, 0, 1, 0, 1, 1, 0, 1, 0, 0], 0.70f), // -Z
    ];

    /// <summary>Teil 40: Normale bewachsener Stufenseiten (nach außen, nach oben; Länge 1) und ihr Seitenschatten.</summary>
    public const float BankNormalOut = 0.6f, BankNormalUp = 0.8f, BankShade = 0.92f;

    // Teil 14: Eckschatten tiefer (vorher 0,45 | 0,65 | 0,82 | 1)
    internal static readonly float[] AoLevels = [0.34f, 0.58f, 0.8f, 1.0f];

    /// <summary>Teil 36: Ist diese Seite Teil einer zweiblockhohen Grasstufe (davor zwei tiefer Gras)?</summary>
    private static bool GrassStepOfTwo(LightRegion region, ushort id, int x, int y, int z, int nx, int nz)
    {
        var b = region.Blocks;
        if (BlockIds.IsSward(id))
            return !BlockRegistry.Get(b[I(x + nx, y - 1, z + nz)]).Opaque && BlockIds.IsSward(b[I(x + nx, y - 2, z + nz)]);
        return Soil.IsDirt(id) && BlockIds.IsSward(b[I(x, y + 1, z)]) && BlockIds.IsSward(b[I(x + nx, y - 1, z + nz)]);
    }

    private static int I(int x, int y, int z) => ((y + Off) * R + (z + Off)) * R + (x + Off);

    /// <param name="stage">
    /// Wie genau: <see cref="StageNear"/> alles, <see cref="StageFar"/> ohne Kleinkram und ohne Bewuchs in tiefem Wasser, hohes Gras als zwei Flächen statt vieler Halme, Pilze aus höchstens drei Quadern,
    /// Laub ohne seine inneren Seiten, <see cref="StageHorizon"/> nur noch Boden, Kronen und Gebautes, gleiche Seiten zusammengefasst (ChunkMesher.Horizon.cs).
    /// </param>
    public static ChunkMeshResult Build(ChunkPos pos, LightRegion region, IChunkSource source, int stage = StageNear)
    {
        bool far = stage >= StageFar;
        var sides = stage >= StageHorizon ? Sides.Rent() : null;
        var opaque = MeshData.Rent();
        var liquid = MeshData.Rent(liquid: true);
        var result = new ChunkMeshResult { Pos = pos, Opaque = opaque, Liquid = liquid, Light = region };
        var blocks = region.Blocks;
        var shapes = source.GetChunk(pos)?.Shapes; // Umbau Schritt 7: Formen der gemeißelten Blöcke
        var wet = source.GetChunk(pos)?.Wet;       // Teil 4: Wasser in ihnen
        var overlays = stage >= StageHorizon ? null : source.GetChunk(pos)?.AllOverlays; // Auflagen auf Blockflächen (ChunkMesher.Overlays.cs)
        var climate = source.GetChunk(pos)?.Climate; // Grafik-Plan, Teil 4: Klima je Säule für Gras und Laub

        var tides = pos.Y == WorldConstants.SeaLevel / S ? TideCorners.In(climate) : TideCorners.None; // Ebbe und Flut (ChunkMesher.Tides.cs)

        // Ohne sichtbare Fläche (Luft über dem Land, Stein tief unten) braucht es kein Licht.
        if (!HasVisibleFace(blocks)) return new ChunkMeshResult { Pos = pos, Opaque = opaque, Liquid = liquid };
        region.ComputeLight(source, tones: true);
        Span<(float Code, float Pace)> stream = stackalloc (float, float)[4]; // Flusswasser: Strömung an den vier oberen Ecken

        for (int y = 0; y < S; y++)
        for (int z = 0; z < S; z++)
        for (int x = 0; x < S; x++)
        {
            ushort id = blocks[I(x, y, z)];
            if (id == BlockIds.Air) continue;
            var def = BlockRegistry.Get(id);
            if (far && TooSmallFar(id, def)) continue;
            if (sides is not null && TooSmallForHorizon(id, def, blocks[I(x, y - 1, z)])) continue;
            int firstOpaque = opaque.VertexCount, firstLiquid = liquid.VertexCount, firstFringe = -1, firstFace = firstOpaque;
            Decorate(opaque, firstOpaque, def, x, y, z, climate, build: false, pos);
            switch (def.Render)
            {
                case RenderKind.Opaque:
                    if (Masonry.IsTimber(id)) // Fachwerk: Balken und Gefach (ChunkMesher.Masonry.cs)
                    {
                        AddTimber(opaque, region, x, y, z, def, pos);
                        break;
                    }
                    if (sides is null && Content.TimberworkPack.IsCorner(id)) // Eckstämme mit überstehenden Enden (Models.BuildBlocks.cs)
                    {
                        Models.Emit(opaque, Models.Block(id)!, x, y, z, ModelLight(region, x, y, z));
                        break;
                    }
                    // Öfen: Türen, Abstich und Herde als eigenes Modell mit Vertiefungen; Mauern eines Ofens tragen Sockel, Anker und Krone
                    if (Models.IsOvenFront(id) || Models.IsOvenMasonry(id))
                    {
                        var near = Near(blocks, x, y, z);
                        if (Models.OvenFacade(id, near) is { } front)
                        {
                            Models.Emit(opaque, front, x, y, z, ModelLight(region, x, y, z));
                            break;
                        }
                        if (Models.OvenDressing(id, near) is { } dress) Models.Emit(opaque, dress, x, y, z, ModelLight(region, x, y, z));
                    }
                    firstFace = opaque.VertexCount;
                    for (int f = 0; f < 6; f++)
                    {
                        var face = Faces[f];
                        int next = I(x + face.Nx, y + face.Ny, z + face.Nz);
                        if (Hidden(region, next, f)) continue; // Teil 6: Laub hat Lücken
                        if (f == 0 && sides is null && SnowLayers.Is(blocks[next]) && BlockRegistry.Hides(id)) continue; // unter dem Schnee sieht man die Oberseite nie
                        if (sides is not null)
                        {
                            if (!BlockRegistry.IsOpaque(blocks[next])) AddFace(opaque, region, x, y, z, f, def, liquidTop: false, pos: pos, climate: climate, sides: sides);
                            continue;
                        }
                        if (far && def.Material == BlockMaterial.Leaves && BlockRegistry.Get(blocks[next]).Material == BlockMaterial.Leaves) continue;
                        AddFace(opaque, region, x, y, z, f, def, liquidTop: false, pos: pos, climate: climate, far: far);
                    }
                    if (sides is null && def.Material == BlockMaterial.Leaves) AddLeafTufts(opaque, region, x, y, z, def, pos, far);
                    if (sides is null && !far && Content.TrophyIds.IsHay(def.Id)) AddHayDressing(opaque, region, x, y, z, def.Id, pos); // Paket Deko
                    if (!far && def.TileTop == BlockRegistry.TileGrassTop)
                    {
                        firstFringe = opaque.VertexCount;
                        AddGrassFringe(opaque, region, x, y, z, pos);
                    }
                    break;
                case RenderKind.Liquid:
                {
                    // Oberfläche je nach Stufe tiefer; liegt Wasser darüber (fallendes Wasser), bleibt der Block voll.
                    // Wasser-Ecken: jede Ecke der Oberfläche liegt auf der mittleren Höhe der Säulen um sie herum, damit Nachbarn
                    // nahtlos ineinander übergehen (vorher war jeder Block eben, und zwischen verschieden hohen blieb ein Spalt).
                    bool covered = BlockRegistry.IsLiquid(blocks[I(x, y + 1, z)]) || region.Soaked(I(x, y + 1, z), brim: false);
                    var tops = covered ? (1f, 1f, 1f, 1f) : LiquidCorners(blocks, x, y, z);
                    float flow = FlowCode(blocks, x, y, z, id, covered);
                    bool river = !covered && RiverCorners(blocks, x, y, z, id, stream);
                    if (!far && BlockIds.RiverWater <= id && id < BlockIds.RiverWaterEnd) AddRiverEdge(opaque, region, x, y, z, id, pos); // Wurzeln am Ufer
                    bool falling = covered || BlockRegistry.IsFlowingWater(id) || Streams.Is(id);
                    // Der Fuß eines Falls schäumt: unten an seinen Seiten, wo kein fallendes Wasser mehr folgt, und auf der Fläche, in die er stürzt
                    ushort under = blocks[I(x, y - 1, z)];
                    bool foot = covered && !(BlockRegistry.IsLiquid(under) && !BlockRegistry.IsStillWater(under) && !Streams.Is(under));
                    bool tidal = !tides.Still && !river && IsTidal(blocks, x, y, z, id, pos.Y * S + y);
                    bool splash = !covered && !river && !tidal && (tops.Item1 >= 1 || tops.Item2 >= 1 || tops.Item3 >= 1 || tops.Item4 >= 1);
                    for (int f = 0; f < 6; f++)
                    {
                        var face = Faces[f];
                        ushort n = blocks[I(x + face.Nx, y + face.Ny, z + face.Nz)];
                        if (BlockRegistry.IsLiquid(n) || Hidden(region, I(x + face.Nx, y + face.Ny, z + face.Nz), f)) // Teil 6: hinter Laub mit Lücken das Wasser zeichnen
                        {
                            if (tidal && f == 0 && !BlockRegistry.IsLiquid(n)) AddHiddenTop(liquid, region, x, y, z, pos, tides);
                            continue;
                        }
                        if (region.Soaked(I(x + face.Nx, y + face.Ny, z + face.Nz), brim: face.Ny == 0)) continue; // dort geht das Wasser weiter
                        if (BlockIds.IsRounded(n)) continue; // Wildnis: das Wasser reicht bis an den gerundeten Wurzelballen (AddRounded)
                        int first = liquid.VertexCount;
                        AddFace(liquid, region, x, y, z, f, Angling.InWater(id) || Waterlife.Is(id) ? BlockRegistry.Get(BlockIds.Water) : def, liquidTop: false, pos: pos, tops: tops);
                        // Grafik-Plan, Teil 3: Strömung statt Jahreszeit-Färbung (Wasser färbt sich nicht)
                        float code = face.Ny > 0 ? flow : face.Ny == 0 && falling ? FlowFalling : 0;
                        for (int i = first; i < liquid.VertexCount; i++) liquid.Tints[i] = code;
                        if (foot && face.Ny == 0 && falling)
                            for (int c = 0; c < 4; c++)
                                if (face.Corners[c * 3 + 1] == 0) liquid.Tints[first + c] = FlowFalling + 1;
                        if (splash && face.Ny > 0)
                            for (int c = 0; c < 4; c++)
                                (liquid.Tints[first + c], liquid.Shades[first + c]) = (SplashCode + code, (face.Corners[c * 3], face.Corners[c * 3 + 2]) switch
                                {
                                    (0, 0) => tops.Item1, (0, _) => tops.Item2, (_, 0) => tops.Item3, _ => tops.Item4,
                                } >= 1 ? 1 : 0);
                        if (river && face.Ny > 0)
                            for (int c = 0; c < 4; c++)
                                (liquid.Tints[first + c], liquid.Shades[first + c]) = stream[face.Corners[c * 3] * 2 + face.Corners[c * 3 + 2]];
                        if (tidal) MarkTide(liquid, first, tides);
                    }
                    if (tidal && !far && BlockRegistry.IsOpaque(blocks[I(x, y - 1, z)])) AddFilm(liquid, region, x, y, z, pos, tides);
                    if (IceFloes.Is(id)) AddFloes(opaque, region, x, y, z, id, pos);
                    break;
                }
                case RenderKind.Plant when BlockIds.IsMushroom(id): // Pilze als Körper (Models.Mushrooms.cs), je Stelle abgewandelt
                    Models.EmitMushroom(opaque, id, (int)(Gen.Hashing.Hash(0xd5, pos.X * S + x, pos.Y * S + y, pos.Z * S + z) % Models.MushroomPatches), x, y, z, ModelLight(region, x, y, z), far);
                    break;
                case RenderKind.Plant when BerryBushes.Is(id):
                    AddBush(opaque, region, x, y, z, id, pos, far);
                    break;
                case RenderKind.Plant:
                    AddPlant(opaque, region, x, y, z, def, pos, far);
                    break;
                case RenderKind.Torch:
                    Models.Emit(opaque, Models.Torch(def.Id), x, y, z, ModelLight(region, x, y, z));
                    break;
                case RenderKind.Pebble:
                    // lose Funde: je Stelle ein anderer kleiner Haufen
                    Models.Emit(opaque, Models.Loose(id, (int)(Gen.Hashing.Hash(0x10053, pos.X * S + x, pos.Y * S + y, pos.Z * S + z) % Models.LooseVariants)), x, y, z,
                        ModelLight(region, x, y, z));
                    break;
                case RenderKind.Lava:
                    AddLava(opaque, blocks, x, y, z, id, def);
                    break;
                case RenderKind.Box:
                    AddBox(opaque, region, x, y, z, def);
                    break;
                case RenderKind.Pipe or RenderKind.Model when Shapes.Is(id) && !Shapes.IsGlassSlab(id): // Bauteile: Kacheln, Schatten und Licht wie volle Blöcke
                    if (Shapes.IsChimney(id)) AddChimney(opaque, region, x, y, z, id, pos);
                    else AddShape(opaque, region, x, y, z, id, pos);
                    break;
                case RenderKind.Pipe:
                {
                    // Alles bewegt sich, Teil 8: Rohre, Leitungen und Zäune als Modell nach ihren Nachbarn, grober Zaun und Steinzaun je Stelle etwas anders
                    // (kein Lambda hier: Es fängt die Schleifenzähler ein, und dann entsteht für jeden Block eine Hülle, auch für die übersprungenen)
                    int mask = Models.ConnectMask(id, Near(blocks, x, y, z)) | Fences.LookAt(id, pos.X * S + x, pos.Y * S + y, pos.Z * S + z);
                    if (Roofs.Is(id)) // Dächer: Flächen auf Gehrung statt Quader (Models.Roofs.cs)
                    {
                        Models.EmitRoof(opaque, id, mask, x, y, z, RoofLight(region, x, y, z));
                        break;
                    }
                    Models.Emit(opaque, Models.Connected(id, mask), x, y, z, ModelLight(region, x, y, z));
                    if (Draft.IsWetFlume(id)) AddFlumeWater(liquid, region, x, y, z, id, mask); // Schöpfrad: Wasser in der Holzrinne
                    if (Content.EpochWindows.IsMembrane(id)) ShineMembranes(opaque, firstOpaque, region, x, y, z); // ChunkMesher.Windows.cs
                    if (Glazing.IsSlope(id)) Models.EmitGable(opaque, id, mask, x, y, z, ModelLight(region, x, y, z));
                    break;
                }
                case RenderKind.Chiseled:
                    AddChiseled(opaque, region, blocks, shapes, x, y, z, id, pos);
                    if (wet is not null && wet.TryGetValue(Chunk.Index(x, y, z), out byte level))
                        AddChiseledWater(liquid, region, blocks, shapes, x, y, z, level);
                    break;
                case RenderKind.Model when BlockIds.IsCrystal(id): // Grafik-Plan, Teil 33: Gruppe je Stelle abgewandelt
                {
                    int variant = (int)(Gen.Hashing.Hash(0xc7, pos.X * S + x, pos.Y * S + y, pos.Z * S + z) % Models.CrystalVariants);
                    Models.Emit(opaque, Models.Crystal(id, variant), x, y, z, ModelLight(region, x, y, z));
                    break;
                }
                case RenderKind.Model when Content.FloraIds.Variants(id) is > 1 and var many: // Paket Flora: je Stelle abgewandelt
                    if (Models.Flora(id, (int)(Gen.Hashing.Hash(0xf10a, pos.X * S + x, pos.Y * S + y, pos.Z * S + z) % (ulong)many),
                            end: Content.FloraIds.IsWildVine(id) && blocks[I(x, y - 1, z)] != id) is { } flora)
                        Models.Emit(opaque, flora, x, y, z, ModelLight(region, x, y, z));
                    break;
                case RenderKind.Model when !Nature.IsWet(id) && Nature.Variants(id) is > 1 and var kinds: // Natur an Land, ebenso (World/Nature.cs)
                    if (Models.NatureForm(id, (int)(Gen.Hashing.Hash(0xf10b, pos.X * S + x, Nature.IsLichen(id) ? 0 : pos.Y * S + y, pos.Z * S + z) % (ulong)kinds),
                            end: !Nature.IsLichen(id) || blocks[I(x, y - 1, z)] != id) is { } natural)
                        Models.Emit(opaque, natural, x, y, z, ModelLight(region, x, y, z));
                    break;
                case RenderKind.Model when BlockIds.IsWild(id) && Models.WildVariants(id) is > 1 and var variants: // Wildnis: je Stelle abgewandelt
                {
                    int variant = (int)(Gen.Hashing.Hash(0xd3, pos.X * S + x, pos.Y * S + y, pos.Z * S + z) % (ulong)variants);
                    if (BlockIds.IsRounded(id)) AddRounded(opaque, liquid, region, x, y, z, pos); // die Erde um die Wurzeln
                    if (Models.Wild(id, variant) is { } wild) Models.Emit(opaque, wild, x, y, z, ModelLight(region, x, y, z));
                    break;
                }
                case RenderKind.Model when DeadWood.Is(id): // abgestorbene Bäume: nach dem Holz daneben und je Stelle abgewandelt (Models.DeadWood.cs)
                    Models.Emit(opaque, Models.DeadWoodForm(id, DeadWood.Mask(id, Near(blocks, x, y, z)), (int)(Gen.Hashing.Hash(0xd3, pos.X * S + x, pos.Y * S + y, pos.Z * S + z) % Models.DeadWoodVariants)), x, y, z,
                        ModelLight(region, x, y, z));
                    break;
                case RenderKind.Model when WildStuffs.IsCutCattail(id): // Stoppeln, je Stelle abgewandelt
                    Models.Emit(opaque, Models.CutCattail(id, (int)(Gen.Hashing.Hash(0xd3, pos.X * S + x, pos.Y * S + y, pos.Z * S + z) % Models.CutCattailVariants)), x, y, z, ModelLight(region, x, y, z));
                    break;
                case RenderKind.Model when Rocks.IsRubble(id): // Geröll der neuen Gesteine, ebenso
                    Models.Emit(opaque, Models.Rubble(id, (int)(Gen.Hashing.Hash(0xd3, pos.X * S + x, pos.Y * S + y, pos.Z * S + z) % Models.RubbleVariants)), x, y, z, ModelLight(region, x, y, z));
                    break;
                case RenderKind.Model when Waterlife.Is(id): // Pflanzen und Tiere am Grund, mitten im Wasser
                    if (sides is null && (!far || !TooDeepFar(blocks, x, y, z))) AddWaterlife(opaque, region, x, y, z, id, pos, tides);
                    goto case RenderKind.Liquid;
                case RenderKind.Model when Waterlife.IsAfloat(id): // Krebsschere, Wasserlinsen, Froschlöffel, Seggen, Treibtang
                    if (sides is null)
                    {
                        int floats = opaque.VertexCount;
                        AddAfloat(opaque, region, x, y, z, id, pos);
                        if (!tides.Still && y > 0 && Waterlife.Floats(id) && IsTidal(blocks, x, y - 1, z, blocks[I(x, y - 1, z)], pos.Y * S + y - 1)) MarkTide(opaque, floats, tides);
                    }
                    break;
                case RenderKind.Model when SnowLayers.Is(id): // nur, was man sieht (ChunkMesher.Snow.cs)
                    AddSnow(opaque, region, blocks, x, y, z, id);
                    break;
                case RenderKind.Model when Models.Block(id) is { } model:
                {
                    // Esse und Kamin richten sich nach den Nachbarn, ebenso die Bandrolle (Ende der Bahn, Schräge, waagerecht)
                    var shown = Models.HasStoveContext(id) ? Models.StoveContext(id, Near(blocks, x, y, z)) // Kachelofen: Wand, Sockel und Gesims laufen durch
                        : Models.HasOvenContext(id) ? Models.OvenContext(id, Near(blocks, x, y, z)) ?? model
                        : Models.HasBandContext(id) ? Models.BandContext(id, Near(blocks, x, y, z))
                        : Models.HasLineContext(id) ? Models.LineContext(id, NearPower(source, pos, blocks, x, y, z)) : model; // Kabel, Schalter, Lampen: Stränge zu den Nachbarn
                    if (sides is not null) shown = Models.AtHorizon(id) ?? shown; // am Horizont runde Möbel als Kasten
                    Models.Emit(opaque, shown, x, y, z, ModelLight(region, x, y, z));
                    if (Angling.InWater(id)) goto case RenderKind.Liquid; // die Reuse steht mitten im Wasser
                    break;
                }
            }
            if (overlays is not null && opaque.VertexCount > firstFace && overlays.TryGetValue(Chunk.Index(x, y, z), out var six))
            {
                if (Content.HearthIds.IsParquet(id)) six = Content.Parquet.Under(id, six); // wo nichts anderes liegt, ist es Parkett
                AddOverlays(opaque, firstFace, firstFringe >= 0 ? firstFringe : opaque.VertexCount, region, six, x, y, z, reliefs: !far);
            }
            else if (sides is null && Content.HearthIds.IsParquet(id) && opaque.VertexCount > firstFace) // Parkett als voller Block: dieselbe Zeichnung auf allen Seiten
                AddOverlays(opaque, firstFace, opaque.VertexCount, region, Content.Parquet.Sides(id), x, y, z, reliefs: false);
            // Schmuck: unter einem Möbel läuft der Teppich ringsum im Bild weiter
            if (def.Render is RenderKind.Model or RenderKind.Pipe or RenderKind.Box or RenderKind.Torch && !Decor.IsRug(id) && !Content.HomeIds.IsRug(id) && Near(blocks, x, y, z) is var around)
            {
                if (Decor.RugAt(around, 0, 0) is var rug and not BlockIds.Air) Models.Emit(opaque, Models.Connected(rug, Models.ConnectMask(rug, around)), x, y, z, ModelLight(region, x, y, z));
                else if (Decor.StandsOnRug(id) && Content.HomeShapes.CarpetUnder(around) is var carpet and not 0) Models.Emit(opaque, Models.Block(carpet)!, x, y, z, ModelLight(region, x, y, z));
            }
            Decorate(opaque, firstOpaque, def, x, y, z, climate, build: true, pos);
            if (region.Cool is not null)
            {
                AddCoolShares(opaque, firstOpaque, region, x, y, z);
                AddCoolShares(liquid, firstLiquid, region, x, y, z);
            }
            if (region.Steady is not null || Electrics.Is(id))
            {
                AddSteadyShares(opaque, firstOpaque, region, x, y, z);
                AddSteadyShares(liquid, firstLiquid, region, x, y, z);
            }
            if (region.IsStained)
            {
                AddStainShares(opaque, firstOpaque, region, x, y, z);
                AddStainShares(liquid, firstLiquid, region, x, y, z);
            }
            // Teil 15: der freie untere Rand der Halme schwingt im Wind
            if (firstFringe >= 0)
                for (int i = firstFringe; i < opaque.VertexCount; i++)
                    if (opaque.Positions[i * 3 + 1] < y + 0.95f) opaque.Wind[i] = FringeWind;
        }
        AddInWall(opaque, region, blocks, source, pos); // Kabel in Konstruktionsblöcken
        sides?.Emit(opaque, pos);
        var (solid, glass) = opaque.SplitGlass();
        if (glass.IsEmpty) return result;
        opaque.Recycle(); // solid ist eine Abschrift ohne das Glas
        return new ChunkMeshResult { Pos = pos, Opaque = solid, Liquid = liquid, Glass = glass, Light = region };
    }

    /// <summary>Liest die Nachbarn eines Blocks (Versatz in Blöcken) aus dem Ausschnitt.</summary>
    private static Func<int, int, int, ushort> Near(ushort[] blocks, int x, int y, int z) => (dx, dy, dz) => blocks[I(x + dx, y + dy, z + dz)];

    /// <summary>Teil 6: niedrigstes Gras (Anteil eines Blocks).</summary>
    public const float GrassMinHeight = 0.55f;

    /// <summary>Grafik-Plan, Teil 23: Farne breit und bis über einen Block (vorläufig von Claude); hohes Gras steht in <see cref="GrassTufts"/>.</summary>
    public const float FernMinHeight = 0.75f, FernMaxHeight = 1.15f, FernReach = 0.7f;

    /// <summary>Teil 15: Halme über der Kante eines Grasblocks: wie weit sie herabhängen und hinausragen (Anteil eines Blocks), Wind am freien Rand.</summary>
    public const float FringeMinLength = 0.24f, FringeMaxLength = 0.44f, FringeOut = 0.11f, FringeWind = 0.3f;

    /// <summary>
    /// Grafik-Plan, Teil 15: An jeder offenen Seite eines Grasblocks, dessen Oberseite frei liegt, hängt ein schmaler Streifen Halme
    /// schräg über die Kante, damit Grasblöcke nicht wie geschnittene Würfel wirken. Länge, Ausladung und Spiegelung je Kante nach der
    /// Stelle in der Welt; Licht aus den Feldern vor der Kante.
    /// </summary>
    private static void AddGrassFringe(MeshData m, LightRegion region, int x, int y, int z, ChunkPos pos)
    {
        var blocks = region.Blocks;
        ushort above = blocks[I(x, y + 1, z)];
        if (BlockRegistry.IsOpaque(above) || BlockRegistry.IsLiquid(above) || SnowLayers.Is(above) || region.ShapeCovers(I(x, y + 1, z), 1)) return;
        for (int f = 2; f < 6; f++)
        {
            var face = Faces[f];
            int nx = face.Nx, nz = face.Nz;
            ushort side = blocks[I(x + nx, y, z + nz)];
            if (BlockRegistry.IsOpaque(side) || region.ShapeCovers(I(x + nx, y, z + nz), f ^ 1)) continue;
            ulong h = Gen.Hashing.Hash(0x9f17, pos.X * S + x, pos.Y * S + y, (pos.Z * S + z) * 4 + f);
            float u1 = (h & 0xffff) / 65535f, u2 = ((h >> 16) & 0xffff) / 65535f;
            float len = FringeMinLength + (FringeMaxLength - FringeMinLength) * u1, outward = FringeOut * (0.6f + 0.6f * u2);
            bool mirror = ((h >> 32) & 1) == 1;
            // Mitte der Kante, Richtung entlang der Kante
            float cx = x + 0.5f + nx * 0.5f, cz = z + 0.5f + nz * 0.5f, tx = -nz * 0.5f, tz = nx * 0.5f;
            float topY = y + 1.004f, inset = -0.03f, botY = y + 1 - len;
            // Licht: Feld vor der Seite und darüber, soweit sie Licht durchlassen
            int sky = 0, blk = 0, count = 0;
            Accumulate(region, I(x + nx, y, z + nz), ref sky, ref blk, ref count, force: true);
            Accumulate(region, I(x + nx, y + 1, z + nz), ref sky, ref blk, ref count, force: false);
            float s = sky / (15f * count), b = blk / (15f * count);
            ReadOnlySpan<float> uv = mirror ? [1, 0, 1, 1, 0, 1, 0, 0] : [0, 0, 0, 1, 1, 1, 1, 0];
            AddQuad(m, [cx - tx + nx * inset, topY, cz - tz + nz * inset,
                        cx - tx + nx * outward, botY, cz - tz + nz * outward,
                        cx + tx + nx * outward, botY, cz + tz + nz * outward,
                        cx + tx + nx * inset, topY, cz + tz + nz * inset], uv,
                // zwischen Oberseite und Stufenseite beleuchtet: Die Halme führen vom einen zum anderen
                nx * 0.7f, 0.71f, nz * 0.7f, BlockRegistry.TileGrassFringe, true, 0.95f, s, b, twoSided: true);
        }
    }

    /// <summary>
    /// Grafik-Plan, Teil 32 (sechster Vergleich: Kronen in VS rund und weich, bei Selfcraft glatte Würfel): wie weit Blattbüschel an
    /// freien Laubseiten hinausragen und herabhängen, unter freien Unterseiten herabhängen und über freien Oberseiten aufragen
    /// (Anteil eines Blocks, vorläufig von Claude).
    /// </summary>
    public const float TuftMinOut = 0.25f, TuftMaxOut = 0.55f, TuftMinDrop = 0.55f, TuftMaxDrop = 1f,
        TuftBelowMin = 0.3f, TuftBelowMax = 0.7f, TuftAboveMin = 0.25f, TuftAboveMax = 0.55f, TuftTopChance = 1f;

    /// <summary>
    /// Grafik-Plan, Teil 32: An jeder Seite eines Laubblocks, vor der kein voller Block steht, hängt eine Blattfläche schräg über die
    /// Kante hinaus und herab (wie der Grasrand, nur groß); unter einer freien Unterseite hängen zwei gekreuzte Blattflächen herab,
    /// über einer freien Oberseite ragen meist zwei auf. Mit den Lücken der Laubkachel franst die Krone so an allen Rändern aus.
    /// Maße und Spiegelung je Seite nach der Stelle in der Welt, Licht aus dem Feld davor; Wind und Färbung wie das Laub.
    /// </summary>
    private static void AddLeafTufts(MeshData m, LightRegion region, int x, int y, int z, BlockDef def, ChunkPos pos, bool far)
    {
        var blocks = region.Blocks;
        int wx = pos.X * S + x, wy = pos.Y * S + y, wz = pos.Z * S + z;
        for (int f = 0; f < 6; f++)
        {
            var face = Faces[f];
            int nx = face.Nx, ny = face.Ny, nz = face.Nz;
            ushort n = blocks[I(x + nx, y + ny, z + nz)];
            if (BlockRegistry.IsOpaque(n) || BlockRegistry.IsLiquid(n)) continue;
            ulong h = Gen.Hashing.Hash(0x1eaf, wx, wy, wz * 8 + f);
            float u1 = (h & 0xffff) / 65535f, u2 = ((h >> 16) & 0xffff) / 65535f, u3 = ((h >> 32) & 0xffff) / 65535f;
            if (f == 0 && u3 > TuftTopChance || far && f == 1) continue;
            int tile = f == 0 ? def.TileTop : f == 1 ? def.TileBottom : def.TileSide;
            if (TextureAtlas.Orientation(tile) > 0) tile = TextureAtlas.VariantTile(tile, (int)((h >> 48) % 3));
            bool mirror = ((h >> 51) & 1) == 1;
            ReadOnlySpan<float> uv = mirror ? [1, 0, 1, 1, 0, 1, 0, 0] : [0, 0, 0, 1, 1, 1, 1, 0];
            int sky = 0, blk = 0, count = 0;
            Accumulate(region, I(x + nx, y + ny, z + nz), ref sky, ref blk, ref count, force: true);
            float s = sky / (15f * count), b = blk / (15f * count);
            if (ny == 0)
            {
                float outward = TuftMinOut + (TuftMaxOut - TuftMinOut) * u1, drop = TuftMinDrop + (TuftMaxDrop - TuftMinDrop) * u2;
                float shift = (u3 - 0.5f) * 0.3f, half = 0.62f;
                float cx = x + 0.5f + nx * 0.5f, cz = z + 0.5f + nz * 0.5f, tx = -nz, tz = nx;
                float topY = y + 1.02f, botY = y + 1 - drop, inset = -0.04f;
                float ax = cx + tx * (shift - half), az = cz + tz * (shift - half), bx = cx + tx * (shift + half), bz = cz + tz * (shift + half);
                AddQuad(m, [ax + nx * inset, topY, az + nz * inset, ax + nx * outward, botY, az + nz * outward,
                            bx + nx * outward, botY, bz + nz * outward, bx + nx * inset, topY, bz + nz * inset], uv,
                    nx * 0.6f, 0.8f, nz * 0.6f, tile, def.SeasonTinted, 0.85f, s, b, twoSided: true);
            }
            else
            {
                // zwei gekreuzte Flächen über die Diagonalen, unten herabhängend oder oben aufragend
                float len = ny < 0 ? TuftBelowMin + (TuftBelowMax - TuftBelowMin) * u1 : TuftAboveMin + (TuftAboveMax - TuftAboveMin) * u1;
                float y0 = ny < 0 ? y - len : y + 0.55f, y1 = ny < 0 ? y + 0.45f : y + 1 + len;
                float d = 0.62f, sh = (u2 - 0.5f) * 0.3f, cx = x + 0.5f + sh, cz = z + 0.5f - sh;
                float shade = ny < 0 ? 0.6f : 0.95f;
                AddQuad(m, [cx - d, y0, cz - d, cx - d, y1, cz - d, cx + d, y1, cz + d, cx + d, y0, cz + d], uv,
                    0, ny, 0, tile, def.SeasonTinted, shade, s, b, twoSided: true);
                if (far) continue;
                AddQuad(m, [cx - d, y0, cz + d, cx - d, y1, cz + d, cx + d, y1, cz - d, cx + d, y0, cz - d], uv,
                    0, ny, 0, tile, def.SeasonTinted, shade, s, b, twoSided: true);
            }
        }
    }

    /// <summary>
    /// Ab so vielen Chunks waagrecht vom Auge genügt das einfache Netz (<see cref="StageFar"/>):
    /// Ein Halm ist dort schmaler als ein halber Bildpunkt. In Sichtweite steckten vorher sechs von sieben Dreiecken des Grases hinter dieser Grenze.
    /// </summary>
    public const int FarFrom = 4;

    /// <summary>Aus der Ferne nicht mehr zu sehen: lose Steine und Stöcke, Tropfsteine und Kristalle in Höhlen.</summary>
    private static bool TooSmallFar(ushort id, BlockDef def) => def.Render == RenderKind.Pebble || BlockIds.IsCrystal(id) || BlockIds.IsDripstone(id);

    /// <summary>Grafik-Plan, Teil 33: Anteil der 8er-Würfel mit Flecken und darin der Blöcke (vorläufig von Claude).</summary>
    public const double StainCluster = 0.35, StainFill = 0.6;

    /// <summary>Grafik-Plan, Teil 33: ob der Fels an dieser Stelle in einer Höhle fleckig aussieht (Gruppen in drei Größen).</summary>
    /// <summary>
    /// Teil 42: Moos auf Fels unter freiem Himmel (Stelle in der Welt). Seiten unter einem freien Absatz (<paramref name="ledge"/>) zu
    /// <see cref="MossLedge"/>, sonst in Gruppen von vier Blöcken (<see cref="MossCluster"/>) mit Lücken; Oberseiten öfter.
    /// </summary>
    /// <param name="share">In der Kälte bleibt nur dieser Anteil davon (<see cref="MossShare"/>); was bleibt, steht, wo es auch sonst stünde.</param>
    public static bool MossAt(int x, int y, int z, bool top, bool ledge, double share = 1)
    {
        bool cluster = Gen.Hashing.Unit(0x6d05, x >> 2, y >> 2, z >> 2) < MossCluster;
        if (top) return Gen.Hashing.Unit(0x6d06, x, y, z) < (cluster ? 0.85 : 0.3) * share;
        return ledge ? Gen.Hashing.Unit(0x6d07, x, y, z) < MossLedge * share : cluster && Gen.Hashing.Unit(0x6d08, x, y, z) < 0.5 * share;
    }

    /// <summary>Teil 42: ab diesem Himmelslicht vor der Fläche ist Fels verwittert (vorläufig von Claude).</summary>
    public const byte WeatherSky = 10;

    /// <summary>Unter diesem Regen (0–1) wächst kein Moos auf dem Fels.</summary>
    public const double MossMinRain = 0.22;

    /// <summary>Teil 42: Anteil der Moosgruppen und der bemoosten Kanten unter Absätzen (vorläufig von Claude).</summary>
    public const double MossCluster = 0.5, MossLedge = 0.55;

    public static bool CaveStain(int x, int y, int z) =>
        Gen.Hashing.Unit(0x57a1, x >> 3, y >> 3, z >> 3) < StainCluster && Gen.Hashing.Unit(0x57a2, x >> 1, y >> 1, z >> 1) < 0.7
        && Gen.Hashing.Unit(0x57a3, x, y, z) < StainFill;

    /// <summary>Teil 11: niedrigstes Gebüsch (Anteil eines Blocks).</summary>
    public const float ShrubMinHeight = 0.85f;

    /// <summary>Teil 23: höchstes Gebüsch und wie weit es über seinen Block reicht (vorher 1 und 0,56).</summary>
    public const float ShrubMaxHeight = 1.3f, ShrubReach = 0.72f;

    /// <summary>Teil 6: Gräser, die je Block verschieden hoch und gedreht stehen (hohes und geschnittenes Gras).</summary>
    public static bool IsGrassLike(BlockDef def) => def.Id is BlockIds.TallGrass or BlockIds.TallGrassCut or BlockIds.Fern
        or >= Content.JoineryIds.CinnamonFern and <= Content.JoineryIds.HartsTongue
        or >= BlockIds.Flower0 and < BlockIds.Flower0 + BlockIds.FlowerKinds // Teil 11: Farn und Blumen wie Gras verschieden hoch und gedreht
        or >= SinkPlants.First and < SinkPlants.End
        or >= Content.WildFlowers.First and < Content.WildFlowers.First + Content.WildFlowers.Count
        or >= BlockIds.Herb0 and < BlockIds.Herb0 + Content.Herbs.Count;

    /// <summary>Wie stark Laub im Wind schwingt; Pflanzen schwingen nach der Höhe über ihrem Fuß bis <see cref="PlantWind"/>.</summary>
    public const float LeafWind = 0.3f, PlantWind = 1f;

    /// <summary>
    /// Grafik-Plan, Teil 4: Die Ecken des gerade gebauten Blocks bekommen ihren Windanteil (Laub fest, Pflanzen und Feldfrüchte nach
    /// der Höhe, der Fuß bleibt stehen) und, wenn sie sich mit der Jahreszeit färben, das Klima ihrer Säule (<see cref="ColumnClimate.Code"/>).
    /// Mit <paramref name="build"/> falsch nur den Windanteil der Ecken davor auffüllen.
    /// </summary>
    private static void Decorate(MeshData m, int first, BlockDef def, int x, int y, int z, byte[]? climate, bool build, ChunkPos pos)
    {
        if (!build)
        {
            while (m.Wind.Count < first) m.Wind.Add(0);
            return;
        }
        if (first == m.VertexCount) return; // im Stein verborgen: Die Wiesenfläche auszurechnen, kostet mehr als alles andere hier
        bool leaves = def.Material == BlockMaterial.Leaves;
        bool plant = !leaves && !Waterlife.Is(def.Id) && (def.Render == RenderKind.Plant || def.Material == BlockMaterial.Plant) && !BlockIds.IsMushroom(def.Id) && def.Id != BlockIds.GlowShroom // Teil 29: Pilze stehen still
            && def.Id != Content.JoineryIds.Cobweb // gespannt, weht nicht
            && !Built.Is(def.Id) && !Decor.HasBody(def.Id) && !Content.TimberworkPack.IsCover(def.Id) && !Content.FurnishIds.Is(def.Id) && !Content.HomeIds.Is(def.Id) && !Content.HandIds.Is(def.Id) && !Content.HouseIds.Is(def.Id) && !Content.GardenIds.Is(def.Id) && !Content.Wool.WoolIds.Is(def.Id) && !Content.StudioIds.Is(def.Id) && !Content.KilnIds.Is(def.Id) && !Content.HearthIds.Is(def.Id) && !Content.PipeIds.Is(def.Id) && !Content.MusicIds.Is(def.Id); // Strohdach, Teppiche und Behänge auch, Tapeten liegen an der Wand
        var o = pos.Origin;
        float code = climate is null ? 1 : ColumnClimate.Code(climate, x, z, leaves, o.X + x, o.Z + z); // Teil 19: mit Wiesenfläche
        // Pflanzen schwingen nach dem Anteil ihrer Höhe (seit Teil 6 ist Gras verschieden hoch; die Spitze schwingt immer voll)
        float top = y + 1;
        if (plant)
        {
            top = y;
            for (int i = first; i < m.VertexCount; i++) top = System.Math.Max(top, m.Positions[i * 3 + 1]);
            top = System.Math.Clamp(top, y + 0.1f, y + 1);
        }
        for (int i = first; i < m.VertexCount; i++)
        {
            if (climate is not null && m.Tints[i] > 0.5f) m.Tints[i] = code;
            // Teil 31: Lianen hängen am Laub und schwingen wie dieses, überall gleich. Glühwürmchenfäden hängen an der Decke: Oben sind
            // sie fest, zum freien Ende hin pendeln sie leicht
            float w = def.Id == BlockIds.GlowThreads ? System.Math.Clamp(y + 1 - m.Positions[i * 3 + 1], 0, 1) * LeafWind
                : leaves || def.Id == BlockIds.Vine ? LeafWind : plant ? System.Math.Clamp((m.Positions[i * 3 + 1] - y) / (top - y), 0, 1) * (BerryBushes.Is(def.Id) ? BushWind : PlantWind) : 0;
            m.Wind.Add(w);
        }
    }

    private static bool HasVisibleFace(ushort[] blocks)
    {
        for (int y = 0; y < S; y++)
        for (int z = 0; z < S; z++)
        for (int x = 0; x < S; x++)
        {
            ushort id = blocks[I(x, y, z)];
            if (id == BlockIds.Air) continue;
            var render = BlockRegistry.Get(id).Render;
            if (render == RenderKind.Invisible) continue;
            if (render != RenderKind.Opaque && render != RenderKind.Liquid) return true;
            for (int f = 0; f < 6; f++)
            {
                var face = Faces[f];
                ushort n = blocks[I(x + face.Nx, y + face.Ny, z + face.Nz)];
                if (!BlockRegistry.IsOpaque(n) && n != id) return true;
            }
        }
        return false;
    }

    /// <summary>
    /// Wasser-Ecken: Höhe der vier oberen Ecken eines Wasserblocks (x0z0, x0z1, x1z0, x1z1) als Mittel der bis zu vier Säulen, die sich
    /// die Ecke teilen. Liegt über einer davon Wasser, ist die Ecke voll (1). Stehendes Wasser zählt zehnfach, damit Seen eben bleiben;
    /// offene Felder (Luft, Pflanzen) zählen mit Höhe 0, so fällt fließendes Wasser an seinem Rand ab; feste Blöcke zählen nicht.
    /// </summary>
    public static (float X0Z0, float X0Z1, float X1Z0, float X1Z1) LiquidCorners(ushort[] blocks, int x, int y, int z)
    {
        float Corner(int cx, int cz)
        {
            float sum = 0, weight = 0;
            for (int dx = cx - 1; dx <= cx; dx++)
            for (int dz = cz - 1; dz <= cz; dz++)
            {
                ushort b = blocks[I(x + dx, y, z + dz)];
                if (BlockRegistry.IsLiquid(b))
                {
                    if (BlockRegistry.IsLiquid(blocks[I(x + dx, y + 1, z + dz)])) return 1;
                    float w = BlockRegistry.IsStillWater(b) || IceFloes.Is(b) ? 10 : 1;
                    sum += BlockRegistry.LiquidHeight(b) * w;
                    weight += w;
                }
                else if (!BlockRegistry.IsSolid(b)) weight += 1;
            }
            return weight > 0 ? sum / weight : BlockRegistry.LiquidHeight(blocks[I(x, y, z)]);
        }
        return (Corner(0, 0), Corner(0, 1), Corner(1, 0), Corner(1, 1));
    }

    /// <summary>Flusswasser: im Fach „Färbung“ stehen <see cref="RiverCode"/> und der Winkel / 2π, im Fach „Schattierung“ das Tempo als Teil von <see cref="RiverPace"/> (die Eckfarbe reicht nur von 0 bis 1).</summary>
    public const float RiverCode = 10.5f, RiverPace = 2;

    /// <summary>
    /// Strömung im Fluss für die vier oberen Ecken (Nummer x · 2 + z), im Mittel der Säulen, die sich die Ecke teilen: so geht sie ohne Kante von
    /// Block zu Block weiter, wird zum Ufer hin schwächer und läuft in Meer und See aus. Falsch, wo kein Flusswasser angrenzt oder das Wasser hier
    /// selbst fließt.
    /// </summary>
    public static bool RiverCorners(ushort[] blocks, int x, int y, int z, ushort id, Span<(float Code, float Pace)> corners)
    {
        if (BlockRegistry.IsFlowingWater(id)) return false;
        bool any = Streams.Is(id);
        for (int dz = -1; dz <= 1 && !any; dz++)
        for (int dx = -1; dx <= 1 && !any; dx++)
            any = Streams.Is(blocks[I(x + dx, y, z + dz)]);
        if (!any) return false;
        Span<(double X, double Z)> flow = stackalloc (double, double)[4];
        double mx = 0, mz = 0;
        for (int c = 0; c < 4; c++)
        {
            double fx = 0, fz = 0, weight = 0;
            for (int k = 0; k < 4; k++)
            {
                ushort b = blocks[I(x + (c >> 1) - (k >> 1), y, z + (c & 1) - (k & 1))];
                if (BlockRegistry.IsFlowingWater(b)) continue;
                weight += BlockRegistry.IsLiquid(b) ? 1 : 0.5;
                var (dx, dz) = Streams.DirectionOf(b);
                fx += dx * Streams.PaceOf(b);
                fz += dz * Streams.PaceOf(b);
            }
            flow[c] = weight > 0 ? (fx / weight, fz / weight) : (0, 0);
            mx += flow[c].X;
            mz += flow[c].Z;
        }
        double middle = System.Math.Atan2(mz, mx);
        for (int c = 0; c < 4; c++)
        {
            var (fx, fz) = flow[c];
            double pace = System.Math.Sqrt(fx * fx + fz * fz);
            // Winkel ohne Sprung bei ±π: gezählt ab der Mitte des Felds, dazwischen rechnet die Grafikkarte
            double turn = pace < 1e-3 ? 0 : System.Math.IEEERemainder(System.Math.Atan2(fz, fx) - middle, System.Math.Tau);
            corners[c] = (RiverCode + (float)((middle + turn) / System.Math.Tau), (float)(pace / RiverPace));
        }
        return true;
    }

    /// <summary>Strömung an fallenden Seiten (der Shader zieht die Kachel nach unten); am Fuß des Falls 1 mehr, dort schäumt es.</summary>
    public const float FlowFalling = 4;

    /// <summary>Kommt zur Strömung der Oberfläche dazu, wo ein Fall daneben hineinstürzt; im Fach „Schattierung“ steht dann der Schaum je Ecke (0 oder 1).</summary>
    public const float SplashCode = 20;

    /// <summary>
    /// Grafik-Plan, Teil 3: Richtung, in die die Oberfläche fließt, im Fach „Färbung“ der Ecken: 0 steht, sonst 2,5 + Winkel / 2π
    /// (Winkel in der x-z-Ebene). Das Wasser fließt von hohen zu niedrigen Nachbarn und in offene Felder daneben.
    /// </summary>
    public static float FlowCode(ushort[] blocks, int x, int y, int z, ushort id, bool covered)
    {
        float Height(ushort b, int nx, int nz) =>
            BlockRegistry.IsLiquid(blocks[I(nx, y + 1, nz)]) ? 1 : BlockRegistry.LiquidHeight(b);
        float self = covered ? 1 : BlockRegistry.LiquidHeight(id);
        float vx = 0, vz = 0;
        foreach (var (dx, dz) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
        {
            ushort n = blocks[I(x + dx, y, z + dz)];
            float h;
            if (BlockRegistry.IsLiquid(n)) h = Height(n, x + dx, z + dz);
            else if (!BlockRegistry.IsOpaque(n) && BlockRegistry.IsFlowingWater(id)) h = -0.3f;
            else continue;
            vx += dx * (self - h);
            vz += dz * (self - h);
        }
        if (vx * vx + vz * vz < 0.0025f) return 0;
        return 2.5f + MathF.Atan2(vz, vx) / (2 * MathF.PI);
    }

    /// <param name="sides">Dorthin statt ins Netz, damit gleiche Seiten zusammenkommen (<see cref="StageHorizon"/>).</param>
    private static void AddFace(MeshData m, LightRegion region, int x, int y, int z, int f, BlockDef def, bool liquidTop,
        ChunkPos pos = default, (float X0Z0, float X0Z1, float X1Z0, float X1Z1)? tops = null, byte[]? climate = null, Sides? sides = null, bool far = false)
    {
        var face = Faces[f];
        ushort ore = def.Id;
        int cover = Minerals.Cover(ore); // Erz: die Fläche entsteht wie die des Gesteins ringsum, das Erz liegt darüber
        if (cover > 0) def = BlockRegistry.Get(HostRock(region.Blocks, x, y, z));
        else if (CarvedLogs.Is(ore)) cover = CarvedLogs.Cover(ore, f); // geschnitzter Stamm: das Muster liegt auf dem Holz
        else if (WildStuffs.IsResinLog(ore)) cover = WildStuffs.ResinCover(ore, f, pos.X * S + x, pos.Y * S + y, pos.Z * S + z);
        int tile = f == 0 ? def.TileTop : f == 1 ? def.TileBottom : def.TileSide;
        int laid = 0; // liegender Stamm: Ringe an den Enden, die Rinde längs
        if (LaidLogs.Lies(def.Id)) (tile, laid) = LaidLogs.Face(def.Id, f);
        else if (Content.TrophyIds.IsLaidHay(def.Id)) (tile, laid) = Content.TrophyIds.HayFace(def, f); // Paket Deko
        else if (Nature.IsHay(def.Id)) (tile, laid) = Nature.HayFace(def, f); // altes Heu
        else if (CarvedLogs.Is(def.Id)) (tile, laid) = CarvedLogs.Face(def, f);
        else if (MoreWoods.IsTurned(def.Id)) (tile, laid) = MoreWoods.Face(def, f); // gedrehte Bretter, liegende Säulen
        else if (Content.TimberworkPack.IsLaidTimber(def.Id)) (tile, laid) = Content.TimberworkPack.TimberFace(def, f); // Paket Timberwork
        // Grafik-Plan, Teil 34: Seite einer einblockhohen Grasstufe (davor eins tiefer wieder Gras) ganz bewachsen
        bool sward = false; // Moos, Heide, dürres Gras: ihre Stufen sind ebenso bewachsen, in der eigenen Farbe
        if (face.Ny == 0 && BlockIds.IsTurf(def.Id) && BlockIds.IsLandCover(region.Blocks[I(x + face.Nx, y - 1, z + face.Nz)]))
        {
            sward = !BlockIds.IsSward(def.Id);
            tile = sward ? def.TileTop : BlockRegistry.TileGrassBank;
        }
        // Teil 36: auch zweiblockhohe Grasstufen sind ganz bewachsen (oben der Grasblock, darunter die Erde unter ihm), erst ab drei
        // Blöcken liegt Fels oder Erde offen (siebter Vergleich: einzelne braune und schwarze Klötze auf den Stufen)
        else if (face.Ny == 0 && GrassStepOfTwo(region, def.Id, x, y, z, face.Nx, face.Nz))
            tile = BlockRegistry.TileGrassBank;
        // Grafik-Plan, Teil 33: Fels, vor dem kein Himmelslicht ankommt (Höhlen), in Gruppen mit Rost- und Erzflecken
        if (BlockRegistry.IsRock(def.Id) && region.Sky[I(x + face.Nx, y + face.Ny, z + face.Nz)] == 0
            && CaveStain(pos.X * S + x, pos.Y * S + y, pos.Z * S + z))
            tile = BlockRegistry.StainTile(System.Array.IndexOf(BlockRegistry.StainedRocks, def.Id));
        // Teil 42 (achter Vergleich: Felswände wie ein Schichtkuchen): Fels unter vollem Himmelslicht trägt Moos, an Seiten unter einem
        // freien Absatz meist, sonst in Gruppen; das Moos färbt sich wie Gras nach Klima und Jahreszeit
        // (Moos nur bei vollem Himmelslicht); blanker Fels mit viel Himmelslicht ist verwittert grau, damit die Bänder aus Sandstein,
        // Kalk und Schiefer weniger hart gegeneinander abstechen
        bool moss = false;
        if (face.Ny >= 0 && BlockRegistry.IsRock(def.Id) && region.Sky[I(x + face.Nx, y + face.Ny, z + face.Nz)] is var open and >= WeatherSky
            && System.Array.IndexOf(BlockRegistry.StainedRocks, def.Id) is var rock and >= 0)
        {
            moss = open == 15 && cover == 0 // Erz wächst nicht zu
                && !(climate is not null && ColumnClimate.At(climate, x, z).Rain < MossMinRain) // Wüste: der Fels ist kahl
                && MossAt(pos.X * S + x, pos.Y * S + y, pos.Z * S + z, face.Ny > 0, !BlockRegistry.IsOpaque(region.Blocks[I(x, y + 1, z)]), MossShare(climate, x, pos.Y * S + y, z))
                && !TouchesFrost(region.Blocks, x, y, z);
            tile = moss ? BlockRegistry.MossTile(rock, face.Ny > 0) : BlockRegistry.WeatheredTile(rock);
        }
        // Findlinge sehen aus wie die Felswände, sind aber ringsum verwittert; Moos tragen nur die bemoosten
        else if (BlockIds.IsErratic(def.Id))
        {
            moss = BlockIds.IsMossyErratic(def.Id) && face.Ny >= 0 && region.Sky[I(x + face.Nx, y + face.Ny, z + face.Nz)] == 15
                && (face.Ny > 0 || !BlockRegistry.IsOpaque(region.Blocks[I(x, y + 1, z)]))
                && MossAt(pos.X * S + x, pos.Y * S + y, pos.Z * S + z, face.Ny > 0, ledge: true)
                && !TouchesFrost(region.Blocks, x, y, z);
            tile = moss ? BlockRegistry.MossTile(BlockIds.RockIn(def.Id), face.Ny > 0) : BlockRegistry.WeatheredTile(BlockIds.RockIn(def.Id));
        }

        // Teil 40 (achter Vergleich: Grasstufen wirkten wie geschnittene Hecken): bewachsene Stufenseiten werden wie ein grüner Hang
        // beleuchtet, mit schräg nach oben geneigter Normale und fast ohne Seitenschatten; die senkrechte Seite bekam mittags kaum Sonne
        bool bank = tile == BlockRegistry.TileGrassBank || sward;
        float nx = face.Nx, ny = face.Ny, nz = face.Nz, side = face.Shade;
        if (bank) { nx *= BankNormalOut; ny = BankNormalUp; nz *= BankNormalOut; side = BankShade; }

        if (sides is not null)
        {
            if (Minerals.IsLayered(ore)) cover = SeamCover(ore, f, pos, x, y, z);
            sides.Add(region, pos, x, y, z, f, tile, cover, bank ? SideLook.Bank : def.Material == BlockMaterial.Leaves ? SideLook.Leaves : SideLook.Plain,
                def.SeasonTinted || moss || bank && !sward, climate);
            return;
        }

        // Grafik-Plan, Teil 5: Abwandlung, Drehung und Spiegelung je Block nach der Stelle in der Welt, gegen Kachelmuster
        (tile, int turn, bool mirror) = Varied(tile, f, pos, x, y, z, laid);
        turn += laid;
        if (Minerals.IsLayered(ore)) (cover, turn, mirror) = (SeamCover(ore, f, pos, x, y, z), 0, false); // Lagen liegen und laufen von Block zu Block durch
        if (BlockIds.IsErratic(def.Id) && face.Ny == 0) turn &= 2; // Schichten im Findling liegen waagerecht, sonst sähe Sandstein aus wie Bretter
        bool useAo = def.Render == RenderKind.Opaque;
        int edge = 0;
        if (f == 0 && !far && useAo && cover == 0 && TurfEdgeAt(region.Blocks, x, y, z, ore) is { Cover: > 0 } hem) (edge, turn, mirror) = (hem.Cover, hem.Turn, false); // Saum der Wiese (ChunkMesher.Turf.cs), weiter weg schmaler als ein Bildpunkt

        int baseIndex = m.VertexCount;
        Span<int> ao = stackalloc int[4];
        for (int c = 0; c < 4; c++)
        {
            int cx = face.Corners[c * 3], cy = face.Corners[c * 3 + 1], cz = face.Corners[c * 3 + 2];
            float px = x + cx, py = y + cy, pz = z + cz;
            if (liquidTop && cy == 1) py -= 0.12f;
            if (cy == 1 && tops is { } t) py = y + (cx == 0 ? cz == 0 ? t.X0Z0 : t.X0Z1 : cz == 0 ? t.X1Z0 : t.X1Z1);

            // Texturkoordinaten: Seiten mit "oben" oben, Deckel und Boden nach x/z.
            var (su, sv) = FaceUv(f, cx, cy, cz, turn, mirror);
            (ao[c], float sky, float blk) = CornerLight(region, x, y, z, f, cx, cy, cz);
            if (!useAo) ao[c] = 3;

            AddVertex(m, px, py, pz, nx, ny, nz, su, sv, tile, def.SeasonTinted || moss || bank && !sward || edge > 0, // Teil 42: auch die Erde unter einer Grasstufe
                side * AoLevels[ao[c]], sky, blk);
        }
        if (Meadow.IsFloor(ore)) cover = Meadow.FloorCover(ore, f, bank); // Laub und Nadeln über dem Gras; am Horizont malt allein der Shader die Streu
        if (cover == 0 && f == 0 && useAo) cover = DriftAt(region.Blocks, x, y, z, ore); // Seegrund: Sand und Kies laufen ineinander
        if (cover == 0) cover = edge;
        if (cover > 0) AddCover(m, baseIndex, cover);

        // Godot zeichnet Dreiecke im Uhrzeigersinn als Vorderseite.
        if (ao[0] + ao[2] >= ao[1] + ao[3])
        {
            m.Indices.Add(baseIndex); m.Indices.Add(baseIndex + 2); m.Indices.Add(baseIndex + 1);
            m.Indices.Add(baseIndex); m.Indices.Add(baseIndex + 3); m.Indices.Add(baseIndex + 2);
        }
        else
        {
            m.Indices.Add(baseIndex + 1); m.Indices.Add(baseIndex); m.Indices.Add(baseIndex + 3);
            m.Indices.Add(baseIndex + 1); m.Indices.Add(baseIndex + 3); m.Indices.Add(baseIndex + 2);
        }
    }

    /// <summary>Grafik-Plan, Teil 5: Abwandlung, Drehung (Vierteldrehungen) und Spiegelung der Kachel einer Blockseite nach der Stelle in der Welt. Hat die Kachel ein großes Bild (<see cref="WallPanels"/>), die
    /// passende daraus. <paramref name="laid"/>: um so viele Viertel dreht der Aufrufer die Kachel noch, weil der Block liegt.</summary>
    public static (int Tile, int Turn, bool Mirror) Varied(int tile, int f, ChunkPos pos, int x, int y, int z, int laid = 0)
    {
        int lying = 0;
        if (WallPanels.Of(tile) is not { } panel && (panel = WallPanels.LyingOf(tile)) is not null) lying = 1;
        if (panel is not null)
        {
            // die Richtungen der Kachel auf dieser Seite (FaceUv); liegt der Block, sind sie mitgedreht
            int wx = pos.X * S + x, wy = pos.Y * S + y, wz = pos.Z * S + z;
            int across = f is 2 or 3 ? wz : wx, down = f < 2 ? wz : -1 - wy, plane = (f < 2 ? wy : f < 4 ? wx : wz) * 3 + f / 2;
            for (int r = 0; r < laid + lying; r++) (across, down) = (down, -1 - across);
            return (panel.TileAt(across, down, plane), lying, false);
        }
        int orient = TextureAtlas.Orientation(tile);
        if (orient == 0) return (tile, 0, false);
        ulong h = Gen.Hashing.Hash(0x7e47, pos.X * S + x, pos.Y * S + y, pos.Z * S + z);
        ulong layer = orient == 3 ? Gen.Hashing.Hash(0x5a17, 0, pos.Y * S + y, 0) : h; // Vorrat: im Steinsalz laufen die Bänder durch
        ulong hf = Gen.Hashing.Mix(h + (ulong)f);
        int turn = orient is 2 or 5 ? (int)((hf >> 1) & 3) : orient == 3 ? (int)((layer >> 8) & 1) * 2 : 0;
        return (TextureAtlas.VariantTile(tile, (int)(layer % 3)), turn, orient is not (4 or 5) && (hf & 1) == 1);
    }

    /// <summary>Texturkoordinaten eines Punkts im Block (0–1 je Achse) auf der Seite f: Seiten mit „oben“ oben, Deckel und Boden nach x/z.</summary>
    internal static (float U, float V) FaceUv(int f, float px, float py, float pz, int turn, bool mirror)
    {
        float su = f is 2 or 3 ? pz : px, sv = f < 2 ? pz : 1 - py;
        if (mirror) su = 1 - su;
        for (int r = 0; r < turn; r++) (su, sv) = (sv, 1 - su);
        return (su, sv);
    }

    /// <summary>Eckschatten (0–3) und weiches Licht (0..1) an einer Ecke der Seite f eines vollen Blocks: aus den vier Stellen vor der Fläche, die sich die Ecke teilen.</summary>
    private static (int Ao, float Sky, float Block) CornerLight(LightRegion region, int x, int y, int z, int f, int cx, int cy, int cz)
    {
        var face = Faces[f];
        var blocks = region.Blocks;
        // Die zwei Nachbarn in der Fläche und die Ecke, alle vor der Fläche.
        int ox = x + face.Nx, oy = y + face.Ny, oz = z + face.Nz;
        int ax, ay, az, bx, by, bz;
        if (face.Nx != 0) { ax = 0; ay = cy * 2 - 1; az = 0; bx = 0; by = 0; bz = cz * 2 - 1; }
        else if (face.Ny != 0) { ax = cx * 2 - 1; ay = 0; az = 0; bx = 0; by = 0; bz = cz * 2 - 1; }
        else { ax = cx * 2 - 1; ay = 0; az = 0; bx = 0; by = cy * 2 - 1; bz = 0; }

        int iFront = I(ox, oy, oz), iA = I(ox + ax, oy + ay, oz + az), iB = I(ox + bx, oy + by, oz + bz);
        int iC = I(ox + ax + bx, oy + ay + by, oz + az + bz);
        bool s1 = Fills(iA, ax, ay, az), s2 = Fills(iB, bx, by, bz), corner = Fills(iC, ax + bx, ay + by, az + bz);
        int ao = s1 && s2 ? 0 : 3 - ((s1 ? 1 : 0) + (s2 ? 1 : 0) + (corner ? 1 : 0));

        // Weiches Licht: Mittel aus den Stellen vor der Fläche, die Licht durchlassen.
        int sky = 0, blk = 0, count = 0;
        Accumulate(region, iFront, ref sky, ref blk, ref count, force: true);
        if (!s1 || Lets(iA)) Accumulate(region, iA, ref sky, ref blk, ref count, force: false);
        if (!s2 || Lets(iB)) Accumulate(region, iB, ref sky, ref blk, ref count, force: false);
        if (!(s1 && s2) && (!corner || Lets(iC))) Accumulate(region, iC, ref sky, ref blk, ref count, force: false);
        return (ao, sky / (15f * count), blk / (15f * count));

        bool Lets(int i) => blocks[i] < BlockIds.ShapesFrom; // was ein voller Block durchlässt (Laub), weiß Accumulate; ein Achtel ist immer dicht

        // Steht an der Ecke etwas? Ein voller Block oder das Achtel eines Bauteils, das sie berührt (dx, dy, dz: Schritt von der Stelle vor der Fläche)
        bool Fills(int i, int dx, int dy, int dz) => BlockRegistry.IsOpaque(blocks[i])
            || blocks[i] >= BlockIds.ShapesFrom && region.ShapeFills(i, Near(face.Nx, dx, cx), Near(face.Ny, dy, cy), Near(face.Nz, dz, cz));
        // Je Achse die Hälfte der Stelle, die an der Ecke liegt: hinter einem Schritt die nahe, sonst die auf der Seite der Ecke
        static int Near(int normal, int step, int c) => normal + step > 0 ? 0 : normal + step < 0 ? 1 : c;
    }

    /// <summary>Verdeckt der Nachbar an der Stelle <paramref name="i"/> die Seite f ganz: ein voller Block oder ein Bauteil, das dort ganz anliegt?</summary>
    private static bool Hidden(LightRegion region, int i, int f) => BlockRegistry.Hides(region.Blocks[i]) || region.ShapeCovers(i, f ^ 1);

    private static void Accumulate(LightRegion region, int i, ref int sky, ref int blk, ref int count, bool force)
    {
        if (!force && region.OpacityAt(i) >= LightRegion.MaxLight) return;
        sky += region.Sky[i];
        blk += region.Block[i];
        count++;
    }

    internal static void AddVertex(MeshData m, float px, float py, float pz, float nx, float ny, float nz,
        float u, float v, int tile, bool tinted, float shade, float sky, float block)
    {
        m.Positions.Add(px); m.Positions.Add(py); m.Positions.Add(pz);
        m.Normals.Add(nx); m.Normals.Add(ny); m.Normals.Add(nz);
        m.Uvs.Add(u); m.Uvs.Add(v);
        m.Layers.Add(tile);
        m.Tints.Add(tinted ? 1 : 0);
        m.Shades.Add(shade);
        m.SkyLight.Add(sky);
        m.BlockLight.Add(block);
    }

    /// <summary>Viereck aus vier Ecken (wie bei <see cref="Faces"/> gegen den Uhrzeigersinn von außen), beidseitig sichtbar, wenn gewünscht.</summary>
    private static void AddQuad(MeshData m, ReadOnlySpan<float> corners, ReadOnlySpan<float> uvs, float nx, float ny, float nz,
        int tile, bool tinted, float shade, float sky, float block, bool twoSided)
    {
        int b = m.VertexCount;
        for (int c = 0; c < 4; c++)
            AddVertex(m, corners[c * 3], corners[c * 3 + 1], corners[c * 3 + 2], nx, ny, nz, uvs[c * 2], uvs[c * 2 + 1], tile, tinted, shade, sky, block);
        for (int k = 0; k < (twoSided ? 12 : 6); k++) m.Indices.Add(b + MeshParts.TwoSides[k]);
    }

    private static (float Sky, float Block) OwnLight(LightRegion region, int x, int y, int z)
    {
        int i = I(x, y, z);
        return (region.Sky[i] / 15f, region.Block[i] / 15f);
    }

    /// <summary>
    /// Licht für eine Ecke eines Modells im Block (x, y, z), gerechnet wie bei vollen Blöcken: einen halben Block vor der Ecke (in
    /// Richtung der Fläche) und quer dazu je einen halben Block zu beiden Seiten, dort jeweils zwischen den Mitten der nächsten Felder
    /// nach Abstand gemittelt. Liegt eine Ecke auf dem Blockrand, sind das genau die vier Felder vor ihr wie bei einem vollen Block.
    /// Felder, die kein Licht durchlassen, zählen nicht; bleibt keins, gilt das Licht des Blocks selbst.
    /// </summary>
    private static Models.LightAt ModelLight(LightRegion region, int x, int y, int z) => (lx, ly, lz, nx, ny, nz) =>
    {
        // Mitten der Felder liegen bei ganzen Zahlen
        float qx = x + lx + nx * 0.5f - 0.5f, qy = y + ly + ny * 0.5f - 0.5f, qz = z + lz + nz * 0.5f - 0.5f;
        float ax = MathF.Abs(nx), ay = MathF.Abs(ny), az = MathF.Abs(nz);
        int axis = ax >= ay && ax >= az ? 0 : ay >= az ? 1 : 2;
        float sky = 0, blk = 0, sum = 0;
        for (int a = -1; a <= 1; a += 2)
        for (int b = -1; b <= 1; b += 2)
        {
            float px = qx, py = qy, pz = qz;
            if (axis == 0) { py += a * 0.5f; pz += b * 0.5f; }
            else if (axis == 1) { px += a * 0.5f; pz += b * 0.5f; }
            else { px += a * 0.5f; py += b * 0.5f; }
            Sample(region, px, py, pz, ref sky, ref blk, ref sum);
        }
        return sum < 1e-4f ? OwnLight(region, x, y, z) : (sky / sum / 15f, blk / sum / 15f);
    };

    /// <summary>Licht an einem Punkt (Feldmitten bei ganzen Zahlen) aus den acht nächsten Feldern nach Abstand, aufsummiert mit Gewicht.</summary>
    private static void Sample(LightRegion region, float px, float py, float pz, ref float sky, ref float blk, ref float sum)
    {
        px = System.Math.Clamp(px, -Off, S + Off - 1.001f);
        py = System.Math.Clamp(py, -Off, S + Off - 1.001f);
        pz = System.Math.Clamp(pz, -Off, S + Off - 1.001f);
        int x0 = (int)MathF.Floor(px), y0 = (int)MathF.Floor(py), z0 = (int)MathF.Floor(pz);
        float tx = px - x0, ty = py - y0, tz = pz - z0;
        for (int c = 0; c < 8; c++)
        {
            int cx = c & 1, cy = (c >> 1) & 1, cz = c >> 2;
            float w = (cx == 1 ? tx : 1 - tx) * (cy == 1 ? ty : 1 - ty) * (cz == 1 ? tz : 1 - tz);
            if (w <= 1e-6f) continue;
            int i = I(x0 + cx, y0 + cy, z0 + cz);
            if (region.OpacityAt(i) >= LightRegion.MaxLight || region.Blocks[i] >= BlockIds.ShapesFrom && Behind(region, i, cx - tx, cy - ty, cz - tz)) continue;
            sky += region.Sky[i] * w;
            blk += region.Block[i] * w;
            sum += w;
        }
    }

    /// <summary>Pflanze: zwei gekreuzte, beidseitige Flächen.</summary>
    private static void AddPlant(MeshData m, LightRegion region, int x, int y, int z, BlockDef def, ChunkPos pos = default, bool far = false)
    {
        var (sky, block) = OwnLight(region, x, y, z);
        if (def.Id == BlockIds.TallGrass)
        {
            AddTuft(m, x, y, z, def, pos, far, sky, block);
            return;
        }
        if (IsGrassLike(def))
        {
            // Grafik-Plan, Teil 6: Gras je Block verschieden hoch, etwas versetzt und gedreht, damit eine Wiese nicht wie ein Raster wirkt
            ulong hash = Gen.Hashing.Hash(0x6a55, pos.X * S + x, pos.Y * S + y, pos.Z * S + z);
            float u1 = (hash & 0xffff) / 65535f, u2 = ((hash >> 16) & 0xffff) / 65535f, u3 = ((hash >> 32) & 0xffff) / 65535f, u4 = ((hash >> 48) & 0xffff) / 65535f;
            float height = GrassMinHeight + (1 - GrassMinHeight) * u1, r = 0.48f;
            if (def.Id == BlockIds.Fern) { height = FernMinHeight + (FernMaxHeight - FernMinHeight) * u1; r = FernReach; }
            else if (def.Id == Content.JoineryIds.CinnamonFern) { height = 0.95f + 0.3f * u1; r = 0.6f; } // Paket Joinery: hoch und eng
            else if (def.Id == Content.JoineryIds.DeerFern) { height = 0.55f + 0.2f * u1; r = 0.68f; } // flach und breit
            else if (def.Id == Content.JoineryIds.HartsTongue) { height = 0.65f + 0.25f * u1; r = 0.56f; }
            else if (def.Id == SinkPlants.Maidenhair) { height = 0.6f + 0.25f * u1; r = 0.6f; }
            else if (def.Id == SinkPlants.Honesty) { height = 0.85f + 0.3f * u1; r = 0.52f; }
            float cx = x + 0.5f + (u2 - 0.5f) * 0.24f, cz = z + 0.5f + (u3 - 0.5f) * 0.24f;
            float angle = u4 * MathF.PI / 2;
            float dx = MathF.Cos(angle) * r, dz = MathF.Sin(angle) * r;
            ReadOnlySpan<float> uvg = [0, 1, 0, 0, 1, 0, 1, 1];
            AddQuad(m, [cx - dx, y, cz - dz, cx - dx, y + height, cz - dz, cx + dx, y + height, cz + dz, cx + dx, y, cz + dz], uvg,
                0, 1, 0, def.TileSide, def.SeasonTinted, 0.9f, sky, block, twoSided: true);
            AddQuad(m, [cx + dz, y, cz - dx, cx + dz, y + height, cz - dx, cx - dz, y + height, cz + dx, cx - dz, y, cz + dx], uvg,
                0, 1, 0, def.TileSide, def.SeasonTinted, 0.9f, sky, block, twoSided: true);
            return;
        }
        if (def.Id == BlockIds.Shrub)
        {
            // Grafik-Plan, Teil 11: Gebüsch aus drei Flächen im Stern, gedreht und verschieden hoch, damit es rund und dicht wirkt
            ulong hash = Gen.Hashing.Hash(0x5b2b, pos.X * S + x, pos.Y * S + y, pos.Z * S + z);
            float u1 = (hash & 0xffff) / 65535f, u2 = ((hash >> 16) & 0xffff) / 65535f;
            float height = ShrubMinHeight + (ShrubMaxHeight - ShrubMinHeight) * u1, cx = x + 0.5f, cz = z + 0.5f;
            ReadOnlySpan<float> uvs = [0, 1, 0, 0, 1, 0, 1, 1];
            for (int k = 0; k < 3; k++)
            {
                float angle = u2 * MathF.PI + k * MathF.PI / 3, dx = MathF.Cos(angle) * ShrubReach, dz = MathF.Sin(angle) * ShrubReach;
                AddQuad(m, [cx - dx, y, cz - dz, cx - dx, y + height, cz - dz, cx + dx, y + height, cz + dz, cx + dx, y, cz + dz], uvs,
                    0, 1, 0, def.TileSide, def.SeasonTinted, 0.9f, sky, block, twoSided: true);
            }
            return;
        }
        float a = 0.15f, b = 0.85f;
        const float h = 1f;
        if (def.Id == Content.JoineryIds.Cobweb) (a, b) = (0, 1); // das Netz spannt von Ecke zu Ecke
        ReadOnlySpan<float> uv = [0, 1, 0, 0, 1, 0, 1, 1];
        AddQuad(m, [x + a, y, z + a, x + a, y + h, z + a, x + b, y + h, z + b, x + b, y, z + b], uv,
            0, 1, 0, def.TileSide, def.SeasonTinted, 0.9f, sky, block, twoSided: true); // Grafik-Plan, Teil 1: nach oben wie Gras, für die Sonne
        AddQuad(m, [x + a, y, z + b, x + a, y + h, z + b, x + b, y + h, z + a, x + b, y, z + a], uv,
            0, 1, 0, def.TileSide, def.SeasonTinted, 0.9f, sky, block, twoSided: true);
    }

    /// <summary>Flacher Stein am Boden, 8 × 2 × 6 Pixel.</summary>
    /// <summary>Quader nach <see cref="BlockDef.Box"/>: Deckel mit der oberen Kachel, Seiten mit der Seitenkachel.</summary>
    private static void AddBox(MeshData m, LightRegion region, int x, int y, int z, BlockDef def)
    {
        var (sky, block) = OwnLight(region, x, y, z);
        AddCuboid(m, x, y, z, def.Box, def.TileTop, def.TileSide, def.TileBottom, sky, block);
    }

    private static void AddCuboid(MeshData m, int x, int y, int z, (byte X0, byte Y0, byte Z0, byte X1, byte Y1, byte Z1) b,
        int top, int side, int bottom, float sky, float block)
    {
        float x0 = b.X0 / 16f, y0 = b.Y0 / 16f, z0 = b.Z0 / 16f, x1 = b.X1 / 16f, y1 = b.Y1 / 16f, z1 = b.Z1 / 16f;
        ReadOnlySpan<float> uvTop = [x0, z0, x0, z1, x1, z1, x1, z0];
        AddQuad(m, [x + x0, y + y1, z + z0, x + x0, y + y1, z + z1, x + x1, y + y1, z + z1, x + x1, y + y1, z + z0], uvTop, 0, 1, 0, top, false, 1f, sky, block, false);
        if (b.Y0 > 0)
            AddQuad(m, [x + x0, y + y0, z + z1, x + x0, y + y0, z + z0, x + x1, y + y0, z + z0, x + x1, y + y0, z + z1], uvTop, 0, -1, 0, bottom, false, 0.5f, sky, block, false);
        ReadOnlySpan<float> uvX = [x0, 1 - y0, x0, 1 - y1, x1, 1 - y1, x1, 1 - y0];
        ReadOnlySpan<float> uvZ = [z0, 1 - y0, z0, 1 - y1, z1, 1 - y1, z1, 1 - y0];
        AddQuad(m, [x + x0, y + y0, z + z0, x + x0, y + y1, z + z0, x + x1, y + y1, z + z0, x + x1, y + y0, z + z0], uvX, 0, 0, -1, side, false, 0.8f, sky, block, false);
        AddQuad(m, [x + x1, y + y0, z + z1, x + x1, y + y1, z + z1, x + x0, y + y1, z + z1, x + x0, y + y0, z + z1], uvX, 0, 0, 1, side, false, 0.8f, sky, block, false);
        AddQuad(m, [x + x0, y + y0, z + z1, x + x0, y + y1, z + z1, x + x0, y + y1, z + z0, x + x0, y + y0, z + z0], uvZ, -1, 0, 0, side, false, 0.7f, sky, block, false);
        AddQuad(m, [x + x1, y + y0, z + z0, x + x1, y + y1, z + z0, x + x1, y + y1, z + z1, x + x1, y + y0, z + z1], uvZ, 1, 0, 0, side, false, 0.7f, sky, block, false);
    }
}
