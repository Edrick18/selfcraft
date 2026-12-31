using Selfcraft.Core.Items;

namespace Selfcraft.Core.Content.Wool;

/// <summary>Sätze zu den Geräten, für Hinweise und Lexikon.</summary>
public static class WoolText
{
    /// <summary>„das Spinnrad“, „die Walkmühle“: hinter „auf“.</summary>
    public static string With(WoolPart part) => part switch
    {
        WoolPart.Wheel => "das Spinnrad",
        WoolPart.WeightLoom => "den Gewichtswebstuhl",
        WoolPart.TreadleLoom => "den Trittwebstuhl",
        WoolPart.Carder => "die Kardiermaschine",
        WoolPart.SpinFrame => "die Spinnmaschine",
        WoolPart.PowerLoom => "den Maschinenwebstuhl",
        _ => "die Walkmühle",
    };

    public static string Inputs(WoolPart part) => string.Join(", ", WoolWorks.Steps.Where(s => s.Part == part).Select(s => ItemRegistry.Get(s.In).Name));

    public static string Deed(WoolPart part) => part switch
    {
        WoolPart.Wheel or WoolPart.SpinFrame => "spinnen",
        WoolPart.Carder => "kardieren",
        WoolPart.FullingMill => "walken",
        _ => "weben",
    };
}
