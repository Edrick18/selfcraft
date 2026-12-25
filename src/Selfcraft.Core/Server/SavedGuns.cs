using Selfcraft.Core.Items;

namespace Selfcraft.Core.Server;

/// <summary>Eine Bauart der Schusswaffen im Spielstand (guns.json): ihre Nummer und was an ihr sitzt (<see cref="GunBook"/>).</summary>
public sealed class SavedGunBuild
{
    public ushort Number { get; set; }
    public ushort Gun { get; set; }
    public List<SavedPart> Parts { get; set; } = [];

    public sealed class SavedPart
    {
        public ushort Id { get; set; }
        public int Extra { get; set; }
    }

    public static SavedGunBuild Of(int number, GunBuild build) => new()
    {
        Number = (ushort)number, Gun = build.Gun, Parts = [.. build.Parts.Select(p => new SavedPart { Id = p.Item, Extra = p.Extra })],
    };

    public GunBuild ToBuild() => GunBuild.Of(Gun, Parts.Select(p => new FittedPart(p.Id, p.Extra)));
}
