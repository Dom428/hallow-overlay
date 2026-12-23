// Hallow Overlay tests (1.27) - Hallow Gear 1.6's per-device low levels and time left, Hallow Clock 1.6's sleep timer, pomodoro part and
// focus today, "Test it over my game", the game-server guess from made-up TCP rows, and where the FPS comes from. Made-up files and
// rows only: nothing here reads the real Gear / Clock status, Windows' real TCP table or any game.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Windows;
using System.Windows.Controls;

namespace HallowOverlay.Tests
{
    public static partial class Run
    {
        // what Hallow Gear 1.6 writes per device (Controller.WithEstimate): the 1.0-1.5 fields plus lowAt / veryLowAt / ownLowAt / timeLeftMinutes / fullInMinutes / estimate
        static string Gear16(string devices) { return "{\"app\":\"Gear\",\"version\":\"1.6\",\"running\":true,\"lowAt\":20,\"veryLowAt\":10,\"historyDays\":7,\"devices\":[" + devices + "]}"; }
        static string Dev16(string kind, string name, int bat, string state, int low, int veryLow, string left, string full)
        {
            return "{\"id\":null,\"kind\":\"" + kind + "\",\"name\":\"" + name + "\",\"battery\":" + bat + ",\"state\":\"" + state + "\",\"wired\":false,\"charging\":" + (state == "charging" ? "true" : "false") +
                ",\"full\":false,\"connected\":true,\"asleep\":false,\"estimated\":false,\"paused\":false,\"lowAt\":" + low + ",\"veryLowAt\":" + veryLow + ",\"ownLowAt\":" + (low != 20 ? "true" : "false") +
                ",\"timeLeftMinutes\":" + left + ",\"fullInMinutes\":" + full + ",\"estimate\":null,\"trayIcon\":false}";
        }

