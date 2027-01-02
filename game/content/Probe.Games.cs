using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Content;
using Selfcraft.Core.Content.Thrown;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Paket Games: <c>GamesBoards</c> die vier Bretter, Figuren aus der Nähe, Züge mit echter Maus, Fenster und ein Gegner, <c>GamesLane</c> Kegelbahn mit Maschine und Tafel,
/// <c>GamesTargets</c> Zielscheiben, <c>GamesThings</c> Symbole, Hand und Boden, <c>GamesBook</c> Lexikon in allen Fenstergrößen.
/// </summary>
public partial class Probe
{
    private static GameMove ChessStep(string move, int extra = 0) => new((byte)(move[0] - 'a' + (move[1] - '1') * 8), (byte)(move[2] - 'a' + (move[3] - '1') * 8), (byte)extra);

    private static TableMatch Played(TableKind kind, IEnumerable<GameMove> steps, string white = "", string black = "")
    {
        var match = new TableMatch(kind) { Game = TableGame.Replay(kind, steps) };
        (match.Seats[0], match.Seats[1]) = (white, black);
        return match;
    }

    /// <summary>So viele Züge, wie ein Würfel sie aussucht, damit das Brett bespielt aussieht.</summary>
    private static TableMatch Random(TableKind kind, int steps, int seed)
    {
        var rng = new Random(seed);
        var match = new TableMatch(kind);
        for (int i = 0; i < steps && !match.Game.Over; i++)
        {
            if (match.Game.NeedsRoll) { int a = rng.Next(1, 7), b = rng.Next(1, 7); match.Game.Throw(a, i == 0 && a == b ? a % 6 + 1 : b); }
            else match.Game.Play(match.Game.Legal()[rng.Next(match.Game.Legal().Count)]);
        }
        return match;
    }

