using System.IO;

namespace ADEdit.Plugin
{
    /// <summary>The item icons embedded in the plugin DLL (assets/icons/png, rendered from the SVGs by tools/render-icons.sh).</summary>
    internal static class IconResources
    {
        /// <summary>The 64 x 64 PNG of an icon named by ItemDatabase.IconFor, or null if it isn't embedded.</summary>
        public static Stream? Open(string name) =>
            typeof(IconResources).Assembly.GetManifestResourceStream("ADEdit.Icons." + name + ".png");
    }
}
