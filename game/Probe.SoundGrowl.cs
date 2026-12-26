using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Audio;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>Das Knurren von Wolf und Bär am Ohr, auf freier Bahn aufgenommen, gegen die eigenen Schritte auf Gras.</summary>
public partial class Probe
{
    /// <summary>Auf 15 Blöcke und weiter darf das Knurren nie lauter sein als die eigenen Schritte beim Gehen: Es warnt, aber es erschreckt nicht.</summary>
    private async Task SoundGrowl(GameSession s)
    {
        const int Far = 44; // so lang ist die freie Bahn
        var server = s.Server!;
        s.SetInventoryOpen(false);
        var feet = await BuildingSite(s);
        var lane = new List<(BlockPos, ushort)>();
        for (int a = 0; a <= Far; a++)
        for (int b = -3; b <= 3; b++)
        for (int up = -1; up <= 8; up++) lane.Add((feet.Offset(-a, up, b), up < 0 ? Soil.Grass(2) : BlockIds.Air));
        server.SetBlocks([.. lane]);
        var stand = new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 0.5);
        void Forward(bool down) => Input.ParseInputEvent(new InputEventKey { Device = MouseCapture.ProbeDevice, PhysicalKeycode = Key.W, Keycode = Key.W, Pressed = down });
        void Stand()
        {
            s.Player.Teleport(stand);
            s.Player.Body.Yaw = Math.PI / 2; // Blick nach −X
            s.Player.Body.Pitch = 0;
        }
        var quiet = s.Listening.Where(n => n is not Audio.Hearing).ToArray();
        foreach (var node in quiet) node.ProcessMode = ProcessModeEnum.Disabled;
        foreach (var bed in Enum.GetValues<Sound>().Where(b => s.Audio.BedLevel(b) > 0)) s.Audio.SetBed(bed, 0);
        s.Audio.Steady = true; // ohne Streuung: Sie macht einen Klang nur leiser
        try
        {
            FullVolume();
            Stand();
            await Seconds(4);
            var (still, rate) = await Record(1);
            double floor = Loudness.Of(still, rate, 2);
            if (floor > -60) Fail($"Knurren: Auf der Bahn ist es nicht still ({floor:0.0} LUFS)");

            // Gehen mit gedrückter Taste, die lautesten 400 ms wie beim Knurren
            int before = Heard(s, Sound.StepGrass);
            Forward(true);
            await Seconds(0.7);
            double steps = Loudness.Of((await Record(3)).Samples, rate, 2);
            Forward(false);
            int walked = Heard(s, Sound.StepGrass) - before;
            Note($"Eigene Schritte auf Gras: {steps:0.0} LUFS, {walked} Schritte; Stille {floor:0.0}");
            if (walked < 4) Fail($"Knurren: nur {walked} eigene Schritte");
            Stand();
            await Seconds(1);

            foreach (var (growl, high) in new[] { (Sound.WolfGrowl, 0.7), (Sound.BearGrowl, 1.0) })
                foreach (int blocks in new[] { 5, 15, 40 })
                {
                    var at = stand + new Vec3d(-blocks, high, 0);
                    double loudest = Loudness.Silence, softest = 0;
                    for (int variant = 0; variant < Sounds.Info(growl).Variants; variant++)
                    {
                        s.Audio.OnlyVariant = variant;
                        var record = Record(Audio.SoundBank.Longest(growl) + 0.4);
                        s.Audio.Play(growl, at);
                        double got = Loudness.Of((await record).Samples, rate, 2);
                        (loudest, softest) = (Math.Max(loudest, got), Math.Min(softest, got));
                    }
                    Feed();
                    double walls = s.Hearing.Walls(at);
                    Note($"{growl,-10} auf {blocks,2} Blöcke: {softest:0.0} bis {loudest:0.0} LUFS, gegen die Schritte {loudest - steps:+0.0;-0.0} dB (gerechnet {Sounds.Level(growl) + Loudness.ToDb(Sounds.Carry(growl, (at - s.Hearing.Ear).Length)):0.0})");
                    if (walls > 0.5) Fail($"{growl} auf {blocks} Blöcke: Es steht etwas dazwischen ({walls:0} dB)");
                    if (blocks >= 15 && loudest > steps) Fail($"{growl} ist auf {blocks} Blöcke lauter als die eigenen Schritte ({loudest:0.0} gegen {steps:0.0} LUFS)");
                }
        }
        finally
        {
            Forward(false);
            s.Audio.OnlyVariant = null;
            s.Audio.Steady = false;
            foreach (var node in quiet) node.ProcessMode = ProcessModeEnum.Inherit;
            Home(s, stand);
        }
        await Seconds(2);
    }
}
