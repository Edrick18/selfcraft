using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Game.World;

/// <summary>
/// Vintage-Treue 6, „Feuer sichtbar“: zeichnet, was auf Blöcken steht und nicht im Block selbst steckt (Töpferware am Boden und in der
/// Brenngrube, Topf oder Tiegel auf der Feuerstelle), so wie der Server es meldet (<see cref="GameClient.Displays"/>). Die Formen kommen
/// aus <see cref="Models.Shown"/>; neu gebaut wird nur, wenn sich Inhalt, Block oder Licht ändern. Die Teile auf den
/// Rüstungsständern stehen in DisplayRenderer.ArmorStand.cs. In einem Lager liegen Hunderte Haufen: Gleiche teilen sich ein Netz, und was nicht gleich vor
/// dem Spieler liegt, wird je Bild nur für kurze Zeit nachgebaut (<see cref="BudgetMs"/>). Das Licht bringt jeder Chunk mit seinem Netz mit
/// (<see cref="WorldRenderer.Lit"/>); so steht alles mit den Blöcken da, wenn eine Welt lädt, und niemand rechnet es je Stelle noch einmal aus.
/// </summary>
public partial class DisplayRenderer : Node3D
{
    private const double RelightSeconds = 0.5;

    /// <summary>So lange darf das Nachbauen je Bild dauern; was noch gar nicht oder falsch zu sehen ist, darf doppelt so lange.</summary>
    private const double BudgetMs = 2;

    /// <summary>Stehen in einem Chunk mehr Ablagen als so viele, rechnet ein Helfer das Licht für alle auf einmal aus, falls es noch fehlt.</summary>
    private const int FewPlaces = 4;

    /// <summary>Näher als das wird eine Änderung sofort gezeigt: Das ist meist, was der Spieler gerade hinlegt.</summary>
    private const double AtOnce = 8;

    /// <summary>Haufen sieht man so weit, Kleines am Boden nicht ganz so weit (Blöcke); beides ist dort nur noch wenige Bildpunkte groß.</summary>
    private const float HeapSeen = 96, SmallSeen = 48;

    /// <summary>So viele verschiedene Haufen (Ware, Menge, Licht) behalten ihr Netz.</summary>
    private const int MeshesKept = 256;

    private readonly GameClient _client;
    private readonly WorldRenderer _renderer;
    private readonly Dictionary<BlockPos, Shown> _shown = new();
    private readonly Dictionary<ChunkPos, HashSet<BlockPos>> _inChunk = new();
    private readonly Queue<BlockPos> _first = new(), _waiting = new(); // Neues und Geändertes zuerst; dahinter die Runde durch alle
    private readonly HashSet<ChunkPos> _asked = new();
    private readonly ConcurrentQueue<(ChunkPos Chunk, Dictionary<BlockPos, (int Sky, int Block)> Light)> _told = new();
    private readonly Dictionary<(ushort Item, int Count, byte Look, (int Sky, int Block) Light), ArrayMesh> _heaps = new();
    private double _relight;

    public DisplayRenderer(GameClient client, WorldRenderer renderer)
    {
        _client = client;
        _renderer = renderer;
    }

    /// <summary>Für den Probelauf: wie viele Blöcke gerade etwas zeigen.</summary>
    public int Count => _shown.Count;

    /// <summary>Für den Probelauf: aus wie vielen Quadern das an dieser Stelle Gezeigte besteht (0 = nichts).</summary>
    public int PartsAt(BlockPos pos) => _shown.TryGetValue(pos, out var s) ? s.Parts : 0;

