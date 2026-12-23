// Hallow Overlay 1.27 - "Test the overlay over your game": the real panel for 10 s, wherever it's placed and over whatever is in front,
// with a "Test" message and made-up Gear / Clock lines where those would be (so you see every part of it over your game in borderless
// or windowed mode). From the ... menu, the tray / Hallow menu (invoke test), or an optional hotkey. Nothing is sent to the game or the
// other apps - it's the same see-through window as always. In exclusive fullscreen Windows can't show it: a tray message says so.
using System;
using System.Collections.Generic;

namespace HallowOverlay
{
    public static class PanelTest
    {
        public const double Seconds = 10;
        // the message on the panel during the test
        public static string Text(string game, bool exclusive)
        {
            if (exclusive && game != null) return "Test - " + game + " is in exclusive fullscreen, so this can't show over it";
            return "Test - this is Hallow Overlay" + (game != null ? " over " + game : "") + " (sample battery and timer)";
        }
        // made-up Gear / Clock lines where nothing real is there, so the test shows where they go; settings that turn them off are kept
        public static void Fill(Sample x, string gearMode, bool clockOn)
        {
            if (x == null) return;
            if (gearMode != "off" && (x.Gear == null || x.Gear.Count == 0))
                x.Gear = new List<GearChip> { new GearChip { Kind = "mouse", Name = "Sample mouse", Pct = 18, Level = 1, LeftMinutes = 40 } };
            if (clockOn && string.IsNullOrEmpty(x.ClockText)) { x.ClockText = "4:05"; x.ClockIcon = "hourglass-half"; x.ClockLevel = 0; }
        }
        public static bool On(DateTime until, DateTime now) { return now < until; }
    }
}
