using System.Collections.Generic;
using Selfcraft.Core.Content.Wool;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;
using Selfcraft.Game.World;

namespace Selfcraft.Game;

/// <summary>Paket Wool im Spiel: Spinnrad, Webstühle, Maschinen und Bettdecken zeichnen, ihre Klänge und Tastenhinweise.</summary>
public partial class GameSession
{
    /// <summary>Bewegtes an Spinnrad, Webstühlen und Maschinen, Decken auf Betten.</summary>
    public WoolRenderer Wools { get; private set; } = null!;

    private void ConnectWool()
    {
        AddChild(Wools = new WoolRenderer(_client, _renderer, _rotors));
        Wools.Beat += (at, sound, pitch) => _audio.Play(sound, at, 0.7f, pitch);
    }

    /// <summary>Was ein Rechtsklick an einem Gerät oder mit einer Wolldecke tut; null: nichts Besonderes.</summary>
    private string? WoolHint(Core.Math.BlockPos at, ushort block, ushort held)
    {
        if (held == WoolIds.Blanket && Sleeping.IsFoot(block) | Sleeping.IsHead(block)) return "Decke auflegen";
        if (!WoolIds.Is(block)) return null;
        var part = WoolIds.Of(block).Kind.Part;
        if (WoolWorks.Takes(part, held)) return "Material auflegen";
        var view = WoolWorks.View(_client.Displays.GetValueOrDefault(WoolIds.Main(at, block)));
        if (held != 0 || view.IsEmpty) return null;
        if (!view.Out.IsEmpty) return WoolIds.Of(block).Kind.HasShaft || WoolWorks.Running(part, view.In, view.Out) is null ? "herausnehmen" : "herausnehmen, dann halten";
        return WoolIds.Of(block).Kind.HasShaft || WoolWorks.Running(part, view.In, view.Out) is null ? "abnehmen, mit Umschalt" : part == WoolPart.Wheel ? "spinnen (halten)" : "weben (halten)";
    }

    /// <summary>Was darauf liegt, steht beim Feld unten links.</summary>
    private static Core.Math.BlockPos WoolFoot(Core.Math.BlockPos at, ushort block) => WoolIds.Is(block) ? WoolIds.Main(at, block) : HandFed.Foot(at, block);
}
