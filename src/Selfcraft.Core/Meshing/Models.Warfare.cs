using Selfcraft.Core.Items;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Kriegswaffen: Streitkolben, Streitaxt und Rabenschnabel für eine Hand, Hellebarde, Zweihandaxt und Pike für beide. Auch sie
/// formt jedes Metall in seinem <see cref="ToolStyle"/>: Kupfer rund und verschnürt, Bronze gegossen mit Ringen, Scheiben und
/// geschwungenen Blättern, Eisen kantig mit Bart und Hörnern, Stahl schlank mit Dornen, durchbrochenen Klingen und Schaftfedern.
/// Alles bleibt mit |x| + |y| ≤ 13,5 im Block: oben ist nur für Spitzen Platz, breite Blätter sitzen tiefer.
/// </summary>
public static partial class Models
{
    private sealed partial class Smith
    {
        /// <summary>Ein Stück mit quadratischem Querschnitt um die Stielmitte.</summary>
        private void Core(float half, float y0, float y1, int tile) => B(-half, y0, -half, half, y1, half, tile);

        /// <summary>Dasselbe nach allen vier Seiten: Schlagblätter und Buckel eines Kolbens.</summary>
        private void Wings(float from, float to, float y0, float y1, float half, int tile)
        {
            B(from, y0, -half, to, y1, half, tile);
            B(-to, y0, -half, -from, y1, half, tile);
            B(-half, y0, from, half, y1, to, tile);
            B(-half, y0, -to, half, y1, -from, tile);
        }

        /// <summary>Die geschliffenen Enden der Schlagblätter: wie <see cref="Wings"/>, angelassen mit dem Saum innen.</summary>
        private void KeenWings(float from, float to, float y0, float y1, float half)
        {
            float a = from + (to - from) * SeamFrom, b = from + (to - from) * SeamTo;
            if (seam >= 0) { Wings(from, a, y0, y1, half, edge); Wings(a, b, y0, y1, half, seam); }
            Wings(seam < 0 ? from : b, to, y0, y1, half, keen);
        }

        /// <summary>
        /// Langer Schaft der Stangenwaffen: reicht weit unter die Faust, mit zwei Griffwicklungen. Kupfer ist verschnürt, Bronze
        /// beringt, Eisen hat einen Dorn am Fuß, Stahl eine Kappe und Schaftfedern bis unter den Kopf.
        /// </summary>
        private void Pole(float top, float half)
        {
            Core(half, -11.5f, top, grip);
            Core(half + 0.2f, -12.5f, -11.5f, Pick(grip, edge, head, head));
            Core(half + 0.15f, -8.5f, -5.5f, Leather);
            Core(half + 0.15f, -2, 0, Leather);
            if (style == ToolStyle.Hammered) Core(half + 0.2f, 1.5f, 2.5f, Cord);
            if (style == ToolStyle.Cast)
            {
                Core(half + 0.2f, -10.5f, -9.75f, edge);
                Core(half + 0.2f, 1.5f, 2.25f, edge);
            }
            if (style == ToolStyle.Forged) Core(half + 0.1f, -11.5f, -10.75f, head);
            if (style != ToolStyle.Refined) return;
            foreach (float s in new[] { -1f, 1f })
            {
                B(-0.3f, 0.5f, MathF.Min(half * s, (half + 0.22f) * s), 0.3f, top - 1, MathF.Max(half * s, (half + 0.22f) * s), head);
                B(-0.2f, 1.25f, MathF.Min((half + 0.22f) * s, (half + 0.4f) * s), 0.2f, 1.75f,
                    MathF.Max((half + 0.22f) * s, (half + 0.4f) * s), edge);
            }
        }

        // ---------------- Einhändig ----------------

