using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>Was ein Gerät gerade macht: das Ergebnis, was es verbraucht und wie lange es dauert (Sekunden bei voller Arbeit).</summary>
public sealed record StudioJob(ItemStack Out, double Seconds, int Ink = 0, int Paper = 0, bool Chemistry = false, bool TakesWork = false);

/// <summary>Was man einem Gerät ansieht (Meldung des Servers, <see cref="StudioWorks.Show"/>).</summary>
public readonly record struct StudioView(ItemStack Work, ItemStack Paper, ItemStack Ink, ItemStack Extra, ItemStack Out, int Percent, bool Runs, int InkLeft, byte InkHue)
{
    public bool IsEmpty => Work.IsEmpty && Paper.IsEmpty && Ink.IsEmpty && Extra.IsEmpty && Out.IsEmpty;
}

/// <summary>
/// Die Arbeitsgänge von Kamera, Dunkelkammertisch und Pressen, ohne Server und Bild. Alle Zahlen sind eigene und vorläufig, Vintage Story hat nichts davon.
/// </summary>
public static class StudioWorks
{
    /// <summary>Felder: das Werkstück (Platte, Negativ, Vorlage), Papier, Farbe oder Entwickler, Lettern oder Fixiersalz, Fertiges.</summary>
    public const int Work = 0, Paper = 1, Ink = 2, Extra = 3, Out = 4, Slots = 5;

    public const int MostPaper = 32, MostInk = 8, MostOut = 32;

    /// <summary>So viele kleine Blätter druckt ein Topf Farbe; ein Plakat braucht zwei Teile davon, ein Buch vier.</summary>
    public const int SheetsPerInk = 16;

    public const double DevelopSeconds = 8, EnlargeSeconds = 5, SheetSeconds = 5, PosterSeconds = 7, BookSeconds = 12;

    /// <summary>So viel schneller als von Hand läuft die Schnellpresse bei voller Kraft.</summary>
    public const double RapidPace = 5;

    /// <summary>Heller darf es am Dunkelkammertisch nicht sein (Himmel mal Tageslicht und Lampen, 0 bis 15). Seine eigene rote Lampe stört nicht.</summary>
    public const int DarkEnough = 4;

    public static bool IsPress(StudioPart part) => part is StudioPart.ScrewPress or StudioPart.RapidPress;

    /// <summary>In welches Feld dieses Stück gehört, oder -1. Ob ein Text signiert ist, weiß nur der Server.</summary>
    public static int SlotFor(StudioPart part, ItemStack s)
    {
        if (s.IsEmpty) return -1;
        switch (part)
        {
            case StudioPart.PlateCamera: return s.Id == StudioIds.Plate ? Work : -1;
            case StudioPart.DarkTable:
                return s.Id switch
                {
                    StudioIds.Exposed or StudioIds.Negative => Work,
                    StudioIds.PhotoPaper => Paper,
                    StudioIds.Developer => Ink,
                    StudioIds.Fixer => Extra,
                    _ => -1,
                };
            default:
                if (s.Id == StudioIds.PosterPaper || WritingIds.IsWritable(s.Id) && s.Extra == 0) return Paper;
                if (s.Id == StudioIds.PrintInk) return Ink;
                if (s.Id == StudioIds.Type) return Extra;
                if (WritingIds.IsWritable(s.Id) || s.Extra != 0 && s.Id is StudioIds.Leaflet or StudioIds.Woodcut or StudioIds.Map) return Work;
                return s.Extra != 0 && s.Id == StudioIds.Photo && part == StudioPart.RapidPress ? Work : -1;
        }
    }

    public static int MostIn(StudioPart part, int slot) => slot switch { Work => 1, Paper => MostPaper, Ink => MostInk, Extra => IsPress(part) ? 1 : MostInk, _ => MostOut };

    /// <summary>Ist die Vorlage ein Text, den man setzen muss?</summary>
    public static bool IsText(ushort work) => WritingIds.IsWritable(work) || work == StudioIds.Leaflet;

    /// <summary>Was aus Vorlage und Papier wird, oder null, wenn sie nicht zusammenpassen.</summary>
    public static ushort? Printed(ushort work, ushort paper)
    {
        if (WritingIds.IsBook(work)) return WritingIds.IsBook(paper) ? paper : null;
        bool big = paper == StudioIds.PosterPaper;
        if (!big && paper != WritingIds.Parchment) return null;
        if (IsText(work)) return big ? StudioIds.TextPoster : StudioIds.Leaflet;
        return big ? StudioIds.Poster : StudioIds.Print;
    }

