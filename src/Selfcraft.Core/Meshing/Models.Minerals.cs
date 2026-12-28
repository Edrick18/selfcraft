using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>Formen der Gruppe „Erze“ (<see cref="Minerals"/>) in der Hand, am Boden und im Fach. Wie sie lose in der Welt liegen, steht in <c>Models.Loose.cs</c>.</summary>
public static partial class Models
{
    private static IReadOnlyList<ModelBox>? MineralsItem(ushort id)
    {
        int T(int k) => Minerals.Tile(k);
        int T2(int k) => Minerals.Tile2(k);
        var l = new List<ModelBox>();
        switch (id)
        {
            case ItemIds.Sphalerite: // kantige, glänzende Kristalle, dicht verwachsen
                MfLump(l, 401, 0, 0, 0, 3.2f, 2.8f, 3.0f, 5, T(Minerals.TileZincLump), spread: 1.35f);
                MfLump(l, 402, -3.4f, -1.3f, 1.0f, 1.4f, 1.2f, 1.3f, 2, T(Minerals.TileZincLump), spread: 1.3f);
                return MfFit(l, 9);
            case ItemIds.Bismuthinite: // ein Büschel flacher, langer Nadeln
                foreach (var (x, z, w, h, rx, ry, rz) in new[]
                         {
                             (0f, 0f, 1.1f, 8.6f, 4f, 10f, -6f), (1.5f, 0.6f, 0.9f, 7.4f, -6f, 32f, -20f), (-1.5f, 0.4f, 0.9f, 7.0f, 6f, -24f, 18f),
                             (0.5f, -1.4f, 0.8f, 6.4f, -20f, 8f, -8f), (-0.6f, 1.5f, 0.8f, 6.0f, 22f, -10f, 10f), (2.4f, -0.8f, 0.7f, 4.8f, -14f, 50f, -34f),
                             (-2.4f, -0.6f, 0.7f, 5.0f, -12f, -46f, 34f),
                         })
                    l.Add(MfR(x - w, 0, z - w * 0.55f, x + w, h, z + w * 0.55f, T(Minerals.TileBismuthLump), rx, ry, rz, x, 0, z));
                MfLump(l, 411, 0, 0.6f, 0, 2.8f, 1.3f, 2.4f, 3, T(Minerals.TileBismuthLump));
                return MfFit(l, 10);
            case ItemIds.Lignite: // spaltet wie Holz: flache Platten übereinander
                l.Add(MfR(-4.2f, 0, -2.6f, 3.8f, 1.7f, 2.8f, T(Minerals.TileLigniteLump), 0, 8, 2, 0, 0.8f, 0));
                l.Add(MfR(-3.4f, 1.5f, -2.9f, 4.4f, 3.2f, 2.0f, T(Minerals.TileLigniteLump), 0, -7, -3, 0, 2.3f, 0));
                l.Add(MfR(-3.8f, 3.0f, -2.0f, 2.4f, 4.4f, 2.4f, T(Minerals.TileLigniteLump), 2, 15, 1, 0, 3.7f, 0));
                l.Add(MfR(3.0f, 0, 2.0f, 5.6f, 1.2f, 4.0f, T(Minerals.TileLigniteLump), 0, 34, 0, 4.3f, 0.6f, 3));
                return MfFit(l, 9.5f);
            case ItemIds.Anthracite: // hart und scharfkantig, größer gebrochen als Steinkohle
                MfLump(l, 421, 0, 0, 0, 3.7f, 3.1f, 3.3f, 4, T(Minerals.TileAnthraciteLump), spread: 1.5f);
                MfLump(l, 422, 3.6f, -1.6f, 1.6f, 1.5f, 1.2f, 1.4f, 2, T(Minerals.TileAnthraciteLump), spread: 1.6f);
                return MfFit(l, 9);
            case ItemIds.MalachiteChunk: // traubige Kruste: runde Knollen, dicht an dicht
                MfLump(l, 431, 0, 0, 0, 3.3f, 2.4f, 2.9f, 5, T(Minerals.TileMalachiteLump), spread: 1.15f);
                MfLump(l, 432, 2.9f, -0.6f, 1.5f, 1.8f, 1.6f, 1.7f, 3, T(Minerals.TileMalachiteLump), spread: 1.1f);
                MfLump(l, 433, -2.5f, -0.9f, -1.7f, 1.6f, 1.3f, 1.5f, 2, T(Minerals.TileMalachiteLump), spread: 1.1f);
                return MfFit(l, 9.5f);
            case ItemIds.LimoniteChunk: // erdig und mürbe: ein flacher Klumpen, Krümel daneben
                MfLump(l, 441, 0, 0, 0, 3.9f, 2.2f, 3.3f, 5, T(Minerals.TileLimoniteLump), spread: 1.25f);
                MfLump(l, 442, -3.9f, -1.0f, 1.6f, 1.4f, 0.9f, 1.3f, 2, T(Minerals.TileLimoniteLump));
                MfLump(l, 443, 3.7f, -1.1f, 1.9f, 1.0f, 0.7f, 0.9f, 1, T(Minerals.TileLimoniteLump));
                return MfFit(l, 9.5f);
            case ItemIds.MagnetiteChunk: // dicht und schwer: kantige Körner, wenig versetzt
                MfLump(l, 451, 0, 0, 0, 3.2f, 3.0f, 3.1f, 3, T(Minerals.TileMagnetiteLump), spread: 1.6f);
                MfLump(l, 452, 3.0f, -1.2f, -1.4f, 1.6f, 1.5f, 1.5f, 1, T(Minerals.TileMagnetiteLump));
                MfLump(l, 453, -2.8f, -1.6f, 1.8f, 1.2f, 1.2f, 1.2f, 1, T(Minerals.TileMagnetiteLump));
                return MfFit(l, 8.5f);
            case ItemIds.Chromite: // spaltet nach den Bändern: zwei flache, kantige Stücke, ein Splitter daneben
                MfLump(l, 461, 0, 0, 0, 3.8f, 1.7f, 3.1f, 4, Minerals.ChromiteLumpTile, spread: 1.5f);
                MfLump(l, 462, 0.8f, 2.1f, -0.5f, 2.6f, 1.2f, 2.1f, 3, Minerals.ChromiteLumpTile, spread: 1.4f);
                MfLump(l, 463, -3.6f, -0.9f, 1.8f, 1.2f, 0.7f, 1.0f, 1, Minerals.ChromiteLumpTile);
                return MfFit(l, 9);
            case ItemIds.Pyrite: // verwachsene Würfel, gerade gewachsen und nur wenig gekippt
                foreach (var (x, y, z, s, turn) in new[]
                         {
                             (0f, 0f, 0f, 2.6f, 12f), (2.6f, 0.4f, 1.2f, 1.7f, 34f), (-2.3f, -0.6f, 1.5f, 1.9f, -20f), (0.7f, 1.9f, -1.5f, 1.8f, 28f), (-1.4f, -0.8f, -2.2f, 1.6f, 6f),
                         })
                    l.Add(MfR(x - s, y - s, z - s, x + s, y + s, z + s, T2(Minerals.Tile2PyriteLump), 3, turn, -2, x, y, z));
                return MfFit(l, 8.5f);
            case ItemIds.Galena: // ein großer Würfel, der in Treppen gespalten ist
                l.Add(MfR(-3.2f, 0, -3.0f, 3.2f, 3.4f, 3.0f, T2(Minerals.Tile2GalenaLump), 0, 14, 0, 0, 0, 0));
                l.Add(MfR(-3.2f, 3.4f, -3.0f, 1.4f, 4.8f, 1.6f, T2(Minerals.Tile2GalenaLump), 0, 14, 0, 0, 0, 0));
                l.Add(MfR(-3.2f, 4.8f, -3.0f, -0.6f, 6.0f, 0.1f, T2(Minerals.Tile2GalenaLump), 0, 14, 0, 0, 0, 0));
                l.Add(MfR(2.6f, 0, 1.6f, 5.2f, 2.2f, 4.2f, T2(Minerals.Tile2GalenaLump), 0, 37, 0, 3.9f, 0, 2.9f));
                return MfFit(l, 8.5f);
            case ItemIds.Cerussite: // ein Bündel schlanker Stängel, nach allen Seiten verwachsen, auf erdigem Fuß
                foreach (var (x, z, w, h, rx, ry, rz) in new[]
                         {
                             (0f, 0f, 0.9f, 7.6f, 3f, 20f, -4f), (1.3f, 0.7f, 0.8f, 6.8f, 10f, 40f, -26f), (-1.3f, 0.5f, 0.8f, 6.6f, 12f, -18f, 28f), (0.3f, -1.3f, 0.7f, 6.2f, -28f, 12f, -6f),
                             (-0.4f, 1.4f, 0.7f, 6.0f, 32f, -8f, 8f), (2.1f, -0.7f, 0.6f, 5.0f, -18f, 60f, -48f), (-2.1f, -0.5f, 0.6f, 5.2f, -14f, -50f, 46f),
                         })
                    l.Add(MfR(x - w, 0, z - w, x + w, h, z + w, T2(Minerals.Tile2CerussiteLump), rx, ry, rz, x, 0, z));
                MfLump(l, 471, 0, 0.5f, 0, 2.9f, 1.5f, 2.6f, 3, T2(Minerals.Tile2CerussiteLump));
                return MfFit(l, 9.5f);
            case var lump when OreLumps.Is(lump): return OreLumpForm(id);
            default: return Minerals.IsLoose(id) ? ItemForm(id) : null; // Brocken wie die alten losen Erze (Models.FormsPlant.cs)
        }
    }

