using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Players;
using Selfcraft.Core.World;
using Model = Selfcraft.Game.Player.PlayerModel;

namespace Selfcraft.Game;

/// <summary>
/// Eigene Figur: erst der Editor im Hauptmenü (vor dem Weltstart), dann in der Welt eine Reihe verschiedener Figuren, ein Mitspieler
/// mit eigenem Aussehen und die eigene Hand.
/// </summary>
public partial class Probe
{
    /// <summary>Editor öffnen, ein paar Dinge ändern, Bilder machen und speichern (im Probelauf nur im Speicher).</summary>
    private async Task CharacterMenu()
    {
        var menu = _main.Menu ?? throw new Exception("kein Hauptmenü");
        var screen = menu.OpenCharacter();
        await Seconds(1);
        Shot("figur_1_editor");
        screen.Choose(Feature.Build, (int)BodyBuild.Slim);
        screen.Choose(Feature.Hair, (int)HairStyle.Braid);
        screen.Choose(Feature.HairColor, 6);
        screen.Choose(Feature.Eyes, 3);
        await Seconds(0.6);
        Shot("figur_2_geaendert");
        screen.ZoomFace(true);
        await Seconds(0.6);
        Shot("figur_3_gesicht");
        screen.ZoomFace(false);
        screen.Turn(MathF.PI);
        await Seconds(0.6);
        Shot("figur_4_ruecken");
        screen.Turn(-MathF.PI);
        var chosen = screen.Look;
        screen.Finish(true);
        if (GameSettings.Look != chosen) Fail("Figur: die Wahl wurde nicht gespeichert");
        await Seconds(0.6);
        Shot("figur_5_menu");
    }

    private async Task CharacterLook(GameSession s)
    {
        var server = s.Server!;
        var feet = s.Player.WorldPosition.ToBlockPos();
        var stand = new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 0.5);

        var area = new Dictionary<BlockPos, ushort>();
        for (int x = -8; x <= 8; x++)
        for (int z = -8; z <= 6; z++)
        {
            area[feet.Offset(x, -1, z)] = BlockIds.Planks;
            for (int up = 0; up <= 5; up++) area[feet.Offset(x, up, z)] = BlockIds.Air;
        }
        for (int x = -7; x <= 7; x++)
        for (int y = 0; y <= 4; y++)
            area[feet.Offset(x, y, -5)] = BlockIds.Stone;
        s.SetInventoryOpen(false);
        server.ClearInventoryForTest("Probe");
        server.SetSatietyForTest("Probe", 1400);
        s.Client.SendChat("/heilen");
        s.Client.SendChat("/wetter klar");
        s.Client.SendChat("/zeit 12");
        server.RemoveCreaturesNearForTest(stand, 40);
        server.SetBlocks([.. area.Select(p => (p.Key, p.Value))]);
        await Seconds(1.5);

        void Look(Vec3d from, Vec3d to)
        {
            s.Player.Body.Position = from;
            double x = to.X - from.X, y = to.Y - (from.Y + 1.62), z = to.Z - from.Z;
            s.Player.Body.Yaw = MathF.Atan2((float)-x, (float)-z);
            s.Player.Body.Pitch = Math.Atan2(y, Math.Sqrt(x * x + z * z));
        }

        // ---------------- eine Reihe: alle Frisuren, dazu Bärte, Staturen und Farben ----------------
        Appearance Dressed(int i)
        {
            var look = default(Appearance).With(Feature.Hair, i).With(Feature.Beard, i % 2 == 0 ? 0 : (i + 1) / 2 + 1)
                .With(Feature.HairColor, i).With(Feature.Skin, i).With(Feature.Eyes, i);
            return look.With(Feature.Build, i % 2);
        }

