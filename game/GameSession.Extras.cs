using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Language;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;
using Selfcraft.Game.Player;
using Selfcraft.Game.Ui;

namespace Selfcraft.Game;

/// <summary>
/// Die Tasten aus Vintage Story: eigene Befehle mit Punkt, Makros, Oberfläche und Anzeigen aus- und einblenden, Koordinaten, Bedienhinweise, der freie
/// Mauszeiger über der Leiste und die eigene Figur in der Außenansicht.
/// </summary>
public partial class GameSession
{
    private RemotePlayers _mirror = null!; // der eigene Körper von außen
    private MacroScreen _macros = null!;
    private bool _bare, _wasBare, _runsMacro;
    private (SlotArea Area, int Slot)? _takenFrom;

    public RemotePlayers Mirror => _mirror;
    public MacroScreen MacroScreen => _macros;

    /// <summary>Braucht gerade ein Fenster die Maus?</summary>
    private bool WindowOpen => _pause.Visible || _hud.DeathVisible || _inventory.IsOpen || _work.IsOpen || _smith.IsOpen || _workModes.IsOpen || _lexicon.IsOpen
        || _map.IsOpen || _core.IsOpen || _signWindow.IsOpen || TradeOpen || WritingOpen || GunWindowsOpen || _macros.IsOpen || _photo.IsOpen || _finder.IsOpen || _gestures.IsOpen || _padActions.IsOpen || SkyWindowOpen;

    private void ConnectExtras()
    {
        _macros = new MacroScreen();
        AddChild(_macros);
        _macros.Closed += RecaptureAfterWindows;
        _macros.Run += RunMacro;
        _player.PointerOnUi = at => _hud.OnUi(at) || _mini.Covers(at);
        _player.WorldClick = ThrowTaken;
        _player.MayCapture = () => !WindowOpen;
        _player.PointerGone += PutBackTaken;
        _hud.SlotClicked += SlotClicked;
        _hud.SlotWheeled += steps => _client.SelectSlot((_client.Inventory.Selected % Inventory.HotbarSize + steps + Inventory.HotbarSize) % Inventory.HotbarSize);
        _mini.Clicked += () => SetMapOpen(true);
    }

    // ---------------- Freier Mauszeiger ----------------

    /// <summary>Links auf einen anderen Platz wählt ihn; auf den gewählten, die Nebenhand oder mit einem Stapel am Zeiger geht es wie im Inventar.</summary>
    private void SlotClicked(int slot, int button)
    {
        bool off = slot == Inventory.HotbarSize, empty = _client.Cursor.IsEmpty;
        if (button == 0 && empty && !off && slot != _client.Inventory.Selected)
        {
            _client.SelectSlot(slot);
            return;
        }
        var (area, at) = off ? (SlotArea.OffHand, 0) : (SlotArea.Inventory, slot);
        if (empty) _takenFrom = (area, at);
        _client.ClickSlot(area, at, button == 0 ? SlotButton.Take : SlotButton.Half);
    }

    /// <summary>Ein Klick in die Welt mit einem Stapel am Zeiger wirft ihn hinaus, wie neben dem Inventar.</summary>
    private bool ThrowTaken(InputEventMouseButton mouse)
    {
        int button = KeyMap.LeftRight(mouse);
        if (_client.Cursor.IsEmpty || button < 0) return false;
        _client.ClickSlot(SlotArea.Outside, 0, button == 1 ? SlotButton.Half : SlotButton.Take);
        return true;
    }

    /// <summary>Alt ist los: Was noch am Zeiger hängt, geht zurück auf seinen Platz oder sonst ins Inventar.</summary>
    private void PutBackTaken()
    {
        if (_takenFrom is not { } from && _client.Cursor.IsEmpty) return;
        if (_takenFrom is { } back && !_client.Cursor.IsEmpty
            && (back.Area == SlotArea.OffHand ? _client.OffHand : _client.Inventory[back.Slot]).IsEmpty)
            _client.ClickSlot(back.Area, back.Slot, SlotButton.Take);
        _takenFrom = null;
        if (!_inventory.IsOpen) _client.CloseInventory();
    }