    private async Task GamesBoards(GameSession s)
    {
        var server = s.Server!;
        var (cx, y, cz) = await FurnishRoom(s, 48, 11, 4);
        BlockPos At(int x, int up = 0, int z = 0) => new(cx + x, y + up, cz + z);
        Vec3d Eye(double x, double up, double z) => new(cx + x, y + up, cz + z);
        ushort table = Furniture.WoodTable;
        GameBlock[] kinds = [GameBlock.Morris, GameBlock.Draughts, GameBlock.Chess, GameBlock.Backgammon];
        await ClutterSet(s, [.. kinds.SelectMany((k, i) => new[] { (At(i * 2 - 3, 0, 1), table), (At(i * 2 - 3, 1, 1), GameIds.Make(k)) })], "Bretter");
        BlockPos BoardAt(GameBlock k) => At((int)k * 2 - 3, 1, 1);
        await HouseWaits(() => kinds.All(k => s.Games.BoardAt(BoardAt(k)) is { Shown: > 0 }), "Die Steine stehen nicht");
        await Seconds(0.5);
        await FurnishShot(s, Eye(0.5, 2.7, 5), Eye(0.5, 0.9, 1.3), "bretter_neu", 70);
        string opening = "e2e4 e7e5 g1f3 b8c6 f1b5 a7a6 b5c6 d7c6 e1g1 c8g4 h2h3 g4h5 d2d4 e5d4 d1d4 d8d4 f3d4 e8c8";
        server.SetGameForTest(BoardAt(GameBlock.Chess), Played(TableKind.Chess, opening.Split(' ').Select(m => ChessStep(m)), "Anna", "Bernd").Pack());
        server.SetGameForTest(BoardAt(GameBlock.Draughts), Random(TableKind.Draughts, 34, 5).Pack());
        server.SetGameForTest(BoardAt(GameBlock.Morris), Random(TableKind.Morris, 27, 3).Pack());
        server.SetGameForTest(BoardAt(GameBlock.Backgammon), Random(TableKind.Backgammon, 40, 8).Pack());
        await Seconds(1.6);
        await FurnishShot(s, Eye(0.5, 2.7, 5), Eye(0.5, 0.9, 1.3), "bretter_gespielt", 70);
        foreach (var k in kinds)
        {
            double x = (int)k * 2 - 2.5;
            await FurnishShot(s, Eye(x, 2.15, 2.75), Eye(x, 1.1, 1.5), $"brett_{k}_sitzend", 48);
            await FurnishShot(s, Eye(x + 0.75, 1.5, 2.2), Eye(x, 1.1, 1.5), $"brett_{k}_nah", 48);
        }
        // Figuren einzeln: neue Aufstellung, ganz nah
        server.SetGameForTest(BoardAt(GameBlock.Chess), new TableMatch(TableKind.Chess).Pack());
        await Seconds(1.2);
        await FurnishShot(s, Eye(1.5, 1.28, 2.25), Eye(1.5, 1.14, 1.9), "figuren_weiss_vorn", 40);
        await FurnishShot(s, Eye(1.02, 1.3, 2.12), Eye(1.25, 1.15, 1.85), "figuren_weiss_schraeg", 40);
        await FurnishShot(s, Eye(1.95, 1.3, 0.88), Eye(1.7, 1.15, 1.15), "figuren_schwarz_schraeg", 40);

        // eine Runde mit der Maus
        var chess = BoardAt(GameBlock.Chess);
        Vec3d Field(string f) => TableLayout.SpotOf(TableKind.Chess, new GamePiece(f[0] - 'a' + (f[1] - '1') * 8, 0, 0, 0)) is var (px, py, pz)
            ? new Vec3d(chess.X + px / 16, chess.Y + (py + (s.Client.MatchAt(chess)!.Game.Pieces().Any(p => p.Point == f[0] - 'a' + (f[1] - '1') * 8) ? 0.9 : 0)) / 16, chess.Z + pz / 16) : default;
        TableMatch Now() => s.Client.MatchAt(chess)!;
        server.ClearInventoryForTest("Probe");
        await RuinsStand(s, Eye(1.5, 0.01, 2.3));
        s.Hud.Visible = true;
        await Seconds(0.6);
        Face(s, Field("e2"));
        await Seconds(0.4);
        Shot("zug_anschauen");
        await Click(s);
        if (s.Player.BoardPicked != 12) Fail($"Der Bauer auf e2 ist nicht gewählt: {s.Player.BoardPicked}, im Blick {s.Player.AimedBoard()}");
        Face(s, Field("e4"));
        await Seconds(0.4);
        Shot("zug_gewaehlt");
        await Click(s);
        await HouseWaits(() => Now().Game.History.Count == 1, "Der Zug e2–e4 kam nicht an");
        Shot("zug_gezogen");
        Face(s, Field("e7"));
        await Seconds(0.2);
        await Click(s);
        Face(s, Field("e5"));
        await Seconds(0.2);
        await Click(s);
        await HouseWaits(() => Now().Game.History.Count == 2, "Gegen sich selbst: Schwarz zieht nicht");
        if (Now().Seats[0] != "Probe" || Now().Seats[1] != "") Fail($"Plätze: {string.Join("/", Now().Seats)}");

        // Bernd setzt sich dazu
        using var mate = await SpanBernd(s, Eye(1.5, 0.01, 0.6), 0);
        var bernd = mate.Client;
        Face(s, Field("g1"));
        await Seconds(0.2);
        await Click(s);
        Face(s, Field("f3"));
        await Seconds(0.2);
        await Click(s);
        await HouseWaits(() => Now().Game.History.Count == 3, "Springer nach f3");
        await HouseWaits(() => { bernd.Poll(_ => { }); bernd.SendContent(new TableActMsg(chess, TableAct.Move, ChessStep("b8c6"))); return Now().Game.History.Count == 4; }, "Bernds Zug kam nicht an");
        if (Now().SideOf("Bernd") != 1) Fail("Bernd sitzt nicht auf Schwarz");
        mate.Body.Yaw = Math.PI;
        (mate.Body.Position, mate.Free) = (Eye(1.5, 0.01, 0.55), true);
        await SpanRun(1.5, mate);
        Shot("zu_zweit");

        // Fenster
        s.Player.Body.Pitch = -0.9;
        Face(s, Field("d4"));
        GunKeyDown(Key.Shift, true, true);
        await Seconds(0.2);
        await Click(s);
        GunKeyDown(Key.Shift, false);
        await Seconds(0.8);
        if (!s.BoardWindow.IsOpen) Fail("Umschalt und Rechtsklick öffnet das Brett nicht");
        s.BoardWindow.Stage.Click(5);
        await Seconds(0.4);
        await InAllSizes("fenster_schach", () => s.BoardWindow.Frame);
        s.BoardWindow.Stage.Click(33);
        await HouseWaits(() => Now().Game.History.Count == 5, "Im Fenster gezogen: Läufer nach b5");
        bernd.SendContent(new TableActMsg(chess, TableAct.Draw));
        await Seconds(0.5);
        Shot("fenster_remis_angeboten");
        s.BoardWindow.RequestClose();
        // Umwandlung: Weiß steht kurz davor
        string march = "a2a4 b7b5 a4b5 a7a6 b5a6 h7h6 a6a7 h6h5";
        server.SetGameForTest(chess, Played(TableKind.Chess, march.Split(' ').Select(m => ChessStep(m)), "Probe").Pack());
        await Seconds(0.9);
        s.OpenBoard(chess);
        await Seconds(0.3);
        s.BoardWindow.Stage.Click(48);
        s.BoardWindow.Stage.Click(57);
        await Seconds(0.5);
        if (!s.BoardWindow.Asks) Fail("Die Umwandlung fragt nicht");
        Shot("fenster_umwandlung");
        if (s.BoardWindow.Asks) s.BoardWindow.Choose(ChessGame.Knight);
        await Seconds(0.8);
        Shot("fenster_umgewandelt");
        s.BoardWindow.RequestClose();
        foreach (var k in (GameBlock[])[GameBlock.Morris, GameBlock.Draughts, GameBlock.Backgammon])
        {
            var match = Random((TableKind)k, k == GameBlock.Backgammon ? 41 : 30, 8);
            match.Seats[0] = "Probe";
            server.SetGameForTest(BoardAt(k), match.Pack());
            await Seconds(0.3);
            s.OpenBoard(BoardAt(k));
            await Seconds(1.2);
            await InAllSizes($"fenster_{k}", () => s.BoardWindow.Frame);
            s.BoardWindow.RequestClose();
        }
        // Würfeln
        var dice = BoardAt(GameBlock.Backgammon);
        server.SetGameForTest(dice, new TableMatch(TableKind.Backgammon).Pack());
        await RuinsStand(s, Eye(3.5, 0.01, 2.75));
        Face(s, Eye(3.5, 1.1, 1.5));
        await Seconds(0.3);
        Shot("backgammon_vor_dem_wurf");
        await Click(s);
        Shot("backgammon_wuerfel_rollen");
        await Seconds(1);
        Shot("backgammon_gewuerfelt");
        // Nacht mit Lampe
        s.Client.SendChat("/zeit 0");
        await ClutterSet(s, [(At(0, 1, 2), BlockIds.Torch)], "Fackel");
        await Seconds(1);
        s.Hud.Visible = false;
        await FurnishShot(s, Eye(0.5, 2.5, 4), Eye(0.5, 1, 1.4), "bretter_nachts", 70);
        s.Hud.Visible = true;
    }

