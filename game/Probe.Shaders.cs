using Godot;

namespace Selfcraft.Game;

/// <summary>Lässt sich ein Shader nicht übersetzen, ist die Welt weiß oder schwarz und jedes weitere Bild wertlos: Der Probelauf endet dann sofort mit FEHLER.</summary>
public partial class Probe
{
    private readonly ShaderWatch _shaderWatch = new();

    /// <summary>In jedem Bild geprüft; bricht den Lauf einmal ab, danach darf er noch aufräumen.</summary>
    private void StopOnShaderError()
    {
        if (_shaderWatch.Error is not { } error || _shaderWatch.Told) return;
        _shaderWatch.Told = true;
        throw new System.Exception("Shader lässt sich nicht übersetzen: " + error);
    }

    /// <summary>Hört Godots Fehlermeldungen mit; sie können aus jedem Faden kommen, darum merkt es sich nur die erste.</summary>
    private sealed partial class ShaderWatch : Logger
    {
        public volatile string? Error;
        public bool Told;

        public override void _LogError(string function, string file, int line, string code, string rationale, bool editorNotify, int errorType,
            Godot.Collections.Array<ScriptBacktrace> scriptBacktraces)
        {
            if (errorType == (int)ErrorType.Shader) Error ??= rationale.Length > 0 ? rationale : code;
        }
    }
}
