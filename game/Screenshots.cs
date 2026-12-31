using System;
using System.Globalization;
using System.IO;
using Godot;

namespace Selfcraft.Game;

/// <summary>
/// Bildschirmfoto (F12) nach „Bilder\Selfcraft“: das Bild, wie es zu sehen ist. Das große (Strg+F12) zeichnet die Welt noch einmal in doppelter Auflösung;
/// die Oberfläche fehlt darin, sie ist nur so groß wie das Fenster.
/// </summary>
public static class Screenshots
{
    /// <summary>Im Probelauf: hierher statt in die Bilder des Nutzers.</summary>
    public static string? FolderOverride { get; set; }

    public static string Folder => FolderOverride ?? Path.Combine(OS.GetSystemDir(OS.SystemDir.Pictures), "Selfcraft");

    /// <summary>Für den Probelauf: das zuletzt geschriebene Foto.</summary>
    public static string Last { get; private set; } = "";

    private static bool _busy;

    /// <summary>Wird gerade ein Bild gemacht?</summary>
    public static bool Busy => _busy;

    public static async void Take(Node from, bool doubled)
    {
        if (_busy) return;
        _busy = true;
        SubViewport? big = null;
        try
        {
            var view = from.GetViewport();
            var camera = view.GetCamera3D();
            if (doubled && camera is not null) big = Twice(from, view, camera);
            await from.ToSignal(RenderingServer.Singleton, RenderingServerInstance.SignalName.FramePostDraw);
            if (big is not null) await from.ToSignal(RenderingServer.Singleton, RenderingServerInstance.SignalName.FramePostDraw);
            var image = (big ?? (Viewport)view).GetTexture().GetImage();
            Directory.CreateDirectory(Folder);
            string stamp = "Selfcraft_" + DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss", CultureInfo.InvariantCulture) + (big is null ? "" : "_gross");
            string path = Path.Combine(Folder, stamp + ".png");
            for (int i = 2; File.Exists(path); i++) path = Path.Combine(Folder, $"{stamp}_{i}.png");
            if (image.SavePng(path) == Error.Ok) Last = path;
            else GD.PushWarning("Bildschirmfoto nicht geschrieben: " + path);
        }
        catch (Exception e)
        {
            GD.PushWarning("Bildschirmfoto nicht geschrieben: " + e.Message);
        }
        finally
        {
            big?.QueueFree();
            _busy = false;
        }
    }

    /// <summary>Ein zweites Bild derselben Welt, doppelt so breit und hoch, mit derselben Kamera, für ein Bild lang.</summary>
    private static SubViewport Twice(Node from, Viewport view, Camera3D camera)
    {
        var size = view is Window window ? window.Size : (Vector2I)view.GetVisibleRect().Size;
        var big = new SubViewport
        {
            Size = size * 2,
            World3D = view.FindWorld3D(),
            RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
            Msaa3D = view.Msaa3D,
            ScreenSpaceAA = view.ScreenSpaceAA,
        };
        from.AddChild(big);
        var eye = new Camera3D
        {
            Fov = camera.Fov, Near = camera.Near, Far = camera.Far, KeepAspect = camera.KeepAspect,
            Environment = camera.Environment, Attributes = camera.Attributes, CullMask = camera.CullMask,
        };
        big.AddChild(eye);
        eye.GlobalTransform = camera.GlobalTransform;
        eye.Current = true;
        return big;
    }
}
