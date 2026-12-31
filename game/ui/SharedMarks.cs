using System;
using System.Collections.Generic;
using System.Linq;
using Selfcraft.Core.Client;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Game.Ui;

/// <summary>
/// Fremde Marker neben den eigenen auf der Karte: die der Gruppen und die, die jemand geschickt hat und die auf eine Antwort warten. Damit Karte und Liste
/// alle gleich behandeln können, bekommen sie dort eine negative Nummer; hier steht, was dahintersteckt.
/// </summary>
public static class SharedMarks
{
    /// <summary>Ein fremder Marker: genau eines von beiden.</summary>
    public sealed record Source(MapMark Mark, GroupMark? Group, MarkOffer? Offer)
    {
        /// <summary>Woher er ist, zum Lesen.</summary>
        public string From => Group is { } g ? $"Gruppe {g.Group}, geteilt von {g.By}" : Offer!.Group.Length > 0 ? $"geschickt von {Offer.From}, Gruppe {Offer.Group}" : $"geschickt von {Offer.From}";
    }

    private static readonly Dictionary<(string, int), int> Numbers = new();
    private static readonly WeakReference<GameClient?> LastClient = new(null); // schwach, sonst bliebe die verlassene Welt im Speicher
    private static int _version = -1;
    private static List<Source> _all = [];
    private static List<MapMark> _shown = [];

    /// <summary>Die fremden Marker, die Angebote zuerst.</summary>
    public static IReadOnlyList<Source> Of(GameClient client)
    {
        bool same = LastClient.TryGetTarget(out var last) && last == client;
        if (same && _version == client.MarksVersion) return _all;
        if (!same) Numbers.Clear();
        LastClient.SetTarget(client);
        _version = client.MarksVersion;
        int Number(string group, int id)
        {
            if (!Numbers.TryGetValue((group, id), out int n)) Numbers[(group, id)] = n = -1 - Numbers.Count;
            return n;
        }
        _all =
        [
            .. client.MarkOffers.Select(o => new Source(o.Mark with { Id = Number("", o.Id) }, null, o)),
            .. client.GroupMarks.Select(g => new Source(g.Mark with { Id = Number(g.Group, g.Mark.Id) }, g, null)),
        ];
        var mine = client.Marks.Select(m => (m.X, m.Y, m.Z, m.Name)).ToHashSet();
        _shown = [.. client.Marks, .. _all.Where(s => s.Offer is not null || !mine.Contains((s.Mark.X, s.Mark.Y, s.Mark.Z, s.Mark.Name))).Select(s => s.Mark)];
        return _all;
    }

    public static Source? Find(GameClient client, int id) => id >= 0 ? null : Of(client).FirstOrDefault(s => s.Mark.Id == id);

    /// <summary>Alle Marker der Karte: die eigenen und die fremden. Was man selbst mit der Gruppe teilt, steht nur einmal da, als eigener.</summary>
    public static IReadOnlyList<MapMark> All(GameClient client)
    {
        _ = Of(client);
        return _shown;
    }
}
