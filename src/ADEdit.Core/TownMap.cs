using System;
using System.Collections.Generic;
using System.Linq;

namespace ADEdit.Core
{
    /// <summary>A lot on the town map, in map pixels (128 × 112, the game's map; the Buildings tab draws it at 4×).</summary>
    public sealed class MapLot
    {
        public MapLot(int number, int x, int y, int width, int height)
        {
            Number = number; X = x; Y = y; Width = width; Height = height;
        }

        public int Number { get; }
        public int X { get; }
        public int Y { get; }
        public int Width { get; }
        public int Height { get; }
        public bool Editable => EditSession.EditableLots.Contains(Number);
        public bool Swappable => EditSession.IsSwappableLot(Number);
        public bool Contains(int x, int y) => x >= X && y >= Y && x < X + Width && y < Y + Height;
    }

    /// <summary>A filled rectangle of the drawn (plugin's own) town map, in map pixels, colour as 0xRRGGBB.</summary>
    public readonly struct MapShape
    {
        public MapShape(int x, int y, int width, int height, int rgb) { X = x; Y = y; Width = width; Height = height; Rgb = rgb; }
        public int X { get; }
        public int Y { get; }
        public int Width { get; }
        public int Height { get; }
        public int Rgb { get; }
    }

    /// <summary>How a lot's label fits its box: font size (px), image size (px), layout and the wrapped name.</summary>
    public sealed class MapLabelFit
    {
        public MapLabelFit(int fontSize, int imageSize, bool stacked, IReadOnlyList<string> lines)
        {
            FontSize = fontSize; ImageSize = imageSize; Stacked = stacked; Lines = lines;
        }

        /// <summary>Name font size in pixels; the lot number is one pixel bigger and bold.</summary>
        public int FontSize { get; }
        public int ImageSize { get; }
        /// <summary>True: images and number in a row, the name under them. False: images left, number and name right.</summary>
        public bool Stacked { get; }
        public IReadOnlyList<string> Lines { get; }
    }

    /// <summary>
    /// The Buildings tab's town map. Each lot is drawn at its rectangle's x, y - 16 at its building's size, as the game draws the map.
    /// </summary>
    public static class TownMap
    {
        public const int Width = 128, Height = 112, Scale = 4;
        public const int PoolLot = 3;

        /// <summary>Lots 1-32 but 6 (nothing stands there), at the standing building's size.</summary>
        public static IReadOnlyList<MapLot> Lots { get; } = new[]
        {
            new MapLot(1, 8, 8, 16, 18), new MapLot(2, 64, 12, 16, 14), new MapLot(3, 104, 8, 16, 18),
            new MapLot(4, 24, 12, 16, 14), new MapLot(5, 40, 12, 16, 14), new MapLot(7, 88, 12, 16, 14),
            new MapLot(8, 10, 28, 12, 14), new MapLot(9, 24, 28, 12, 14), new MapLot(10, 36, 28, 12, 14),
            new MapLot(11, 50, 28, 12, 14), new MapLot(12, 66, 28, 12, 14), new MapLot(13, 78, 28, 14, 14),
            new MapLot(14, 92, 28, 12, 14), new MapLot(15, 106, 28, 12, 14), new MapLot(16, 56, 48, 18, 18),
            new MapLot(17, 10, 46, 12, 8), new MapLot(18, 106, 46, 12, 8), new MapLot(19, 24, 46, 9, 7),
            new MapLot(20, 38, 46, 12, 8), new MapLot(21, 78, 46, 11, 7), new MapLot(22, 92, 46, 12, 8),
            new MapLot(23, 24, 58, 12, 8), new MapLot(24, 38, 58, 12, 8), new MapLot(25, 78, 58, 12, 8),
            new MapLot(26, 92, 58, 12, 8), new MapLot(27, 10, 70, 12, 14), new MapLot(28, 24, 70, 16, 14),
            new MapLot(29, 40, 70, 16, 14), new MapLot(30, 66, 70, 22, 14), new MapLot(31, 88, 70, 16, 14),
            new MapLot(32, 106, 70, 12, 14),
        };

        public static MapLot? LotAt(int mapX, int mapY) => Lots.FirstOrDefault(l => l.Contains(mapX, mapY));

        public const int Paper = 0x8B6A2C, Sand = 0xF3D9A4, Grass = 0x6C9A3A, Road = 0xC9C7BD, Water = 0x7FB6DC,
            Bridge = 0x7A6248, Field = 0x8F6A2E, Furrow = 0x5F4519;