    // ---------------- Eigene Befehle und Makros ----------------

    /// <summary>Abschicken: Befehle mit Punkt bleiben auf diesem Rechner, alles andere geht an den Server.</summary>
    private void SubmitChat(string text)
    {
        if (ClientCommands.Parse(text) is { } command) RunClientCommand(command.Name, command.Argument);
        else _client.SendChat(text);
    }

    private void Reply(string text) => _hud.AddChat(ChatKind.Reply, text);

    private void RunClientCommand(string name, string rest)
    {
        switch (name)
        {
            case "hilfe" or "help":
                Reply("Eigene Befehle beginnen mit einem Punkt und bleiben auf deinem Rechner:");
                Reply(".hilfe zeigt diese Liste.");
                Reply(".leeren leert den Chatverlauf.");
                Reply(".makro zeigt deine Makros, .makro mit einem Namen führt eines aus.");
                break;
            case "leeren" or "clear":
                _hud.ClearChat();
                break;
            case "makro" or "macro":
                if (rest.Length == 0)
                {
                    var names = GameSettings.Macros.Where(m => m.Name.Trim().Length > 0).Select(m => m.Name).ToList();
                    Reply(names.Count == 0 ? "Noch kein Makro." : $"Makros: {string.Join(", ", names)}");
                }
                else if (Macros.Find(GameSettings.Macros, rest) is { } macro) RunMacro(macro);
                else Reply($"Kein Makro „{rest}“.");
                break;
            default:
                Reply($"Den eigenen Befehl .{name} gibt es nicht. .hilfe zeigt alle.");
                break;
        }
    }

    private void RunMacro(Macro macro)
    {
        if (_runsMacro)
        {
            Reply("Ein Makro kann kein anderes starten.");
            return;
        }
        _runsMacro = true;
        try
        {
            foreach (var line in macro.Lines) SubmitChat(line);
        }
        finally { _runsMacro = false; }
    }

    /// <summary>Liegt ein Makro auf diesem Druck? Dann läuft es, und die Taste tut sonst nichts.</summary>
    private bool MacroKey(InputEvent e)
    {
        if (!_loaded || !_player.ControlsActive || _macros.IsOpen || KeyMap.MacroOn(e, GameSettings.Macros) is not { } macro) return false;
        RunMacro(macro);
        return true;
    }

    private void OpenMacros()
    {
        _macros.Open();
        MouseCapture.Release();
    }

    // ---------------- Chat ----------------

    /// <summary>Öffnet dieser Druck den Chat? Zurück kommt, was schon in der Zeile steht.</summary>
    private static string? ChatStart(InputEvent e)
    {
        if (KeyMap.Pressed(GameAction.Command, e)) return "/";
        if (KeyMap.Pressed(GameAction.ClientCommand, e)) return ".";
        if (KeyMap.Pressed(GameAction.Chat, e) || KeyMap.Pressed(GameAction.ChatAlt, e)) return "";
        // bei gehaltenem Alt wechselt Tab am Rechner das Fenster
        return KeyMap.Pressed(GameAction.ChatWindow, e) && !KeyMap.AltDown ? "" : null;
    }

    // ---------------- Anzeigen ----------------

    /// <summary>Oberfläche, Koordinaten, Blockinfo, Bedienhinweise und das Fenster der Makros; wahr, wenn die Taste eine davon war.</summary>
    private bool ViewKey(InputEvent e)
    {
        if (KeyMap.Pressed(GameAction.HideUi, e)) _bare = !_bare;
        else if (KeyMap.Pressed(GameAction.Coordinates, e))
        {
            GameSettings.CoordinatesShown = !GameSettings.CoordinatesShown;
            if (GameSettings.CoordinatesShown && !_client.Rules.AllowCoordinateHud) Reply("Diese Welt zeigt keine Koordinaten.");
        }
        else if (KeyMap.Pressed(GameAction.BlockInfo, e)) GameSettings.LookInfoShown = !GameSettings.LookInfoShown;
        else if (KeyMap.Pressed(GameAction.Hints, e)) GameSettings.HintsShown = !GameSettings.HintsShown;
        else if (KeyMap.Pressed(GameAction.Macros, e)) OpenMacros();
        else if (KeyMap.Pressed(GameAction.PhotoMode, e)) StartPhoto(); // GameSession.Photo.cs
        else if (KeyMap.Pressed(GameAction.Gestures, e) && !_client.Spectator && _client.Sleeping is null) OpenGestures(); // GameSession.Together.cs
        else return false;
        return true;
    }

