using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>Die Deckungen (<see cref="RoofKind"/>) auf einer Dachfläche: was darauf liegt, was sie trägt und wie sie endet.</summary>
public static partial class Models
{
    private sealed partial class RoofBuilder
    {
        // Kacheln der Gruppe Deckstoffe (TextureAtlas.Roofing.cs): 0–5 die Deckungen selbst (RoofKind), dahinter Holz, Kanten und Giebel
        private const int Straw = 0, Shingle = 1, Clay = 2, SlatePlates = 3, Patina = 4, Zinc = 5, Rafter = 6, RafterEnd = 7, Lath = 8, Boards = 9, StrawEnds = 10,
            Fringe = 11, StrawUnder = 12, Pole = 13, ReedMat = 14, ShingleEdge = 15, ClayEdge = 16, ClayUnder = 17, SlateEdge = 18, Lead = 19, CopperTrim = 20,
            SlateWall = 21, SheetWall = 22, Steel = 23, SheetUnder = 24, Sheathing = 25, DarkBoards = 26, ClayCap = 27;

        /// <summary>Höhe der Unterseite über der Ebene der Form: Die Deckung liegt auf Latten, darunter die Sparren.</summary>
        private const float Deck = -0.3f;

        // Alles, was sich quer wiederholt (Ziegelwellen, Falze, Sparren), liegt spiegelgleich im Block. Darum treffen sich die Wellen zweier
        // Flächen an Grat und Kehle genau.
        private void Cover(RoofPlane p)
        {
            switch (_kind)
            {
                case RoofKind.Thatch or RoofKind.AgedThatch: ThatchCover(p); break;
                case RoofKind.Shingle: ShingleCover(p); break;
                case var k when Roofs.IsCeramic(k): TileCover(p); break;
                case RoofKind.Bamboo: BambooCover(p); break; // Content/Deco/Models.DecoRoofs.cs
                case var k when Roofs.IsWooden(k): BoardCover(p); break; // Models.Roofs.Boards.cs
                case RoofKind.Slate: SlateCover(p); break;
                case RoofKind.Copper: CopperCover(p); break;
                case RoofKind.Earth: EarthCover(p); break; // Models.Roofs.Earth.cs
                default: SheetCover(p); break;
            }
        }

        private bool Eaves(RoofPlane p) => p.Low && LowSide(p) == Roofs.Open;

        /// <summary>
        /// Schnee auf der Deckung, eine glatte Lage mit Kanten ringsum. Sie liegt so hoch, dass die Reihen verschwinden; Firstziegel und die
        /// Falze des Kupfers schauen heraus. An der Traufe bleibt der Rand der Deckung frei.
        /// </summary>
        private void SnowCoat(RoofPlane p, float eave, float over)
        {
            if ((_mask & Roofs.Snowy) == 0) return;
            float h = _kind switch
            {
                RoofKind.Thatch or RoofKind.AgedThatch or RoofKind.Earth => 4.4f, RoofKind.Shingle => 2.3f, var k when Roofs.IsCeramic(k) => 2.6f,
                RoofKind.Slate => 1.9f, RoofKind.Copper => 1.35f, RoofKind.Bamboo => 2.4f, var k when Roofs.IsWooden(k) => 2.1f, _ => 2.2f,
            };
            const int snow = BlockRegistry.TileSnow;
            var (from, to) = Span(p, eave - 0.8f);
            float side = over + 0.25f, top = 0.9f;
            const float inset = 0.07f; // ein Haar hinter den Kanten der Deckung, sonst lägen beide in derselben Ebene
            var cuts = Cuts(p, side, top);
            Flat(p, cuts, snow, from, to, h);
            if (p.Low && LowSide(p) is Roofs.Open or Roofs.Seam or Roofs.Joined) Strip(p, cuts, snow, from + inset, 0, from + inset, h);
            else if (p.Low) Chop(p, cuts, snow, inset, front: true, 0, h);
            if (p.High && HighSide(p) is Roofs.Seam or Roofs.Joined) // der Nachbar darüber kann schon getaut sein
            {
                RoofPoint P(float u, float m) => new(u, to - inset, m, u / 16, -m / 16);
                Add(p, cuts, snow, P(20, 0), P(-4, 0), P(-4, h), P(20, h));
            }
            else if (p.High && HighSide(p) != Roofs.Crest) Chop(p, cuts, snow, HighSide(p) == Roofs.Open ? 16 + top : 16 - inset, front: false, 0, h);
            if (p.Left) Rim(p, cuts, snow, LeftSide(p) == Roofs.Open ? -side : inset, true, from, to, 0, h);
            if (p.Right) Rim(p, cuts, snow, RightSide(p) == Roofs.Open ? 16 + side : 16 - inset, false, from, to, 0, h);
        }

