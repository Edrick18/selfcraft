using System.Text.Json;
using System.Text.Json.Nodes;
using Selfcraft.Core.Audio;
using Selfcraft.Core.Content;
using Selfcraft.Core.Content.Blasting;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Feuerwerk: brennende Lunten und Zündschnüre, dann das Stück selbst. Der Server meldet nur, was losgeht; Sterne, Funken und Knall macht jedes Spiel für sich
/// (FireworkRenderer). Bauten, Pflanzen und Spieler bleiben heil, Tiere erschrecken und laufen weg.
/// </summary>
public sealed partial class GameServer
{
    private sealed class Lit
    {
        /// <summary>Sekunden, bis etwas geschieht: erst brennt die Lunte, danach das Stück (<see cref="Burning"/>).</summary>
        public double Left, Say, Scare;
        public bool Burning;
        public int Seed;
        public string? Lighter;
    }

    private readonly Dictionary<BlockPos, Lit> _sparks = new();
    private readonly List<(double Left, Vec3d At)> _bangs = [];

    /// <summary>Zündet das Stück dort: Feuerwerk, Zündschnur oder Bombe. Falsch, wenn nichts dergleichen dort steht oder es schon brennt.</summary>
    public bool LightFirework(BlockPos pos, string? lighter = null, double? seconds = null)
    {
        if (!_world.IsLoaded(pos.X, pos.Y, pos.Z)) return false;
        ushort id = _world.GetBlock(pos);
        if (Bombs.Of(id) is not null) return LightBomb(pos, lighter: lighter);
        if (!LeisureIds.IsFirework(id) || id == LeisureIds.CordLit || _sparks.ContainsKey(pos)) return false;
        if (id == LeisureIds.Cord)
        {
            SetLeisure(pos, LeisureIds.CordLit);
            _sparks[pos] = new Lit { Left = seconds ?? Fireworks.CordSeconds, Lighter = lighter };
            EmitSound(Sound.HissShort, pos.Center, 0.35f, 1.6f);
            return true;
        }
        if (LeisureIds.IsWheel(id) && id >= LeisureIds.WheelLit) return false;
        _sparks[pos] = new Lit { Left = seconds ?? Fireworks.FuseSeconds, Lighter = lighter, Seed = _rng.Next(1 << 24) };
        EmitSound(Sound.HissLong, pos.Center, 0.6f, 1.4f);
        return true;
    }

    /// <summary>Aus <see cref="Ignite"/>.</summary>
    private void IgniteFirework(PlayerSession s, BlockPos pos)
    {
        if (Wet(pos))
        {
            Reply(s, "Im Regen geht die Lunte gleich wieder aus.");
            return;
        }
        LightFirework(pos, s.Name);
    }

    /// <summary>Lässt sich der Block von Hand anzünden?</summary>
    private static bool LeisureIgnites(ushort block) => LeisureIds.IsFirework(block) && block != LeisureIds.CordLit && !(LeisureIds.IsWheel(block) && block >= LeisureIds.WheelLit);

    private void TickFireworks()
    {
        for (int i = _bangs.Count - 1; i >= 0; i--)
        {
            _bangs[i] = (_bangs[i].Left - Dt, _bangs[i].At);
            if (_bangs[i].Left > 0) continue;
            ScareAnimals(_bangs[i].At);
            _bangs.RemoveAt(i);
        }
        if (_sparks.Count == 0) return;
        foreach (var (pos, lit) in _sparks.ToArray())
        {
            if (!_world.IsLoaded(pos.X, pos.Y, pos.Z)) continue; // wartet, bis jemand in der Nähe ist
            ushort id = _world.GetBlock(pos);
            if (!LeisureIds.IsFirework(id)) { _sparks.Remove(pos); continue; }
            lit.Left -= Dt;
            lit.Say -= Dt;
            if (id is LeisureIds.Cord or LeisureIds.CordLit)
            {
                if (lit.Left > 0) continue;
                _sparks.Remove(pos);
                SendNear(pos.Center, Fireworks.GroundSeen, new FireworkMsg(pos, FireworkAct.Spark, 7, BurstShape.Ball, 0, 0));
                SetLeisure(pos, BlockIds.Air);
                foreach (var (x, z) in ((int, int)[])[(1, 0), (-1, 0), (0, 1), (0, -1)])
                    for (int y = -1; y <= 1; y++)
                        if (pos.Offset(x, y, z) is var next && _world.GetBlock(next) is var there && LeisureShapes.Burns(there) && (y == 0 || LeisureIds.IsCord(there))) LightFirework(next, lit.Lighter);
                continue;
            }
            if (!lit.Burning)
            {
                if (lit.Say <= 0)
                {
                    lit.Say = 0.25;
                    SendNear(pos.Center, Fireworks.GroundSeen, new FireworkMsg(pos, FireworkAct.Spark, (byte)LeisureIds.ColorOf(id), BurstShape.Ball, lit.Seed, 0));
                }
                if (lit.Left <= 0) GoOff(pos, id, lit);
                continue;
            }
            // brennt: wer dazukommt, erfährt es auch
            if (lit.Say <= 0)
            {
                lit.Say = 2;
                SayBurning(pos, id, lit);
            }
            lit.Scare -= Dt;
            if (lit.Scare <= 0 && !LeisureIds.IsFount(id))
            {
                lit.Scare = 1.5;
                ScareAnimals(pos.Center);
            }
            if (lit.Left > 0) continue;
            _sparks.Remove(pos);
            SetLeisure(pos, BlockIds.Air); // abgebrannt, übrig bleibt Asche
        }
    }

