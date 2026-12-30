using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Selfcraft.Core.Items;
using Selfcraft.Core.Meshing;
using Selfcraft.Game.World;

namespace Selfcraft.Game;

/// <summary>
/// Vorarbeit für die Fenster: Was beim ersten Öffnen das Bild anhielte (Felder der Gegenstandsliste, Bilder der Vorlagen am Amboss und am Werkstück),
/// entsteht schon beim Laden oder danach in kleinen Stücken nebenher.
/// </summary>
public partial class GameSession
{
    /// <summary>So lange darf ein Bild höchstens daran arbeiten (Millisekunden).</summary>
    private const double WarmPerFrame = 0.8;

    private readonly Queue<ushort> _coldIcons = new(PickerItems());
    private bool _windowsWarm;

    /// <summary>Alles, was eine Vorlagenwahl zeigt.</summary>
    private static IEnumerable<ushort> PickerItems() => Forging.All.Select(r => r.Output.Id).Concat(Core.Items.Workpieces.All.Select(r => r.Output.Id)).Distinct();

    /// <summary>Im Hintergrund zuerst die Bilder der Vorlagen zeichnen, vor allen anderen (<see cref="BodyIcons.Prepare"/>).</summary>
    private static void DrawPickerIcons()
    {
        foreach (ushort id in PickerItems())
            if (BodyIcons.Subject(id) is not 0 and var seen) BodyIcons.Image(seen);
    }

    private void WarmWindows()
    {
        if (!_windowsWarm) ShowWindowsOnce();
        WarmIcons();
    }

    /// <summary>Hinter dem Ladebild je Bild ein Fenster einmal durchsichtig zeigen; so lange (rund zehn Bilder) bleibt es stehen.</summary>
    private void ShowWindowsOnce()
    {
        if (_inventory.Warm() || _smith.Warm()) return;
        _work.Warm();
        _windowsWarm = true;
    }

    private void WarmIcons()
    {
        long from = Stopwatch.GetTimestamp();
        while (_coldIcons.TryPeek(out ushort id) && Stopwatch.GetElapsedTime(from).TotalMilliseconds < WarmPerFrame)
        {
            if (BodyIcons.Subject(id) is not 0 and var seen && !BodyIcons.IsDrawn(seen)) return; // der Hintergrund zeichnet noch daran
            _coldIcons.Dequeue();
            BlockMaterials.Icon(id);
        }
    }
}
