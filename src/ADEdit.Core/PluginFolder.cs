using System;
using System.IO;

namespace ADEdit.Core
{
    /// <summary>
    /// The plugin's own folder: ADEdit next to the plugin's DLL (in MemcardRex's Plugins folder). It holds the settings
    /// file and the Icons folder of the "Use game icons" option.
    /// </summary>
    public static class PluginFolder
    {
        /// <summary>
        /// ADEdit next to the plugin's DLL. If the DLL's location is unknown (loaded from memory), ADEdit in the Plugins
        /// folder next to the program.
        /// </summary>
        public static string Root => root ??= Path.Combine(PluginDirectory(), "ADEdit");
        private static string? root;

        private static string PluginDirectory()
        {
            try
            {
                string location = typeof(PluginFolder).Assembly.Location;
                if (!string.IsNullOrEmpty(location) && Path.GetDirectoryName(location) is string dir && dir.Length > 0) return dir;
            }
            catch (Exception)
            {
                //fall through
            }
            return Path.Combine(AppContext.BaseDirectory, "Plugins");
        }
    }
}
