using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace ADEdit.Core
{
    /// <summary>
    /// Optional game icons (plugin option "Use game icons"): PNG files the user makes from their own copy of the game
    /// and puts in <see cref="Folder"/> (ADEdit\Icons in MemcardRex's Plugins folder). Each replaces one of the plugin's icons by name.
    /// A missing file keeps the plugin's own icon. The plugin ships no game art.
    /// </summary>
    public static class GameIcons
    {
        /// <summary>The Icons folder inside the plugin's folder (<see cref="PluginFolder.Root"/>).</summary>
        public static string Folder => Path.Combine(PluginFolder.Root, "Icons");

        /// <summary>
        /// Plugin icon (base name) → game icon file name without ".png". The game draws one sprite for a whole category
        /// where the plugin has coloured variants, so every variant of a base name uses the same file.
        /// </summary>
        public static IReadOnlyList<(string Icon, string File, string Shows)> Files { get; } = new[]
        {
            ("herb", "Herb", "Herbs, Rope, Mallet"),
            ("fruit", "Fruit", "Fruits"),
            ("seed", "Seed", "Seeds"),
            ("ball", "SpellBall", "Spell balls"),
            ("scroll", "Scroll", "Scrolls"),
            ("crystal", "Crystal", "Crystals"),
            ("bell", "Bell", "Bells"),
            ("glasses", "Glasses", "Glasses, Eye Glasses"),
            ("loupe", "Loupe", "Loupes"),
            ("sand", "Sand", "Sands"),
            ("gift", "Gift", "Cream, Hand Bag, Ring, Box"),
            ("roses", "Roses", "Roses"),
            ("duck", "Duck", "Duck"),
            ("collar_red", "RedCollar", "Red Collar"),
            ("collar_blue", "BlueCollar", "Blue Collar"),
            ("meat", "Meat", "Meat"),
            ("fruit_purple", "Balloon", "Balloon, the tower's Oleem"),
            ("kohs_head", "KohsHead", "Koh's Head (also by the player name)"),
            ("pot", "GurusPot", "Guru's Pot"),
            ("medal", "Medal", "W. Medal"),
            ("dumplings", "Dumplings", "Dumplings"),
            ("music_box", "MusicBox", "Music Box"),
            ("cloth", "Cloth", "Blue Cape, Chappie"),
            ("coin_copper", "CopperCoin", "Copper coin (and the gold field up to 150 G)"),
            ("coin_silver", "SilverCoin", "Silver coin (gold field 151-300 G)"),
            ("coin_gold", "GoldCoin", "Gold coin (gold field above 300 G)"),
            ("sword", "Sword", "Swords 1-12"),
            ("troll", "Troll", "Troll"),
            ("hammer", "Hammer", "Hammer"),
            ("bow_gun", "BowGun", "Bow Gun"),
            ("wand", "Wand", "Wands"),
            ("shield", "Shield", "Shields"),
            ("egg", "Egg", "Eggs (items and hut slots)"),
            ("monster", "Monster", "Carried monsters in the inventory"),
            ("element_fire", "ElementFire", "Fire element (spell picker, Monster box, Monster Book)"),
            ("element_water", "ElementWater", "Water element"),
            ("element_wind", "ElementWind", "Wind element"),
            ("element_tri", "ElementTri", "Three elements: HiKewne, Dark Wave"),
            ("book_complete", "Star", "Monster Book: Complete book button (the save screen's star, unused in the retail game)"),
        }.Concat(Girlfriends.All.Select(g => (g.Icon, "Girl_" + g.Name, "Events tab: " + g.Name + " once wooed")))
         .Append((NotWooedIcons, NotWooedFile, "Events tab: every girl not wooed yet and Beldo not defeated (the save screen's \"?\")"))
         .Append((Beldo.Icon, "BeldoDefeated", "Events tab: Beldo defeated"))
         .Append((TownMap.GameMapIcon, "TownMap", "Buildings tab: the town map (128 × 112 pixels exactly)"))
         .Concat(TownMap.GameTileFiles.Select(t => (TownMap.GameTileIcon(t.Building)!, t.File,
             $"Buildings tab: {EditSession.BuildingName(t.Building)} on the map ({TownMap.GameTileSize(t.Building).Width} × {TownMap.GameTileSize(t.Building).Height} pixels exactly)")))
         .ToArray();

        /// <summary>Documentation key of the shared not-wooed file: every girl's silhouette icon (&lt;girl&gt;_silhouette).</summary>
        private const string NotWooedIcons = "*_silhouette";
        private const string NotWooedFile = "Girl_NotWooed";

        private static readonly Dictionary<string, string> fileByIcon = Files.ToDictionary(f => f.Icon, f => f.File);
        private static readonly HashSet<string> silhouettes = new HashSet<string>(Girlfriends.All.Select(g => g.SilhouetteIcon).Append(Beldo.SilhouetteIcon));

        /// <summary>Plugin icon names whose variants ("sword_fire", "egg_water", ...) share the base's game icon.</summary>
        private static readonly string[] variantBases = { "sword", "wand", "shield", "crystal", "sand", "egg" };

        public const string PortraitPrefix = "portrait_";

        /// <summary>The icon name of a species' hut portrait (file Portrait_&lt;species name, letters and digits&gt;.png).</summary>
        public static string PortraitIcon(byte species) => PortraitPrefix + species;

        /// <summary>The game icon file (without ".png") that replaces plugin icon <paramref name="icon"/>, or null.</summary>
        public static string? FileFor(string icon)
        {
            if (fileByIcon.TryGetValue(icon, out var file)) return file;
            if (silhouettes.Contains(icon)) return NotWooedFile;
            if (icon.StartsWith(PortraitPrefix, StringComparison.Ordinal) && byte.TryParse(icon.Substring(PortraitPrefix.Length), out byte sp)
                && MonsterDatabase.FindSpecies(sp) is SpeciesInfo species)
                return "Portrait_" + LettersAndDigits(species.Name);
            foreach (var b in variantBases)
                if (icon.StartsWith(b + "_", StringComparison.Ordinal)) return fileByIcon[b];
            return null;
        }

        internal static string LettersAndDigits(string s)
        {
            var sb = new StringBuilder();
            foreach (char c in s) if (c < 128 && char.IsLetterOrDigit(c)) sb.Append(c);
            return sb.ToString();
        }

        /// <summary>Largest file read (bytes); anything bigger is ignored.</summary>
        public const int MaxFileSize = 1 << 20;

        private static readonly Dictionary<string, string?> found = new Dictionary<string, string?>();

        /// <summary>
        /// The game icon file for plugin icon <paramref name="icon"/> when game icons are on and the file exists (and isn't
        /// over <see cref="MaxFileSize"/>), else null. Looked up once per name; <see cref="Reset"/> forgets.
        /// </summary>
        public static string? PathFor(string icon)
        {
            if (!PluginSettings.Current.GameIcons) return null;
            lock (found)
            {
                if (found.TryGetValue(icon, out var cached)) return cached;
                string? path = null;
                try
                {
                    if (FileFor(icon) is string file)
                    {
                        var info = new FileInfo(Path.Combine(Folder, file + ".png"));
                        if (info.Exists && info.Length <= MaxFileSize) path = info.FullName;
                    }
                }
                catch (Exception)
                {
                    path = null;   //unreadable folder: the plugin's own icon
                }
                found[icon] = path;
                return path;
            }
        }

        /// <summary>Forgets the files found (after the option or the folder changed).</summary>
        public static void Reset()
        {
            lock (found) found.Clear();
        }

        /// <summary>The game's size of a hut portrait (pixels, square).</summary>
        public const int PortraitSize = 32;

        /// <summary>The game's size of an item, element or other small interface icon (pixels, square).</summary>
        public const int SmallSize = 16;

        /// <summary>
        /// The size a game icon file is drawn at, whatever the file's own size: <see cref="PortraitSize"/> for hut
        /// portraits, null for the Events tab's girl and Beldo buttons (they fill their button), <see cref="SmallSize"/>
        /// for everything else (items, elements, the icons by the player fields). Keeps a large file from blowing up the UI.
        /// </summary>
        public static int? ArtSize(string icon)
        {
            if (icon.StartsWith(PortraitPrefix, StringComparison.Ordinal)) return PortraitSize;
            if (silhouettes.Contains(icon) || icon == Beldo.Icon || Girlfriends.All.Any(g => g.Icon == icon)) return null;
            return SmallSize;
        }

        /// <summary>
        /// How to draw a <paramref name="width"/> x <paramref name="height"/> game icon file in a square spot of
        /// <paramref name="spot"/> pixels. With an <paramref name="art"/> size the icon takes the largest whole multiple of
        /// it that fits (16 in an 18 px row, 32 in a 32 px icon-only button), or the spot if that is smaller; without one
        /// (girl and Beldo buttons) the largest whole multiple of the file's size that fits, or the spot if the file is
        /// bigger. The file keeps its shape (the longer side fills the box, centred). Sharp (nearest neighbour) when the
        /// box is a whole multiple or fraction of the file's longer side, else smooth.
        /// </summary>
        public static (int Width, int Height, bool Sharp) Fit(int width, int height, int spot, int? art)
        {
            int side = Math.Max(1, Math.Max(width, height));
            spot = Math.Max(1, spot);
            int unit = art ?? side;
            int box = spot >= unit ? unit * (spot / unit) : spot;
            bool sharp = box % side == 0 || side % box == 0;
            return (Math.Max(1, (int)((long)width * box / side)), Math.Max(1, (int)((long)height * box / side)), sharp);
        }

        /// <summary>True when game icons are on and at least one hut portrait file exists (hut rows then fit 32 px).</summary>
        public static bool HasPortraits =>
            MonsterDatabase.Species.Select((_, i) => PortraitIcon((byte)(i + 1))).Any(p => PathFor(p) != null);
    }
}
