using System;
using Godot;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;
using OutfitRules = Selfcraft.Core.World.Outfit;

namespace Selfcraft.Game.Player;

/// <summary>
/// Moderne, Gruppe „Ausrüstung“: der Erzscanner in der Hand mit seinem Schirm und die Stirnlampe des Spielers. Was der Ping gefunden hat, sagt
/// der Server (<see cref="Selfcraft.Core.Client.GameClient.OreDots"/>); der Schirm zeigt nur diese Punkte.
/// </summary>
public partial class PlayerController
{
    // ---------------- Erzscanner ----------------

    /// <summary>Bildpunkte des Schirms je Seite, Mitte und Halbmesser des Kreises (Reichweite des Scanners).</summary>
    private const int ScreenSize = 64, ScreenMiddle = 32;
    private const float ScreenRadius = 28;

    /// <summary>Der Ring läuft in dieser Zeit nach außen; die Punkte leuchten auf, wo er vorbeikommt, bleiben stehen und verblassen dann (Sekunden).</summary>
    private const double SweepSeconds = 0.9, DotsStay = 10, DotsGone = 28, ScreenEvery = 0.05;

    private MeshInstance3D? _scanScreen;
    private ImageTexture _scanTexture = null!;
    private readonly byte[] _scanPixels = new byte[ScreenSize * ScreenSize * 4];
    private double _scanAge = double.PositiveInfinity, _scanDraw, _scanWait;

    /// <summary>Für den Probelauf: das Bild auf dem Schirm (RGBA, 64 × 64), und seit wie vielen Sekunden die Punkte stehen.</summary>
    public (byte[] Pixels, double Age) ScannerForTest => (_scanPixels, _scanAge);

    /// <summary>Die Antwort des Servers ist da: Der Ring läuft los.</summary>
    public void ShowScan() => _scanAge = 0;

    /// <summary>Rechtsklick mit dem Scanner: ein Ping in Blickrichtung. Die Pause dazwischen und den Akku prüft auch der Server.</summary>
    private void Ping()
    {
        if (_scanWait > 0 || !ElectricItems.IsPowered(_client.Inventory.SelectedStack.Id) || ElectricItems.IsEmpty(_client.Inventory.SelectedStack)) return;
        _scanWait = OutfitRules.ScanPause;
        _client.Scan(_body.Yaw, _body.Pitch);
    }

    /// <summary>
    /// Lage des Scanners: aufrecht in der Faust, unten am Gummi gefasst, der Schirm zum Auge gedreht und nahe genug, dass man die Punkte
    /// erkennt. Größer als andere Dinge in der Hand, das Fadenkreuz bleibt frei.
    /// </summary>
    private static Transform3D ScannerHold(Transform3D wristRest, float side)
    {
        const float size = 0.44f;
        var facing = new Basis(Vector3.Up, Mathf.DegToRad(-17 * side)) * new Basis(Vector3.Right, Mathf.DegToRad(-14)) * new Basis(Vector3.Back, Mathf.DegToRad(-3 * side));
        var fist = wristRest * new Vector3(0, -0.005f, -0.04f);
        var grip = new Vector3(0, (3.4f - 8) / 16, 0); // die Faust liegt um das untere Ende
        var at = new Vector3(0.315f * side, fist.Y + 0.01f, -0.58f) - facing * grip * size;
        return wristRest.AffineInverse() * new Transform3D(facing.Scaled(new Vector3(size, size, size)), at);
    }

    /// <summary>Wo die Leine der Harpune oder das Seil am schlafenden Tier beim eigenen Spieler beginnt: an der Mündung der Waffe, sonst in der Hand.</summary>
    public Vec3d LineHand
    {
        get
        {
            var (x, y, z) = Models.HarpoonEye;
            var eye = new Vector3(x, y, z) / 16;
            Vector3 at;
            if (_client.Inventory.SelectedStack.Id != ItemIds.AirHarpoon) return WireHand;
            if (_rig.Visible) at = _rigBow.GlobalTransform * eye;
            else if (_held.Visible && _heldId == ItemIds.AirHarpoon) at = _held.GlobalTransform * eye.Rotated(Vector3.Back, Mathf.DegToRad(Models.ToolTurn)); // das Netz in der Hand liegt schräg
            else return WireHand;
            return new Vec3d(at.X + _renderer.Origin.X, at.Y + _renderer.Origin.Y, at.Z + _renderer.Origin.Z);
        }
    }

