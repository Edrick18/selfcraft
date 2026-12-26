using Selfcraft.Core.Math;

namespace Selfcraft.Core.Net;

/// <summary>Den angesehenen Block aus den Taschen auf den Leistenplatz <paramref name="Slot"/> holen; welches Ding das ist, sagt dem Server die Welt.</summary>
public sealed record PickBlockMsg(BlockPos Pos, byte Slot) : IMessage
{
    public MessageType Type => MessageType.PickBlock;
    public void Write(BinaryWriter w) { w.Write(Pos); w.Write(Slot); }
    public static PickBlockMsg Read(BinaryReader r) => new(r.ReadBlockPos(), r.ReadByte());
}

/// <summary>„Alles nehmen“ oder „Gleiches einlagern“ am Behälter dieses Bereichs (<see cref="SlotArea.Container"/> oder ein Nebenfenster).</summary>
public sealed record ContainerActionMsg(SlotArea Area, ContainerAction Action) : IMessage
{
    public MessageType Type => MessageType.ContainerAction;
    public void Write(BinaryWriter w) { w.Write((byte)Area); w.Write((byte)Action); }
    public static ContainerActionMsg Read(BinaryReader r) => new((SlotArea)r.ReadByte(), (ContainerAction)r.ReadByte());
}

public enum ContainerAction : byte { TakeAll = 0, StoreSame = 1 }

/// <summary>Sortieren: die Taschen (<see cref="SlotArea.Inventory"/>) oder einen offenen Behälter.</summary>
public sealed record SortMsg(SlotArea Area) : IMessage
{
    public MessageType Type => MessageType.Sort;
    public void Write(BinaryWriter w) => w.Write((byte)Area);
    public static SortMsg Read(BinaryReader r) => new((SlotArea)r.ReadByte());
}

/// <summary>Einstellungen des Spielers, die der Server kennen muss: ob aus den Taschen nachrücken soll.</summary>
public sealed record ComfortSettingsMsg(bool Refill) : IMessage
{
    public MessageType Type => MessageType.ComfortSettings;
    public void Write(BinaryWriter w) => w.Write(Refill);
    public static ComfortSettingsMsg Read(BinaryReader r) => new(r.ReadBoolean());
}

/// <summary>Das zuletzt benutzte Rezept wieder ins Raster legen (Taste R).</summary>
public sealed record RepeatRecipeMsg(bool Many) : IMessage
{
    public MessageType Type => MessageType.RepeatRecipe;
    public void Write(BinaryWriter w) => w.Write(Many);
    public static RepeatRecipeMsg Read(BinaryReader r) => new(r.ReadBoolean());
}
