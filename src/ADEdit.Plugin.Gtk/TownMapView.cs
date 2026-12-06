using System;
using System.Collections.Generic;
using System.Linq;
using ADEdit.Core;

namespace ADEdit.Plugin
{
    /// <summary>
    /// The Buildings tab's town map (Core TownMap) at 4×, drawn with Cairo: the drawn map, or the game's map and building
    /// pictures when "Use game icons" is on and the files exist. Every lot shows its number and name; editable lots are
    /// tinted blue, take a click (select) and, the five large vacant lots, a drag onto another to swap buildings.
    /// Mirrors the WinForms TownMapView.
    /// </summary>
    internal sealed class TownMapView
    {
        private const int S = TownMap.Scale, LegendHeight = 24;
        private const double DragThreshold = 6;

        private readonly EditSession session;
        private readonly Gtk.DrawingArea area;
        private readonly GdkPixbuf.Pixbuf? gameMap;
        private readonly Dictionary<byte, GdkPixbuf.Pixbuf?> gameTiles = new Dictionary<byte, GdkPixbuf.Pixbuf?>();
        private readonly Dictionary<(string, int), GdkPixbuf.Pixbuf?> icons = new Dictionary<(string, int), GdkPixbuf.Pixbuf?>();
        private int selected = EditSession.KohHouseLot, hover = -1, pressed = -1, dropTarget = -1;
        private double startX, startY;
        private bool dragging, shining;
        private double lastShineDraw = -1;
        private readonly System.Diagnostics.Stopwatch shineClock = System.Diagnostics.Stopwatch.StartNew();

        public event Action<int>? LotSelected;
        public event Action<int, int>? LotsSwapped;

        public Gtk.Widget Widget => area;

        public TownMapView(EditSession session)
        {
            this.session = session;
            area = Gtk.DrawingArea.New();
            area.SetContentWidth(TownMap.Width * S);
            area.SetContentHeight(TownMap.Height * S + LegendHeight);
            area.SetHalign(Gtk.Align.Start);
            area.SetValign(Gtk.Align.Start);
            gameMap = LoadGame(TownMap.GameMapIcon, TownMap.Width, TownMap.Height);
            area.SetDrawFunc((_, cr, _, _) => Draw(cr));
            //Redraws about 30 times a second while the selected lot's shine runs, and once when it ends.
            area.AddTickCallback((_, _) =>
            {
                double now = shineClock.Elapsed.TotalSeconds;
                bool running = TownMap.ShineStrips(now).Count > 0;
                if ((running && now - lastShineDraw >= 0.033) || (shining && !running))
                {
                    lastShineDraw = now;
                    area.QueueDraw();
                }
                shining = running;
                return true;
            });

            var motion = Gtk.EventControllerMotion.New();
            motion.OnMotion += (_, args) => Moved(args.X, args.Y);
            motion.OnLeave += (_, _) => { if (hover >= 0 && !dragging) { hover = -1; area.QueueDraw(); } };
            area.AddController(motion);

            var drag = Gtk.GestureDrag.New();
            drag.OnDragBegin += (_, args) =>
            {
                var lot = LotAt(args.StartX, args.StartY);
                pressed = lot != null && lot.Editable ? lot.Number : -1;
                startX = args.StartX;
                startY = args.StartY;
                dragging = false;
            };
            drag.OnDragUpdate += (_, args) =>
            {
                if (pressed < 0) return;
                if (!dragging && EditSession.IsSwappableLot(pressed)
                    && (Math.Abs(args.OffsetX) >= DragThreshold || Math.Abs(args.OffsetY) >= DragThreshold))
                    dragging = true;
                if (dragging) Moved(startX + args.OffsetX, startY + args.OffsetY);
            };
            drag.OnDragEnd += (_, args) =>
            {
                int from = pressed, to = dropTarget;
                bool wasDragging = dragging;
                pressed = dropTarget = -1;
                dragging = false;
                if (from < 0) return;
                if (wasDragging)
                {
                    if (to >= 0) LotsSwapped?.Invoke(from, to);
                    area.QueueDraw();
                }
                else if (LotAt(startX + args.OffsetX, startY + args.OffsetY)?.Number == from)
                {
                    selected = from;
                    shineClock.Restart();
                    area.QueueDraw();
                    LotSelected?.Invoke(from);
                }
            };
            area.AddController(drag);
        }