    private static FireworkAct ActOf(ushort id) => LeisureIds.IsFount(id) ? FireworkAct.Fountain : LeisureIds.IsCandle(id) ? FireworkAct.Candle : LeisureIds.IsWheel(id) ? FireworkAct.Wheel
        : id == LeisureIds.Battery ? FireworkAct.Battery : id == LeisureIds.Banger ? FireworkAct.Bang : FireworkAct.Rocket;

    private void SayBurning(BlockPos pos, ushort id, Lit lit)
    {
        var act = ActOf(id);
        bool sky = act is FireworkAct.Candle or FireworkAct.Battery;
        // Rise trägt hier die Sekunden, die es noch brennt; wie hoch Schüsse steigen, sieht das Spiel selbst nach
        SendNear(pos.Center, sky ? Fireworks.SkySeen : Fireworks.GroundSeen, new FireworkMsg(pos, act, (byte)LeisureIds.ColorOf(id), BurstShape.Ball, lit.Seed, (float)lit.Left));
    }

    /// <summary>Die Lunte ist unten.</summary>
    private void GoOff(BlockPos pos, ushort id, Lit lit)
    {
        var act = ActOf(id);
        switch (act)
        {
            case FireworkAct.Rocket:
            {
                double rise = Fireworks.Free(_world, pos, Fireworks.RocketRise);
                _sparks.Remove(pos);
                SetLeisure(pos, BlockIds.Air);
                SendNear(pos.Center, Fireworks.SkySeen, new FireworkMsg(pos, act, (byte)LeisureIds.ColorOf(id), LeisureIds.ShapeOf(id), lit.Seed, (float)rise));
                _bangs.Add((Fireworks.RocketClimb, Fireworks.Top(pos.Center, lit.Seed, rise)));
                ScareAnimals(pos.Center, 8);
                return;
            }
            case FireworkAct.Bang:
                _sparks.Remove(pos);
                SetLeisure(pos, BlockIds.Air);
                SendNear(pos.Center, Fireworks.SkySeen, new FireworkMsg(pos, act, 0, BurstShape.Ball, lit.Seed, 0));
                ScareAnimals(pos.Center);
                return;
            case FireworkAct.Wheel:
                SetLeisure(pos, (ushort)(LeisureIds.WheelLit + LeisureIds.Facing(id)));
                break;
        }
        lit.Burning = true;
        lit.Left = act switch { FireworkAct.Fountain => Fireworks.FountainSeconds, FireworkAct.Candle => Fireworks.CandleSeconds, FireworkAct.Wheel => Fireworks.WheelSeconds, _ => Fireworks.BatterySeconds };
        lit.Say = 2;
        SayBurning(pos, _world.GetBlock(pos), lit);
    }

    /// <summary>Ein Knall: Tiere ringsum wachen auf und laufen davon. Was hoch am Himmel knallt, hören sie ebenso.</summary>
    private void ScareAnimals(Vec3d at, double range = Fireworks.ScareRange)
    {
        foreach (var e in _entities.All.ToList())
        {
            if (e.Removed || e.Brain is not { } b || e.Def is not { Category: not CreatureCategory.Monster }) continue;
            var d = e.Body.Position - at;
            if (System.Math.Sqrt(d.X * d.X + d.Z * d.Z) > range || System.Math.Abs(d.Y) > range + Fireworks.RocketRise) continue;
            if (b.Sleep > 0 || b.Doze > 0) WakeCreature(e, b);
            b.FleeTime = 6;
            b.FleeFrom = at;
        }
    }

    // ---------------- Spielstand ----------------

    public JsonNode? SaveFireworks()
    {
        if (_sparks.Count == 0) return null;
        var list = new JsonArray();
        foreach (var (pos, lit) in _sparks)
            list.Add(new JsonObject { ["x"] = pos.X, ["y"] = pos.Y, ["z"] = pos.Z, ["t"] = lit.Left, ["burns"] = lit.Burning, ["seed"] = lit.Seed, ["by"] = lit.Lighter });
        return list;
    }

    public void LoadFireworks(JsonElement data)
    {
        if (data.ValueKind != JsonValueKind.Array) return;
        foreach (var f in data.EnumerateArray())
            _sparks[new BlockPos(f.GetProperty("x").GetInt32(), f.GetProperty("y").GetInt32(), f.GetProperty("z").GetInt32())] = new Lit
            {
                Left = f.GetProperty("t").GetDouble(), Burning = f.GetProperty("burns").GetBoolean(), Seed = f.GetProperty("seed").GetInt32(), Lighter = f.TryGetProperty("by", out var by) ? by.GetString() : null,
            };
    }

    public void LightFireworkForTest(BlockPos pos, double? seconds = null) => RunOnTick(() => LightFirework(pos, null, seconds));

    /// <summary>Für Tests und den Probelauf: wie viele Lunten und Stücke gerade brennen.</summary>
    public int BurningFireworksForTest
    {
        get
        {
            int n = 0;
            RunOnTick(() => n = _sparks.Count);
            return n;
        }
    }
}
