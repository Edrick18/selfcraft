using System;
using System.Collections.Concurrent;
using Godot;
namespace Selfcraft.Game;

/// <summary>
/// Setzt Shaderwerte, ohne den Namen jedes Mal neu anzulegen. Schreibt man ihn als gewöhnlichen Text hin, macht Godot daraus bei jedem Aufruf ein
/// neues Objekt, das hinterher aufgeräumt werden muss. Bei Hunderten Werten je Bild waren das die Ruckler im Stand.
/// </summary>
internal static class ShaderValues
{
    private static readonly ConcurrentDictionary<string, StringName> Names = new();

    public static StringName Name(string name) => Names.GetOrAdd(name, static n => new StringName(n));

    /// <summary>Wert eines Stoffs, in jedem Bild.</summary>
    public static void Put(this ShaderMaterial material, string name, Variant value) => material.SetShaderParameter(Name(name), value);

    /// <summary>Wert eines einzelnen Stücks, in jedem Bild.</summary>
    public static void Put(this GeometryInstance3D node, string name, Variant value) => node.SetInstanceShaderParameter(Name(name), value);
}