    private void StepExtras()
    {
        bool pointing = _player.Pointing;
        _hud.PointerMode = _mini.PointerMode = pointing;
        _hud.CrossAway = pointing;
        _hud.ShowTaken(pointing ? _client.Cursor : ItemStack.Empty, _player.Pointer);
        _hud.PlaceCross(_player.CrossAt);
        StepMusicPack(); // content/Music.cs

        bool bare = (_bare || _photo.IsOpen || _finder.IsOpen || _telescope.IsOpen) && _loaded && !_hud.ChatOpen && !_hud.DeathVisible; // Chat und Tod sieht man auch dann
        if (bare != _wasBare) _hud.Visible = !bare; // nur beim Wechsel: Der Probelauf blendet die Anzeige auch selbst aus
        _wasBare = bare;
        _mini.Away = _player.Bare = bare;
        _others.ShowLabels = !bare;
        _mirror.Daylight = _sky.Daylight;
        _hud.SetPlaceText(PlaceText());
        _hud.SetHint(GameSettings.HintsShown ? HintText() : "");
    }

    private static readonly string[] Headings = ["Norden", "Nordwesten", "Westen", "Südwesten", "Süden", "Südosten", "Osten", "Nordosten"];

    /// <summary>Wohin man schaut: Norden liegt auf der Karte oben (−Z), der Drehwinkel wächst nach Westen.</summary>
    private static string Heading(double yaw) => Headings[((int)Math.Round(yaw / (Math.PI / 4)) % 8 + 8) % 8];

    private string PlaceText()
    {
        if (!_loaded || !GameSettings.CoordinatesShown || !_client.Rules.AllowCoordinateHud || _hud.DeathVisible) return "";
        var at = _player.WorldPosition.ToBlockPos();
        return $"X {at.X}  Y {at.Y}  Z {at.Z}\n{Lang.Say(Heading(_player.Body.Yaw))}";
    }

