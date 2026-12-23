// Hallow Overlay 1.26 - Hallow Clock's next countdown on the panel. Reads %APPDATA%\HallowClock\status.json (written by Hallow Clock
// 1.2+, within ~2 s of a change and every 5 s anyway) at most once a second, only when the file changed. Nothing is sent to Clock.
// Numbers only - Clock's status has no timer names or reminder words, so there's nothing to leak on stream.
//   "Time's up" (amber) while a Clock timer rings, "Ringing" (amber) while an alarm / reminder rings, else the running timer that ends
//   next counted down here every refresh (m:ss, h:mm:ss over an hour, "+2" when more run), else an alarm due within the hour
//   ("Alarm 21:30"). Clock not running (running false, or a file older than 15 s) = no line. Off-able: Show > Hallow Clock timer.
// 1.27 (Hallow Clock 1.6): the pomodoro's part on its countdown ("Focus 2/4  12:30  ·  50 min today", "Break  4:10"), and the sleep
//   timer as its own item ("Sleep 24:59", "Sleep after this game", "Sleep timer ending" in amber). Older Clocks: exactly as in 1.26.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Web.Script.Serialization;

namespace HallowOverlay
{
    public class ClockStatus
    {
        public bool Running; public DateTime Updated;   // Updated: Clock's local "updated" time
        public long? NextTimerEndsUnixMs, NextAlarmUnixMs; public int TimersRunning, TimersPaused, RingingTimers, Ringing;
        // 1.27: Hallow Clock 1.3's pomodoro and 1.6's focus count and sleep timer (numbers / yes-no only). Has16 = the file has 1.6's fields
        // (an older Clock looks exactly as before).
        public bool PomodoroOn, PomodoroBreak; public int PomodoroRound, PomodoroRounds;
        public bool Has16; public int FocusToday, FocusMinutesToday;
        public bool SleepOn, SleepCountdown; public int? SleepSeconds;   // seconds left as of "updated"; null / 0 while it waits for a game to close
    }
    public class ClockLineView { public string Icon, Text; public int Level; }

    public static class ClockLink
    {
        public static string Dir { get { var e = Environment.GetEnvironmentVariable("HALLOW_CLOCK_DIR"); return string.IsNullOrEmpty(e) ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "HallowClock") : e; } }
        public const double StaleSeconds = 15, AlarmWithinMinutes = 60;
        static DateTime readAt = DateTime.MinValue, fileTime = DateTime.MinValue; static ClockStatus cached;
        public static ClockStatus SnapStatus;   // --snap: made-up (never the real file)

        // the status as of now (looked at once a second at most, read only when it changed); null = no Clock, or not running / stale
        public static ClockStatus Read(DateTime now)
        {
            if (Snap.On) return SnapStatus;
            if ((now - readAt).TotalSeconds >= 1)
            {
                readAt = now;
                try
                {
                    var f = Path.Combine(Dir, "status.json");
                    if (!File.Exists(f)) { cached = null; fileTime = DateTime.MinValue; }
                    else { var t = File.GetLastWriteTimeUtc(f); if (t != fileTime) { fileTime = t; cached = Parse(File.ReadAllText(f)); } }
                }
                catch { cached = null; }
            }
            return Usable(cached, now) ? cached : null;
        }
        public static void Forget() { readAt = DateTime.MinValue; fileTime = DateTime.MinValue; cached = null; }
        public static bool Usable(ClockStatus c, DateTime now) { return c != null && c.Running && c.Updated != DateTime.MinValue && Math.Abs((now - c.Updated).TotalSeconds) <= StaleSeconds; }

