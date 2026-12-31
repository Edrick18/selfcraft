namespace Selfcraft.Core.Client;

/// <summary>
/// Rechnung der Farbhilfe (<see cref="ComfortOptions.ColorAid"/>). Was jemand mit einer Farbschwäche nicht sieht, ist der Unterschied zwischen einer Farbe und dem
/// Bild, das bei ihm ankommt; dieser Unterschied wird in Farbtöne gelegt, die er sieht. Alles in linearem Licht, deshalb reicht eine einzige Matrix.
/// </summary>
public static class ColorAidMath
{
    /// <summary>Wie eine Farbe bei völliger Rot-, Grün- und Blaublindheit ankommt (Zeilen für R, G, B; Machado, Oliveira und Fernandes 2009).</summary>
    private static readonly float[][] Seen =
    [
        [0.152286f, 1.052583f, -0.204868f, 0.114503f, 0.786281f, 0.099216f, -0.003882f, -0.048116f, 1.051998f],
        [0.367322f, 0.860646f, -0.227968f, 0.280085f, 0.672501f, 0.047413f, -0.011820f, 0.042940f, 0.968881f],
        [1.255528f, -0.076749f, -0.178779f, -0.078411f, 0.930809f, 0.147602f, 0.004733f, 0.691367f, 0.303900f],
    ];

    /// <summary>Wohin der verlorene Anteil geht: bei Rot- und Grünschwäche von Rot nach Grün und Blau, bei Blauschwäche von Blau nach Rot und Grün.</summary>
    private static readonly float[] RedAway = [0, 0, 0, 0.7f, 1, 0, 0.7f, 0, 1], BlueAway = [1, 0, 0.7f, 0, 1, 0.7f, 0, 0, 0];

    /// <summary>Was bei dieser Farbschwäche von der Farbe ankommt (lineares Licht).</summary>
    public static (float R, float G, float B) See(int aid, (float R, float G, float B) c) => aid == ComfortOptions.NoAid ? c : Times(Seen[aid - 1], c);

    /// <summary>Die Matrix der Hilfe, Zeile für Zeile; ohne Hilfe bleibt alles, wie es ist.</summary>
    public static float[] Matrix(int aid, float strength)
    {
        float[] m = [1, 0, 0, 0, 1, 0, 0, 0, 1];
        if (aid is <= ComfortOptions.NoAid or > ComfortOptions.BlueWeak || strength <= 0) return m;
        float[] seen = Seen[aid - 1], away = aid == ComfortOptions.BlueWeak ? BlueAway : RedAway;
        for (int row = 0; row < 3; row++)
        for (int col = 0; col < 3; col++)
        for (int k = 0; k < 3; k++)
            m[row * 3 + col] += strength * away[row * 3 + k] * ((k == col ? 1 : 0) - seen[k * 3 + col]);
        return m;
    }

    public static (float R, float G, float B) Times(float[] m, (float R, float G, float B) c) =>
        (m[0] * c.R + m[1] * c.G + m[2] * c.B, m[3] * c.R + m[4] * c.G + m[5] * c.B, m[6] * c.R + m[7] * c.G + m[8] * c.B);
}
