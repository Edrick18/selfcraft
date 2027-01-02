using Selfcraft.Core.Content;

namespace Selfcraft.Core.World;

// Gefärbtes Tageslicht hinter Leinen, Pergament, Horn und Butzen (EpochWindows). Nur für das Bild: Die Stärke bleibt, wie sie ist
public sealed partial class LightRegion
{
    /// <summary>
    /// Wie viel vom Himmelslicht einer Stelle nur durch gefärbte Scheiben kommt: über 0 gelblich durch Leinen, Pergament und Horn, unter 0 grünlich durch Butzen,
    /// in 127steln. Null, wenn keine solche Scheibe den Kern des Ausschnitts erreicht. Gilt nur im Kern.
    /// </summary>
    private byte[]? _stain;

    public bool IsStained => _stain is not null;

    /// <summary>−1 (ganz grünlich) bis 1 (ganz gelblich), 0 ungefärbt.</summary>
    public float StainAt(int i) => _stain is null ? 0 : (sbyte)_stain[i] / 127f;

    /// <summary>
    /// Rechnet das Himmelslicht noch einmal, mit den Scheiben einer Farbe als dichter Wand: Was dann fehlt, kam durch sie. Wie bei <see cref="CoolShare"/> zählt
    /// das Verhältnis in der dritten Potenz, so verläuft die Grenze zum weißen Licht weich über mehrere Blöcke.
    /// </summary>
    private void ComputeStain(IChunkSource source)
    {
        if (Blocks.AsSpan().IndexOfAnyInRange(EpochWindows.First, (ushort)(EpochWindows.Box - 1)) < 0) return;
        List<(int At, ushort Id)>? amber = null, green = null;
        for (int i = 0; i < Blocks.Length; i++)
        {
            int step = Blocks.AsSpan(i).IndexOfAnyInRange(EpochWindows.First, (ushort)(EpochWindows.Box - 1));
            if (step < 0) break;
            i += step;
            if (EpochWindows.IsOpen(Blocks[i]) || Sky[i] <= 1 || !ReachesCore(i, Sky[i] + 1)) continue;
            if (EpochWindows.IsBullseye(Blocks[i])) (green ??= []).Add((i, Blocks[i]));
            else (amber ??= []).Add((i, Blocks[i]));
        }
        if (amber is null && green is null) return;
        var stain = Tone();
        var all = Tone();
        Sky.CopyTo(all, 0);
        foreach (var (panes, sign) in new[] { (amber, 1), (green, -1) })
        {
            if (panes is null) continue;
            foreach (var (at, _) in panes) Blocks[at] = BlockIds.Stone;
            Array.Clear(Sky);
            ComputeSky(source);
            foreach (var (at, id) in panes) Blocks[at] = id;
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] <= Sky[i]) continue;
                double clear = (double)Sky[i] / all[i];
                stain[i] = (byte)(sbyte)((sbyte)stain[i] + sign * (int)(127 * (1 - clear * clear * clear)));
            }
        }
        all.CopyTo(Sky, 0);
        SpareTones.Add(all);
        _stain = stain;

        byte[] Tone()
        {
            if (!SpareTones.TryTake(out var t) || t.Length != Blocks.Length) return new byte[Blocks.Length];
            Array.Clear(t);
            return t;
        }
    }
}
