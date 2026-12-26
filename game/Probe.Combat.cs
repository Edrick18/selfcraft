using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

public partial class Probe
{
    /// <summary>
    /// Kampf wie in Vintage Story: Der Schlag trifft erst mitten im Schwung, ein Klick im Schwung gibt danach den nächsten, zu weit weg geht er ins
    /// Leere. Beim Spannen geht das Fadenkreuz zusammen, im Gehen wieder auseinander. Dazu die Texte zu Waffe, Pfeil, Rüstung und Schild.
    /// </summary>
    private async Task CombatLook(GameSession s)
    {
        var server = s.Server!;
        void Check(bool ok, string what) { if (ok) Note("  " + what); else Fail(what); }
        s.SetInventoryOpen(false);
        server.ClearInventoryForTest("Probe");
        s.Client.SendChat("/wetter klar");
        s.Client.SendChat("/zeit 11");
        var feet = s.Player.WorldPosition.ToBlockPos();
        server.RemoveCreaturesNearForTest(s.Player.WorldPosition, 60);
        var area = new List<(BlockPos, ushort)>();
        for (int x = -8; x <= 8; x++)
        for (int z = -14; z <= 8; z++)
        {
            area.Add((feet.Offset(x, -1, z), Soil.Grass(2)));
            for (int y = 0; y <= 4; y++) area.Add((feet.Offset(x, y, z), y == 0 && z == -1 ? BlockIds.TallGrass : BlockIds.Air));
        }
        for (int x = -3; x <= 3; x++) for (int y = 0; y <= 3; y++) area.Add((feet.Offset(x, y, -13), BlockIds.Planks));
        var ground = Stage(s, area);
        await Until(() => s.Client.World.GetBlock(feet.Offset(0, 0, -13)) == BlockIds.Planks, 8, "die Bühne steht");

        ushort sword = Metals.Tool(Metal.Iron, MetalTool.Sword);
        ushort chain = ArmorParts.Id(ArmorSpot.Chest, ArmorForm.Chain, ArmorStuff.Iron), shield = Shields.Of(Metal.Iron, ShieldSize.Round);
        ushort[] things = [sword, ItemIds.LongBow, ItemIds.IronArrow, chain, shield, ItemIds.FlintSpear];
        for (int i = 0; i < things.Length; i++) await HandTo(s, i, new ItemStack(things[i], things[i] == ItemIds.IronArrow ? 12 : 1));

        // ---------------- Schwung ----------------
        s.Client.SelectSlot(0);
        var stand = Spot(feet, 0, 0, 0.3);
        var place = Spot(feet, 0, 0, -1.9);
        var mark = place + new Vec3d(0, 0.6, 0);
        int sheep = server.SpawnAnimalForTest(EntityKind.Sheep, Livestock.Female, place);
        await Until(() => s.Client.Entities.ContainsKey(sheep), 5, "das Schaf ist da");
        float Health() => server.AnimalForTest(sheep)?.Health ?? 0;
        async Task Step(Vec3d at, Vec3d look) { server.MoveAnimalForTest(sheep, at); await Still(s, stand, look, 0.02); }
        async Task Hold(double seconds, Vec3d at, Vec3d look) { for (double t = 0; t < seconds; t += 0.02) await Step(at, look); }
        async Task Click() { GunMouse(MouseButton.Left, true); await Frame(); GunMouse(MouseButton.Left, false); }

        var blow = ItemRegistry.Tool(sword)!.Blow;
        await Hold(0.8, place, mark);
        Check(s.Player.TargetCreature == sheep, "das Schaf steht hinter dem Gras im Fadenkreuz");
        float whole = Health();
        await Click();
        await Until(() => s.Player.SwingSeconds is not null, 1, "der Schwung beginnt");
        double struck = -1, seen = 0;
        bool photo = false;
        var clock = System.Diagnostics.Stopwatch.StartNew();
        while (clock.Elapsed.TotalSeconds < 0.7)
        {
            await Step(place, mark);
            if (!photo && s.Player.SwingSeconds is > 0.1) { Shot("kampf_1_ausgeholt"); photo = true; }
            if (struck < 0 && Health() < whole) { struck = clock.Elapsed.TotalSeconds; seen = s.Player.SwingSeconds ?? blow.Seconds; Shot("kampf_2_getroffen"); } // nach einem langen Bild ist der Schwung schon vorbei
        }
        Check(struck > 0 && seen >= blow.Hit, $"getroffen erst mitten im Schwung ({seen:0.00} s, Treffer ab {blow.Hit:0.00} s): {Health():0.#} von {whole:0.#} Leben");
        await Hold(0.5, place, mark);

        // zweimal schnell geklickt: zwei Treffer, der zweite erst nach dem ganzen Schwung
        float first = Health();
        await Click();
        await Until(() => s.Player.SwingSeconds is > 0.05, 1, "der zweite Schwung beginnt");
        await Click();
        await Hold(blow.Seconds * 2 + 0.3, place, mark);
        float each = whole - first;
        Check(Math.Abs(first - Health() - 2 * each) < 0.05f || Health() <= 0, $"zwei schnelle Klicks sind zwei Schläge ({first:0.#} → {Health():0.#}, je {each:0.0})");

        // zu weit weg: der Schwung geht ins Leere
        server.RemoveCreatureForTest(sheep);
        var far = Spot(feet, 0, 0, -3.6);
        sheep = server.SpawnAnimalForTest(EntityKind.Sheep, Livestock.Female, far);
        await Until(() => s.Client.Entities.ContainsKey(sheep), 5, "ein zweites Schaf ist da");
        await Hold(0.6, far, far + new Vec3d(0, 0.6, 0));
        float well = Health();
        await Click();
        await Hold(1, far, far + new Vec3d(0, 0.6, 0));
        Check(Health() == well, "das Schwert reicht nicht so weit");
        s.Client.SelectSlot(5);
        await Hold(0.8, far, far + new Vec3d(0, 0.6, 0));
        await Click();
        await Hold(1, far, far + new Vec3d(0, 0.6, 0));
        Check(Health() < well, "der Speer schon");
        server.RemoveCreatureForTest(sheep);

        // ---------------- Zielen ----------------
        server.NoShotBreakForTest = true; // sonst zerbricht mancher Pfeil an der Wand
        s.Client.SelectSlot(1);
        var wall = Spot(feet, 0, 0, -12.5) + new Vec3d(0, 1.6, 0);
        await Still(s, stand, wall, 0.8);
        Check(s.Player.AimSpread is null, "in Ruhe ist das Fadenkreuz wie immer");
        GunMouse(MouseButton.Right, true);
        await Until(() => s.Player.AimSpread is not null, 2, "das Spannen beginnt");
        float wide = s.Player.AimSpread ?? 0;
        Shot("kampf_3_zielen_anfang");
        // ruhig ist man nach gut einer halben Sekunde, der Langbogen schießt erst ab 0,98 s: bis dahin ist das Fadenkreuz blass
        double full = Hunting.LauncherOf(ItemIds.LongBow)!.Draw, from = Hunting.MinDraw(ItemIds.LongBow);
        while (s.Player.AimSpread is not null && s.Player.DrawProgress * full < from - 0.12) await Still(s, stand, wall, 0.02);
        double pale = s.Player.DrawProgress * full;
        Check(pale < from && !s.Player.AimReady, $"nach {pale:0.00} s ist das Fadenkreuz noch blass");
        Shot("kampf_4_zielen_blass");
        while (s.Player.AimSpread is not null && !s.Player.AimReady && s.Player.DrawProgress < 1) await Still(s, stand, wall, 0.02);
        double ready = s.Player.DrawProgress * full;
        Check(ready >= from && ready < from + 0.1, $"nach {ready:0.00} s ist es voll");
        await Still(s, stand, wall, 0.05);
        float narrow = s.Player.AimSpread ?? 9;
        Shot("kampf_4_zielen_voll");
        Check(narrow < 0.3 * wide, $"das Fadenkreuz geht zusammen ({wide:0.000} → {narrow:0.000} der halben Bildhöhe)");
        GunMouse(MouseButton.Right, false);
        await Until(() => s.Client.Entities.Values.Any(e => e.Kind == EntityKind.Projectile && Math.Abs(e.Position.Z - (feet.Z - 12)) < 0.4), 3, "der Pfeil steckt in der Wand");
        await Still(s, stand, wall, 0.4);
        Shot("kampf_5_pfeil_in_der_wand");
        server.NoShotBreakForTest = false;

        // ---------------- Texte ----------------
        var window = s.InventoryScreen;
        s.SetInventoryOpen(true);
        await Seconds(0.8);
        foreach (var (item, name, wants) in new[]
                 {
                     (sword, "schwert", new[] { "Schaden 5, Schadensstufe 4, Hieb" }), (ItemIds.IronArrow, "pfeil", ["Schaden +2, Schadensstufe 6, Stich"]),
                     (chain, "kette", ["Schutz hier: ", "Abzug 1,3 · Schutzstufe 3"]), (shield, "schild", []),
                 })
        {
            window.ProbeMouse = window.SlotCenterForProbe(item) ?? throw new Exception($"{name} in keinem Feld");
            await Until(() => window.TooltipForProbe.StartsWith(ItemRegistry.Get(item).Name), 3, $"Text zu {name}");
            await Seconds(0.3);
            foreach (string want in wants)
                Check(window.TooltipForProbe.Replace("\n  ", " ").Contains(want), $"{name}: „{want}“ in „{window.TooltipForProbe.Replace('\n', '|')}“");
            Shot("kampf_6_text_" + name);
        }
        window.ProbeMouse = null;
        s.SetInventoryOpen(false);
        server.ClearInventoryForTest("Probe");
        server.SetBlocks(ground);
        await Seconds(0.3);
    }
}
