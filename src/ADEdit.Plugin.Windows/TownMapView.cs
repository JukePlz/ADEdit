using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Linq;
using System.Windows.Forms;
using ADEdit.Core;

namespace ADEdit.Plugin
{
    /// <summary>
    /// The Buildings tab's town map (Core TownMap) at 4×: the drawn map, or the game's map and building pictures when
    /// "Use game icons" is on and the files exist. Every lot shows its number and name; editable lots are tinted blue,
    /// take a click (select) and, the five large vacant lots, a drag onto another to swap buildings. Mirrors the GTK
    /// TownMapView.
    /// </summary>
    internal sealed class TownMapView : Control
    {
        private const int S = TownMap.Scale, LegendHeight = 24;
        private static readonly Color EditBorder = Color.FromArgb(47, 111, 183), Gold = Color.FromArgb(255, 210, 58),
            Changed = Color.FromArgb(255, 140, 26);

        private readonly EditSession session;
        private readonly Bitmap? gameMap;
        private readonly Dictionary<byte, Bitmap?> gameTiles = new Dictionary<byte, Bitmap?>();
        private int selected = EditSession.KohHouseLot, hover = -1, pressed = -1, dropTarget = -1;
        private Point pressedAt;
        private readonly System.Diagnostics.Stopwatch shineClock = System.Diagnostics.Stopwatch.StartNew();
        private readonly Timer shineTimer = new Timer { Interval = 33 };
        private bool shining;
        private bool dragging;

        /// <summary>An editable lot was clicked.</summary>
        public event Action<int>? LotSelected;
        /// <summary>A large vacant lot was dropped onto another (from, to); the swap is allowed.</summary>
        public event Action<int, int>? LotsSwapped;

        public TownMapView(EditSession session)
        {
            this.session = session;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            Size = new Size(TownMap.Width * S, TownMap.Height * S + LegendHeight);
            Margin = new Padding(0);
            gameMap = LoadGame(TownMap.GameMapIcon, TownMap.Width, TownMap.Height);
            //Repaints the selected lot while its shine runs (and once more when it ends), only while the map is shown.
            shineTimer.Tick += (_, _) =>
            {
                if (!Visible || TownMap.Lots.FirstOrDefault(l => l.Number == selected) is not MapLot lot) return;
                bool now = TownMap.ShineStrips(shineClock.Elapsed.TotalSeconds).Count > 0;
                if (now || shining) Invalidate(Outer(lot));
                shining = now;
            };
            shineTimer.Start();
        }

        public int Selected
        {
            get => selected;
            set { selected = value; shineClock.Restart(); Invalidate(); }
        }

        /// <summary>True while the game's map is drawn (option on and TownMap.png found, 128 × 112).</summary>
        public bool GameMap => gameMap != null;

        /// <summary>A game map file at exactly <paramref name="w"/> × <paramref name="h"/>, or null (missing, other size, unreadable).</summary>
        private static Bitmap? LoadGame(string icon, int w, int h)
        {
            if (GameIcons.PathFor(icon) is not string path) return null;
            try
            {
                var bitmap = new Bitmap(new System.IO.MemoryStream(System.IO.File.ReadAllBytes(path)));
                if (bitmap.Width == w && bitmap.Height == h) return bitmap;
                bitmap.Dispose();
            }
            catch (Exception)
            {
                //not a readable image: the drawn map
            }
            return null;
        }

        private Bitmap? Tile(byte building)
        {
            if (gameMap == null || TownMap.GameTileIcon(building) is not string icon) return null;
            if (!gameTiles.TryGetValue(building, out var tile))
            {
                var (w, h) = TownMap.GameTileSize(building);
                gameTiles[building] = tile = LoadGame(icon, w, h);
            }
            return tile;
        }

        private static Rectangle Box(MapLot lot) => new Rectangle(lot.X * S, lot.Y * S, lot.Width * S, lot.Height * S);

