using System.Diagnostics;
using System.Reflection;
using Selfcraft.Core.Items;

namespace Selfcraft.Tests;

/// <summary>Kleiner eigener Testlauf ohne fremde Pakete: jede öffentliche statische Methode mit [Test] wird ausgeführt.</summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class TestAttribute : Attribute;

public static class Assert
{
    public static void True(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }

    public static void Equal<T>(T expected, T actual, string what)
    {
        if (!EqualityComparer<T>.Default.Equals(expected, actual))
            throw new Exception($"{what}: erwartet {expected}, erhalten {actual}");
    }

    /// <summary>Wartet, bis die Bedingung erfüllt ist; ruft dabei <paramref name="pump"/> auf.</summary>
    public static void Eventually(Func<bool> condition, Action pump, string message, int timeoutMs = 15000)
    {
        var sw = Stopwatch.StartNew();
        while (sw.ElapsedMilliseconds < timeoutMs)
        {
            pump();
            if (condition()) return;
            Thread.Sleep(10);
        }
        throw new Exception($"{message} (nach {timeoutMs} ms nicht erfüllt)");
    }

    /// <summary>
    /// Liegt der Stapel <paramref name="want"/>, den ein Test eben gesetzt hat, im Feld? Frisches Essen, auch Talg, stempelt der Server alle 40 Takte mit seiner
    /// Frist (GameServer.TickSpoilage). Fällt das zwischen Setzen und Abholen, sieht der Spieler nur noch den gestempelten Stapel; der zählt hier genauso.
    /// Alles andere muss gleich sein, auch Portionen und Liter.
    /// </summary>
    public static bool Placed(ItemStack have, ItemStack want) => have == want
        || Farming.IsPerishable(want.Id) && !Farming.IsStamped(want) && (have.Id, have.Count, have.Extra, have.Data & Farming.CountBits(have.Id)) == (want.Id, want.Count, want.Extra, want.Data);
}

public static class Program
{
    public static int Main(string[] args)
    {
        string? filter = args.Length > 0 ? args[0] : null;
        // Windräder drehen in den Tests immer gleich: Der Wetterwind hat Flauten, und kaum ein Test will auf Wind warten
        Selfcraft.Core.World.Rotors.HeldWind = 0.7;
        var tests = typeof(Program).Assembly.GetTypes()
            .SelectMany(t => t.GetMethods(BindingFlags.Public | BindingFlags.Static))
            .Where(m => m.GetCustomAttribute<TestAttribute>() is not null)
            // „LightTests.“ mit Punkt am Ende meint genau diese Klasse, sonst liefe MonsterLightTests mit
            .Where(m => filter is null || $"{m.DeclaringType!.Name}.{m.Name}" is var full
                && (filter.EndsWith('.') ? full.StartsWith(filter, StringComparison.OrdinalIgnoreCase) : full.Contains(filter, StringComparison.OrdinalIgnoreCase)))
            .OrderBy(m => m.DeclaringType!.Name).ThenBy(m => m.Name)
            .ToList();

        int failed = 0;
        foreach (var t in tests)
        {
            string name = $"{t.DeclaringType!.Name}.{t.Name}";
            var sw = Stopwatch.StartNew();
            try
            {
                t.Invoke(null, null);
                Console.WriteLine($"  ok    {name} ({sw.ElapsedMilliseconds} ms)");
            }
            catch (TargetInvocationException e)
            {
                failed++;
                Console.WriteLine($"  FEHLER {name}: {e.InnerException?.Message}");
                Console.WriteLine(e.InnerException?.StackTrace);
                for (var inner = e.InnerException?.InnerException; inner is not null; inner = inner.InnerException)
                    Console.WriteLine($"    Ursache: {inner.GetType().Name}: {inner.Message}{Environment.NewLine}{inner.StackTrace}");
            }
        }
        Console.WriteLine(failed == 0 ? $"Alle {tests.Count} Tests bestanden." : $"{failed} von {tests.Count} Tests fehlgeschlagen.");
        return failed == 0 ? 0 : 1;
    }
}
