namespace ADEdit.Plugin
{
    /// <summary>
    /// Small drawn icon showing where the game was saved: a tower or a cluster of village houses, with "Tower" / "Town" under
    /// it, inside a box styled like a button (libadwaita "card") with 8 px padding. Display only: takes no clicks.
    /// </summary>
    internal static class LocationIcon
    {
        public static Gtk.Widget Create(bool inTower)
        {
            var area = Gtk.DrawingArea.New();
            area.SetContentWidth(64);
            area.SetContentHeight(64);
            area.SetDrawFunc((_, cr, width, height) =>
            {
                if (inTower) DrawTower(cr, width, height);
                else DrawVillage(cr, width, height);
            });

            var box = Gtk.Box.New(Gtk.Orientation.Vertical, 2);
            box.Append(area);
            var label = Gtk.Label.New(inTower ? "Tower" : "Town");
            box.Append(label);
            box.SetMarginTop(8);
            box.SetMarginBottom(8);
            box.SetMarginStart(8);
            box.SetMarginEnd(8);
            var card = Gtk.Box.New(Gtk.Orientation.Vertical, 0);
            card.AddCssClass("card");
            card.Append(box);
            card.SetValign(Gtk.Align.Center);
            return card;
        }

        /// <summary>The tower drawing alone at size x size pixels (next to the Tower trips field).</summary>
        public static Gtk.Widget SmallTower(int size)
        {
            var area = Gtk.DrawingArea.New();
            area.SetContentWidth(size);
            area.SetContentHeight(size);
            area.SetDrawFunc((_, cr, width, height) => DrawTower(cr, width, height));
            return area;
        }

        private static void DrawTower(Cairo.Context cr, int w, int h)
        {
            double x = w * 0.25, y = h * 0.15, tw = w * 0.5, th = h * 0.8;
            cr.SetSourceRgb(0.45, 0.45, 0.55);
            cr.Rectangle(x, y, tw, th);
            cr.Fill();
            //Battlements
            for (int i = 0; i < 3; i++)
            {
                cr.Rectangle(x + i * tw / 2.5, y - h * 0.08, tw / 5, h * 0.08);
                cr.Fill();
            }
            //Door and window
            cr.SetSourceRgb(0.2, 0.15, 0.1);
            cr.Rectangle(x + tw * 0.35, y + th * 0.7, tw * 0.3, th * 0.3);
            cr.Fill();
            cr.Rectangle(x + tw * 0.4, y + th * 0.25, tw * 0.2, th * 0.15);
            cr.Fill();
        }

        /// <summary>
        /// A cluster of three houses on a 64-unit grid: a slate-roofed
        /// house behind two smaller red-roofed ones. Same shapes as the WinForms icon.
        /// </summary>
        private static void DrawVillage(Cairo.Context cr, int w, int h)
        {
            cr.Save();
            cr.Translate((w - 64) / 2.0, (h - 64) / 2.0);
            House(cr, 18, 27, 28, 24, 0x5f6e8c, 16, door: false);
            House(cr, 4, 43, 22, 18, 0xa4483a, 12, door: true);
            House(cr, 38, 41, 22, 20, 0xa4483a, 13, door: true);
            cr.Restore();
        }

        private static void House(Cairo.Context cr, double x, double y, double w, double h, int roof, double apex, bool door)
        {
            Rgb(cr, 0xd9c7a3);
            cr.Rectangle(x, y, w, h);
            cr.Fill();
            Rgb(cr, roof);
            cr.MoveTo(x - 3, y + 1);
            cr.LineTo(x + w / 2, y - apex);
            cr.LineTo(x + w + 3, y + 1);
            cr.ClosePath();
            cr.Fill();
            if (door)
            {
                Rgb(cr, 0x32261a);
                cr.Rectangle(x + w / 2 - 3.5, y + h - 11, 7, 11);
                cr.Fill();
            }
            Rgb(cr, 0xf0d27a);
            cr.Rectangle(x + 3, y + 5, 6, 6);
            cr.Fill();
        }

        private static void Rgb(Cairo.Context cr, int rgb) =>
            cr.SetSourceRgb(((rgb >> 16) & 0xFF) / 255.0, ((rgb >> 8) & 0xFF) / 255.0, (rgb & 0xFF) / 255.0);
    }
}
