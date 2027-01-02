using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;
using Selfcraft.Game.Ui;
using GameAction = Selfcraft.Core.Client.GameAction;

// Die Spielseite der Auflagen (Core: World/Overlays.cs): Muster wählen, anbringen, abwischen, dazu die Vorschau an der Wand. Gehört zum Paket Timberwork.

namespace Selfcraft.Game
{
    public partial class GameSession
    {
        private WallPicker _wallPicker = null!;

        /// <summary>Für den Probelauf.</summary>
        public WallPicker WallPicker => _wallPicker;

        private void ConnectWalls()
        {
            AddChild(_wallPicker = new WallPicker());
            _player.WallMenuRequested += (title, choices, now, chosen) =>
            {
                if (_hud.DeathVisible) return;
                _wallPicker.Open(title, choices, now, chosen);
                MouseCapture.Release();
            };
        }

        /// <summary>Was auf der angeschauten Seite liegt.</summary>
        private string OverlayLine(RayHit hit) =>
            _client.World.OverlayAt(hit.Block, StorageParts.FaceOf(hit.NormalX, hit.NormalY, hit.NormalZ)) is > 0 and var entry ? Overlays.NameOf(entry) : "";

        /// <summary>Was die Tasten mit Farbe, Moos, Messer oder Meißel an dieser Wand tun; falsch, wenn hier nichts davon gilt.</summary>
        private void WallHints(Action<GameAction, string> say)
        {
            if (_player.WallJob is { } job)
            {
                if (!_player.WallNoRoom) say(GameAction.Use, job);
                say(GameAction.ToolMode, _player.HoldsMosaic ? "Mosaik entwerfen" : _player.HoldsReliefChisel ? "mit Umschalt Relief wählen" : "Muster wählen");
            }
            if (_player.ScrapesHere) say(GameAction.Attack, "Auflage abwischen");
        }
    }
}

namespace Selfcraft.Game.Player
{
    public partial class PlayerController
    {
        /// <summary>F mit Farbe, Moos, Meißel oder Messer in der Hand: Titel, Auswahl, was gerade gewählt ist, und wohin damit.</summary>
        public event Action<string, IReadOnlyList<WallChoice>, int, Action<int>>? WallMenuRequested;

        /// <summary>Zuletzt gewähltes Muster je Sorte (<see cref="SortOf"/>).</summary>
        private readonly Dictionary<int, int> _wallLooks = new();

        private const int CarvingSort = -3;
        private static readonly Dictionary<(int Number, int Hue), Texture2D> WallPictures = new();

        /// <summary>Alle Malfarben teilen eine Wahl, alle Putzfarben ebenso.</summary>
        private static int SortOf(ushort item) => HearthIds.IsStaves(item) ? -4 : OverlayItems.PigmentHue(item) > 0 ? -1 : ItemRegistry.Tool(item)?.Kind == ToolKind.Chisel ? -2 : item >= OverlayItems.Plaster0 && OverlayItems.Is(item) ? OverlayItems.Plaster0 : item;

        /// <summary>Welches Muster der Gegenstand in der Hand anbrächte; null, wenn er dafür nicht taugt.</summary>
        public OverlayLook? WallLook
        {
            get
            {
                ushort item = _client.Inventory.SelectedStack.Id;
                var looks = OverlayItems.LooksOf(item);
                if (HearthIds.IsStone(item)) return Mosaics.Look;
                return looks.Count == 0 ? null : Overlays.Look(_wallLooks.GetValueOrDefault(SortOf(item), looks[0].Number));
            }
        }

        public int CarvingPattern => _wallLooks.GetValueOrDefault(CarvingSort);

        /// <summary>Muster wählen, wie im Fenster (auch für den Probelauf).</summary>
        public void ChooseLook(int number) => _wallLooks[SortOf(_client.Inventory.SelectedStack.Id)] = number;

        public void ChooseCarving(int pattern) => _wallLooks[CarvingSort] = pattern;

        public bool HoldsReliefChisel => WallLook is { Group: OverlayGroup.Relief };

        private bool HoldsKnife => ItemRegistry.Tool(_client.Inventory.SelectedStack.Id)?.Kind == ToolKind.Knife;

        private bool AimsAtCarvable => TargetCreature is null && Target is { } t && HoldsKnife && CarvedLogs.CanCarve(_client.World.GetBlock(t.Block));

