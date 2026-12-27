using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>
/// Paket Water (4): die Gießkanne. Eimerwasser und das Wild an den Feldern sind schon gebaut. Kennungen in <see cref="WaterCans"/>.
/// </summary>
public sealed class WaterPack : ContentPack
{
    public override ContentId Id => ContentId.Water;

    public override IEnumerable<ItemDef> Items() =>
    [
        new(WaterCans.Raw, "raw_watering_can", "Ungebrannte Gießkanne", BlockRegistry.TileClay),
        new(WaterCans.Empty, "watering_can", "Gießkanne", BlockRegistry.TileFiredClay),
        new(WaterCans.Full, "watering_can_full", "Gießkanne mit Wasser", BlockRegistry.TileFiredClay),
    ];

    public override IEnumerable<(int Size, ushort[] Items)> StackRows() => [(1, [WaterCans.Raw, WaterCans.Empty, WaterCans.Full])];

    public override string? Source(ushort id) => id switch
    {
        WaterCans.Raw => "Aus Ton geformt; in der Brenngrube wird sie dicht.",
        WaterCans.Empty => "Am Wasser mit Rechtsklick füllen. Eine Füllung reicht 32 Sekunden.",
        WaterCans.Full => "Rechte Taste halten gießt: Das Feld unter dem Blick wird in zwei Sekunden nass, die vier daneben langsamer. Löscht auch Feuer.",
        _ => null,
    };

    public override bool Explains(ushort id) => WaterCans.Is(id);

    public override IEnumerable<LexiconPage> Pages()
    {
        yield return new LexiconPage("guide:giesskanne", Lexicon.Farm, "Gießkanne",
            LexiconPart.Text("Sie bringt Wasser aufs Feld, auch weit weg von jedem Graben."),
            LexiconPart.List("Am Süßwasser Rechtsklick füllt sie, am Meer nicht. Eine Füllung reicht 32 Sekunden Gießen.",
                "Die rechte Taste gedrückt halten gießt: Das Feld unter dem Blick (oder unter der Pflanze) wird in zwei Sekunden ganz nass, die vier daneben "
                + "dreimal so langsam.",
                "Auf brennende Feuerstelle, Esse oder Brenngrube gegossen, geht das Feuer aus. Auch Flammen ringsum löscht sie.",
                "Ein abgebrochener Brand in der Grube lässt den Ton roh."),
            LexiconPart.Recipes(WaterCans.Raw),
            LexiconPart.Show(WaterCans.Raw, WaterCans.Empty));
    }

    public override bool UseBlock(GameServer server, int player, BlockPos pos, ushort block, bool sneak) => server.WaterUse(player, pos, block, sneak);
}
