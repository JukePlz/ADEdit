using System;
using System.Collections.Generic;
using ADEdit.Core;

namespace ADEdit.Plugin
{
    /// <summary>
    /// Drag an item button from the picker onto the safe list: a line between two slots shows where the item is
    /// inserted (top half of a row = above it, bottom half = below), like the hut's reordering, and the slots below
    /// shift down into the first empty one (<see cref="EditSession.InsertSafeItem"/>). No line where the drop is
    /// refused. A plain click still toggles the button (replaces the selected slot). Mirrors the WinForms class.
    /// </summary>
    internal sealed class SafeItemDrop
    {
        private const double DragThreshold = 6, AutoScrollMargin = 30, AutoScrollStep = 12;

        private readonly Gtk.ListBox list;
        private readonly Gtk.ScrolledWindow scroller;
        private readonly Func<int, bool> canInsert;
        private readonly Action<int, ItemInfo> insert;
        private readonly List<Gtk.ListBoxRow> markedRows = new List<Gtk.ListBoxRow>();
        private int dropGap = -1;

        public SafeItemDrop(Gtk.ListBox list, Gtk.ScrolledWindow scroller, Func<int, bool> canInsert, Action<int, ItemInfo> insert)
        {
            this.list = list;
            this.scroller = scroller;
            this.canInsert = canInsert;
            this.insert = insert;
            Ui.EnsureCss();
        }

        public void AddSource(Gtk.Widget button, ItemInfo item)
        {
            var drag = Gtk.GestureDrag.New();
            double startX = 0, startY = 0;
            bool dragging = false;
            uint timer = 0;
            double viewY = -1;   //pointer y in the visible part of the list, for auto-scroll

            drag.OnDragBegin += (_, args) => { startX = args.StartX; startY = args.StartY; dragging = false; };
            drag.OnDragUpdate += (gesture, args) =>
            {
                if (!dragging)
                {
                    if (Math.Abs(args.OffsetX) < DragThreshold && Math.Abs(args.OffsetY) < DragThreshold) return;
                    dragging = true;
                    gesture.SetState(Gtk.EventSequenceState.Claimed);   //no click on release
                    timer = GLib.Functions.TimeoutAdd(GLib.Constants.PRIORITY_DEFAULT, 50, () => { AutoScroll(viewY); return true; });
                }
                viewY = Update(button, startX + args.OffsetX, startY + args.OffsetY);
            };
            drag.OnDragEnd += (_, _) =>
            {
                if (timer != 0) GLib.Functions.SourceRemove(timer);
                timer = 0;
                int gap = dropGap;
                ShowLine(-1);
                if (dragging && gap >= 0) insert(gap, item);
                dragging = false;
            };
            button.AddController(drag);
        }

        /// <summary>Updates the line for a pointer at (x, y) in the button; returns the y in the list's visible part.</summary>
        private double Update(Gtk.Widget button, double x, double y)
        {
            if (!button.TranslateCoordinates(scroller, x, y, out double sx, out double sy)) { ShowLine(-1); return -1; }
            var alloc = scroller.GetWidth();
            bool inside = sx >= 0 && sx <= alloc && sy >= -AutoScrollMargin && sy <= scroller.GetHeight() + AutoScrollMargin;
            if (!inside) { ShowLine(-1); return -1; }
            int gap = GapAt(sy + scroller.GetVadjustment().GetValue());
            ShowLine(gap >= 0 && canInsert(gap) ? gap : -1);
            return sy;
        }

        private int GapAt(double y)
        {
            var first = list.GetRowAtIndex(0);
            if (first == null) return -1;
            int rowHeight = first.GetHeight();
            var below = list.GetRowAtY((int)(y + rowHeight / 2.0));
            int count = 0;
            while (list.GetRowAtIndex(count) != null) count++;
            return below?.GetIndex() ?? (y >= 0 ? count : 0);
        }

        private void AutoScroll(double viewY)
        {
            if (viewY < 0) return;
            var adjustment = scroller.GetVadjustment();
            if (viewY < AutoScrollMargin) adjustment.SetValue(adjustment.GetValue() - AutoScrollStep);
            else if (viewY > adjustment.GetPageSize() - AutoScrollMargin) adjustment.SetValue(adjustment.GetValue() + AutoScrollStep);
        }

        /// <summary>Draws the insertion line above row <paramref name="gap"/> (-1 hides it), half on each neighbouring row.</summary>
        private void ShowLine(int gap)
        {
            if (gap == dropGap) return;
            dropGap = gap;
            foreach (var row in markedRows)
            {
                row.RemoveCssClass("adedit-drop-before");
                row.RemoveCssClass("adedit-drop-after");
            }
            markedRows.Clear();
            if (gap < 0) return;
            var after = gap > 0 ? list.GetRowAtIndex(gap - 1) : null;
            var before = list.GetRowAtIndex(gap);
            if (after != null) { after.AddCssClass("adedit-drop-after"); markedRows.Add(after); }
            if (before != null) { before.AddCssClass("adedit-drop-before"); markedRows.Add(before); }
        }
    }
}