        public int Selected
        {
            get => selected;
            set { selected = value; shineClock.Restart(); area.QueueDraw(); }
        }

        public void Redraw() => area.QueueDraw();

        private static MapLot? LotAt(double x, double y) =>
            y < TownMap.Height * S && x >= 0 && y >= 0 ? TownMap.LotAt((int)x / S, (int)y / S) : null;

        private void Moved(double x, double y)
        {
            var lot = LotAt(x, y);
            int newHover = lot != null && lot.Editable ? lot.Number : -1;
            int newDrop = dragging && lot != null && session.WhyLotsCantSwap(pressed, lot.Number) == null ? lot.Number : -1;
            if (newHover != hover || newDrop != dropTarget)
            {
                hover = newHover;
                dropTarget = newDrop;
                area.QueueDraw();
            }
            area.SetCursorFromName(dragging ? (newDrop >= 0 ? "pointer" : "not-allowed") : newHover >= 0 ? "pointer" : null);
        }

        /// <summary>A game map file at exactly <paramref name="w"/> × <paramref name="h"/>, scaled 4× without smoothing, or null.</summary>
        private static GdkPixbuf.Pixbuf? LoadGame(string icon, int w, int h)
        {
            if (GameIcons.PathFor(icon) is not string path) return null;
            try
            {
                var pixbuf = GdkPixbuf.Pixbuf.NewFromFile(path);
                if (pixbuf == null || pixbuf.GetWidth() != w || pixbuf.GetHeight() != h) return null;
                return pixbuf.ScaleSimple(w * S, h * S, GdkPixbuf.InterpType.Nearest);
            }
            catch (Exception)
            {
                return null;   //not a readable image: the drawn map
            }
        }

        private GdkPixbuf.Pixbuf? Tile(byte building)
        {
            if (gameMap == null || TownMap.GameTileIcon(building) is not string icon) return null;
            if (!gameTiles.TryGetValue(building, out var tile))
            {
                var (w, h) = TownMap.GameTileSize(building);
                gameTiles[building] = tile = LoadGame(icon, w, h);
            }
            return tile;
        }

        /// <summary>An icon (Ui.Icon: ours or the game's) as a pixbuf of <paramref name="size"/> pixels.</summary>
        private GdkPixbuf.Pixbuf? IconPixbuf(string name, int size)
        {
            if (icons.TryGetValue((name, size), out var cached)) return cached;
            GdkPixbuf.Pixbuf? result = null;
            try
            {
                if (Ui.Icon(name, size) is Gdk.Texture texture && Gdk.Functions.PixbufGetFromTexture(texture) is GdkPixbuf.Pixbuf pixbuf)
                    result = pixbuf.ScaleSimple(size, size, GameIcons.PathFor(name) != null ? GdkPixbuf.InterpType.Nearest : GdkPixbuf.InterpType.Hyper);
            }
            catch (Exception)
            {
                result = null;
            }
            icons[(name, size)] = result;
            return result;
        }

        private static void Rgb(Cairo.Context cr, int rgb, double alpha = 1) =>
            cr.SetSourceRgba(((rgb >> 16) & 255) / 255.0, ((rgb >> 8) & 255) / 255.0, (rgb & 255) / 255.0, alpha);

        private void Draw(Cairo.Context cr)
        {
            if (gameMap != null)
            {
                Gdk.Functions.CairoSetSourcePixbuf(cr, gameMap, 0, 0);
                cr.Paint();
            }
            else
            {
                foreach (var shape in TownMap.DrawnBase)
                {
                    Rgb(cr, shape.Rgb);
                    cr.Rectangle(shape.X * S, shape.Y * S, shape.Width * S, shape.Height * S);
                    cr.Fill();
                }
                Rgb(cr, TownMap.Field);
                cr.Rectangle(71 * S, 87 * S, 33 * S, 9 * S);
                cr.Fill();
                Rgb(cr, TownMap.Furrow);
                for (int y = 88; y <= 94; y += 2) cr.Rectangle(72 * S, y * S, 31 * S, S);
                cr.Fill();
            }

            foreach (var lot in TownMap.Lots) DrawLot(cr, lot);
            foreach (var lot in TownMap.Lots.Where(l => l.Number == dropTarget))
            {
                cr.SetSourceRgb(1, 1, 1);
                cr.LineWidth = 3;
                cr.SetDash(new double[] { 6, 4 }, 0);
                cr.Rectangle(lot.X * S - 1.5, lot.Y * S - 1.5, lot.Width * S + 3, lot.Height * S + 3);
                cr.Stroke();
                cr.SetDash(Array.Empty<double>(), 0);
            }
            DrawLegend(cr);
        }