    private async Task GamesLane(GameSession s)
    {
        var server = s.Server!;
        var (cx, y, cz) = await FurnishRoom(s, 80, 11, 4);
        BlockPos At(int x, int up = 0, int z = 0) => new(cx + x, y + up, cz + z);
        Vec3d Eye(double x, double up, double z) => new(cx + x, y + up, cz + z);
        // nach Osten: Anfang bei −5, sieben Stücke, Kegelstand bei 2
        var deck = At(2, 0, 2);
        var put = new List<(BlockPos, ushort)>();
        for (int x = -5; x < 2; x++) put.Add((At(x, 0, 2), GameIds.Make(GameBlock.Lane, 1)));
        put.AddRange([(deck, GameIds.Make(GameBlock.PinDeck, 1)), (At(3, 0, 2), GameIds.Make(GameBlock.Catcher, 1)), (At(-5, 0, 1), GameIds.Make(GameBlock.BallRack, 1)), (At(-2, 1), GameIds.Make(GameBlock.ScoreBoard, 0))]);
        await ClutterSet(s, put, "Kegelbahn");
        await Seconds(0.6);
        await FurnishShot(s, Eye(-1, 2.6, 8), Eye(-1, 0.3, 2), "bahn_ganz", 70);
        await FurnishShot(s, Eye(-6.6, 1.6, 2.5), Eye(2, 0.3, 2.5), "bahn_vom_werfer", 50);
        await FurnishShot(s, Eye(1.0, 1.1, 2.5), Eye(2.6, 0.4, 2.5), "kegel_vorn", 55);
        await FurnishShot(s, Eye(1.5, 0.85, 2.2), Eye(2.4, 0.4, 2.5), "kegel_nah", 45);
        s.Hud.Visible = true;
        await KilnHeld(s, new ItemStack(GameIds.Ball, 1));
        await RuinsStand(s, Eye(-5.7, 0.01, 2.5));
        Face(s, Eye(2.5, 0.4, 2.5));
        await Seconds(0.6);
        Shot("wurf_bereit");
        server.NoSpreadForTest = true;
        GunMouse(MouseButton.Right, true);
        await Seconds(0.9);
        Shot("wurf_ausgeholt");
        GunMouse(MouseButton.Right, false);
        await HouseWaits(() => s.Games.DeckAt(deck) is { Busy: true }, "Die Kugel rollt nicht");
        await Seconds(0.3);
        Shot("wurf_rollt");
        // der Stoß von nahem, Bild für Bild
        await HouseWaits(() => s.Games.DeckAt(deck) is { Busy: false }, "Der Wurf kommt nicht zur Ruhe", 30);
        await HouseWaits(() => s.Client.GameData.ContainsKey(At(-2, 1)), "An der Tafel steht nichts");
        Note($"Erster Wurf: es stehen noch {s.Games.DeckAt(deck)?.Standing}, Tafel: {s.Games.ScoreAt(At(-2, 1))}");
        await FurnishShot(s, Eye(1.0, 1.3, 2.5), Eye(2.7, 0.3, 2.5), "kegel_gefallen", 60);
        await FurnishShot(s, Eye(-1.5, 1.7, 1.9), Eye(-1.5, 1.5, 0), "tafel_ein_wurf", 50);
        // von Hand abräumen und aufstellen
        await RuinsStand(s, Eye(2.5, 0.01, 4));
        Face(s, Eye(2.5, 0.2, 2.9));
        await Seconds(0.4);
        Shot("kegelstand_infozeile");
        await Click(s);
        await Seconds(0.9);
        s.Hud.Visible = false;
        await FurnishShot(s, Eye(0.9, 1.9, 3.6), Eye(2.9, 0.5, 2.5), "kegel_weggeraeumt", 55);
        s.Hud.Visible = true;
        await RuinsStand(s, Eye(2.5, 0.01, 4));
        Face(s, Eye(2.5, 0.2, 2.9));
        await Seconds(0.3);
        if (PinDeckState.Unpack(s.Client.GameData.GetValueOrDefault(deck)).Standing < 9) await Click(s);
        await HouseWaits(() => PinDeckState.Unpack(s.Client.GameData.GetValueOrDefault(deck)).Standing == 9, "Von Hand aufgestellt");
        // Stoß von der Seite in schneller Folge: der Server wirft, gefilmt wird nah
        await KilnHeld(s, new ItemStack(GameIds.Ball, 1));
        await RuinsStand(s, Eye(-5.7, 0.01, 2.56));
        await LaneFilm(s, deck, Eye(1.2, 1.5, 3.9), Eye(2.6, 0.45, 2.5), "stoss");

        // Maschine: Motor mit Strom
        await ClutterSet(s, [(deck.Offset(0, 1, 0), GameIds.Make(GameBlock.SetterMotor, 1))], "Maschine");
        await HousePower(s, [deck.Offset(0, 1, 1)]);
        await HouseWaits(() => PinDeckState.Unpack(server.GameDataForTest(deck)).Pins.Length == 9, "Kegelstand");
        s.Hud.Visible = false;
        await FurnishShot(s, Eye(0.2, 1.3, 3.2), Eye(2.6, 0.9, 2.5), "maschine_wartet", 60);
        s.Hud.Visible = true;
        await RuinsStand(s, Eye(2.5, 0.01, 4));
        Face(s, Eye(2.5, 0.2, 2.9));
        await Seconds(0.3);
        server.SetGameForTest(deck, PinDeckState.Fresh.Pack()); // alle neun stehen
        await Seconds(1);
        for (int turn = 0; turn < 3; turn++)
        {
            await KilnHeld(s, new ItemStack(GameIds.Ball, 1));
            await RuinsStand(s, Eye(-5.7, 0.01, 2.5 + turn * 0.06));
            await Seconds(5);
            if (turn == 0) await LaneFilm(s, deck, Eye(0.6, 1.25, 2.9), Eye(2.6, 0.75, 2.5), "maschine", [1.2, 1.7, 2.2, 2.8, 3.4, 4.2, 5]);
            else
            {
                Face(s, Eye(2.5, 0.4, 2.5));
                s.Client.SendContent(new BowlMsg(0.4f + turn * 0.2f, (float)s.Player.Body.Yaw));
                await HouseWaits(() => s.Games.DeckAt(deck) is { Busy: true }, $"Wurf {turn}: die Kugel rollt nicht");
                await HouseWaits(() => s.Games.DeckAt(deck) is { Busy: false }, $"Wurf {turn}: kein Ende", 30);
            }
        }
        await HouseWaits(() => s.Client.GameData.GetValueOrDefault(At(-5, 0, 1)) is { Length: > 0 } rack && rack[0] > 0, "Keine Kugel kam zurück", 20);
        s.Hud.Visible = false;
        await FurnishShot(s, Eye(-3.6, 1.3, 3.0), Eye(-4.6, 0.5, 1.5), "kugelkasten", 50);
        // die Tafel voll
        var sheet = new ScoreSheet { PerGame = 10 };
        var rng = new Random(4);
        foreach (var (name, shots, many) in ((string, bool, int)[])[("Anna", false, 7), ("Bernd der Große", false, 10), ("Probe", false, 6), ("Cleo", true, 8), ("Dora", false, 2), ("Maximilian von Hohenstein", true, 10)])
            for (int i = 0; i < many; i++) sheet.Add(name, shots, (byte)(shots ? rng.Next(0, 11) : i == 3 ? 8 | ScoreLine.Wreath : i == 5 ? ScoreLine.Gutter : rng.Next(3, 10)));
        server.SetGameForTest(At(-2, 1), sheet.Pack());
        await Seconds(0.5);
        await FurnishShot(s, Eye(-1.5, 1.6, 1.6), Eye(-1.5, 1.5, 0), "tafel_voll", 45);
        await FurnishShot(s, Eye(0.6, 1.7, 3.6), Eye(-1.5, 1.4, 0), "tafel_von_weitem", 55);
        s.Hud.Visible = true;
        await RuinsStand(s, Eye(-1.5, 0.01, 1.6));
        Face(s, Eye(-1.5, 1.5, 0));
        server.ClearInventoryForTest("Probe");
        await Seconds(0.5);
        Shot("tafel_infozeile");
        await Click(s);
        if (!s.ScoreWindow.IsOpen) Fail("Die Tafel öffnet kein Fenster");
        await InAllSizes("fenster_tafel", () => s.ScoreWindow.Frame);
        s.ScoreWindow.Buttons.Mode.EmitSignal(BaseButton.SignalName.Pressed);
        await HouseWaits(() => ScoreSheet.Unpack(s.Client.GameData.GetValueOrDefault(At(-2, 1))).Mode == BowlMode.Clear, "Abräumen lässt sich nicht einstellen");
        s.ScoreWindow.RequestClose();
        server.NoSpreadForTest = false;
    }

