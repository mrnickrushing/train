using System;
using Ironhorse.Core;
using NUnit.Framework;

namespace Ironhorse.Tests
{
    /// <summary>The UI must fit every screen shape: nothing may hang off the edges (an App Store review said it did).</summary>
    public class UiFitTests
    {
        // Real screens in landscape: pixels, then the pixels lost to the notch / corners at each side and to the home bar.
        static readonly (string name, int w, int h, int side, int bottom)[] Screens =
        {
            ("iPhone SE / 8", 1334, 750, 0, 0), ("iPhone 8 Plus", 1920, 1080, 0, 0), ("iPhone 13 mini", 2340, 1080, 150, 63),
            ("iPhone 15", 2556, 1179, 177, 63), ("iPhone 16 Pro Max", 2868, 1320, 186, 63), ("iPad 10.2", 2160, 1620, 0, 0),
            ("iPad mini", 2266, 1488, 0, 40), ("iPad Air 11", 2360, 1640, 0, 40), ("iPad Pro 11", 2388, 1668, 0, 40),
            ("iPad Pro 13", 2752, 2064, 0, 40), ("Android 16:9 phone", 1280, 720, 0, 0), ("Android 18:9", 2160, 1080, 0, 0),
            ("Android 20:9, punch hole", 2400, 1080, 90, 0), ("Android 21:9", 2520, 1080, 80, 0), ("Android 16:10 tablet", 1920, 1200, 0, 0),
            ("Android 5:3 tablet", 2000, 1200, 0, 0), ("Foldable, open", 2208, 1840, 0, 0), ("Square-ish", 1200, 1100, 0, 0),
            ("Ultra-wide 2.6", 2808, 1080, 100, 0),
        };

        static double Old(double w, double h) { return Math.Pow(w / 1920.0, 0.25) * Math.Pow(h / 1080.0, 0.75); }

        [Test]
        public void TheBoardsFitInsideTheSafeAreaOnEveryScreen()
        {
            foreach (var s in Screens)
            {
                double safeW = s.w - 2 * s.side, safeH = s.h - s.bottom;
                double scale = UiFit.Scale(s.w, s.h, safeW, safeH);
                Assert.GreaterOrEqual(safeW / scale, UiFit.MinWidth - 0.01, s.name + ": the 1940-wide boards must fit");
                Assert.GreaterOrEqual(safeH / scale, UiFit.MinHeight - 0.01, s.name + ": the 860-tall boards must fit");
            }
        }

        [Test]
        public void PhonesKeepTheirLook()
        {
            // Wide phones without a notch are untouched; with one the UI shrinks a few percent to clear it.
            foreach (var s in new[] { (2160, 1080), (2400, 1080), (2520, 1080) })
                Assert.AreEqual(Old(s.Item1, s.Item2), UiFit.Scale(s.Item1, s.Item2), 1e-9);
            foreach (var s in Screens)
            {
                if (s.w < s.h * 1.7) continue; // tablets and foldables shrink more, on purpose
                double scale = UiFit.Scale(s.w, s.h, s.w - 2 * s.side, s.h - s.bottom);
                Assert.LessOrEqual(scale, Old(s.w, s.h) + 1e-9, s.name);
                Assert.GreaterOrEqual(scale, Old(s.w, s.h) * 0.95, s.name + ": a phone's UI must not shrink by more than 5%");
            }
        }

        [Test]
        public void AnIPadShowsTheWholeBoard()
        {
            // 4:3: the old rule gave a canvas 1547 units wide, so a 1940-wide board lost about 200 units at each side.
            Assert.AreEqual(1547, 2160 / Old(2160, 1620), 1);
            double scale = UiFit.Scale(2160, 1620);
            Assert.AreEqual(1960, 2160 / scale, 0.01);
            Assert.AreEqual(1470, 1620 / scale, 0.01);
        }

        [Test]
        public void ANonsenseSafeAreaIsIgnored()
        {
            Assert.AreEqual(UiFit.Scale(2160, 1080), UiFit.Scale(2160, 1080, 0, 0), 1e-9);
            Assert.AreEqual(UiFit.Scale(2160, 1080), UiFit.Scale(2160, 1080, 5000, 5000), 1e-9);
            Assert.AreEqual(1, UiFit.Scale(0, 0), 1e-9);
        }
    }
}