        public bool Mace()
        {
            Shaft(3); // kurzer Schaft: der Kopf sitzt tiefer als bei der Axt
            switch (style)
            {
                case ToolStyle.Hammered: // runder Kolben aus Kupfer mit zwei Buckeln, darunter verschnürt, oben der Keil
                    Core(1.2f, 0.5f, 2.5f, Cord);
                    // die Kugel in Scheiben, jede mit abgefasten Ecken
                    foreach (var (y0, y1, half) in new[]
                             {
                                 (2.5f, 3f, 1.25f), (3f, 3.5f, 2f), (3.5f, 4.5f, 2.6f), (4.5f, 6.5f, 3.1f), (6.5f, 7.5f, 2.6f), (7.5f, 8f, 2f),
                                 (8f, 8.5f, 1.25f),
                             })
                    {
                        B(-half, y0, -half * 0.7f, half, y1, half * 0.7f, head);
                        B(-half * 0.7f, y0, -half, half * 0.7f, y1, half, head);
                    }
                    Core(0.5f, 8.5f, 9.5f, grip);
                    foreach (float s in new[] { -1f, 1f }) // je ein Buckel vorn und hinten
                        B(-0.75f, 4.75f, MathF.Min(3.1f * s, 3.7f * s), 0.75f, 6.25f, MathF.Max(3.1f * s, 3.7f * s), edge);
                    break;
                case ToolStyle.Cast: // Buckelkolben: Tülle mit Ringen, zwei Kränze spitzer Buckel
                    Core(1.3f, 0, 0.75f, edge);
                    Core(1.05f, 0.75f, 2.5f, head);
                    Core(1.5f, 2.5f, 3.25f, edge);
                    Core(1.4f, 3.25f, 8, head);
                    foreach (float y in new[] { 3.5f, 6.25f })
                    {
                        Wings(1.4f, 2.75f, y, y + 1.5f, 0.75f, head);
                        Wings(2.75f, 3.75f, y + 0.4f, y + 1.1f, 0.35f, edge);
                    }
                    foreach (float sx in new[] { -1f, 1f })
                    foreach (float sz in new[] { -1f, 1f })
                        B(MathF.Min(1.4f * sx, 2.1f * sx), 5, MathF.Min(1.4f * sz, 2.1f * sz),
                            MathF.Max(1.4f * sx, 2.1f * sx), 6, MathF.Max(1.4f * sz, 2.1f * sz), edge);
                    Core(0.8f, 8, 8.75f, head);
                    Core(0.45f, 8.75f, 9.75f, edge);
                    break;
                case ToolStyle.Forged: // Schlagblattkolben: kantig gezackte Blätter
                    Core(1.3f, 0.75f, 1.75f, head);
                    Core(0.9f, 1.75f, 7.75f, head);
                    Wings(0.9f, 2.25f, 2, 7.5f, 0.5f, head);
                    KeenWings(2.25f, 4, 6, 7.5f, 0.45f);
                    Wings(2.25f, 3, 4, 5.5f, 0.45f, head);
                    KeenWings(2.25f, 4, 2, 3.5f, 0.45f);
                    Core(1.1f, 7.75f, 8.75f, edge);
                    break;
                default: // gotischer Kolben: spitze Blätter, Dorn und Handscheibe
                    Core(1.7f, -4.5f, -3.75f, head);
                    Core(1.2f, 0.75f, 1.5f, edge);
                    Core(0.75f, 1.5f, 7.5f, head);
                    Wings(0.75f, 1.75f, 1.5f, 7.5f, 0.3f, head);
                    Wings(1.75f, 2.75f, 3, 7, 0.3f, head);
                    Wings(2.75f, 3.5f, 4.5f, 6.5f, 0.3f, head);
                    KeenWings(3.5f, 4.5f, 5.25f, 6, 0.25f);
                    Core(0.55f, 7.5f, 8.5f, head);
                    Keen(-0.3f, 8.5f, 0.3f, 10.5f, 0.3f, 3);
                    break;
            }
            return true;
        }