        private void DrawLot(Cairo.Context cr, MapLot lot)
        {
            double x = lot.X * S, y = lot.Y * S, w = lot.Width * S, h = lot.Height * S;
            byte building = session.GetLot(lot.Number).Current;
            var tile = lot.Editable ? Tile(building) : null;
            if (tile != null)
            {
                Gdk.Functions.CairoSetSourcePixbuf(cr, tile, x, y);
                cr.Rectangle(x, y, w, h);
                cr.Fill();
            }
            if (lot.Editable)
            {
                bool hot = lot.Number == hover;
                Rgb(cr, hot ? 0x96C8FF : 0x78AFEB, hot ? 0.62 : gameMap != null ? 0.22 : 0.38);
                cr.Rectangle(x, y, w, h);
                cr.Fill();
                Rgb(cr, hot ? 0x0B4F9C : 0x2F6FB7);
                cr.LineWidth = 2;
                cr.Rectangle(x + 1, y + 1, w - 2, h - 2);
                cr.Stroke();
            }
            else
            {
                if (gameMap == null)
                {
                    cr.SetSourceRgba(1, 1, 1, 0.18);
                    cr.Rectangle(x, y, w, h);
                    cr.Fill();
                }
                cr.SetSourceRgba(0.16, 0.16, 0.16, gameMap == null ? 0.35 : 0.25);
                cr.LineWidth = 1;
                cr.Rectangle(x + 0.5, y + 0.5, w - 1, h - 1);
                cr.Stroke();
            }

            if (lot.Number == selected) DrawSelection(cr, x, y, w, h);

            var stage = TownMap.StageOf(lot.Number, building);
            var iconNames = new List<string>();
            if (lot.Editable && tile == null && EditSession.BuildingIcon(building) is string icon) iconNames.Add(icon);
            if (lot.Number == TownMap.PoolLot && session.PoolOpen) iconNames.Add("medal");
            //Where each girl is found: always her portrait, wooed or not.
            if (TownMap.GirlOn(lot.Number, building) is Girlfriend girl) iconNames.Add(girl.Icon);
            //Cached: the shine redraws the whole map many times a second.
            var key = (lot.Number, building, iconNames.Count);
            if (!fits.TryGetValue(key, out var fit))
                fits[key] = fit = TownMap.FitLabel((int)w, (int)h, TownMap.ShortName(building), iconNames.Count, stage != null,
                    (t, px, bold) => Measure(cr, t, px, bold));
            var images = iconNames.Select(n => IconPixbuf(n, fit.ImageSize)).Where(p => p != null).Select(p => p!).ToList();
            DrawLabel(cr, x, y, w, h, lot.Number, fit, images, stage);

            if (session.IsLotChanged(lot.Number)) DrawChanged(cr, x, y, 12);
        }

        private readonly Dictionary<(int, byte, int), MapLabelFit> fits = new Dictionary<(int, byte, int), MapLabelFit>();

        /// <summary>Changed lots: an orange corner tab in the top-left corner (unlike the round stage dots).</summary>
        private static void DrawChanged(Cairo.Context cr, double x, double y, double size)
        {
            cr.NewPath();
            Rgb(cr, 0xFF8C1A);
            cr.MoveTo(x, y);
            cr.LineTo(x + size, y);
            cr.LineTo(x, y + size);
            cr.ClosePath();
            cr.Fill();
            Rgb(cr, 0x5A2800);
            cr.LineWidth = 1;
            cr.MoveTo(x + size, y);
            cr.LineTo(x, y + size);
            cr.Stroke();
        }

