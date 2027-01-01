namespace Selfcraft.Core.Content;

/// <summary>
/// Das eigene Bildformat: feste Maße und immer gleich viele Bytes. Ein farbiges Bild hat 192 × 128 Punkte in Kacheln zu 4 × 4; jede Kachel nennt zwei Farben
/// (je 16 Bit, 5-6-5) und für jeden Punkt eine von vier Stufen dazwischen. So ist jede Bytefolge der richtigen Länge ein gültiges Bild, und ein fremdes Spiel
/// kann dem Server nichts Kaputtes unterschieben. Ein Holzschnitt hat 96 × 64 Punkte mit je einem Bit: 1 bleibt stehen und druckt.
/// </summary>
public static class PictureCodec
{
    public const int Wide = 192, High = 128, Bytes = Wide / 4 * (High / 4) * 8;
    public const int CutWide = 96, CutHigh = 64, CutBytes = CutWide * CutHigh / 8;

    private static int To565(int r, int g, int b) => (r * 31 + 127) / 255 << 11 | (g * 63 + 127) / 255 << 5 | (b * 31 + 127) / 255;

    private static (int R, int G, int B) From565(int c) => ((c >> 11) * 255 / 31, (c >> 5 & 63) * 255 / 63, (c & 31) * 255 / 31);

    /// <summary>Aus 192 × 128 Punkten mit je drei Bytes (RGB).</summary>
    public static byte[] Encode(ReadOnlySpan<byte> rgb)
    {
        if (rgb.Length != Wide * High * 3) throw new ArgumentException("falsche Maße", nameof(rgb));
        var data = new byte[Bytes];
        Span<int> px = stackalloc int[48];
        int at = 0;
        for (int by = 0; by < High; by += 4)
            for (int bx = 0; bx < Wide; bx += 4, at += 8)
            {
                // Mittel und die Richtung, in der sich die Farben der Kachel am meisten unterscheiden
                float mr = 0, mg = 0, mb = 0;
                for (int i = 0; i < 16; i++)
                {
                    int s = ((by + i / 4) * Wide + bx + i % 4) * 3;
                    (px[i * 3], px[i * 3 + 1], px[i * 3 + 2]) = (rgb[s], rgb[s + 1], rgb[s + 2]);
                    mr += rgb[s];
                    mg += rgb[s + 1];
                    mb += rgb[s + 2];
                }
                (mr, mg, mb) = (mr / 16, mg / 16, mb / 16);
                float rr = 0, rg = 0, rb = 0, gg = 0, gb = 0, bb = 0;
                for (int i = 0; i < 16; i++)
                {
                    float r = px[i * 3] - mr, g = px[i * 3 + 1] - mg, b = px[i * 3 + 2] - mb;
                    rr += r * r;
                    rg += r * g;
                    rb += r * b;
                    gg += g * g;
                    gb += g * b;
                    bb += b * b;
                }
                float vx = 1, vy = 1, vz = 1;
                for (int k = 0; k < 6; k++)
                {
                    float x = rr * vx + rg * vy + rb * vz, y = rg * vx + gg * vy + gb * vz, z = rb * vx + gb * vy + bb * vz;
                    float most = MathF.Max(MathF.Abs(x), MathF.Max(MathF.Abs(y), MathF.Abs(z)));
                    if (most < 1e-3f) break;
                    (vx, vy, vz) = (x / most, y / most, z / most);
                }
                float len = MathF.Sqrt(vx * vx + vy * vy + vz * vz);
                (vx, vy, vz) = (vx / len, vy / len, vz / len);
                float low = float.MaxValue, high = float.MinValue;
                for (int i = 0; i < 16; i++)
                {
                    float t = (px[i * 3] - mr) * vx + (px[i * 3 + 1] - mg) * vy + (px[i * 3 + 2] - mb) * vz;
                    low = MathF.Min(low, t);
                    high = MathF.Max(high, t);
                }
                float inset = (high - low) / 32; // die Enden etwas nach innen: Der Fehler wird im Ganzen kleiner
                static int Fit(float v) => System.Math.Clamp((int)MathF.Round(v), 0, 255);
                int c0 = To565(Fit(mr + vx * (high - inset)), Fit(mg + vy * (high - inset)), Fit(mb + vz * (high - inset)));
                int c1 = To565(Fit(mr + vx * (low + inset)), Fit(mg + vy * (low + inset)), Fit(mb + vz * (low + inset)));
                var (a, d) = (From565(c0), From565(c1));
                float ax = d.R - a.R, ay = d.G - a.G, az = d.B - a.B, span = ax * ax + ay * ay + az * az;
                uint bits = 0;
                if (span > 0)
                    for (int i = 0; i < 16; i++)
                    {
                        float t = ((px[i * 3] - a.R) * ax + (px[i * 3 + 1] - a.G) * ay + (px[i * 3 + 2] - a.B) * az) / span;
                        bits |= (uint)System.Math.Clamp((int)MathF.Round(t * 3), 0, 3) << i * 2;
                    }
                (data[at], data[at + 1], data[at + 2], data[at + 3]) = ((byte)c0, (byte)(c0 >> 8), (byte)c1, (byte)(c1 >> 8));
                for (int k = 0; k < 4; k++) data[at + 4 + k] = (byte)(bits >> k * 8);
            }
        return data;
    }

