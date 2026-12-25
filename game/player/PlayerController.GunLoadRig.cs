using System;
using System.Linq;
using Godot;
using Selfcraft.Core.Items;
using Selfcraft.Core.Meshing;
using Selfcraft.Game.World;

namespace Selfcraft.Game.Player;

/// <summary>
/// Das Bild beim Laden einer Waffe mit Patronen: Sie dreht sich so, dass Trommel, Läufe, Ladeklappe oder Schacht zu sehen sind, und eine Hand bringt Patrone
/// um Patrone oder wechselt das Magazin. Die andere bleibt an der Waffe.
/// </summary>
public partial class PlayerController
{
    /// <summary>Ab hier (Anteil des Schritts) hat die Hand das alte Magazin gelöst, und bis hier hat sie das neue eingeschoben.</summary>
    private const float MagazineLoose = 0.28f, MagazineHome = 0.86f;

    /// <summary>Lage der Waffe beim Laden: wohin der Lauf zeigt, wo oben ist, und welcher Punkt der Waffe wo im Bild liegt.</summary>
    private (Basis Turn, Vector3 At) LoadPose(Gun gun, ItemStack stack)
    {
        var (feed, _, _) = Models.FeedOf(gun.Item);
        var anchor = new Vector3(feed.X, feed.Y, feed.Z);
        Vector3 barrel, up, want;
        if (gun.Load == LoadKind.Magazine && _gunStep != LoadStep.Round)
        {
            var (m, _) = Models.MagazineOf(gun.Item);
            anchor = new Vector3(m.X, m.Y, m.Z);
            (barrel, up, want) = (new Vector3(-0.42f, 0.3f, -0.86f), new Vector3(0.42f, 0.9f, 0), new Vector3(gun.Pistol ? 0.06f : 0.05f, -0.1f, -0.52f));
        }
        else
            (barrel, up, want) = gun.Action switch
            {
                GunAction.Cylinder => (new Vector3(-0.3f, -0.3f, -0.9f), new Vector3(0.5f, 0.85f, 0), new Vector3(0, -0.1f, -0.5f)),
                GunAction.Break => (new Vector3(-0.3f, 0.16f, -0.94f), new Vector3(-0.12f, 1, 0), new Vector3(0.03f, -0.15f, -0.46f)),
                GunAction.Lever => (new Vector3(-0.42f, 0.2f, -0.88f), new Vector3(-0.7f, 0.7f, 0), new Vector3(0.03f, -0.12f, -0.46f)),
                GunAction.Pump => (new Vector3(-0.1f, 0.34f, -0.92f), new Vector3(0.86f, 0.4f, 0.1f), new Vector3(0.05f, -0.12f, -0.5f)),
                _ => (new Vector3(-0.36f, 0.12f, -0.92f), new Vector3(-0.25f, 0.95f, 0.15f), new Vector3(0.04f, -0.15f, -0.46f)),
            };
        var turn = GunTurn(barrel, up);
        // beim Öffnen fallen die leeren Hülsen heraus: Die Mündung geht hoch
        if (_gunLoading && _gunStep == LoadStep.Open && GunState.Spent(stack) > 0)
        {
            float t = GunShare(), shake = Smooth((t - 0.3f) / 0.3f);
            var out_ = gun.Action == GunAction.Cylinder ? GunTurn(new Vector3(-0.3f, 0.86f, -0.4f), new Vector3(0.6f, 0.4f, 0.7f)) : GunTurn(barrel + new Vector3(0, 0.5f, 0), up);
            turn = new Basis(new Quaternion(turn).Slerp(new Quaternion(out_), shake));
        }
        return (turn, want - turn.Scaled(Vector3.One * GunScale) * (anchor / 16));
    }

