using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace ADEdit.Plugin
{
    /// <summary>
    /// Small drawn icon showing where the game was saved: a tower or a cluster of village houses, with "Tower" / "Town" under
    /// it, inside a button-style box with 8 px padding. Display only: the box looks like a button but takes no clicks.
    /// </summary>
    internal sealed class LocationIcon : Panel
    {
        private readonly bool inTower;
        private const int Pad = 8;

        public LocationIcon(bool inTower)
        {
            this.inTower = inTower;
            Size = new Size(Pad * 2 + 64, Pad * 2 + 64 + 4 + 16);
            DoubleBuffered = true;
            TabStop = false;
        }

        private static void House(Graphics g, float ox, float x, float y, float w, float h, Color roof, float apex, bool door)
        {
            x += ox;
            using (var wall = new SolidBrush(Color.FromArgb(0xd9, 0xc7, 0xa3))) g.FillRectangle(wall, x, y, w, h);
            using (var brush = new SolidBrush(roof))
                g.FillPolygon(brush, new[] { new PointF(x - 3, y + 1), new PointF(x + w / 2, y - apex), new PointF(x + w + 3, y + 1) });
            if (door)
                using (var dark = new SolidBrush(Color.FromArgb(0x32, 0x26, 0x1a))) g.FillRectangle(dark, x + w / 2 - 3.5f, y + h - 11, 7, 11);
            using (var window = new SolidBrush(Color.FromArgb(0xf0, 0xd2, 0x7a))) g.FillRectangle(window, x + 3, y + 5, 6, 6);
        }

        /// <summary>The tower drawing on an s x s square at x offset ox.</summary>
        private static void DrawTower(Graphics g, float ox, float s)
        {
            float x = ox + s * 0.25f, y = s * 0.15f, w = s * 0.5f, h = s * 0.8f;
            using var stone = new SolidBrush(Color.FromArgb(115, 115, 140));
            g.FillRectangle(stone, x, y, w, h);
            for (int i = 0; i < 3; i++) g.FillRectangle(stone, x + i * w / 2.5f, y - s * 0.08f, w / 5, s * 0.08f);
            using var dark = new SolidBrush(Color.FromArgb(50, 38, 25));
            g.FillRectangle(dark, x + w * 0.35f, y + h * 0.7f, w * 0.3f, h * 0.3f);
            g.FillRectangle(dark, x + w * 0.4f, y + h * 0.25f, w * 0.2f, h * 0.15f);
        }

        /// <summary>The tower drawing alone, as a size x size image (next to the Tower trips field).</summary>
        public static Image SmallTower(int size)
        {
            var bitmap = new Bitmap(size, size);
            using var g = Graphics.FromImage(bitmap);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            DrawTower(g, 0, size);
            return bitmap;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var g = e.Graphics;
            ButtonRenderer.DrawButton(g, ClientRectangle, System.Windows.Forms.VisualStyles.PushButtonState.Normal);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            const int s = 64;
            int ox = (Width - s) / 2;
            g.TranslateTransform(0, Pad);
            if (inTower)
            {
                DrawTower(g, ox, s);
            }
            else
            {
                //A cluster of three houses: a slate-roofed house behind
                //two smaller red-roofed ones. Same shapes as the GTK icon, on the 64-unit grid.
                House(g, ox, 18, 27, 28, 24, Color.FromArgb(0x5f, 0x6e, 0x8c), 16, door: false);
                House(g, ox, 4, 43, 22, 18, Color.FromArgb(0xa4, 0x48, 0x3a), 12, door: true);
                House(g, ox, 38, 41, 22, 20, Color.FromArgb(0xa4, 0x48, 0x3a), 13, door: true);
            }
            g.ResetTransform();
            TextRenderer.DrawText(g, inTower ? "Tower" : "Town", Font, new Rectangle(0, Pad + s + 4, Width, Height - Pad * 2 - s - 4), ForeColor,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.Top);
        }
    }
}
