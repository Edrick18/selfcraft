using System.Globalization;

namespace Selfcraft.Core.Net;

/// <summary>Adresse eines Servers, wie man sie tippt: „name“, „name:Anschluss“, „[IPv6]:Anschluss“ oder eine bloße IPv6-Adresse.</summary>
public readonly record struct ServerAddress(string Host, int Port)
{
    public const int MaxLength = 260;

    public static bool TryParse(string? text, out ServerAddress address)
    {
        address = default;
        text = text?.Trim() ?? "";
        if (text.Length is 0 or > MaxLength || text.Any(c => char.IsWhiteSpace(c) || char.IsControl(c) || c is '/' or '\\' or '@')) return false;
        string host = text, port = "";
        if (text[0] == '[')
        {
            int end = text.IndexOf(']');
            if (end < 0 || end + 1 < text.Length && text[end + 1] != ':') return false;
            (host, port) = (text[1..end], end + 1 < text.Length ? text[(end + 2)..] : "");
            if (!host.Contains(':') || end + 1 < text.Length && port.Length == 0) return false;
        }
        else if (text.IndexOf(':') is >= 0 and var colon && colon == text.LastIndexOf(':')) // mehrere Doppelpunkte: IPv6 ohne Anschluss
        {
            (host, port) = (text[..colon], text[(colon + 1)..]);
            if (port.Length == 0) return false;
        }
        if (host.Length == 0) return false;
        int number = Protocol.DefaultPort;
        if (port.Length > 0 && (!int.TryParse(port, NumberStyles.None, CultureInfo.InvariantCulture, out number) || number is < 1 or > 65535)) return false;
        if (host.Contains(':') && !(System.Net.IPAddress.TryParse(host, out var ip) && ip.AddressFamily == System.Net.Sockets.AddressFamily.InterNetworkV6)) return false;
        address = new(host, number);
        return true;
    }

    /// <summary>So wird sie gespeichert und gezeigt: der gewöhnliche Anschluss steht nicht dabei.</summary>
    public override string ToString()
    {
        string host = Host.Contains(':') ? $"[{Host}]" : Host;
        return Port == Protocol.DefaultPort ? host : string.Create(CultureInfo.InvariantCulture, $"{host}:{Port}");
    }
}
