using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Content.Trade;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Physics;
using Selfcraft.Core.Players;
using Selfcraft.Core.World;
using Selfcraft.Game.Player;
using Selfcraft.Game.Ui;
using Selfcraft.Game.World;

// Die Spielseite des Handels (Paket Trade): die Händlerfiguren an ihren Ständen, das Handelsfenster und die rechte Taste.

namespace Selfcraft.Game
{
    public partial class GameSession
    {
        private TraderFigures? _traderFigures;
        private TradeWindow? _tradeWindow;

        /// <summary>Für den Probelauf.</summary>
        public TradeWindow? TradeWindow => _tradeWindow;
        public TraderFigures? TraderFigures => _traderFigures;

        private bool TradeOpen => _tradeWindow?.IsOpen == true;

        private bool TradeCovered
        {
            set
            {
                if (_tradeWindow is not null) _tradeWindow.Covered = value;
            }
        }

        partial void TradeNews(ContentMsg msg)
        {
            switch (msg)
            {
                case TradersMsg t:
                    if (_traderFigures is null) AddChild(_traderFigures = new TraderFigures(_renderer, _client.World, () => _sky.Daylight, () => _player.WorldPosition));
                    _traderFigures.Show(t.Traders);
                    break;
                case TradeViewMsg { Open: true } v:
                    if (_hud.DeathVisible || _pause.Visible || _inventory.IsOpen || _lexicon.IsOpen || _map.IsOpen || _core.IsOpen) return;
                    if (_tradeWindow is null)
                    {
                        AddChild(_tradeWindow = new TradeWindow(_client, () => _player.WorldPosition));
                        _tradeWindow.Closed += () => MouseCapture.Capture();
                    }
                    _tradeWindow.Open(v);
                    MouseCapture.Release();
                    break;
                case AuctionViewMsg a:
                    if (TradeOpen) _tradeWindow!.AuctionNews(a);
                    break;
                case TradeViewMsg v:
                    if (TradeOpen) _tradeWindow!.Refresh(v);
                    break;
            }
        }
    }

    /// <summary>Die Händler in der Nähe: je eine Figur an ihrem Stand mit Namensschild; wer nah herankommt, wird angesehen.</summary>
    public partial class TraderFigures : Node3D
    {
        private sealed class Figure
        {
            public required Node3D Node;
            public required PlayerModel Model;
            public required TraderSpot Spot;
            public float Yaw, Light = -1;
            public double LightTimer;
        }

        private readonly Selfcraft.Game.World.WorldRenderer _renderer;
        private readonly ChunkMap _world;
        private readonly Func<float> _daylight;
        private readonly Func<Vec3d> _player;
        private readonly Dictionary<(int, int), Figure> _figures = new();

        public TraderFigures(Selfcraft.Game.World.WorldRenderer renderer, ChunkMap world, Func<float> daylight, Func<Vec3d> player)
        {
            _renderer = renderer;
            _world = world;
            _daylight = daylight;
            _player = player;
        }

        public int Count => _figures.Count;

        public void Show(IReadOnlyList<TraderSpot> spots)
        {
            var keep = spots.Select(s => (s.CellX, s.CellZ)).ToHashSet();
            foreach (var gone in _figures.Keys.Where(k => !keep.Contains(k)).ToList())
            {
                _figures[gone].Node.QueueFree();
                _figures.Remove(gone);
            }
            foreach (var spot in spots)
            {
                if (_figures.ContainsKey((spot.CellX, spot.CellZ))) continue;
                var node = new Node3D();
                var model = new PlayerModel(new Appearance(spot.Look));
                model.SetWorn(Clothes(spot));
                node.AddChild(model);
                node.AddChild(new Label3D
                {
                    Layers = Selfcraft.Game.Player.PlayerController.NameTags,
                    Text = TraderLists.Of(spot.Kind).Name,
                    Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
                    Position = new Vector3(0, 2.16f, 0),
                    PixelSize = 0.008f,
                    FontSize = 32,
                    OutlineSize = 8,
                });
                AddChild(node);
                _figures[(spot.CellX, spot.CellZ)] = new Figure { Node = node, Model = model, Spot = spot, Yaw = YawOf(spot.Facing) };
                node.Position = _renderer.ToLocal(spot.Position);
                node.Visible = false;
            }
        }

        private static float YawOf(int facing) => facing switch { 0 => 0, 1 => -MathF.PI / 2, 2 => MathF.PI, _ => MathF.PI / 2 };