        /// <summary>
        /// The selected lot: a white frame and, every <see cref="TownMap.ShinePeriod"/> s, a shine sweeping from the
        /// bottom-right corner to the top-left one (TownMap.ShineStrips).
        /// </summary>
        private void DrawSelection(Cairo.Context cr, double x, double y, double w, double h)
        {
            cr.Save();
            cr.Rectangle(x, y, w, h);
            cr.Clip();
            double k0 = x + w + y + h, span = w + h;
            foreach (var (from, to, alpha) in TownMap.ShineStrips(shineClock.Elapsed.TotalSeconds))
            {
                double a = k0 - from * span, b = k0 - to * span, top = y - 1, bottom = y + h + 1;   //lines x + y = a and b
                cr.SetSourceRgba(1, 1, 1, alpha);
                cr.MoveTo(a - top, top);
                cr.LineTo(b - top, top);
                cr.LineTo(b - bottom, bottom);
                cr.LineTo(a - bottom, bottom);
                cr.ClosePath();
                cr.Fill();
            }
            cr.Restore();
            cr.SetSourceRgba(0, 0, 0, 0.63);
            cr.LineWidth = 1;
            cr.Rectangle(x - 0.5, y - 0.5, w + 1, h + 1);
            cr.Stroke();
            cr.SetSourceRgb(1, 1, 1);
            cr.LineWidth = 2;
            cr.Rectangle(x + 1, y + 1, w - 2, h - 2);
            cr.Stroke();
        }

        private static void Font(Cairo.Context cr, int px, bool bold)
        {
            cr.SelectFontFace("Sans", Cairo.FontSlant.Normal, bold ? Cairo.FontWeight.Bold : Cairo.FontWeight.Normal);
            cr.SetFontSize(px);
        }

        private static double Measure(Cairo.Context cr, string text, int px, bool bold)
        {
            Font(cr, px, bold);
            cr.TextExtents(text, out var e);
            return e.XAdvance;
        }

        private static void DrawLabel(Cairo.Context cr, double bx, double by, double bw, double bh, int lot, MapLabelFit fit,
            List<GdkPixbuf.Pixbuf> images, (int Stage, int Count)? stage)
        {
            const int gap = 3;
            string num = lot.ToString();
            double numW = Measure(cr, num, fit.FontSize + 1, true), numH = fit.FontSize + 1;
            int lineH = (int)Math.Ceiling(fit.FontSize * 1.15);
            var lineW = fit.Lines.Select(l => Measure(cr, l, fit.FontSize, true)).ToList();
            int img = fit.ImageSize, imgW = images.Count == 0 ? 0 : images.Count * img + (images.Count - 1) * 2;
            int pipsW = stage == null ? 0 : stage.Value.Count * 8 - 2, pipsH = stage == null ? 0 : 6;
            int nameH = fit.Lines.Count * lineH;
            if (fit.Stacked)
            {
                double headW = imgW + (images.Count > 0 ? gap : 0) + numW, headH = Math.Max(img, numH);
                double w = Math.Max(headW, Math.Max(lineW.DefaultIfEmpty(0).Max(), pipsW));
                double h = headH + (nameH > 0 ? gap + nameH : 0) + (pipsH > 0 ? gap + pipsH : 0);
                double x0 = bx + (bw - w) / 2, y0 = by + (bh - h) / 2, hx = x0 + (w - headW) / 2;
                DrawImages(cr, images, hx, y0 + (headH - img) / 2, img);
                Outlined(cr, num, fit.FontSize + 1, hx + imgW + (images.Count > 0 ? gap : 0), y0 + (headH - numH) / 2);
                double y = y0 + headH + gap;
                for (int i = 0; i < fit.Lines.Count; i++, y += lineH) Outlined(cr, fit.Lines[i], fit.FontSize, x0 + (w - lineW[i]) / 2, y);
                if (stage != null) DrawPips(cr, x0 + (w - pipsW) / 2, y0 + headH + (nameH > 0 ? gap + nameH : 0) + gap, stage.Value);
            }
            else
            {
                double colW = Math.Max(numW, Math.Max(lineW.DefaultIfEmpty(0).Max(), pipsW));
                double colH = numH + 1 + nameH + (pipsH > 0 ? gap + pipsH : 0);
                double w = imgW + gap + colW, h = Math.Max(img, colH);
                double x0 = bx + (bw - w) / 2, y0 = by + (bh - h) / 2;
                DrawImages(cr, images, x0, y0 + (h - img) / 2, img);
                double cx = x0 + imgW + gap, y = y0 + (h - colH) / 2;
                Outlined(cr, num, fit.FontSize + 1, cx, y);
                y += numH + 1;
                for (int i = 0; i < fit.Lines.Count; i++, y += lineH) Outlined(cr, fit.Lines[i], fit.FontSize, cx, y);
                if (stage != null) DrawPips(cr, cx, y + gap, stage.Value);
            }
        }