        var row = new List<Model>();
        for (int i = 0; i < Appearance.ChoicesOf(Feature.Hair).Count; i++)
        {
            var figure = new Model(Dressed(i)) { Position = s.Renderer.ToLocal(new Vec3d(feet.X + 0.5 + (i - 4) * 0.95, feet.Y, feet.Z - 3.0)) };
            figure.Rotation = new Vector3(0, MathF.PI, 0); // zur Kamera
            s.AddChild(figure);
            row.Add(figure);
        }
        Look(new Vec3d(feet.X + 0.5, feet.Y + 0.1, feet.Z + 1.6), new Vec3d(feet.X + 0.5, feet.Y + 1.0, feet.Z - 3.0));
        await Seconds(1);
        Shot("figur_6_reihe");
        Look(new Vec3d(feet.X - 2.0, feet.Y, feet.Z - 1.2), new Vec3d(feet.X - 2.0, feet.Y + 1.35, feet.Z - 3.0));
        await Seconds(0.6);
        Shot("figur_7_nah_links");
        Look(new Vec3d(feet.X + 2.0, feet.Y, feet.Z - 1.2), new Vec3d(feet.X + 2.0, feet.Y + 1.35, feet.Z - 3.0));
        await Seconds(0.6);
        Shot("figur_8_nah_rechts");
        foreach (var figure in row)
        {
            figure.Rotation = Vector3.Zero;
            figure.SetLegs(0.45f);
        }
        Look(new Vec3d(feet.X + 0.5, feet.Y + 0.1, feet.Z + 1.6), new Vec3d(feet.X + 0.5, feet.Y + 1.0, feet.Z - 3.0));
        await Seconds(0.6);
        Shot("figur_9_reihe_hinten_im_schritt");
        foreach (var figure in row) figure.QueueFree();

        // ---------------- ein Mitspieler mit eigenem Aussehen ----------------
        var bernds = default(Appearance).With(Feature.Beard, (int)BeardStyle.Full).With(Feature.Hair, (int)HairStyle.Tousled)
            .With(Feature.HairColor, 1).With(Feature.Skin, 3);
        using (var bernd = GameClient.Connect("127.0.0.1", server.Port, "Bernd", TimeSpan.FromSeconds(10), bernds))
        {
            void PollBernd() => bernd.Poll(_ => { });
            GetTree().ProcessFrame += PollBernd;
            try
            {
                await Until(() => s.Others.Count == 1, 5, "Bernd ist zu sehen");
                var spot = new Vec3d(feet.X + 0.5, feet.Y, feet.Z - 2.0);
                var from = bernd.StartPosition;
                int steps = 10 + (int)Math.Sqrt((spot.X - from.X) * (spot.X - from.X) + (spot.Z - from.Z) * (spot.Z - from.Z));
                for (int k = 1; k <= steps; k++)
                {
                    bernd.SendMove(from + (spot - from) * (k / (double)steps), MathF.PI, 0);
                    await Seconds(0.05);
                }
                server.SetSlotForTest("Bernd", 0, new ItemStack(BlockIds.Torch, 1));
                await Until(() => bernd.Inventory[0].Id == BlockIds.Torch, 4, "Bernd hat die Fackel");
                bernd.SelectSlot(0);
                await Until(() => s.Others.HeldShown(bernd.PlayerId).Main == BlockIds.Torch, 4, "Figur zeigt die Fackel");
                Look(new Vec3d(spot.X + 0.9, feet.Y, spot.Z + 1.7), new Vec3d(spot.X - 0.1, feet.Y + 1.1, spot.Z));
                await Seconds(0.8);
                Shot("figur_10_mitspieler");
                Look(new Vec3d(spot.X + 1.9, feet.Y, spot.Z + 0.2), new Vec3d(spot.X, feet.Y + 1.0, spot.Z));
                await Seconds(0.6);
                Shot("figur_11_mitspieler_seite");
            }
            finally { GetTree().ProcessFrame -= PollBernd; }
        }
        await Until(() => s.Others.Count == 0, 5, "Bernd ist wieder weg");

        // ---------------- die eigene Hand trägt Haut und Ärmel aus dem Editor ----------------
        Look(stand, new Vec3d(feet.X + 0.5, feet.Y + 1.3, feet.Z - 3.0));
        await Seconds(0.8);
        Shot("figur_12_hand");
        s.Player.Body.Position = stand;
    }
}