    // ---------------- Klumpen ----------------

    /// <summary>Längste Kante eines Klumpens je Güte in Pixeln, arm bis ergiebig. Der ergiebige ist mehr als doppelt so lang wie der arme.</summary>
    private static readonly float[] LumpLong = [6.4f, 9, 11.7f, 14.6f];

    /// <summary>
    /// Nach welchem Ding richtet sich die Größe im Fach und auf der Ablage? Beides rückt jeden Körper so nah heran, wie Platz ist; ein armer Klumpen
    /// sähe dort so groß aus wie ein ergiebiger. Darum gilt für alle Güten der Maßstab der größten. Sonst das Ding selbst.
    /// </summary>
    internal static ushort SizedLike(ushort id) => GrowBags.Is(id) ? ItemIds.GrowBag : // Zuchtsäcke: alle gleich groß, auch mit Pilzen daran
        GunParts.Of(id) is { Slot: PartSlot.Barrel } ? LongestLike(id) : !OreLumps.Is(id) ? id
        // den silberhaltigen Bleiglanz gibt es nur arm und mittel, er misst sich am ergiebigen Bleiglanz
        : OreLumps.Of(OreLumps.SortOf(id) == OreLumps.SilverGalenaSort ? OreLumps.GalenaSort : OreLumps.SortOf(id), OreGrade.Bountiful);