        // ---------------- Stroh ----------------

        /// <summary>Zwei dicke Lagen Stroh je Block mit Fransen, unter dem Rand hängen Halme; auf First und Grat ein dicker Wulst.</summary>
        private void ThatchCover(RoofPlane p)
        {
            const float eave = 4.4f, over = 2.2f, course = 8, lip = 2.9f, tail = 1.7f;
            var (from, to) = Span(p, eave);
            var cuts = Cuts(p, over, 1.5f);
            Underside(p, cuts, from, to, StrawTile(StrawUnder), Tile(Pole), Tile(RafterEnd), Tile(Pole));
            for (float a = MathF.Floor(from / course) * course; a < to; a += course)
            {
                float a0 = MathF.Max(a, from), a1 = MathF.Min(a + course, to), shift = 0.41f * (a / course);
                bool lowest = a0 == from && Eaves(p);
                bool cut = a0 == from && p.Low && LowSide(p) == Roofs.Seam; // über einem anderen Dach oder Fenster
                Strip(p, cuts, StrawTile(StrawEnds), a0 + (lowest ? 0.8f : 0), lowest || cut ? Deck : tail, a0, lip, shift, 0.9f);
                if (a1 == to && p.High && HighSide(p) == Roofs.Seam) Strip(p, cuts, StrawTile(StrawEnds), a1, tail, a1, Deck, shift, 0.9f);
                Strip(p, cuts, StrawTile(Straw), a0, lip, a1, tail, shift, (a1 - a0) * Slant);
                Strip(p, cuts, StrawTile(Fringe), a0 - 1.5f, lip - 0.9f, a0 + 0.6f, lip + 0.07f, shift, 2.1f * Slant);
                if (lowest) // Halme, die unter der Traufe hängen, von vorn und von hinten
                {
                    float u0 = -4, u1 = 20;
                    RoofPoint P(float u, float a, float m, float t) => new(u, a, m, u / 16 + 0.5f, t);
                    RoofPoint[] hang = [P(u0, a0 - 1.1f, Deck - 1.7f, 0.19f), P(u1, a0 - 1.1f, Deck - 1.7f, 0.19f), P(u1, a0 + 0.7f, Deck + 0.3f, 0), P(u0, a0 + 0.7f, Deck + 0.3f, 0)];
                    Add(p, cuts, StrawTile(Fringe), hang);
                    Array.Reverse(hang);
                    Add(p, cuts, StrawTile(Fringe), hang);
                }
                foreach (bool left in (bool[])[true, false])
                {
                    if (!(left ? p.Left : p.Right)) continue;
                    int side = left ? LeftSide(p) : RightSide(p);
                    if (side is Roofs.Joined or Roofs.Wall) continue;
                    float u = side == Roofs.Open ? left ? -over : 16 + over : left ? 0 : 16;
                    RoofPoint P(float a, float m) => new(u, a, m, m / 16, -a * Run);
                    float foot = lowest ? 0.8f : 0;
                    if (left) Add(p, cuts, StrawTile(StrawEnds), P(a1, Deck), P(a0 + foot, Deck), P(a0, lip), P(a1, tail));
                    else Add(p, cuts, StrawTile(StrawEnds), P(a0 + foot, Deck), P(a1, Deck), P(a1, tail), P(a0, lip));
                    if (side != Roofs.Open) continue;
                    // Fransen am Ortgang, außen vor der Kante und von innen zu sehen
                    float h = left ? u - 0.12f : u + 0.12f;
                    RoofPoint F(float a, float m, float t) => new(h, a, m, a / 16, t);
                    RoofPoint[] side1 = [F(a1, Deck - 1.5f, 0.19f), F(a0, Deck - 1.5f, 0.19f), F(a0, Deck + 0.9f, 0), F(a1, Deck + 0.9f, 0)];
                    if (!left) Array.Reverse(side1);
                    Add(p, Cuts(p, over + 0.2f, 1.5f), StrawTile(Fringe), side1);
                    Array.Reverse(side1);
                    Add(p, Cuts(p, over + 0.2f, 1.5f), StrawTile(Fringe), side1);
                }
            }
            if (p.Low && LowSide(p) == Roofs.Flush) Chop(p, cuts, StrawTile(StrawEnds), 0, front: true, Deck, tail);
            if (p.High && HighSide(p) is Roofs.Open or Roofs.Flush) Chop(p, cuts, StrawTile(StrawEnds), HighSide(p) == Roofs.Open ? 17.5f : 16, front: false, Deck, tail);
            Gables(p, Tile(ReedMat), Tile(ReedMat), 0.5f, 0.9f);
            Caps(p, StrawTile(Straw), StrawTile(StrawEnds), over + 0.5f, eave - 0.4f, 1.5f, [(4.4f, 2), (4.1f, 3.2f), (2.3f, 3.8f), (0, 4)]);
            SnowCoat(p, eave, over);
        }

