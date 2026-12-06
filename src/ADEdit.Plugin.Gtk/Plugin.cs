using System;
using ADEdit.Core;
using ADEdit.Plugin;

//Plugin must be in the "rexPluginSystem" namespace in order to be recognised by the host.
namespace rexPluginSystem
{
    public interface rexPluginInterfaceV2
    {
        string getPluginName();
        string getPluginAuthor();
        string getPluginSupportedGames();
        string[] getSupportedProductCodes();
        byte[] editSaveData(byte[] gameSaveData, string saveProductCode);
        void showAboutDialog();
        void showConfigDialog();
        void setWindowParent(IntPtr parentHandle);
    }

    public class rexPlugin : rexPluginInterfaceV2
    {
        //Window that's hosting this plugin (set by the host before each call)
        private static Gtk.Window? parentWindow;

        public string getPluginName() => PluginInfo.FullName;

        public string getPluginAuthor() => PluginInfo.Author;

        public string getPluginSupportedGames() => PluginInfo.SupportedGames;

        public string[] getSupportedProductCodes() => PluginInfo.ProductCodes;

        //Turns the handle back into a Gtk.Window.
        public void setWindowParent(IntPtr parentHandle)
        {
            if (parentHandle == IntPtr.Zero) return;

            try
            {
                var gobjectAssembly = typeof(GObject.Object).Assembly;
                var wrapperType = gobjectAssembly.GetType("GObject.Internal.ObjectWrapper");
                var wrapMethod = wrapperType?.GetMethod("WrapHandle",
                    System.Reflection.BindingFlags.Static |
                    System.Reflection.BindingFlags.Public |
                    System.Reflection.BindingFlags.NonPublic);

                if (wrapMethod != null)
                {
                    var genericMethod = wrapMethod.MakeGenericMethod(typeof(Gtk.Window));
                    parentWindow = (Gtk.Window)genericMethod.Invoke(null, new object[] { parentHandle, false })!;
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"ADEdit: could not resolve parent window: {ex.Message}");
            }
        }

        //Buffer layout: save header (128 bytes) + 3 * 8192 bytes. Returns null when nothing should change.
        public byte[] editSaveData(byte[] gameSaveData, string saveProductCode)
        {
            AzureDreamsSave save;
            try
            {
                save = AzureDreamsSave.FromPluginData(gameSaveData, saveProductCode);
            }
            catch (FormatException ex)
            {
                ShowMessage("This save can't be edited", ex.Message);
                return null!;
            }

            var window = new EditorWindow(new EditSession(save), parentWindow);
            return window.Run()!;
        }

        public void showAboutDialog()
        {
            ShowMessage(PluginInfo.FullName, PluginInfo.AboutBoxText);
        }

        public void showConfigDialog()
        {
            var settings = PluginSettings.Current;
            var check = new Gtk.CheckButton { Label = "Enable experimental features", Active = settings.ExperimentalFeatures };
            var hint = new Gtk.Label
            {
                Label_ = "Shows features that are still being tested. They may change, and what they write hasn't been checked in the game yet. Keep a backup.",
                Wrap = true,
                MaxWidthChars = 48,
                Xalign = 0
            };
            hint.AddCssClass("dim-label");
            var icons = new Gtk.CheckButton { Label = "Use game icons", Active = settings.GameIcons };
            var iconsHint = new Gtk.Label
            {
                Label_ = "Shows your own game icons (PNG files) instead of the plugin's where a file is present. Folder:",
                Wrap = true,
                MaxWidthChars = 48,
                Xalign = 0
            };
            iconsHint.AddCssClass("dim-label");
            var folder = new Gtk.Label { Label_ = GameIcons.Folder, Selectable = true, Wrap = true, MaxWidthChars = 48, Xalign = 0 };
            var open = Gtk.Button.NewWithLabel("Open folder");
            open.SetHalign(Gtk.Align.Start);
            open.OnClicked += (_, _) =>
            {
                try
                {
                    System.IO.Directory.CreateDirectory(GameIcons.Folder);
                    Gio.AppInfoHelper.LaunchDefaultForUri(new System.Uri(GameIcons.Folder).AbsoluteUri, null);
                }
                catch (System.Exception ex)
                {
                    ShowMessage(PluginInfo.FullName, "The folder couldn't be opened: " + ex.Message);
                }
            };
            var box = Gtk.Box.New(Gtk.Orientation.Vertical, 6);
            box.Append(check);
            box.Append(hint);
            box.Append(icons);
            box.Append(iconsHint);
            box.Append(folder);
            box.Append(open);
            var dialog = new Adw.MessageDialog
            {
                Modal = true,
                Heading = PluginInfo.FullName + " options",
                TransientFor = parentWindow
            };
            dialog.SetExtraChild(box);
            dialog.AddResponse("cancel", "Cancel");
            dialog.AddResponse("ok", "OK");
            dialog.SetResponseAppearance("ok", Adw.ResponseAppearance.Suggested);
            dialog.SetDefaultResponse("ok");
            dialog.SetCloseResponse("cancel");
            dialog.OnResponse += (_, e) =>
            {
                if (e.Response == "ok" && (check.Active != settings.ExperimentalFeatures || icons.Active != settings.GameIcons))
                {
                    settings.ExperimentalFeatures = check.Active;
                    settings.GameIcons = icons.Active;
                    Ui.ClearIconCache();
                    if (!settings.Save())
                        ShowMessage(PluginInfo.FullName, "The settings couldn't be saved to " + PluginSettings.DefaultPath + ". They apply until MemcardRex is closed.");
                }
                dialog.Destroy();
            };
            dialog.Show();
        }

        private static void ShowMessage(string heading, string body)
        {
            var dialog = new Adw.MessageDialog
            {
                Modal = true,
                Heading = heading,
                Body = body,
                TransientFor = parentWindow
            };
            dialog.AddResponse("close", "Close");
            dialog.OnResponse += (_, _) => dialog.Destroy();
            dialog.Show();
        }
    }
}
