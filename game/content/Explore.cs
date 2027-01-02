using System;
using System.Collections.Generic;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Content.Explore;
using Selfcraft.Core.Content.Modes;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;
using Selfcraft.Game.Player;
using Selfcraft.Game.World;

// Paket Explore: die Spielseite (ContentHooks.cs). Gleitschirm öffnen und schließen, der Schirm über den Figuren, die rechte Taste mit der
// Schatzkarte. Der Probelauf steht in Probe.Explore.cs.

namespace Selfcraft.Game
{
    public partial class GameSession
    {
        private GliderWings? _wings;

        /// <summary>Für den Probelauf.</summary>
        public GliderWings? Wings => _wings;

        partial void ExploreNews(ContentMsg msg)
        {
            if (msg is not GlideStateMsg g) return;
            if (_wings is null) AddChild(_wings = new GliderWings(_client, _player, _others, _renderer, () => _sky.Daylight));
            _wings.Set(g.Player, g.On);
        }
    }

    /// <summary>
    /// Der Gleitschirm: Wer ihn auf der Schulter trägt, öffnet ihn im Fallen mit der Sprungtaste; mit derselben Taste, beim Landen, im Wasser
    /// oder an der Leiter schließt er sich. Gezeichnet wird er über dem eigenen Spieler und über den Mitspielern, die gleiten.
    /// </summary>
    public partial class GliderWings : Node3D
    {
        private readonly GameClient _client;
        private readonly PlayerController _player;
        private readonly RemotePlayers _others;
        private readonly WorldRenderer _renderer;
        private readonly Func<float> _daylight;
        private readonly HashSet<int> _open = new();
        private readonly Dictionary<int, MeshInstance3D> _shown = new();
        private readonly StandardMaterial3D _cloth = new()
        {
            VertexColorUseAsAlbedo = true,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
        };
        private readonly ArrayMesh _mesh = Build();
        private bool _jumpWas;

        public GliderWings(GameClient client, PlayerController player, RemotePlayers others, WorldRenderer renderer, Func<float> daylight)
        {
            _client = client;
            _player = player;
            _others = others;
            _renderer = renderer;
            _daylight = daylight;
        }

        /// <summary>Wie viele Schirme gerade zu sehen sind (für den Probelauf).</summary>
        public int Count => _shown.Count;

        public void Set(int player, bool on)
        {
            if (player == _client.PlayerId)
            {
                _player.Body.Gliding = on; // „an“ kommt nur beim Wiederkommen mitten im Flug
                return;
            }
            if (on) _open.Add(player);
            else _open.Remove(player);
        }

        private ushort Shoulder => _client.Armor[Garments.ShoulderSlot].Id;
        private bool Worn => Shoulder is ExploreIds.Glider or Selfcraft.Core.Content.DyeingIds.Parachute;

        /// <summary>Fallschirm oder Gleitschirm, beim Mitspieler nach dem, was er auf der Schulter trägt.</summary>
        private bool IsChute(int id) => (id == _client.PlayerId ? Shoulder : _others.WornShown(id) is var worn && worn.Count > Garments.ShoulderSlot ? worn[Garments.ShoulderSlot] : 0) == Selfcraft.Core.Content.DyeingIds.Parachute;

        private void Switch(bool on)
        {
            _player.Body.Gliding = on;
            _client.SendContent(new GlideMsg(on));
        }

        public override void _Process(double delta)
        {
            var body = _player.Body;
            bool jump = _player.ControlsActive && _player.MouseSteers && KeyMap.Held(GameAction.Jump) || _player.ProbeInput is { Jump: true };
            bool pressed = jump && !_jumpWas;
            _jumpWas = jump;

            body.Parachute = Shoulder == Selfcraft.Core.Content.DyeingIds.Parachute;
            bool can = Worn && !_client.IsDead && _client.Sleeping is null && !body.OnGround && !body.InWater && !body.OnLadder
                && body.Fly == FlyMode.Off && !_player.Carried;
            if (body.Gliding && (!can || pressed)) Switch(false);
            else if (pressed && can && body.Velocity.Y < -2) Switch(true);

            var light = 0.16f + 0.84f * _daylight();
            _cloth.AlbedoColor = new Color(light, light, light);
            Show(_client.PlayerId, body.Gliding ? (body.Position, (float)body.Yaw) : null);
            foreach (var (id, _) in _shown)
                if (id != _client.PlayerId && !_open.Contains(id)) Show(id, null);
            foreach (var id in _open) Show(id, _others.GliderAnchor(id));
        }

