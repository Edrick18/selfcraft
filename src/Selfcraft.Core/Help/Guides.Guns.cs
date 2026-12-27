using Selfcraft.Core.Items;
using Selfcraft.Core.World;
using P = Selfcraft.Core.Help.LexiconPart;

namespace Selfcraft.Core.Help;

/// <summary>Lexikon: Waffenbank, Vorderlader, Patronen, Waffen mit Patronen und Umbauen. Nur Bedienung und Wirkung, alle Zahlen aus den Regeln (GunItems, GunStats, GunParts, WeaponBench).</summary>
public static partial class Lexicon
{
    private static IEnumerable<LexiconPage> GunPages()
    {
        string[] epochs = EpochNames;

        // ---------------- Waffenbank ----------------
        var plans = new List<string> { "Bauplan|Epoche|Schritte|Arbeit" };
        plans.AddRange(WeaponBench.Plans.Select(p =>
            $"{GunWord(p.Output)}|{epochs[(int)p.Epoch]}|{string.Join(", ", p.Steps.Select(s => $"{s.Name} ({WeaponBench.ToolName(s.Tool)})"))}|{p.Seconds:0.#} s"));
        yield return new LexiconPage("guide:waffenbank", Farm, "Waffenbank",
        [
            P.Text("Auf der Waffenbank entstehen Schusswaffen und ihre Teile Schritt für Schritt. Was darauf liegt, siehst du auf der Platte, und auch andere können daran weiterarbeiten."),
            P.Recipes(BlockIds.WeaponBench),
            P.Heading("Bauen"),
            P.List(
                "Rechtsklick auf die leere Bank zeigt die Baupläne. Unter jedem steht, was er braucht; was dir fehlt, ist blass.",
                "Liegt ein Plan auf, legt Rechtsklick mit einem passenden Teil in der Hand es dazu.",
                "Rechtsklick mit leerer Hand nimmt das letzte Teil zurück, mit Umschalt alle. Das geht, bis die Arbeit daran begonnen hat.",
                "Nimm das Werkzeug des Schritts in die Hand und halte die linke Taste. Loslassen unterbricht nur, der Fortschritt bleibt.",
                "Blickst du auf die Bank, steht oben, welcher Schritt dran ist und was noch fehlt.",
                "Nach dem letzten Schritt kommt das fertige Stück ins Gepäck. „Bank abräumen“ in der Auswahl gibt alle Teile zurück.",
                "Mit einem Werkzeug der Bank in der Hand baust du sie nur mit gehaltener Umschalt-Taste ab."),
            P.Table([.. plans]),
            P.Text($"Läufe aus einem einzigen Rohling dreht auch die {Machining.Info(MachineTool.Lathe).Name}, schneller und mit weniger Abfall."),
            P.Heading("Holz"),
            P.Text("Ein Schaft behält die Holzart seines Stamms, und du siehst sie an der fertigen Waffe. Schweres Holz dämpft den Rückstoß, leichtes liegt schneller im Anschlag."),
            P.Heading("Ausbessern"),
            P.List(
                $"Abgenutzte Waffe in die Hand und Rechtsklick auf die Bank. „Ausbessern“ legt sie auf, dazu kommt ein Ersatzteil ({GunWord(ItemIds.IronPlate)}).",
                $"Nach {WeaponBench.RepairSeconds:0} Sekunden mit dem Hammer ist sie wieder wie neu. Teile, Holzart und Ladung bleiben."),
            P.See("guide:umbauen", "guide:vorderlader", "guide:amboss", PrecisionGuide),
        ],
        [BlockIds.WeaponBench, ItemIds.SpoonBit, ItemIds.GunFile, ItemIds.BarrelBlank, ItemIds.ShortBarrelBlank, ItemIds.LockParts, ItemIds.LockSpring, ItemIds.Flintlock, ItemIds.MatchMechanism]);

        // ---------------- Vorderlader ----------------
        var guns = GunItems.All.Where(g => g.Load == LoadKind.Muzzle).Select(g => GunStats.Of(GunBuild.Standard(g.Item))!).ToList();
        var values = new List<string> { "Waffe|Epoche|Schaden|laden (s)|mit Patrone (s)|Streuung gezielt|hält" };
        values.AddRange(guns.Select(s =>
        {
            var best = s.Gun.Ammo.Where(a => !a.Paper).Select(s.Shot).MaxBy(x => x.Total);
            bool paper = s.Gun.Ammo.Any(a => a.Paper);
            return $"{s.Gun.Name}|{epochs[(int)s.Gun.Epoch]}|{(best.Pellets > 1 ? $"{best.Pellets} × {best.Damage:0.#}" : $"{best.Damage:0.#}")}|{s.LoadTime():0.0}|{(paper ? $"{s.LoadTime(true):0.0}" : "–")}|{s.Aimed:0.0#}°|{WearRules.Lasts(s.Gun.Durability)}";
        }));
        var takes = new List<string> { "Waffe|nimmt" };
        takes.AddRange(guns.Select(s => $"{s.Gun.Name}|{string.Join(", ", s.Gun.Ammo.Select(a => a.Name))}"));
        yield return new LexiconPage("guide:vorderlader", Farm, "Vorderlader",
        [
            P.Text("Ein Schuss, dann lange laden: Die langen Vorderlader treffen härter als jeder Bogen ihrer Zeit, aber dazwischen stehst du ohne Schuss da."),
            P.Heading("Laden"),
            P.List(
                $"Rechte Taste halten. Mit losem Pulver sind es drei Schritte: Pulver, Kugel, Ladestock. Dafür brauchst du {GunWord(ItemIds.Gunpowder)} und Munition im Gepäck.",
                "Eine Papierpatrone ersetzt Pulver und Kugel in einem Schritt.",
                "Loslassen unterbricht. Fertige Schritte bleiben, auch wenn du die Waffe weglegst.",
                "R lädt ebenso, auch wenn du dabei auf eine Truhe oder Tür blickst.",
                "Jede Waffe nimmt nur ihre Munition:"),
            P.Table([.. takes]),
            P.Heading("Schießen"),
            P.List(
                "Geladen legt die rechte Taste an, die linke drückt ab. Ohne Anlegen geht es auch, dann streut der Schuss weiter.",
                "Das Pulver auf der Pfanne braucht einen Augenblick: Halte das Ziel fest, bis es knallt.",
                $"Mit der {GunWord(ItemIds.Matchlock)} schleichen: Die Stützgabel steht dann auf, und der Schuss sitzt doppelt so genau.",
                $"Die {GunWord(ItemIds.Blunderbuss)} streut weit. Sie taugt nur für kurze Entfernung, dort aber gegen mehrere Ziele.",
                "Bei Regen unter freiem Himmel und unter Wasser zündet nichts; die Ladung bleibt dabei im Lauf.",
                "Nach dem Schuss steht der Rauch eine Weile vor dir."),
            P.Table([.. values]),
            P.Heading("Der Knall"),
            P.List(
                $"Ein Schuss ist bis zu {guns.Max(s => s.Loud):0} Blöcke weit zu hören. Wilde Tiere fliehen, zahme erschrecken nur in der Nähe.",
                "Monster in der Nähe kommen nachsehen, aber immer nur wenige auf einmal.",
                "Kugeln zerstören keine Blöcke. Mitspieler verletzen sie nur, wenn /pvp an ist."),
            P.Heading("Ohne Ladung"),
            P.Text($"Mit einer leeren Waffe schlägt die linke Taste zu. Ein {GunWord(ItemIds.Bayonet)} an der {GunWord(ItemIds.Musket)} macht daraus einen Stoß mit größerer Reichweite."),
            P.See("guide:umbauen", "guide:waffenbank", "guide:patronenwaffen", "guide:jagd", "guide:kampf"),
        ],
        [.. guns.Select(s => s.Gun.Item), .. Calibers.All.Where(a => a.Case == 0).Select(a => a.Item), ItemIds.Gunpowder]);

        foreach (var page in CartridgePages()) yield return page;

        // ---------------- Umbauen ----------------
        // je Platz eine Tabelle; die Magazine stehen bei den Waffen, die sie laden
        IEnumerable<LexiconPart> tables = GunParts.Slots.Where(slot => slot != PartSlot.Magazine && GunParts.All.Any(p => p.Slot == slot)).SelectMany(slot => new[]
        {
            P.Heading(GunParts.SlotName(slot)),
            P.Table([$"Teil|Epoche|passt an|Wirkung", .. GunParts.All.Where(p => p.Slot == slot).Select(p => $"{p.Name}|{epochs[(int)p.Epoch]}|{string.Join(", ", p.Fits.Select(GunWord))}|{PartNote(p)}")]),
        });
        GunPart quiet = GunParts.Of(ItemIds.Silencer)!, quieter = GunParts.Of(ItemIds.FineSilencer)!;
        yield return new LexiconPage("guide:umbauen", Farm, "Waffen umbauen",
        [
            P.Text("Jede Schusswaffe besteht aus Teilen, die du tauschen kannst. Das alte Teil kommt dabei zurück ins Gepäck."),
            P.List(
                "Waffe in die Hand und F drücken, oder Rechtsklick auf eine leere Waffenbank.",
                "Die Felder um die Waffe sind ihre Plätze. Zieh ein Teil aus dem Gepäck auf seinen Platz oder klick es an. Vom Platz zurück ins Gepäck nimmst du es ab.",
                "Steht die Maus über einem passenden Teil, zeigen die Werte daneben, was es ändert: Grün ist besser, Rot schlechter.",
                "Lauf und Schaft wechselst du nur an der Waffenbank, alles andere auch unterwegs. Ohne Lauf und Schaft geht es nicht, sie lassen sich nur tauschen.",
                "Beim Wechsel des Laufs kommt die Ladung zurück ins Gepäck, sonst bleibt die Waffe geladen."),
            .. tables,
            P.Heading("Visiere"),
            P.List(
                "Durch ein Zielfernrohr blickst du, sobald du angelegt hast. Es holt das Ziel heran, aber daneben siehst du nichts, und das Anlegen dauert länger.",
                "Das Rotpunktvisier vergrößert nicht. Es hilft beim schnellen Zielen."),
            P.Heading("Schalldämpfer"),
            P.List(
                $"Der Schuss ist dann nur noch {quiet.Effect.Loud * 100:0} % so weit zu hören, mit dem guten {quieter.Effect.Loud * 100:0} %. Tiere und Monster weiter weg merken nichts.",
                $"Er nutzt sich ab: Der einfache hält etwa {quiet.WearShots * quiet.States} Schuss, der gute {quieter.WearShots * quieter.States}. Am abgenommenen steht, wie weit er ist.",
                "An Revolver, Flinten und Vorderlader passt keiner."),
            P.Heading("Waffenlampe"),
            P.Text("V schaltet sie ein und aus. Sie leuchtet, wohin du blickst, solange du die Waffe in der Hand hast."),
            P.See("guide:waffenbank", "guide:vorderlader", "guide:patronenwaffen", "guide:patronen"),
        ],
        [.. GunParts.All.Where(p => p.Slot != PartSlot.Magazine).Select(p => p.Item)]);
    }

    /// <summary>Alles ab der Industrie: Patronen und Hülsen, die Waffen dazu und ihre Magazine.</summary>
    private static IEnumerable<LexiconPage> CartridgePages()
    {
        string[] epochs = EpochNames;
        string press = GunWord(BlockIds.CasePress);

        // ---------------- Patronen ----------------
        var rounds = new List<string> { "Patrone|Epoche|Schaden|Schadensstufe|passt in" };
        rounds.AddRange(Calibers.All.Where(a => a.Case != 0).Select(a =>
            $"{a.Name}|{epochs[(int)a.Epoch]}|{(a.Pellets > 1 ? $"{a.Pellets} × {a.Damage:0.#}" : $"{a.Damage:0.#}")}|{a.Level}|{string.Join(", ", GunItems.All.Where(g => g.Ammo.Contains(a)).Select(g => g.Name))}"));
        var needs = new List<string> { "Für " + GunMachining.RoundsPerRun + " Stück|Pulver|Geschosse" };
        needs.AddRange(Calibers.All.Where(a => a.Case != 0).Select(a =>
        {
            var parts = GunMachining.Recipe(a).Parts;
            var powder = parts.First(p => p.Item is ItemIds.Gunpowder or ItemIds.Propellant);
            var shot = parts.First(p => p.Item != ItemIds.PrimerCap && p.Item != powder.Item);
            return $"{a.Name}|{powder.Count} {GunWord(powder.Item)}|{shot.Count} {GunWord(shot.Item)}";
        }));
        yield return new LexiconPage("guide:patronen", Farm, "Patronen und Hülsen",
        [
            P.Text("Ab der Industrie steckt alles für einen Schuss in einer Patrone: Pulver, Geschoss und Zündhütchen in einer Hülse aus Messing. Jede Waffe nimmt nur ihre eigenen Patronen."),
            P.Heading("Herstellen"),
            P.List(
                $"Leere Hülsen und Zündhütchen kommen aus der Maschine „{press}“.",
                $"Laden kann sie ebenfalls, immer {GunMachining.RoundsPerRun} Patronen auf einmal. Dasselbe geht von Hand an der {GunWord(BlockIds.WeaponBench)}, nur langsamer.",
                $"Du brauchst je Patrone eine Hülse, ein {GunWord(ItemIds.PrimerCap)} und ein Geschoss, dazu Pulver.",
                $"Ab dem Strom treibt {GunWord(ItemIds.Propellant)} die Patronen. Rühre {GunWord(ItemIds.PropellantDough)} an und gib ihn in Mühle oder Pochwerk."),
            P.Table([.. needs]),
            P.Heading("Gewöhnlich oder hart"),
            P.List(
                $"Harte Patronen machen {(1 - Calibers.HardDamage) * 100:0} % weniger Schaden, gehen aber viel besser durch Rüstung. Ihr Geschoss dreht die {Machining.Info(MachineTool.Lathe).Name} aus Stahl.",
                "In Flinten passen Schrot und Kugel: Schrot trifft leicht und nah, die Kugel fliegt weiter und schlägt an einer Stelle ein."),
            P.Table([.. rounds]),
            P.Heading("Leere Hülsen"),
            P.List(
                "Nach dem Schuss fällt die leere Hülse zu Boden. Gleiche Hülsen sammeln sich auf einem Haufen; lauf darüber, um sie aufzuheben.",
                $"Aus {GunWord(ItemIds.Revolver)} und {GunWord(ItemIds.DoubleShotgun)} fallen sie erst beim Nachladen.",
                "Aufgehobene Hülsen lädst du neu. Das spart das Messing."),
            P.See("guide:patronenwaffen", "guide:waffenbank", PrecisionGuide),
        ],
        [.. Calibers.All.Where(a => a.Case != 0).Select(a => a.Item), .. Calibers.Cases.Select(c => c.Item), ItemIds.PrimerCap, ItemIds.LeadBullet, ItemIds.HardBullet, ItemIds.Propellant, ItemIds.PropellantDough]);

        // ---------------- Waffen mit Patronen ----------------
        var guns = GunItems.All.Where(g => g.Case != 0).Select(g => GunStats.Of(GunBuild.Equipped(g.Item))!).ToList();
        var values = new List<string> { "Waffe|Epoche|Bauart|Schaden|Schuss|laden (s)|Streuung gezielt|zu hören bis|hält" };
        values.AddRange(guns.Select(s =>
        {
            var shot = s.Shot(s.Gun.Ammo[0]);
            return $"{s.Gun.Name}|{epochs[(int)s.Gun.Epoch]}|{GunKind(s.Gun)}|{(shot.Pellets > 1 ? $"{shot.Pellets} × {shot.Damage:0.#}" : $"{shot.Damage:0.#}")}|{s.Rounds}|{s.LoadSeconds:0.0}|{s.Aimed:0.0#}°|{s.Loud:0} Blöcke|{WearRules.Lasts(s.Gun.Durability)}";
        }));
        var magazines = new List<string> { "Magazin|passt in|Schuss|nimmt" };
        magazines.AddRange(GunParts.All.Where(p => p.Slot == PartSlot.Magazine).Select(p => $"{p.Name}|{string.Join(", ", p.Fits.Select(GunWord))}|{p.Capacity}|{Calibers.Name(p.Caliber)}"));
        var making = new List<string> { "Waffe|Epoche|Maschinen für die Teile|dann an der " + GunWord(BlockIds.WeaponBench) };
        making.AddRange(guns.Select(s =>
            $"{s.Gun.Name}|{epochs[(int)s.Gun.Epoch]}|{string.Join(", ", MachinesFor(s.Gun.Item).Select(t => Machining.Info(t).Name))}|{string.Join(", ", WeaponBench.For(s.Gun.Item)!.Steps.Select(x => x.Name))}"));
        yield return new LexiconPage("guide:patronenwaffen", Farm, "Waffen mit Patronen",
        [
            P.Text("Revolver, Flinten, Büchsen und alles danach. Sie schießen mehrmals, bevor du nachladen musst, kosten dafür aber Patronen, Stahl und genaue Maschinen."),
            P.Heading("Laden und Schießen"),
            P.List(
                "Leer lädt die rechte Taste, geladen legt sie an. Die linke drückt ab.",
                "R halten lädt nach, auch wenn noch Schuss darin sind. Loslassen unterbricht; was schon drin ist, bleibt drin.",
                "Umschalt und R entlädt: Alle Patronen kommen zurück ins Gepäck, bei Waffen mit Magazin das Magazin samt Inhalt.",
                "B wechselt zwischen Einzelschuss und Dauerfeuer, wenn die Waffe beides kann.",
                "Regen macht Patronen nichts aus. Unter Wasser schießt keine."),
            P.Heading("Bauarten"),
            P.List(
                "Trommel: Jeder Schuss dreht sie eine Kammer weiter. Zum Laden klappt sie heraus, die leeren Hülsen fallen, dann kommt Patrone für Patrone hinein.",
                "Kipplauf: Die Läufe kippen nach unten, zwei Patronen hinein, zuklappen.",
                "Bügel, Kammerhebel und Pumpgriff: Nach jedem Schuss wirft die Bewegung die Hülse aus und holt die nächste Patrone. Geladen wird einzeln.",
                "Selbstlader: Ein Schuss lädt den nächsten nach. Geladen wird mit einem Magazin."),
            P.Table([.. values]),
            P.Heading("Magazine"),
            P.List(
                "Ein Magazin füllst du in der Hand: rechte Taste halten, Patronen im Gepäck. Oder du hältst die Waffe und lädst das Magazin darin einzeln, wenn du kein volles dabeihast.",
                "Beim Nachladen kommt das vollste Magazin aus dem Gepäck an die Waffe. Das alte kommt mit seinem Rest zurück.",
                "Ein Magazin behält seine Patronen, auch in Truhen und am Boden. In eines passt immer nur eine Sorte auf einmal.",
                "Lange Magazine und Trommelmagazine fassen mehr, machen die Waffe aber träger."),
            P.Table([.. magazines]),
            P.Heading("Bauen"),
            P.List(
                $"Erst machen Maschinen die Teile, dann setzt du sie an der {GunWord(BlockIds.WeaponBench)} zusammen. Am Amboss entsteht keine dieser Waffen.",
                "Welche Maschine welches Teil macht, steht der Reihe nach auf der Seite jeder Waffe.",
                "Zerbricht eine abgenutzte Waffe, bleiben ihre Anbauteile, das Magazin und die Patronen übrig."),
            P.Table([.. making]),
            P.Heading("Lärm"),
            P.Text("Jeder Schuss scheucht Tiere auf und lockt manchmal ein, zwei Monster an. Bogen und Armbrust bleiben die leise Wahl, und ihre Pfeile sammelst du wieder ein."),
            P.See("guide:patronen", "guide:umbauen", "guide:waffenbank", "guide:vorderlader", "guide:jagd"),
        ],
        [.. guns.Select(s => s.Gun.Item), .. GunParts.All.Where(p => p.Slot == PartSlot.Magazine).Select(p => p.Item), .. GunItems.Components.Select(c => c.Item).Where(i => i is not (ItemIds.PrimerCap or ItemIds.LeadBullet or ItemIds.HardBullet or ItemIds.Propellant or ItemIds.PropellantDough))]);
    }

    private static string GunWord(ushort item) => ItemRegistry.Get(item).Name;

    /// <summary>Was ein Teil gegenüber dem ändert, das ab Werk an seiner ersten Waffe sitzt.</summary>
    private static string PartNote(GunPart part)
    {
        var standard = GunBuild.Equipped(part.Fits[0]);
        var now = GunStats.Of(standard.With(part.Slot, FittedPart.Of(new ItemStack(part.Item, 1)))!)!.Rows();
        var was = GunStats.Of(standard)!.Rows();
        var changed = now.Zip(was).Where(x => x.First.Text != x.Second.Text).Select(x =>
            x.Second.Value == 0 ? x.First.Name : $"{x.First.Name} {(x.First.Value / x.Second.Value - 1) * 100:+0;−0} %").ToList();
        return changed.Count == 0 ? $"ab Werk an: {string.Join(", ", part.Fits.Where(f => GunBuild.Equipped(f)[part.Slot].Item == part.Item).Select(GunWord))}" : string.Join(", ", changed);
    }
}
