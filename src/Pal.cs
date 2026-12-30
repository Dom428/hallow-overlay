// Hallow Overlay 1.20 - the light look of the settings windows (Look.cs decides light or dark). The in-game panel, the move-mode
// card and saved benchmark pictures never use this: they stay dark (see-through over games).
using System;
using System.Collections.Generic;
using System.Windows.Media;

namespace HallowOverlay
{
    public static class Pal
    {
        // dark colour (Theme.xaml and code) -> light colour. Accent colours are not here: they're handled by Accent / Look.TextAccent.
        public static readonly Dictionary<string, string> Map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "#22262D", "#E0E3E8" }, { "#0F1114", Look.LBg },      // window background
            { "#16191D", Look.LPanel },   // panels, search box
            { "#1F2329", Look.LPanel2 },  // raised panel
            { "#1E2227", Look.LPanel },   // buttons, combo box
            { "#1A1D22", Look.LPanel },   // drop-downs, menus, tooltips
            { "#131518", Look.LPanel },   // text fields
            { "#121417", Look.LPanel },   // cards (layout rows, matches)
            { "#272B31", Look.LPanel2 },  // update row
            { "#2B3139", Look.LPanel2 },  // selected match
            { "#292E35", Look.LBorder },  // lines, borders, fader track, highlighted item
            { "#292D32", Look.LBorder },  // card borders
            { "#454C56", "#B1B7C0" },     // hover border
            { "#555B66", "#B2B6BD" },     // switch track (off)
            { "#D3D6DB", "#FFFFFF" },     // switch knob (off)
            { "#6ED28C", Look.LGreen },   // switch track (on)
            { "#ECEEF1", Look.LText },    // text
            { "#C8CCD3", "#3A3F48" },     // 1.25: soft text (ghost buttons, pills) - Hallow Hub's value
            { "#8F959F", Look.LMuted },   // muted text
            { "#A98BE0", Look.LLilac },   // lilac
            { "#C8414B", "#F8DADD" },     // muted (red) toggle: a pale red with dark text
            { "#E05A64", Look.LRed },     // ... and its red border
            { "#FF6B6B", Look.LRed },     // red lines
            { "#F0BE5A", AmberText },     // amber notes (small text)
        };
        // the spec's amber (#A66A00) is under 4.5:1 on the light background, so small amber TEXT uses it darkened the same way as the accent
        public static string AmberText { get { return Look.TextAccent(Look.LAmber); } }

        public static string Hex(string darkHex) { return Look.Pick(darkHex, Map); }
        public static SolidColorBrush B(string darkHex) { return new SolidColorBrush(Look.C(Hex(darkHex))); }

        // Theme.xaml for the current mode and accent
        public static string Theme(string xaml, string accent, bool light)
        {
            xaml = xaml.Replace("\r\n", "\n");
            if (light)
            {
                var ink = Look.TextAccent(accent);
                xaml = xaml.Replace("<Setter Property=\"CaretBrush\" Value=\"#F07820\"/>", "<Setter Property=\"CaretBrush\" Value=\"" + ink + "\"/>")
                           .Replace("Property=\"BorderBrush\" Value=\"#F07820\"/>", "Property=\"BorderBrush\" Value=\"" + ink + "\"/>")   // focus line
                           .Replace("<Setter TargetName=\"u\" Property=\"Background\" Value=\"#F07820\"/>", "<Setter TargetName=\"u\" Property=\"Background\" Value=\"" + ink + "\"/>")   // 1.25: the tab underline
                           .Replace("<Border x:Name=\"hl\" Background=\"#FFFFFF\"", "<Border x:Name=\"hl\" Background=\"#16181C\"")          // hover: darken, not lighten
                           .Replace("Fill=\"#ECEEF1\" Stroke=\"#0F1114\" StrokeThickness=\"3\"", "Fill=\"#FFFFFF\" Stroke=\"#888E98\" StrokeThickness=\"1.5\"")      // fader knob
                           .Replace("<Setter TargetName=\"k\" Property=\"Fill\" Value=\"#FFFFFF\"/>", "<Setter TargetName=\"k\" Property=\"Fill\" Value=\"#EBEDF1\"/>");
                xaml = Look.Swap(xaml, Map);
                // 1.21: filled accent buttons and the "on" chips get the family light fill + its text colour (after the swap, so an accent never gets swapped; violet had dark text at 4.47:1)
                var fill = Look.LightFill(accent); var fillText = Look.FillText(fill);
                xaml = xaml.Replace("<Setter Property=\"Background\" Value=\"#F07820\"/>", "<Setter Property=\"Background\" Value=\"" + fill + "\"/>")   // Accent button
                           .Replace("<SolidColorBrush x:Key=\"CheckedBg\" Color=\"#F07820\"/>", "<SolidColorBrush x:Key=\"CheckedBg\" Color=\"" + fill + "\"/>")   // chip on
                           .Replace("Value=\"#1A0E04\"", "Value=\"" + fillText + "\"");
            }
            return Accent.Themed(xaml, accent);
        }
    }
}
