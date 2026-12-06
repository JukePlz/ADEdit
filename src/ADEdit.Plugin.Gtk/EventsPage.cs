using System.Collections.Generic;
using System.Linq;
using ADEdit.Core;

namespace ADEdit.Plugin
{
    /// <summary>
    /// "Events" tab (experimental features only): what the save's event flags say about each mapped girlfriend quest.
    /// The Path dropdown picks the branch whose steps the Progress dropdown offers (shown only, writes nothing); Progress
    /// sets the quest to a recorded step state (experimental editing). Mirrors the WinForms EventsPage.
    /// </summary>
    internal static class EventsPage
    {
        private const int TileSize = 84;

        /// <param name="changed">Called after an edit (the hospital lot may have changed).</param>
        public static Gtk.Widget Create(EditSession session, System.Action changed)
        {
            Ui.EnsureCss();
            var page = Gtk.Box.New(Gtk.Orientation.Vertical, Ui.Gap);
            Ui.Margins(page, Ui.Gap);

            //One portrait button per girl: her portrait = wooed (portrait shown in the save), black silhouette = not; click to show her quest.
            var tiles = Gtk.Box.New(Gtk.Orientation.Horizontal, Ui.Gap);
            var buttons = new List<(Girlfriend Girl, Gtk.Button Button)>();
            var portraits = new List<(Girlfriend Girl, Gtk.Image Image)>();
            var top = Gtk.Box.New(Gtk.Orientation.Horizontal, Ui.Gap);
            top.Append(Ui.Section("Girlfriends", tiles));
            page.Append(top);
            page.Append(Ui.Hint("Experimental: what the save's event flags say about the quest. Path picks the steps Progress offers; " +
                "Progress sets the quest to the state recorded " +
                "right after that step in normal play (not yet checked in game). Only Cherrl's quest is mapped so far. Beldo: click to " +
                "switch between defeated (the game beaten, ending seen) and not defeated.", 100));
            var content = Gtk.Box.New(Gtk.Orientation.Vertical, Ui.Gap);
            content.SetVexpand(true);
            page.Append(content);

            //The path picked in the Path dropdown for the shown girl; 0 = none yet (the save's path is shown).
            int pathPick = 0;
            void ShowGirl(Girlfriend girl, bool keepPath = false)
            {
                if (!keepPath) pathPick = 0;
                foreach (var (g, b) in buttons)
                    if (g == girl) b.AddCssClass("adedit-girl-selected"); else b.RemoveCssClass("adedit-girl-selected");
                while (content.GetFirstChild() is Gtk.Widget child) content.Remove(child);
                if (girl.Quest is Quest quest)
                {
                    var st = session.QuestStatusOf(quest);
                    int path = quest.Paths.Contains(pathPick) ? pathPick : quest.PathOf(st);
                    Build(st, content, path, picked =>
                    {
                        pathPick = picked;
                        ShowGirl(girl, keepPath: true);
                    }, choice =>
                    {
                        pathPick = path;   //stay on this path after the edit
                        session.SetQuestProgress(quest, choice.Step, choice.Path);
                        foreach (var (g, image) in portraits)
                            image.SetFromPaintable(Ui.Icon(session.IsWooed(g) ? g.Icon : g.SilhouetteIcon, TileSize));
                        ShowGirl(girl, keepPath: true);
                        changed();
                    });
                }
                else content.Append(Ui.Section(girl.Name, Ui.Caption("Her quest isn't mapped yet.")));
            }
            //Portrait (or black silhouette) filling a button, the name on a band across its bottom.
            (Gtk.Button Button, Gtk.Image Image) Tile(string text, string icon)
            {
                var portrait = Gtk.Image.NewFromPaintable(Ui.Icon(icon, TileSize));
                portrait.SetPixelSize(TileSize);
                var name = Gtk.Label.New(text);
                name.AddCssClass("adedit-girl-name");
                name.SetValign(Gtk.Align.End);
                name.SetHalign(Gtk.Align.Fill);
                name.SetMarginBottom(2);
                var overlay = Gtk.Overlay.New();
                overlay.SetChild(portrait);
                overlay.AddOverlay(name);
                var button = Gtk.Button.New();
                button.SetChild(overlay);
                button.AddCssClass("adedit-girl");
                return (button, portrait);
            }
            foreach (var girl in Girlfriends.All)
            {
                var (button, portrait) = Tile(girl.Name, session.IsWooed(girl) ? girl.Icon : girl.SilhouetteIcon);
                portraits.Add((girl, portrait));
                button.OnClicked += (_, _) => ShowGirl(girl);
                buttons.Add((girl, button));
                tiles.Append(button);
            }
            //Beldo: a toggle, not a selection. Click = defeated on / off (every flag of a beaten game, at once).
            var (beldo, beldoImage) = Tile("Beldo", session.BeldoDefeated ? Beldo.Icon : Beldo.SilhouetteIcon);
            beldo.OnClicked += (_, _) =>
            {
                session.SetBeldoDefeated(!session.BeldoDefeated);
                beldoImage.SetFromPaintable(Ui.Icon(session.BeldoDefeated ? Beldo.Icon : Beldo.SilhouetteIcon, TileSize));
            };
            top.Append(Ui.Section("Beldo", beldo));
            ShowGirl(System.Linq.Enumerable.First(Girlfriends.All, g => g.Quest != null));
            return page;
        }