        // ---------------- Schindeln und Schiefer ----------------

        private void ShingleCover(RoofPlane p)
        {
            const float eave = 3, over = 1.4f, lip = 1.35f;
            var (from, to) = Span(p, eave);
            var cuts = Cuts(p, over, 1);
            Underside(p, cuts, from, to, Tile(ShingleEdge), Tile(Rafter), Tile(RafterEnd), Tile(Lath));
            Courses(p, cuts, from, to, Tile(Shingle), Tile(ShingleEdge), lip, 0.35f, 1);
            Borders(p, cuts, from, to, lip, over, Tile(Boards), Tile(RafterEnd));
            Gables(p, Tile(Boards), Tile(Boards), 0.5f, 1.1f);
            Caps(p, Tile(Lath), Tile(RafterEnd), over + 0.9f, eave + 0.4f, 0.3f, [(2.6f, 1), (2.6f, 1.75f), (0, 1.9f)]);
            SnowCoat(p, eave, over);
        }

        private void SlateCover(RoofPlane p)
        {
            const float eave = 2.6f, over = 1.4f, lip = 0.75f;
            var (from, to) = Span(p, eave);
            var cuts = Cuts(p, over, 1);
            Underside(p, cuts, from, to, Tile(Sheathing), Tile(Rafter), Tile(RafterEnd), 0);
            Courses(p, cuts, from, to, Tile(SlatePlates), Tile(SlateEdge), lip, 0.1f, 0.9f);
            Borders(p, cuts, from, to, lip, over, Tile(DarkBoards), Tile(RafterEnd));
            Gables(p, Tile(SlateWall), Tile(Boards), 0.5f, 1.1f);
            Caps(p, Tile(Lead), Tile(Lead), over + 0.9f, eave + 0.4f, 0.1f, [(2.4f, 0.5f), (2.3f, 1.05f), (0.9f, 1.15f), (0.7f, 1.5f), (0, 1.65f)]);
            SnowCoat(p, eave, over);
        }

        /// <summary>
        /// Vier Reihen je Block, die sich überdecken: Jede liegt vorn auf der unteren auf (<paramref name="lip"/>) und steckt hinten unter der
        /// nächsten (<paramref name="tail"/>). Ihr Rand steht ein wenig vor und endet Platte für Platte anders (durchsichtige Bildpunkte).
        /// </summary>
        private void Courses(RoofPlane p, List<RoofCut> cuts, float from, float to, int tile, int edge, float lip, float tail, float tip)
        {
            const float course = 4;
            for (float a = MathF.Floor(from / course) * course; a < to; a += course)
            {
                float a0 = MathF.Max(a, from), a1 = MathF.Min(a + course, to);
                int row = (int)MathF.Round(a / course);
                float shift = (row & 3) * 0.28125f, v = ((row & 1) * TextureAtlas.CourseRows + TextureAtlas.CourseEdge) / (float)TextureAtlas.TileSize;
                Strip(p, cuts, edge, a0, a0 == from && Eaves(p) ? Deck : tail, a0, lip, shift, 0.9f);
                float rise = (lip - tail) / course;
                RoofPoint P(float u, float at) => new(u, at, lip - (at - a0) * rise, u / 16 + shift, v - (at - a0) * Slant);
                // vorn über die Reihe darunter hinaus, hinten ein Stück unter die nächste, damit man durch ihre Lücken nicht ins Haus sieht
                Add(p, cuts, tile, P(-4, a0 - tip), P(20, a0 - tip), P(20, a1 + 0.9f), P(-4, a1 + 0.9f));
            }
        }