        public bool BattleAxe()
        {
            Shaft(Pick(8.5f, 9, 8.5f, 8.5f));
            Draw(Pick(9.5f, 9f, 8.5f, 9f), Pick(1f, 3f, 3f, 3f), Pick<string[]>(
            [ // Kupfer: volles Halbmondblatt mit Hörnern, zweimal verschnürt
                "...#+..",
                "..###+.",
                "ccc###+",
                ".w####+",
                ".w####+",
                ".w####+",
                "ccc###+",
                "..###+.",
                "...#+..",
            ],
            [ // Bronze: weit ausschwingendes Fächerblatt an beringter Tülle, hinten ein Knauf
                ".......+.",
                "......#+.",
                "..ooo.##+",
                "..TTT=##+",
                "o#TTT=##+",
                "..TTT=##+",
                "..ooo.##+",
                "......#+.",
                ".......+.",
            ],
            [ // Eisen: Breitaxt mit Horn, langem Bart und kantigem Nacken
                ".......+.",
                ".......#+",
                "......##+",
                "##TTT###+",
                "##TTT###+",
                "##TTT###+",
                "......##+",
                ".......#+",
                ".......#+",
                "......##+",
                "......#+.",
                "......+..",
            ],
            [ // Stahl: schlankes Halbmondblatt mit langen Spitzen und kleinem Durchbruch, Dorn im Nacken
                "......++.",
                "......#=+",
                "..TTT##=+",
                "..TTT###+",
                "++TTT.##+",
                "..TTT###+",
                "..TTT##=+",
                "......#=+",
                "......++.",
            ]));
            return true;
        }

        public bool WarPick()
        {
            Shaft(Pick(8.5f, 9, 8.5f, 9));
            Draw(Pick(9f, 9f, 9f, 10f), 5, Pick<string[]>(
            [ // Kupfer: stumpfer, dicker Schnabel und runde Schlagfläche, verschnürt
                ".....w.....",
                "+###ccc##..",
                "+###ccc###.",
                "+###ccc..##",
                "....ccc...+",
            ],
            [ // Bronze: gegossener Krähenschnabel, tief nach unten gebogen
                ".....o.....",
                "o##.TTT....",
                "o##=TTT==..",
                "o##.TTT.=#.",
                "....ooo..#.",
                ".........+.",
            ],
            [ // Eisen: Vierkanthammer mit Zahnfläche, breiter Schnabel
                "....ww.....",
                "+##.TTT....",
                "+##TTTT##..",
                "+##.TTT.##.",
                "........##+",
                "..........+",
            ],
            [ // Stahl: Kronenhammer, Scheiteldorn, langer dünner Schnabel
                ".....+.....",
                ".....#.....",
                "+...TTT....",
                "+###TTT##..",
                "+...TTT.##.",
                ".......T.#+",
                "..........+",
            ]), depth: Pick(1.2f, 0.9f, 1.3f, 0.7f));
            return true;
        }

        // ---------------- Beidhändig ----------------

        public bool Halberd()
        {
            Pole(7.5f, 0.75f);
            Draw(13, 5, Pick<string[]>(
            [ // Kupfer: Blattdorn, volles rundes Blatt, dicker Haken, verschnürt
                ".....+.....",
                "....+#+....",
                "....+#+....",
                "....+#+....",
                ".....#.....",
                "....ccc.++.",
                ".###ccc###+",
                "##...#####+",
                "+#..ccc###+",
                ".....#####+",
                "....ccc##+.",
                "........++.",
            ],
            [ // Bronze: Dorn mit Mittelrippe, Sichelblatt mit zwei Hörnern, eingerollter Haken
                ".....+.....",
                "....+=+....",
                "....+=+....",
                "....+=+....",
                ".....=.....",
                "....ooo..++",
                ".###TTT.##+",
                "##..TTT###+",
                "#+..TTT##+.",
                ".+..TTT###+",
                "....ooo.##+",
                ".........++",
            ],
            [ // Eisen: langer Vierkantdorn, breites Beil mit schräger Schneide, Reißhaken
                ".....+.....",
                ".....#.....",
                "....+#+....",
                "....+#+....",
                ".....#.....",
                "....TTT....",
                "####TTT..++",
                "##..TTT###+",
                "+...TTT###+",
                "....TTT###+",
                "....TTT.##+",
                "..........+",
            ],
            [ // Stahl: nadelfeiner Dorn, hohl geschliffene Halbmondklinge, langer Schnabel
                ".....+.....",
                ".....+.....",
                ".....=.....",
                "....+=+....",
                ".....=.....",
                "....TTT..++",
                ".+##TTT.##+",
                "+#..TTT=#+.",
                "+...TTT=#+.",
                "....TTT=#+.",
                "....TTT.##+",
                ".........++",
            ]));
            return true;
        }