    private sealed class Shown
    {
        public required MeshInstance3D Node { get; init; }
        public ushort Block { get; set; }
        public int Parts { get; set; }
        public (int Sky, int Block) Light { get; set; } = (-1, -1); // so ist es gezeichnet
        public (int Sky, int Block)? Now { get; set; } // so hell ist es hier nach dem letzten Netz des Chunks; null: noch unbekannt
        public bool Queued { get; set; } // steht in _first
        public float Wind { get; set; } // nur am Trockengestell
        public bool Dirty { get; set; } = true;
        public Selfcraft.Game.Player.PlayerModel? Stand { get; set; } // Rüstungsständer: die Teile in den Formen der Figur
        public Core.Items.ItemStack[]? StandItems { get; set; }
    }

    public override void _Ready()
    {
        _renderer.OriginShifted += Reposition;
        _renderer.Lit += Relight;
    }

    public override void _ExitTree()
    {
        _renderer.OriginShifted -= Reposition;
        _renderer.Lit -= Relight;
    }

    /// <summary>Inhalt oder Block an dieser Stelle hat sich geändert.</summary>
    public void Refresh(BlockPos pos)
    {
        if (!_client.Displays.ContainsKey(pos))
        {
            if (!_shown.Remove(pos, out var gone)) return;
            gone.Node.QueueFree();
            if (_inChunk[pos.Chunk].Remove(pos) && _inChunk[pos.Chunk].Count == 0) _inChunk.Remove(pos.Chunk);
            return;
        }
        if (!_shown.TryGetValue(pos, out var s))
        {
            s = new Shown { Node = new MeshInstance3D { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off } };
            AddChild(s.Node);
            _shown[pos] = s;
            if (!_inChunk.TryGetValue(pos.Chunk, out var here)) _inChunk[pos.Chunk] = here = [];
            here.Add(pos);
        }
        s.Dirty = true;
        if ((_renderer.ToLocal(pos.Center) - (GetViewport()?.GetCamera3D()?.GlobalPosition ?? Vector3.Zero)).Length() < AtOnce) Rebuild(pos, s, near: true);
        else Soon(pos, s);
    }

    private void Soon(BlockPos pos, Shown s)
    {
        if (s.Queued) return;
        s.Queued = true;
        _first.Enqueue(pos);
    }

    /// <summary>Ein neues Netz des Chunks ist da: Sein Licht gilt auch für alles, was in ihm steht.</summary>
    private void Relight(ChunkPos chunk, LightRegion light)
    {
        if (!_inChunk.TryGetValue(chunk, out var here)) return;
        foreach (var pos in here)
        {
            var from = ShroomLogs.LitFrom(_client.World, pos);
            Take(pos, (light.SkyAt(from.X, from.Y, from.Z), light.BlockLightAt(from.X, from.Y, from.Z)));
        }
    }

    private void Take(BlockPos pos, (int Sky, int Block) light)
    {
        var s = _shown[pos];
        if (s.Now == light && !s.Dirty) return;
        s.Now = light;
        Soon(pos, s);
    }

    /// <summary>Weiß man, wie hell es hier ist? Ein Chunk ohne Netz bringt es noch mit; kam der Inhalt erst nach dem Netz, wird es hier nachgeholt.</summary>
    private bool KnowsLight(BlockPos pos, Shown s, bool near)
    {
        if (s.Now is not null) return true;
        var chunk = pos.Chunk;
        if (!_renderer.IsMeshed(chunk)) return false;
        if (!near && _inChunk[chunk].Count > FewPlaces)
        {
            Ask(chunk);
            return false;
        }
        var from = ShroomLogs.LitFrom(_client.World, pos);
        s.Now = LightRegion.At(_client.World, from.X, from.Y, from.Z);
        return true;
    }