        // ---------------- Ziegel ----------------

        /// <summary>Drei Reihen gewölbter Ziegel je Block, vier nebeneinander; vorn sieht man in die Höhlung, auf First und Grat liegen Firstziegel.</summary>
        private void TileCover(RoofPlane p)
        {
            const float eave = 3.2f, over = 1.3f, course = 16f / 3, lip = 0.95f, tail = 0.15f, high = 1.15f;
            var (from, to) = Span(p, eave);
            var cuts = Cuts(p, over, 1);
            Underside(p, cuts, from, to, ClayTile(ClayUnder), Tile(Rafter), Tile(RafterEnd), Tile(Lath));
            for (float a = MathF.Floor(from / course + 0.001f) * course; a < to - 0.01f; a += course)
            {
                // Jede Reihe nimmt eine halbe Kachel mit der Unterkante der Ziegel genau unten, die drei Reihen des Blocks jede eine andere Stelle
                int row = (int)MathF.Round(a / course);
                float a0 = MathF.Max(a, from), a1 = MathF.Min(a + course, to), v = (row & 1) * 0.5f + 0.497f, s = (row & 3) * 0.25f;
                v += a0 * Slant;
                Strip(p, cuts, ClayTile(ClayEdge), a0, a0 == from && Eaves(p) ? Deck : tail, a0, lip, 0, 0.9f);
                Strip(p, cuts, ClayTile(Clay), a0, lip, a1, tail, s, v);
                for (float u = 0.6f; u < 16; u += 4)
                {
                    RoofPoint P(float du, float a, float m, float dm) => new(u + du, a, m + dm, (u + du) / 16 + s, v - a * Slant - dm * 0.02f);
                    Add(p, cuts, ClayTile(Clay), P(0, a0, lip, 0), P(0.65f, a0, lip, high), P(0.65f, a1, tail, high), P(0, a1, tail, 0));
                    Add(p, cuts, ClayTile(Clay), P(0.65f, a0, lip, high), P(2.15f, a0, lip, high), P(2.15f, a1, tail, high), P(0.65f, a1, tail, high));
                    Add(p, cuts, ClayTile(Clay), P(2.15f, a0, lip, high), P(2.8f, a0, lip, 0), P(2.8f, a1, tail, 0), P(2.15f, a1, tail, high));
                    Add(p, cuts, ClayTile(ClayEdge), P(0, a0, lip, 0), P(2.8f, a0, lip, 0), P(2.15f, a0, lip, high), P(0.65f, a0, lip, high));
                }
            }
            Borders(p, cuts, from, to, lip + 0.3f, over, Tile(DarkBoards), Tile(RafterEnd));
            Gables(p, Tile(DarkBoards), Tile(Boards), 0.5f, 1.1f);
            Caps(p, ClayTile(ClayCap), ClayTile(ClayEdge), over + 1, eave + 0.3f, 0.6f, [(2.9f, 0.6f), (2.6f, 1.9f), (1.4f, 2.65f), (0, 2.85f)], collars: true);
            SnowCoat(p, eave, over);
        }

        // ---------------- Blech ----------------