        public bool GreatAxe()
        {
            Pole(Pick(10f, 9, 9.5f, 10), 0.8f);
            Draw(Pick(10f, 10, 10, 13), 6, Pick<string[]>(
            [ // Kupfer: zwei runde Halbmonde, in der Mitte dick verschnürt
                "...+.....+...",
                "..+#.....#+..",
                ".+##..w..##+.",
                "+###ccccc###+",
                "+####ccc####+",
                "+####ccc####+",
                "+###ccccc###+",
                ".+##.....##+.",
                "..+#.....#+..",
                "...+.....+...",
            ],
            [ // Bronze: Doppelaxt mit schmaler Taille, Rippen und Knauf
                "......o......",
                "......#......",
                "..++..#..++..",
                "+##..ooo..##+",
                "+###.TTT.###+",
                "+####TTT####+",
                "+##==TTT==##+",
                "+####TTT####+",
                "+###.TTT.###+",
                "+##..ooo..##+",
                "++.........++",
            ],
            [ // Eisen: kantige Bartäxte, oben gerade, unten lang herabgezogen
                "...++...++...",
                "..+##...##+..",
                ".+###.w.###+.",
                "+####TTT####+",
                "+####TTT####+",
                "+###.TTT.###+",
                "+##..TTT..##+",
                "+##.......##+",
                "+#.........#+",
                "+...........+",
            ],
            [ // Stahl: zwei Halbmonde an einem schmalen Hals, darüber ein langer Scheiteldorn
                "......+......",
                "......+......",
                "......#......",
                "......#......",
                "..++..#..++..",
                ".+#..TTT..#+.",
                "+##..TTT..##+",
                "+###=TTT=###+",
                "+##..TTT..##+",
                ".+#..TTT..#+.",
                "..++.....++..",
            ]));
            return true;
        }

        public bool Pike()
        {
            Pole(Pick(7f, 7f, 8.5f, 8f), 0.55f);
            Draw(13, 2, Pick<string[]>(
            [ // Kupfer: flaches Lorbeerblatt mit langer Spitze, in der Mitte am breitesten, darunter verschnürt
                "..+..",
                "..#..",
                ".+#+.",
                ".+#+.",
                "+###+",
                "+###+",
                ".+#+.",
                "..#..",
                ".ccc.",
            ],
            [ // Bronze: schlank zugespitztes Blatt, unten am breitesten, auf beringter Tülle
                "..+..",
                "..#..",
                "..#..",
                ".+#+.",
                ".+#+.",
                "+###+",
                "+###+",
                ".+#+.",
                "..T..",
                ".ooo.",
            ],
            [ // Eisen: Vierkantspitze mit langen Schaftbändern
                "..+..",
                ".+#+.",
                ".+#+.",
                "..#..",
                "..T..",
                ".TTT.",
                ".#.#.",
                ".#.#.",
                ".#.#.",
            ],
            [ // Stahl: lange, schmale Raute mit Parierzacken
                "..+..",
                "..=..",
                ".+=+.",
                ".+=+.",
                "..=..",
                "o.=.o",
                "ooToo",
                "..T..",
                ".ooo.",
            ]));
            if (style == ToolStyle.Cast) B(-0.4f, 6, -0.9f, 0.4f, 11, 0.9f, head);
            return true;
        }
    }
}
