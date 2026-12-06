using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace ADEdit.Plugin
{
    /// <summary>A one-line bold label drawn as runs of text, each in its own colour (e.g. names coloured by element).</summary>
    internal sealed class ColoredTitle : Control
    {
        private const TextFormatFlags Flags = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine;
        private IReadOnlyList<(string Text, Color Color)> runs = Array.Empty<(string, Color)>();

        public ColoredTitle()
        {
            SetStyle(ControlStyles.SupportsTransparentBackColor | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint
                | ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw, true);
            BackColor = Color.Transparent;
            TabStop = false;
        }

        public void SetRuns(IReadOnlyList<(string Text, Color Color)> value)
        {
            runs = value;
            Text = string.Concat(System.Linq.Enumerable.Select(value, r => r.Text));   //for accessibility
            using (var g = CreateGraphics())
            {
                int width = TextRenderer.MeasureText(g, Text, Font, Size.Empty, Flags).Width;
                Size = new Size(width + 2, Font.Height + 2);
            }
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            //Each run starts where the text before it ends, measured as one string (adding run widths drifts, which
            //shows with one run per character in tri-elemental names).
            string before = "";
            foreach (var run in runs)
            {
                int x = before.Length == 0 ? 0 : TextRenderer.MeasureText(e.Graphics, before, Font, Size.Empty, Flags).Width;
                TextRenderer.DrawText(e.Graphics, run.Text, Font, new Point(x, 1), run.Color, Flags);
                before += run.Text;
            }
        }
    }
}