    /// <summary>Beim Magazinwechsel hält das Magazin die Hand, nicht die Waffe; das neue sitzt erst, wenn es eingerastet ist.</summary>
    private GunBuild ShownWhileLoading(GunBuild build, Gun gun)
    {
        if (!_gunLoading) return build;
        if (_gunStep == LoadStep.MagazineOut && GunShare() > MagazineLoose) return build.With(PartSlot.Magazine, default) ?? build;
        if (_gunStep == LoadStep.MagazineIn && GunShare() >= MagazineHome && NewMagazine(gun) is { IsEmpty: false } next) return build.With(PartSlot.Magazine, FittedPart.Of(next.WithCount(1))) ?? build;
        return build;
    }

    private ItemStack NewMagazine(Gun gun) => GunLoading.FullestMagazine(_client.Inventory, gun) is >= 0 and var at ? _client.Inventory[at] : ItemStack.Empty;

    private void LoadHands(Gun gun, ItemStack stack, Basis turn, float load, ref Vector3 left, ref Vector3 right)
    {
        _rigArrow.Visible = _rigRod.Visible = false;
        bool withLeft = gun.Load is LoadKind.Magazine or LoadKind.Cylinder || gun.Action == GunAction.Pump;
        ref var hand = ref withLeft ? ref left : ref right;
        if (!_gunLoading) return;
        var works = _gunStep switch
        {
            LoadStep.Round => FeedRound(gun, stack, turn, withLeft),
            LoadStep.MagazineOut or LoadStep.MagazineIn => SwapMagazine(gun, turn),
            _ => withLeft ? AtFeed(gun) : hand, // die Trommel schwenkt die Hand heraus, die Läufe kippen von selbst
        };
        hand = hand.Lerp(works, load);
    }

    private Vector3 AtFeed(Gun gun)
    {
        var (at, _, _) = Models.FeedOf(gun.Item);
        return Pixel(_gunModel, at.X, at.Y, at.Z) + new Vector3(-0.03f, 0.01f, 0.03f);
    }

    /// <summary>Eine Patrone: von unten heran, an die Öffnung, hinein, zurück zur Tasche. Gibt den Ort der Faust zurück.</summary>
    private Vector3 FeedRound(Gun gun, ItemStack stack, Basis turn, bool withLeft)
    {
        float t = GunShare();
        var (at, from, tip) = Models.FeedOf(gun.Item);
        var mouth = Pixel(_gunModel, at.X, at.Y, at.Z);
        var back = (turn * new Vector3(from.X, from.Y, from.Z)).Normalized();
        var pocket = mouth + new Vector3(withLeft ? -0.2f : 0.2f, -0.2f, 0.06f);
        float come = Smooth(t / 0.4f), push = Smooth((t - 0.42f) / 0.25f), go = Smooth((t - 0.7f) / 0.3f);
        var spot = pocket.Lerp(mouth + back * 0.1f, come).Lerp(mouth - back * 0.02f, push);
        var (loaded, count) = GunState.Loaded(stack);
        int slot = GunLoading.Find(_client.Inventory, gun, a => count == 0 || a.Loaded == loaded);
        if (slot >= 0 && t < 0.72f)
        {
            _rigArrow.Mesh = ItemMeshes.Round(_client.Inventory[slot].Id);
            _rigArrow.Transform = new Transform3D((turn * new Basis(Vector3.Right, Mathf.DegToRad(tip))).Scaled(Vector3.One * GunScale), spot);
            _rigArrow.Visible = true;
        }
        return spot.Lerp(pocket, go) + back * 0.035f + new Vector3(withLeft ? -0.02f : 0.02f, -0.012f, 0.01f);
    }

