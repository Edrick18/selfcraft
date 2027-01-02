using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>Strukturen in der Welt: alte Truhen mit Beute, Hilfen für Tests und den Probelauf.</summary>
public sealed partial class GameServer
{
    // ---------------- Alte Truhen (RuinChests) ----------------
    //
    // Eine alte Truhe ist nur ein Block in der Welt, ohne Inhalt und ohne Behälter: ContainerAt gibt für sie null zurück. Damit können
    // weder Greifer noch Trichter, Zugänge, Leitungen oder Herde sie anzapfen, und nichts erzeugt ihren Inhalt nebenbei. Erst ein
    // Rechtsklick (UseContainer) weckt sie: der Inhalt kommt aus Loot.Fill (nur Startzahl, Stelle, Epoche und Güte), sie wird zur
    // gewöhnlichen Truhe und öffnet sich wie jede. Wer als Zweiter öffnet, findet schon die gewöhnliche Truhe. Wird sie vorher abgebaut,
    // fällt dieselbe Beute heraus (HandleBreak) und es bleibt die Truhe als Block. Der Block selbst steht im Chunk und übersteht
    // Speichern und Laden; der Inhalt wird mit den Behältern gespeichert, sobald die Truhe geöffnet wurde.

    /// <summary>Weckt die alte Truhe an dieser Stelle (füllt sie und macht sie zur Truhe). Falsch, wenn dort keine steht oder ihr Chunk fehlt.</summary>
    private bool WakeRuinChest(BlockPos pos)
    {
        if (!_world.IsLoaded(pos.X, pos.Y, pos.Z)) return false;
        ushort id = _world.GetBlock(pos);
        if (!RuinChests.Is(id)) return false;
        var chest = new BlockContainer(pos, ContainerKind.Chest);
        var loot = Loot.Fill(RuinChests.EpochOf(id), RuinChests.RichOf(id), Generator.Seed, pos);
        for (int i = 0; i < loot.Length && i < chest.Slots.Length; i++) chest.Slots[i] = loot[i];
        _containers[pos] = chest;
        _world.SetByPlayer(pos, BlockIds.Chest);
        BroadcastBlock(pos, BlockIds.Chest);
        return true;
    }

    /// <summary>Eine alte Truhe wurde zerschlagen, ohne geöffnet worden zu sein: ihre Beute fällt heraus (die Truhe selbst gibt der Block).</summary>
    private void DropRuinChestLoot(BlockPos pos, ushort block)
    {
        if (Content.Explore.ExploreIds.IsJar(block)) DropJarLoot(pos, block); // die Beutekrüge (Content/Explore)
        if (Content.RelicIds.Is(block)) DropSeaChestLoot(pos, block); // Paket Relics
        if (!RuinChests.Is(block)) return;
        foreach (var stack in Loot.Fill(RuinChests.EpochOf(block), RuinChests.RichOf(block), Generator.Seed, pos))
            if (!stack.IsEmpty) DropFromBlock(pos, stack);
    }

    // ---------------- Hilfen für Tests und den Probelauf ----------------

    /// <summary>
    /// Für Tests und den Probelauf: baut das Bauwerk dieser Art (<see cref="StructureDef.Key"/>) mit der Mitte bei (x, z) und dieser
    /// Drehung sofort in die geladene Welt, ohne die Welt-Erzeugung. Gibt Plan und Bau zurück (null, wenn es die Art nicht gibt).
    /// </summary>
    public (StructurePlan Plan, StructureBuild Build)? PlaceStructureForTest(string key, int x, int z, int rotation = 0)
    {
        var def = Generator.StructureDefs.FirstOrDefault(d => d.Key == key);
        if (def is null) return null;
        var plan = StructurePlan.Create(Generator, def, x, z, rotation);
        var build = plan.Build();
        SetBlocks([.. build.Blocks.Select(b => (b.Key, b.Value))]);
        DressForTest(plan.Walls);
        return (plan, build);
    }
}
