using System.Text.Json;
using System.Text.Json.Nodes;
using Selfcraft.Core.Math;

namespace Selfcraft.Core.Content;

/// <summary>Was man in einem beanspruchten Gebiet oder an einem verstärkten Block darf (Vintage Story: traverse, use, all). Jede Stufe schließt die darunter ein.</summary>
public enum ClaimRight : byte
{
    None,
    Traverse, // durchgehen: Türen und Tore
    Use,      // benutzen: auch Kisten, Schalter
    All,      // bauen und abbauen
}

/// <summary>Rollen (Vintage Story: visitor, limited player, player, moderator, admin). Jede Stufe darf, was die darunter darf.</summary>
public enum PlayerRole : byte
{
    Visitor,
    Limited,
    Player,
    Moderator,
    Admin,
}

/// <summary>Verstärkung eines Blocks. Namen sind klein geschrieben.</summary>
public sealed class Reinforcement
{
    public string Owner { get; set; } = "";
    public string OwnerName { get; set; } = "";

    /// <summary>Für diese Gruppe verstärkt, leer: nur für den Besitzer.</summary>
    public string Group { get; set; } = "";

    public int Strength { get; set; }

    /// <summary>Das Vorhängeschloss daran (Gegenstand), 0: keins.</summary>
    public ushort Lock { get; set; }
}

/// <summary>Wem der Besitzer seine verstärkten Blöcke öffnet (Vintage Story „/bre grant“); Benutzen oder Alles.</summary>
public sealed class Grants
{
    public Dictionary<string, ClaimRight> Players { get; set; } = new(StringComparer.Ordinal);
    public Dictionary<string, ClaimRight> Groups { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    public bool IsEmpty => Players.Count == 0 && Groups.Count == 0;
}

/// <summary>Ein Quader, beide Ecken eingeschlossen.</summary>
public sealed class ClaimArea
{
    public int X0 { get; set; }
    public int Y0 { get; set; }
    public int Z0 { get; set; }
    public int X1 { get; set; }
    public int Y1 { get; set; }
    public int Z1 { get; set; }

    public static ClaimArea Between(BlockPos a, BlockPos b) => new()
    {
        X0 = System.Math.Min(a.X, b.X), Y0 = System.Math.Min(a.Y, b.Y), Z0 = System.Math.Min(a.Z, b.Z),
        X1 = System.Math.Max(a.X, b.X), Y1 = System.Math.Max(a.Y, b.Y), Z1 = System.Math.Max(a.Z, b.Z),
    };

    [System.Text.Json.Serialization.JsonIgnore] public int Width => X1 - X0 + 1;
    [System.Text.Json.Serialization.JsonIgnore] public int Height => Y1 - Y0 + 1;
    [System.Text.Json.Serialization.JsonIgnore] public int Depth => Z1 - Z0 + 1;
    [System.Text.Json.Serialization.JsonIgnore] public long Volume => (long)Width * Height * Depth;

    public bool Contains(BlockPos p) => p.X >= X0 && p.X <= X1 && p.Y >= Y0 && p.Y <= Y1 && p.Z >= Z0 && p.Z <= Z1;

    public bool Overlaps(ClaimArea o) => X0 <= o.X1 && o.X0 <= X1 && Y0 <= o.Y1 && o.Y0 <= Y1 && Z0 <= o.Z1 && o.Z0 <= Z1;

    /// <summary>Teilen sie sich eine Wand (ohne sich zu überschneiden)?</summary>
    public bool Touches(ClaimArea o)
    {
        if (Overlaps(o)) return false;
        bool x = X0 <= o.X1 && o.X0 <= X1, y = Y0 <= o.Y1 && o.Y0 <= Y1, z = Z0 <= o.Z1 && o.Z0 <= Z1;
        return x && y && (Z1 + 1 == o.Z0 || o.Z1 + 1 == Z0)
            || x && z && (Y1 + 1 == o.Y0 || o.Y1 + 1 == Y0)
            || y && z && (X1 + 1 == o.X0 || o.X1 + 1 == X0);
    }
}

/// <summary>Ein Landanspruch: bis zu drei Quader eines Besitzers, mit Rechten für andere.</summary>
public sealed class Claim
{
    public string Owner { get; set; } = "";
    public string OwnerName { get; set; } = "";
    public string Name { get; set; } = "";
    public List<ClaimArea> Areas { get; set; } = [];
    public Dictionary<string, ClaimRight> Players { get; set; } = new(StringComparer.Ordinal);
    public Dictionary<string, ClaimRight> Groups { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Was jeder darf (allowtraverseveryone, allowuseeveryone).</summary>
    public ClaimRight Everyone { get; set; }

    [System.Text.Json.Serialization.JsonIgnore] public long Volume => Areas.Sum(a => a.Volume);

    public bool Contains(BlockPos p)
    {
        foreach (var a in Areas)
            if (a.Contains(p)) return true;
        return false;
    }

    /// <summary>Was <paramref name="name"/> (klein) hier darf, <paramref name="member"/>: ist er in dieser Gruppe?</summary>
    public ClaimRight RightOf(string name, Func<string, bool> member)
    {
        if (name == Owner) return ClaimRight.All;
        var right = Everyone;
        if (Players.TryGetValue(name, out var own) && own > right) right = own;
        foreach (var (group, granted) in Groups)
            if (granted > right && member(group)) right = granted;
        return right;
    }
}

/// <summary>Eine Spielergruppe mit eigenem Chat (Vintage Story „/group“).</summary>
public sealed class PlayerGroup
{
    public string Name { get; set; } = "";
    public string Owner { get; set; } = "";
    public HashSet<string> Ops { get; set; } = new(StringComparer.Ordinal);
    public HashSet<string> Members { get; set; } = new(StringComparer.Ordinal);
    public HashSet<string> Invited { get; set; } = new(StringComparer.Ordinal);

