using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Handbohrer und mitgenommene Bohrkerne in einer Datei: Wandert ein Kern aus der Kiste in die Tasche, steht er so nie in beiden und nie in
/// keinem. Der Gegenstand trägt nur seine Nummer (<see cref="Items.ItemStack.Extra"/>).
/// </summary>
public sealed class SavedDrills
{
    public List<SavedDrill> Drills { get; set; } = [];
    public List<SavedCore> Cores { get; set; } = [];

    public sealed class SavedDrill
    {
        public int X { get; set; }
        public int Y { get; set; }
        public int Z { get; set; }
        public ushort Bit { get; set; }
        public int Wear { get; set; }
        public int Rods { get; set; }
        public int Hole { get; set; }
        public double Progress { get; set; }
        public bool Stuck { get; set; }
        public int Reported { get; set; }
        public ushort[] Layers { get; set; } = [];
    }

    public sealed class SavedCore
    {
        public int Key { get; set; }
        public int X { get; set; }
        public int Top { get; set; }
        public int Z { get; set; }
        public ushort[] Layers { get; set; } = [];

        public DrillCore ToCore() => new(X, Top, Z, Layers);
    }
}
