using System;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Physics;
using Selfcraft.Core.Time;
using Selfcraft.Core.World;

namespace Selfcraft.Game.Player;

/// <summary>Sandsturm, Besen, Fernrohr und Sternkarte aus der Sicht des Spielers (Paket Weather, Gruppe Himmel).</summary>
public partial class PlayerController
{
    // ---------------- Sandsturm ----------------

    /// <summary>Gegen den Sturm kommt man langsamer voran; Tuch, Brille und jede Deckung helfen (<see cref="Sandstorms.Pace"/>).</summary>
    private double SandPace(MoveInput input)
    {
        float dust = _client.Weather.Dust;
        if (dust < Weather.DustFrom || input is { Forward: 0, Strafe: 0 }) return 1;
        var head = (_body.Position + new Vec3d(0, PlayerBody.EyeHeight, 0)).ToBlockPos();
        if (!Sandstorms.Exposed(_client.World, head, _client.Wind)) return 1;
        var (sin, cos) = Math.SinCos(_body.Yaw);
        bool covered = Sandstorms.CoversMouth(_client.Armor) || Sandstorms.CoversEyes(_client.Armor);
        return Sandstorms.Pace(dust, _client.Wind, -sin * input.Forward + cos * input.Strafe, -cos * input.Forward - sin * input.Strafe, covered);
    }

    // ---------------- Klicks ----------------

    /// <summary>Man will durch das Fernrohr schauen oder die Sternkarte ansehen.</summary>
    public event Action<BlockPos>? TelescopeRequested;
    public event Action? StarChartRequested;

    /// <summary>Besen, Fernrohr und fertige Sternkarte; true: Der Klick ist damit erledigt.</summary>
    private bool SkyClick(ItemStack held, RayHit? hit)
    {
        ushort aimed = hit is { } h ? _client.World.GetBlock(h.Block) : BlockIds.Air;
        if (SkyIds.IsTelescope(aimed)) TelescopeRequested?.Invoke(hit!.Value.Block);
        else if (SkyIds.IsStarMap(aimed) || SkyIds.IsStarMap(held.Id) && hit is null) StarChartRequested?.Invoke();
        else if (hit is { } at && ItemRegistry.Tool(held)?.Kind == WeatherPack.BroomKind && Sweepable(at.Block))
        {
            _client.UseBlock(at.Block, face: FaceOf(at));
            _placeTimer = 0.3;
            return true;
        }
        else return false;
        _placeTimer = 1e9; // je Druck einmal
        return true;
    }

    /// <summary>Liegt dort oder dicht daneben etwas, das der Besen wegfegt?</summary>
    private bool Sweepable(BlockPos at)
    {
        for (int dy = 1; dy >= -1; dy--)
        for (int dz = -1; dz <= 1; dz++)
        for (int dx = -1; dx <= 1; dx++)
            if (_client.World.GetBlock(at.Offset(dx, dy, dz)) is var id && (SkyIds.IsDrift(id) || SnowLayers.Of(id) == 1)) return true;
        return false;
    }

    // ---------------- Sternkarte zeichnen ----------------

    /// <summary>So lange (Sekunden) zeichnet man; vorläufig (Claude).</summary>
    private const double ChartSeconds = 4;
    private double _chartProgress;
    private bool _chartSent;

    /// <summary>Wie weit die Sternkarte gezeichnet ist, 0 bis 1.</summary>
    public double ChartProgress => _chartProgress;

    private void StepChart(double delta, bool working)
    {
        bool drawing = working && _client.Inventory.SelectedStack.Id == SkyIds.BlankChart && KeyMap.Held(GameAction.Use) && !KeyMap.Held(GameAction.Sneak)
            && !(Target is { } t && BlockRegistry.Get(_client.World.GetBlock(t.Block)).Interactable);
        if (!drawing)
        {
            (_chartProgress, _chartSent) = (0, false);
            return;
        }
        if (_chartSent) return;
        _chartProgress += delta / ChartSeconds;
        if (_chartProgress < 1) return;
        (_chartProgress, _chartSent) = (0, true);
        _placeTimer = 1e9; // die fertige Karte geht erst beim nächsten Druck auf
        _client.SendContent(new DrawStarMapMsg()); // ob der Himmel zu sehen ist, entscheidet der Server
    }

    // ---------------- Fernrohr ----------------

    private CameraView _viewBeforeScope;
    private Vec3d _scopeAt;
    private double _scopeYaw, _scopePitch;

    /// <summary>Schaut man gerade durch ein Fernrohr?</summary>
    public bool AtTelescope { get; private set; }
    public float TelescopeFov { get; set; } = 20;

    public void StartTelescope(BlockPos at)
    {
        if (AtTelescope || InPhoto) return;
        (_scopeYaw, _scopePitch) = (_body.Yaw, Math.Clamp(_body.Pitch + 0.5, 0.15, 1.1));
        _scopeAt = new Vec3d(at.X + 0.5, at.Y + 1.15, at.Z + 0.5);
        _viewBeforeScope = View;
        (View, AtTelescope) = (CameraView.Photo, true);
    }

    public void EndTelescope()
    {
        if (!AtTelescope) return;
        (View, AtTelescope) = (_viewBeforeScope, false);
        _camera.Fov = BaseFov;
    }

    public void TurnTelescope(Vector2 by) =>
        TurnScopeBy(by.X * GameSettings.MouseSensitivity, by.Y * GameSettings.MouseSensitivity * (GameSettings.Options.On(Core.Client.ComfortOptions.InvertMouse) ? -1 : 1));

    public void TurnTelescopeByPad(Vector2 by) => TurnScopeBy(by.X * PadTurn, by.Y * PadNod);

    private void TurnScopeBy(double x, double y)
    {
        double fine = TelescopeFov / BaseFov;
        _scopeYaw -= x * fine / Math.Max(0.25, Math.Cos(_scopePitch));
        _scopePitch = Math.Clamp(_scopePitch - y * fine, -0.9, Math.PI / 2 * 0.985);
    }

    /// <summary>Für den Probelauf: die Richtung des Rohrs.</summary>
    public double ScopeYaw => _scopeYaw;

    /// <summary>Für den Probelauf: genau dorthin schauen.</summary>
    public void AimTelescope(double yaw, double pitch) => (_scopeYaw, _scopePitch) = (yaw, pitch);

    private bool PlaceTelescopeCamera()
    {
        if (!AtTelescope) return false;
        // vor dem Rohr, sonst sähe man es selbst; steht dort etwas, beim Auge
        var ahead = Hunting.Direction(_scopeYaw, _scopePitch);
        var front = _scopeAt + ahead * 0.75;
        _camera.Position = _renderer.ToLocal(BlockRegistry.IsOpaque(_client.World.GetBlock(front.ToBlockPos())) ? _scopeAt : front);
        _camera.Rotation = new Vector3((float)_scopePitch, (float)_scopeYaw, 0);
        _camera.Fov = TelescopeFov;
        return true;
    }
}
