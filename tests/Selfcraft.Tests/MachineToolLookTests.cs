using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Werkzeugmaschinen zum Ansehen: Bewegtes bleibt im Umriss der Maschine und trifft das Werkstück, und das Lexikon nennt die Zahlen aus dem Code.</summary>
public static class MachineToolLookTests
{
    private static readonly MachineTool[] All = [.. Machining.Tools.Select(t => t.Tool)];

    private static ushort Real(ushort item) => item == Recipes.AnyLog ? BlockIds.Log : item;

    /// <summary>Umriss eines Teils samt der Drehung seiner Quader, dazu wie weit er um jede Achse ausholt.</summary>
    private static (float X0, float Y0, float Z0, float X1, float Y1, float Z1) Reach(IReadOnlyList<ModelBox> boxes, bool aroundX, bool aroundY, bool aroundZ)
    {
        var mesh = new MeshData();
        Models.Emit(mesh, [.. boxes], 0, 0, 0, 1, 0);
        float x0 = 99, y0 = 99, z0 = 99, x1 = -99, y1 = -99, z1 = -99;
        for (int i = 0; i < mesh.Positions.Count; i += 3)
        {
            float x = mesh.Positions[i] * 16, y = mesh.Positions[i + 1] * 16, z = mesh.Positions[i + 2] * 16;
            float rx = MathF.Sqrt(y * y + z * z), ry = MathF.Sqrt(x * x + z * z), rz = MathF.Sqrt(x * x + y * y);
            float ax = aroundY ? ry : aroundZ ? rz : 0, ay = aroundX ? rx : aroundZ ? rz : 0, az = aroundX ? rx : aroundY ? ry : 0;
            x0 = MathF.Min(x0, ax > 0 ? -ax : x); x1 = MathF.Max(x1, ax > 0 ? ax : x);
            y0 = MathF.Min(y0, ay > 0 ? -ay : y); y1 = MathF.Max(y1, ay > 0 ? ay : y);
            z0 = MathF.Min(z0, az > 0 ? -az : z); z1 = MathF.Max(z1, az > 0 ? az : z);
        }
        return (x0, y0, z0, x1, y1, z1);
    }

    [Test]
    public static void MovingPartsStayInsideTheMachine()
    {
        foreach (var tool in All)
        {
            float left = 8.05f, right = -8.05f - 16 * (MachineTools.Wide(tool) - 1), top = 8.05f + 16 * (MachineTools.High(tool) - 1);
            Assert.True(Models.ToolParts(tool).Count > 0, $"{tool}: etwas bewegt sich");
            foreach (var part in Models.ToolParts(tool))
            {
                bool x = part.Move is ToolMove.Spindle or ToolMove.Pulley, y = part.Move == ToolMove.Cutter, z = part.Move == ToolMove.Crank;
                var r = Reach(part.Boxes, x, y, z);
                Assert.True(part.Cell >= 0 && part.Cell < MachineTools.Parts(tool), $"{tool} {part.Move}: Block fürs Licht");
                foreach (var job in Machining.For(tool))
                for (int step = 0; step <= 60; step++)
                {
                    var (along, tip) = Models.ToolStance(tool, job, Real(job.Blank), step / 60.0, step > 0);
                    var at = Models.ToolPlace(part, new ToolPose(step, step * 0.7f, along, tip)).At;
                    Assert.True(at.X + r.X0 >= right && at.X + r.X1 <= left && at.Y + r.Y0 >= -8.05f && at.Y + r.Y1 <= top && at.Z + r.Z0 >= -8.05f && at.Z + r.Z1 <= 8.05f,
                        $"{tool} {part.Move} bei „{job.Name}“ {step}/60: {at.X + r.X0:0.0}..{at.X + r.X1:0.0} / {at.Y + r.Y0:0.0}..{at.Y + r.Y1:0.0} / {at.Z + r.Z0:0.0}..{at.Z + r.Z1:0.0}");
                }
            }
        }
    }