    /// <summary>192 × 128 Punkte mit je drei Bytes (RGB).</summary>
    public static byte[] Decode(ReadOnlySpan<byte> data)
    {
        if (data.Length != Bytes) throw new ArgumentException("falsche Länge", nameof(data));
        var rgb = new byte[Wide * High * 3];
        int at = 0;
        for (int by = 0; by < High; by += 4)
            for (int bx = 0; bx < Wide; bx += 4, at += 8)
            {
                var (a, d) = (From565(data[at] | data[at + 1] << 8), From565(data[at + 2] | data[at + 3] << 8));
                for (int i = 0; i < 16; i++)
                {
                    int t = data[at + 4 + i / 4] >> i % 4 * 2 & 3, s = ((by + i / 4) * Wide + bx + i % 4) * 3;
                    rgb[s] = (byte)((a.R * (3 - t) + d.R * t) / 3);
                    rgb[s + 1] = (byte)((a.G * (3 - t) + d.G * t) / 3);
                    rgb[s + 2] = (byte)((a.B * (3 - t) + d.B * t) / 3);
                }
            }
        return rgb;
    }

    /// <summary>Helligkeit eines Punkts, 0 bis 1.</summary>
    public static float Bright(int r, int g, int b) => (r * 0.3f + g * 0.59f + b * 0.11f) / 255;

    /// <summary>Der Ton einer alten Platte: von Braunschwarz zu warmem Papierweiß.</summary>
    public static (byte R, byte G, byte B) Sepia(float bright)
    {
        bright = System.Math.Clamp(bright, 0, 1);
        static byte Mix(float t, int low, int high) => (byte)(low + (high - low) * t);
        return (Mix(bright, 34, 244), Mix(bright, 24, 228), Mix(bright, 18, 196));
    }

    /// <summary>Eine Platte kennt keine Farben: Der Server zieht sie selbst heraus, ganz gleich, was ein Spiel schickt. Die Maße und die Länge bleiben.</summary>
    public static byte[] Toned(ReadOnlySpan<byte> data)
    {
        var copy = data.ToArray();
        for (int at = 0; at < copy.Length; at += 8)
            for (int k = 0; k < 4; k += 2)
            {
                var c = From565(copy[at + k] | copy[at + k + 1] << 8);
                var (r, g, b) = Sepia(Bright(c.R, c.G, c.B));
                int tone = To565(r, g, b);
                (copy[at + k], copy[at + k + 1]) = ((byte)tone, (byte)(tone >> 8));
            }
        return copy;
    }

    // ---------------- Holzschnitt ----------------

    /// <summary>Steht das Holz an dieser Stelle (oben links ist 0 | 0)?</summary>
    public static bool CutAt(ReadOnlySpan<byte> cut, int x, int y) => (cut[(y * CutWide + x) >> 3] >> (x & 7) & 1) != 0;

    public static void SetCut(Span<byte> cut, int x, int y, bool stands)
    {
        int at = y * CutWide + x;
        if (stands) cut[at >> 3] |= (byte)(1 << (at & 7));
        else cut[at >> 3] &= (byte)~(1 << (at & 7));
    }

    /// <summary>Sieht man auf dem Abdruck etwas? Ganz weggeschnitten oder unberührt ist kein Bild.</summary>
    public static bool IsCarved(ReadOnlySpan<byte> cut)
    {
        if (cut.Length != CutBytes) return false;
        bool some = false, none = false;
        foreach (byte b in cut)
        {
            some |= b != 0;
            none |= b != 255;
        }
        return some && none;
    }

