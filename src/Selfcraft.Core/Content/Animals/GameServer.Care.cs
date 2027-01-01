using Selfcraft.Core.Audio;
using Selfcraft.Core.Content.Animals;
using Selfcraft.Core.Content.Riding;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;

namespace Selfcraft.Core.Server;

// Pflege der Tiere (Content/Animals): Wunden heilen mit der Zeit und mit Verbänden, zahme lassen sich streicheln, das Reittier bricht erst zusammen, ehe es
// stirbt, und Geweihe wachsen, fallen ab und liegen am Boden.
public sealed partial class GameServer
{
    /// <summary>So viel Leben hat dieses Tier höchstens; Junge weniger als ihre Art.</summary>
    private static float FullHealth(ServerEntity e) => e.Def is not { } def ? 0
        : e.Brain is { } b && Livestock.IsYoung(b.Variant) && Livestock.Of(def.Kind) is { } young ? System.Math.Min(def.Health, young.BabyHealth) : def.Health;

    /// <summary>Aus TickHusbandry: ein Takt Pflege für jedes lebende Tier.</summary>
    private void TickCare(ServerEntity e, CreatureDef def, CreatureBrain b)
    {
        if (def.Category == CreatureCategory.Monster) return;
        var c = e.Care;
        float full = FullHealth(e);
        if (c.HealLeft > 0)
        {
            float now = System.Math.Min(c.HealLeft, (float)(c.HealRate * Dt));
            c.HealLeft -= now;
            e.Health = System.Math.Min(full, e.Health + now);
            if (e.Health >= full) c.HealLeft = 0;
        }
        if (c.DownUntil > 0) TickDown(e, def, c, full);
        else if (e.Health < full && e.Health > 0)
            e.Health = System.Math.Min(full, e.Health + (float)(Care.PerHour(b.Tame, e.Nutrition, c.PetUntil > GameHours) * Dt * _calendar.DaysPerSecond * _worked * 24));
        if (e.Removed) return;
        if ((_tickCount + e.Id) % TicksPerSecond != 0 && c.Antlers is not null) return;
        if (AntlerGrowth.Grows(e.Kind, e.Breed, b.Variant)) TickAntlers(e, def, c);
        ShowMarks(e);
    }

    /// <summary>Was man dem Tier ansieht, hat sich geändert: Alle, die es kennen, erfahren es. Ein anderes Geweih braucht eine neue Figur.</summary>
    private void ShowMarks(ServerEntity e)
    {
        int now = MarksOf(e), before = e.Care.SentMarks;
        if (now == before) return;
        e.Care.SentMarks = now;
        if (BeastMarks.Antlers(now) != BeastMarks.Antlers(before)) ResendEntity(e);
        else SendToKnowing(e.Id, new BeastMarksMsg(e.Id, (byte)now));
    }

    private int MarksOf(ServerEntity e)
    {
        if (e.Kind == EntityKind.Carcass) return BeastMarks.With(e.Care.Antlers ?? AntlerGrowth.Full);
        if (e.Def is not { } def || e.Brain is not { } b || def.Category == CreatureCategory.Monster) return 0;
        int marks = AntlerGrowth.Grows(e.Kind, e.Breed, b.Variant) ? BeastMarks.With(AntlersOf(e)) : Content.Wool.Fleece.Grows(e.Kind, b.Variant) ? BeastMarks.With(FleeceLook(e, b)) : 0;
        if (e.Health < FullHealth(e) - HealingOthers.FullTolerance) marks |= BeastMarks.Hurt;
        if (b.Tame || Pettable(e, b)) marks |= BeastMarks.Tame;
        if (e.Care.DownUntil > 0) marks |= BeastMarks.Down;
        return marks;
    }

    // ---------------- Geweih ----------------

    private double? YearNow => _calendar.Seasons ? _calendar.YearFraction : null;

    /// <summary>Wie weit sein Geweih ist. Wer neu in die Welt kommt, trägt, was zur Jahreszeit passt; in der Zeit des Abwerfens jeder zweite noch eines.</summary>
    private byte AntlersOf(ServerEntity e)
    {
        if (e.Care.Antlers is { } known) return known;
        byte stage = AntlerGrowth.StageAt(e.Kind, e.Breed, YearNow);
        if (AntlerGrowth.Shedding(e.Kind, e.Breed, YearNow) is not null && _rng.Next(2) == 0) stage = AntlerGrowth.None;
        e.Care.Antlers = stage;
        return stage;
    }

    private void TickAntlers(ServerEntity e, CreatureDef def, BeastCare c)
    {
        byte before = AntlersOf(e);
        // über die ganze Zeit des Abwerfens gleich verteilt: Je weniger davon bleibt, desto eher fällt es in dieser Sekunde
        bool falls = false;
        if (before == AntlerGrowth.Full && AntlerGrowth.Shedding(e.Kind, e.Breed, YearNow) is { } gone)
        {
            double step = _calendar.DaysPerSecond * _worked / (_calendar.DaysPerMonth * AntlerGrowth.CycleOf(e.Kind, e.Breed).Sheds);
            falls = _rng.NextDouble() < step / System.Math.Max(step, 1 - gone);
        }
        byte now = AntlerGrowth.Next(before, e.Kind, e.Breed, YearNow, falls);
        if (now == before) return;
        c.Antlers = now;
        if (before != AntlerGrowth.Full || AntlerGrowth.ItemOf(e.Kind, e.Breed) is not (not 0 and var item)) return;
        var head = e.Body.Position + new Vec3d(-System.Math.Sin(e.Yaw) * def.HalfWidth, def.Height * 0.9, -System.Math.Cos(e.Yaw) * def.HalfWidth);
        SpawnDroppedItem(head, new ItemStack(item, 1), RandomToss(0.8), 0.5);
    }

