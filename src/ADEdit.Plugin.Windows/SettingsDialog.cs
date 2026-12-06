using System.Drawing;
using System.Windows.Forms;
using ADEdit.Core;

namespace ADEdit.Plugin
{
    /// <summary>The plugin's options (MemcardRex's plugin config button): experimental features and game icons.</summary>
    internal sealed class SettingsDialog : Form
    {
        public SettingsDialog(PluginSettings settings)
        {
            Text = PluginInfo.FullName + " options";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            Padding = new Padding(Ui.Gap * 2);

            var check = new CheckBox { Text = "Enable experimental features", AutoSize = true, Checked = settings.ExperimentalFeatures, Margin = new Padding(0) };
            var hint = Hint("Shows features that are still being tested. They may change, and\nwhat they write hasn't been checked in the game yet. Keep a backup.");
            var icons = new CheckBox { Text = "Use game icons", AutoSize = true, Checked = settings.GameIcons, Margin = new Padding(0) };
            var iconsHint = Hint("Shows your own game icons (PNG files) instead of the plugin's where a\nfile is present. Folder:");
            iconsHint.Margin = new Padding(18, Ui.Gap / 2, 0, 0);
            var folder = new TextBox { Text = GameIcons.Folder, ReadOnly = true, Width = 420, Margin = new Padding(18, Ui.Gap / 2, Ui.Gap, 0) };
            var open = new Button { Text = "Open folder", AutoSize = true, Margin = new Padding(0, Ui.Gap / 2 - 1, 0, 0) };
            open.Click += (_, _) =>
            {
                try
                {
                    System.IO.Directory.CreateDirectory(GameIcons.Folder);
                    System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(GameIcons.Folder) { UseShellExecute = true });
                }
                catch (System.Exception ex)
                {
                    MessageBox.Show(this, "The folder couldn't be opened: " + ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            };
            var folderRow = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0, 0, 0, Ui.Gap * 2) };
            folderRow.Controls.Add(folder);
            folderRow.Controls.Add(open);

            var ok = new Button { Text = "OK", DialogResult = DialogResult.OK, AutoSize = true, MinimumSize = new Size(80, 0) };
            var cancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, AutoSize = true, MinimumSize = new Size(80, 0) };
            var buttons = new FlowLayoutPanel { FlowDirection = FlowDirection.RightToLeft, AutoSize = true, Dock = DockStyle.Fill, Margin = new Padding(0) };
            buttons.Controls.Add(cancel);
            buttons.Controls.Add(ok);

            var layout = new TableLayoutPanel { ColumnCount = 1, AutoSize = true, Dock = DockStyle.Fill };
            layout.Controls.Add(check);
            layout.Controls.Add(hint);
            layout.Controls.Add(icons);
            layout.Controls.Add(iconsHint);
            layout.Controls.Add(folderRow);
            layout.Controls.Add(buttons);
            Controls.Add(layout);
            AcceptButton = ok;
            CancelButton = cancel;

            FormClosing += (_, e) =>
            {
                if (DialogResult != DialogResult.OK) return;
                if (check.Checked == settings.ExperimentalFeatures && icons.Checked == settings.GameIcons) return;
                settings.ExperimentalFeatures = check.Checked;
                settings.GameIcons = icons.Checked;
                Ui.ClearIconCache();
                if (!settings.Save())
                    MessageBox.Show(this, "The settings couldn't be saved to\n" + PluginSettings.DefaultPath +
                        "\nThey apply until MemcardRex is closed.", Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            };
        }

        private static Label Hint(string text) => new Label
        {
            Text = text,
            AutoSize = true,
            ForeColor = SystemColors.GrayText,
            Margin = new Padding(18, Ui.Gap / 2, 0, Ui.Gap * 2)
        };
    }
}
