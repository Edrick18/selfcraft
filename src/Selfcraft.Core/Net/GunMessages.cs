using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Net;

/// <summary>Woraus die Schusswaffen mit dieser Bauartnummer bestehen (<see cref="GunBook"/>), an alle; beim Beitreten alle auf einmal, vor dem Inventar.</summary>
public sealed record GunBuildMsg(ushort Number, GunBuild Build) : IMessage
{
    public MessageType Type => MessageType.GunBuild;

    public void Write(BinaryWriter w)
    {
        w.Write(Number);
        w.Write(Build.Gun);
        var parts = Build.Parts.ToArray();
        w.Write((byte)parts.Length);
        foreach (var p in parts) { w.Write(p.Item); w.Write(p.Extra); }
    }

    public static GunBuildMsg Read(BinaryReader r)
    {
        ushort number = r.ReadUInt16(), gun = r.ReadUInt16();
        var parts = new FittedPart[r.ReadByte()];
        for (int i = 0; i < parts.Length; i++) parts[i] = new FittedPart(r.ReadUInt16(), r.ReadInt32());
        return new GunBuildMsg(number, GunBuild.Of(gun, parts));
    }
}

/// <summary>
/// Umbauen: das Teil aus dem Feld <paramref name="From"/> des Gepäcks auf den Platz <paramref name="Slot"/> der Waffe im Feld <paramref name="Gun"/> setzen;
/// <paramref name="From"/> 255 nimmt das Teil nur ab. Lauf und Schaft gehen nur an einer Waffenbank in Reichweite (<paramref name="Bench"/>).
/// </summary>
public sealed record GunPartMsg(byte Gun, PartSlot Slot, byte From, BlockPos Bench, int Layout = 0) : IMessage
{
    public const byte Remove = 255;

    public MessageType Type => MessageType.GunPart;
    public void Write(BinaryWriter w) { w.Write(Gun); w.Write((byte)Slot); w.Write(From); w.Write(Bench); w.Write(Layout); }
    public static GunPartMsg Read(BinaryReader r) => new(r.ReadByte(), (PartSlot)r.ReadByte(), r.ReadByte(), r.ReadBlockPos(), r.ReadInt32());
}

/// <summary>Was der Spieler an der Waffenbank will. <see cref="Work"/> und <see cref="Rest"/>: die Arbeitstaste drücken und loslassen.</summary>
public enum BenchAction : byte { Choose, Cancel, Work, Rest }

/// <summary>Waffenbank: einen Bauplan wählen (<see cref="WeaponBench.Plan"/>; negativ: das Stück in der Hand ausbessern), abräumen, arbeiten.</summary>
public sealed record BenchMsg(BenchAction Action, BlockPos Pos, int Plan = 0) : IMessage
{
    public MessageType Type => MessageType.Bench;
    public void Write(BinaryWriter w) { w.Write((byte)Action); w.Write(Pos); w.Write(Plan); }
    public static BenchMsg Read(BinaryReader r) => new((BenchAction)r.ReadByte(), r.ReadBlockPos(), r.ReadInt32());
}

/// <summary>An der Waffenbank öffnet sich ein Fenster: das zum Umbauen der Waffe in der Hand (<paramref name="Refit"/>) oder die Wahl des Bauplans.</summary>
public sealed record BenchOpenMsg(BlockPos Pos, bool Refit) : IMessage
{
    public MessageType Type => MessageType.BenchOpen;
    public void Write(BinaryWriter w) { w.Write(Pos); w.Write(Refit); }
    public static BenchOpenMsg Read(BinaryReader r) => new(r.ReadBlockPos(), r.ReadBoolean());
}

/// <summary>Was auf einer Waffenbank liegt, an alle Spieler; ohne <paramref name="View"/> nichts mehr.</summary>
public sealed record BenchStateMsg(BlockPos Pos, BenchView? View) : IMessage
{
    public MessageType Type => MessageType.BenchState;

    public void Write(BinaryWriter w)
    {
        w.Write(Pos);
        w.Write(View is not null);
        if (View is null) return;
        w.Write(View.Plan);
        w.Write((byte)View.Step);
        w.Write((byte)View.Progress);
        w.Write(View.Working);
        w.Write((byte)View.Laid.Length);
        foreach (var s in View.Laid) w.Write(s);
    }

    public static BenchStateMsg Read(BinaryReader r)
    {
        var pos = r.ReadBlockPos();
        if (!r.ReadBoolean()) return new BenchStateMsg(pos, null);
        int plan = r.ReadInt32(), step = r.ReadByte(), progress = r.ReadByte();
        bool working = r.ReadBoolean();
        var laid = new ItemStack[r.ReadByte()];
        for (int i = 0; i < laid.Length; i++) laid[i] = r.ReadStack();
        return new BenchStateMsg(pos, new BenchView(plan, step, progress, working, laid));
    }
}