    /// <summary>Der Schirm liegt als Bild auf dem Glas des Geräts in der Haupthand.</summary>
    private void UpdateScanner(double delta)
    {
        _scanWait = Math.Max(0, _scanWait - delta);
        _scanAge += delta;
        bool shown = _heldId == ItemIds.OreScanner && _held.Visible;
        if (!shown)
        {
            if (_scanScreen is not null) _scanScreen.Visible = false;
            return;
        }
        if (_scanScreen is null)
        {
            _scanTexture = ImageTexture.CreateFromImage(Image.CreateFromData(ScreenSize, ScreenSize, false, Image.Format.Rgba8, _scanPixels));
            var (x0, y0, x1, y1, z) = Models.ScannerScreen;
            _held.AddChild(_scanScreen = new MeshInstance3D
            {
                Mesh = new QuadMesh
                {
                    Size = new Vector2(x1 - x0, y1 - y0) / 16,
                    Material = new StandardMaterial3D
                    {
                        ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
                        AlbedoTexture = _scanTexture, DisableFog = true,
                    },
                },
                Position = new Vector3((x0 + x1) / 2 - 8, (y0 + y1) / 2 - 8, z - 8 + 0.04f) / 16,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            });
        }
        _scanScreen.Visible = true;
        _scanDraw -= delta;
        if (_scanDraw > 0) return;
        _scanDraw = ScreenEvery;
        DrawScreen(_client.Inventory.SelectedStack);
        _scanTexture.Update(Image.CreateFromData(ScreenSize, ScreenSize, false, Image.Format.Rgba8, _scanPixels));
    }

    /// <summary>
    /// Das Bild auf dem Schirm: oben ist, wohin man schaut. Kreise alle vier Blöcke, der offene Kegel des Scanners etwas heller, am Rand Norden,
    /// unten rechts der Akku. Ein Punkt ist ein Fleck in der Farbe des Erzes, größer und heller, je deutlicher der Server ihn gemeldet hat.
    /// </summary>
    private void DrawScreen(ItemStack scanner)
    {
        bool dead = ElectricItems.IsEmpty(scanner);
        double sweep = _scanAge / SweepSeconds * ScreenRadius;
        float cone = Mathf.Cos(Mathf.DegToRad((float)OreScan.ConeDegrees));
        for (int y = 0; y < ScreenSize; y++)
        for (int x = 0; x < ScreenSize; x++)
        {
            float dx = x + 0.5f - ScreenMiddle, dy = y + 0.5f - ScreenMiddle, r = MathF.Sqrt(dx * dx + dy * dy);
            var c = new Vector3(7, 16, 15);
            if (!dead && r <= ScreenRadius + 0.7f)
            {
                bool inCone = r < 1.5f || -dy / r >= cone;
                c = inCone ? new Vector3(15, 52, 44) : new Vector3(9, 30, 27);
                for (int ring = 1; ring <= 4; ring++)
                    if (MathF.Abs(r - ring * ScreenRadius / 4) < 0.55f) c = inCone || ring == 4 ? new Vector3(38, 118, 96) : new Vector3(22, 70, 58);
                if (_scanAge < SweepSeconds)
                {
                    double behind = sweep - r;
                    if (behind is >= 0 and < 8) c = c.Lerp(new Vector3(150, 255, 214), (float)(1 - behind / 8) * (inCone ? 0.85f : 0.35f));
                }
            }
            Put(x, y, c);
        }
        if (dead)
        {
            if (Time.GetTicksMsec() / 600 % 2 == 0) DrawBattery(25, 28, 0, new Vector3(226, 62, 44));
            return;
        }

        float yaw = (float)_body.Yaw;
        foreach (var d in _client.OreDots)
        {
            if (d.Kind >= OreScan.Kinds.Length) continue;
            float far = (d.Ring * 2 + 1) * ScreenRadius / (2 * OreScan.Rings);
            double seen = _scanAge - far / ScreenRadius * SweepSeconds;
            float glow = (float)Math.Clamp(1 - (seen - DotsStay) / (DotsGone - DotsStay), 0, 1);
            if (seen < 0 || glow <= 0) continue;
            // Der Server meldet Himmelsrichtungen; auf dem Schirm dreht sich alles mit dem Blick
            float turn = Mathf.DegToRad((float)(d.Sector * OreScan.SectorDegrees)) + yaw;
            float px = ScreenMiddle + MathF.Sin(turn) * far, py = ScreenMiddle - MathF.Cos(turn) * far;
            glow *= 0.45f + 0.55f * d.Strength / OreScan.MaxStrength;
            glow *= 1 + 0.5f * (float)Math.Max(0, 1 - seen / 0.35); // beim Aufleuchten kurz heller
            int rgb = OreScan.Kinds[d.Kind].Rgb;
            Blot(px, py, 1.25f + 0.28f * d.Strength, new Vector3(rgb >> 16 & 255, rgb >> 8 & 255, rgb & 255), glow);
        }

        // man selbst, und wo Norden ist
        foreach (var (x, y) in ((int, int)[])[(31, 30), (32, 30), (31, 31), (32, 31), (30, 32), (31, 32), (32, 32), (33, 32), (30, 33), (33, 33)]) Put(x, y, new Vector3(236, 250, 244));
        var north = new Vector2(ScreenMiddle + MathF.Sin(yaw) * (ScreenRadius + 0.4f), ScreenMiddle - MathF.Cos(yaw) * (ScreenRadius + 0.4f));
        int nx = Mathf.Clamp(Mathf.RoundToInt(north.X) - 2, 1, ScreenSize - 6), ny = Mathf.Clamp(Mathf.RoundToInt(north.Y) - 3, 1, ScreenSize - 7);
        for (int y = -1; y <= 5; y++)
        for (int x = -1; x <= 5; x++) Put(nx + x, ny + y, new Vector3(7, 16, 15));
        foreach (int y in (int[])[0, 1, 2, 3, 4])
            foreach (int x in (int[])[0, 1, 2, 3, 4])
                if (x is 0 or 4 || x == y) Put(nx + x, ny + y, new Vector3(232, 240, 226));
        double left = ElectricItems.ChargeOf(scanner) / (double)ElectricItems.FullCharge(scanner.Id);
        DrawBattery(49, 57, left, left < 0.15 ? new Vector3(226, 62, 44) : new Vector3(92, 214, 128));
    }

