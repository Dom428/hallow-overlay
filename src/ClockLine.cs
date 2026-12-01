// Hallow Overlay 1.26 - Hallow Clock's next countdown on the panel. Reads %APPDATA%\HallowClock\status.json (written by Hallow Clock
// 1.2+, within ~2 s of a change and every 5 s anyway) at most once a second, only when the file changed. Nothing is sent to Clock.
// Numbers only - Clock's status has no timer names or reminder words, so there's nothing to leak on stream.
//   "Time's up" (amber) while a Clock timer rings, "Ringing" (amber) while an alarm / reminder rings, else the running timer that ends
//   next counted down here every refresh (m:ss, h:mm:ss over an hour, "+2" when more run), else an alarm due within the hour
//   ("Alarm 21:30"). Clock not running (running false, or a file older than 15 s) = no line. Off-able: Show > Hallow Clock timer.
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
        // onto the sample the panel is built from
        public static void Fill(Sample x, ClockStatus c, DateTime nowUtc)
        {
            var l = Line(c, nowUtc, TimeZoneInfo.Local);
            x.ClockText = l == null ? null : l.Text; x.ClockIcon = l == null ? null : l.Icon; x.ClockLevel = l == null ? 0 : l.Level;
        }
    }
}
