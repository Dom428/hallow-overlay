// Hallow Overlay tests (1.26) - Hallow Clock's line: its status.json read back (made-up files in the test folder, HALLOW_CLOCK_DIR),
// the line's words and countdown on a fixed clock, the panel item, the switch and the layout. The optional cross check starts the
// sibling repo's HallowClock.exe in ITS test mode only (HALLOW_CLOCK_TESTDIR inside this test folder: no sound, no window, no tray) and
// reads the status.json it writes - skipped when that exe isn't built.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;

namespace HallowOverlay.Tests
{
    public static partial class Run
    {
        static readonly DateTime ClockNow = new DateTime(2026, 11, 30, 20, 0, 0, DateTimeKind.Utc);
        static long UnixAt(double minutes) { return (long)(ClockNow.AddMinutes(minutes) - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalMilliseconds; }
        // what Hallow Clock 1.3 writes (numbers only), "updated" as its local time
        static string ClockJson(DateTime updatedLocal, string extra)
        {
            return "{\"app\":\"Clock\",\"version\":\"1.3\",\"updated\":\"" + updatedLocal.ToString("yyyy-MM-ddTHH:mm:ss") + "\",\"running\":true,\"timers\":3,\"timersRunning\":1," +
                "\"nextTimerSeconds\":754,\"nextTimerTotalSeconds\":1500,\"timersPaused\":0,\"ringingTimers\":0,\"alarms\":1,\"alarmsOn\":1,\"nextAlarmMinutes\":600," +
                "\"reminders\":0,\"ringing\":0,\"stopwatchRunning\":false,\"laps\":0,\"worldClocks\":0,\"pomodoroOn\":true,\"pomodoroRound\":1,\"pomodoroRounds\":4,\"pomodoroBreak\":false," +
                "\"gaming\":true,\"overlay\":false,\"trayHosted\":false,\"look\":\"dark\",\"hotkeys\":false,\"tellRemote\":true,\"lastCrash\":null" + extra + "}";
        }

        static void ClockReader()
        {
            var local = new DateTime(2026, 11, 30, 21, 0, 0);
            var c = ClockLink.Parse(ClockJson(local, ",\"nextTimerEndsUnixMs\":" + UnixAt(12.5) + ",\"nextAlarmUnixMs\":" + UnixAt(600)));
            Ok(c != null && c.Running && c.Updated == local && c.NextTimerEndsUnixMs == UnixAt(12.5) && c.NextAlarmUnixMs == UnixAt(600) && c.TimersRunning == 1, "Clock status: Hallow Clock 1.3's file read");
            var nulls = ClockLink.Parse(ClockJson(local, ",\"nextTimerEndsUnixMs\":null,\"nextAlarmUnixMs\":null"));
            Ok(nulls != null && !nulls.NextTimerEndsUnixMs.HasValue && !nulls.NextAlarmUnixMs.HasValue, "Clock status: null = nothing running / no alarm");
            Ok(ClockLink.Parse("{\"app\":\"Clock\"}") != null && ClockLink.Parse("{\"app\":\"Clock\"}").Running, "Clock status: missing fields are fine");
            Ok(ClockLink.Parse("{\"app\":\"Gear\",\"running\":true}") == null && ClockLink.Parse("{broken") == null && ClockLink.Parse("") == null && ClockLink.Parse(null) == null, "Clock status: another app's file / broken / empty -> null");
            Ok(!ClockLink.Parse("{\"app\":\"Clock\",\"running\":false}").Running, "Clock status: running false");
            // fresh / stale / not running
            Ok(ClockLink.Usable(c, local.AddSeconds(10)), "usable: written 10 s ago");
            Ok(!ClockLink.Usable(c, local.AddSeconds(16)), "not usable: older than 15 s (Clock writes every 5 s) - hide the line");
            Ok(!ClockLink.Usable(new ClockStatus { Running = false, Updated = local }, local), "not usable: Clock says it isn't running");
            Ok(!ClockLink.Usable(new ClockStatus { Running = true }, local) && !ClockLink.Usable(null, local), "not usable: no time / no file");

            // the line
            Func<ClockStatus, string> T = s => { var l = ClockLink.Line(s, ClockNow, TimeZoneInfo.Utc); return l == null ? null : l.Icon + "|" + l.Text + "|" + l.Level; };
            Eq("hourglass-half|12:30|0", T(new ClockStatus { Running = true, NextTimerEndsUnixMs = UnixAt(12.5), TimersRunning = 1 }), "line: the countdown m:ss");
            Eq("hourglass-half|1:05:00|0", T(new ClockStatus { Running = true, NextTimerEndsUnixMs = UnixAt(65), TimersRunning = 1 }), "line: over an hour h:mm:ss");
            Eq("hourglass-half|0:43  +2|0", T(new ClockStatus { Running = true, NextTimerEndsUnixMs = UnixAt(0.71), TimersRunning = 3 }), "line: more timers running -> +2 (rounded up like Clock)");
            Eq("hourglass-half|0:00|0", T(new ClockStatus { Running = true, NextTimerEndsUnixMs = UnixAt(-0.1), TimersRunning = 1 }), "line: past its end (before Clock's next write) -> 0:00, never negative");
            Eq("hourglass-half|Time's up|1", T(new ClockStatus { Running = true, RingingTimers = 1, Ringing = 1, NextTimerEndsUnixMs = UnixAt(5) }), "line: a timer ringing -> Time's up (amber), before any countdown");
            Eq("bell|Ringing|1", T(new ClockStatus { Running = true, Ringing = 1 }), "line: an alarm / reminder ringing -> Ringing (amber)");
            Eq("bell|Alarm 20:30|0", T(new ClockStatus { Running = true, NextAlarmUnixMs = UnixAt(30) }), "line: an alarm within the hour -> Alarm 20:30");
            Eq(null, T(new ClockStatus { Running = true, NextAlarmUnixMs = UnixAt(61) }), "line: an alarm further off -> nothing");
            Eq(null, T(new ClockStatus { Running = true, NextAlarmUnixMs = UnixAt(-1) }), "line: an alarm time already gone -> nothing");
            Eq(null, T(new ClockStatus { Running = true, TimersPaused = 2 }), "line: only paused timers -> nothing");
            Eq(null, T(null), "line: no Clock -> nothing");
            var tokyo = TimeZoneInfo.FindSystemTimeZoneById("Tokyo Standard Time");
            Eq("Alarm 05:30", ClockLink.Line(new ClockStatus { Running = true, NextAlarmUnixMs = UnixAt(30) }, ClockNow, tokyo).Text, "line: the alarm in this PC's own time zone");

            // from the file in HALLOW_CLOCK_DIR (the test folder), read once a second at most and only when it changed
            var dir = Path.Combine(Dir, "clock"); Directory.CreateDirectory(dir); var f = Path.Combine(dir, "status.json");
            ClockLink.Forget();
            var t0 = DateTime.Now;
            Ok(ClockLink.Read(t0) == null, "file: no status.json -> nothing");
            File.WriteAllText(f, ClockJson(t0, ",\"nextTimerEndsUnixMs\":" + UnixAt(3)));
            Ok(ClockLink.Read(t0.AddMilliseconds(300)) == null, "file: looked at once a second at most");
            var r = ClockLink.Read(t0.AddSeconds(1.1));
            Ok(r != null && r.NextTimerEndsUnixMs == UnixAt(3), "file: read when it appears");
            Ok(ClockLink.Read(t0.AddSeconds(20)) == null, "file: the same file 20 s later is stale -> nothing");
            File.WriteAllText(f, "{\"app\":\"Clock\",\"running\":false,\"updated\":\"" + t0.AddSeconds(21).ToString("yyyy-MM-ddTHH:mm:ss") + "\"}"); File.SetLastWriteTimeUtc(f, DateTime.UtcNow.AddSeconds(5));
            Ok(ClockLink.Read(t0.AddSeconds(22)) == null, "file: Clock quit (running false) -> nothing");
            File.Delete(f); Ok(ClockLink.Read(t0.AddSeconds(24)) == null, "file: deleted -> nothing");
            ClockLink.Forget();
        }

        static void ClockPanel()
        {
            var s = Look0(); var x = Sample0(); x.MicMuted = false;
            x.ClockText = "12:30"; x.ClockIcon = "hourglass-half"; x.ClockLevel = 0;
            var p = Panel.Build(s, x, "Delta Force", TimeSpan.FromMinutes(42));
            Ok(Texts(p).Contains("12:30") && HasIcon(p, "hourglass-half") && ColourOf(p, "12:30") == White, "panel: the countdown with an hourglass, normal colour");
            Ok(new OverlaySettings().ClockTimer, "panel: Hallow Clock timer is on by default");
            var off = Look0(); off.ClockTimer = false;
            Ok(!Texts(Panel.Build(off, x, "Delta Force", null)).Contains("12:30"), "panel: Show > Hallow Clock timer off hides it");
            x.ClockText = "Time's up"; x.ClockLevel = 1;
            Eq(Amber, ColourOf(Panel.Build(s, x, "Delta Force", null), "Time's up"), "panel: Time's up in amber");
            var bad = Look0(); bad.OnlyBad = true;
            Ok(Texts(Panel.Build(bad, x, "Delta Force", null)).Contains("Time's up"), "panel: only-when-wrong still shows Time's up");
            x.ClockText = "12:30"; x.ClockLevel = 0;
            Ok(!Texts(Panel.Build(bad, x, "Delta Force", null)).Contains("12:30"), "panel: only-when-wrong hides a plain countdown");
            Ok(!Texts(Panel.Build(s, x, null, null, "Clip saved", false, true)).Contains("12:30"), "panel: a message-only panel has no Clock line");
            x.ClockText = null;
            Ok(!HasIcon(Panel.Build(s, x, "Delta Force", null), "hourglass-half"), "panel: nothing from Clock -> no line");
            // the layout: "timer" sits before the Clock (time of day); older layouts get it added there
            var lay = Stats.Ordered(new OverlaySettings()).Select(z => z.Id).ToList();
            Ok(lay.Contains("timer") && lay.IndexOf("timer") < lay.IndexOf("clock") && lay.IndexOf("timer") >= lay.IndexOf("clock") - 2, "layout: Hallow Clock timer listed before the clock (1.27: the sleep timer between them)");
            var old = new OverlaySettings { Styles = new List<StatStyle> { new StatStyle { Id = "clock" }, new StatStyle { Id = "fps" }, new StatStyle { Id = "nowplaying" } } };
            var ol = Stats.Ordered(old).Select(z => z.Id).ToList();
            Ok(ol.Contains("timer") && ol.IndexOf("timer") > ol.IndexOf("nowplaying") && ol.IndexOf("timer") <= ol.IndexOf("nowplaying") + 2, "layout: an older custom order gets it after Now playing (1.28: the Clips replay line between them)");
            var withClock = Look0(); withClock.Clock = true; x.ClockText = "4:12"; x.ClockIcon = "hourglass-half";
            var tx = Texts(Panel.Build(withClock, x, "Delta Force", null));
            Ok(tx.IndexOf("4:12") >= 0 && tx.IndexOf("4:12") < tx.FindIndex(t => System.Text.RegularExpressions.Regex.IsMatch(t, "^\\d\\d:\\d\\d$")), "panel: the countdown before the time of day");
            // settings: an older overlay.json (no ClockTimer) loads with it on, and a game's own look keeps its own choice
            var mp = Path.Combine(Dir, "mig-clock.json"); File.WriteAllText(mp, "{\"Cpu\":false,\"PerGame\":[{\"Key\":\"Delta Force\",\"Value\":{\"Cpu\":true}}]}");
            var m = OverlaySettings.Load(mp);
            Ok(m.ClockTimer && !m.Cpu, "settings: a 1.25 file loads with Hallow Clock timer on");
            var lc = m.LookCopy(); lc.ClockTimer = false; Ok(!lc.ClockTimer && m.ClockTimer, "settings: a game's own look has its own switch");
            File.Delete(mp);
        }

        // optional: the real Hallow Clock 1.3 in its own test mode writes status.json; the line is read from it
        static void ClockCross()
        {
            var exe = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(typeof(Run).Assembly.Location), "..", "..", "HallowClock", "HallowClock.exe"));
            if (!File.Exists(exe)) { Console.WriteLine("skip (no ..\\HallowClock\\HallowClock.exe)"); return; }
            var td = Path.Combine(Dir, "clock-real"); Directory.CreateDirectory(td);
            Func<string, string> cmd = line =>
            {
                var psi = new ProcessStartInfo(exe, "--cmd " + line) { UseShellExecute = false, RedirectStandardOutput = true, CreateNoWindow = true };
                psi.EnvironmentVariables["HALLOW_CLOCK_TESTDIR"] = td;
                using (var pr = Process.Start(psi)) { var o = pr.StandardOutput.ReadToEnd(); pr.WaitForExit(30000); return o.Trim(); }
            };
            var start = new ProcessStartInfo(exe, "--tray") { UseShellExecute = false }; start.EnvironmentVariables["HALLOW_CLOCK_TESTDIR"] = td; start.EnvironmentVariables["HALLOW_SYSTEM_LIGHT"] = "0";
            var clock = Process.Start(start);
            try
            {
                bool up = false; for (int i = 0; i < 60 && !up; i++) { up = cmd("ping").StartsWith("ok "); if (!up) Thread.Sleep(250); }
                Ok(up, "cross: Hallow Clock (test mode) answers");
                Ok(cmd("timer 10 Secret pizza").StartsWith("ok "), "cross: a 10 min timer started in Hallow Clock");
                Environment.SetEnvironmentVariable("HALLOW_CLOCK_DIR", td); ClockLink.Forget();
                ClockLineView l = null; for (int i = 0; i < 40 && l == null; i++) { Thread.Sleep(250); ClockLink.Forget(); l = ClockLink.Line(ClockLink.Read(DateTime.Now), DateTime.UtcNow, TimeZoneInfo.Local); }
                Ok(l != null && (l.Text == "10:00" || l.Text.StartsWith("9:5")), "cross: the line reads Hallow Clock's real status.json: " + (l == null ? "nothing" : l.Text));
                var raw = File.ReadAllText(Path.Combine(td, "status.json"));
                Ok(!raw.Contains("Secret") && !raw.Contains("pizza"), "cross: Clock's status.json has no timer name to show (or leak)");
                // 1.27: Hallow Clock 1.6's sleep timer (its test mode never pauses media or sleeps the PC; cancelled right after)
                if (raw.Contains("\"sleepTimerOn\""))
                {
                    Ok(cmd("sleep 30 media none").StartsWith("ok "), "cross: a 30 min sleep timer started in Hallow Clock (test mode)");
                    ClockLineView sl = null; for (int i = 0; i < 40 && sl == null; i++) { Thread.Sleep(250); ClockLink.Forget(); sl = ClockLink.SleepLine(ClockLink.Read(DateTime.Now), DateTime.UtcNow, TimeZoneInfo.Local); }
                    Ok(sl != null && (sl.Text == "Sleep 30:00" || sl.Text.StartsWith("Sleep 29:5")), "cross: the sleep item reads Clock 1.6's real status.json: " + (sl == null ? "nothing" : sl.Text));
                    cmd("sleep cancel");
                }
                else Console.WriteLine("skip sleep cross check (Hallow Clock older than 1.6)");
                cmd("quit"); clock.WaitForExit(5000);
                ClockLink.Forget(); Thread.Sleep(300);
                var q = File.ReadAllText(Path.Combine(td, "status.json"));
                Ok(q.Contains("\"running\":false") && ClockLink.Read(DateTime.Now) == null, "cross: Hallow Clock quit (it writes running false) -> no line");
            }
            finally
            {
                if (!clock.HasExited) try { clock.Kill(); } catch { }
                Environment.SetEnvironmentVariable("HALLOW_CLOCK_DIR", Path.Combine(Dir, "clock")); ClockLink.Forget();
            }
        }
    }
}
