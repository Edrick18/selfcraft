using System.Collections.Generic;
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
/// Rüstungsständern stehen in DisplayRenderer.ArmorStand.cs.
/// </summary>
public partial class DisplayRenderer : Node3D
{
    private const double RelightSeconds = 0.5;

    private readonly GameClient _client;
    private readonly WorldRenderer _renderer;
    private readonly Dictionary<BlockPos, Shown> _shown = new();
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
        public (int Sky, int Block) Light { get; set; } = (-1, -1);
        public float Wind { get; set; } // nur am Trockengestell
        public bool Dirty { get; set; } = true;
        public Selfcraft.Game.Player.PlayerModel? Stand { get; set; } // Rüstungsständer: die Teile in den Formen der Figur
        public Core.Items.ItemStack[]? StandItems { get; set; }
    }

    public override void _Ready() => _renderer.OriginShifted += Reposition;

    public override void _ExitTree() => _renderer.OriginShifted -= Reposition;

    /// <summary>Inhalt oder Block an dieser Stelle hat sich geändert.</summary>
    public void Refresh(BlockPos pos)
    {
        if (!_client.Displays.ContainsKey(pos))
        {
            if (_shown.Remove(pos, out var gone)) gone.Node.QueueFree();
            return;
        }
        if (!_shown.TryGetValue(pos, out var s))
        {
            s = new Shown { Node = new MeshInstance3D { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off } };
            AddChild(s.Node);
            _shown[pos] = s;
        }
        s.Dirty = true;
        Rebuild(pos, s);
    }

    public override void _Process(double delta)
    {
        _relight -= delta;
        if (_relight > 0) return;
        _relight = RelightSeconds;
        foreach (var (pos, s) in _shown) Rebuild(pos, s);
    }

    private void Rebuild(BlockPos pos, Shown s)
    {
        bool loaded = _client.World.IsLoaded(pos.X, pos.Y, pos.Z);
        if (s.Stand is not null) s.Stand.Visible = loaded;
        if (!loaded || !_client.Displays.TryGetValue(pos, out var items)) return;
        ushort block = _client.World.GetBlock(pos);
        var light = LightRegion.At(_client.World, pos.X, pos.Y, pos.Z);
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
        DropStand(s);
        if (items == s.StandItems) // der Ständer ist weg, sein Inhalt noch nicht abgemeldet: nichts zeigen
        {
            s.Node.Mesh = null;
            return;
        }
        bool shelved = Shelves.Is(block); // Ablagen zeigen jede Ware als ihren Körper (Models.Shelves.cs), nicht aus Quadern
        var parts = shelved ? [] : Models.Shown(block, items);
        int goods = shelved ? 0 : Models.GoodsShown(block, items); // was am Boden liegt, ebenso (Models.GroundPiles.cs)
        s.Parts = shelved ? System.Linq.Enumerable.Count(items, i => !i.IsEmpty) : parts.Count + goods;
        if (s.Parts == 0)
        {
            s.Node.Mesh = null;
            return;
        }
        var m = new MeshData();
        bool outside = Larder.IsDryRack(block); // steht in der Sonne: Was daran hängt, wirft Schatten wie das Gestell
        s.Node.CastShadow = outside || Hives.Is(block) ? // ebenso der Bienenstock, dessen Holz hier gezeichnet wird
            GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off;
        if (shelved) Models.EmitShelved(m, block, items, light.Sky / 15f, light.Block / 15f, _client.Guns);
        else if (outside) Models.EmitDrying(m, block, items, light.Sky / 15f, light.Block / 15f, wind);
        else Models.Emit(m, parts, 0, 0, 0, light.Sky / 15f, light.Block / 15f);
        if (goods > 0) Models.EmitGoods(m, items, light.Sky / 15f, light.Block / 15f, _client.Guns);
        var mesh = new ArrayMesh();
        BlockMaterials.AddSurfaces(mesh, m);
        s.Node.Mesh = mesh;
        s.Node.Position = _renderer.ToLocal(pos);
    }

    private void Reposition()
    {
        foreach (var (pos, s) in _shown) s.Node.Position = _renderer.ToLocal(pos);
    }
}