    [Test]
    public static void ThePieceShrinksToItsShape()
    {
        foreach (var tool in All)
        foreach (var job in Machining.For(tool))
        {
            float Bulk(double progress)
            {
                var boxes = Models.ToolPiece(tool, job, Real(job.Blank), progress);
                Assert.True(boxes.Count > 0 && boxes.All(b => b.X1 > b.X0 && b.Y1 > b.Y0 && b.Z1 > b.Z0), $"{tool} „{job.Name}“ {progress:0.00}: Quader ohne Dicke");
                return boxes.Sum(b => (b.X1 - b.X0) * (b.Y1 - b.Y0) * (b.Z1 - b.Z0));
            }
            float before = Bulk(0);
            for (int k = 1; k <= Models.PieceSteps; k++)
            {
                float now = Bulk(k / (double)Models.PieceSteps);
                if (tool != MachineTool.CasePress) Assert.True(now <= before * 1.02f + 0.2f, $"{tool} „{job.Name}“ {k}: es wächst nichts nach ({before:0.0} → {now:0.0})");
                before = now;
            }
            if (tool != MachineTool.CasePress) Assert.True(before < Bulk(0) * 0.97f, $"{tool} „{job.Name}“: am Ende sichtbar anders");
            else Assert.True(Models.ToolPiece(tool, job, Real(job.Blank), 1).Max(b => b.Y1) > 2 * Models.ToolPiece(tool, job, Real(job.Blank), 0).Max(b => b.Y1), $"„{job.Name}“: aus dem Blech wird ein Becher");
        }
    }

    [Test]
    public static void ShelfBoardAndSwarfFitInside()
    {
        foreach (var tool in All)
        {
            float left = 8.05f, right = -8.05f - 16 * (MachineTools.Wide(tool) - 1), top = 8.05f + 16 * (MachineTools.High(tool) - 1);
            bool Inside((float X, float Y, float Z) p, float half) => p.X + half <= left && p.X - half >= right && p.Y - half >= -8.6f && p.Y + half <= top && p.Z - half >= -8.6f && p.Z + half <= 8.05f;
            var (spots, size) = Models.ToolShelf(tool);
            Assert.True(spots.Length == 3 && spots.All(p => Inside(p, size * 0.3f)), $"{tool}: Ablage");
            Assert.True((Models.ToolBoard(tool) is null) == (tool == MachineTool.MillingMachine), $"{tool}: Tafel oder Schirm");
            if (Models.ToolBoard(tool) is { } board) Assert.True(Inside(board.At, 0), $"{tool}: Tafel an der Maschine");
            float high = 0;
            for (int level = 1; level <= 7; level++)
            {
                var r = Reach(Models.ToolHeap(tool, ItemIds.SwarfSteel, level), false, false, false);
                Assert.True(r.X1 <= left && r.X0 >= right && r.Y0 >= -8.05f && r.Z0 >= -8.05f && r.Z1 <= 8.05f, $"{tool}: Späne {level}");
                Assert.True(r.Y1 >= high || level == 1, $"{tool}: mehr Späne liegen nicht niedriger");
                high = r.Y1 - 0.4f;
            }
        }
    }

    [Test]
    public static void TheLexiconReadsItsNumbersFromTheRules()
    {
        var overview = Lexicon.Find("guide:genau")!;
        Assert.Equal("Genau arbeiten", overview.Title, "Übersicht");
        var grades = overview.Parts.First(p => p.Kind == PartKind.Table).Lines;
        foreach (var tool in Machining.Tools)
        {
            Assert.True(grades.Any(l => l.StartsWith($"{(int)tool.Grade}|{tool.Name}|", StringComparison.Ordinal)), $"{tool.Name}: steht mit ihrer Güte in der Tabelle");
            var page = Lexicon.Guides.Single(g => g.About.Contains(MachineTools.Block(tool.Tool)));
            Assert.Equal(tool.Name, page.Title, "eigene Seite");
            Assert.True(overview.Parts.Single(p => p.Kind == PartKind.See).Lines.Contains(page.Id), $"{tool.Name}: von der Übersicht aus zu finden");
            var programs = page.Parts.Single(p => p.Kind == PartKind.Table).Lines;
            Assert.Equal(Machining.For(tool.Tool).Count + 1, programs.Count, $"{tool.Name}: jedes Programm eine Zeile");
            foreach (var job in Machining.For(tool.Tool))
                Assert.True(programs.Any(l => l.StartsWith(job.Name + "|", StringComparison.Ordinal) && l.Contains(MachineTools.Amount(job.Count, job.Output))), $"{tool.Name}: {job.Name}");
        }
        foreach (ushort id in MachiningItems.Ids)
            Assert.True(overview.About.Contains(id) && MachiningItems.Help(id).Length > 0, $"{ItemRegistry.Get(id).Name}: erklärt");
    }
}