    private void DrawBattery(int x0, int y0, double left, Vector3 color)
    {
        for (int y = 0; y < 6; y++)
            for (int x = 0; x < 13; x++)
            {
                bool edge = x is 0 or 11 || y is 0 or 5, cap = x == 12;
                if (cap ? y is 2 or 3 : edge) Put(x0 + x, y0 + y, color * (left > 0 ? 0.75f : 1));
                else if (!cap) Put(x0 + x, y0 + y, y is > 0 and < 5 && x > 1 && x < 10 && x - 2 < Math.Ceiling(left * 8) && y is > 1 and < 4 ? color : new Vector3(7, 16, 15));
            }
    }

    private void Blot(float cx, float cy, float size, Vector3 color, float glow)
    {
        int reach = (int)MathF.Ceiling(size * 2.4f);
        for (int y = (int)cy - reach; y <= (int)cy + reach; y++)
            for (int x = (int)cx - reach; x <= (int)cx + reach; x++)
            {
                if (x < 0 || y < 0 || x >= ScreenSize || y >= ScreenSize) continue;
                float dx = x + 0.5f - cx, dy = y + 0.5f - cy, q = (dx * dx + dy * dy) / (size * size);
                float k = Math.Min(1, (q < 0.8f ? 1 : MathF.Exp(-(q - 0.8f) * 0.9f)) * glow);
                int i = (y * ScreenSize + x) * 4;
                var under = new Vector3(_scanPixels[i], _scanPixels[i + 1], _scanPixels[i + 2]);
                Put(x, y, under.Lerp(color.Lerp(Vector3.One * 255, q < 0.3f ? 0.35f * glow : 0), k));
            }
    }

    private void Put(int x, int y, Vector3 c)
    {
        if (x < 0 || y < 0 || x >= ScreenSize || y >= ScreenSize) return;
        int i = (y * ScreenSize + x) * 4;
        _scanPixels[i] = (byte)Mathf.Clamp(c.X, 0, 255);
        _scanPixels[i + 1] = (byte)Mathf.Clamp(c.Y, 0, 255);
        _scanPixels[i + 2] = (byte)Mathf.Clamp(c.Z, 0, 255);
        _scanPixels[i + 3] = 255;
    }

    // ---------------- Stirnlampe ----------------

    /// <summary>Licht der eigenen Stirnlampe (0: keine auf, aus oder leer).</summary>
    private int HeadLevel => OutfitRules.HeadLight(_client.Armor);

    /// <summary>Taste F schaltet die Stirnlampe, wenn sie auf dem Kopf sitzt.</summary>
    private bool WearsHeadlamp => _client.Armor.Length > OutfitRules.HeadlampSlot && _client.Armor[OutfitRules.HeadlampSlot].Id == ItemIds.Headlamp;

    // ---------------- Schlafende Tiere ----------------

    /// <summary>Schaut der Spieler auf ein betäubtes Tier? Rechtsklick nimmt es ans Seil oder lässt es los.</summary>
    private bool AimingAtSleeper(out int id)
    {
        id = 0;
        if (TargetCreature is not { } cid || !_client.Entities.TryGetValue(cid, out var e) || e.Mark is not (EntityMark.Asleep or EntityMark.Rope)) return false;
        id = cid;
        return true;
    }
}