        /// <summary>Glatte Kupferbahnen, an den Stößen als Stehfalz hochgekantet, auf Schalung aus Brettern.</summary>
        private void CopperCover(RoofPlane p)
        {
            const float eave = 2.6f, over = 1.4f, top = 0.55f;
            var (from, to) = Span(p, eave);
            var cuts = Cuts(p, over, 1);
            Underside(p, cuts, from, to, Tile(Sheathing), Tile(Rafter), Tile(RafterEnd), 0);
            Flat(p, cuts, Tile(Patina), from, to, top);
            if (Eaves(p)) Strip(p, cuts, Tile(CopperTrim), from, Deck - 0.7f, from, top, 0, 0.9f);
            foreach (float u in (float[])[4, 12])
                Beam(p, cuts, Tile(CopperTrim), Tile(CopperTrim), u - 0.3f, u + 0.3f, top, top + 1.15f, from, to, top: true, bottom: false, foot: Eaves(p));
            Borders(p, cuts, from, to, top + 0.3f, over, Tile(CopperTrim), Tile(CopperTrim));
            Gables(p, Tile(Patina), Tile(Boards), 0.5f, 1.1f);
            Caps(p, Tile(CopperTrim), Tile(CopperTrim), over + 0.8f, eave + 0.3f, 0.3f, [(1.9f, top), (1.8f, 1.2f), (0.8f, 1.5f), (0.7f, 2.2f), (0, 2.35f)]);
            SnowCoat(p, eave, over);
        }

        /// <summary>Wellblech: Die Wellen sind wirklich gekantet und laufen vom First bis zur Traufe durch; darunter Pfetten und Sparren aus Stahl.</summary>
        private void SheetCover(RoofPlane p)
        {
            const float eave = 2.6f, over = 1.2f, low = 0.1f, high = 1.15f;
            var (from, to) = Span(p, eave);
            var cuts = Cuts(p, over, 1);
            Underside(p, cuts, from, to, Tile(SheetUnder), Tile(Steel), Tile(Steel), Tile(Steel));
            for (float u = -4; u < 20; u += 4)
            {
                RoofPoint P(float du, float a, float m) => new(u + du, a, m, (u + du) / 16, -a * Run);
                void Wave(float d0, float m0, float d1, float m1) => Add(p, cuts, Tile(Zinc), P(d0, from, m0), P(d1, from, m1), P(d1, to, m1), P(d0, to, m0));
                Wave(-0.7f, low, 0.7f, low);
                Wave(0.7f, low, 1.3f, high);
                Wave(1.3f, high, 2.7f, high);
                Wave(2.7f, high, 3.3f, low);
                if (Eaves(p)) Add(p, cuts, Tile(SheetUnder), P(0.7f, from, low), P(3.3f, from, low), P(2.7f, from, high), P(1.3f, from, high));
            }
            if (Eaves(p)) Strip(p, cuts, Tile(Steel), from, Deck, from, low, 0, 0.9f);
            Borders(p, cuts, from, to, high, over, Tile(Steel), Tile(Steel));
            Gables(p, Tile(SheetWall), Tile(SheetUnder), 0.5f, 0.6f);
            Caps(p, Tile(Zinc), Tile(Steel), over + 0.8f, eave + 0.3f, 0.4f, [(2.8f, 1.2f), (2.75f, 1.5f), (0, 1.9f)]);
            SnowCoat(p, eave, over);
        }

        // ---------------- Unterbau und Kanten ----------------

        /// <summary>Ebene Bahn von der Traufe bis oben.</summary>
        private void Flat(RoofPlane p, List<RoofCut> cuts, int tile, float a0, float a1, float m)
        {
            RoofPoint P(float u, float a) => new(u, a, m, u / 16, -a * Run);
            Add(p, cuts, tile, P(-4, a0), P(20, a0), P(20, a1), P(-4, a1));
        }