    /// <summary>Das Licht aller Ablagen dieses Chunks nebenher ausrechnen lassen.</summary>
    private void Ask(ChunkPos chunk)
    {
        if (!_asked.Add(chunk)) return;
        var set = ChunkSet.Columns(_client.World, chunk.X, chunk.Z, 1); // hier einsammeln: Das Wörterbuch der Welt gehört dem Haupt-Thread
        (BlockPos Pos, BlockPos From)[] places = [.. System.Linq.Enumerable.Select(_inChunk[chunk], p => (p, ShroomLogs.LitFrom(_client.World, p)))];
        Task.Run(() =>
        {
            var found = new Dictionary<BlockPos, (int Sky, int Block)>();
            try
            {
                const int m = LightRegion.Margin, size = WorldConstants.ChunkSize + 2 * m;
                var o = chunk.Origin;
                var light = LightRegion.Compute(set, o.X - m, o.Y - m, o.Z - m, size, size, size);
                foreach (var (p, from) in places) found[p] = (light.SkyAt(from.X, from.Y, from.Z), light.BlockLightAt(from.X, from.Y, from.Z));
                light.Recycle();
                _told.Enqueue((chunk, found));
            }
            catch (Exception e)
            {
                GD.PushError($"Licht der Ablagen in {chunk}: {e.Message}"); // das nächste Netz bringt es mit
            }
        });
    }

    private void Hear()
    {
        while (_told.TryDequeue(out var told))
        {
            _asked.Remove(told.Chunk);
            if (!_inChunk.TryGetValue(told.Chunk, out var here)) continue;
            foreach (var pos in here)
                if (_shown[pos] is { Now: null } s)
                    if (told.Light.TryGetValue(pos, out var light)) Take(pos, light);
                    else Soon(pos, s); // kam erst nach der Frage dazu
        }
    }

    public override void _Process(double delta)
    {
        Hear();
        ulong from = Time.GetTicksUsec();
        while (_first.TryDequeue(out var pos))
        {
            if (_shown.TryGetValue(pos, out var s))
            {
                s.Queued = false;
                Rebuild(pos, s);
            }
            if (Time.GetTicksUsec() - from >= BudgetMs * 2000) return;
        }
        _relight -= delta;
        if (_relight <= 0 && _waiting.Count == 0) // reihum nachsehen, ob sich Block, Wind oder Tageslicht geändert haben
        {
            _relight = RelightSeconds;
            foreach (var pos in _shown.Keys) _waiting.Enqueue(pos);
        }
        while (_waiting.TryDequeue(out var pos))
        {
            if (_shown.TryGetValue(pos, out var s)) Rebuild(pos, s);
            if (Time.GetTicksUsec() - from >= BudgetMs * 1000) break;
        }
    }

