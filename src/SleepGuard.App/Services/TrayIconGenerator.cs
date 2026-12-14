using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using SleepGuard.Core.Models;

namespace SleepGuard.App.Services;

public static class TrayIconGenerator
{
    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool DestroyIcon(IntPtr hIcon);

    public static Icon CreateIcon(bool isGuarding, GuardMode mode, bool isLightTaskbar, ThemePalette palette)
    {
        using var bitmap = new Bitmap(32, 32);
        using var g = Graphics.FromImage(bitmap);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Color.Transparent);

        var baseColor = isLightTaskbar ? Color.FromArgb(30, 30, 30) : Color.White;
        var accentColor = Color.FromArgb(palette.AccentR, palette.AccentG, palette.AccentB);

        var shieldPoints = new[]
        {
            new PointF(16, 3),
            new PointF(27, 8),
            new PointF(25, 20),
            new PointF(16, 29),
            new PointF(7, 20),
            new PointF(5, 8)
        };

        if (mode == GuardMode.Paused)
        {
            using var dimPen = new Pen(Color.FromArgb(140, baseColor), 2.2f)
            {
                LineJoin = LineJoin.Round,
                DashStyle = DashStyle.Dot
            };
            g.DrawPolygon(dimPen, shieldPoints);
        }
        else if (isGuarding)
        {
            using var fillBrush = new SolidBrush(accentColor);
            using var borderPen = new Pen(baseColor, 1.8f) { LineJoin = LineJoin.Round };
            g.FillPolygon(fillBrush, shieldPoints);
            g.DrawPolygon(borderPen, shieldPoints);

            using var boltBrush = new SolidBrush(Color.White);
            var bolt = new[]
            {
                new PointF(17.5f, 8.5f),
                new PointF(12f, 17f),
                new PointF(16f, 17f),
                new PointF(14.5f, 23.5f),
                new PointF(20.5f, 14.5f),
                new PointF(16.5f, 14.5f)
            };
            g.FillPolygon(boltBrush, bolt);
        }
        else
        {
            using var pen = new Pen(baseColor, 2.2f) { LineJoin = LineJoin.Round };
            g.DrawPolygon(pen, shieldPoints);
        }

        var hIcon = bitmap.GetHicon();
        try
        {
            using var handleIcon = Icon.FromHandle(hIcon);
            return (Icon)handleIcon.Clone();
        }
        finally
        {
            DestroyIcon(hIcon);
        }
    }
}