        private void Show(int id, (Vec3d At, float Yaw)? where)
        {
            if (where is not { } w)
            {
                if (_shown.Remove(id, out var gone)) gone.QueueFree();
                return;
            }
            if (!_shown.TryGetValue(id, out var wing))
            {
                wing = new MeshInstance3D { Mesh = IsChute(id) ? Chute : _mesh, MaterialOverride = _cloth, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
                AddChild(wing);
                _shown[id] = wing;
            }
            wing.Position = _renderer.ToLocal(w.At);
            bool chute = wing.Mesh == _chute && _chute is not null;
            double t = Time.GetTicksMsec() / 1000.0;
            wing.Rotation = new Vector3(chute ? 0.05f * (float)Math.Sin(t * 1.3 + id) : 0, w.Yaw, chute ? 0.06f * (float)Math.Sin(t * 0.9 + id) : 0); // der Fallschirm pendelt
        }

        // ---------------- Form ----------------

        private const float Half = 1.8f;

        private static float Arch(float x) => 2.62f - 0.42f * (x / Half) * (x / Half);
        private static Vector3 Front(float x) => new(x, Arch(x), -0.85f + 0.45f * MathF.Abs(x) / Half);
        private static Vector3 Rear(float x) => new(x, Arch(x) - 0.08f, 0.6f - 0.25f * MathF.Abs(x) / Half);

        /// <summary>
        /// Gewölbtes Segeltuch mit zwei roten Bahnen, Holzspanten und vier Leinen von den Schulterriemen. Blick nach −Z, Füße bei y = 0. Vor den Augen
        /// liegt nichts: Von innen sieht man den Schirm erst, wenn man nach oben schaut.
        /// </summary>
        private static ArrayMesh Build()
        {
            var st = new SurfaceTool();
            st.Begin(Mesh.PrimitiveType.Triangles);
            var linen = new Color(0.84f, 0.79f, 0.66f);
            var stripe = new Color(0.6f, 0.27f, 0.17f);
            var wood = new Color(0.36f, 0.25f, 0.15f);
            var cord = new Color(0.22f, 0.18f, 0.12f);
            const int panels = 8;
            for (int i = 0; i < panels; i++)
            {
                float a = -Half + i * 2 * Half / panels, b = a + 2 * Half / panels;
                var color = i is 1 or 6 ? stripe : i % 2 == 0 ? linen : linen.Darkened(0.08f);
                Quad(st, Front(a), Front(b), Rear(b), Rear(a), color.Darkened(0.12f));
                Rod(st, Front(a), Front(b), 0.04f, wood);
                Rod(st, Front(a), Rear(a), 0.018f, wood.Darkened(0.1f));
            }
            Rod(st, Front(Half), Rear(Half), 0.018f, wood.Darkened(0.1f));
            Rod(st, Front(0), Rear(0), 0.03f, wood);
            foreach (float side in new[] { -1f, 1f })
            {
                var shoulder = new Vector3(side * 0.2f, 1.42f, 0.12f);
                Rod(st, shoulder, Front(side * 0.95f), 0.008f, cord);
                Rod(st, shoulder, Rear(side * 0.95f), 0.008f, cord);
            }
            return st.Commit();
        }

        private static void Quad(SurfaceTool st, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color color)
        {
            st.SetColor(color);
            foreach (var v in new[] { a, b, c, a, c, d }) st.AddVertex(v);
        }

        /// <summary>Ein dünner Stab von a nach b; die Seiten verschieden hell, damit er rund wirkt.</summary>
        private static void Rod(SurfaceTool st, Vector3 a, Vector3 b, float r, Color color)
        {
            var along = (b - a).Normalized();
            var side = along.Cross(MathF.Abs(along.Y) > 0.9f ? Vector3.Right : Vector3.Up).Normalized() * r;
            var up = side.Cross(along).Normalized() * r;
            Quad(st, a - side + up, a + side + up, b + side + up, b - side + up, color.Lightened(0.08f));
            Quad(st, a - side - up, a + side - up, b + side - up, b - side - up, color.Darkened(0.25f));
            Quad(st, a + side - up, a + side + up, b + side + up, b + side - up, color);
            Quad(st, a - side - up, a - side + up, b - side + up, b - side - up, color.Darkened(0.12f));
        }
    }
}

namespace Selfcraft.Game.Player
{
    public partial class PlayerController
    {
        /// <summary>Ob gerade ein Platz bestimmt, wo man ist (Boot, Möbel, Sattel, Waggon).</summary>
        public bool Carried => _carried;

        partial void ExploreClick(ItemStack held, int? creature, RayHit? hit, ref bool done)
        {
            if (creature is not null || held.Id != ExploreIds.TreasureMap || KeyMap.Held(GameAction.Sneak)) return;
            if (hit is { } h && BlockRegistry.Get(_client.World.GetBlock(h.Block)).Interactable) return; // Truhe und Co. öffnen
            _client.SendContent(new ReadMapMsg());
            _placeTimer = 1e9; // je Druck eine Karte
            done = true;
        }
    }

    public partial class RemotePlayers
    {
        /// <summary>Wo die Figur dieses Spielers steht und wohin sie schaut (für seinen Gleitschirm).</summary>
        public (Vec3d At, float Yaw)? GliderAnchor(int id) => _figures.TryGetValue(id, out var f) ? (f.Current, f.Yaw) : null;
    }
}
