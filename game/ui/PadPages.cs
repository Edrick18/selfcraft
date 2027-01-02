using System.Linq;
using Godot;
using Selfcraft.Game.Pad;

namespace Selfcraft.Game.Ui
{
    // Was LB und RB in den einzelnen Fenstern blättern; wo nichts steht, sind es die Reiter (PadDriver.Page)

    public partial class InventoryScreen : IPadPages
    {
        public bool PadPage(int by)
        {
            if (!IsOpen || Covered || !_listPanel.IsVisibleInTree()) return false;
            _page += by;
            ShowListPage();
            return true;
        }
    }

    public partial class LexiconScreen : IPadPages
    {
        /// <summary>Fast eine Bildhöhe weiter: Die letzte Zeile bleibt stehen, damit man weiß, wo man war.</summary>
        public bool PadPage(int by)
        {
            if (!IsOpen) return false;
            _pageScroll.ScrollVertical += (int)(by * (_pageScroll.Size.Y - 40));
            return true;
        }
    }

    public partial class BookWindow : IPadPages
    {
        public bool PadPage(int by)
        {
            if (!IsOpen || Covered) return false;
            Turn(by);
            return true;
        }
    }

    public partial class BuildWindow : IPadPages
    {
        public bool PadPage(int by)
        {
            if (!IsOpen) return false;
            if (Picking) return true; // erst wählen oder mit B zurück
            ShowTab(((_tab + by) % Tabs.Length + Tabs.Length) % Tabs.Length);
            _tabRow.GetChild<Button>(_tab).GrabFocus();
            return true;
        }
    }

    public partial class WallPicker : IPadPages
    {
        public bool PadPage(int by)
        {
            if (!IsOpen) return false;
            var tabs = _choices.Select(c => c.Tab).Distinct().ToList();
            if (tabs.Count > 1) ShowTab(tabs[((tabs.IndexOf(_tab) + by) % tabs.Count + tabs.Count) % tabs.Count]);
            return true;
        }
    }

    public partial class BenchPicker : IPadPages
    {
        public bool PadPage(int by)
        {
            if (!IsOpen) return false;
            var groups = _tabs.GetChildren().OfType<Button>().ToList();
            int at = groups.FindIndex(b => b.ButtonPressed);
            if (groups.Count > 1) groups[((at + by) % groups.Count + groups.Count) % groups.Count].EmitSignal(BaseButton.SignalName.Pressed);
            return true;
        }
    }

    public partial class MapScreen : IPadPages, IPadPan
    {
        public bool PadPage(int by)
        {
            if (!IsOpen || Covered) return false;
            ZoomBy(by, _canvas.Size / 2);
            return true;
        }

        public bool PadPan(Vector2 pixels)
        {
            if (!IsOpen || Covered || _side.GetGlobalRect().HasPoint(PadDriver.Current!.Pointer)) return false; // über der Liste rollt sie
            GoTo(_centerX + pixels.X / _scale, _centerZ + pixels.Y / _scale);
            return true;
        }
    }

    public partial class LexiconList : IPadRows
    {
        public int PadRowCount => _rows.Count;

        public Rect2 PadRow(int row) => new(0, row * RowHeight, Size.X, RowHeight);
    }

    public partial class MarkList : IPadRows
    {
        public int PadRowCount => _rows.Count;

        public Rect2 PadRow(int row) => new(0, row * RowHeight, Size.X, RowHeight);
    }
}
