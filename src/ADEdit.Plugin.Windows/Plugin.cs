using System;
using System.Windows.Forms;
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
        public string getPluginName() => PluginInfo.FullName;

        public string getPluginAuthor() => PluginInfo.Author;

        public string getPluginSupportedGames() => PluginInfo.SupportedGames;

        public string[] getSupportedProductCodes() => PluginInfo.ProductCodes;

        //The Windows host doesn't call this; dialogs are shown modal to the active window instead.
        public void setWindowParent(IntPtr parentHandle)
        {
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
                MessageBox.Show(ex.Message, "This save can't be edited", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return null!;
            }

            using (var form = new EditorForm(new EditSession(save)))
            {
                form.ShowDialog(Form.ActiveForm);
                return form.Result!;
            }
        }

        public void showAboutDialog()
        {
            MessageBox.Show(PluginInfo.AboutBoxText, "About " + PluginInfo.FullName);
        }

        public void showConfigDialog()
        {
            using (var dialog = new SettingsDialog(PluginSettings.Current))
                dialog.ShowDialog(Form.ActiveForm);
        }
    }
}