    /// <summary>Wirft und fotografiert den Stoß aus der Nähe; <paramref name="at"/>: Sekunden nach dem Aufprall.</summary>
    private async Task LaneFilm(GameSession s, BlockPos deck, Vec3d from, Vec3d to, string name, double[]? at = null)
    {
        Face(s, deck.Center + new Vec3d(0, -0.1, 0));
        await Seconds(0.2);
        s.Client.SendContent(new BowlMsg(0.55f, (float)s.Player.Body.Yaw));
        if (!await RuinsWait(() => s.Games.DeckAt(deck) is { Busy: true }, 8)) { Fail($"{name}: die Kugel rollt nicht"); return; }
        bool hud = s.Hud.Visible;
        s.Hud.Visible = false;
        if (!await RuinsWait(() => s.Games.DeckAt(deck) is { Standing: < 9 }, 12)) Note($"{name}: nichts gefallen");
        ulong began = Time.GetTicksMsec();
        foreach (double when in at ?? [0, 0.08, 0.2, 0.4, 0.8])
        {
            await RuinsWait(() => Time.GetTicksMsec() - began >= when * 1000, 10);
            await FurnishShot(s, from, to, $"{name}_{when * 100:000}", 58, 0);
        }
        await HouseWaits(() => s.Games.DeckAt(deck) is { Busy: false }, $"{name}: kein Ende", 30);
        s.Hud.Visible = hud;
    }

