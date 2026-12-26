using Selfcraft.Core.Client;

namespace Selfcraft.Game;

/// <summary>
/// Einstellungen, Teil Tasten: die Belegungen aus <see cref="KeyActions"/>, Abschnitt „keys“ in settings.cfg. Gespeichert wird nur, was von der Vorgabe abweicht.
/// </summary>
public static partial class GameSettings
{
    private const string KeySection = "keys";
    private static KeyBindings? _binds;

    /// <summary>Was gerade belegt ist; ändern nur über <see cref="Bind"/> und <see cref="ResetBinding"/>.</summary>
    public static KeyBindings Binds
    {
        get
        {
            if (_binds is not null) return _binds;
            _binds = KeyBindings.Read(id => File.HasSectionKey(KeySection, id) ? File.GetValue(KeySection, id).AsString() : null);
            KeyTexts.Use(_binds);
            return _binds;
        }
    }

    /// <summary>Legt eine Aktion um; falsch, wenn das nicht geht.</summary>
    public static bool Bind(GameAction action, KeyBind bind)
    {
        var before = Binds[action];
        if (!Binds.Set(action, bind)) return false;
        if (Binds[action] != before) Keep(action);
        return true;
    }

    public static void ResetBinding(GameAction action)
    {
        if (Binds.IsDefault(action)) return;
        Binds.Reset(action);
        Keep(action);
    }

    public static void ResetBindings()
    {
        foreach (var action in KeyActions.All) ResetBinding(action.Action);
        if (!File.HasSection(KeySection)) return;
        File.EraseSection(KeySection); // auch, was als unlesbar ohnehin nichts bewirkt hat
        _optionsUnsaved = SaveAfter;
    }

    /// <summary>Welche Zeilen der Abschnitt „keys“ hat (für die Probe).</summary>
    public static string[] StoredKeys => File.HasSection(KeySection) ? File.GetSectionKeys(KeySection) : [];

    private static void Keep(GameAction action)
    {
        string id = KeyActions.Of(action).Id;
        if (!Binds.IsDefault(action)) File.SetValue(KeySection, id, Binds[action].Write());
        else if (File.HasSectionKey(KeySection, id)) File.EraseSectionKey(KeySection, id);
        _optionsUnsaved = SaveAfter;
        Version++;
        KeyTexts.Changed();
    }
}
