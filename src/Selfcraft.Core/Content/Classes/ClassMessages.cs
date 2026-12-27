using Selfcraft.Core.Content;
using Selfcraft.Core.Content.Classes;

namespace Selfcraft.Core.Net;

/// <summary>Server: Deine Klasse, und ob du (noch) wählen darfst. Beim Beitreten, nach der Wahl, mit /klasse und wenn sich die Regel ändert.</summary>
public sealed record ClassMsg(ClassId Class, bool Choosing) : ContentMsg
{
    public override ContentId Pack => ContentId.Classes;
    public override byte Kind => 0;

    protected override void WriteBody(BinaryWriter w)
    {
        w.Write((byte)Class);
        w.Write(Choosing);
    }
}

/// <summary>Spiel: Diese Klasse will ich. Gilt nur, solange man wählen darf.</summary>
public sealed record ChooseClassMsg(ClassId Class) : ContentMsg
{
    public override ContentId Pack => ContentId.Classes;
    public override byte Kind => 1;

    protected override void WriteBody(BinaryWriter w) => w.Write((byte)Class);
}