    /// <summary>
    /// Ein Klumpen (<see cref="OreLumps"/>): ein Brocken Gestein, aus dem das Erz bricht. Je besser die Güte, desto größer der Stein und desto mehr Erz
    /// sitzt daran; am ergiebigen ist kaum noch Gestein zu sehen. Jede Sorte bricht auf ihre Art: Kupferkies und Zinkblende kantig, Zinnstein in kurzen
    /// Säulen, Hämatit in Nieren, Malachit als Kruste, Limonit in mürben Fladen, Magnetit in Würfeln, Wismutglanz in Nadeln, Pyrit in geraden Würfeln,
    /// Bleiglanz in Treppen, Weißbleierz in Sternen aus Stängeln, Silber im Quarz in krummen Drähten, silberhaltiger Bleiglanz in flachen
    /// Plättchen, Ilmenit in dünnen Tafeln, Rhodochrosit in schiefen Würfeln.
    /// </summary>
    private static List<ModelBox> OreLumpForm(ushort id)
    {
        int sort = OreLumps.SortOf(id), grade = (int)OreLumps.GradeOf(id), rock = BlockRegistry.Get(OreLumps.BlockOf(id)).TileSide, seed = 470 + sort * 20 + grade;
        int ore = sort switch
        {
            0 => BlockRegistry.TileLooseCopper, 1 => MfTile(MaterialFormParts.Cassiterite), 2 => MfTile(MaterialFormParts.IronOre),
            OreLumps.ChromiteSort => Minerals.ChromiteLumpTile,
            >= OreLumps.SilverQuartzSort => ItemRegistry.Get(OreLumps.Chunks(id).Id).Tile, // wie ihre Brocken (Paket Erze)
            >= OreLumps.PyriteSort => Minerals.Tile2(Minerals.Tile2PyriteLump + sort - OreLumps.PyriteSort),
            _ => Minerals.Tile(sort switch
            {
                3 => Minerals.TileMalachiteLump, 4 => Minerals.TileLimoniteLump, 5 => Minerals.TileMagnetiteLump,
                OreLumps.ZincSort => Minerals.TileZincLump, _ => Minerals.TileBismuthLump,
            }),
        };
        var l = new List<ModelBox>();
        const float rx = 4.6f, ry = 3.3f, rz = 4.0f;
        if (sort == OreLumps.GalenaSort) seed += 40; // sonst geriete der reiche fast so breit wie der ergiebige
        MfLump(l, seed, 0, 0, 0, rx, ry, rz, 3 + grade, rock, spread: 0.8f);
        int spots = grade switch { 0 => 2, 1 => 5, 2 => 8, _ => 12 };
        float size = grade switch { 0 => 1.2f, 1 => 1.35f, 2 => 1.55f, _ => 1.85f };
        float far = sort is 1 or OreLumps.BismuthSort or OreLumps.CerussiteSort or OreLumps.SilverQuartzSort ? 1 : 0.84f; // Säulen und Nadeln stehen weiter heraus, sonst steckten sie im Stein
        for (int i = 0; i < spots; i++)
        {
            // gleichmäßig um den Stein verteilt, der erste vorn oben, wo man hinsieht
            float up = 0.62f - 1.35f * i / MathF.Max(5, spots), turn = 0.7f + i * 2.39996f, flat = MathF.Sqrt(1 - up * up);
            float x = flat * MathF.Sin(turn) * rx * far, y = up * ry * (far + 0.11f), z = flat * MathF.Cos(turn) * rz * far;
            float s = size * (0.8f + 0.4f * MfRand(seed, i, 11));
            Ore(i, x, y, z, s);
        }
        return MfFit(l, LumpLong[grade]);

        void Ore(int i, float x, float y, float z, float s)
        {
            int at = seed * 40 + i;
            float r(int k) => MfRand(at, i, k) - 0.5f;
            switch (sort)
            {
                case 1: // zwei kurze Säulen, schräg aus dem Stein
                    for (int k = 0; k < 2; k++)
                        l.Add(MfR(x - s * 0.5f, y - s, z - s * 0.5f, x + s * 0.5f, y + s * 1.1f, z + s * 0.5f, ore, r(k) * 90 + z * 14, r(k + 2) * 90, r(k + 4) * 60 - x * 12, x, y, z));
                    break;
                case 2: MfLump(l, at, x, y, z, s * 1.35f, s * 1.2f, s * 1.35f, 2, ore, spread: 1.1f); break;
                case 3: MfLump(l, at, x, y, z, s * 1.55f, s * 1.15f, s * 1.5f, 2, ore, spread: 0.9f); break;
                case 4: MfLump(l, at, x, y, z, s * 1.7f, s * 0.95f, s * 1.6f, 2, ore, spread: 0.7f); break;
                case 5: // einzelne Würfel, jeder anders gekippt
                    l.Add(MfR(x - s * 0.85f, y - s * 0.85f, z - s * 0.85f, x + s * 0.85f, y + s * 0.85f, z + s * 0.85f, ore, r(0) * 80, r(1) * 90, r(2) * 80, x, y, z));
                    if (i % 2 == 0) l.Add(MfR(x, y - s * 0.2f, z - s * 0.5f, x + s * 1.1f, y + s * 0.9f, z + s * 0.6f, ore, r(3) * 80, r(4) * 90, r(5) * 80, x + s * 0.5f, y + s * 0.3f, z));
                    break;
                case OreLumps.BismuthSort: // ein Büschel Nadeln
                    for (int k = 0; k < 3; k++)
                        l.Add(MfR(x - s * 0.36f, y - s * 1.7f, z - s * 0.24f, x + s * 0.36f, y + s * 1.7f, z + s * 0.24f, ore, r(k) * 70 + z * 16, r(k + 3) * 90, r(k + 6) * 70 - x * 14, x, y, z));
                    break;
                case OreLumps.PyriteSort: // Würfel, alle fast gleich ausgerichtet, einer im anderen
                    l.Add(MfR(x - s * 0.95f, y - s * 0.95f, z - s * 0.95f, x + s * 0.95f, y + s * 0.95f, z + s * 0.95f, ore, r(0) * 16, r(1) * 36, r(2) * 16, x, y, z));
                    if (i % 2 == 0) l.Add(MfR(x - s * 0.3f, y + s * 0.2f, z - s * 0.4f, x + s * 1.2f, y + s * 1.4f, z + s * 0.9f, ore, r(3) * 16, r(4) * 36 + 20, r(5) * 16, x, y, z));
                    break;
                case OreLumps.GalenaSort: // ein Würfel mit einer Stufe darauf, beide gleich gedreht
                {
                    float ax = r(0) * 24, ay = r(1) * 60, az = r(2) * 24;
                    l.Add(MfR(x - s * 1.15f, y - s, z - s * 1.1f, x + s * 1.15f, y + s * 0.7f, z + s * 1.1f, ore, ax, ay, az, x, y, z));
                    l.Add(MfR(x - s * 1.15f, y + s * 0.7f, z - s * 1.1f, x + s * 0.2f, y + s * 1.3f, z + s * 0.4f, ore, ax, ay, az, x, y, z));
                    break;
                }
                case OreLumps.CerussiteSort: // ein Stern aus schlanken Stängeln
                    for (int k = 0; k < 4; k++)
                        l.Add(MfR(x - s * 0.28f, y - s * 1.5f, z - s * 0.28f, x + s * 0.28f, y + s * 1.5f, z + s * 0.28f, ore, r(k) * 130 + z * 10, r(k + 4) * 90, r(k + 8) * 130 - x * 8, x, y, z));
                    break;
                case OreLumps.SilverQuartzSort: // krumme Drähte: zwei dünne Stücke, das zweite am Ende des ersten abgeknickt
                    l.Add(MfR(x - s * 0.26f, y - s * 1.3f, z - s * 0.26f, x + s * 0.26f, y + s * 0.9f, z + s * 0.26f, ore, r(0) * 90 + z * 12, r(1) * 90, r(2) * 90 - x * 10, x, y, z));
                    l.Add(MfR(x - s * 0.24f, y + s * 0.5f, z - s * 0.24f, x + s * 0.24f, y + s * 2.0f, z + s * 0.24f, ore, r(3) * 130, r(4) * 90, r(5) * 130, x, y + s * 0.6f, z));
                    break;
                case OreLumps.SilverGalenaSort: // flache Plättchen übereinander
                    l.Add(MfR(x - s * 1.3f, y - s * 0.3f, z - s * 1.2f, x + s * 1.3f, y + s * 0.3f, z + s * 1.2f, ore, r(0) * 50, r(1) * 90, r(2) * 50, x, y, z));
                    l.Add(MfR(x - s * 0.8f, y + s * 0.3f, z - s * 0.9f, x + s * 1.0f, y + s * 0.8f, z + s * 0.7f, ore, r(3) * 50, r(4) * 90, r(5) * 50, x, y, z));
                    break;
                case OreLumps.IlmeniteSort: // dünne, hochkant stehende Tafeln
                    for (int k = 0; k < 2; k++)
                        l.Add(MfR(x - s * 1.2f, y - s * 1.1f, z - s * 0.22f, x + s * 1.2f, y + s * 1.1f, z + s * 0.22f, ore, r(k) * 40, r(k + 2) * 180, r(k + 4) * 40, x, y, z));
                    break;
                case OreLumps.RhodochrositeSort: // schiefe Würfel, auf der Ecke stehend
                    l.Add(MfR(x - s * 0.95f, y - s * 0.95f, z - s * 0.95f, x + s * 0.95f, y + s * 0.95f, z + s * 0.95f, ore, 45 + r(0) * 20, r(1) * 90, 35 + r(2) * 20, x, y, z));
                    break;
                default: MfLump(l, at, x, y, z, s * 1.3f, s * 1.15f, s * 1.25f, 2, ore, spread: 1.5f); break;
            }
        }
    }
}