        /// <summary>The drawn map under the lots (map pixels, back to front): the town's layout, not the game's art.</summary>
        public static IReadOnlyList<MapShape> DrawnBase { get; } = BuildBase();

        private static MapShape[] BuildBase()
        {
            var s = new List<MapShape>
            {
                new MapShape(0, 0, Width, Height, Paper),
                new MapShape(7, 6, 114, 100, Sand),
                new MapShape(9, 7, 110, 97, Grass),
                new MapShape(57, 66, 3, 46, Water),
            };
            foreach (var (x, y, w, h) in new[]
            {
                (62, 6, 4, 99), (10, 23, 108, 2), (10, 40, 108, 4), (10, 53, 46, 4), (71, 53, 47, 4), (22, 25, 2, 56),
                (104, 25, 2, 56), (22, 65, 33, 4), (62, 65, 44, 4), (15, 81, 52, 4), (66, 81, 52, 2),
            })
                s.Add(new MapShape(x, y, w, h, Road));
            s.Add(new MapShape(55, 65, 7, 4, Bridge));
            s.Add(new MapShape(55, 81, 7, 4, Bridge));
            return s.ToArray();
        }

        /// <summary>The lot's label text: the building's name without its bracketed part ("House (Lot 9)" → "House").</summary>
        public static string ShortName(byte building)
        {
            string name = EditSession.BuildingName(building);
            int cut = name.IndexOf(" (", StringComparison.Ordinal);
            return cut > 0 && name.EndsWith(")", StringComparison.Ordinal) ? name.Substring(0, cut) : name;
        }

        /// <summary>The girl shown on a lot (where she is mostly found): Mia only while the library stands.</summary>
        public static Girlfriend? GirlOn(int lot, byte building)
        {
            string? name = lot switch
            {
                8 => "Cherrl", 12 => "Nico", 13 => "Selfi", 24 => "Fur", 25 => "Patty", 26 => "Vivian",
                18 when building == 0x07 => "Mia",
                _ => null,
            };
            return name == null ? null : Girlfriends.All.First(g => g.Name == name);
        }

        /// <summary>Upgrade lots: the standing stage (1-based) and the number of stages, else null.</summary>
        public static (int Stage, int Count)? StageOf(int lot, byte building)
        {
            var chain = EditSession.UpgradeChain(lot);
            if (chain == null) return null;
            int i = Array.IndexOf(chain, building);
            return i < 0 ? ((int, int)?)null : (i + 1, chain.Length);
        }

        // ---- Game graphics (option "Use game icons"; files the user makes from the game) ----

        /// <summary>The game's map (128 × 112): file TownMap.png.</summary>
        public const string GameMapIcon = "townmap";

        /// <summary>The icon name of a building's map picture (file Map_&lt;name&gt;.png), or null for fixed lots.</summary>
        public static string? GameTileIcon(byte building) => GameTileFiles.Any(t => t.Building == building) ? "townmap_" + building.ToString("x2") : null;

        /// <summary>Building id → map picture file (without ".png") for every building on an editable map lot.</summary>
        public static IReadOnlyList<(byte Building, string File)> GameTileFiles { get; } = new (byte, string)[]
        {
            (0x2C, "Map_RaceCircuitNotBuilt"), (0x0A, "Map_RaceCircuit"), (0x11, "Map_Temple"), (0x12, "Map_TempleExpanded"),
            (0x01, "Map_KohsHouse1"), (0x02, "Map_KohsHouse2"), (0x03, "Map_KohsHouse3"),
            (0x04, "Map_FountainNotBuilt"), (0x05, "Map_Fountain"), (0x0F, "Map_Hospital"), (0x10, "Map_HospitalExpanded"),
            (0x07, "Map_Library"), (0x06, "Map_Casino"), (0x08, "Map_Gym"), (0x09, "Map_Arcade"), (0x0B, "Map_Theater"),
            (0x0C, "Map_BowlingAlley"),
            (0x2E, "Map_EmptyLand4"), (0x2F, "Map_EmptyLand5"), (0x31, "Map_EmptyLand7"), (0x2D, "Map_EmptyLand18"),
            (0x32, "Map_EmptyLand28"), (0x33, "Map_EmptyLand31"),
        };

        /// <summary>The size a map picture must have (the building's size on the map); other sizes are ignored.</summary>
        public static (int Width, int Height) GameTileSize(byte building) => building switch
        {
            0x2C or 0x0A => (16, 18),
            0x04 or 0x05 => (18, 18),
            0x01 or 0x02 or 0x03 => (12, 14),
            0x0F or 0x10 or 0x07 or 0x2D => (12, 8),
            _ => (16, 14),
        };