        private static void Build(QuestStatus st, Gtk.Box content, int path, System.Action<int> pickPath, System.Action<QuestProgressChoice> pick)
        {
            var quest = st.Quest;
            var grid = Ui.Grid();
            int row = 0;
            void Row(string caption, string value)
            {
                grid.Attach(Ui.Caption(caption), 0, row, 1, 1);
                var v = Ui.Value(value);
                v.SetSelectable(true);
                grid.Attach(v, 1, row++, 1, 1);
            }
            //Path: which branch's steps Progress offers (writes nothing).
            var paths = quest.Paths;
            var pathChoice = Gtk.DropDown.NewFromStrings(System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Select(paths, p => quest.PathNames[p])));
            pathChoice.SetHalign(Gtk.Align.Start);
            int pathAt = System.Linq.Enumerable.ToList(paths).IndexOf(path);
            if (pathAt >= 0) pathChoice.SetSelected((uint)pathAt);
            pathChoice.SetSensitive(paths.Count > 1 && quest.ProgressChoices.Count > 0);
            pathChoice.OnNotify += (_, args) =>
            {
                if (args.Pspec.GetName() != "selected") return;
                int index = (int)pathChoice.GetSelected();
                if (index < 0 || index >= paths.Count || index == pathAt) return;
                GLib.Functions.IdleAdd(GLib.Constants.PRIORITY_DEFAULT_IDLE, () => { pickPath(paths[index]); return false; });
            };
            var pathRow = Gtk.Box.New(Gtk.Orientation.Horizontal, Ui.Gap);
            pathRow.Append(pathChoice);
            string note = st.Path == 0 ? "The save hasn't chosen a path yet (decided when the herb is given)."
                : st.Path != path ? $"The save is on path {st.Path}." : "";
            if (note != "")
            {
                var noteLabel = Ui.Caption(note);
                noteLabel.AddCssClass("dim-label");
                pathRow.Append(noteLabel);
            }
            grid.Attach(Ui.Caption("Path"), 0, row, 1, 1);
            grid.Attach(pathRow, 1, row++, 1, 1);