        static long? Long(Dictionary<string, object> d, string k)
        {
            object v; if (!d.TryGetValue(k, out v) || v == null) return null;
            if (v is int) return (int)v; if (v is long) return (long)v; if (v is decimal) return (long)Math.Round((decimal)v); if (v is double) return (long)Math.Round((double)v);
            return null;
        }
        static bool Bool(Dictionary<string, object> d, string k) { object v; return d.TryGetValue(k, out v) && v is bool && (bool)v; }
        static int Int(Dictionary<string, object> d, string k) { var v = Long(d, k); return v.HasValue ? (int)Math.Max(0, Math.Min(100000, v.Value)) : 0; }
        // tolerant: missing fields are fine, anything broken (or another app's file) gives null
        public static ClockStatus Parse(string json)
        {
            try
            {
                var d = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(json ?? "");
                object v;
                if (d == null || !d.TryGetValue("app", out v) || !string.Equals(v as string, "Clock", StringComparison.OrdinalIgnoreCase)) return null;
                var c = new ClockStatus { Running = !d.ContainsKey("running") || (d["running"] is bool && (bool)d["running"]) };
                DateTime t; if (d.TryGetValue("updated", out v) && DateTime.TryParseExact(v as string ?? "", "yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out t)) c.Updated = t;
                c.NextTimerEndsUnixMs = Long(d, "nextTimerEndsUnixMs"); c.NextAlarmUnixMs = Long(d, "nextAlarmUnixMs");
                c.TimersRunning = Int(d, "timersRunning"); c.TimersPaused = Int(d, "timersPaused"); c.RingingTimers = Int(d, "ringingTimers"); c.Ringing = Int(d, "ringing");
                // 1.27: the pomodoro (Clock 1.3+), focus today and the sleep timer (Clock 1.6+)
                c.PomodoroOn = Bool(d, "pomodoroOn"); c.PomodoroBreak = Bool(d, "pomodoroBreak"); c.PomodoroRound = Int(d, "pomodoroRound"); c.PomodoroRounds = Int(d, "pomodoroRounds");
                c.Has16 = d.ContainsKey("focusToday") || d.ContainsKey("sleepTimerOn");
                c.FocusToday = Int(d, "focusToday"); c.FocusMinutesToday = Int(d, "focusMinutesToday");
                c.SleepOn = Bool(d, "sleepTimerOn"); c.SleepCountdown = Bool(d, "sleepCountdown");
                var ss = Long(d, "sleepTimerSeconds"); if (ss.HasValue) c.SleepSeconds = (int)Math.Max(0, Math.Min(48 * 3600, ss.Value));
                return c;
            }
            catch { return null; }
        }

        static readonly DateTime Epoch = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        // "4:05", "1:02:03" (rounded up, like Hallow Clock's own countdown)
        public static string Span(double seconds)
        {
            var s = (long)Math.Ceiling(Math.Max(0, seconds - 1e-6)); long h = s / 3600, m = (s / 60) % 60, sec = s % 60;
            return h > 0 ? h + ":" + m.ToString("00") + ":" + sec.ToString("00") : m + ":" + sec.ToString("00");
        }
        // what the panel shows now (null = nothing)
        public static ClockLineView Line(ClockStatus c, DateTime nowUtc, TimeZoneInfo zone)
        {
            if (c == null) return null;
            if (c.RingingTimers > 0) return new ClockLineView { Icon = "hourglass-half", Text = "Time's up", Level = 1 };
            if (c.Ringing > 0) return new ClockLineView { Icon = "bell", Text = "Ringing", Level = 1 };
            if (c.NextTimerEndsUnixMs.HasValue)
            {
                var left = (Epoch.AddMilliseconds(c.NextTimerEndsUnixMs.Value) - nowUtc).TotalSeconds;
                // 1.27 (Clock 1.6+): the only running timer is the pomodoro's - say which part ("Focus 2/4", "Break") and today's focus minutes
                if (c.Has16 && c.PomodoroOn && c.TimersRunning <= 1)
                {
                    var part = c.PomodoroBreak ? "Break" : "Focus" + (c.PomodoroRound > 0 && c.PomodoroRounds > 0 ? " " + Math.Min(c.PomodoroRound, c.PomodoroRounds) + "/" + c.PomodoroRounds : "");
                    return new ClockLineView { Icon = "hourglass-half", Text = part + "  " + Span(left) + FocusTail(c), Level = 0 };
                }
                return new ClockLineView { Icon = "hourglass-half", Text = Span(left) + (c.TimersRunning > 1 ? "  +" + (c.TimersRunning - 1) : ""), Level = 0 };
            }
            if (c.NextAlarmUnixMs.HasValue)
            {
                var at = Epoch.AddMilliseconds(c.NextAlarmUnixMs.Value);
                if (at > nowUtc && (at - nowUtc).TotalMinutes <= AlarmWithinMinutes)
                    return new ClockLineView { Icon = "bell", Text = "Alarm " + TimeZoneInfo.ConvertTimeFromUtc(at, zone ?? TimeZoneInfo.Local).ToString("HH:mm", CultureInfo.InvariantCulture), Level = 0 };
            }
            return null;
        }
        // 1.27: "  ·  50 min today" (focus minutes Clock counted today; nothing before the first one)
        public static string FocusTail(ClockStatus c)
        {
            if (c == null || !c.Has16 || c.FocusMinutesToday <= 0) return "";
            int m = c.FocusMinutesToday;
            return "  \u00b7  " + (m < 60 ? m + " min" : m / 60 + " h" + (m % 60 > 0 ? " " + (m % 60) + " min" : "")) + " today";
        }
        // 1.27: Hallow Clock 1.6's sleep timer, its own item (layout id "sleep"): "Sleep 24:59" counted down here from Clock's last write,
        // "Sleep after this game" while its time came during a game (Clock waits for the game to close), "Sleep timer ending" (amber)
        // during the last minute's countdown before the PC sleeps / shuts down. Null when it's off, or for an older Clock.
        public static ClockLineView SleepLine(ClockStatus c, DateTime nowUtc, TimeZoneInfo zone)
        {
            if (c == null || !c.SleepOn) return null;
            if (c.SleepCountdown) return new ClockLineView { Icon = "moon", Text = "Sleep timer ending", Level = 1 };
            if (c.SleepSeconds.HasValue && c.SleepSeconds.Value > 0 && c.Updated != DateTime.MinValue)
            {
                DateTime asOf; try { asOf = TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(c.Updated, DateTimeKind.Unspecified), zone ?? TimeZoneInfo.Local); } catch { asOf = nowUtc; }
                var left = (asOf.AddSeconds(c.SleepSeconds.Value) - nowUtc).TotalSeconds;
                return new ClockLineView { Icon = "moon", Text = "Sleep " + Span(left), Level = 0 };
            }
            return new ClockLineView { Icon = "moon", Text = "Sleep after this game", Level = 0 };
        }
        // onto the sample the panel is built from
        public static void Fill(Sample x, ClockStatus c, DateTime nowUtc)
        {
            var l = Line(c, nowUtc, TimeZoneInfo.Local);
            x.ClockText = l == null ? null : l.Text; x.ClockIcon = l == null ? null : l.Icon; x.ClockLevel = l == null ? 0 : l.Level;
            var sl = SleepLine(c, nowUtc, TimeZoneInfo.Local);   // 1.27
            x.SleepText = sl == null ? null : sl.Text; x.SleepLevel = sl == null ? 0 : sl.Level;
        }
    }
}
