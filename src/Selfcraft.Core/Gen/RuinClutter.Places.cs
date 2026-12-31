using Selfcraft.Core.World;

namespace Selfcraft.Core.Gen;

/// <summary>Was zu welcher Ruine passt (<see cref="ClutterPlace"/>): kein Kessel im Steinkreis, kein Schaukelpferd im Stollen.</summary>
public static partial class RuinClutter
{
    /// <summary>Die Orte, für die eine Ruine steht; was hier fehlt, nimmt alles. Die älteren Stücke passen überall hin.</summary>
    public static ClutterPlace PlaceOf(string structure) => structure switch
    {
        "abandoned_camp" => ClutterPlace.Wild | ClutterPlace.Home,
        "stone_circle" or "stone_burial_mound" or "bronze_barrow" => ClutterPlace.Grave,
        "knapping_site" or "ore_pit" or "mine_entrance" => ClutterPlace.Works | ClutterPlace.Wild,
        "wattle_hut" or "old_well" => ClutterPlace.Home | ClutterPlace.Wild,
        "smelting_site" => ClutterPlace.Works,
        "granary" or "homestead" or "hill_fort" => ClutterPlace.Home | ClutterPlace.Market,
        "watchtower" => ClutterPlace.Learned | ClutterPlace.Wild,
        "chapel" => ClutterPlace.Learned | ClutterPlace.Grave,
        "smithy_ruin" => ClutterPlace.Works | ClutterPlace.Home,
        "castle_ruin" => ClutterPlace.Home | ClutterPlace.Learned | ClutterPlace.Grave | ClutterPlace.Market,
        "mill_ruin" or "windmill_ruin" => ClutterPlace.Works | ClutterPlace.Home | ClutterPlace.Market,
        "factory_ruin" => ClutterPlace.Works | ClutterPlace.Learned | ClutterPlace.Market,
        "water_tower" => ClutterPlace.Works | ClutterPlace.Wild,
        "village_ruin" => ClutterPlace.Home | ClutterPlace.Market | ClutterPlace.Works,
        "village_well" => ClutterPlace.Home | ClutterPlace.Wild,
        "graveyard" => ClutterPlace.Grave,
        "old_bridge" or "aqueduct" => ClutterPlace.Wild | ClutterPlace.Works,
        "bathhouse" => ClutterPlace.Home | ClutterPlace.Learned,
        "theatre" => ClutterPlace.Learned | ClutterPlace.Market,
        "cloister_garden" => ClutterPlace.Learned | ClutterPlace.Home | ClutterPlace.Grave,
        "ice_store" => ClutterPlace.Market | ClutterPlace.Wild,
        _ => ClutterPlace.Ruins,
    };
}