            //Progress: the path's settable states; a last step with no state of its own (steps 3-4 between dumps), or one
            //on the other path, is shown as an extra first entry, and picking it changes nothing.
            var onPath = quest.ProgressChoicesOn(path);
            var choices = new List<QuestProgressChoice?>(onPath);
            var labels = new List<string>(System.Linq.Enumerable.Select(onPath, c => c.Label));
            int at = quest.ProgressChoiceFor(st, path);
            if (at < 0 && st.Last != null) { choices.Insert(0, null); labels.Insert(0, "As saved: " + Describe(st.Last)); at = 0; }
            var progress = Gtk.DropDown.NewFromStrings(labels.ToArray());
            progress.SetHalign(Gtk.Align.Start);
            if (at >= 0) progress.SetSelected((uint)at);
            progress.SetSensitive(onPath.Count > 0);
            progress.OnNotify += (_, args) =>
            {
                if (args.Pspec.GetName() != "selected") return;
                int index = (int)progress.GetSelected();
                if (index < 0 || index >= choices.Count || index == at || choices[index] is not QuestProgressChoice choice) return;
                //Rebuild after the dropdown's own signal handling has finished.
                GLib.Functions.IdleAdd(GLib.Constants.PRIORITY_DEFAULT_IDLE, () => { pick(choice); return false; });
            };
            grid.Attach(Ui.Caption("Progress"), 0, row, 1, 1);
            grid.Attach(progress, 1, row++, 1, 1);
            Row("Steps done", (st.Path == 0 ? $"{st.DoneCount} of {st.Tracked.Count} shared steps" : $"{st.DoneCount} of {st.Tracked.Count} steps"));
            Row("Next step", Describe(st.Next) ?? (st.Path == 0 ? "Choose a path" : "Finished"));
            content.Append(Ui.Section(quest.Girl, grid));

            var steps = Ui.Grid();
            steps.SetColumnSpacing(Ui.Gap * 2);
            row = 0;
            string[] heads = { "", "#", "Step", "Where", "Flag" };
            for (int c = 0; c < heads.Length; c++)
            {
                var h = Ui.Caption(heads[c]);
                h.AddCssClass("dim-label");
                
                steps.Attach(h, c, row, 1, 1);
            }
            //An empty last column takes the spare width, so the columns the separators span stay at their natural width.
            var filler = Ui.Caption("");
            filler.SetHexpand(true);
            steps.Attach(filler, heads.Length, 0, 1, 1);
            row++;
            var order = st.Path == 2 ? new[] { 0, 2, 1 } : new[] { 0, 1, 2 };
            foreach (int p in order)
            {
                bool other = p != 0 && st.Path != 0 && p != st.Path;
                steps.Attach(Ui.SectionSeparator(quest.PathNames[p] + (other ? " (not taken)" : "")), 0, row++, heads.Length + 1, 1);
                foreach (var s in quest.StepsOfPath(p))
                {
                    bool next = s == st.Next;
                    void Mark(string icon, int column)
                    {
                        var image = Gtk.Image.NewFromPaintable(Ui.Icon(icon));
                        image.SetPixelSize(16);
                        image.SetHalign(Gtk.Align.Start);
                        steps.Attach(image, column, row, 1, 1);
                    }
                    if (st.IsDone(s)) Mark("check", 0);
                    else if (next) Mark("next", 0);
                    var cells = new List<string> { "", s.Number.ToString(), s.Title, s.Place, s.Flag?.ToString() ?? "–" };
                    for (int c = 1; c < cells.Count; c++)
                    {
                        var l = Ui.Caption(cells[c]);
                        if (c == 1 || c == 4) { l.SetHalign(Gtk.Align.End); l.SetXalign(1); }
                        if (other) l.AddCssClass("dim-label");
                        if (next) l.AddCssClass("heading");
                        steps.Attach(l, c, row, 1, 1);
                    }
                    row++;
                }
            }
            var scroller = Gtk.ScrolledWindow.New();
            scroller.SetPolicy(Gtk.PolicyType.Never, Gtk.PolicyType.Automatic);
            scroller.SetVexpand(true);
            scroller.SetChild(steps);
            content.Append(Ui.Section("Steps", scroller));
        }

        private static string? Describe(QuestStep? s) => s == null ? null : $"{s.Number}. {s.Title} ({s.Place})";
    }
}