    /// <summary>Ein Bild in Schwarz und Weiß aufs Holz übertragen: Dunkles bleibt stehen, Halbtöne werden zu Punkten und Strichen.</summary>
    public static byte[] Trace(ReadOnlySpan<byte> rgb)
    {
        var light = new float[CutWide * CutHigh];
        for (int y = 0; y < CutHigh; y++)
            for (int x = 0; x < CutWide; x++)
            {
                float sum = 0;
                for (int k = 0; k < 4; k++)
                {
                    int s = ((y * 2 + k / 2) * Wide + x * 2 + k % 2) * 3;
                    sum += Bright(rgb[s], rgb[s + 1], rgb[s + 2]);
                }
                light[y * CutWide + x] = sum / 4;
            }
        float low = light.Min(), high = light.Max(), span = MathF.Max(0.05f, high - low);
        var cut = new byte[CutBytes];
        for (int y = 0; y < CutHigh; y++)
            for (int x = 0; x < CutWide; x++)
            {
                float v = (light[y * CutWide + x] - low) / span;
                bool stands = v < 0.5f;
                SetCut(cut, x, y, stands);
                float off = v - (stands ? 0 : 1); // der Fehler geht an die Nachbarn rechts und darunter
                void Give(int gx, int gy, float share)
                {
                    if (gx >= 0 && gx < CutWide && gy < CutHigh) light[gy * CutWide + gx] += off * share * span * 0.85f;
                }
                Give(x + 1, y, 7 / 16f);
                Give(x - 1, y + 1, 3 / 16f);
                Give(x, y + 1, 5 / 16f);
                Give(x + 1, y + 1, 1 / 16f);
            }
        return cut;
    }

    // ---------------- Wie ein Bild aussieht ----------------

    /// <summary>Papier unter einem Druck.</summary>
    public static readonly (byte R, byte G, byte B) PaperTone = (232, 220, 188);

    /// <summary>
    /// Die Punkte eines Bilds für die Anzeige (192 × 128, RGB): wie es ist, als Negativ oder in einer Druckfarbe auf Papier. <paramref name="data"/> ist ein
    /// farbiges Bild oder ein Holzschnitt, zu erkennen an der Länge.
    /// </summary>
    public static byte[] Show(ReadOnlySpan<byte> data, PictureLook look, byte hue = 0)
    {
        bool cut = data.Length == CutBytes;
        var rgb = cut ? new byte[Wide * High * 3] : Decode(data);
        var ink = StudioIds.InkColor(hue);
        for (int y = 0; y < High; y++)
            for (int x = 0; x < Wide; x++)
            {
                int at = (y * Wide + x) * 3;
                float dark = cut ? CutAt(data, x / 2, y / 2) ? 1 : 0 : 1 - Bright(rgb[at], rgb[at + 1], rgb[at + 2]);
                switch (look)
                {
                    case PictureLook.Plain when !cut: break;
                    case PictureLook.Negative:
                        (rgb[at], rgb[at + 1], rgb[at + 2]) = ((byte)(20 + dark * 190), (byte)(22 + dark * 186), (byte)(26 + dark * 190));
                        break;
                    case PictureLook.Block: // der Druckstock selbst: seitenverkehrt, stehendes Holz dunkel von Farbe, Geschnittenes hell
                    {
                        bool stands = cut && CutAt(data, CutWide - 1 - x / 2, y / 2);
                        int grain = (x * 7 + y * 31 + y / 5 * 13) % 17 - 8;
                        (rgb[at], rgb[at + 1], rgb[at + 2]) = stands ? ((byte)(92 + grain), (byte)(62 + grain), (byte)(40 + grain / 2)) : ((byte)(206 + grain), (byte)(168 + grain), (byte)(112 + grain));
                        break;
                    }
                    default: // gedruckt: Halbtöne als Raster aus kleinen Punkten, die Fläche mit feinen Lücken wie echte Farbe
                    {
                        if (!cut)
                        {
                            float cell = ((x + y) % 4 - 1.5f) * 0.07f + ((x - y + 256) % 4 - 1.5f) * 0.07f;
                            dark = System.Math.Clamp((dark - 0.5f) * 1.25f + 0.5f + cell, 0, 1);
                            dark = MathF.Round(dark * 5) / 5;
                        }
                        float gap = dark > 0.5f && (x * 73 ^ y * 151) % 11 == 0 ? 0.82f : 1;
                        float t = dark * 0.94f * gap;
                        rgb[at] = (byte)(PaperTone.R + (ink.R - PaperTone.R) * t);
                        rgb[at + 1] = (byte)(PaperTone.G + (ink.G - PaperTone.G) * t);
                        rgb[at + 2] = (byte)(PaperTone.B + (ink.B - PaperTone.B) * t);
                        break;
                    }
                }
            }
        return rgb;
    }

    public static PictureLook LookOf(ushort item) => item switch
    {
        StudioIds.Negative => PictureLook.Negative,
        StudioIds.Woodcut => PictureLook.Block,
        StudioIds.Print or StudioIds.Poster => PictureLook.Printed,
        _ => PictureLook.Plain,
    };
}

/// <summary>Wie ein Bild gezeigt wird.</summary>
public enum PictureLook : byte { Plain, Negative, Printed, Block }
