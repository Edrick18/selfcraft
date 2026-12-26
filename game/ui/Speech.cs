using System.Collections.Generic;
using Godot;
using Selfcraft.Core.Language;

namespace Selfcraft.Game.Ui;

/// <summary>
/// Die Sprache der Oberfläche. Beschriftungen, Knöpfe, Eingabefelder und Hinweise fragen Godot selbst nach einer Übersetzung, sobald ihr Text gesetzt wird oder die Sprache
/// wechselt; hier bekommen sie sie aus <see cref="Lang"/>. Im Text der Knoten steht weiter das Deutsche. Wer selbst zeichnet oder misst, ruft <see cref="Lang.Say"/>, und was
/// Spieler geschrieben haben, nimmt <see cref="Own{T}"/> aus. Im Deutschen ist nichts angemeldet, dann bleibt jeder Text, wie er ist.
/// </summary>
public static partial class Speech
{
    private static readonly Dictionary<string, Phrases> Known = new() { [""] = new Phrases { Locale = "en" } };

    /// <summary>Umstellen, sofort und überall unter <paramref name="top"/>.</summary>
    public static void Use(Node top, GameLanguage language)
    {
        Lang.Use(language);
        bool english = language == GameLanguage.English;
        foreach (var (sense, phrases) in Known) Tell(sense, phrases, english);
        TranslationServer.SetLocale(english ? "en" : "de"); // sagt allen Knoten Bescheid
        Redraw(top);
    }

    /// <summary>Dieser Text ist kein Text des Spiels (Name, Schild, Chat) oder schon übersetzt: Er steht in jeder Sprache so da.</summary>
    public static T Own<T>(T node) where T : Node
    {
        node.AutoTranslateMode = Node.AutoTranslateModeEnum.Disabled;
        return node;
    }

    /// <summary>Ein Wort, das im Englischen je nach Sinn anders heißt: „Ton“ ist hier Klang, nicht Lehm (<see cref="Lang.Say(string, string)"/>).</summary>
    public static T Sense<T>(T node, string sense) where T : Node
    {
        if (!Known.ContainsKey(sense)) Tell(sense, Known[sense] = new Phrases { Locale = "en", Sense = sense }, Lang.Current == GameLanguage.English);
        node.SetTranslationDomain(sense);
        return node;
    }

    private static void Tell(string sense, Phrases phrases, bool english)
    {
        var domain = TranslationServer.GetOrAddDomain(sense); // der ohne Namen ist der gewöhnliche
        if (english == phrases.Active) return;
        if (english) domain.AddTranslation(phrases);
        else domain.RemoveTranslation(phrases);
        phrases.Active = english;
    }

    /// <summary>Selbst Gezeichnetes erfährt vom Wechsel nichts.</summary>
    private static void Redraw(Node node)
    {
        if (node is CanvasItem item) item.QueueRedraw();
        foreach (var child in node.GetChildren()) Redraw(child);
    }

    private sealed partial class Phrases : Translation
    {
        public string Sense { get; init; } = "";
        public bool Active { get; set; }

        public override StringName _GetMessage(StringName srcMessage, StringName context) => Lang.Say(srcMessage.ToString(), Sense);
    }
}