    // ---------------- Streicheln ----------------

    /// <summary>Zahm genug zum Streicheln: ab der ersten Generation, Küken, Frischlinge und Welpen immer, und jedes Reittier.</summary>
    private bool Pettable(ServerEntity e, CreatureBrain b) =>
        MountOf(e) is not null || (Pets.Is(e.Kind) ? e.Care.Pet is { Owned: true } or { Trust: > 0.5 } : b.Generation >= Care.PetGeneration)
        || (e.Kind == EntityKind.Chicken ? b.Variant == Chickens.Chick : e.Kind is EntityKind.Pig or EntityKind.Wolf && Livestock.IsYoung(b.Variant)) && b.Beast.Penned == true;

    /// <summary>Rechtsklick mit leerer Hand auf ein Tier. <c>true</c>, wenn es sich streicheln ließ.</summary>
    private bool Pet(ServerEntity e, CreatureDef def, CreatureBrain b)
    {
        if (!Pettable(e, b) || b.FightTime > 0 || b.Sleep > 0) return false;
        if (HurtClock - e.Care.PetAt < Care.PetSeconds) return true;
        e.Care.PetAt = HurtClock;
        e.Care.PetUntil = GameHours + Care.PetHours;
        // es beruhigt sich
        b.FleeTime = 0;
        b.Fleeing = b.Provoked = false;
        b.TargetPlayer = null;
        b.WanderTarget = null;
        SendToKnowing(e.Id, new BeastPetMsg(e.Id));
        var voice = CreatureNoise.Voice(e.Kind, b.Variant, _calendar.HourOfDay, false, _rng.NextDouble(), e.Breed);
        if (voice != Sound.None && Sounds.Call(e.Kind) != Sound.None)
            EmitSound(voice, e.Body.Position + new Vec3d(0, def.Height * 0.7, 0), 0.45f, CreatureNoise.Pitch(voice, e.Kind, b.Variant) * CreatureVoices.Own(e.Id) * 0.94f); // leise und etwas tiefer
        EmitSound(Sound.WearCloth, e.Body.Position + new Vec3d(0, def.Height * 0.7, 0), 0.35f, 0.8f); // die Hand im Fell
        return true;
    }

    /// <summary>Genießt es gerade? Dann bleibt es stehen.</summary>
    private bool EnjoysPetting(ServerEntity e, CreatureBrain b) => HurtClock - e.Care.PetAt < Care.PetSeconds && b.FleeTime <= 0 && b.FightTime <= 0;

    // ---------------- Verbinden ----------------

    /// <summary>
    /// Ein Heilmittel bei einem Tier anwenden. Wie bei Mitspielern (<see cref="HandleHealOther"/>) prüft der Server alles selbst: Hand, Pause, Reichweite, freie
    /// Sicht, ob es verletzt ist und ob es einen heranlässt. Was sofort wirkt, wirkt sofort, der Rest über die Zeit des Verbands.
    /// </summary>
    internal void TreatBeast(int player, int entity, byte slot)
    {
        if (PlayerById(player) is not { Dead: false } s || slot >= Inventory.FirstContent || s.EatCooldown > 0) return;
        if (_entities.Get(entity) is not { Removed: false, Def: { } def, Brain: { } b } e || def.Category == CreatureCategory.Monster) return;
        var stack = s.Inventory[slot];
        if (stack.IsEmpty || !ItemRegistry.Exists(stack.Id)) return;
        var item = ItemRegistry.Get(stack.Id);
        if (item.Heal is not { } heal || !HealingOthers.CanTreat(item)) return;
        if ((e.Body.Position - s.Position).Length > HealingOthers.ServerReach + def.HalfWidth) return;
        if (!WithHim(s, e) && !MayHandle(s, e.Body.Position, Content.ClaimRight.Use)) return;
        float full = FullHealth(e);
        if (e.Health >= full - HealingOthers.FullTolerance) return;
        if (!BeastMarks.Treatable(MarksOf(e)) && b.Sleep <= 0)
        {
            s.Conn.Send(new ChatMsg(ChatKind.Reply, "Ein wildes Tier lässt sich nicht verbinden."));
            return;
        }
        s.EatCooldown = Healing.Pause;
        var c = e.Care;
        e.Health = System.Math.Min(full, e.Health + heal.Instant);
        if (heal.Over > 0)
        {
            c.HealLeft = System.Math.Min(Care.PoolCap(def), c.HealLeft + heal.Over);
            c.HealRate = System.Math.Max(c.HealLeft > heal.Over ? c.HealRate : 0, heal.Over / System.Math.Max(0.1f, heal.Seconds));
        }
        EmitSound(Healing.SoundOf(item), e.Body.Position + new Vec3d(0, def.Height * 0.6, 0));
        SpendHealing(s, slot, heal);
        SendStats(s);
        ShowMarks(e);
    }

