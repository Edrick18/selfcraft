namespace Selfcraft.Core.Audio;

/// <summary>Brenner und Ventil des Ballons, Ski im Schnee, Kufen auf Eis (Paket Travel).</summary>
public static partial class Synth
{
    internal static SoundInfo TravelInfo(Sound sound) => sound switch
    {
        Sound.LoopBurner => new(1, 46, true),
        Sound.LoopVent => new(1, 22, true),
        Sound.LoopSkis => new(1, 20, true),
        _ => new(1, 24, true),
    };

    private static float[]? OfTravel(Sound sound, Random rng)
    {
        switch (sound)
        {
            case Sound.LoopBurner:
            {
                // der Blasebalg faucht im Takt in die Glut, darunter grollt die Flamme
                const double long1 = 3.2;
                var x = Low(Noise(long1, rng), 340);
                Beat(x, 9, 0.25);
                var roar = Band(Noise(long1, rng), 720, 0.7);
                Beat(roar, 1.25, 0.55);
                Mix(x, roar, 0, 0.6);
                var air = Band(Noise(long1, rng), 2100, 0.8);
                Beat(air, 1.25, 0.9);
                Mix(x, air, 0, 0.16);
                return Looped(x, 0.3);
            }
            case Sound.LoopVent:
            {
                // warme Luft zieht durch den Schlitz am Scheitel, das Tuch flattert
                var x = Band(Noise(2.4, rng), 1150, 0.7);
                Beat(x, 7.5, 0.35);
                var low = Low(Noise(2.4, rng), 260);
                Beat(low, 15, 0.5);
                Mix(x, low, 0, 0.5);
                return Looped(x, 0.3);
            }
            case Sound.LoopSkis:
            {
                // Holz zischt durch Schnee, Körner spritzen
                var x = Band(Noise(2.6, rng), 2900, 0.6);
                Beat(x, 5.5, 0.2);
                var body = Band(Noise(2.6, rng), 620, 0.8);
                Beat(body, 11, 0.25);
                Mix(x, body, 0, 0.55);
                return Looped(x, 0.3);
            }
            case Sound.LoopSkates:
            {
                // die Kante schneidet: ein heller, singender Zug über hartes Eis
                var x = Band(Noise(2.4, rng), 4300, 1.6);
                Beat(x, 3.3, 0.3);
                var ring = Band(Noise(2.4, rng), 1480, 6);
                Mix(x, ring, 0, 0.7);
                var deep = Low(Noise(2.4, rng), 240);
                Mix(x, deep, 0, 0.35);
                return Looped(x, 0.3);
            }
        }
        return null;
    }
}
