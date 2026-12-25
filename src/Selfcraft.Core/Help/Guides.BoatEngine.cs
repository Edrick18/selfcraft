using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Help;

/// <summary>Abschnitt der Seite „Boote“: Kessel, Akku, Ladesäule und Scheinwerfer. Zahlen aus den Regeln.</summary>
public static partial class Lexicon
{
    private static IEnumerable<LexiconPart> BoatEngineParts()
    {
        BoatDef steamer = Boats.Get(BoatKind.Steamer), electric = Boats.Get(BoatKind.Electric), foil = Boats.Get(BoatKind.Foil);
        ushort[] fuels = [ItemIds.Anthracite, ItemIds.Coal, ItemIds.Lignite, ItemIds.Coke, ItemIds.Charcoal, ItemIds.PeatPiece, ItemIds.Firewood, BlockIds.Log];
        string Reach(BoatDef def) => $"rund {System.Math.Round(BoatEngine.Range(def) / 100) * 100:0} Blöcke weit";
        string Minutes(double seconds) => $"{seconds / 60:0.#}";
        yield return LexiconPart.Heading("Dampfboot heizen");
        yield return LexiconPart.List(
            "Mit Brennstoff in der Hand rechts auf das Boot klicken: Ein Stück kommt in die Feuerung. Das geht vom Ufer und von jedem Platz aus. Einer kann also heizen, während ein anderer steuert.",
            $"Dann eine Fackel oder den Feuerbohrer nehmen und die rechte Maustaste {FireRules.IgniteSecondsFire:0} Sekunden halten.",
            $"Der Dampfdruck braucht etwa {BoatEngine.RaiseSeconds:0} Sekunden, bis er voll ist. Je höher er steht, desto schneller fährst du. Den Druckmesser hast du am Steuer vor dir.",
            $"Voll geheizt fährst du etwa {Minutes(BoatEngine.FireboxSeconds)} Minuten, {Reach(steamer)}. Liegt das Boot still, brennt nur wenig. Was noch da ist, siehst du in den Kästen neben dem Kessel.",
            $"Ist der Brennstoff aus, glimmt die Glut noch etwa {BoatEngine.EmberSeconds:0} Sekunden. Legst du bis dahin nach, brauchst du kein neues Feuer.");
        yield return LexiconPart.Table([
            "Brennstoff|Sekunden bei voller Fahrt|passen hinein",
            .. fuels.Select(f => $"{(f == BlockIds.Log ? PartName(Recipes.AnyLog) : ItemRegistry.Get(f).Name)}|{BoatEngine.FuelOf(f):0}|{(int)(BoatEngine.FireboxSeconds / BoatEngine.FuelOf(f))}")]);
        yield return LexiconPart.Heading("Mit Strom fahren");
        yield return LexiconPart.List(
            $"{electric.Name} und {foil.Name} fahren mit Akkus. Frisch gebaut sind sie leer.",
            $"Stell eine {BlockRegistry.Get(BlockIds.ShorePost).Name} auf den Steg oder ans Ufer und schließ sie an dein Stromnetz an. Leg das Boot höchstens {ShorePower.Reach:0} Blöcke daneben still hin, dann hängt es am Kabel und lädt.",
            $"Sie lädt mit {ShorePower.Watts:0} Watt. Das {electric.Name} ist nach {Minutes(ShorePower.ChargeSeconds(electric))} Minuten voll, das {foil.Name} nach {Minutes(ShorePower.ChargeSeconds(foil))}. Gibt dein Netz weniger her, dauert es länger.",
            "Leuchtet die Säule orange, lädt sie. Grün heißt voll. Fährst du los, löst sich das Kabel.",
            $"Voll geladen kommt das {electric.Name} {Reach(electric)}, das {foil.Name} {Reach(foil)}. Am Steuer leuchten vier Felder, je eines für ein Viertel der Ladung.",
            $"Das {foil.Name} braucht am meisten Strom, bis es sich aus dem Wasser gehoben hat. Danach braucht es deutlich weniger. Im Stand braucht keines der beiden Strom.");
        yield return LexiconPart.Heading("Ohne Brennstoff und Strom");
        yield return LexiconPart.Text("Mit W und S schiebst du jedes dieser drei Boote langsam mit einer Stange voran. So kommst du immer ans Ufer.");
        yield return LexiconPart.Heading("Scheinwerfer");
        yield return LexiconPart.Text($"L schaltet den Scheinwerfer an und aus, auch vom Fahrgastplatz. Er leuchtet Wasser und Ufer vor dem Bug aus. Einen haben {steamer.Name}, {electric.Name} und {foil.Name}. Mit Akku brennt er nur, solange Ladung da ist.");
    }
}
