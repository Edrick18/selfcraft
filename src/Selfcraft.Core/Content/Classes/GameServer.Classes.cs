using System.Text.Json;
using System.Text.Json.Nodes;
using Selfcraft.Core.Content.Classes;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

// Figurenklassen wie in Vintage Story (Paket Classes): Wahl beim ersten Beitritt, Werte und eigene Rezepte. Wer schon eine Figur in der Welt hat,
// bleibt Bürger ohne Fenster; ein Admin kann mit /klasse neu eine neue Wahl erlauben. Die Werte stehen in CharacterClasses.cs.
public sealed partial class GameServer
{
    private sealed class ClassState
    {
        public ClassId Chosen;

        /// <summary>Er darf wählen: neu in dieser Welt, oder ein Admin hat es erlaubt. Steht im Spielstand, bis er gewählt hat.</summary>
        public bool Pending;
    }

    private ClassStats ClassOf(PlayerSession s) => _info.Settings.CharacterClasses ? ClassStats.Of(s.Class.Chosen) : ClassStats.Commoner;

    private double ClassFactor(PlayerSession s, ClassStat stat) => ClassOf(s).Factor(stat);

    /// <summary>Lauftempo dieses Spielers: die Weltregel mal der Klasse. Wer schneller geht, darf deshalb nicht als rennend gelten.</summary>
    private double WalkPaceOf(PlayerSession s) => WorldRules.WalkPace(_info.Settings) * ClassFactor(s, ClassStat.Walk);

    private bool ClassAllows(PlayerSession s, Recipe recipe) => ClassRecipes.Allowed(recipe, s.Class.Chosen, _info.Settings);

    /// <summary>Eine Menge mal dem Faktor, zufällig gerundet (1 × 1,1 gibt in einem von zehn Fällen zwei).</summary>
    private int ClassAmount(PlayerSession s, ClassStat stat, int count)
    {
        float factor = ClassOf(s).Factor(stat);
        return factor == 1 ? count : BlockDrops.Amount(_rng, count * factor);
    }

    /// <summary>
    /// Beute und Ernte beim Abbauen, mit den Klassenwerten: Erz, Gesammeltes und wild gewachsene Feldfrüchte. Als gesammelt zählt nur Gewachsenes: ein Pilz
    /// aus einem Myzel (<paramref name="wild"/>), kein selbst hingesetzter, und vom Strauch die Beeren, nicht der Steckling. Sonst vermehrte Setzen und
    /// Abbauen die Dinge.
    /// </summary>
    private ItemStack ClassDrop(PlayerSession? by, BlockPos pos, ushort block, ItemStack drop, bool wild)
    {
        if (by is null || drop.IsEmpty) return drop;
        ClassStat? stat = Minerals.IsOre(block) || Content.OreIds.IsOreBlock(block) ? ClassStat.Ore
            : BerryBushes.Is(block) && BerryItems.CuttingKind(drop.Id) is null || Mushrooms.Is(block) && wild || block == BlockIds.PricklyPear ? ClassStat.Forage
            : Farming.CropOf(block) is not null && !Soil.IsFarmland(_world.GetBlock(pos.Offset(0, -1, 0))) ? ClassStat.WildCrop
            : null;
        return stat is { } which && Counts(drop.Id) ? drop with { Count = ClassAmount(by, which, drop.Count) } : drop;
    }

    /// <summary>Nur Stapelbares wird vervielfacht, nie ein Werkzeug oder eine Waffe.</summary>
    private static bool Counts(ushort id) => ItemRegistry.MaxStack(id) > 1;

    /// <summary>Was in einer alten Truhe liegt, mit den Werten dessen, der sie öffnet.</summary>
    private ItemStack ClassChestLoot(PlayerSession? by, ItemStack loot) => by is null || loot.IsEmpty || !Counts(loot.Id) ? loot
        : loot with { Count = System.Math.Min(ItemRegistry.MaxStack(loot.Id), ClassAmount(by, loot.Id == Content.Trade.TradeIds.Coin ? ClassStat.Coins : ClassStat.Chest, loot.Count)) };

    /// <summary>Die Klasse gibt Lebenspunkte dazu oder nimmt welche.</summary>
    private void ApplyClassHealth(PlayerSession s) => s.Vitals.ClassHealth = ClassOf(s).Add(ClassStat.Health);

    private void SendClass(PlayerSession s) => s.Conn.Send(new ClassMsg(s.Class.Chosen, s.Class.Pending && _info.Settings.CharacterClasses));

