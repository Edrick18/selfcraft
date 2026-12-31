using System.Text.Json;
using Selfcraft.Core.Content;
using Selfcraft.Core.Net;

namespace Selfcraft.Core.Client;

/// <summary>Ein gespeicherter Server: wie er in der Liste heißt und wo er steht. Ein Passwort wird nie gespeichert.</summary>
public sealed record SavedServer(string Name, string Address);

/// <summary>Die Serverliste eines Spielers: wie sie gespeichert wird und was hinein darf.</summary>
public static class SavedServers
{
    public const int Most = 100, MaxName = 40;

    public static string Write(IEnumerable<SavedServer> servers) => JsonSerializer.Serialize(servers.Take(Most));

    /// <summary>Liest <see cref="Write"/>; was nicht stimmen kann, fällt weg.</summary>
    public static List<SavedServer> Read(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return [];
        try
        {
            var read = JsonSerializer.Deserialize<List<SavedServer?>>(text) ?? [];
            return [.. read.Select(s => s is null ? null : Clean(s.Name, s.Address)).OfType<SavedServer>().Take(Most)];
        }
        catch (JsonException)
        {
            return [];
        }
    }

    /// <summary>Der Eintrag, wie er gespeichert wird; ohne Namen heißt er wie seine Adresse. Null: Das ist keine Adresse.</summary>
    public static SavedServer? Clean(string? name, string? address)
    {
        if (!ServerAddress.TryParse(address, out var at)) return null;
        string title = ChatText.Clean(name ?? "");
        if (title.Length > MaxName) title = title[..MaxName].TrimEnd();
        return new(title.Length > 0 ? title : at.ToString(), at.ToString());
    }
}
