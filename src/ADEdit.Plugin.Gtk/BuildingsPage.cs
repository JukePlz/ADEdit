using System;
using System.Collections.Generic;
using System.Linq;
using ADEdit.Core;

namespace ADEdit.Plugin
{
    /// <summary>
    /// "Buildings" tab: the town map (TownMapView) with the selected lot's details on the right. Editable lots
    /// (<see cref="EditSession.EditableLots"/>) get a building dropdown (built now); Koh's house also shows the monster
    /// hut (lot 33, reached from inside the house in game). Drag a large vacant lot onto another to swap their buildings.
    /// Mirrors the WinForms BuildingsPage.
    /// </summary>
    internal sealed class BuildingsPage
    {
        private readonly EditSession session;
        private readonly Action stageChanged;
        private readonly TownMapView map;
        private readonly LotBox lotBox, hutBox;

        public Gtk.Widget Widget { get; }

        /// <param name="stageChanged">Called after Koh's house or the monster hut changed stage (safe / hut capacity).</param>
        public BuildingsPage(EditSession session, Action stageChanged)
        {
            this.session = session;
            this.stageChanged = stageChanged;
            var root = Gtk.Box.New(Gtk.Orientation.Horizontal, Ui.Gap * 2);
            Ui.Margins(root, Ui.Gap);

            var left = Gtk.Box.New(Gtk.Orientation.Vertical, Ui.Gap);
            map = new TownMapView(session);
            left.Append(map.Widget);
            var hint = Ui.Hint("Click a blue lot to edit it. Drag a large vacant lot (4, 5, 7, 28, 31) onto another to swap their buildings.", 80);
            hint.SetHalign(Gtk.Align.Start);
            left.Append(hint);
            root.Append(left);

            var right = Gtk.Box.New(Gtk.Orientation.Vertical, Ui.Gap);
            right.SetHexpand(true);
            lotBox = new LotBox(this, showSize: true);
            hutBox = new LotBox(this, showSize: false);
            right.Append(lotBox.Frame);
            right.Append(hutBox.Frame);
            root.Append(right);

            map.LotSelected += Load;
            map.LotsSwapped += (from, to) =>
            {
                session.SwapLots(from, to);
                map.Selected = to;
                Load(to);
            };
            Load(map.Selected);
            Widget = root;
        }

        /// <summary>Redraws the map and the details after another tab changed a lot (quest editing builds the hospital).</summary>
        public void RefreshAll()
        {
            map.Redraw();
            Load(map.Selected);
        }

        private void Load(int lot)
        {
            lotBox.Load(lot);
            hutBox.Frame.SetVisible(lot == EditSession.KohHouseLot);
            if (lot == EditSession.KohHouseLot) hutBox.Load(EditSession.HutLot);
        }

        private void Changed(int lot)
        {
            map.Redraw();
            if (lot == EditSession.KohHouseLot || lot == EditSession.HutLot) stageChanged();
            Load(map.Selected);
        }

        /// <summary>One lot's details: lot, size, building dropdown, ordered building, warnings.</summary>
        private sealed class LotBox
        {
            private readonly BuildingsPage page;
            private readonly Gtk.Label lotText, size, building, ordered, warning, note;
            private readonly Gtk.DropDown choice;
            private List<byte> offered = new List<byte>();
            private int current;
            private bool updating;
            public Gtk.Frame Frame { get; }

