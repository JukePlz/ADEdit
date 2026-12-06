using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using ADEdit.Core;

namespace ADEdit.Plugin
{
    /// <summary>
    /// "Buildings" tab: the town map (TownMapView) with the selected lot's details on the right. Editable lots
    /// (<see cref="EditSession.EditableLots"/>) get a building dropdown (built now); Koh's house also shows the monster
    /// hut (lot 33, reached from inside the house in game). Drag a large vacant lot onto another to swap their buildings.
    /// Mirrors the GTK BuildingsPage.
    /// </summary>
    internal sealed class BuildingsPage : TableLayoutPanel
    {
        private readonly EditSession session;
        private readonly Action stageChanged;
        private readonly TownMapView map;
        private readonly LotBox lotBox, hutBox;

        /// <param name="stageChanged">Called after Koh's house or the monster hut changed stage (safe / hut capacity).</param>
        public BuildingsPage(EditSession session, Action stageChanged)
        {
            this.session = session;
            this.stageChanged = stageChanged;
            ColumnCount = 2;
            RowCount = 1;
            Dock = DockStyle.Fill;
            Padding = new Padding(Ui.Gap);
            ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

            var left = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, WrapContents = false, Margin = new Padding(0, 0, Ui.Gap * 2, 0) };
            map = new TownMapView(session);
            left.Controls.Add(map);
            left.Controls.Add(Ui.Hint("Click a blue lot to edit it. Drag a large vacant lot (4, 5, 7, 28, 31) onto another to swap their buildings.", TownMap.Width * TownMap.Scale));
            Controls.Add(left, 0, 0);

            var right = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, Dock = DockStyle.Fill, WrapContents = false, Margin = new Padding(0) };
            lotBox = new LotBox(this, showSize: true);
            hutBox = new LotBox(this, showSize: false);
            right.Controls.Add(lotBox.Group);
            right.Controls.Add(hutBox.Group);
            right.SizeChanged += (_, _) =>
            {
                foreach (var g in new[] { lotBox.Group, hutBox.Group }) g.Width = right.ClientSize.Width - g.Margin.Horizontal;
            };
            Controls.Add(right, 1, 0);

            map.LotSelected += Load;
            map.LotsSwapped += (from, to) =>
            {
                session.SwapLots(from, to);
                map.Selected = to;
                Load(to);
            };
            Load(map.Selected);
        }

        /// <summary>Redraws the map and the details after another tab changed a lot (quest editing builds the hospital).</summary>
        public void RefreshAll()
        {
            map.Invalidate();
            Load(map.Selected);
        }

        private void Load(int lot)
        {
            lotBox.Load(lot);
            hutBox.Group.Visible = lot == EditSession.KohHouseLot;
            if (lot == EditSession.KohHouseLot) hutBox.Load(EditSession.HutLot);
        }

        private void Changed(int lot)
        {
            map.Invalidate();
            if (lot == EditSession.KohHouseLot || lot == EditSession.HutLot) stageChanged();
            Load(map.Selected);
        }

        private sealed record Choice(byte Value)
        {
            public override string ToString() => EditSession.BuildingName(Value);
        }

        internal static string FixedNote(int lot, bool editable) =>
            !editable ? "This lot holds an unknown value and can't be changed."
            : "Changes are built at once; an ordered building on this lot is cancelled."
              + (EditSession.IsSwappableLot(lot) ? "\nDrag this lot onto another large vacant lot to swap their buildings." : "");

        /// <summary>One lot's details: lot, size, building dropdown, ordered building, warnings.</summary>
        private sealed class LotBox
        {
            private readonly BuildingsPage page;
            private readonly Label lotText, size, building, ordered, warning, note;
            private readonly ComboBox choice;
            private int current;
            private bool updating;
            public GroupBox Group { get; }

            public LotBox(BuildingsPage page, bool showSize)
            {
                this.page = page;
                var grid = Ui.Grid(2);
                int row = 0;
                lotText = Ui.Value();
                grid.Controls.Add(Ui.Caption("Lot"), 0, row);
                grid.Controls.Add(lotText, 1, row++);
                size = Ui.Value();
                if (showSize)
                {
                    grid.Controls.Add(Ui.Caption("Size"), 0, row);
                    grid.Controls.Add(size, 1, row++);
                }
                choice = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 220, Anchor = AnchorStyles.Left };
                building = Ui.Value();
                var cell = new FlowLayoutPanel { AutoSize = true, Margin = new Padding(0), WrapContents = false };
                cell.Controls.Add(choice);
                cell.Controls.Add(building);
                grid.Controls.Add(Ui.Caption("Building"), 0, row);
                grid.Controls.Add(cell, 1, row++);
                ordered = Ui.Value();
                grid.Controls.Add(Ui.Caption("Ordered"), 0, row);
                grid.Controls.Add(ordered, 1, row++);
                warning = Ui.Hint("", 320);
                warning.ForeColor = Ui.WarningText;
                warning.Margin = new Padding(0, Ui.Gap, 0, 0);
                grid.Controls.Add(warning, 0, row);
                grid.SetColumnSpan(warning, 2);
                note = Ui.Hint("", 320);
                note.Margin = new Padding(0, Ui.Gap, 0, 0);
                grid.Controls.Add(note, 0, ++row);
                grid.SetColumnSpan(note, 2);
                Group = Ui.Section("", grid);
                Group.Dock = DockStyle.None;
                Group.Width = 340;

                choice.SelectedIndexChanged += (_, _) =>
                {
                    if (updating || choice.SelectedItem is not Choice picked) return;
                    bool delete = false;
                    if (page.session.DowngradeLoss(current, picked.Value) is string loss)
                    {
                        if (MessageBox.Show(page.FindForm(), $"Downgrading will delete the {loss}. Are you sure?", "Downgrade",
                                MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
                        {
                            Load(current);   //back to the standing building
                            return;
                        }
                        delete = true;
                    }
                    page.session.SetLotBuilding(current, picked.Value, delete);
                    page.Changed(current);
                };
            }

            public void Load(int lot)
            {
                current = lot;
                var session = page.session;
                var (b, o) = session.GetLot(lot);
                Group.Text = lot == EditSession.HutLot ? "Monster Hut" : EditSession.BuildingName(b);
                lotText.Text = lot + (EditSession.LotName(lot) is string place ? $" ({place})" : "");
                if (TownMap.Lots.FirstOrDefault(l => l.Number == lot) is MapLot m) size.Text = $"{m.Width} × {m.Height}";
                ordered.Text = o == 0 ? "None" : EditSession.BuildingName(o);

                var choices = session.BuildingChoices(lot);
                //Offered: the current building and every choice allowed now; refused ones (a smaller hut over a slot that can't be emptied) are explained.
                var offered = choices.Where(c => c == b || session.WhyBuildingNotAllowed(lot, c) == null).ToList();
                var refused = choices.Where(c => c != b && session.WhyBuildingNotAllowed(lot, c) != null)
                    .Select(c => session.WhyBuildingNotAllowed(lot, c)!).ToList();
                updating = true;
                choice.Items.Clear();
                foreach (byte c in offered) choice.Items.Add(new Choice(c));
                choice.SelectedIndex = offered.IndexOf(b);
                updating = false;
                choice.Visible = choices.Count > 0;
                building.Visible = choices.Count == 0;
                building.Text = $"{EditSession.BuildingName(b)} (0x{b:X2})";
                warning.Text = string.Join("\n", refused);
                warning.Visible = refused.Count > 0;
                note.Text = FixedNote(lot, choices.Count > 0);
            }
        }
    }
}