        /// <summary>Jede Art kleidet sich anders, damit man sie schon von Weitem unterscheidet; in der Kälte tragen alle Fell.</summary>
        private static ushort[] Clothes(TraderSpot spot)
        {
            var (head, chest, legs, feet) = spot.Kind switch
            {
                TraderKind.Agriculture => (ItemIds.StrawHat, ItemIds.LinenShirt, ItemIds.LinenTrousers, ItemIds.LinenShoes),
                TraderKind.Artisan => ((ushort)0, ItemIds.FurVest, ItemIds.LinenTrousers, ItemIds.LinenShoes),
                TraderKind.BuildMaterials => (ItemIds.LinenHood, ItemIds.LinenShirt, ItemIds.FurLeggings, ItemIds.FurBoots),
                TraderKind.Clothing => (ItemIds.LinenHood, ItemIds.LinenShirt, ItemIds.LinenTrousers, ItemIds.LinenShoes),
                TraderKind.Commodities => (ItemIds.FurHat, ItemIds.LinenShirt, ItemIds.LinenTrousers, ItemIds.FurBoots),
                TraderKind.Furniture => (ItemIds.StrawHat, ItemIds.FurVest, ItemIds.LinenTrousers, ItemIds.FurBoots),
                TraderKind.Luxuries => (ItemIds.FurHat, ItemIds.FurCoat, ItemIds.LinenTrousers, ItemIds.LinenShoes),
                TraderKind.SurvivalGoods => (ItemIds.LinenHood, ItemIds.FurVest, ItemIds.FurLeggings, ItemIds.FurBoots),
                _ => (ItemIds.StrawHat, ItemIds.FurCoat, ItemIds.FurLeggings, ItemIds.FurBoots),
            };
            var worn = new ushort[ArmorRules.Slots];
            worn[ArmorRules.ClothingFirst + (int)ArmorPiece.Helmet] = head;
            worn[ArmorRules.ClothingFirst + (int)ArmorPiece.Chest] = chest;
            worn[ArmorRules.ClothingFirst + (int)ArmorPiece.Legs] = legs;
            worn[ArmorRules.ClothingFirst + (int)ArmorPiece.Boots] = feet;
            return worn;
        }

        public override void _Process(double delta)
        {
            var player = _player();
            foreach (var f in _figures.Values)
            {
                var at = f.Spot.Position;
                var feet = at.ToBlockPos();
                f.Node.Visible = _world.IsLoaded(feet.X, feet.Y, feet.Z);
                if (!f.Node.Visible) continue;
                f.Node.Position = _renderer.ToLocal(at);

                // In der Nähe dreht er sich zum Spieler, sonst steht er hinter seinem Tresen
                double dx = player.X - at.X, dz = player.Z - at.Z;
                float wanted = dx * dx + dz * dz is < 49 and > 0.04 ? MathF.Atan2((float)-dx, (float)-dz) : YawOf(f.Spot.Facing);
                f.Yaw = Mathf.LerpAngle(f.Yaw, wanted, (float)System.Math.Min(1, delta * 5));
                f.Model.Rotation = new Vector3(0, f.Yaw, 0);

                f.LightTimer -= delta;
                if (f.LightTimer > 0) continue;
                f.LightTimer = 0.25;
                var chest = (at + new Vec3d(0, 1.2, 0)).ToBlockPos();
                var (sky, block) = LightRegion.At(_world, chest.X, chest.Y, chest.Z);
                float light = BlockMaterials.FigureLight(sky, block, at.Y + 1.2, _daylight());
                if (System.Math.Abs(light - f.Light) < 0.005f) continue;
                f.Light = light;
                f.Model.SetBrightness(light);
            }
        }
    }
}

namespace Selfcraft.Game.Player
{
    public partial class PlayerController
    {
        /// <summary>Der Händler, auf den der Blick zielt, näher als der angeschaute Block; sonst null.</summary>
        public TraderSpot? TraderAimed(RayHit? hit)
        {
            TraderSpot? best = null;
            double near = double.MaxValue;
            foreach (var spot in _client.Traders)
            {
                var half = new Vec3d(0.35, 0, 0.35);
                var high = spot.Position + half + new Vec3d(0, 1.9, 0);
                if (GameClient.RayBox(AimEye, AimLook, spot.Position - half, high) is not { } d || d > Reach || d >= near) continue;
                if (hit is { } block && d >= block.Distance) continue;
                (best, near) = (spot, d);
            }
            return best;
        }

        partial void TradeClick(ItemStack held, int? creature, RayHit? hit, ref bool done)
        {
            if (done) return;
            if (TraderAimed(hit) is { } spot) _client.SendContent(new TradeRequestMsg(spot.CellX, spot.CellZ));
            else if (held.Id == TradeIds.TreasureSketch) _client.SendContent(new TreasureSketchMsg());
            else return;
            _placeTimer = 1e9; // einmal je Druck
            done = true;
        }
    }
}