        private MapLot? LotAt(Point p) =>
            p.Y < TownMap.Height * S ? TownMap.LotAt(p.X / S, p.Y / S) : null;

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(BackColor);
            g.InterpolationMode = InterpolationMode.NearestNeighbor;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            if (gameMap != null) g.DrawImage(gameMap, new Rectangle(0, 0, TownMap.Width * S, TownMap.Height * S));
            else
                foreach (var shape in TownMap.DrawnBase)
                {
                    using var brush = new SolidBrush(Color.FromArgb(shape.Rgb | unchecked((int)0xFF000000)));
                    g.FillRectangle(brush, shape.X * S, shape.Y * S, shape.Width * S, shape.Height * S);
                }
            if (gameMap == null)
                for (int y = 88; y <= 94; y += 2)
                {
                    using var furrow = new SolidBrush(Color.FromArgb(TownMap.Furrow | unchecked((int)0xFF000000)));
                    using var field = new SolidBrush(Color.FromArgb(TownMap.Field | unchecked((int)0xFF000000)));
                    if (y == 88) g.FillRectangle(field, 71 * S, 87 * S, 33 * S, 9 * S);
                    g.FillRectangle(furrow, 72 * S, y * S, 31 * S, S);
                }

            //Only the lots in the repainted area (the shine repaints the selected lot alone).
            foreach (var lot in TownMap.Lots.Where(l => Outer(l).IntersectsWith(e.ClipRectangle))) PaintLot(g, lot);
            foreach (var lot in TownMap.Lots.Where(l => l.Number == dropTarget))
            {
                var r = Box(lot);
                r.Inflate(2, 2);
                using var pen = new Pen(Color.White, 3) { DashStyle = DashStyle.Dash };
                g.PixelOffsetMode = PixelOffsetMode.Default;
                g.DrawRectangle(pen, r);
            }
            if (e.ClipRectangle.Bottom > TownMap.Height * S) PaintLegend(g);
        }

        private void PaintLot(Graphics g, MapLot lot)
        {
            var r = Box(lot);
            byte building = session.GetLot(lot.Number).Current;
            var tile = lot.Editable ? Tile(building) : null;
            if (tile != null)
            {
                //Same pixel grid as the map under it: the modes left by the previous lot would shift the 4x tile.
                g.InterpolationMode = InterpolationMode.NearestNeighbor;
                g.PixelOffsetMode = PixelOffsetMode.Half;
                g.DrawImage(tile, r);
            }
            g.SmoothingMode = SmoothingMode.None;
            g.PixelOffsetMode = PixelOffsetMode.Default;
            if (lot.Editable)
            {
                int alpha = lot.Number == hover ? 158 : gameMap != null ? 56 : 97;
                using var fill = new SolidBrush(Color.FromArgb(alpha, lot.Number == hover ? Color.FromArgb(150, 200, 255) : Color.FromArgb(120, 175, 235)));
                g.FillRectangle(fill, r);
                using var pen = new Pen(lot.Number == hover ? Color.FromArgb(11, 79, 156) : EditBorder, 2) { Alignment = PenAlignment.Inset };
                g.DrawRectangle(pen, r.X, r.Y, r.Width - 1, r.Height - 1);
            }
            else
            {
                if (gameMap == null)
                {
                    using var fill = new SolidBrush(Color.FromArgb(46, Color.White));
                    g.FillRectangle(fill, r);
                }
                using var pen = new Pen(Color.FromArgb(gameMap == null ? 90 : 64, 40, 40, 40));
                g.DrawRectangle(pen, r.X, r.Y, r.Width - 1, r.Height - 1);
            }

            if (lot.Number == selected) PaintSelection(g, r);

            var stage = TownMap.StageOf(lot.Number, building);
            string name = TownMap.ShortName(building);
            var iconNames = new List<string>();
            if (lot.Editable && tile == null && EditSession.BuildingIcon(building) is string icon) iconNames.Add(icon);
            if (lot.Number == TownMap.PoolLot && session.PoolOpen) iconNames.Add("medal");
            //Where each girl is found: always her portrait, wooed or not.
            if (TownMap.GirlOn(lot.Number, building) is Girlfriend girl) iconNames.Add(girl.Icon);
            var fit = TownMap.FitLabel(r.Width, r.Height, name, iconNames.Count, stage != null, (t, px, bold) => Measure(g, t, px, bold));
            var images = iconNames.Select(n => Ui.Icon(n, fit.ImageSize)).Where(i => i != null).Select(i => i!).ToList();
            PaintLabel(g, r, lot.Number, fit, images, stage);

            if (session.IsLotChanged(lot.Number)) PaintChanged(g, r.X, r.Y, 12);
        }