    private void Rebuild(BlockPos pos, Shown s, bool near = false)
    {
        bool loaded = _client.World.IsLoaded(pos.X, pos.Y, pos.Z);
        if (s.Stand is not null) s.Stand.Visible = loaded;
        if (!loaded || !_client.Displays.TryGetValue(pos, out var items) || !KnowsLight(pos, s, near)) return;
        ushort block = _client.World.GetBlock(pos);
        var light = s.Now!.Value;
        s.Stand?.SetBrightness(StandBrightness(light)); // der Tag wird heller und dunkler, auch ohne neues Licht
        float wind = Larder.IsDryRack(block) ? Models.DryWind(_client.Drying.GetValueOrDefault(pos), light.Sky) : 0;
        if (!s.Dirty && block == s.Block && light == s.Light && wind == s.Wind) return;
        s.Dirty = false;
        s.Block = block;
        s.Light = light;
        s.Wind = wind;
        if (ContainerRules.KindOf(block) == ContainerKind.ArmorStand)
        {
            ShowStand(pos, s, block, items);
            return;
        }
        if (ContainerRules.KindOf(block) == ContainerKind.Dummy && items.Length >= Selfcraft.Core.Items.ArmorRules.Slots) // Paket Furnish (DisplayRenderer.Dummy.cs)
        {
            ShowDummy(pos, s, block, items);
            return;
        }
        DropStand(s);
        if (items == s.StandItems) // der Ständer ist weg, sein Inhalt noch nicht abgemeldet: nichts zeigen
        {
            s.Node.Mesh = null;
            return;
        }
        bool shelved = Shelves.Is(block) || Selfcraft.Core.Content.JoineryIds.IsTallCase(block) || Selfcraft.Core.Content.Cabinets.Is(block) || Selfcraft.Core.Content.HouseIds.IsDisplay(block); // Ablagen zeigen jede Ware als ihren Körper (Models.Shelves.cs), nicht aus Quadern
        var parts = shelved ? [] : Models.Shown(block, items);
        int goods = shelved ? 0 : Models.GoodsShown(block, items); // was am Boden liegt, ebenso (Models.GroundPiles.cs)
        s.Parts = shelved ? System.Linq.Enumerable.Count(items, i => !i.IsEmpty) : parts.Count + goods;
        if (s.Parts == 0)
        {
            s.Node.Mesh = null;
            return;
        }
        bool ground = GroundPiles.IsPlace(block);
        s.Node.VisibilityRangeEnd = !ground ? 0 : GroundPiles.Is(block) ? HeapSeen : SmallSeen;
        s.Node.Position = _renderer.ToLocal(pos);
        bool heap = ground && !GroundPiles.IsLeaning(block) && GroundPiles.IsHeap(items) && System.Linq.Enumerable.Count(items, i => !i.IsEmpty) == 1;
        var same = (items[0].Id, items[0].Count, Selfcraft.Core.Items.Hardening.Look(items[0]), light); // glühende Barren sehen anders aus
        var alike = heap ? null : LarderKey(block, items, _client.ShelfSpots.GetValueOrDefault(pos), light); // Eingemachtes: gleiche Regale und Ablagen teilen sich ein Netz (content/Preserves.cs)
        if (alike is not null && _larder.TryGetValue(alike, out var stocked))
        {
            s.Node.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
            s.Node.Mesh = stocked;
            return;
        }
        if (heap && _heaps.TryGetValue(same, out var known))
        {
            s.Node.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
            s.Node.Mesh = known;
            return;
        }
        var m = new MeshData();
        bool outside = Larder.IsDryRack(block); // steht in der Sonne: Was daran hängt, wirft Schatten wie das Gestell
        s.Node.CastShadow = outside || Hives.Is(block) ? // ebenso der Bienenstock, dessen Holz hier gezeichnet wird
            GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off;
        if (shelved) Models.EmitShelved(m, block, items, light.Sky / 15f, light.Block / 15f, _client.Guns, _client.ShelfSpots.GetValueOrDefault(pos));
        else if (outside) Models.EmitDrying(m, block, items, light.Sky / 15f, light.Block / 15f, wind);
        else Models.Emit(m, parts, 0, 0, 0, light.Sky / 15f, light.Block / 15f);
        if (goods > 0) Models.EmitGoods(m, items, light.Sky / 15f, light.Block / 15f, _client.Guns, block);
        var mesh = new ArrayMesh();
        BlockMaterials.AddSurfaces(mesh, m);
        s.Node.Mesh = mesh;
        if (alike is not null)
        {
            if (_larder.Count >= MeshesKept) _larder.Clear();
            _larder[alike] = mesh;
        }
        if (!heap) return;
        if (_heaps.Count >= MeshesKept) _heaps.Clear(); // was noch zu sehen ist, behält sein Netz
        _heaps[same] = mesh;
    }

    /// <summary>Für den Probelauf: alles vergessen und neu anfangen, als hätte sich der Spieler eben angemeldet.</summary>
    public void ForgetForProbe()
    {
        foreach (var s in _shown.Values) s.Node.QueueFree();
        _shown.Clear();
        _inChunk.Clear();
        _heaps.Clear();
        _larder.Clear();
        foreach (var pos in _client.Displays.Keys) Refresh(pos);
    }

    private void Reposition()
    {
        foreach (var (pos, s) in _shown) s.Node.Position = _renderer.ToLocal(pos);
    }
}