    private async Task GamesTargets(GameSession s)
    {
        var server = s.Server!;
        var (cx, y, cz) = await FurnishRoom(s, 112, 11, 4);
        BlockPos At(int x, int up = 0, int z = 0) => new(cx + x, y + up, cz + z);
        Vec3d Eye(double x, double up, double z) => new(cx + x, y + up, cz + z);
        await ClutterSet(s, [(At(-2), GameIds.Make(GameBlock.StrawTarget)), (At(1), GameIds.Make(GameBlock.WoodTarget)), (At(3, 1), GameIds.Make(GameBlock.ScoreBoard))], "Scheiben");
        await FurnishShot(s, Eye(0, 1.5, 4.2), Eye(0, 0.6, 0.5), "scheiben_neu", 60);
        await FurnishShot(s, Eye(-0.3, 1.1, 2), Eye(-1.5, 0.5, 0.5), "stroh_schraeg", 50);
        await FurnishShot(s, Eye(2.7, 1.1, 2), Eye(1.5, 0.5, 0.5), "holz_schraeg", 50);
        server.NoSpreadForTest = server.NoShotBreakForTest = true;
        (ushort Weapon, ushort Ammo, double Draw)[] tools = [(ItemIds.LongBow, ItemIds.IronArrow, 1.8), (ItemIds.FlintSpear, 0, 1.6)];
        s.Hud.Visible = true;
        int shot = 0;
        foreach (int x in (int[])[-2, 1])
        {
            int before = TargetState.Unpack(s.Client.GameData.GetValueOrDefault(At(x))).Stuck.Count;
            foreach (var (weapon, ammo, draw) in tools)
                for (int i = 0; i < 3; i++)
                {
                    server.ClearInventoryForTest("Probe");
                    server.SetSlotForTest("Probe", 0, new ItemStack(weapon, 1));
                    if (ammo != 0) server.SetSlotForTest("Probe", 1, new ItemStack(ammo, 10));
                    await Until(() => s.Client.Inventory[0].Id == weapon, 4, "Waffe in der Hand");
                    s.Client.SelectSlot(0);
                    await RuinsStand(s, Eye(x + 0.5, 0.01, 6));
                    Face(s, Eye(x + 0.5 + (i - 1) * 0.13, 0.62 + (shot % 3 - 1) * 0.09 + (ammo == 0 ? 0.55 : 0), 0.55));
                    await Seconds(0.5);
                    GunMouse(MouseButton.Right, true);
                    await Seconds(draw);
                    if (shot == 0) Shot("bogen_gespannt");
                    GunMouse(MouseButton.Right, false);
                    shot++;
                    await Seconds(1.0);
                }
            int stuck = TargetState.Unpack(s.Client.GameData.GetValueOrDefault(At(x))).Stuck.Count;
            if (stuck - before < 4) Fail($"Scheibe {x}: nur {stuck - before} von 6 Geschossen stecken");
        }
        Note($"Tafel: {s.Games.ScoreAt(At(3, 1))}");
        s.Hud.Visible = false;
        await FurnishShot(s, Eye(-0.4, 1.1, 2.2), Eye(-1.5, 0.55, 0.5), "stroh_getroffen", 50);
        await FurnishShot(s, Eye(2.6, 1.1, 2.2), Eye(1.5, 0.55, 0.5), "holz_getroffen", 50);
        // Löcher
        var holes = TargetState.Unpack(s.Client.GameData.GetValueOrDefault(At(1)));
        var rng = new Random(2);
        for (int i = 0; i < 14; i++) holes.Holes.Add(new TargetMark((float)(rng.NextDouble() * 8 - 4), (float)(rng.NextDouble() * 8 - 4), 0, 0, 0));
        server.SetGameForTest(At(1), holes.Pack());
        await Seconds(0.5);
        await FurnishShot(s, Eye(1.5, 0.9, 1.8), Eye(1.5, 0.55, 0.5), "holz_loecher", 45);
        await FurnishShot(s, Eye(3.5, 1.6, 2), Eye(3.5, 1.5, 0), "tafel_schiessen", 50);
        s.Hud.Visible = true;
        server.ClearInventoryForTest("Probe");
        await RuinsStand(s, Eye(-1.5, 0.01, 2.2));
        Face(s, Eye(-1.5, 0.55, 0.5));
        await Seconds(0.5);
        Shot("scheibe_infozeile");
        int had = TargetState.Unpack(s.Client.GameData.GetValueOrDefault(At(-2))).Stuck.Count;
        await Click(s);
        await HouseWaits(() => TargetState.Unpack(s.Client.GameData.GetValueOrDefault(At(-2))).Stuck.Count == had - 1, "Der Pfeil lässt sich nicht herausziehen");
        server.NoSpreadForTest = server.NoShotBreakForTest = false;
    }