        private static int SideOf(RayHit hit) => StorageParts.FaceOf(hit.NormalX, hit.NormalY, hit.NormalZ);

        /// <summary>Kann das Muster in der Hand an die angeschaute Seite?</summary>
        private bool LookFits(RayHit hit, OverlayLook look)
        {
            ushort block = _client.World.GetBlock(hit.Block);
            return SideOf(hit) >= 0 && Overlays.Fits(block, look.Group) && !BlockRegistry.Get(block).Interactable
                && (look.Group != OverlayGroup.Relief || ItemRegistry.Tool(_client.OffHand.Id)?.Kind == ToolKind.Hammer);
        }

        /// <summary>Was die rechte Taste hier mit Farbe, Moos, Meißel oder Messer täte, für die Tastenhilfe.</summary>
        public string? WallJob => TargetCreature is not null || Target is not { } hit ? null
            : WallLook is { } look && LookFits(hit, look) ? (Overlays.IsDrawn(look.Group) ? "malen" : look.Group == OverlayGroup.Relief ? "Relief meißeln" : look.Group == OverlayGroup.Parquet ? "verlegen" : look.Group == OverlayGroup.Mosaic ? MosaicJob(hit) : "anbringen")
            : AimsAtCarvable ? "schnitzen" : null;

        /// <summary>Das gewählte Muster hat hier keinen Platz (die Vorschau ist rot).</summary>
        public bool WallNoRoom { get; private set; }

        /// <summary>Käme die Auflage auf der angeschauten Seite mit dem ab, was man in der Hand hat?</summary>
        public bool ScrapesHere => TargetCreature is null && _playerAim < 0 && Target is { } hit && SideOf(hit) is >= 0 and var face && _client.World.OverlayAt(hit.Block, face) is > 0 and var entry
            && (_client.Creative || Core.Content.PantryRules.Dissolves(_client.Inventory.SelectedStack, Overlays.LookOf(entry).Group) || OverlayItems.Removes(ItemRegistry.Tool(_client.Inventory.SelectedStack)?.Kind, Overlays.LookOf(entry).Group));

        /// <summary>Linksklick auf eine Auflage nimmt erst sie ab. Der Block dahinter kommt mit dem nächsten Druck.</summary>
        private bool ScrapeWall()
        {
            if (!ScrapesHere || Target is not { } hit) return false;
            SwingHand();
            _client.SendContent(new OverlayScrapeMsg(hit.Block, (byte)SideOf(hit)));
            return _aloneHeld = true;
        }

        partial void WallClick(ItemStack held, int? creature, RayHit? hit, ref bool done)
        {
            // Mit Umschalt legt man Dinge ab, wie überall
            if (done || creature is not null || hit is not { } at || KeyMap.Held(GameAction.Sneak)) return;
            if (AimsAtCarvable) _client.SendContent(new CarveLogMsg(at.Block, (byte)CarvingPattern));
            else if (HoldsMosaic && WallLook is { } stones && LookFits(at, stones)) LayMosaic(at);
            else if (WallLook is { } look && LookFits(at, look)) _client.SendContent(new OverlayPutMsg(at.Block, (byte)SideOf(at), (ushort)look.Number));
            else return;
            SwingHand();
            _placeTimer = 1e9; // einmal je Druck
            done = true;
        }

        /// <summary>F: das Fenster mit den Mustern. Beim Meißel nur mit Umschalt, sonst wählt F dort die Breite.</summary>
        private bool AskWallLook()
        {
            ushort item = _client.Inventory.SelectedStack.Id;
            if (HoldsMosaic) return AskMosaic();
            if (AimsAtCarvable)
            {
                ushort log = _client.World.GetBlock(Target!.Value.Block);
                if (CarvedLogs.Is(log)) log = CarvedLogs.LogOf(log);
                WallMenuRequested?.Invoke("Schnitzen", [.. Enumerable.Range(0, CarvedLogs.Patterns).Select(p =>
                    new WallChoice(p, CarvedLogs.Names[p].Name, PictureOf((-1000 - p, log), 1, 1, () => WallArt.Carving(p, log))))], CarvingPattern, ChooseCarving);
                return true;
            }
            var looks = OverlayItems.LooksOf(item);
            if (looks.Count == 0 || looks[0].Group == OverlayGroup.Relief && !KeyMap.Held(GameAction.Sneak)) return false;
            WallMenuRequested?.Invoke(looks[0].Group == OverlayGroup.Relief ? "Relief meißeln" : ItemRegistry.Get(item).Name, [.. looks.Select(l =>
            {
                int hue = OverlayItems.HueFor(item, l);
                string name = l.Name.StartsWith("Relief: ") ? l.Name["Relief: ".Length..] : l.Name;
                return new WallChoice(l.Number, name, PictureOf((l.Number, hue), WallArt.Size(l).Wide, WallArt.Size(l).High, () => WallArt.Picture(l, hue, BlockRegistry.TileStone)), WallArt.GroupName(l.Group));
            })], WallLook!.Number, ChooseLook);
            return true;
        }

