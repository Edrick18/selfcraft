using System.Collections.Generic;
using Godot;
using Selfcraft.Core.Items;
using Selfcraft.Core.Meshing;

namespace Selfcraft.Game.World;

/// <summary>
/// Alles bewegt sich, Teil 7: Netze der Gegenstände in 3D (<see cref="Models.Item"/>), einmal je Gegenstand gebaut und geteilt.
/// Gezeichnet mit dem Block-Material; das Licht an der Stelle kommt je Stück über <c>item_light</c> (Himmel, Fackel 0..1).
/// </summary>
public static class ItemMeshes
{
    private static readonly Dictionary<ushort, ArrayMesh> Cache = new();

    public static ArrayMesh Get(ushort itemId)
    {
        if (Cache.TryGetValue(itemId, out var mesh)) return mesh;
        mesh = new ArrayMesh();
        var data = Models.Item(itemId);
        if (!data.IsEmpty)
        {
            BlockMaterials.AddSurfaces(mesh, data);
        }
        Cache[itemId] = mesh;
        return mesh;
    }

    /// <summary>
    /// Was dieses Stück anders aussehen lässt als sein Gegenstand sonst: die Bauart einer Schusswaffe, die Holzart, Glut und Härte. Null: Es sieht aus wie immer.
    /// Nummern taugen dafür nicht, in der nächsten Welt bedeuten sie etwas anderes.
    /// </summary>
    public static object? LookKey(ItemStack s, GunBook? guns) =>
        GunBook.BuildOf(s, guns) is { } build ? build.IsStandard ? null : GunStats.LampLevel(s, guns) > 0 ? (build, true) : build : HeldLook.Extra(s) is not 0 and var look ? (s.Id, look) : null;

    private static readonly Dictionary<object, ArrayMesh> Looks = new();

    /// <summary>Netz genau dieses Stücks: eine Schusswaffe mit ihren Teilen, ein Schaft in seinem Holz.</summary>
    public static ArrayMesh Get(ItemStack s, GunBook? guns)
    {
        if (LookKey(s, guns) is not { } key) return Get(s.Id);
        if (!Looks.TryGetValue(key, out var mesh)) Looks[key] = mesh = Build(Models.Item(HeldLook.Of(s), guns));
        return mesh;
    }

    /// <summary>Glühend, abgeschreckt oder gehärtet (<see cref="Hardening.Look"/>); 0 = wie sonst.</summary>
    public static ArrayMesh Get(ushort itemId, byte look) => look == 0 ? Get(itemId) : Get(HeldLook.Stack(itemId, look), null);

    private static readonly Dictionary<GunLook, ArrayMesh> Guns = new();

    /// <summary>Eine Schusswaffe aufrecht (Lauf nach +Y, Visier nach +Z), für das Bild mit beiden Händen.</summary>
    public static ArrayMesh Gun(GunLook look)
    {
        if (!Guns.TryGetValue(look, out var mesh)) Guns[look] = mesh = Build(Models.GunMesh(look, inHand: false));
        return mesh;
    }

    private static readonly Dictionary<object, ArrayMesh> LoadParts = new();

    /// <summary>Was die Hand beim Laden hält.</summary>
    public static ArrayMesh LoadProp(LoadProp prop, bool small)
    {
        if (!LoadParts.TryGetValue((prop, small), out var mesh)) LoadParts[(prop, small)] = mesh = Build(Models.LoadPropMesh(prop, small));
        return mesh;
    }

    /// <summary>Eine Patrone oder leere Hülse, aufrecht um ihre Mitte (<see cref="Models.RoundMesh"/>).</summary>
    public static ArrayMesh Round(ushort item)
    {
        if (!LoadParts.TryGetValue(item, out var mesh)) LoadParts[item] = mesh = Build(Models.RoundMesh(item));
        return mesh;
    }

    /// <summary>Ein Magazin, so wie es in dieser Waffe steckt (<see cref="Models.MagazineMesh"/>).</summary>
    public static ArrayMesh Magazine(ushort gun, ushort magazine)
    {
        object key = (gun, magazine);
        if (!LoadParts.TryGetValue(key, out var mesh)) LoadParts[key] = mesh = Build(Models.MagazineMesh(gun, magazine));
        return mesh;
    }

