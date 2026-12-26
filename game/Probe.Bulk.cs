using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Körper der Dinge, die kein voller Block sind (<see cref="Bulk"/>): Die Figur läuft mit echter Eingabe gegen Gefäß, Korb, Presse, Achse und Barrenhaufen und bleibt
/// davor stehen, geht über Trog, Legenest und flachen Haufen hinweg und springt auf das Gefäß.
/// </summary>
public partial class Probe
{
    private async Task WalkIntoThings(GameSession s)
    {
        var server = s.Server!;
        var feet = await CleanGround(s);
        ushort copper = Metals.Ingot(Metal.Copper);
        int pile = GroundPiles.PileSize(copper);
        (string Name, ushort Block, ItemStack[] Items)[] things =
        [
            ("gefaess", BlockIds.Vessel, []), ("korb", BlockIds.ReedBasket, []), ("presse", BlockIds.FruitPress, []), ("achse", BlockIds.Axle, []),
            ("haufen_hoch", 0, [new(copper, pile)]), ("trog", BlockIds.Trough, []), ("legenest", BlockIds.Henbox, []), ("haufen_flach", 0, [new(copper, pile / 4)]),
        ];
        BlockPos At(int i) => feet.Offset(-7 + 2 * i, 0, -5);
        await Lay(s, [.. things.Where(t => t.Items.Length > 0).Select(t => (At(Array.IndexOf(things, t)), t.Block, t.Items))]);
        server.SetBlocks([.. things.Select((t, i) => (At(i), t.Block)).Where(p => p.Block != 0)]);
        await Until(() => things.Select((t, i) => (t, i)).All(x => s.Client.World.GetBlock(At(x.i)) is var b && (x.t.Block != 0 ? b == x.t.Block : GroundPiles.Is(b))), 8, "alles steht da");
        server.ClearInventoryForTest("Probe");
        s.Hud.Visible = false;
        LookFrom(s, Spot(feet, 0, 2.2, 1), Spot(feet, 0, 0.2, -5));
        await Seconds(0.8);
        Shot("koerper_00_alle");

        for (int i = 0; i < things.Length; i++)
        {
            var at = At(i);
            double top = Bulk.TopAt(s.Client.World, at);
            bool low = top <= PlayerBody.StepHeight;
            var (reached, highest) = await WalkNorth(s, at, 1.7, 3, low ? 1.1 : 9, jump: false, low ? -1.45 : -0.75, $"koerper_{i + 1:00}_{things[i].Name}");
            Note($"{things[i].Name}: Oberkante {top:0.00}, {(low ? "steigt darüber" : "bleibt davor")}, Weg über die Mitte {reached:0.00}, höchste Stelle {highest:0.00}");
            if (low && (reached < 0.8 || Math.Abs(highest - top) > 0.03)) Fail($"{things[i].Name}: steigt nicht darüber");
            if (!low && (reached > -0.3 || highest > 0.03)) Fail($"{things[i].Name}: geht hindurch oder hinauf");
        }

        // Auf das Gefäß springen und darauf stehen bleiben; aus dem Stand davor, denn mit Anlauf fliegt man darüber hinweg
        var vessel = At(0);
        double lid = Bulk.TopAt(s.Client.World, vessel);
        var (_, jumped) = await WalkNorth(s, vessel, 0.7, 3, -0.1, jump: true, -1.2, null);
        await Seconds(0.8);
        Shot("koerper_10_auf_dem_gefaess");
        double stands = s.Player.Body.Position.Y - vessel.Y;
        Note($"auf das Gefäß gesprungen: steht auf {stands:0.00}, Deckel {lid:0.00}, höchste Stelle {jumped:0.00}");
        if (Math.Abs(stands - lid) > 0.03) Fail("steht nicht auf dem Gefäß");
        s.Hud.Visible = true;
    }

    /// <summary>
    /// Läuft aus <paramref name="from"/> Entfernung mit gedrückter Vorwärtstaste nach Norden auf die Mitte des Blocks zu, bis sie <paramref name="until"/> dahinter
    /// ist oder die Zeit um ist; das Foto entsteht über der Mitte oder am Ende davor. Zurück kommt, wie weit über die Mitte hinaus die Figur kam (negativ: davor)
    /// und wie hoch ihre Füße dabei waren.
    /// </summary>
    private async Task<(double Reached, double Highest)> WalkNorth(GameSession s, BlockPos at, double from, double seconds, double until, bool jump, double pitch, string? shot)
    {
        s.Player.Body.Position = new Vec3d(at.X + 0.5, at.Y, at.Z + 0.5 + from);
        s.Player.Body.Yaw = 0;
        s.Player.Body.Pitch = pitch;
        await Seconds(0.3);
        double highest = 0, reached = double.MinValue;
        bool shown = shot is null;
        s.Player.ProbeInput = new MoveInput(1, 0, jump, false, false);
        for (var end = DateTime.UtcNow.AddSeconds(seconds); DateTime.UtcNow < end && reached < until;)
        {
            s.Player.Body.Yaw = 0;
            await Frame();
            highest = Math.Max(highest, s.Player.Body.Position.Y - at.Y);
            reached = at.Z + 0.5 - s.Player.Body.Position.Z;
            if (shown || reached < -0.1) continue;
            shown = true;
            Shot(shot!);
        }
        s.Player.ProbeInput = null;
        if (!shown) Shot(shot!);
        return (reached, highest);
    }
}