        /// <summary>A lot's area including the selection frame drawn just outside it.</summary>
        private static Rectangle Outer(MapLot lot)
        {
            var r = Box(lot);
            r.Inflate(3, 3);
            return r;
        }

        /// <summary>Changed lots: an orange corner tab in the top-left corner (unlike the round stage dots).</summary>
        private static void PaintChanged(Graphics g, int x, int y, int size)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var corner = new[] { new Point(x, y), new Point(x + size, y), new Point(x, y + size) };
            using var fill = new SolidBrush(Changed);
            g.FillPolygon(fill, corner);
            using var edge = new Pen(Color.FromArgb(90, 40, 0));
            g.DrawLine(edge, x + size, y, x, y + size);
            g.SmoothingMode = SmoothingMode.None;
        }

        /// <summary>
        /// The selected lot: a white frame and, every <see cref="TownMap.ShinePeriod"/> s, a shine sweeping from the
        /// bottom-right corner to the top-left one (TownMap.ShineStrips).
        /// </summary>
        private void PaintSelection(Graphics g, Rectangle r)
        {
            var state = g.Save();
            g.SetClip(r);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            double k0 = r.Right + r.Bottom, span = r.Width + r.Height;
            foreach (var (from, to, alpha) in TownMap.ShineStrips(shineClock.Elapsed.TotalSeconds))
            {
                float a = (float)(k0 - from * span), b = (float)(k0 - to * span);   //lines x + y = a and x + y = b
                float top = r.Top - 1, bottom = r.Bottom + 1;
                var band = new[] { new PointF(a - top, top), new PointF(b - top, top), new PointF(b - bottom, bottom), new PointF(a - bottom, bottom) };
                using var brush = new SolidBrush(Color.FromArgb((int)(alpha * 255), Color.White));
                g.FillPolygon(brush, band);
            }
            g.Restore(state);
            g.SmoothingMode = SmoothingMode.None;
            using var outline = new Pen(Color.FromArgb(160, 0, 0, 0));
            g.DrawRectangle(outline, r.X - 1, r.Y - 1, r.Width + 1, r.Height + 1);
            using var frame = new Pen(Color.White, 2) { Alignment = PenAlignment.Inset };
            g.DrawRectangle(frame, r.X, r.Y, r.Width - 1, r.Height - 1);
        }

        private static readonly Dictionary<(int, bool), Font> fonts = new Dictionary<(int, bool), Font>();

        private static Font FontOf(int px, bool bold)
        {
            if (!fonts.TryGetValue((px, bold), out var font))
                fonts[(px, bold)] = font = new Font("Segoe UI", px, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel);
            return font;
        }

        private static double Measure(Graphics g, string text, int px, bool bold) =>
            g.MeasureString(text, FontOf(px, bold), PointF.Empty, StringFormat.GenericTypographic).Width;

        /// <summary>The label centred in the lot: white text with a 1 px black outline, images with a dark rim, stage dots.</summary>
        private static void PaintLabel(Graphics g, Rectangle r, int lot, MapLabelFit fit, List<Image> images, (int Stage, int Count)? stage)
        {
            const int gap = 3;
            var numFont = FontOf(fit.FontSize + 1, true);
            var nameFont = FontOf(fit.FontSize, true);
            string num = lot.ToString();
            var numSize = g.MeasureString(num, numFont, PointF.Empty, StringFormat.GenericTypographic);
            int lineH = (int)Math.Ceiling(fit.FontSize * 1.15);
            var lineW = fit.Lines.Select(l => g.MeasureString(l, nameFont, PointF.Empty, StringFormat.GenericTypographic).Width).ToList();
            int img = fit.ImageSize, imgW = images.Count == 0 ? 0 : images.Count * img + (images.Count - 1) * 2;
            int pipsW = stage == null ? 0 : stage.Value.Count * 8 - 2, pipsH = stage == null ? 0 : 6;
            int nameH = fit.Lines.Count * lineH;

            float w, h;
            if (fit.Stacked)
            {
                float headW = imgW + (images.Count > 0 ? gap : 0) + numSize.Width, headH = Math.Max(img, numSize.Height);
                w = Math.Max(headW, Math.Max(lineW.DefaultIfEmpty(0).Max(), pipsW));
                h = headH + (nameH > 0 ? gap + nameH : 0) + (pipsH > 0 ? gap + pipsH : 0);
                float x0 = r.X + (r.Width - w) / 2, y0 = r.Y + (r.Height - h) / 2;
                float hx = x0 + (w - headW) / 2;
                DrawImages(g, images, hx, y0 + (headH - img) / 2, img);
                Outlined(g, num, numFont, hx + imgW + (images.Count > 0 ? gap : 0), y0 + (headH - numSize.Height) / 2);
                float y = y0 + headH + gap;
                for (int i = 0; i < fit.Lines.Count; i++, y += lineH)
                    Outlined(g, fit.Lines[i], nameFont, x0 + (w - lineW[i]) / 2, y);
                if (stage != null) DrawPips(g, x0 + (w - pipsW) / 2, y0 + headH + (nameH > 0 ? gap + nameH : 0) + gap, stage.Value);
            }
            else
            {
                float colW = Math.Max(numSize.Width, Math.Max(lineW.DefaultIfEmpty(0).Max(), pipsW));
                float colH = numSize.Height + 1 + nameH + (pipsH > 0 ? gap + pipsH : 0);
                w = imgW + gap + colW;
                h = Math.Max(img, colH);
                float x0 = r.X + (r.Width - w) / 2, y0 = r.Y + (r.Height - h) / 2;
                DrawImages(g, images, x0, y0 + (h - img) / 2, img);
                float cx = x0 + imgW + gap, y = y0 + (h - colH) / 2;
                Outlined(g, num, numFont, cx, y);
                y += numSize.Height + 1;
                for (int i = 0; i < fit.Lines.Count; i++, y += lineH) Outlined(g, fit.Lines[i], nameFont, cx, y);
                if (stage != null) DrawPips(g, cx, y + gap, stage.Value);
            }
        }

        private static void DrawImages(Graphics g, List<Image> images, float x, float y, int size)
        {
            foreach (var image in images)
            {
                int ix = (int)Math.Round(x), iy = (int)Math.Round(y);
                using (var rim = new SolidBrush(Color.FromArgb(110, 0, 0, 0)))
                    g.FillRectangle(rim, ix - 1, iy - 1, size + 2, size + 2);
                g.DrawImage(image, ix, iy, size, size);
                x += size + 2;
            }
        }

        private static void DrawPips(Graphics g, float x, float y, (int Stage, int Count) stage)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using var on = new SolidBrush(Gold);
            using var ring = new Pen(Gold);
            for (int i = 0; i < stage.Count; i++)
            {
                var r = new RectangleF(x + i * 8, y, 6, 6);
                g.FillEllipse(Brushes.Black, r.X - 1, r.Y - 1, 8, 8);
                if (i < stage.Stage) g.FillEllipse(on, r);
                else g.DrawEllipse(ring, r.X + 0.5f, r.Y + 0.5f, 5, 5);   //hollow: a gold ring on black
            }
            g.SmoothingMode = SmoothingMode.None;
        }

        private static void Outlined(Graphics g, string text, Font font, float x, float y)
        {
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            x = (float)Math.Round(x);
            y = (float)Math.Round(y);
            for (int dx = -1; dx <= 1; dx++)
                for (int dy = -1; dy <= 1; dy++)
                    if (dx != 0 || dy != 0) g.DrawString(text, font, Brushes.Black, x + dx, y + dy, StringFormat.GenericTypographic);
            g.DrawString(text, font, Brushes.White, x, y, StringFormat.GenericTypographic);
        }

        private void PaintLegend(Graphics g)
        {
            int y = TownMap.Height * S + 8, x = 0;
            g.SmoothingMode = SmoothingMode.None;
            void Key(Action<int> draw, int width, string text)
            {
                draw(x);
                x += width + 4;
                TextRenderer.DrawText(g, text, Font, new Point(x, y - 3), ForeColor);
                x += TextRenderer.MeasureText(text, Font).Width + 12;
            }
            Key(kx =>
            {
                using var fill = new SolidBrush(Color.FromArgb(128, 120, 175, 235));
                g.FillRectangle(fill, kx, y, 14, 10);
                using var pen = new Pen(EditBorder, 2) { Alignment = PenAlignment.Inset };
                g.DrawRectangle(pen, kx, y, 13, 9);
            }, 14, "Editable lot");
            Key(kx =>
            {
                g.FillRectangle(SystemBrushes.ControlLight, kx, y, 14, 10);
                g.DrawRectangle(SystemPens.ControlDark, kx, y, 13, 9);
            }, 14, "Fixed building");
            Key(kx =>
            {
                PaintChanged(g, kx, y - 1, 11);
            }, 11, "Changed");
            Key(kx =>
            {
                g.FillRectangle(Brushes.DimGray, kx, y - 1, 20, 12);
                DrawPips(g, kx + 3, y + 2, (1, 2));
            }, 20, "Stage");
            if (session.PoolOpen)
                Key(kx => { if (Ui.Icon("medal", 16) is Image m) g.DrawImage(m, kx, y - 3, 16, 16); }, 16, "Pool open");
        }

        // ---- Mouse: hover, click to select, drag a large vacant lot onto another to swap ----

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            var lot = LotAt(e.Location);
            if (pressed >= 0 && !dragging && EditSession.IsSwappableLot(pressed)
                && (Math.Abs(e.X - pressedAt.X) > SystemInformation.DragSize.Width / 2 || Math.Abs(e.Y - pressedAt.Y) > SystemInformation.DragSize.Height / 2))
                dragging = true;
            int newHover = lot != null && lot.Editable ? lot.Number : -1;
            int newDrop = dragging && lot != null && session.WhyLotsCantSwap(pressed, lot.Number) == null ? lot.Number : -1;
            if (newHover != hover || newDrop != dropTarget)
            {
                hover = newHover;
                dropTarget = newDrop;
                Invalidate();
            }
            Cursor = dragging ? (newDrop >= 0 ? Cursors.Hand : Cursors.No) : newHover >= 0 ? Cursors.Hand : Cursors.Default;
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (hover >= 0 && !dragging) { hover = -1; Invalidate(); }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            Focus();
            if (e.Button != MouseButtons.Left) return;
            var lot = LotAt(e.Location);
            pressed = lot != null && lot.Editable ? lot.Number : -1;
            pressedAt = e.Location;
            dragging = false;
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button != MouseButtons.Left || pressed < 0) return;
            int from = pressed, to = dropTarget;
            bool wasDragging = dragging;
            pressed = dropTarget = -1;
            dragging = false;
            Cursor = Cursors.Default;
            if (wasDragging)
            {
                if (to >= 0) LotsSwapped?.Invoke(from, to);
                Invalidate();
            }
            else if (LotAt(e.Location)?.Number == from)
            {
                selected = from;
                shineClock.Restart();
                Invalidate();
                LotSelected?.Invoke(from);
            }
        }

        protected override void OnMouseCaptureChanged(EventArgs e)
        {
            base.OnMouseCaptureChanged(e);
            if (!Capture && dragging) { pressed = dropTarget = -1; dragging = false; Invalidate(); }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                shineTimer.Dispose();
                gameMap?.Dispose();
                foreach (var tile in gameTiles.Values) tile?.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
