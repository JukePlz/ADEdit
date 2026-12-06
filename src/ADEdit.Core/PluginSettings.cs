using System;
using System.Collections.Generic;
using System.IO;

namespace ADEdit.Core
{
    /// <summary>
    /// The plugin's own options, kept between runs in a small text file (one "key=value" per line): settings.ini in the
    /// plugin's folder (<see cref="PluginFolder.Root"/>, ADEdit next to the plugin's DLL).
    /// A missing or unreadable file means the defaults; unknown lines are kept when saving.
    /// </summary>
    public sealed class PluginSettings
    {
        public const string ExperimentalKey = "experimental";
        public const string GameIconsKey = "gameicons";

        private readonly Dictionary<string, string> values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private readonly List<string> order = new List<string>();

        /// <summary>Shows unfinished features (off by default).</summary>
        public bool ExperimentalFeatures
        {
            get => values.TryGetValue(ExperimentalKey, out var v) && v.Trim() == "1";
            set => Set(ExperimentalKey, value ? "1" : "0");
        }

        /// <summary>Use the game icons in <see cref="Core.GameIcons.Folder"/> where present (off by default).</summary>
        public bool GameIcons
        {
            get => values.TryGetValue(GameIconsKey, out var v) && v.Trim() == "1";
            set => Set(GameIconsKey, value ? "1" : "0");
        }

        public static string DefaultPath =>
            Path.Combine(PluginFolder.Root, "settings.ini");

        /// <summary>The settings of this run, read once from <see cref="DefaultPath"/>.</summary>
        public static PluginSettings Current => current ??= Load(DefaultPath);
        private static PluginSettings? current;

        public static PluginSettings Load(string path)
        {
            var s = new PluginSettings();
            try
            {
                if (!File.Exists(path)) return s;
                foreach (var line in File.ReadAllLines(path))
                {
                    int eq = line.IndexOf('=');
                    if (eq <= 0) continue;
                    s.Set(line.Substring(0, eq).Trim(), line.Substring(eq + 1).Trim());
                }
            }
            catch (Exception)
            {
                //Unreadable settings are the defaults; the plugin must still open.
            }
            return s;
        }

        /// <summary>Writes the file; false if it can't be written (the setting then lasts for this run only).</summary>
        public bool Save(string path)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                var lines = new List<string>();
                foreach (var key in order) lines.Add(key + "=" + values[key]);
                File.WriteAllLines(path, lines);
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        public bool Save() => Save(DefaultPath);

        private void Set(string key, string value)
        {
            if (!values.ContainsKey(key)) order.Add(key);
            values[key] = value;
        }
    }
}
