using System;
using System.Collections.Generic;
using Godot;
using Selfcraft.Core.Audio;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;
using Selfcraft.Game.Ui;
using GameAction = Selfcraft.Core.Client.GameAction;

// Die Spielseite des Pakets Hearth: Infozeile und Tasten am Kachelofen, Mosaik entwerfen und legen, Vorschau des Parketts.

namespace Selfcraft.Game
{
    public partial class GameSession
    {
        private MosaicWindow _mosaicWindow = null!;

        /// <summary>Für den Probelauf.</summary>
        public MosaicWindow MosaicWindow => _mosaicWindow;

        private void ConnectHearth()
        {
            AddChild(_mosaicWindow = new MosaicWindow(_client));
            _mosaicWindow.Closed += RecaptureAfterWindows;
            _mosaicWindow.Designed += p => _player.Mosaic = p;
            _mosaicWindow.Clicked += () => Touch.Play(Sound.PlaceStone, 0.35f, 2.1f);
            _player.MosaicWanted += under => OpenStudio(() => _mosaicWindow.Open(_player.Mosaic, under));
        }

        /// <summary>Wärme und Restzeit des Kachelofens; Bank und Aufsatz zeigen den Ofen, an dem sie stehen.</summary>
        private string HearthLine(BlockPos at, ushort block) => !HearthIds.IsMass(block) || TileStove.Find(_client.World.GetBlock, at) is not { Fires: [var fire, ..] } ? ""
            : TileStove.Line(_client.Displays.GetValueOrDefault(fire));

        /// <summary>Was die rechte Taste an Feuerraum und Ofenbank tut; null: nichts davon.</summary>
        private string? HearthHint(BlockPos at, ushort block, ItemStack held)
        {
            bool sneak = KeyMap.Held(GameAction.Sneak);
            if (HearthIds.IsBench(block)) return !sneak ? "hinsetzen, mit Umschalt hinlegen" : held.IsEmpty ? "hinlegen" : null;
            if (!HearthIds.IsFirebox(block) || sneak) return null;
            if (Selfcraft.Core.Server.GameServer.IsIgniter(held.Id)) return HearthIds.IsLit(block) ? null : "anzünden (halten)";
            if (held.IsEmpty) return TileStove.View(_client.Displays.GetValueOrDefault(at)) is { Fuel.IsEmpty: false } ? "Brennstoff herausnehmen" : null;
            return FireRules.FuelSeconds(held.Id) > 0 ? "Brennstoff hineinlegen" : null;
        }
    }
}

namespace Selfcraft.Game.Player
{
    public partial class PlayerController
    {
        /// <summary>F mit Mosaiksteinen: das Fenster öffnen; liegt an der angeschauten Stelle schon ein Mosaik, kommt es mit.</summary>
        public event Action<byte[]?>? MosaicWanted;

        /// <summary>Das entworfene Bild; leer, bis man eines gemacht hat.</summary>
        public byte[]? Mosaic
        {
            get => _mosaic;
            set => (_mosaic, _mosaicPicture) = (value is not null && Mosaics.Valid(value) ? [.. value] : null, null);
        }

        private byte[]? _mosaic;
        private ImageTexture? _mosaicPicture;

        public bool HoldsMosaic => HearthIds.IsStone(_client.Inventory.SelectedStack.Id);

        private string MosaicJob(RayHit hit) => Mosaic is null ? "Mosaik entwerfen" : _client.World.OverlayAt(hit.Block, SideOf(hit)) is > 0 and var entry && Mosaics.Is(entry) ? "Mosaik umlegen" : "Mosaik legen";

        private Texture2D? MosaicPicture => Mosaic is null ? null
            : _mosaicPicture ??= ImageTexture.CreateFromImage(Image.CreateFromData(MosaicArt.Wide, MosaicArt.Wide, false, Image.Format.Rgba8, MosaicArt.Picture(Mosaic)));

        private bool AskMosaic()
        {
            MosaicWanted?.Invoke(Target is { } t && SideOf(t) is >= 0 and var face ? Mosaics.PictureAt(_client.World.OverlaysAt(t.Block) ?? new ushort[Overlays.Faces], face) : null);
            return true;
        }

        private void LayMosaic(RayHit at)
        {
            if (Mosaic is { } picture) _client.SendContent(new MosaicPutMsg(at.Block, (byte)SideOf(at), picture));
            else AskMosaic();
        }

        /// <summary>Genau das Feld des Parketts, das hier hinkäme.</summary>
        private static Texture2D ParquetPicture(OverlayLook look, BlockPos at, int face, int turn, int wood)
        {
            int tile = Parquet.TileAt(Overlays.Entry(look.Number, turn, wood), face, at.X, at.Y, at.Z);
            return PictureOf((-5000 - tile, wood), 1, 1, () => ChunkMesher.CoverImage(ChunkMesher.ParquetCode(tile, wood, 0)));
        }
    }
}