        private static void DrawImages(Cairo.Context cr, List<GdkPixbuf.Pixbuf> images, double x, double y, int size)
        {
            foreach (var image in images)
            {
                double ix = Math.Round(x), iy = Math.Round(y);
                cr.SetSourceRgba(0, 0, 0, 0.43);
                cr.Rectangle(ix - 1, iy - 1, size + 2, size + 2);
                cr.Fill();
                Gdk.Functions.CairoSetSourcePixbuf(cr, image, ix, iy);
                cr.Rectangle(ix, iy, size, size);
                cr.Fill();
                x += size + 2;
            }
        }

        private static void DrawPips(Cairo.Context cr, double x, double y, (int Stage, int Count) stage)
        {
            for (int i = 0; i < stage.Count; i++)
            {
                double cx = x + i * 8 + 3, cy = y + 3;
                cr.SetSourceRgb(0, 0, 0);
                cr.Arc(cx, cy, 4, 0, 2 * Math.PI);
                cr.Fill();
                Rgb(cr, 0xFFD23A);
                cr.Arc(cx, cy, i < stage.Stage ? 3 : 2, 0, 2 * Math.PI);   //hollow: a thin gold ring on black
                if (i < stage.Stage) cr.Fill();
                else
                {
                    cr.LineWidth = 1;
                    cr.Stroke();
                }
            }
        }

        /// <summary>White bold text with a 1 px black outline; (x, y) is the top left of the text's line.</summary>
        private static void Outlined(Cairo.Context cr, string text, int px, double x, double y)
        {
            Font(cr, px, true);
            x = Math.Round(x);
            double baseline = Math.Round(y + px * 0.9);
            cr.SetSourceRgb(0, 0, 0);
            for (int dx = -1; dx <= 1; dx++)
                for (int dy = -1; dy <= 1; dy++)
                {
                    if (dx == 0 && dy == 0) continue;
                    cr.MoveTo(x + dx, baseline + dy);
                    cr.ShowText(text);
                }
            cr.SetSourceRgb(1, 1, 1);
            cr.MoveTo(x, baseline);
            cr.ShowText(text);
            cr.NewPath();
        }

        private void DrawLegend(Cairo.Context cr)
        {
            double y = TownMap.Height * S + 8, x = 0;
            void Key(Action<double> draw, double width, string text)
            {
                cr.NewPath();
                draw(x);
                x += width + 4;
                Font(cr, 12, false);
                cr.SetSourceRgb(0.45, 0.45, 0.45);   //readable on light and dark themes
                cr.MoveTo(x, y + 9);
                cr.ShowText(text);
                cr.TextExtents(text, out var e);
                x += e.XAdvance + 12;
            }
            Key(kx =>
            {
                Rgb(cr, 0x78AFEB, 0.5);
                cr.Rectangle(kx, y, 14, 10);
                cr.Fill();
                Rgb(cr, 0x2F6FB7);
                cr.LineWidth = 2;
                cr.Rectangle(kx + 1, y + 1, 12, 8);
                cr.Stroke();
            }, 14, "Editable lot");
            Key(kx =>
            {
                cr.SetSourceRgb(0.91, 0.91, 0.91);
                cr.Rectangle(kx, y, 14, 10);
                cr.Fill();
                cr.SetSourceRgb(0.55, 0.55, 0.55);
                cr.LineWidth = 1;
                cr.Rectangle(kx + 0.5, y + 0.5, 13, 9);
                cr.Stroke();
            }, 14, "Fixed building");
            Key(kx =>
            {
                DrawChanged(cr, kx, y - 1, 11);
            }, 11, "Changed");
            Key(kx =>
            {
                cr.SetSourceRgb(0.4, 0.4, 0.4);
                cr.Rectangle(kx, y - 1, 20, 12);
                cr.Fill();
                DrawPips(cr, kx + 3, y + 2, (1, 2));
            }, 20, "Stage");
            if (session.PoolOpen)
                Key(kx =>
                {
                    if (IconPixbuf("medal", 16) is GdkPixbuf.Pixbuf m)
                    {
                        Gdk.Functions.CairoSetSourcePixbuf(cr, m, kx, y - 3);
                        cr.Rectangle(kx, y - 3, 16, 16);
                        cr.Fill();
                    }
                }, 16, "Pool open");
        }
    }
}