    private async Task GamesThings(GameSession s)
    {
        var server = s.Server!;
        var (cx, y, cz) = await FurnishRoom(s, 144, 11, 4);
        Vec3d Eye(double x, double up, double z) => new(cx + x, y + up, cz + z);
        s.Hud.Visible = true;
        List<ItemStack> items = [new(GameIds.Ball, 1), new(GameIds.Pin, 9), .. Enumerable.Range(0, GameIds.Blocks).Select(b => new ItemStack(GameIds.Make((GameBlock)b), 1))];
        static int Place(int i) => i < 10 ? i : i + 4; // dazwischen die Taschenfelder
        server.ClearInventoryForTest("Probe");
        for (int i = 0; i < items.Count; i++) server.SetSlotForTest("Probe", Place(i), items[i]);
        await Until(() => s.Client.Inventory[Place(items.Count - 1)].Id == items[^1].Id, 5, "im Rucksack");
        s.SetInventoryOpen(true);
        await Seconds(1.2);
        Shot("symbole");
        s.SetInventoryOpen(false);
        await Seconds(0.3);
        foreach (var stack in items)
        {
            await KilnHeld(s, stack);
            await Seconds(0.3);
            Shot($"hand_{ItemRegistry.Get(stack.Id).Key}");
        }
        server.ClearInventoryForTest("Probe");
        for (int i = 0; i < items.Count; i++) server.DropItemForTest(Eye(-4 + i % 8 * 1.1, 0.5, 2 + i / 8 * 1.2), items[i]);
        await Seconds(1.5);
        await FurnishShot(s, Eye(0, 2.6, 6), Eye(0, 0, 2.5), "am_boden", 62);
    }

    private async Task GamesBook(GameSession s)
    {
        foreach (var page in new GamesPack().Pages().Select(l => l.Id))
        {
            s.OpenLexicon(page);
            await Seconds(0.8);
            await InAllSizes("lexikon_" + page.Replace(':', '_'), () => null);
        }
        s.CloseLexicon();
    }
}
