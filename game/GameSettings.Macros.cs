using System.Collections.Generic;
using Selfcraft.Core.Client;

namespace Selfcraft.Game;

/// <summary>Einstellungen, Teil Makros: alle in einem Eintrag von settings.cfg.</summary>
public static partial class GameSettings
{
    private static List<Macro>? _macros;

    /// <summary>Die Makros dieses Spielers. Nach dem Ändern <see cref="SaveMacros"/> aufrufen.</summary>
    public static List<Macro> Macros => _macros ??= Core.Client.Macros.Read((string)File.GetValue("macros", "list", ""));

    public static void SaveMacros()
    {
        File.SetValue("macros", "list", Core.Client.Macros.Write(Macros));
        Save();
    }
}
