using Selfcraft.Core.Audio;
using Selfcraft.Core.Content.Animals;
using Selfcraft.Core.Content.Trade;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

// Woher Hund und Katze kommen (Content/Animals/Pets): Streuner an alten Bauwerken und abends am Lagerfeuer, Welpen und Kätzchen beim Händler für Landwirtschaft, und die
// Jungen zahmer Wölfe, die nach ein paar Generationen Hunde sind.
public sealed partial class GameServer
{
    private const double StrayEvery = 20, StrayAtRuin = 0.12, StrayAtFire = 0.1;

    /// <summary>Für Tests: Streuner kommen bei jeder Prüfung.</summary>
    public bool StraysComeForTest { get; set; }

    /// <summary>Jeden Takt aus dem Paket: alle zwanzig Sekunden, ob zu einem Spieler ohne Haustier ein Streuner findet.</summary>
    internal void TickPets()
    {
        if (_catchingUp) return;
        TickMice();
        if (_tickCount % (long)(StrayEvery * TicksPerSecond) != 0 || !_options.SpawnCreatures && !StraysComeForTest) return;
        foreach (var s in _players.Values.ToList())
            if (!s.Dead && !Spectating(s)) StrayFor(s);
    }

    private void StrayFor(PlayerSession s)
    {
        // Wer schon zwei hat, zu dem kommt keiner mehr von selbst; höchstens ein Streuner in der Gegend
        int mine = 0;
        foreach (var e in _entities.All)
        {
            if (e.Removed || e.Care.Pet is not { } p || !Pets.Is(e.Kind)) continue;
            if (p.Owned) { if (IsMine(s, p)) mine++; }
            else if (HorizontalDistance(e.Body.Position, s.Position) < 96) return;
        }
        if (mine >= 2) return;
        double rest = mine == 0 ? 1 : 0.2;
        var ruins = StructuresNear(s.Position);
        Vec3d? about = null;
        if (ruins.Count > 0 && (StraysComeForTest || _rng.NextDouble() < StrayAtRuin * rest))
        {
            var (x, z) = (ruins[0].X, ruins[0].Z);
            double far = HorizontalDistance(new Vec3d(x, 0, z), s.Position);
            if (far is > 12 and < 56) about = new Vec3d(x + 0.5, s.Position.Y, z + 0.5);
        }
        if (about is null && _calendar.HourOfDay is > 17 or < 1 && (StraysComeForTest || _rng.NextDouble() < StrayAtFire * rest) && FireNear(s.Position) is { } fire) about = fire;
        if (about is not { } center) return;
        bool cat = _rng.NextDouble() < 0.4;
        var kind = cat ? EntityKind.Cat : EntityKind.Dog;
        for (int k = 0; k < 20; k++)
        {
            double turn = _rng.NextDouble() * System.Math.Tau, far = 4 + _rng.NextDouble() * 20;
            int x = (int)System.Math.Floor(center.X + System.Math.Sin(turn) * far), z = (int)System.Math.Floor(center.Z + System.Math.Cos(turn) * far);
            if (HorizontalDistance(new Vec3d(x, 0, z), s.Position) < 18 || Gen.StructureLife.InFront(s.Position, s.Yaw, x, z) || Surface(x, z, (int)center.Y) is not { } y) continue;
            var at = new Vec3d(x + 0.5, y + 0.05, z + 0.5);
            if (BeyondEdge(at) || new EntityBody(0.25, 0.7).Collides(_world, at)) continue;
            var e = SpawnAnimal(kind, _rng.NextDouble() < 0.5 ? Livestock.Male : Livestock.Female, 0, at, 0.35f, 0, StrayBreed(kind, at));
            PetOf(e).Food = 0.2;
            return;
        }
    }

    /// <summary>Welche Rasse hier herumstreunt: in der Kälte Schlittenhunde und Waldkatzen, sonst bunt gemischt.</summary>
    private byte StrayBreed(EntityKind kind, Vec3d at)
    {
        bool cold = _climate.MeanTemperature((int)at.X, (int)at.Z) < 3;
        if (cold && _rng.NextDouble() < 0.6) return kind == EntityKind.Dog ? Breeds.SledDog : Breeds.ForestCat;
        return (byte)_rng.Next(Breeds.Count(kind));
    }

    private Vec3d? FireNear(Vec3d at)
    {
        var c = at.ToBlockPos();
        for (int y = c.Y - 3; y <= c.Y + 3; y++)
        for (int z = c.Z - 10; z <= c.Z + 10; z++)
        for (int x = c.X - 10; x <= c.X + 10; x++)
            if (_world.GetBlock(x, y, z) == BlockIds.CampfireLit) return new Vec3d(x + 0.5, y, z + 0.5);
        return null;
    }