    internal void LoadClasses(int player, JsonElement data)
    {
        if (!_players.TryGetValue(player, out var s)) return;
        if (data.TryGetProperty("class", out var c) && c.TryGetByte(out byte id) && CharacterClasses.Is((ClassId)id)) s.Class.Chosen = (ClassId)id;
        if (data.TryGetProperty("pending", out var p)) s.Class.Pending = p.ValueKind == JsonValueKind.True;
    }

    internal JsonNode? SaveClasses(int player)
    {
        // PlayerById: beim Abmelden steht er schon nicht mehr in der Liste, sein Stand wird aber erst dann geschrieben
        if (PlayerById(player) is not { } s || s.Class.Chosen == ClassId.Commoner && !s.Class.Pending) return null;
        var o = new JsonObject { ["class"] = (byte)s.Class.Chosen };
        if (s.Class.Pending) o["pending"] = true;
        return o;
    }

    internal void JoinClasses(int player)
    {
        if (!_players.TryGetValue(player, out var s)) return;
        var saved = _world.Storage.LoadPlayer(s.Name);
        if (saved is null) s.Class.Pending = true; // neu in dieser Welt
        ApplyClassHealth(s);
        // Das gespeicherte Leben ist schon beim Laden auf das Höchstmaß ohne Klasse gekürzt worden: hier noch einmal mit ihr
        if (!s.Dead && s.Vitals.ClassHealth != 0)
            s.Vitals.Health = saved?.Health is { } h && h > 0 ? System.Math.Clamp(h, 0, s.Vitals.MaxHealth) : s.Vitals.MaxHealth;
        SendClass(s);
        SendStats(s);
    }

    internal void ReceiveClasses(int player, ContentMsg msg)
    {
        if (msg is ChooseClassMsg m && _players.TryGetValue(player, out var s)) ChooseClass(s, m.Class);
    }

    private void ChooseClass(PlayerSession s, ClassId id)
    {
        if (!s.Class.Pending || !_info.Settings.CharacterClasses || !CharacterClasses.Is(id)) return;
        bool full = s.Vitals.Health >= s.Vitals.MaxHealth - 0.01f;
        (s.Class.Chosen, s.Class.Pending) = (id, false);
        ApplyClassHealth(s);
        if (!s.Dead) s.Vitals.Health = full ? s.Vitals.MaxHealth : System.Math.Min(s.Vitals.Health, s.Vitals.MaxHealth);
        SendClass(s);
        SendStats(s);
        Write($"{s.Name}: Klasse {CharacterClasses.Get(id).Name}.");
    }

    /// <summary>Die Regel „Klassen“ wurde umgestellt: Lebenspunkte gelten sofort anders, und wer noch wählen darf, bekommt das Fenster.</summary>
    private void ApplyClassRules(WorldSettings before)
    {
        if (before.CharacterClasses == _info.Settings.CharacterClasses) return;
        foreach (var s in _players.Values)
        {
            bool full = s.Vitals.Health >= s.Vitals.MaxHealth - 0.01f;
            ApplyClassHealth(s);
            if (!s.Dead) s.Vitals.Health = full ? s.Vitals.MaxHealth : System.Math.Min(s.Vitals.Health, s.Vitals.MaxHealth);
            SendClass(s);
        }
    }

    /// <summary>/klasse nennt die eigene Klasse oder öffnet das Wahlfenster wieder; /klasse neu [Spieler] erlaubt eine neue Wahl (Admins).</summary>
    private string ClassCommand(PlayerSession? sender, bool admin, string[] parts)
    {
        if (!_info.Settings.CharacterClasses) return "In dieser Welt gibt es keine Klassen.";
        if (parts.Length < 2)
        {
            if (sender is null) return "So geht es: klasse neu <Spieler>";
            if (!sender.Class.Pending) return $"Deine Klasse: {CharacterClasses.Get(sender.Class.Chosen).Name}.";
            SendClass(sender);
            return "";
        }
        if (parts[1].ToLowerInvariant() is not ("neu" or "new") || parts.Length > 3) return "So geht es: /klasse neu [Spieler]";
        if (!admin) return "Dazu fehlen dir die Rechte.";
        var target = parts.Length == 3 ? FindPlayer(parts[2]) : sender;
        if (target is null) return parts.Length == 3 ? $"{parts[2]} ist nicht da." : "Wem? So: klasse neu <Spieler>";
        target.Class.Pending = true;
        SendClass(target);
        if (target != sender) target.Conn.Send(new ChatMsg(ChatKind.Reply, "Du darfst deine Klasse neu wählen."));
        return target == sender ? "" : $"{target.Name} darf die Klasse neu wählen.";
    }
}
