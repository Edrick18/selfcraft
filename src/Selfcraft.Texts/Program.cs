using Selfcraft.Texts;

// Selfcraft.Texts [schreiben] [Ordner]: zählt je Datei, was auf Englisch fehlt; mit „schreiben“ trägt es neue Texte ein und nimmt verschwundene heraus
Console.OutputEncoding = System.Text.Encoding.UTF8;
bool write = args.Contains("schreiben");
string root = args.FirstOrDefault(a => a != "schreiben") ?? Environment.CurrentDirectory;
while (!File.Exists(Path.Combine(root, "Selfcraft.sln"))) root = Path.GetDirectoryName(root) ?? throw new Exception("Selfcraft.sln nicht gefunden");

var table = new PhraseTable(root);
var unused = table.Unused().ToList();
int all = 0, missing = 0;
foreach (string area in table.Areas)
{
    var open = table.MissingIn(area).ToList();
    all += table.TextsIn(area).Count;
    missing += open.Count;
    Console.WriteLine($"{area,-28} {table.TextsIn(area).Count,5} Texte, {open.Count,5} fehlen");
    if (!write && open.Count <= 40) foreach (var t in open) Console.WriteLine($"    {t.File}:{t.Line}  {t.Text}");
}
Console.WriteLine($"Zusammen {all} Texte, {missing} fehlen, {unused.Count} überzählig");
if (!write) foreach (var p in unused.Take(40)) Console.WriteLine($"    überzählig in {p.Area}: {p.German}");
if (write) table.Write();
return !write && missing + unused.Count > 0 ? 1 : 0;
