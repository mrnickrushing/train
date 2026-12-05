using System;

namespace Ironhorse.Core
{
    /// <summary>
    /// How big the UI is drawn on a screen. The interface is laid out in canvas units for a 1920 x 1080 reference,
    /// leaning on the screen's height (a quarter width, three quarters height), which is what every wide phone has
    /// always had. That rule alone makes the canvas only about 1550 units wide on a 4:3 iPad, and the main boards are
    /// 1940 units wide: they ran off both sides. So the part of the canvas inside the safe area (clear of the notch,
    /// the rounded corners and the home bar) is never allowed to be narrower than <see cref="MinWidth"/> or shorter
    /// than <see cref="MinHeight"/>: on squarer screens (iPad, Android tablets, foldables, 16:9 phones) the UI is drawn
    /// smaller instead, and everything fits.
    /// </summary>
    public static class UiFit
    {
        public const double RefWidth = 1920, RefHeight = 1080;
        /// <summary>The widest board (1940) plus a small margin each side.</summary>
        public const double MinWidth = 1960;
        /// <summary>The tallest board (860, drawn 46 below the middle: 476 below it) and a margin.</summary>
        public const double MinHeight = 960;

        /// <summary>
        /// Screen pixels per canvas unit, for a screen of <paramref name="width"/> x <paramref name="height"/> pixels
        /// whose safe area is <paramref name="safeWidth"/> x <paramref name="safeHeight"/> (0: the whole screen).
        /// </summary>
        public static double Scale(double width, double height, double safeWidth = 0, double safeHeight = 0)
        {
            if (width <= 0 || height <= 0) return 1;
            if (safeWidth <= 0 || safeWidth > width) safeWidth = width;
            if (safeHeight <= 0 || safeHeight > height) safeHeight = height;
            double phone = Math.Pow(width / RefWidth, 0.25) * Math.Pow(height / RefHeight, 0.75);
            return Math.Min(phone, Math.Min(safeWidth / MinWidth, safeHeight / MinHeight));
        }
    }
}
