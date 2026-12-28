using Selfcraft.Core.Figures;

namespace Selfcraft.Core.World;

/// <summary>Eigenheiten der Fischarten: wer am Grund liegt, wer nie stillsteht, wer am Riff weidet. Gelebt wird das in <c>GameServer.Fishes.Ways.cs</c>.</summary>
public static class FishWays
{
    /// <summary>Er liegt still am Grund und schwimmt nur ab und zu ein Stück: die Flunder immer, der Aal bei Tag.</summary>
    public static bool Lies(FishKind kind, bool day) => kind == FishKind.Flounder || kind == FishKind.Eel && day;

    /// <summary>Fische der offenen See: immer in Fahrt, in langen Zügen.</summary>
    public static bool Roves(FishKind kind) => kind is FishKind.Mackerel or FishKind.Tuna || Fishes.Get(kind).Traits.HasFlag(FishTrait.Roves);

    /// <summary>Sie ziehen von Koralle zu Koralle und zupfen daran.</summary>
    public static bool Grazes(FishKind kind) =>
        kind is FishKind.Butterflyfish or FishKind.Parrotfish or FishKind.Surgeonfish || Fishes.Get(kind).Traits.HasFlag(FishTrait.Grazes);

    /// <summary>Er bleibt bei seiner Seeanemone und verschwindet darin, wenn ihn etwas erschreckt.</summary>
    public static bool KeepsHome(FishKind kind) => kind == FishKind.Anemonefish || Fishes.Get(kind).Traits.HasFlag(FishTrait.KeepsHome);

    /// <summary>Plattfisch: Er liegt auf der Seite, auch als Gegenstand sieht man ihn von oben.</summary>
    public static bool IsFlat(FishKind kind) => kind == FishKind.Flounder;

    public static FishGait GaitOf(FishKind kind) => IsFlat(kind) ? FishGait.Flat : kind == FishKind.Eel ? FishGait.Eel : FishGait.Tail;

    /// <summary>So viel Platz lässt er unter dem Bauch bis zum Grund (Blöcke).</summary>
    public static double AboveGround(FishKind kind) => kind switch
        { FishKind.Flounder => 0.012, FishKind.Eel => 0.04, _ when KeepsHome(kind) => 0.1, _ => 0.2 };

    /// <summary>So tief muss das Wasser für ihn sein; Thunfische kommen nicht in flache Buchten.</summary>
    public static int MinDepth(FishDef def) => def.MinWater > 0 ? def.MinWater : def.Kind == FishKind.Tuna ? 8 : def.Length >= FishHabitat.LongFish ? 3 : 2;

    /// <summary>So weit entfernt er sich von seiner Anemone, und so weit sucht er eine (Blöcke).</summary>
    public const double HomeRange = 1.7;
    public const int HomeSearch = 6;
}