/// <summary>
/// Was die Hand mit der Schusswaffe (oder einem Magazin) tut: laden, damit aufhören, anlegen, absetzen, abdrücken; entladen, den Abzug loslassen (Dauerfeuer),
/// Einzelschuss oder Dauerfeuer, Lampe an oder aus.
/// </summary>
public enum GunAct : byte { Load, Stop, Aim, Lower, Fire, Unload, Release, Mode, Lamp }

public sealed record GunActMsg(GunAct Act, float Yaw = 0, float Pitch = 0) : IMessage
{
    public MessageType Type => MessageType.GunAct;
    public void Write(BinaryWriter w) { w.Write((byte)Act); w.Write(Yaw); w.Write(Pitch); }
    public static GunActMsg Read(BinaryReader r) => new((GunAct)r.ReadByte(), r.ReadFiniteSingle(), r.ReadFiniteSingle());
}

/// <summary>Bei diesem Spieler brennt das Zündpulver, gleich fällt der Schuss.</summary>
public sealed record GunLitMsg(int Player) : IMessage
{
    public MessageType Type => MessageType.GunLit;
    public void Write(BinaryWriter w) => w.Write(Player);
    public static GunLitMsg Read(BinaryReader r) => new(r.ReadInt32());
}

/// <summary>
/// Ein Schuss: Blitz und Rauch an der Mündung, und wohin die Geschosse fliegen (<paramref name="Paths"/>: Drehung und Neigung je Geschoss). Das Spiel zeichnet
/// ihren Flug selbst; was sie treffen, meldet <see cref="BulletHitsMsg"/>. <paramref name="Muffled"/>: Der Schalldämpfer schluckt den Blitz.
/// </summary>
public sealed record GunShotMsg(int Player, ushort Gun, Vec3d From, float Smoke, bool Muffled, float Speed, float Gravity, (float Yaw, float Pitch)[] Paths) : IMessage
{
    public MessageType Type => MessageType.GunShot;

    public void Write(BinaryWriter w)
    {
        w.Write(Player); w.Write(Gun); w.Write(From); w.Write(Smoke); w.Write(Muffled); w.Write(Speed); w.Write(Gravity);
        w.Write((byte)Paths.Length);
        foreach (var (yaw, pitch) in Paths) { w.Write(yaw); w.Write(pitch); }
    }

    public static GunShotMsg Read(BinaryReader r)
    {
        int player = r.ReadInt32();
        ushort gun = r.ReadUInt16();
        var from = r.ReadVec3d();
        float smoke = r.ReadSingle();
        bool muffled = r.ReadBoolean();
        float speed = r.ReadSingle(), gravity = r.ReadSingle();
        var paths = new (float, float)[r.ReadByte()];
        for (int i = 0; i < paths.Length; i++) paths[i] = (r.ReadSingle(), r.ReadSingle());
        return new GunShotMsg(player, gun, from, smoke, muffled, speed, gravity, paths);
    }
}

/// <summary>Aus der Waffe dieses Spielers fliegen leere Hülsen; gleich danach liegen sie als Gegenstand am Boden.</summary>
public sealed record GunCaseMsg(int Player, ushort Case, byte Count) : IMessage
{
    public MessageType Type => MessageType.GunCase;
    public void Write(BinaryWriter w) { w.Write(Player); w.Write(Case); w.Write(Count); }
    public static GunCaseMsg Read(BinaryReader r) => new(r.ReadInt32(), r.ReadUInt16(), r.ReadByte());
}

/// <summary>Wo Geschosse gerade eingeschlagen sind, je mit dem getroffenen Block; 0 heißt: ein Tier oder Monster.</summary>
public sealed record BulletHitsMsg((Vec3d At, ushort Block)[] Hits) : IMessage
{
    public MessageType Type => MessageType.BulletHits;

    public void Write(BinaryWriter w)
    {
        w.Write((ushort)Hits.Length);
        foreach (var (at, block) in Hits) { w.Write(at); w.Write(block); }
    }

    public static BulletHitsMsg Read(BinaryReader r)
    {
        var hits = new (Vec3d, ushort)[r.ReadUInt16()];
        for (int i = 0; i < hits.Length; i++) hits[i] = (r.ReadVec3d(), r.ReadUInt16());
        return new BulletHitsMsg(hits);
    }
}
