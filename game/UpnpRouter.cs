using Godot;
using Selfcraft.Core.Net;

namespace Selfcraft.Game;

/// <summary>
/// Die Portfreigabe über UPnP, mit dem, was Godot mitbringt. Alle Aufrufe blockieren; sie laufen im Faden von <see cref="InternetShare"/>. Der Probelauf
/// nimmt statt dessen eine Attrappe (<see cref="Main.Router"/>).
/// </summary>
public sealed class UpnpRouter : IRouter
{
    private readonly Upnp _upnp = new();
    private UpnpDevice? _gateway;

    public bool Find()
    {
        if (_upnp.Discover(2000, 2, "InternetGatewayDevice") != (int)Upnp.UpnpResult.Success || _upnp.GetDeviceCount() == 0) return false;
        _gateway = _upnp.GetGateway();
        return _gateway is not null && _gateway.IsValidGateway();
    }

    // Ohne Ablaufzeit: Viele Router können nichts anderes. Weg ist sie, wenn Remove sie nimmt (oder der Router neu startet)
    public string? Add(int port) => Said(_gateway!.AddPortMapping(port, port, "Selfcraft", "TCP", 0));

    public string ExternalAddress() => _gateway!.QueryExternalAddress();

    public string? Remove(int port) => Said(_gateway!.DeletePortMapping(port, "TCP"));

    private static string? Said(int result) => result == (int)Upnp.UpnpResult.Success ? null : ((Upnp.UpnpResult)result).ToString();
}
