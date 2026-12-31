using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Game.Pad;

namespace Selfcraft.Game;

/// <summary>Kommt jede Einstellung des Gamepads an? Gehört zum Schritt „Settings“ (<c>Probe.Settings.cs</c>).</summary>
public partial class Probe
{
    private void AddPadChecks(Dictionary<GameOption, Func<double, Task<bool>>> checks, GameSession s)
    {
        // Ein Stick, kurz gehalten: was in der Zeit herauskommt
        async Task<T> Push<T>(JoyAxis axis, float value, Func<T> read)
        {
            await PadHit(JoyButton.LeftShoulder, JoyButton.RightShoulder); // ab jetzt gilt das Gamepad
            PadAxis(axis, value);
            await Seconds(0.1);
            var got = read();
            PadAxis(axis, 0);
            await Seconds(0.1);
            return got;
        }

        checks[GameOptions.PadLook] = async v => Math.Abs(await Push(JoyAxis.RightX, 1, () => PadDriver.Turn.X) - v) < 0.01;
        checks[GameOptions.PadCurve] = async v =>
        {
            float half = await Push(JoyAxis.RightX, 0.575f, () => PadDriver.Turn.X); // genau die Mitte zwischen toter Zone und Anschlag
            Note($"  Kennlinie {v}: halber Ausschlag gibt {half:0.000}");
            return Math.Abs(half - Math.Pow(0.5, v)) < 0.03;
        };
        checks[GameOptions.PadDead] = async v =>
            await Push(JoyAxis.RightX, (float)v - 0.02f, () => PadDriver.Turn) == Vector2.Zero && (await Push(JoyAxis.RightX, (float)v + 0.15f, () => PadDriver.Turn)).X > 0;
        checks[GameOptions.PadInvert] = async v =>
        {
            s.Player.Body.Pitch = 0;
            double pitch = await Push(JoyAxis.RightY, 1, () => s.Player.Body.Pitch); // Stick zu sich heran
            s.Player.Body.Pitch = 0;
            return pitch != 0 && pitch > 0 == v > 0;
        };
        checks[GameOptions.PadSneakTap] = async v =>
        {
            await PadHit(JoyButton.B);
            bool stays = KeyMap.Held(GameAction.Sneak);
            if (stays) await PadHit(JoyButton.B);
            return stays == v > 0 && !KeyMap.Held(GameAction.Sneak);
        };
        checks[GameOptions.PadPointer] = async v =>
        {
            await PadHit(JoyButton.LeftStick, JoyButton.LeftShoulder); // freier Zeiger: Da bremst kein Feld
            var from = Pad.Pointer;
            ulong start = Time.GetTicksUsec();
            PadAxis(JoyAxis.RightY, -1);
            await Seconds(0.15);
            double speed = Pad.Pointer.DistanceTo(from) / ((Time.GetTicksUsec() - start) / 1e6);
            PadAxis(JoyAxis.RightY, 0);
            await Seconds(0.05);
            await PadHit(JoyButton.LeftStick, JoyButton.LeftShoulder);
            _padSpeeds[v] = speed;
            Note($"  Tempo des Zeigers {v}: {speed:0} Punkte je Sekunde");
            double slowest = _padSpeeds[GameOptions.PadPointer.Steps[0].Value] / GameOptions.PadPointer.Steps[0].Value;
            return speed / v > slowest * 0.75 && speed / v < slowest * 1.33;
        };
        checks[GameOptions.PadSnap] = async v =>
        {
            s.SetInventoryOpen(true);
            await Seconds(0.4);
            var slot = s.InventoryScreen.InventorySlotCenterForProbe(14);
            await PadPoint(s.InventoryScreen.InventorySlotCenterForProbe(12), "erst weg davon"); // sonst steht er noch vom vorigen Mal da
            await PadPoint(slot + new Vector2(14, 14), "neben die Mitte des Felds");
            await Seconds(0.3);
            float off = Pad.Pointer.DistanceTo(slot);
            s.SetInventoryOpen(false);
            await Seconds(0.2);
            Note($"  Zeiger rastet ein {v}: {off:0.0} Punkte neben der Mitte");
            return v > 0 ? off < 2 : off > 8;
        };
        checks[GameOptions.PadRumble] = async v =>
        {
            await PadHit(JoyButton.LeftShoulder, JoyButton.RightShoulder);
            await Seconds(0.2);
            PadRumble.Log.Clear();
            PadRumble.Shake(1, 1, 0.01f);
            return v == 0 ? PadRumble.Log.Count == 0 : PadRumble.Log.Count == 1 && Math.Abs(PadRumble.Log[0].Strong - v) < 0.01;
        };
        checks[GameOptions.PadGlyphs] = async v =>
        {
            await PadHit(JoyButton.LeftShoulder, JoyButton.RightShoulder);
            return KeyTexts.Of(GameAction.Attack).Contains(Selfcraft.Core.Lettering.PadGlyphs.Char(PadButton.RT, v == PadOptions.GlyphsPlayStation));
        };
    }

    private readonly Dictionary<double, double> _padSpeeds = [];
}
