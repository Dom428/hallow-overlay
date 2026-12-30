// Hallow Overlay 1.30 tests - the icon bar of the settings window (built in memory, never shown)
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;

namespace HallowOverlay.Tests
{
    public static partial class Run
    {
        static IEnumerable<T> Find130<T>(DependencyObject o) where T : DependencyObject
        {
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(o); i++)
            {
                var c = VisualTreeHelper.GetChild(o, i); if (c is T) yield return (T)c;
                foreach (var x in Find130<T>(c)) yield return x;
            }
        }
        static void RailTests()
        {
            string xaml; using (var st = typeof(Program).Assembly.GetManifestResourceStream("HallowOverlay.Theme.xaml")) using (var r = new StreamReader(st)) xaml = r.ReadToEnd();
            xaml = xaml.Replace("assembly=HallowOverlay", "assembly=" + typeof(Program).Assembly.GetName().Name);
            var app = Application.Current ?? new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            bool on = Snap.On, frozen = OverlaySettings.Frozen; Snap.On = true; OverlaySettings.Frozen = true;
            try
            {
                foreach (var light in new[] { false, true })
                {
                    Look.IsLight = light; app.Resources.MergedDictionaries.Clear(); app.Resources.MergedDictionaries.Add((ResourceDictionary)XamlReader.Parse(Pal.Theme(xaml, "#F07820", light)));
                    var w = new MainWindow(true); var c = (FrameworkElement)w.Content; w.Content = null;
                    var host = new Border { Child = c, Width = w.MinWidth - 16, Height = w.MinHeight - 39, Background = w.Background };   // without the window's frame
                    host.Measure(new Size(host.Width, host.Height)); host.Arrange(new Rect(0, 0, host.Width, host.Height)); host.UpdateLayout();
                    var rail = Find130<Rail>(host).Single(); rail.Fit(); host.UpdateLayout();
                    var pages = rail.Pages.Children.OfType<RailButton>().ToList(); var end = rail.End.Children.OfType<RailButton>().ToList(); var look = light ? "light" : "dark";
                    Eq("Panel, Stats, Hotkeys / More, Settings", string.Join(", ", pages.Select(b => b.Content)) + " / " + string.Join(", ", end.Select(b => b.Content)), look + ": every page is in the bar, More and Settings at its bottom");
                    Ok(pages.Concat(end).All(b => b.Icon != null && b.ToolTip is string && System.Windows.Automation.AutomationProperties.GetName(b) == (string)b.Content), look + ": each has an icon, a tooltip and its name for screen readers");
                    var last = pages.Last().TranslatePoint(new Point(0, pages.Last().ActualHeight), rail).Y; var room = rail.ActualHeight - rail.End.ActualHeight;
                    Ok(last > 100 && last <= room, look + ": they all fit at the smallest window (" + Math.Round(last) + " of " + Math.Round(room) + ")");
                    Ok(pages[0].IsChecked == true && pages.Skip(1).Concat(end).All(b => b.IsChecked != true), look + ": Panel is open at first");
                    foreach (var b in pages.Skip(1).Concat(new[] { end[1] }))
                    {
                        b.Press(); Ok(b.IsChecked == true && pages.Concat(end).Count(x => x.IsChecked == true) == 1 && Find130<TextBlock>(host).Any(t => t.FontSize == 20 && t.Text == (string)b.Content), look + ": " + b.Content + " opens its page");
                    }
                }
            }
            finally { Look.IsLight = false; Snap.On = on; OverlaySettings.Frozen = frozen; }
        }
    }
}