    // ---------------- Zusammenbrechen ----------------

    /// <summary>
    /// Am Anfang von CreatureDies: Ein Reittier bricht zusammen, statt zu sterben, und lässt sich retten. Erst der nächste tödliche Treffer oder ein Tag ohne
    /// Hilfe tötet es. <c>true</c>: Es lebt noch.
    /// </summary>
    private bool Collapses(ServerEntity e, CreatureDef def)
    {
        bool pet = IsSpared(e);
        if (e.Health > 0 || e.Brain is not { } b || MountOf(e) is not { } m && !pet) return false;
        var c = e.Care;
        if (c.DownUntil > 0)
        {
            if (HurtClock - c.FellAt >= Care.Grace) return false;
            e.Health = def.Health * Care.DownWith;
            return true;
        }
        e.Health = def.Health * Care.DownWith;
        c.DownUntil = GameHours + Care.DownHours;
        c.FellAt = HurtClock;
        c.HealLeft = 0;
        var mount = MountOf(e);
        string owner = mount is not null ? OwnerOf(mount) : e.Care.Pet!.Owner, name = pet ? PetName(e, b, e.Care.Pet!) : "";
        foreach (var rider in _players.Values.Where(p => p.Mounted == e.Id).ToList()) Dismount(rider.Id);
        foreach (var s in _players.Values.Where(p => Low(p.Name) == owner || (p.Position - e.Body.Position).Length < 24))
            s.Conn.Send(new ChatMsg(ChatKind.Reply, pet ? $"{name} ist verletzt zusammengebrochen. Mit einem Verband kommt das Tier schneller auf die Beine." : "Das Reittier ist zusammengebrochen. Verbinde es, sonst stirbt es binnen eines Tages."));
        if (mount is not null) mount.Caller = 0;
        if (pet) Drop(e, e.Care.Pet!, null);
        (b.TargetPlayer, b.WanderTarget, b.FleeTime, b.FightTime, b.Stun, b.Swing) = (null, null, 0, 0, 0, 0);
        b.Fleeing = b.Provoked = false;
        ShowMarks(e);
        return true;
    }

    private void TickDown(ServerEntity e, CreatureDef def, BeastCare c, float full)
    {
        if (e.Health >= full * Care.RiseAt)
        {
            c.DownUntil = 0;
            EmitSound(CreatureNoise.Cry(e.Kind, e.Brain!.Variant).Sound, e.Body.Position + new Vec3d(0, 1, 0), 0.7f, CreatureVoices.Own(e.Id));
            ShowMarks(e);
        }
        else if (GameHours >= c.DownUntil && !RisesAlone(e, c)) // Haustiere stehen von selbst wieder auf
        {
            e.Health = 0;
            CreatureDies(e, def);
        }
    }

    /// <summary>Aus Think: Es liegt am Boden oder wird gerade gestreichelt und tut sonst nichts.</summary>
    private bool KeepsStill(ServerEntity e, CreatureBrain b)
    {
        if (e.Care.DownUntil <= 0 && (!EnjoysPetting(e, b) || RiderOf(e.Id) is not null)) return false;
        if (e.Care.DownUntil > 0) b.Beast.FallTop = null;
        if (e.Care.Pet is { } lying) ShowPet(e, b, lying);
        Move(e, b, 0, 0, 0);
        return true;
    }

    // ---------------- Für Tests und den Probelauf ----------------

    /// <summary>Für Tests: Leben eines Tiers setzen; <paramref name="deadly"/>: danach trifft es ein tödlicher Schlag.</summary>
    public void SetBeastHealthForTest(int entity, float health, bool deadly = false) => RunOnTick(() =>
    {
        if (_entities.Get(entity) is not { Def: { } def } e) return;
        e.Health = deadly ? 0 : health;
        if (deadly) CreatureDies(e, def);
    });

    /// <summary>Für Tests: Leben, Pflege und Geweih eines Tiers, oder null.</summary>
    public (float Health, float Full, bool Down, byte Antlers, bool Petted, int Marks)? CareForTest(int entity)
    {
        (float, float, bool, byte, bool, int)? found = null;
        RunOnTick(() =>
        {
            if (_entities.Get(entity) is { Removed: false, Def: not null } e)
                found = (e.Health, FullHealth(e), e.Care.DownUntil > 0, e.Care.Antlers ?? AntlerGrowth.Full, e.Care.PetUntil > GameHours, MarksOf(e));
        });
        return found;
    }

    /// <summary>Für Tests: so weit ist das Geweih (danach entscheidet wieder die Jahreszeit).</summary>
    public void SetAntlersForTest(int entity, byte stage) => RunOnTick(() =>
    {
        if (_entities.Get(entity) is not { } e) return;
        e.Care.Antlers = stage;
        ShowMarks(e);
    });
}
