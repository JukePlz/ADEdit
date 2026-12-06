namespace ADEdit.Plugin
{
    /// <summary>Metadata shared by every platform build of the plugin.</summary>
    internal static class PluginInfo
    {
        public const string Name = "ADEdit";
        public const string Version = "0.23";
        public const string Author = "JukePlz";
        public const string SupportedGames = "Azure Dreams";

        /// <summary>NTSC-U and PAL share one save layout; NTSC-J has its own (shorter monster records).</summary>
        public static readonly string[] ProductCodes = { "SLUS-00614", "SLES-01219", "SLPM-86047" };

        public const string AboutText =
            "Save editor for Azure Dreams.\n\n" +
            "Supported product codes:\n" +
            "SLUS-00614 - NTSC U/C.\nSLES-01219 - PAL.\nSLPM-86047 - NTSC J.\n\n" +
            "Edits the player, the inventory, the safe,\nthe monster hut, the buildings,\nminigame records and the monster book.\n" +
            "All other save data is left untouched.\n\n" +
            "All trademarks and copyrights are the\nproperty of their respective owners.";

        /// <summary>Shown under the author in the about box: the only place that names people and communities.</summary>
        public const string SpecialThanks =
            "Special thanks to: czaj, pro_grammar, SepticTank,\nthingstuffs, the RA community, and all of the staff,\n" +
            "users and speedrunners of the Azure Dreams\nKoh-mmunity Discord server, for their help,\n" +
            "documentation, code examples, and for keeping\nthis game alive.";

        /// <summary>The whole about box text, the same in both builds.</summary>
        public static string AboutBoxText => AboutText + "\n\nAuthor: " + Author + "\n\n" + SpecialThanks;

        public static string FullName => Name + " " + Version;
    }
}
