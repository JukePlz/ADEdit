using System;
using System.Collections.Generic;
using ADEdit.Core;

namespace ADEdit.Plugin
{
    /// <summary>
    /// Drag-and-drop and Alt+Up / Alt+Down reordering for a Gtk.ListBox inside a ScrolledWindow, shared by the hut and
    /// building lists. Drop a row between two others: a line shows where it goes and the rows in between shift by one
    /// (<see cref="Reorder.DropTarget"/>). Alt+Up / Alt+Down swaps the selected row with its neighbour. The list
    /// scrolls while the pointer is near its top or bottom edge.
    /// </summary>
    internal sealed class ReorderableList
    {
        private const double DragThreshold = 6, AutoScrollMargin = 30, AutoScrollStep = 12;

        private readonly Gtk.ListBox list;
        private readonly Gtk.ScrolledWindow scroller;
        private readonly Func<int> count;
        private readonly Func<int, bool> canMove;
        private readonly Action<int, int> move;
        private readonly Func<int> selected;

        private int dragFrom = -1;
        private bool dragging;
        private double dragStartY;
        private double pointerInView;   //pointer y relative to the top of the visible part of the list
        private int dropGap = -1;       //insertion line: above row dropGap (dropGap = count: below the last row)
        private readonly List<Gtk.ListBoxRow> markedRows = new List<Gtk.ListBoxRow>();
        private uint scrollTimer;
        private static bool cssLoaded;

        /// <param name="count">Rows that take part (rows past it, e.g. locked slots, are never moved or dropped on).</param>
        /// <param name="canMove">Whether a row may be moved.</param>
        /// <param name="move">Moves row <c>from</c> to <c>to</c> (insert and shift); the caller refreshes its labels.</param>
        /// <param name="selected">The selected row, for Alt+Up / Alt+Down.</param>
        public ReorderableList(Gtk.ListBox list, Gtk.ScrolledWindow scroller, Func<int> count, Func<int, bool> canMove,
            Action<int, int> move, Func<int> selected)
        {
            this.list = list;
            this.scroller = scroller;
            this.count = count;
            this.canMove = canMove;
            this.move = move;
            this.selected = selected;
            LoadCss();
            SetUpDrag();
            SetUpKeys();
        }

        private void SetUpDrag()
        {
            var drag = Gtk.GestureDrag.New();
            drag.OnDragBegin += (_, args) =>
            {
                var row = list.GetRowAtY((int)args.StartY);
                int index = row?.GetIndex() ?? -1;
                dragFrom = index >= 0 && index < count() && canMove(index) ? index : -1;
                dragStartY = args.StartY;
                dragging = false;
            };
            drag.OnDragUpdate += (_, args) =>
            {
                if (dragFrom < 0) return;
                if (!dragging)
                {
                    if (Math.Abs(args.OffsetY) < DragThreshold) return;
                    dragging = true;
                    list.SelectRow(list.GetRowAtIndex(dragFrom));   //show what is being moved
                    scrollTimer = GLib.Functions.TimeoutAdd(GLib.Constants.PRIORITY_DEFAULT, 50, () => { AutoScroll(); return true; });
                }
                pointerInView = dragStartY + args.OffsetY - scroller.GetVadjustment().GetValue();
                UpdateDropGap();
            };
            drag.OnDragEnd += (_, _) =>
            {
                int from = dragFrom;
                int? target = dragging ? Reorder.DropTarget(from, dropGap, count()) : null;
                if (target.HasValue && !canMove(target.Value)) target = null;
                dragFrom = -1;
                dragging = false;
                if (scrollTimer != 0) GLib.Functions.SourceRemove(scrollTimer);
                scrollTimer = 0;
                ShowDropLine(-1);
                if (target.HasValue) MoveAndSelect(from, target.Value);
            };
            list.AddController(drag);
        }

        private void SetUpKeys()
        {
            var keys = Gtk.EventControllerKey.New();
            //Capture phase, so the list's own Up/Down cursor bindings don't see the key first.
            keys.SetPropagationPhase(Gtk.PropagationPhase.Capture);
            keys.OnKeyPressed += (_, args) =>
            {
                if ((args.State & Gdk.ModifierType.AltMask) == 0) return false;
                int step = args.Keyval == Gdk.Constants.KEY_Up || args.Keyval == Gdk.Constants.KEY_KP_Up ? -1
                    : args.Keyval == Gdk.Constants.KEY_Down || args.Keyval == Gdk.Constants.KEY_KP_Down ? 1 : 0;
                if (step == 0) return false;
                int from = selected(), to = from + step;
                if (from >= 0 && from < count() && to >= 0 && to < count() && canMove(from) && canMove(to))
                    MoveAndSelect(from, to);   //neighbours: a move is a swap
                return true;
            };
            list.AddController(keys);
        }

        private void MoveAndSelect(int from, int to)
        {
            move(from, to);
            var row = list.GetRowAtIndex(to)!;
            list.SelectRow(row);
            row.GrabFocus();
        }

        /// <summary>The insertion gap nearest to <paramref name="y"/>: top half of row r = gap r, bottom half = gap r + 1.</summary>
        private int GapAt(double y)
        {
            int rowHeight = list.GetRowAtIndex(0)!.GetHeight();
            var below = list.GetRowAtY((int)(y + rowHeight / 2.0));
            int gap = below?.GetIndex() ?? (y >= 0 ? int.MaxValue : 0);
            return gap <= count() ? gap : count();
        }

        private void UpdateDropGap()
        {
            int gap = GapAt(pointerInView + scroller.GetVadjustment().GetValue());
            int? target = Reorder.DropTarget(dragFrom, gap, count());
            ShowDropLine(target.HasValue && canMove(target.Value) ? gap : -1);
        }

        /// <summary>Draws the insertion line above row <paramref name="gap"/> (-1 hides it), half on each neighbouring row.</summary>
        private void ShowDropLine(int gap)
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

        private void AutoScroll()
        {
            var adjustment = scroller.GetVadjustment();
            double top = adjustment.GetValue(), visible = adjustment.GetPageSize();
            if (pointerInView < AutoScrollMargin) adjustment.SetValue(top - AutoScrollStep);
            else if (pointerInView > visible - AutoScrollMargin) adjustment.SetValue(top + AutoScrollStep);
            else return;
            UpdateDropGap();
        }

        private static void LoadCss()
        {
            if (cssLoaded) return;
            cssLoaded = true;
            var display = Gdk.Display.GetDefault();
            if (display == null) return;
            var css = Gtk.CssProvider.New();
            css.LoadFromString(
                "row.adedit-drop-before { box-shadow: inset 0 2px 0 0 @accent_bg_color; }\n" +
                "row.adedit-drop-after { box-shadow: inset 0 -2px 0 0 @accent_bg_color; }\n");
            Gtk.StyleContext.AddProviderForDisplay(display, css, Gtk.Constants.STYLE_PROVIDER_PRIORITY_APPLICATION);
        }
    }
}