    /// <summary>Was die Tasten an dieser Stelle tun, eine Zeile je Taste; nur, was dort sicher geschieht.</summary>
    private string HintText()
    {
        if (!_loaded || !_player.ControlsActive || _client.Sleeping is not null) return "";
        var lines = new List<string>(3);
        void Say(GameAction action, string what) => lines.Add($"{KeyTexts.Of(action)}: {KeyTexts.OnPad(Lang.Say(what))}");
        if (_player.PoleHints(Say)) return string.Join('\n', lines); // content/Modes.BuildTool.cs
        if (BalloonKeys(Say)) return string.Join('\n', lines); // content/Travel.cs
        ushort held = _client.Inventory.SelectedStack.Id;
        if (_player.TargetCreature is { } id && _client.Entities.TryGetValue(id, out var creature))
        {
            if (creature.Kind == EntityKind.Carcass && Remains.CanButcher(held) && !Remains.UnpackButchered(creature.Count)) Say(GameAction.Use, "ausnehmen (halten)");
            else if (Selfcraft.Core.Content.Wool.Fleece.Grows(creature.Kind, (byte)creature.ItemId) && Selfcraft.Core.Content.ToolItems.IsShears(held)) Say(GameAction.Use, "scheren (halten)");
            else if (creature.Kind == EntityKind.Cart) Say(GameAction.Use, "öffnen");
            else if (Pets.Is(creature.Kind)) Say(GameAction.Use, _player.PetHint(creature, held)); // Content/Animals/Pets
            else if (Creatures.TryGet(creature.Kind) is not null) Say(GameAction.Attack, "angreifen");
        }
        else if (Selfcraft.Core.Content.Wool.WoolWorks.IsHandTool(held) && (_player.Target is not { } near || !BlockRegistry.Get(_client.World.GetBlock(near.Block)).Interactable))
            Say(GameAction.Use, held == Selfcraft.Core.Content.Wool.WoolIds.Cards ? "kardieren (halten)" : "spinnen (halten)"); // Paket Wool
        else if (KilnHint() is { } kiln) // Paket Kiln
        {
            if (kiln.Length > 0) Say(GameAction.Use, kiln);
            if (held == Selfcraft.Core.Content.KilnIds.Pipe) Say(GameAction.ToolMode, "Stück wählen");
        }
        else if (BottleHint() is { } bottle) Say(GameAction.Use, bottle); // Paket Pipeline
        else if (MusicHint() is { } music) Say(GameAction.Use, music); // Paket Music
        else if (GamesHint() is { } game) // Paket Games
        {
            if (game.Length > 0) Say(GameAction.Use, game);
            if (_player.Target is { } stand && BlockRegistry.Get(_client.World.GetBlock(stand.Block)).Breakable) Say(GameAction.Attack, "abbauen (halten)");
        }
        else if (_player.AimedRope(_client.Inventory.SelectedStack) is not null) Say(GameAction.Use, "Seil abschneiden"); // Paket Homeware
        else if (Crowbars.Is(held) && _player.AimedBeam() is not null) Say(GameAction.Use, "Balken abnehmen"); // Paket Handcraft
        else if (SpanHint(_client.Inventory.SelectedStack) is { } span) Say(GameAction.Use, span); // Paket Spans
        else if (BalloonHint(_client.Inventory.SelectedStack) is { } balloon) // Paket Travel
        {
            Say(GameAction.Use, balloon);
            if (_player.AimedBalloon is { Cloth: not 0 } && (held == 0 || Selfcraft.Core.Items.DyeItems.IsPaint(held))) Say(GameAction.ToolMode, "Muster wählen");
        }
        else if (_player.Target is { } hit)
        {
            ushort block = _client.World.GetBlock(hit.Block);
            var def = BlockRegistry.Get(block);
            if (block == BlockIds.WorkSpot && _client.Workpieces.TryGetValue(hit.Block, out var work))
            {
                if (work.Recipe < 0) Say(GameAction.Use, "Vorlage wählen");
                else if (Core.Items.Workpieces.IsClay(work.Kind))
                {
                    Say(GameAction.Use, "Ton setzen");
                    Say(GameAction.Attack, "Ton wegnehmen");
                }
                else Say(GameAction.Attack, "abschlagen");
            }
            else if (Anvils.Is(block) && ToolForms.CanForge(ItemRegistry.Tool(held)))
            {
                Say(GameAction.Attack, "schmieden");
                Say(GameAction.ToolMode, "Art des Schlags wählen");
            }
            else if (_player.AimingAtFossil(out _)) Say(GameAction.Attack, "freilegen"); // Paket Relics
            else if (_player.AimingAtChisel(out _))
            {
                Say(GameAction.Attack, "meißeln");
                Say(GameAction.ToolMode, "Breite wählen");
            }
            else
            {
                if (_player.AimingAtIgnitable(out _)) Say(GameAction.Use, "anzünden (halten)"); // mit Fackel oder Feuerbohrer: nicht „setzen“
                else if (held == ItemIds.Pitch && Clutter.IsBrittle(block)) Say(GameAction.Use, "wiederherstellen");
                else if (Lanterns.Lined(block, Lanterns.LiningOf(_client.Inventory.SelectedStack)) is not null) Say(GameAction.Use, "auslegen");
                else if (HouseHint(block, held) is { } house) Say(GameAction.Use, house); // Paket House
                else if (WoolHint(hit.Block, block, held) is { } wool) Say(GameAction.Use, wool); // Paket Wool
                else if (StudioHint(hit.Block, block, _client.Inventory.SelectedStack) is { } studio) { if (studio.Length > 0) Say(GameAction.Use, studio); } // Kamera und Druck
                else if (!def.Interactable && StudioHeldHint(_client.Inventory.SelectedStack, hit.NormalY == 0) is { } sheet) Say(GameAction.Use, sheet);
                else if (HearthHint(hit.Block, block, _client.Inventory.SelectedStack) is { } hearth) Say(GameAction.Use, hearth); // Paket Hearth
                else if (Furniture.SeatOf(block) is not null) Say(GameAction.Use, "hinsetzen");
                else if (Core.Content.Animals.PastureRules.Job(block, held, KeyMap.Held(GameAction.Sneak)) is { } pasture) Say(GameAction.Use, pasture); // Weidezaun
                else if (Doors.IsDoor(block) || Gates.Is(block) || BigGates.Is(block)) Say(GameAction.Use, "auf und zu");
                else if (Core.Content.HomeIds.IsCurtain(block) || Core.Content.HomeIds.IsShutter(block) || Core.Content.EpochWindows.Opens(block)) Say(GameAction.Use, "auf und zu"); // Paket Homeware, Fenster
                else if (Core.Content.HomeIds.IsFlowerBox(block)) Say(GameAction.Use, held == 0 ? "Pflanze herausnehmen" : "einpflanzen");
                else if ((Core.Content.GardenRules.Job(block, held, KeyMap.Held(GameAction.Sneak)) ?? Core.Content.GardenRules.Hint(block, held)) is { } garden) Say(GameAction.Use, garden); // Paket Garden
                else if (Core.Content.LeisureRules.Job(block, held, KeyMap.Held(GameAction.Sneak)) is { } fun) Say(GameAction.Use, fun); // Paket Leisure
                else if ((Core.Content.PantryRules.Job(block, held, KeyMap.Held(GameAction.Sneak)) ?? (Core.Content.PantryIds.IsGear(block) && !KeyMap.Held(GameAction.Sneak) ? "ansehen" : null)) is { } kitchen) Say(GameAction.Use, kitchen); // Paket Pantry
                else if (Core.Content.DyeWorks.Job(block, _client.Inventory.SelectedStack, KeyMap.Held(GameAction.Sneak), _client.Displays.GetValueOrDefault(hit.Block)) is { } dye) Say(GameAction.Use, dye); // Paket Dyeing
                else if (_player.CanWash(_client.Inventory.SelectedStack)) Say(GameAction.Use, "waschen");
                else if (PreservesHint(hit.Block, block, _client.Inventory.SelectedStack) is { } canned) Say(GameAction.Use, canned); // Paket Preserves
                else if (Core.Content.HomeIds.IsRope(held)) Say(GameAction.Use, _client.RopeStart is null ? "Seil festmachen" : "Seil spannen");
                else if (Core.Content.HandIds.IsBeamItem(held)) Say(GameAction.Use, _client.BeamStart is null ? "Balken ansetzen" : "Balken setzen"); // Paket Handcraft
                else if (ShelfHints(Say, block)) { } // GameSession.ShelfSpace.cs
                else if (Core.Content.Cabinets.Is(block)) Say(GameAction.Use, CabinetHint(block, held));
                else if (Signs.IsWritable(block) && Core.Content.WritingIds.IsPigment(held)) Say(GameAction.Use, "in dieser Farbe beschriften");
                else if (Core.Content.FurnishIds.IsPlaque(block)) Say(GameAction.Use, "gravieren");
                else if (Core.Content.FurnishIds.IsDummy(block)) Say(GameAction.Use, held == 0 ? "ausziehen" : "anziehen");
                else if (Core.Content.FurnishIds.IsGomoku(block)) Say(GameAction.Use, held == 0 ? "Stein nehmen, mit Umschalt alle" : "Stein setzen");
                else if (Core.Content.FurnishIds.IsLabelChest(block)) Say(GameAction.Use, held == 0 ? "öffnen, mit Umschalt beschriften" : "öffnen");
                else if (def.Interactable && ContainerRules.KindOf(block) != ContainerKind.None) Say(GameAction.Use, "öffnen");
                else if (def.Interactable) Say(GameAction.Use, "benutzen");
                else if (held != 0 && BlockRegistry.Exists(held)) Say(GameAction.Use, "setzen");
                if (def.Breakable && !_player.ScrapesHere) Say(GameAction.Attack, "abbauen (halten)");
            }
            WallHints(Say); // content/Walls.cs
        }
        return string.Join('\n', lines);
    }
}
