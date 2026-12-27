using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Meshing;

namespace Selfcraft.Tests;

/// <summary>Das Menü am Werkstück und am Amboss: welche Modi es gibt, wie sie heißen und dass jeder sein eigenes Bild hat.</summary>
public static class WorkModeTests
{
    [Test]
    public static void EveryWorkEndsWithByItself()
    {
        WorkMode[][] menus = [WorkModes.Clay, WorkModes.Knapping, WorkModes.Smithing];
        foreach (var modes in menus)
        {
            Assert.True(modes.Count(WorkModes.IsAuto) == 1 && WorkModes.IsAuto(modes[^1]) && modes.Length <= 9, "einmal von selbst, zuletzt, und für jeden Modus eine Ziffer");
            Assert.Equal(modes.Length, modes.Select(WorkModes.Name).Distinct().Count(), "verschiedene Namen");
        }
        Assert.True(menus.SelectMany(m => m).Order().SequenceEqual(Enum.GetValues<WorkMode>().Order()), "jeder Modus steht in genau einem Menü");
        Assert.True(WorkModes.Clay.Select(WorkModes.Brush).SequenceEqual([1, 2, 3, 0, 0]), "Pinsel");
        foreach (var m in Enum.GetValues<SmithMode>()) Assert.Equal(m, WorkModes.Smith(WorkModes.Of(m)), "Hammerschlag");
        Assert.True(WorkModes.Of(SmithMode.Auto) == WorkMode.SmithAuto && WorkModes.Name(WorkModes.Of(SmithMode.Upset)) == "Stauchen hoch" && WorkModes.Name(WorkModes.Of(SmithMode.Upset, 1)) == "Stauchen rechts", "Hammerschlag und Name gehören zusammen");
        Assert.True(GameOptions.All.Contains(GameOptions.AutoClay), "Ton von selbst steht in den Einstellungen");
    }

    [Test]
    public static void EveryModeHasItsOwnPicture()
    {
        (WorkMode[] Modes, WorkKind[] Kinds)[] menus =
        [
            (WorkModes.Clay, [WorkKind.Clay, WorkKind.RedClay, WorkKind.FireClay]),
            (WorkModes.Knapping, [WorkKind.Knapping, WorkKind.StoneKnapping, WorkKind.Carving]),
            (WorkModes.Smithing, [WorkKind.None]),
        ];
        var seen = new Dictionary<string, string>();
        foreach (var (modes, kinds) in menus)
        foreach (var kind in kinds)
        foreach (var mode in modes)
        {
            string name = $"{mode} aus {kind}";
            var rgba = ModePictures.Render(mode, kind);
            Assert.Equal(ModePictures.Size * ModePictures.Size * 4, rgba.Length, name);
            int full = 0, clear = 0;
            for (int i = 3; i < rgba.Length; i += 4)
                if (rgba[i] == 255) full++;
                else if (rgba[i] == 0) clear++;
            int all = ModePictures.Size * ModePictures.Size;
            Assert.True(full > all / 6 && clear > all / 6, $"{name}: {100 * full / all} % gemalt, {100 * clear / all} % frei");
            Assert.True(seen.TryAdd(Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(rgba)), name), $"{name} sieht aus wie ein anderes Bild");
        }
    }
}