    /// <summary>
    /// Ein Streuner: hungrig und neugierig, aber vorsichtig. Er kommt bis auf ein paar Schritte heran, setzt sich und bettelt, weicht vor hastigen Schritten und frisst, was man
    /// ihm hinwirft oder hinhält. Mit jeder Mahlzeit traut er sich näher.
    /// </summary>
    private void ThinkStray(ServerEntity e, CreatureDef def, CreatureBrain b, PetState p)
    {
        var pos = e.Body.Position;
        if (b.FleeTime <= 0 && p.Trust < 0.9 && NearestPlayer(pos, 5) is { Speed: > 3.5 } runner) (b.FleeTime, b.FleeFrom) = (2, runner.Position);
        if (b.FleeTime > 0 && b.FleeFrom is { } from) { PetFlees(e, def, b, p, from); return; }
        if (Clock - p.FedAt > 1.5 && p.Food < 0.97)
        {
            p.Food = System.Math.Min(p.Food, Pets.Hungry - 0.01); // wer draußen lebt, lässt nichts liegen
            if (PetEats(e, def, b, p)) return;
        }
        if (NearestPlayer(pos, 26) is not { } s) { PetIdle(e, def, b, p, p.Post ??= pos, 9); return; }
        bool food = !s.Inventory.SelectedStack.IsEmpty && Pets.Eats(s.Inventory.SelectedStack.Id);
        double keep = food ? 1.8 : 6 - 4 * p.Trust, far = HorizontalDistance(s.Position, pos);
        if (p.Trust > 0 || food || p.Curious > Clock)
        {
            p.Post = null;
            if (far > keep + (p.Following ? 0 : 2)) { p.Following = true; PetGo(e, b, p, s.Position, keep, def.WalkSpeed * (1.2 + p.Trust)); return; }
            p.Following = false;
            if (food && Clock >= p.VoiceAt) { p.VoiceAt = Clock + 9 + _rng.NextDouble() * 8; PetVoice(e, b, happy: false); }
            PetRest(e, b, p, food ? PetPose.Beg : PetPose.Sit, 1, s.Position);
            return;
        }
        if (p.Curious < Clock - 20) { p.Curious = Clock + 25; PetVoice(e, b, happy: false); }
        PetIdle(e, def, b, p, p.Post ??= pos, 9);
    }

    /// <summary>Ein Welpe oder Kätzchen vom Händler für Landwirtschaft.</summary>
    internal void BuyPet(int player, int cellX, int cellZ, bool cat)
    {
        if (PlayerById(player) is not { Dead: false } s) return;
        void Say(string text) => s.Conn.Send(new ChatMsg(ChatKind.Reply, text));
        var kind = cat ? EntityKind.Cat : EntityKind.Dog;
        if (TradingCamp(s, cellX, cellZ) is not { } camp) { Say("Zu weit vom Händler entfernt."); return; }
        if (!Pets.Sells(camp.Kind)) return;
        int price = Pets.Price(kind);
        if (TradeRules.Coins(s.Inventory) < price) { Say(cat ? $"Ein Kätzchen kostet {price} Münzen." : $"Ein Welpe kostet {price} Münzen."); return; }
        if (PetPlace(s) is not { } spot) { Say("Hier ist kein Platz für das Tier."); return; }
        bool male = _rng.NextDouble() < 0.5;
        byte breed = (byte)_rng.Next(Breeds.Count(kind));
        if (cat && breed == Breeds.CalicoCat) male = false;
        var e = SpawnPet(kind, male ? Livestock.Baby : Livestock.BabyFemale, breed, spot, Low(s.Name));
        var p = PetOf(e);
        (p.Order, p.HappyUntil) = (PetOrder.Follow, Clock + 15);
        TradeRules.PayCoins(s.Inventory, price);
        SendInventory(s);
        EmitSound(Sound.Pickup, camp.Counter.Center, 0.5f);
        PetVoice(e, e.Brain!, happy: true);
        Say($"Abgemacht. {Breeds.Name(kind, breed, e.Brain!.Variant)} gehört jetzt zu dir.");
    }

    /// <summary>Ein freier Platz gleich neben dem Spieler.</summary>
    private Vec3d? PetPlace(PlayerSession s)
    {
        var body = new EntityBody(0.25, 0.6);
        for (int k = 0; k < 16; k++)
        {
            double turn = s.Yaw + k * System.Math.PI / 8;
            int x = (int)System.Math.Floor(s.Position.X - System.Math.Sin(turn) * 1.6), z = (int)System.Math.Floor(s.Position.Z - System.Math.Cos(turn) * 1.6), y = (int)System.Math.Floor(s.Position.Y + 0.1);
            foreach (int up in (ReadOnlySpan<int>)[0, 1, -1])
                if (!BlockRegistry.IsLiquid(_world.GetBlock(x, y + up, z)) && PetPath.Stand(_world, body, x, y + up, z) is { } height) return new Vec3d(x + 0.5, height, z + 0.5);
        }
        return null;
    }

    /// <summary>Aus dem Wurf einer zahmen Wölfin: Ab der dritten Generation sind die Jungen Hunde. Sie gehören dem, der am nächsten ist.</summary>
    private bool BornAsDog(ServerEntity mother, CreatureBrain b, Vec3d at)
    {
        if (mother.Kind != EntityKind.Wolf || b.Generation + 1 < Pets.DogGeneration) return false;
        var s = NearestPlayer(at, 48);
        bool male = _rng.NextDouble() < 0.5;
        byte breed = mother.Breed == Breeds.White || _rng.NextDouble() < 0.5 ? Breeds.SledDog : Breeds.Mongrel;
        var e = SpawnPet(EntityKind.Dog, male ? Livestock.Baby : Livestock.BabyFemale, breed, at, s is null ? "" : Low(s.Name));
        e.Brain!.Generation = b.Generation + 1;
        var p = PetOf(e);
        p.Post = at;
        p.Trust = s is null ? 0.6 : 1;
        return true;
    }

    /// <summary>Für Tests: ein Durchgang für alle Spieler.</summary>
    public void StraysForTest() => RunOnTick(() => { foreach (var s in _players.Values.ToList()) StrayFor(s); });
}
