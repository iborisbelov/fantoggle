using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace FanToggle
{
    /// <summary>Draws the tray icon on a 16 x 16 grid: a fan in the colour of the mode.</summary>
    static class TrayIcon
    {
        const string Blade = "M7.75 6.35C5.9 5.75 4.55 4.45 4.75 2.75 4.95 1.15 6.6 0.55 8.3 0.75 10.2 0.97 11.85 1.95 11.95 3.05 12.02 3.85 11.1 3.85 10.3 4.1 9.3 4.4 8.95 5.1 8.85 5.85 8.78 6.35 8.35 6.55 7.75 6.35Z";

        static Color ColorOf(PowerMode mode, bool dark)
        {
            string c = mode == PowerMode.Eco ? (dark ? "#5FD08A" : "#1F8A4C")
                : mode == PowerMode.Performance ? (dark ? "#FF7A5C" : "#CF3A1E")
                : (dark ? "#63B7F5" : "#1767B8");
            return (Color)ColorConverter.ConvertFromString(c);
        }

        public static DrawingVisual Draw(PowerMode mode, bool dark, double size)
        {
            Brush brush = new SolidColorBrush(ColorOf(mode, dark));
            Geometry blade = Geometry.Parse(Blade);
            DrawingVisual v = new DrawingVisual();
            using (DrawingContext dc = v.RenderOpen())
            {
                dc.PushTransform(new ScaleTransform(size / 16, size / 16));
                for (int angle = 0; angle < 360; angle += 90)
                {
                    dc.PushTransform(new RotateTransform(angle, 8, 8));
                    dc.DrawGeometry(brush, null, blade);
                    dc.Pop();
                }
            }
            return v;
        }

        /// <summary>The whole fan as one shape, for the setup window.</summary>
        public static Geometry Fan()
        {
            GeometryGroup fan = new GeometryGroup { FillRule = FillRule.Nonzero };
            for (int angle = 0; angle < 360; angle += 90)
            {
                Geometry blade = Geometry.Parse(Blade).Clone();
                blade.Transform = new RotateTransform(angle, 8, 8);
                fan.Children.Add(blade);
            }
            return fan;
        }

        public static BitmapSource Render(PowerMode mode, bool dark, int size)
        {
            RenderTargetBitmap b = new RenderTargetBitmap(size, size, 96, 96, PixelFormats.Pbgra32);
            b.Render(Draw(mode, dark, size));
            return b;
        }

        public static System.Drawing.Icon Make(PowerMode mode, bool dark, int size)
        {
            BitmapSource source = new FormatConvertedBitmap(Render(mode, dark, size), PixelFormats.Bgra32, null, 0);
            using (System.Drawing.Bitmap bitmap = new System.Drawing.Bitmap(size, size, System.Drawing.Imaging.PixelFormat.Format32bppArgb))
            {
                System.Drawing.Imaging.BitmapData bits = bitmap.LockBits(new System.Drawing.Rectangle(0, 0, size, size),
                    System.Drawing.Imaging.ImageLockMode.WriteOnly, bitmap.PixelFormat);
                source.CopyPixels(Int32Rect.Empty, bits.Scan0, bits.Stride * size, bits.Stride);
                bitmap.UnlockBits(bits);
                IntPtr handle = bitmap.GetHicon();
                try { return (System.Drawing.Icon)System.Drawing.Icon.FromHandle(handle).Clone(); }
                finally { DestroyIcon(handle); }
            }
        }

        [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr icon);
    }
}
