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
        const string Blade = "M7.3 6.8C5 5.9 4.2 3 6 0.8 8.9 0.1 11.5 1.4 12.3 3.5 10.2 3.1 8.7 4.4 8.7 6.6Z";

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