        static void Gear16Tests()
        {
            var g = GearLink.Parse(Gear16(Dev16("mouse", "PRO X 2", 18, "on-battery", 20, 10, "41", "null") + "," + Dev16("headset", "ASTRO A50", 28, "on-battery", 30, 15, "130", "null") + "," +
                Dev16("earbuds", "Buds", 25, "on-battery", 20, 10, "null", "null") + "," + Dev16("controller", "Pad", 60, "charging", 20, 10, "null", "38")));
            Ok(g != null && g.Devices.Count == 4, "Gear 1.6: four devices read");
            var m = g.Devices[0]; var h = g.Devices[1]; var b = g.Devices[2]; var c = g.Devices[3];
            Ok(m.LeftMinutes == 41 && !m.FullInMinutes.HasValue && c.FullInMinutes == 38 && !b.LeftMinutes.HasValue, "Gear 1.6: timeLeftMinutes / fullInMinutes read, null = none");
            Ok(h.LowAt == 30 && h.VeryLowAt == 15 && m.LowAt == 20, "Gear 1.6: each device's own lowAt / veryLowAt");
            Eq(1, h.Level, "a headset at 28% with its own low at 30% is low (Gear's global 20% would say fine)");
            Eq(1, m.Level, "a mouse at 18% (low at 20%) is low"); Eq(0, b.Level, "earbuds at 25% (low at 20%) are fine");
            Eq(0, c.Level, "a charging controller is never low");
            var red = GearLink.Parse(Gear16(Dev16("headset", "A", 14, "on-battery", 30, 15, "20", "null"))).Devices[0];
            Eq(2, red.Level, "at or under the device's own very-low level (15%): red");
            // the chip text: the time left only on a low chip, in Gear's own rounding
            Eq("40 min left", GearLink.Left(m), "low mouse, 41 min: \"40 min left\" (Gear rounds to 5 min)");
            Eq("2 h 10 min left", GearLink.Left(h), "low headset, 130 min: \"2 h 10 min left\""); Eq("3 h", GearLink.Span(200), "span: 200 min = 3 h (whole hours from 2.5 h, like Gear)");
            Ok(GearLink.Left(b) == null && GearLink.Left(c) == null, "a fine or charging device: no time on the chip");
            var fine = GearLink.Parse(Gear16(Dev16("mouse", "M", 80, "on-battery", 20, 10, "900", "null"))).Devices[0];
            Ok(GearLink.Left(fine) == null, "a fine device with an estimate: the chip stays just \"80%\"");
            Eq("5 min", GearLink.Span(1), "span: never under 5 min"); Eq("2 h", GearLink.Span(118), "span: 118 min = 2 h"); Eq("6 h", GearLink.Span(360), "span: 6 h"); Eq("3 days", GearLink.Span(3 * 1440 + 100), "span: days");
            // the same rounding as Hallow Gear 1.6 (its Estimator.Span) - checked against the sibling repo's source when it's there
            var gsrc = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(typeof(Run).Assembly.Location), "..", "..", "HallowGear", "src", "Battery.cs"));
            if (File.Exists(gsrc)) { var t = File.ReadAllText(gsrc); Ok(t.Contains("Math.Max(5, (int)Math.Round(minutes / 5.0) * 5) + \" min\"") && t.Contains("if (minutes < 36 * 60)"), "span: Hallow Gear's Estimator.Span has the same rules"); }
            else Console.WriteLine("skip (no ..\\HallowGear\\src\\Battery.cs)");
            // the settings words
            Eq("PRO X 2 18% - about 40 min left", GearLink.Words(m), "words: \"PRO X 2 18% - about 40 min left\"");
            Eq("Pad 60% (charging, full in ~40 min)", GearLink.Words(c), "words: charging with full-in");
            Eq("Buds 25%", GearLink.Words(b), "words: no estimate = just the level");
            // the panel pill
            var pill = (StackPanel)Panel.GearChips(new List<GearChip> { m, b }, false, 1, 1, true);
            var tx = Texts(pill);
            Ok(tx.Contains("18%") && tx.Contains("40 min left") && tx.Contains("25%") && tx.Count == 3, "panel: the low pill reads 18% + 40 min left, the fine one just 25% (" + string.Join(" | ", tx) + ")");
            Eq(Amber, ColourOf(pill, "40 min left"), "panel: the time left in the chip's amber");
            Ok(Texts((FrameworkElement)Panel.GearChips(new List<GearChip> { m, b }, true, 1, 1, true)).SequenceEqual(new[] { "18%", "40 min left" }), "panel: only-when-low shows the low one with its time");
            var colp = (StackPanel)Panel.GearChips(new List<GearChip> { m, b }, false, 1, 1, false);
            Ok(colp.Orientation == Orientation.Vertical && ((StackPanel)Panel.GearChips(new List<GearChip> { b }, false, 1, 1, false)).Orientation == Orientation.Horizontal, "panel: in a column, chips with a time left stack (without one they stay side by side, as before)");
            // older Gear (1.5 and before): no per-device fields -> exactly as 1.26
            var old = GearLink.Parse("{\"app\":\"Gear\",\"running\":true,\"lowAt\":25,\"veryLowAt\":10,\"devices\":[{\"kind\":\"mouse\",\"name\":\"M\",\"battery\":22,\"state\":\"on-battery\"},{\"kind\":\"headset\",\"name\":\"H\",\"battery\":30}]}");
            Ok(old.Devices[0].Level == 1 && old.Devices[0].LowAt == 25 && old.Devices[1].Level == 0, "older Gear: Gear's global low level, as before");
            Ok(GearLink.Left(old.Devices[0]) == null && Texts((FrameworkElement)Panel.GearChips(old.Devices, false, 1, 1, true)).SequenceEqual(new[] { "22%", "30%" }), "older Gear: the chips read just 22% / 30%, as before");
            Eq("M 22%", GearLink.Words(old.Devices[0]), "older Gear: the settings words as before (name + level)");
            var weird = GearLink.Parse(Gear16("{\"kind\":\"mouse\",\"name\":\"M\",\"battery\":15,\"lowAt\":\"abc\",\"timeLeftMinutes\":-5,\"fullInMinutes\":\"x\"}"));
            Ok(weird != null && weird.Devices[0].LowAt == 20 && !weird.Devices[0].LeftMinutes.HasValue && weird.Devices[0].Level == 1, "broken per-device values: ignored (Gear's global level, no time)");
        }

        // what Hallow Clock 1.6 writes (Core.StatusNumbers), numbers only
        static string Clock16(DateTime updatedLocal, string extra)
        {
            return ClockJson(updatedLocal, ",\"focusToday\":2,\"focusMinutesToday\":50,\"sleepTimerOn\":false,\"sleepTimerSeconds\":null,\"sleepCountdown\":false,\"worldClocksPinned\":0" + extra).Replace("\"version\":\"1.3\"", "\"version\":\"1.6\"");
        }
        static void Clock16Tests()
        {
            var z = TimeZoneInfo.Utc; var local = new DateTime(2026, 11, 30, 20, 0, 0);   // with the UTC zone "updated" = ClockNow
            // the pomodoro (ClockJson: pomodoroOn, round 1 of 4, not a break; one timer running)
            var c = ClockLink.Parse(Clock16(local, ",\"nextTimerEndsUnixMs\":" + UnixAt(12.5)));
            Ok(c.Has16 && c.PomodoroOn && c.PomodoroRound == 1 && c.PomodoroRounds == 4 && c.FocusToday == 2 && c.FocusMinutesToday == 50, "Clock 1.6: pomodoro, focusToday, focusMinutesToday read");
            Eq("Focus 1/4  12:30  \u00b7  50 min today", ClockLink.Line(c, ClockNow, z).Text, "line: Focus 1/4 with the countdown and today's focus");
            var br = ClockLink.Parse(Clock16(local, ",\"nextTimerEndsUnixMs\":" + UnixAt(4.2)).Replace("\"pomodoroBreak\":false", "\"pomodoroBreak\":true").Replace("\"focusMinutesToday\":50", "\"focusMinutesToday\":0"));
            Eq("Break  4:12", ClockLink.Line(br, ClockNow, z).Text, "line: a break, no focus yet today = no tail");
            var h = ClockLink.Parse(Clock16(local, ",\"nextTimerEndsUnixMs\":" + UnixAt(25)).Replace("\"focusMinutesToday\":50", "\"focusMinutesToday\":135"));
            Ok(ClockLink.Line(h, ClockNow, z).Text.EndsWith("2 h 15 min today"), "line: over an hour of focus: \"2 h 15 min today\"");
            var two = ClockLink.Parse(Clock16(local, ",\"nextTimerEndsUnixMs\":" + UnixAt(12.5)).Replace("\"timersRunning\":1", "\"timersRunning\":2"));
            Eq("12:30  +1", ClockLink.Line(two, ClockNow, z).Text, "line: two timers running - can't tell which is the pomodoro, so the plain countdown");
            Eq("Time's up", ClockLink.Line(ClockLink.Parse(Clock16(local, ",\"nextTimerEndsUnixMs\":" + UnixAt(1)).Replace("\"ringingTimers\":0", "\"ringingTimers\":1")), ClockNow, z).Text, "line: Time's up still wins");
            // an older Clock (1.3 - 1.5) with the same pomodoro: exactly as 1.26
            var o = ClockLink.Parse(ClockJson(local, ",\"nextTimerEndsUnixMs\":" + UnixAt(12.5)));
            Ok(!o.Has16 && ClockLink.Line(o, ClockNow, z).Text == "12:30" && ClockLink.SleepLine(o, ClockNow, z) == null, "older Clock: \"12:30\" and no sleep line, as before");
            // the sleep timer
            Ok(ClockLink.SleepLine(c, ClockNow, z) == null, "sleep: off = no item");
            var s = ClockLink.Parse(Clock16(local, "").Replace("\"sleepTimerOn\":false,\"sleepTimerSeconds\":null", "\"sleepTimerOn\":true,\"sleepTimerSeconds\":1500"));
            Ok(s.SleepOn && s.SleepSeconds == 1500 && !s.SleepCountdown, "sleep: sleepTimerOn / sleepTimerSeconds read");
            var sl = ClockLink.SleepLine(s, ClockNow, z);
            Ok(sl != null && sl.Text == "Sleep 25:00" && sl.Icon == "moon" && sl.Level == 0, "sleep: \"Sleep 25:00\" with a moon");
            Eq("Sleep 24:00", ClockLink.SleepLine(s, ClockNow.AddMinutes(1), z).Text, "sleep: counted down here between Clock's writes");
            Eq("Sleep 1:05:00", ClockLink.SleepLine(ClockLink.Parse(Clock16(local, "").Replace("\"sleepTimerOn\":false,\"sleepTimerSeconds\":null", "\"sleepTimerOn\":true,\"sleepTimerSeconds\":3900")), ClockNow, z).Text, "sleep: over an hour h:mm:ss");
            var held = ClockLink.Parse(Clock16(local, "").Replace("\"sleepTimerOn\":false,\"sleepTimerSeconds\":null", "\"sleepTimerOn\":true,\"sleepTimerSeconds\":0"));
            Eq("Sleep after this game", ClockLink.SleepLine(held, ClockNow, z).Text, "sleep: its time came in a game (0 s, no countdown) -> after this game");
            var cd = ClockLink.Parse(Clock16(local, "").Replace("\"sleepTimerOn\":false,\"sleepTimerSeconds\":null,\"sleepCountdown\":false", "\"sleepTimerOn\":true,\"sleepTimerSeconds\":0,\"sleepCountdown\":true"));
            var cl = ClockLink.SleepLine(cd, ClockNow, z); Ok(cl.Text == "Sleep timer ending" && cl.Level == 1, "sleep: the last minute's countdown -> \"Sleep timer ending\" in amber");
            // with a real zone: "updated" is Clock's local time
            var ny = TimeZoneInfo.CreateCustomTimeZone("Test-5", TimeSpan.FromHours(-5), "Test-5", "Test-5");
            var sn = ClockLink.Parse(Clock16(new DateTime(2026, 11, 30, 15, 0, 0), "").Replace("\"sleepTimerOn\":false,\"sleepTimerSeconds\":null", "\"sleepTimerOn\":true,\"sleepTimerSeconds\":600"));
            Eq("Sleep 10:00", ClockLink.SleepLine(sn, ClockNow, ny).Text, "sleep: Clock's local \"updated\" turned to UTC with the zone");
            // the panel item: its own layout id after the Clock timer, the same switch, amber for the ending
            var p = Look0(); var x = Sample0(); x.MicMuted = false; x.SleepText = "Sleep 25:00"; x.SleepLevel = 0;
            var pan = Panel.Build(p, x, "Delta Force", null);
            Ok(Texts(pan).Contains("Sleep 25:00") && HasIcon(pan, "moon") && ColourOf(pan, "Sleep 25:00") == White, "panel: the sleep timer with a moon");
            var off = Look0(); off.ClockTimer = false; Ok(!Texts(Panel.Build(off, x, "Delta Force", null)).Contains("Sleep 25:00"), "panel: Hallow Clock timer off hides the sleep timer too");
            x.SleepText = "Sleep timer ending"; x.SleepLevel = 1; Eq(Amber, ColourOf(Panel.Build(p, x, "Delta Force", null), "Sleep timer ending"), "panel: ending in amber");
            var bad = Look0(); bad.OnlyBad = true; Ok(Texts(Panel.Build(bad, x, "Delta Force", null)).Contains("Sleep timer ending"), "panel: only-when-wrong still shows the ending");
            x.SleepText = "Sleep 25:00"; x.SleepLevel = 0; Ok(!Texts(Panel.Build(bad, x, "Delta Force", null)).Contains("Sleep 25:00"), "panel: only-when-wrong hides a calm sleep timer");
            var lay = Stats.Ordered(new OverlaySettings()).Select(q => q.Id).ToList();
            Ok(lay.IndexOf("timer") < lay.IndexOf("sleep") && lay.IndexOf("sleep") == lay.IndexOf("clock") - 1, "layout: sleep sits between the Clock timer and the clock");
            var older = new OverlaySettings { Styles = new List<StatStyle> { new StatStyle { Id = "clock" }, new StatStyle { Id = "timer" }, new StatStyle { Id = "fps" } } };
            var ol = Stats.Ordered(older).Select(q => q.Id).ToList(); Ok(ol.IndexOf("sleep") == ol.IndexOf("timer") + 1, "layout: a 1.26 custom order gets sleep right after its timer");
            // Fill puts both on the sample
            var fx = new Sample(); ClockLink.Fill(fx, s, DateTime.UtcNow); Ok(fx.SleepText != null && fx.SleepText.StartsWith("Sleep "), "fill: the sleep line goes onto the sample");
            ClockLink.Fill(fx, null, DateTime.UtcNow); Ok(fx.SleepText == null && fx.ClockText == null, "fill: no Clock = nothing");
        }

        static void PanelTestTests()
        {
            Ok(PanelTest.Text("Delta Force", false).StartsWith("Test - this is Hallow Overlay over Delta Force"), "test: the message names the game");
            Ok(PanelTest.Text(null, false).StartsWith("Test - this is Hallow Overlay") && !PanelTest.Text(null, false).Contains(" over "), "test: no game, no \"over\"");
            Ok(PanelTest.Text("Delta Force", true).Contains("exclusive fullscreen"), "test: in exclusive fullscreen it says why it can't show");
            Ok(PanelTest.On(DateTime.Now.AddSeconds(5), DateTime.Now) && !PanelTest.On(DateTime.MinValue, DateTime.Now), "test: on for its 10 s only");
            var x = new Sample(); PanelTest.Fill(x, "low", true);
            Ok(x.Gear != null && x.Gear.Count == 1 && x.Gear[0].Level == 1 && x.ClockText == "4:05", "test: a sample low battery chip and timer where nothing real is");
            var y = new Sample { Gear = new List<GearChip> { new GearChip { Kind = "headset", Pct = 70 } }, ClockText = "12:00" }; PanelTest.Fill(y, "always", true);
            Ok(y.Gear.Count == 1 && y.Gear[0].Pct == 70 && y.ClockText == "12:00", "test: real lines are never replaced");
            var n = new Sample(); PanelTest.Fill(n, "off", false); Ok(n.Gear == null && n.ClockText == null, "test: Gear chips off / Clock timer off stay off");
            var full = Sample0(); PanelTest.Fill(full, "low", true);
            var pan = Panel.Build(Look0(), full, "Delta Force", null, PanelTest.Text("Delta Force", false), false, false);
            Ok(Texts(pan).Any(t => t.StartsWith("Test - ")) && Texts(pan).Contains("40 min left") && Texts(pan).Contains("4:05") && Texts(pan).Any(t => t.StartsWith("144 FPS")), "test: the whole panel with the message and the sample lines (" + string.Join(" | ", Texts(pan)) + ")");
            Ok(HotkeySet.Actions.Any(a => a.Id == "test" && a.Default == ""), "test: an optional hotkey, off until you set one");
            Ok(MainWindow.WantPanel(false, false, true, false) == false, "test: the normal rule is unchanged (the test adds itself on top)");
        }

        static void ServerGuessTests()
        {
            Func<int, string, int, TcpRow> row = (pid, ip, port) => new TcpRow { Pid = pid, Ip = IPAddress.Parse(ip), Port = port };
            var g = NetMonitor.Guesses(new[] { row(10, "185.40.64.12", 27015), row(20, "185.40.64.13", 3074), row(20, "151.101.1.1", 443), row(30, "10.0.0.5", 27015), row(40, "8.8.8.8", 443),
                row(50, "127.0.0.1", 9000), row(50, "203.0.113.9", 7777), row(60, "2a00:1450::1", 30000), row(70, "185.40.64.12", 27015), row(70, "185.40.64.12", 27015) });
            Ok(g.ContainsKey(10) && g[10].Ip.ToString() == "185.40.64.12" && g[10].Port == 27015, "guess: a game with one public connection -> that one");
            Ok(!g.ContainsKey(20), "guess: a game connection plus a web one -> can't tell, no guess");
            Ok(!g.ContainsKey(30), "guess: a LAN address is never the server");
            Ok(!g.ContainsKey(40), "guess: a web (443) connection only -> no guess");
            Ok(g.ContainsKey(50) && g[50].Port == 7777, "guess: loopback (a launcher's local link) doesn't count");
            Ok(g.ContainsKey(60) && g[60].Ip.AddressFamily == System.Net.Sockets.AddressFamily.InterNetworkV6, "guess: IPv6 works");
            Ok(g.ContainsKey(70), "guess: the same connection listed twice is still one");
            Ok(NetMonitor.Guesses(null).Count == 0 && NetMonitor.Guesses(new TcpRow[0]).Count == 0, "guess: nothing -> nothing");
            Ok(TcpTable.Read(new int[0]).Count == 0 && TcpTable.Read(null).Count == 0, "tcp table: no game processes -> not read at all");
        }

        static void FpsSourceTests()
        {
            Eq("FPS counted from its DirectX presents", FpsMeter.SourceText("DirectX"), "fps source: DirectX words");
            Ok(FpsMeter.SourceText("graphics kernel").Contains("Vulkan / OpenGL"), "fps source: the graphics kernel names Vulkan / OpenGL");
            Ok(FpsMeter.SourceText(null) == null, "fps source: none = nothing said");
            Ok(LiveStats.Source("DirectX") == "directx" && LiveStats.Source("graphics kernel") == "kernel" && LiveStats.Source(null) == null, "fps source: live.fpsSource values");
            Ok(new FpsMeter().Source(new HashSet<int> { 1 }) == null, "fps source: no frames counted -> null (never started: no trace session)");
        }
    }
}