    /// <summary>Kartenmarker, die alle in der Gruppe sehen (GameServer.MarkShare.cs); in älteren Spielständen fehlen sie.</summary>
    public List<SharedMark> Marks { get; set; } = [];

    public bool Has(string name) => name == Owner || Members.Contains(name);
    public bool Leads(string name) => name == Owner || Ops.Contains(name);
}

/// <summary>Eine Sperre: nach Name und, wenn man ihn kennt, nach dem Schlüssel des Spielers.</summary>
public sealed class BanEntry
{
    public string Name { get; set; } = "";
    public string Key { get; set; } = "";
    public string Reason { get; set; } = "";
    public string By { get; set; } = "";

    /// <summary>Bis wann (UTC); null: für immer.</summary>
    public DateTime? Until { get; set; }

    public bool Active(DateTime now) => Until is null || Until > now;
}

public sealed record SavedReinforcement(int X, int Y, int Z, Reinforcement R);

/// <summary>Alles, was Schutz und Verwaltung zur Welt behalten (content.json unter „protection“).</summary>
public sealed class ProtectionData
{
    /// <summary>Verstärkungen nach Ort; gespeichert als Liste <see cref="Blocks"/>.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public Dictionary<BlockPos, Reinforcement> Reinforced { get; } = new();

    public List<SavedReinforcement> Blocks { get; set; } = [];

    public Dictionary<string, Grants> Grants { get; set; } = new(StringComparer.Ordinal);
    public List<Claim> Claims { get; set; } = [];
    public List<PlayerGroup> Groups { get; set; } = [];

    /// <summary>Spielername (klein) zum öffentlichen Schlüssel (base64): wer diesen Namen tragen darf.</summary>
    public Dictionary<string, string> Keys { get; set; } = new(StringComparer.Ordinal);

    public Dictionary<string, PlayerRole> Roles { get; set; } = new(StringComparer.Ordinal);
    public List<BanEntry> Bans { get; set; } = [];
    public HashSet<string> Whitelist { get; set; } = new(StringComparer.Ordinal);
    public bool WhitelistOn { get; set; }
    public bool? Pvp { get; set; }

    public JsonNode? Save()
    {
        if (Reinforced.Count == 0 && Grants.Count == 0 && Claims.Count == 0 && Groups.Count == 0 && Keys.Count == 0 && Roles.Count == 0
            && Bans.Count == 0 && Whitelist.Count == 0 && !WhitelistOn && Pvp is null) return null;
        Blocks = Reinforced.Select(p => new SavedReinforcement(p.Key.X, p.Key.Y, p.Key.Z, p.Value)).ToList();
        var node = JsonSerializer.SerializeToNode(this);
        Blocks = [];
        return node;
    }

    public static ProtectionData Load(JsonElement data)
    {
        var d = data.Deserialize<ProtectionData>() ?? new ProtectionData();
        foreach (var b in d.Blocks) d.Reinforced[new BlockPos(b.X, b.Y, b.Z)] = b.R;
        d.Blocks = [];
        // die Vergleicher gehen beim Lesen verloren
        d.Grants = new(d.Grants, StringComparer.Ordinal);
        d.Keys = new(d.Keys, StringComparer.Ordinal);
        d.Roles = new(d.Roles, StringComparer.Ordinal);
        d.Whitelist = new(d.Whitelist, StringComparer.Ordinal);
        foreach (var g in d.Grants.Values) g.Groups = new(g.Groups, StringComparer.OrdinalIgnoreCase);
        foreach (var g in d.Groups) SharedMark.Tidy(g);
        foreach (var c in d.Claims) c.Groups = new(c.Groups, StringComparer.OrdinalIgnoreCase);
        return d;
    }
}