    /// <summary>Ein Magazin in der Hand füllen: Die Linke hält es aufrecht, die Rechte drückt Patrone um Patrone von oben hinein.</summary>
    private void ShowFilling(ItemStack magazine)
    {
        _zoom = 0;
        _rig.Visible = true;
        _shoulder.Visible = _offShoulder.Visible = false;
        foreach (var part in _rigString) part.Visible = false;
        if (GunItems.All.FirstOrDefault(g => GunParts.Fits(g.Item, PartSlot.Magazine, magazine.Id)) is not { } gun) return;
        float t = GunShare(), come = Smooth(t / 0.4f), push = Smooth((t - 0.42f) / 0.25f), go = Smooth((t - 0.7f) / 0.3f);
        var turn = GunTurn(new Vector3(-0.8f, 0.12f, -0.6f), new Vector3(0.12f, 1, 0.42f)).Scaled(Vector3.One * GunScale * 1.15f);
        var top = new Vector3(-0.03f, -0.14f - 0.008f * push * (1 - go), -0.5f); // unter dem Daumen gibt es ein wenig nach
        _rigBow.Mesh = ItemMeshes.Magazine(gun.Item, magazine.Id);
        _rigBow.Transform = new Transform3D(turn, top);
        var above = turn.Z.Normalized();
        var pocket = top + new Vector3(0.24f, -0.2f, 0.06f);
        var spot = pocket.Lerp(top + above * 0.075f, come).Lerp(top + above * 0.012f, push);
        int slot = GunLoading.FindRound(_client.Inventory, magazine, Magazines.Loaded(magazine).Item);
        _rigArrow.Visible = slot >= 0 && t < 0.72f;
        if (_rigArrow.Visible)
        {
            _rigArrow.Mesh = ItemMeshes.Round(_client.Inventory[slot].Id);
            _rigArrow.Transform = new Transform3D(turn, spot);
        }
        PlaceArm(_rigLeft, top - above * 0.085f + new Vector3(-0.015f, 0, 0.012f), new Vector3(-0.5f, -0.75f, -0.1f));
        PlaceArm(_rigRight, spot.Lerp(pocket, go) + above * 0.03f + new Vector3(0.03f, 0.004f, 0.02f), new Vector3(0.6f, -0.6f, -0.05f));
        ItemMeshes.SetHeldLight(_rigBow, _heldBright);
        ItemMeshes.SetHeldLight(_rigArrow, _heldBright);
    }

    /// <summary>Das alte Magazin nach unten heraus oder das neue von unten hinein. Gibt den Ort der Faust zurück, die es hält.</summary>
    private Vector3 SwapMagazine(Gun gun, Basis turn)
    {
        float t = GunShare();
        var (at, way) = Models.MagazineOf(gun.Item);
        var home = Pixel(_gunModel, at.X, at.Y, at.Z);
        var slide = turn * new Vector3(way.X, way.Y, way.Z) / 16 * GunScale; // so weit, bis es frei ist
        var pocket = new Vector3(-0.2f, -0.32f, 0.08f);
        bool taking = _gunStep == LoadStep.MagazineOut;
        float free = taking ? Smooth((t - MagazineLoose) / 0.3f) : 1 - Smooth((t - 0.55f) / (MagazineHome - 0.55f));
        float away = taking ? Smooth((t - 0.55f) / 0.45f) : 1 - Smooth(t / 0.55f);
        var top = home + slide * free + pocket * away;
        var item = taking ? GunBook.BuildOf(_client.Inventory.SelectedStack, _client.Guns)?[PartSlot.Magazine].Item ?? 0 : NewMagazine(gun).Id;
        if (item != 0 && (taking ? t > MagazineLoose : t < MagazineHome))
        {
            _rigArrow.Mesh = ItemMeshes.Magazine(gun.Item, item);
            _rigArrow.Transform = new Transform3D(turn.Scaled(Vector3.One * GunScale), top);
            _rigArrow.Visible = true;
        }
        // die Faust umfasst es unten, zum Schluss stößt sie es hinein
        var grip = top + slide * 0.62f + new Vector3(-0.012f, 0, 0.012f);
        if (taking) return left0(grip, t / MagazineLoose);
        return grip + slide * (0.35f * Smooth((t - MagazineHome) / 0.06f) * (1 - Smooth((t - 0.95f) / 0.05f)));

        // erst greift die Hand vom Vorderschaft hinüber
        Vector3 left0(Vector3 to, float reach)
        {
            var (l, _) = Models.GunHands(GunBook.BuildOf(_client.Inventory.SelectedStack, _client.Guns)!);
            return gun.Pistol ? to : Pixel(_gunModel, l.X, l.Y, l.Z).Lerp(to, Smooth(reach));
        }
    }
}