        /// <summary>
        /// Unterseite mit Latten (0: ohne, dann liegt Schalung auf den Sparren) und Sparren. Alles wiederholt sich in jedem Block gleich und
        /// läuft so über das ganze Dach durch; an der Traufe schauen die Sparrenköpfe heraus.
        /// </summary>
        private void Underside(RoofPlane p, List<RoofCut> cuts, float from, float to, int under, int rafter, int end, int lath)
        {
            // Die Unterseite greift um ein Haar über Knick und Blockgrenze: Wo Kanten verschieden geteilt sind, blitzte sonst der Himmel durch
            const float seal = 0.0001f;
            Under(p, [.. cuts.Select(c => c with { C = c.C + seal })], under, from + (_kind is RoofKind.Thatch or RoofKind.AgedThatch && Eaves(p) ? 0.8f : -seal), to + seal, Deck);
            // Steht auf der Oberkante eine Wand, sieht man von unten unter ihr hindurch an die Stirn der Deckung
            if (p.High && HighSide(p) == Roofs.Wall) Chop(p, cuts, under, 16, front: false, Deck, 0);
            // Neben einer Wand ebenso: Die unterste Ecke der Deckung liegt etwas tiefer als der Block daneben
            if (p.Low && p.Left && LeftSide(p) == Roofs.Wall) Rim(p, cuts, under, 0, true, from + Deck, 1, Deck, 0);
            if (p.Low && p.Right && RightSide(p) == Roofs.Wall) Rim(p, cuts, under, 16, false, from + Deck, 1, Deck, 0);
            // Unterkante über einem anderen Dach oder Fenster: eine Leiste schließt den Absatz bis zu dessen Oberkante, von beiden Seiten zu sehen
            if (p.Low && LowSide(p) == Roofs.Seam)
            {
                Strip(p, cuts, end, from, Deck - 1, from, Deck);
                Strip(p, cuts, end, from, Deck, from, Deck - 1);
            }
            foreach (bool left in (bool[])[true, false]) // ebenso an der Seite
            {
                if (!(left ? p.Left && LeftSide(p) == Roofs.Seam : p.Right && RightSide(p) == Roofs.Seam)) continue;
                Rim(p, cuts, end, left ? 0 : 16, left, from, to, Deck - 1, Deck);
                Rim(p, cuts, end, left ? 0 : 16, !left, from, to, Deck - 1, Deck);
            }
            float hang = Deck;
            if (lath != 0)
            {
                hang -= 0.7f;
                foreach (float a in (float[])[-6, 2, 10, 18])
                    if (a > from && a < to) Batten(p, cuts, lath, a, a + 1.4f, hang, Deck);
            }
            var inside = Cuts(p, 0);
            foreach (float u in (float[])[4, 12])
                Beam(p, inside, rafter, end, u - 0.9f, u + 0.9f, hang - 1.6f, hang, Eaves(p) ? from + 0.6f : from, to, foot: Eaves(p));
        }

        /// <summary>Seitliche Kanten der Deckung: am freien Giebel ein Ortgangbrett davor, sonst nur geschlossen.</summary>
        private void Borders(RoofPlane p, List<RoofCut> cuts, float from, float to, float top, float over, int board, int end)
        {
            foreach (bool left in (bool[])[true, false])
            {
                if (!(left ? p.Left : p.Right)) continue;
                int side = left ? LeftSide(p) : RightSide(p);
                if (side is Roofs.Seam or Roofs.Flush) Rim(p, cuts, board, left ? 0 : 16, left, from, to, Deck, top - 0.3f);
                if (side != Roofs.Open) continue;
                float u0 = left ? -over - 0.7f : 16 + over - 0.4f, u1 = left ? -over + 0.4f : 16 + over + 0.7f;
                var wide = Cuts(p, over + 0.7f, 1.25f);
                Beam(p, wide, board, end, u0, u1, Deck - 1.8f, top + 0.35f, Eaves(p) ? from - 0.3f : from, to, top: true, foot: Eaves(p));
                if (p.High && HighSide(p) == Roofs.Open) Chop(p, wide, end, 17.25f, front: false, Deck - 1.8f, top + 0.35f, u0, u1);
            }
            // Darüber geht ein anderes Dach oder ein Fenster weiter: Dessen Unterkante liegt anders, dahinter wäre die Deckung offen
            if (p.High && HighSide(p) == Roofs.Seam) Strip(p, cuts, board, 16, top - 0.3f, 16, Deck);
            if (p.Low && LowSide(p) == Roofs.Seam) Strip(p, cuts, board, from + 0.07f, Deck, from + 0.07f, top - 0.3f); // ein Haar hinter der ersten Reihe
            if (p.Low && LowSide(p) == Roofs.Flush) Chop(p, cuts, board, 0, front: true, Deck, top - 0.3f);
            if (p.High && HighSide(p) is Roofs.Open or Roofs.Flush) Chop(p, cuts, board, HighSide(p) == Roofs.Open ? 17 : 16, front: false, Deck, top - 0.3f);
        }
    }
}
