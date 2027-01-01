using Selfcraft.Core.Content.Modes;
using Selfcraft.Core.Net;

namespace Selfcraft.Core.Client;

// Die Bauwerkzeuge und das Schadensprotokoll im Spiel: was der Server davon erzählt.
public sealed partial class GameClient
{
    private readonly BuildDataParts _clipParts = new();
    private int _clipStamp, _uploads;
    private byte[]? _clipBytes;
    private Task<Cutout?>? _clip;

    /// <summary>Auswahl, Zwischenablage und laufender Auftrag.</summary>
    public BuildStateMsg Build { get; private set; } = BuildStateMsg.None;

    /// <summary>Die Zwischenablage gepackt, null, solange sie leer oder noch unterwegs ist.</summary>
    public byte[]? ClipBytes => Build.Stamp != 0 && _clipStamp == Build.Stamp ? _clipBytes : null;

    /// <summary>Die Zwischenablage zum Ansehen; ausgepackt wird sie im Hintergrund.</summary>
    public Cutout? Clip => ClipBytes is not null && _clip is { IsCompletedSuccessfully: true } done ? done.Result : null;

    /// <summary>Was einen traf und was man traf, das Neueste zuletzt.</summary>
    public DamageLog DamageLog { get; } = new();

    private void ApplyBuild(ContentMsg msg)
    {
        switch (msg)
        {
            case BuildStateMsg state:
                Build = state;
                if (state.Stamp == 0) (_clipBytes, _clip) = (null, null);
                break;
            case BuildDataMsg part:
                if (_clipParts.Add(part) is not { } data) break;
                (_clipStamp, _clipBytes) = (part.Stamp, data);
                _clip = Task.Run(() =>
                {
                    try { return Cutout.FromBytes(data); }
                    catch (InvalidDataException) { return null; } // dann gibt es keine Vorschau
                });
                break;
            case DamageLogMsg hit:
                DamageLog.Add(hit, Environment.TickCount64 / 1000.0);
                break;
        }
    }

    public void UploadTemplate(byte[] data)
    {
        foreach (var part in BuildDataMsg.Split(++_uploads, data)) SendContent(part);
    }
}
