using System;
using System.Drawing;
using System.Windows.Forms;
using ADEdit.Core;

namespace ADEdit.Plugin
{
    /// <summary>
    /// Drag an item button from the picker onto the safe list: a line between two slots shows where the item is
    /// inserted (top half of a row = above it, bottom half = below), like the hut's reordering, and the slots below
    /// shift down into the first empty one (<see cref="EditSession.InsertSafeItem"/>). No line where the drop is
    /// refused (nothing empty below). A plain click on a button still replaces the selected slot.
    /// </summary>
    internal sealed class SafeItemDrop
    {
        private sealed class ItemDrag
        {
            public ItemDrag(ItemInfo item) => Item = item;
            public ItemInfo Item { get; }
        }

        private readonly ListBox list;
        private readonly Func<int, bool> canInsert;
        private readonly Action<int, ItemInfo> insert;
        private readonly Timer scrollTimer = new Timer { Interval = 60 };
        private int dropGap = -1;

        public SafeItemDrop(ListBox list, Func<int, bool> canInsert, Action<int, ItemInfo> insert)
        {
            this.list = list;
            this.canInsert = canInsert;
            this.insert = insert;
            list.AllowDrop = true;
            list.DragOver += (_, e) =>
            {
                if (e.Data?.GetData(typeof(ItemDrag)) is not ItemDrag)
                {
                    SetDropGap(-1);
                    return;   //another drag (a row being reordered by ListReorder) sets its own effect
                }
                int gap = GapAt(new Point(e.X, e.Y));
                if (gap >= 0 && !canInsert(gap)) gap = -1;
                SetDropGap(gap);
                e.Effect = gap >= 0 ? DragDropEffects.Copy : DragDropEffects.None;
            };
            list.DragLeave += (_, _) => SetDropGap(-1);
            list.DragDrop += (_, e) =>
            {
                int gap = dropGap;
                SetDropGap(-1);
                if (gap >= 0 && e.Data?.GetData(typeof(ItemDrag)) is ItemDrag drag) insert(gap, drag.Item);
            };
            scrollTimer.Tick += (_, _) =>
            {
                var p = list.PointToClient(Cursor.Position);
                if (p.X < 0 || p.X > list.ClientSize.Width) return;
                int edge = list.ItemHeight;
                if (p.Y < edge && p.Y >= -edge && list.TopIndex > 0) list.TopIndex--;
                else if (p.Y > list.ClientSize.Height - edge && p.Y <= list.ClientSize.Height + edge
                    && list.TopIndex < list.Items.Count - 1) list.TopIndex++;
            };
            list.Disposed += (_, _) => scrollTimer.Dispose();
        }

        /// <summary>Lets <paramref name="button"/> be dragged as <paramref name="item"/>; a click without moving still clicks.</summary>
        public void AddSource(Control button, ItemInfo item)
        {
            Point start = Point.Empty;
            bool armed = false;
            button.MouseDown += (_, e) => { armed = e.Button == MouseButtons.Left; start = e.Location; };
            button.MouseUp += (_, _) => armed = false;
            button.MouseMove += (_, e) =>
            {
                if (!armed || (e.Button & MouseButtons.Left) == 0) return;
                var size = SystemInformation.DragSize;
                if (Math.Abs(e.X - start.X) < size.Width && Math.Abs(e.Y - start.Y) < size.Height) return;
                armed = false;
                button.Capture = false;
                scrollTimer.Start();
                try { button.DoDragDrop(new ItemDrag(item), DragDropEffects.Copy); }
                finally
                {
                    scrollTimer.Stop();
                    SetDropGap(-1);
                }
            };
        }

        /// <summary>Draws the insertion line on the rows next to the current gap (call from the list's DrawItem).</summary>
        public void DrawLine(DrawItemEventArgs e)
        {
            if (e.Index == dropGap) e.Graphics.FillRectangle(SystemBrushes.Highlight, e.Bounds.X, e.Bounds.Y, e.Bounds.Width, 2);
            if (e.Index + 1 == dropGap) e.Graphics.FillRectangle(SystemBrushes.Highlight, e.Bounds.X, e.Bounds.Bottom - 2, e.Bounds.Width, 2);
        }

        /// <summary>The insertion gap nearest to a screen point: top half of row r = gap r, bottom half = gap r + 1.</summary>
        private int GapAt(Point screen)
        {
            var p = list.PointToClient(screen);
            int gap = list.TopIndex + (int)Math.Floor((p.Y + list.ItemHeight / 2.0) / list.ItemHeight);
            return Math.Max(0, Math.Min(list.Items.Count, gap));
        }

        private void SetDropGap(int gap)
        {
            if (gap == dropGap) return;
            dropGap = gap;
            list.Invalidate();
        }
    }
}
