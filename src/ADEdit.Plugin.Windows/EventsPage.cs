using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using ADEdit.Core;

namespace ADEdit.Plugin
{
    /// <summary>
    /// "Events" tab (experimental features only): what the save's event flags say about each mapped girlfriend quest.
    /// The Path dropdown picks the branch whose steps the Progress dropdown offers (shown only, writes nothing); Progress
    /// sets the quest to a recorded step state (experimental editing). Mirrors the GTK EventsPage.
    /// </summary>
    internal sealed class EventsPage : TableLayoutPanel
    {
        private readonly EditSession session;
        private readonly Label pathNote = new Label { AutoSize = true, Anchor = AnchorStyles.Left, ForeColor = SystemColors.GrayText },
            progress = Value(), next = Value();
        private readonly ComboBox pathChoice = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill, Margin = new Padding(0, 2, Ui.Gap, 2),
        };
        /// <summary>The path picked in the Path dropdown for the shown girl; 0 = none yet (the save's path is shown).</summary>
        private int pathPick;
        private readonly ComboBox setProgress = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill, Margin = new Padding(0, 2, Ui.Gap, 2),
            MaxDropDownItems = 24,
        };
        private readonly Action changed;
        private Quest? shown;
        private bool updating;
        private readonly ListView steps;
        private readonly GroupBox questBox;
        private readonly System.Collections.Generic.List<PortraitButton> portraits = new System.Collections.Generic.List<PortraitButton>();

        private void ShowGirl(PortraitButton selected)
        {
            foreach (var b in portraits) b.Selected = b == selected;
            pathPick = 0;
            if (selected.Girl?.Quest is Quest quest) Show(quest);
            else
            {
                questBox.Text = selected.Text;
                shown = null;
                pathNote.Text = "Her quest isn't mapped yet.";
                progress.Text = next.Text = "";
                updating = true;
                pathChoice.Items.Clear();
                pathChoice.Enabled = false;
                setProgress.Items.Clear();
                setProgress.Enabled = false;
                updating = false;
                steps.Items.Clear();
                steps.Groups.Clear();
            }
        }

        /// <param name="changed">Called after an edit (the hospital lot may have changed).</param>
        public EventsPage(EditSession session, Action changed)
        {
            this.session = session;
            this.changed = changed;
            ColumnCount = 1;
            RowCount = 4;
            Dock = DockStyle.Fill;
            Padding = new Padding(Ui.Gap);
            ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            RowStyles.Add(new RowStyle(SizeType.AutoSize));
            RowStyles.Add(new RowStyle(SizeType.AutoSize));
            RowStyles.Add(new RowStyle(SizeType.AutoSize));
            RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            //One portrait button per girl: her portrait = wooed (portrait shown in the save), black silhouette = not; click to show her quest.
            var tiles = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0) };
            foreach (var girl in Girlfriends.All)
            {
                var button = new PortraitButton(girl.Name, girl.Icon, girl.SilhouetteIcon, session.IsWooed(girl)) { Girl = girl, Margin = new Padding(0, 0, Ui.Gap, 0) };
                button.Click += (_, _) => ShowGirl(button);
                portraits.Add(button);
                tiles.Controls.Add(button);
            }
            //Beldo: a toggle, not a selection. Click = defeated on / off (every flag of a beaten game, at once).
            var beldo = new PortraitButton("Beldo", Beldo.Icon, Beldo.SilhouetteIcon, session.BeldoDefeated) { Margin = new Padding(0) };
            beldo.Click += (_, _) =>
            {
                session.SetBeldoDefeated(!session.BeldoDefeated);
                beldo.ShowPortrait = session.BeldoDefeated;
            };
            var top = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0) };
            var girlsBox = Ui.Section("Girlfriends", tiles);
            girlsBox.Dock = DockStyle.None;
            girlsBox.Margin = new Padding(0, 0, Ui.Gap, Ui.Gap);
            var beldoTile = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0) };
            beldoTile.Controls.Add(beldo);
            var beldoBox = Ui.Section("Beldo", beldoTile);
            beldoBox.Dock = DockStyle.None;
            top.Controls.Add(girlsBox);
            top.Controls.Add(beldoBox);
            Controls.Add(top, 0, 0);
            Controls.Add(Ui.Hint("Experimental: what the save's event flags say about the quest. Path picks the steps Progress offers; " +
                "Progress sets the quest to the state recorded " +
                "right after that step in normal play (not yet checked in game). Only Cherrl's quest is mapped so far. Beldo: click to " +
                "switch between defeated (the game beaten, ending seen) and not defeated.", 860), 0, 1);

            var grid = Ui.Grid(4);
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 260));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            void Row(int row, string caption, Control value, int span = 3)
            {
                grid.Controls.Add(Ui.Caption(caption), 0, row);
                grid.Controls.Add(value, 1, row);
                grid.SetColumnSpan(value, span);
            }
            Row(0, "Path", pathChoice, 1);
            grid.Controls.Add(pathNote, 2, 0);
            grid.SetColumnSpan(pathNote, 2);
            Row(1, "Progress", setProgress, 1);
            Row(2, "Steps done", progress);
            Row(3, "Next step", next);
            pathChoice.SelectedIndexChanged += (_, _) =>
            {
                if (updating || shown == null || pathChoice.SelectedIndex < 0) return;
                pathPick = shown.Paths[pathChoice.SelectedIndex];
                Show(shown);
            };
            setProgress.SelectedIndexChanged += (_, _) =>
            {
                if (updating || shown == null || setProgress.SelectedItem is not QuestProgressChoice choice) return;
                pathPick = ShownPath(shown, session.QuestStatusOf(shown));   //stay on this path after the edit
                session.SetQuestProgress(shown, choice.Step, choice.Path);
                foreach (var b in portraits) if (b.Girl != null) b.ShowPortrait = session.IsWooed(b.Girl);
                Show(shown);
                changed();
            };
            questBox = Ui.Section("", grid);
            Controls.Add(questBox, 0, 2);

            steps = new ListView
            {
                View = View.Details,
                FullRowSelect = true,
                HeaderStyle = ColumnHeaderStyle.Nonclickable,
                MultiSelect = false,
                ShowItemToolTips = false,
            };
            steps.Columns.Add("", 26);   //done check / next-step arrow
            steps.Columns.Add("#", 32, HorizontalAlignment.Right);
            steps.Columns.Add("Step", 300);
            steps.Columns.Add("Where", 90);
            steps.Columns.Add("Flag", 60, HorizontalAlignment.Right);
            //The done check and next arrow are icons (fonts may lack the glyphs); a list view only draws images in its
            //first column, so the rows are drawn here.
            steps.OwnerDraw = true;
            steps.DrawColumnHeader += (_, e) => e.DrawDefault = true;
            steps.DrawSubItem += (_, e) =>
            {
                var item = e.Item!;
                bool selected = item.Selected;
                using (var brush = new SolidBrush(selected ? SystemColors.Highlight : item.BackColor)) e.Graphics.FillRectangle(brush, e.Bounds);
                var marks = (StepMarks)item.Tag!;
                string? icon = e.ColumnIndex != 0 ? null : marks.Done ? "check" : marks.Next ? "next" : null;
                if (icon != null && Ui.Icon(icon, 16) is Image image)
                    e.Graphics.DrawImage(image, e.Bounds.X + 4, e.Bounds.Y + (e.Bounds.Height - 16) / 2, 16, 16);
                else if (e.ColumnIndex != 0)
                {
                    var flags = TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis |
                        (steps.Columns[e.ColumnIndex].TextAlign == HorizontalAlignment.Right ? TextFormatFlags.Right : TextFormatFlags.Left);
                    var bounds = Rectangle.Inflate(e.Bounds, -4, 0);
                    TextRenderer.DrawText(e.Graphics, e.SubItem!.Text, item.Font, bounds, selected ? SystemColors.HighlightText : item.ForeColor, flags);
                }
            };
            Controls.Add(Ui.Section("Steps", steps, autoSize: false), 0, 3);

            ShowGirl(portraits.First(b => b.Girl.Quest != null));
        }

        /// <summary>The path the dropdowns show: the one picked for this girl, else the save's.</summary>
        private int ShownPath(Quest quest, QuestStatus st) => quest.Paths.Contains(pathPick) ? pathPick : quest.PathOf(st);

        private static Label Value() => new Label
        {
            AutoSize = false,
            Dock = DockStyle.Fill,
            Height = 20,
            TextAlign = ContentAlignment.MiddleLeft,
            BorderStyle = BorderStyle.FixedSingle,
            Margin = new Padding(0, 2, Ui.Gap, 2),
        };

        private void Show(Quest quest)
        {
            var st = session.QuestStatusOf(quest);
            shown = quest;
            questBox.Text = quest.Girl;
            int path = ShownPath(quest, st);
            updating = true;
            pathChoice.Items.Clear();
            foreach (int p in quest.Paths) pathChoice.Items.Add(quest.PathNames[p]);
            pathChoice.SelectedIndex = quest.Paths.ToList().IndexOf(path);
            pathChoice.Enabled = quest.Paths.Count > 1 && quest.ProgressChoices.Count > 0;
            var choices = quest.ProgressChoicesOn(path);
            setProgress.Items.Clear();
            foreach (var c in choices) setProgress.Items.Add(c);
            int at = quest.ProgressChoiceFor(st, path);
            //A last step with no state of its own (steps 3-4 between dumps), or one on the other path, is shown as is;
            //picking it changes nothing.
            if (at < 0 && st.Last != null) { setProgress.Items.Insert(0, "As saved: " + Describe(st.Last)); at = 0; }
            setProgress.SelectedIndex = at;
            setProgress.Enabled = choices.Count > 0;
            updating = false;
            pathNote.Text = st.Path == 0 ? "The save hasn't chosen a path yet (decided when the herb is given)."
                : st.Path != path ? $"The save is on path {st.Path}." : "";
            progress.Text = st.Path == 0 ? $"{st.DoneCount} of {st.Tracked.Count} shared steps" : $"{st.DoneCount} of {st.Tracked.Count} steps";
            next.Text = Describe(st.Next) ?? (st.Path == 0 ? "Choose a path" : "Finished");

            steps.BeginUpdate();
            steps.Items.Clear();
            steps.Groups.Clear();
            var order = st.Path == 2 ? new[] { 0, 2, 1 } : new[] { 0, 1, 2 };
            foreach (int p in order)
            {
                bool other = p != 0 && st.Path != 0 && p != st.Path;
                var group = new ListViewGroup(quest.PathNames[p] + (other ? " (not taken)" : ""));
                steps.Groups.Add(group);
                foreach (var s in quest.StepsOfPath(p))
                {
                    var item = new ListViewItem(new[]
                    {
                        "", s.Number.ToString(), s.Title, s.Place, s.Flag?.ToString() ?? "-"
                    }, group) { Tag = new StepMarks(st.IsDone(s), s == st.Next) };
                    if (other) item.ForeColor = SystemColors.GrayText;
                    if (s == st.Next) item.BackColor = Color.FromArgb(229, 241, 251);
                    steps.Items.Add(item);
                }
            }
            steps.EndUpdate();
        }

        /// <summary>A portrait (or its black silhouette: a girl not wooed, Beldo not defeated) filling a square button, the name on a band across
        /// its bottom; a blue frame when selected.</summary>
        private sealed class PortraitButton : Control
        {
            private const int PortraitSize = 84;
            private bool wooed;
            private bool selected;

            private readonly string icon, silhouette;

            public PortraitButton(string name, string icon, string silhouette, bool wooed)
            {
                this.icon = icon;
                this.silhouette = silhouette;
                this.wooed = wooed;
                Text = name;
                Size = new Size(92, 92);
                Cursor = Cursors.Hand;
                SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                    ControlStyles.Selectable, true);
            }

            /// <summary>The girl whose quest a click shows; null for Beldo's toggle.</summary>
            public Girlfriend? Girl { get; init; }

            public bool ShowPortrait
            {
                get => wooed;
                set { if (wooed != value) { wooed = value; Invalidate(); } }
            }

            public bool Selected
            {
                get => selected;
                set { selected = value; Invalidate(); }
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                var g = e.Graphics;
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.HighQuality;
                var tile = new Rectangle(0, 0, Width - 1, Height - 1);
                using (var back = new SolidBrush(SystemColors.Control)) g.FillRectangle(back, tile);
                //Not wooed: her black silhouette instead of the portrait.
                if (Ui.Icon(wooed ? icon : silhouette, PortraitSize) is Image portrait)
                    g.DrawImage(portrait, new Rectangle((Width - PortraitSize) / 2, (Height - PortraitSize) / 2, PortraitSize, PortraitSize));
                //The name on a dark band across the bottom of the portrait.
                using var font = new Font(Font, FontStyle.Bold);
                int band = font.Height + 2;
                var bandRect = new Rectangle(1, Height - band - 4, Width - 2, band);
                using (var shade = new SolidBrush(Color.FromArgb(160, 0, 0, 0))) g.FillRectangle(shade, bandRect);
                TextRenderer.DrawText(g, Text, font, bandRect, Color.White,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                using (var border = new Pen(selected ? SystemColors.Highlight : SystemColors.ControlDark, selected ? 3 : 1))
                {
                    var r = selected ? Rectangle.Inflate(tile, -1, -1) : tile;
                    g.DrawRectangle(border, r);
                }
                if (Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(g, Rectangle.Inflate(tile, -4, -4));
            }

            protected override void OnClick(System.EventArgs e) { Focus(); base.OnClick(e); }
            protected override void OnGotFocus(System.EventArgs e) { Invalidate(); base.OnGotFocus(e); }
            protected override void OnLostFocus(System.EventArgs e) { Invalidate(); base.OnLostFocus(e); }

            protected override void OnKeyDown(KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter) OnClick(System.EventArgs.Empty);
                base.OnKeyDown(e);
            }
        }

        private sealed record StepMarks(bool Done, bool Next);

        private static string? Describe(QuestStep? s) => s == null ? null : $"{s.Number}. {s.Title} ({s.Place})";
    }
}