        private static Texture2D PictureOf((int, int) key, int wide, int high, Func<byte[]> paint)
        {
            const int T = Selfcraft.Core.Meshing.TextureAtlas.TileSize;
            if (!WallPictures.TryGetValue(key, out var picture))
                WallPictures[key] = picture = ImageTexture.CreateFromImage(Image.CreateFromData(wide * T, high * T, false, Image.Format.Rgba8, paint()));
            return picture;
        }

        // ---------------- Vorschau ----------------

        private MeshInstance3D? _wallGhost;
        private StandardMaterial3D? _ghostPaint;

        /// <summary>Zeigt blass, wohin das gewählte Muster käme; rot, wo kein Platz ist. Verschwindet, sobald dort schon etwas hängt.</summary>
        private void ShowWallGhost()
        {
            var look = ControlsActive && !Bare ? WallLook : null;
            bool show = look is not null && TargetCreature is null && Target is { } t && LookFits(t, look) && _client.World.OverlayAt(t.Block, SideOf(t)) == 0;
            WallNoRoom = false;
            if (!show)
            {
                if (_wallGhost is not null) _wallGhost.Visible = false;
                return;
            }
            if (_wallGhost is null)
            {
                _ghostPaint = new StandardMaterial3D
                {
                    ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, Transparency = BaseMaterial3D.TransparencyEnum.Alpha, TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
                    CullMode = BaseMaterial3D.CullModeEnum.Disabled,
                };
                AddChild(_wallGhost = new MeshInstance3D { Mesh = new QuadMesh(), MaterialOverride = _ghostPaint, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
            }
            var hit = Target!.Value;
            int face = SideOf(hit), hue = OverlayItems.HueFor(_client.Inventory.SelectedStack.Id, look!), turn = look!.Free ? 0 : Overlays.TurnFor(face, Doors.FacingFromYaw(_body.Yaw));
            var cells = Overlays.Layout(look, hit.Block, face, turn, hue).Select(c => c.Pos).ToList();
            var (ox, oy, oz) = Overlays.Out(face);
            bool free = cells.All(c => Overlays.Fits(_client.World.GetBlock(c), look.Group) && _client.World.OverlayAt(c, face) == 0 && !BlockRegistry.Hides(_client.World.GetBlock(c.Offset(ox, oy, oz))));
            WallNoRoom = !free;
            var (right, down) = Overlays.Steps(face, turn);
            var x = new Vector3(right.X, right.Y, right.Z);
            var y = -new Vector3(down.X, down.Y, down.Z);
            var z = new Vector3(ox, oy, oz);
            Vector3 middle = (_renderer.ToLocal(cells[0]) + _renderer.ToLocal(cells[^1])) / 2 + Vector3.One / 2;
            _wallGhost.Visible = true;
            _wallGhost.Transform = new Transform3D(new Basis(x * look.Wide, y * look.High, z), middle + z * 0.512f);
            // ohne Platz in heller Kreide, rot eingefärbt: Kohle bliebe schwarz und auf dunklem Fels unsichtbar
            int shown = free || !Overlays.IsDrawn(look.Group) ? hue : Overlays.Chalk;
            _ghostPaint!.AlbedoTexture = look.Group == OverlayGroup.Mosaic ? MosaicPicture : look.Group == OverlayGroup.Parquet ? ParquetPicture(look, hit.Block, face, turn, hue) : PictureOf((look.Number, -1 - shown), look.Wide, look.High, () => WallArt.Picture(look, shown, -1));
            _ghostPaint.AlbedoColor = (free ? new Color(1, 1, 1) : new Color(1, 0.3f, 0.25f)) with { A = 0.72f + 0.2f * MathF.Sin(Time.GetTicksMsec() * 0.005f) }; // atmet, damit man es nicht für fertig hält
        }
    }
}