    /// <summary>Der Ladestock dieser Waffe, sein dickes Ende im Ursprung.</summary>
    public static ArrayMesh Rod(GunBuild build)
    {
        object key = (build.Gun, build[PartSlot.Barrel].Item);
        if (!LoadParts.TryGetValue(key, out var mesh)) LoadParts[key] = mesh = Build(Models.RodMesh(build));
        return mesh;
    }

    private static ArrayMesh Build(MeshData data)
    {
        var mesh = new ArrayMesh();
        if (!data.IsEmpty) BlockMaterials.AddSurfaces(mesh, data);
        return mesh;
    }

    private static readonly Dictionary<int, ArrayMesh> Pans = new();

    /// <summary>Die leere Waschpfanne mit den schweren Körnern an ihrem Boden (<see cref="Models.PanMesh"/>); 0 = blank.</summary>
    public static ArrayMesh Pan(int grains)
    {
        if (grains == 0) return Get(ItemIds.WashPan);
        if (Pans.TryGetValue(grains, out var mesh)) return mesh;
        mesh = new ArrayMesh();
        BlockMaterials.AddSurfaces(mesh, Models.PanMesh(grains));
        return Pans[grains] = mesh;
    }

    private static readonly Dictionary<(ushort, byte), ArrayMesh> Shots = new();

    /// <summary>Pfeil oder Speer im Flug: aufrecht, die Spitze im Ursprung (<see cref="Models.Projectile"/>).</summary>
    public static ArrayMesh Projectile(ushort itemId, byte look = 0)
    {
        if (Shots.TryGetValue((itemId, look), out var mesh)) return mesh;
        mesh = new ArrayMesh();
        var data = Models.Projectile(itemId, look);
        if (!data.IsEmpty)
        {
            BlockMaterials.AddSurfaces(mesh, data);
        }
        Shots[(itemId, look)] = mesh;
        return mesh;
    }

    private static readonly Dictionary<(ushort, int, bool, bool, int), ArrayMesh> Launchers = new();

    /// <summary>Bogen oder Armbrust aufrecht in einer Stufe des Spannens (<see cref="Models.LauncherMesh"/>).</summary>
    public static ArrayMesh Launcher(ushort itemId, float draw, bool loaded, bool withString, int wood = 0)
    {
        var key = (itemId, Mathf.RoundToInt(draw * Models.DrawSteps), loaded, withString, wood);
        if (Launchers.TryGetValue(key, out var mesh)) return mesh;
        mesh = new ArrayMesh();
        var data = Models.LauncherMesh(itemId, draw, loaded, withString, wood);
        if (!data.IsEmpty)
        {
            BlockMaterials.AddSurfaces(mesh, data);
        }
        Launchers[key] = mesh;
        return mesh;
    }

    /// <summary>Größe am Boden in Blöcken: Blöcke kleiner als flache Dinge, wie in Vintage Story.</summary>
    public static float DroppedScale(ushort itemId) => Models.LookOf(itemId) == ItemLook.Flat ? 0.4f : 0.28f;

    public static MeshInstance3D Create(ushort itemId, float scale) => Create(new ItemStack(itemId, 1), null, scale);

    public static MeshInstance3D Create(ItemStack s, GunBook? guns, float scale) => new()
    {
        Mesh = Get(s, guns),
        Scale = new Vector3(scale, scale, scale),
        CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
    };

    /// <summary>Ein Stück in einer Hand: so hell wie der Arm oder die Figur, die es hält (0..1).</summary>
    public static void SetHeldLight(GeometryInstance3D node, float brightness) => node.Put("item_full", brightness);

    /// <summary>Licht an der Stelle (0..15) für ein Stück setzen.</summary>
    public static void SetLight(GeometryInstance3D node, int sky, int block) =>
        node.Put("item_light", new Vector2(sky / 15f, block / 15f));
}