        // ---- Selection shine ----

        /// <summary>The selected lot's shine repeats every <see cref="ShinePeriod"/> s; it crosses the lot in <see cref="ShineSweep"/> s.</summary>
        public const double ShinePeriod = 2.0, ShineSweep = 1.1;

        /// <summary>
        /// The selected lot's shine at <paramref name="seconds"/> (any running clock): strips of white across the lot,
        /// each between From and To (0 = the bottom-right corner, 1 = the top-left one, measured along the diagonal) with
        /// its opacity. A bright band and a fainter one behind it sweep from bottom right to top left, then a pause.
        /// Empty while paused. The plugins draw each strip as a diagonal band clipped to the lot.
        /// </summary>
        public static IReadOnlyList<(double From, double To, double Alpha)> ShineStrips(double seconds)
        {
            double t = seconds % ShinePeriod;
            if (t < 0 || t > ShineSweep) return Array.Empty<(double, double, double)>();
            double c = -0.3 + 1.6 * (t / ShineSweep);
            static double Bump(double u, double centre, double half, double peak) =>
                Math.Abs(u - centre) >= half ? 0 : peak * (0.5 + 0.5 * Math.Cos(Math.PI * (u - centre) / half));
            const double step = 0.025;
            var strips = new List<(double, double, double)>();
            for (double u = 0; u < 1; u += step)
            {
                double mid = u + step / 2;
                double alpha = Bump(mid, c, 0.14, 0.5) + Bump(mid, c - 0.26, 0.07, 0.25);
                if (alpha >= 0.01) strips.Add((u, Math.Min(1, u + step), alpha));
            }
            return strips;
        }

        // ---- Labels ----

        /// <summary>
        /// Fits a lot's label in its <paramref name="width"/> × <paramref name="height"/> box (screen pixels): the largest
        /// font from 13 down to 7 px at which the name wraps by whole words and everything fits, either stacked (images
        /// and the lot number in a row, the name under them) or, with images, side by side (images left, number and name
        /// right). If nothing fits, the 7 px stacked layout. <paramref name="measure"/>(text, px, bold) gives a text width.
        /// </summary>
        public static MapLabelFit FitLabel(int width, int height, string name, int images, bool stages, Func<string, int, bool, double> measure)
        {
            const int pad = 3, plate = 4, gap = 3;
            int inner = width - 2 * pad - 2 * plate, innerH = height - 2 * pad - 2 * plate;
            MapLabelFit? best = null;
            for (int f = 13; f >= 7; f--)
            {
                int img = images > 0 ? Math.Max(14, Math.Min(Math.Min(28, (int)Math.Round(f * 2.1)), innerH)) : 0;
                int imgW = images > 0 ? images * img + (images - 1) * 2 : 0;
                double numW = measure("00", f + 1, true);
                int numH = f + 1, lineH = (int)Math.Ceiling(f * 1.15), stagesH = stages ? 6 + gap : 0;
                var a = Wrap(name, f, inner, measure);
                if (a != null)
                {
                    double headW = imgW + (images > 0 ? gap : 0) + numW;
                    int h = Math.Max(img, numH) + (name.Length > 0 ? gap + a.Count * lineH : 0) + stagesH;
                    best = new MapLabelFit(f, img, true, a);
                    if (headW <= inner && h <= innerH) return best;
                }
                if (images > 0)
                {
                    var b = Wrap(name, f, inner - imgW - gap, measure);
                    if (b != null && Math.Max(img, numH + (name.Length > 0 ? 1 + b.Count * lineH : 0) + stagesH) <= innerH)
                        return new MapLabelFit(f, img, false, b);
                }
            }
            return best ?? new MapLabelFit(7, images > 0 ? 14 : 0, true, new[] { name });
        }

        /// <summary>Wraps by whole words in <paramref name="width"/> px; null when a single word is wider.</summary>
        private static List<string>? Wrap(string text, int size, double width, Func<string, int, bool, double> measure)
        {
            var lines = new List<string>();
            string line = "";
            foreach (var word in text.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
            {
                if (measure(word, size, true) > width) return null;
                string joined = line.Length > 0 ? line + " " + word : word;
                if (line.Length > 0 && measure(joined, size, true) > width) { lines.Add(line); line = word; }
                else line = joined;
            }
            if (line.Length > 0) lines.Add(line);
            return lines;
        }
    }
}