    /// <summary>Der nächste Arbeitsgang, oder null; dann sagt <paramref name="missing"/>, was fehlt.</summary>
    public static StudioJob? Next(StudioPart part, IReadOnlyList<ItemStack> slots, int inkLeft, byte inkHue, out string missing)
    {
        missing = "";
        var (work, paper, ink, extra, done) = (slots[Work], slots[Paper], slots[Ink], slots[Extra], slots[Out]);
        StudioJob? job;
        if (part == StudioPart.PlateCamera) return null;
        if (part == StudioPart.DarkTable)
        {
            if (work.IsEmpty) missing = "Hier fehlt eine belichtete Platte oder ein Negativ.";
            else if (ink.IsEmpty) missing = "Hier fehlt Entwickler.";
            else if (extra.IsEmpty) missing = "Hier fehlt Fixiersalz.";
            else if (work.Id == StudioIds.Negative && paper.IsEmpty) missing = "Hier fehlt Fotopapier.";
            if (missing.Length > 0) return null;
            job = work.Id == StudioIds.Exposed ? new StudioJob(new ItemStack(StudioIds.Negative, 1, 0, work.Extra), DevelopSeconds, Chemistry: true, TakesWork: true)
                : new StudioJob(new ItemStack(StudioIds.Photo, 1, 0, work.Extra), EnlargeSeconds, Paper: 1, Chemistry: true);
            if (job.TakesWork) return job; // das Negativ liegt danach selbst in der Schale
        }
        else
        {
            if (work.IsEmpty) { missing = "Hier fehlt eine Vorlage."; return null; }
            if (paper.IsEmpty) { missing = WritingIds.IsBook(work.Id) ? "Hier fehlen leere Bücher." : "Hier fehlt Papier."; return null; }
            if (Printed(work.Id, paper.Id) is not { } made)
            {
                missing = WritingIds.IsBook(work.Id) ? "Ein Buch druckt man in leere Bücher." : "Dieses Papier passt nicht zur Vorlage.";
                return null;
            }
            if (IsText(work.Id) && extra.IsEmpty) { missing = "Für einen Text fehlen Bleilettern."; return null; }
            bool big = paper.Id == StudioIds.PosterPaper, book = WritingIds.IsBook(made);
            int need = book ? 4 : big ? 2 : 1;
            byte hue = inkLeft >= need ? inkHue : ink.Hue;
            if (inkLeft < need && ink.IsEmpty) { missing = "Hier fehlt Druckfarbe."; return null; }
            job = new StudioJob(new ItemStack(made, 1, 0, work.Extra) { Hue = book ? (byte)0 : hue }, book ? BookSeconds : big ? PosterSeconds : SheetSeconds, need, 1);
        }
        if (done.IsEmpty) return job;
        if (!done.SameKind(job.Out)) missing = "Erst das Fertige herausnehmen.";
        else if (done.Count >= MostOut) missing = "Mehr Fertiges passt nicht hinein.";
        return missing.Length > 0 ? null : job;
    }

    // ---------------- Was die Spieler sehen ----------------

    /// <summary>Die fünf Felder und dahinter ein Merkzettel: wie weit der Gang ist, ob gerade gearbeitet wird, wie viel Farbe noch auf dem Ballen ist.</summary>
    public static ItemStack[] Show(IReadOnlyList<ItemStack> slots, double progress, bool runs, int inkLeft, byte inkHue) =>
        [.. slots, new ItemStack(StudioIds.First, 1 + System.Math.Clamp((int)(progress * 50) * 2, 0, 98), 0, (runs ? 1 : 0) | System.Math.Clamp(inkLeft, 0, 255) << 1) { Hue = inkHue }];

    public static StudioView View(IReadOnlyList<ItemStack>? shown) => shown is not { Count: Slots + 1 } s ? default
        : new(s[Work], s[Paper], s[Ink], s[Extra], s[Out], s[Slots].Count - 1, (s[Slots].Extra & 1) != 0, s[Slots].Extra >> 1, s[Slots].Hue);

    /// <summary>Die Zeilen unter dem Namen, wenn man ein Gerät ansieht.</summary>
    public static string Line(ushort block, StudioView v)
    {
        if (!StudioIds.IsWorks(block)) return v.Work.IsEmpty ? "" : ItemRegistry.Get(v.Work.Id).Name;
        var part = StudioIds.Of(block).Kind.Part;
        static string Of(ItemStack s) => s.Count > 1 ? $"{s.Count} {ItemRegistry.Get(s.Id).Name}" : ItemRegistry.Get(s.Id).Name;
        if (part == StudioPart.PlateCamera) return v.Work.IsEmpty ? "Keine Platte eingelegt" : Of(v.Work);
        if (v.IsEmpty && v.InkLeft == 0) return "Leer";
        var lines = new List<string>();
        if (!v.Work.IsEmpty) lines.Add(IsPress(part) ? $"Vorlage: {ItemRegistry.Get(v.Work.Id).Name}" : Of(v.Work));
        if (!v.Paper.IsEmpty) lines.Add(Of(v.Paper));
        if (IsPress(part))
        {
            if (!v.Extra.IsEmpty) lines.Add(ItemRegistry.Get(v.Extra.Id).Name);
            if (!v.Ink.IsEmpty || v.InkLeft > 0) lines.Add($"Farbe für {v.Ink.Count * SheetsPerInk + v.InkLeft} Blatt");
        }
        else
        {
            if (!v.Ink.IsEmpty) lines.Add(Of(v.Ink));
            if (!v.Extra.IsEmpty) lines.Add(Of(v.Extra));
        }
        if (v.Percent > 0) lines.Add($"{v.Percent} %");
        if (!v.Out.IsEmpty) lines.Add($"Fertig: {Of(v.Out)}");
        return string.Join('\n', lines);
    }
}