            public LotBox(BuildingsPage page, bool showSize)
            {
                this.page = page;
                var grid = Ui.Grid();
                int row = 0;
                lotText = Ui.Value();
                grid.Attach(Ui.Caption("Lot"), 0, row, 1, 1);
                grid.Attach(lotText, 1, row++, 1, 1);
                size = Ui.Value();
                if (showSize)
                {
                    grid.Attach(Ui.Caption("Size"), 0, row, 1, 1);
                    grid.Attach(size, 1, row++, 1, 1);
                }
                //Building: a dropdown on lots that can change, a plain value otherwise (same cell).
                choice = Gtk.DropDown.NewFromStrings(Array.Empty<string>());
                choice.SetSizeRequest(220, -1);
                choice.SetHalign(Gtk.Align.Start);
                building = Ui.Value();
                var cell = Gtk.Box.New(Gtk.Orientation.Horizontal, 0);
                cell.Append(choice);
                cell.Append(building);
                grid.Attach(Ui.Caption("Building"), 0, row, 1, 1);
                grid.Attach(cell, 1, row++, 1, 1);
                ordered = Ui.Value();
                grid.Attach(Ui.Caption("Ordered"), 0, row, 1, 1);
                grid.Attach(ordered, 1, row, 1, 1);
                //The notes go below the grid, so their width doesn't stretch the caption column.
                var box = Gtk.Box.New(Gtk.Orientation.Vertical, Ui.Gap);
                box.Append(grid);
                warning = Ui.Hint("", 50);
                warning.RemoveCssClass("dim-label");
                warning.AddCssClass("warning");
                box.Append(warning);
                note = Ui.Hint("", 50);
                box.Append(note);
                Frame = Ui.Section("", box);

                choice.OnNotify += (_, args) =>
                {
                    if (args.Pspec.GetName() != "selected" || updating) return;
                    int index = (int)choice.GetSelected();
                    if (index < 0 || index >= offered.Count || offered[index] == page.session.GetLot(current).Current) return;
                    byte picked = offered[index];
                    int lot = current;
                    //After the signal: replacing the dropdown's model inside its own "selected" notification crashes GTK.
                    GLib.Functions.IdleAdd(GLib.Constants.PRIORITY_DEFAULT_IDLE, () => { Pick(lot, picked); return false; });
                };
            }

            private void Pick(int lot, byte picked)
            {
                if (page.session.GetLot(lot).Current == picked) return;
                if (page.session.DowngradeLoss(lot, picked) is not string loss)
                {
                    page.session.SetLotBuilding(lot, picked);
                    page.Changed(lot);
                    return;
                }
                //Ask first; the dropdown shows the standing building until the answer is Yes.
                Load(lot);
                var dialog = new Adw.MessageDialog
                {
                    Modal = true,
                    Heading = "Downgrade?",
                    Body = $"Downgrading will delete the {loss}. Are you sure?",
                    TransientFor = choice.GetAncestor(Gtk.Window.GetGType()) as Gtk.Window,
                };
                dialog.AddResponse("no", "No");
                dialog.AddResponse("yes", "Yes");
                dialog.SetResponseAppearance("yes", Adw.ResponseAppearance.Destructive);
                dialog.SetDefaultResponse("no");
                dialog.SetCloseResponse("no");
                dialog.OnResponse += (_, e) =>
                {
                    if (e.Response == "yes" && page.session.GetLot(lot).Current != picked)
                    {
                        page.session.SetLotBuilding(lot, picked, deleteLockedSlots: true);
                        page.Changed(lot);
                    }
                    dialog.Destroy();
                };
                dialog.Show();
            }

            public void Load(int lot)
            {
                current = lot;
                var session = page.session;
                var (b, o) = session.GetLot(lot);
                Frame.SetLabel(lot == EditSession.HutLot ? "Monster Hut" : EditSession.BuildingName(b));
                lotText.SetText(lot + (EditSession.LotName(lot) is string place ? $" ({place})" : ""));
                if (TownMap.Lots.FirstOrDefault(l => l.Number == lot) is MapLot m) size.SetText($"{m.Width} × {m.Height}");
                ordered.SetText(o == 0 ? "None" : EditSession.BuildingName(o));

                var choices = session.BuildingChoices(lot);
                //Offered: the current building and every choice allowed now; refused ones (a smaller hut over a slot that can't be emptied) are explained.
                offered = choices.Where(c => c == b || session.WhyBuildingNotAllowed(lot, c) == null).ToList();
                var refused = choices.Where(c => c != b && session.WhyBuildingNotAllowed(lot, c) != null)
                    .Select(c => session.WhyBuildingNotAllowed(lot, c)!).ToList();
                updating = true;
                choice.SetModel(Gtk.StringList.New(offered.Select(EditSession.BuildingName).ToArray()));
                if (offered.IndexOf(b) is int at and >= 0) choice.SetSelected((uint)at);
                updating = false;
                choice.SetVisible(choices.Count > 0);
                building.SetVisible(choices.Count == 0);
                building.SetText($"{EditSession.BuildingName(b)} (0x{b:X2})");
                warning.SetText(string.Join("\n", refused));
                warning.SetVisible(refused.Count > 0);
                note.SetText(choices.Count == 0 ? "This lot holds an unknown value and can't be changed."
                    : "Changes are built at once; an ordered building on this lot is cancelled."
                      + (EditSession.IsSwappableLot(lot) ? "\nDrag this lot onto another large vacant lot to swap their buildings." : ""));
            }
        }
    }
}
