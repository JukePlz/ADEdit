using System;
using System.Drawing;
using System.Windows.Forms;
using ADEdit.Core;

namespace ADEdit.Plugin
{
    /// <summary>
    /// Drag-and-drop and Alt+Up / Alt+Down reordering for a ListBox of strings, shared by the hut and building lists.
    /// Drop a row between two others: a line shows where it goes and the rows in between shift by one
    /// (<see cref="Reorder.DropTarget"/>). Alt+Up / Alt+Down swaps the selected row with its neighbour. The list
    /// scrolls while the pointer is near its top or bottom edge. Mirrors the GTK ReorderableList.
    /// </summary>
    internal sealed class ListReorder
    {
        private sealed class RowDrag
        {
            public RowDrag(ListBox owner, int from) { Owner = owner; From = from; }
            public ListBox Owner { get; }
            public int From { get; }
        }

        private readonly ListBox list;
        private readonly Func<int> count;
        private readonly Func<int, bool> canMove;
        private readonly Action<int, int> move;
        private readonly Func<int, Ui.SlotRow> row;
        private readonly Timer scrollTimer = new Timer { Interval = 60 };
        private int dragFrom = -1;
        private Point dragStart;
        private int dropGap = -1;   //insertion line: above row dropGap (dropGap = count: below the last row)
        private IDataObject? dragData;

        /// <param name="count">Rows that take part (rows past it, e.g. locked slots, are never moved or dropped on).</param>
        /// <param name="canMove">Whether a row may be moved.</param>
        /// <param name="move">Moves row <c>from</c> to <c>to</c> (insert and shift) and refreshes the row texts; the helper selects <c>to</c> afterwards.</param>
        /// <param name="row">What to draw for a row (see <see cref="Ui.DrawSlotRow"/>).</param>
        public ListReorder(ListBox list, Func<int> count, Func<int, bool> canMove, Action<int, int> move, Func<int, Ui.SlotRow> row,
            int iconSide = 0)
        {
            this.list = list;
            this.count = count;
            this.canMove = canMove;
            this.move = move;
            this.row = row;
            list.AllowDrop = true;
            Ui.UseSlotRows(list, iconSide);

            list.DrawItem += (_, e) =>
            {
                if (e.Index < 0) return;
                Ui.DrawSlotRow(e, row(e.Index));
                //The insertion line is drawn half on each neighbouring row.
                if (e.Index == dropGap) e.Graphics.FillRectangle(SystemBrushes.Highlight, e.Bounds.X, e.Bounds.Y, e.Bounds.Width, 2);
                if (e.Index + 1 == dropGap) e.Graphics.FillRectangle(SystemBrushes.Highlight, e.Bounds.X, e.Bounds.Bottom - 2, e.Bounds.Width, 2);
                e.DrawFocusRectangle();
            };
            list.MouseDown += (_, e) =>
            {
                int index = list.IndexFromPoint(e.Location);
                dragFrom = e.Button == MouseButtons.Left && index >= 0 && index < count() && canMove(index) ? index : -1;
                dragStart = e.Location;
            };
            list.MouseMove += (_, e) =>
            {
                if (dragFrom < 0 || (e.Button & MouseButtons.Left) == 0) return;
                var size = SystemInformation.DragSize;
                if (Math.Abs(e.X - dragStart.X) < size.Width && Math.Abs(e.Y - dragStart.Y) < size.Height) return;
                int from = dragFrom;
                dragFrom = -1;
                scrollTimer.Start();
                try { list.DoDragDrop(new RowDrag(list, from), DragDropEffects.Move); }
                finally
                {
                    scrollTimer.Stop();
                    SetDropGap(-1);
                }
            };
            list.MouseUp += (_, _) => dragFrom = -1;
            list.DragEnter += (_, e) => dragData = e.Data;
            list.DragOver += (_, e) =>
            {
                UpdateDropGap(e.Data, new Point(e.X, e.Y));
                e.Effect = Ours(e.Data) != null ? DragDropEffects.Move : DragDropEffects.None;
            };
            list.DragLeave += (_, _) => SetDropGap(-1);
            list.DragDrop += (_, e) =>
            {
                var drag = Ours(e.Data);
                if (drag == null) return;
                int? target = Target(drag.From, GapAt(new Point(e.X, e.Y)));
                SetDropGap(-1);
                if (target.HasValue) MoveAndSelect(drag.From, target.Value);
            };
            scrollTimer.Tick += (_, _) =>
            {
                var p = list.PointToClient(Cursor.Position);
                int edge = list.ItemHeight;
                if (p.Y < edge && list.TopIndex > 0) list.TopIndex--;
                else if (p.Y > list.ClientSize.Height - edge && list.TopIndex < list.Items.Count - 1) list.TopIndex++;
                else return;
                if (dropGap >= 0) UpdateDropGap(dragData, Cursor.Position);
            };
            list.Disposed += (_, _) => scrollTimer.Dispose();

            //Alt+Up / Alt+Down swaps the selected row with its neighbour, which stays selected.
            list.KeyDown += (_, e) =>
            {
                if (!e.Alt || (e.KeyCode != Keys.Up && e.KeyCode != Keys.Down)) return;
                e.Handled = true;
                e.SuppressKeyPress = true;   //no system beep, no menu activation
                int from = list.SelectedIndex, to = from + (e.KeyCode == Keys.Up ? -1 : 1);
                if (from < 0 || from >= count() || to < 0 || to >= count() || !canMove(from) || !canMove(to)) return;
                MoveAndSelect(from, to);   //neighbours: a move is a swap
            };
        }

        private RowDrag? Ours(IDataObject? data) =>
            data?.GetData(typeof(RowDrag)) is RowDrag drag && drag.Owner == list ? drag : null;

        private int? Target(int from, int gap)
        {
            int? target = Reorder.DropTarget(from, gap, count());
            return target.HasValue && canMove(target.Value) ? target : null;
        }

        private void MoveAndSelect(int from, int to)
        {
            move(from, to);
            list.SelectedIndex = to;
        }

        /// <summary>The insertion gap nearest to a screen point: top half of row r = gap r, bottom half = gap r + 1.</summary>
        private int GapAt(Point screen)
        {
            var p = list.PointToClient(screen);
            int gap = list.TopIndex + (int)Math.Floor((p.Y + list.ItemHeight / 2.0) / list.ItemHeight);
            return Math.Max(0, Math.Min(count(), gap));
        }

        /// <summary>Shows the line at the gap under the pointer, or none where dropping changes nothing.</summary>
        private void UpdateDropGap(IDataObject? data, Point screen)
        {
            var drag = Ours(data);
            int gap = drag == null ? -1 : GapAt(screen);
            if (drag != null && Target(drag.From, gap) == null) gap = -1;
            SetDropGap(gap);
        }

        private void SetDropGap(int gap)
        {
            if (gap == dropGap) return;
            dropGap = gap;
            list.Invalidate();
        }
    }
}
