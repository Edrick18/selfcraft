using Selfcraft.Core.Client;

namespace Selfcraft.Game;

/// <summary>Einstellungen, Teil Gamepad: die Belegung der Knöpfe, Abschnitt „padkeys“ in settings.cfg. Wie bei den Tasten steht dort nur, was von der Vorgabe abweicht.</summary>
public static partial class GameSettings
{
    private const string PadSection = "padkeys";
    private static PadBindings? _padBinds;

    /// <summary>Was gerade belegt ist; ändern nur über <see cref="BindPad"/> und <see cref="ResetPadBinding"/>.</summary>
    public static PadBindings PadBinds
    {
        get
        {
            if (_padBinds is not null) return _padBinds;
            _padBinds = PadBindings.Read(id => File.HasSectionKey(PadSection, id) ? File.GetValue(PadSection, id).AsString() : null);
            KeyTexts.Use(_padBinds);
            return _padBinds;
        }
    }

    /// <summary>Legt eine Aktion auf einen Knopf; falsch, wenn das nicht geht.</summary>
    public static bool BindPad(GameAction action, PadBind bind)
    {
        var before = PadBinds[action];
        if (!PadBinds.Set(action, bind)) return false;
        if (PadBinds[action] != before) KeepPad(action);
        return true;
    }

    public static void ResetPadBinding(GameAction action)
    {
        if (PadBinds.IsDefault(action)) return;
        PadBinds.Reset(action);
        KeepPad(action);
    }

    public static void ResetPadBindings()
    {
        foreach (var action in KeyActions.All) ResetPadBinding(action.Action);
        if (!File.HasSection(PadSection)) return;
        File.EraseSection(PadSection); // auch, was als unlesbar ohnehin nichts bewirkt hat
        _optionsUnsaved = SaveAfter;
    }

    /// <summary>Welche Zeilen der Abschnitt hat (für die Probe).</summary>
    public static string[] StoredPadKeys => File.HasSection(PadSection) ? File.GetSectionKeys(PadSection) : [];

    private static void KeepPad(GameAction action)
    {
        string id = KeyActions.Of(action).Id;
        if (!PadBinds.IsDefault(action)) File.SetValue(PadSection, id, PadBinds[action].Write());
        else if (File.HasSectionKey(PadSection, id)) File.EraseSectionKey(PadSection, id);
        _optionsUnsaved = SaveAfter;
        Version++;
        KeyTexts.Changed();
    }
}
