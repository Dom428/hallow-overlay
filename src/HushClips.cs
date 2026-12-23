// Hallow Overlay 1.28 - two more family lines on the panel (tested in tests\OverlayTests.exe):
//   Hush (Hallow Mixer 3.31+): a small "Hushed" badge while Mixer has everything but Chat muted ("hushed" in its /state and
//   status.json), and Hush as one of Overlay's own quick actions (tray menu, Hallow menu "invoke hush", an optional hotkey, the
//   pipe's "hush [on|off]") - sent to Mixer's own pipe as "hush" ("" = toggle, "on", "off"); Mixer mutes and restores, never Overlay.
//   Clips (Hallow Clips 1.18): while Clips keeps its instant replay running ("recording" in its status.json) a quiet red dot and
//   "Replay 60 s"; "Clips paused" while it steps aside for Discord Clips ("pausedFor"). Clips writes its status only when something
//   changes and leaves "recording": true behind when it quits, so it only counts while Clips' pipe is there.
// Every field may be missing (older apps): then nothing shows - never an error.
using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Web.Script.Serialization;

namespace HallowOverlay
{
    public static class HushLink
    {
        // Mixer's family pipe (HALLOW_MIXER_PIPE: a fake Mixer for tests)
        public static string Pipe { get { var e = Environment.GetEnvironmentVariable("HALLOW_MIXER_PIPE"); return string.IsNullOrEmpty(e) ? "HallowFamily.Mixer." + Environment.UserName : e; } }
        public const string OnText = "Hushed - only Chat", OffText = "Sound back", NoMixer = "Hallow Mixer isn't running", OldMixer = "Hush needs Hallow Mixer 3.31 or newer";

        // the line sent to Mixer: "hush", "hush on", "hush off" (anything else = toggle)
        public static string Line(string arg)
        {
            var a = (arg ?? "").Trim().ToLowerInvariant();
            return a == "on" || a == "1" || a == "true" ? "hush on" : a == "off" || a == "0" || a == "false" ? "hush off" : "hush";
        }
        // Mixer's reply ("ok {\"msg\":...,\"hushed\":true}") -> hushed now, or null (no Mixer, an error, an older Mixer)
        public static bool? Hushed(string reply)
        {
            if (reply == null || !reply.StartsWith("ok")) return null;
            try
            {
                var d = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(reply.Length > 3 ? reply.Substring(3) : "{}");
                object v; if (d != null && d.TryGetValue("hushed", out v) && v is bool) return (bool)v;
            }
            catch { }
            return null;
        }
        // what the panel flashes after asking
        public static string Message(string reply)
        {
            if (reply == null) return NoMixer;
            var h = Hushed(reply); if (h.HasValue) return h.Value ? OnText : OffText;
            if (reply.StartsWith("ok")) return "Hallow Mixer: hush changed";
            var e = reply.StartsWith("error ") ? reply.Substring(6).Trim() : reply.Trim();
            if (e.StartsWith("unknown command", StringComparison.OrdinalIgnoreCase)) return OldMixer;
            return "Hallow Mixer: " + (e.Length > 60 ? e.Substring(0, 59) + "\u2026" : e);
        }
        public static Func<string, string> Ask = line => Link.Ask(Pipe, line, 800);   // replaced in tests
        public static string Send(string arg) { return Ask(Line(arg)); }

        // Mixer's status.json: "hushed" (3.31+), only while Mixer runs and the file is fresh (3 min, like spotifyAdMuted); null = says nothing
        public static bool? InStatus(string json, DateTime now)
        {
            try
            {
                var d = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(json ?? "");
                if (d == null) return null;
                object v; if (!d.TryGetValue("app", out v) || !string.Equals((v as string ?? "").Trim(), "Mixer", StringComparison.OrdinalIgnoreCase)) return null;
                if (d.TryGetValue("running", out v) && !(v is bool && (bool)v)) return null;
                DateTime t; if (!d.TryGetValue("updated", out v) || !DateTime.TryParse(v as string ?? "", out t) || Math.Abs((now - t).TotalMinutes) > 3) return null;
                if (!d.TryGetValue("hushed", out v) || !(v is bool)) return null;
                return (bool)v;
            }
            catch { return null; }
        }
        // the badge: Mixer's live API first (it answers at once when hush changes), else its status.json, else what Mixer just
        // replied to our own "hush" (for a few seconds, until the API catches up)
        public static bool Pick(bool mixerOn, MixerState api, bool? file, bool? replied)
        {
            if (replied.HasValue) return replied.Value;
            if (mixerOn && api != null && api.HasHushField) return api.Hushed;
            return file ?? false;
        }
    }

    public class ClipsState { public bool Recording; public string PausedFor; public int Seconds; public string Game; }
    public class ClipsLineView { public string Icon, Text; }

    public static class ClipsReplay
    {
        public const string RecIcon = "rec";
        // Clips' status.json -> its recording state; null = not Clips, broken, or an older Clips without "recording"
        public static ClipsState Parse(string json)
        {
            try
            {
                var d = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(json ?? "");
                if (d == null) return null;
                object v; if (!d.TryGetValue("app", out v) || !string.Equals(v as string, "Clips", StringComparison.OrdinalIgnoreCase)) return null;
                if (!d.TryGetValue("recording", out v) || !(v is bool)) return null;
                var s = new ClipsState { Recording = (bool)v };
                if (d.TryGetValue("pausedFor", out v)) s.PausedFor = string.IsNullOrWhiteSpace(v as string) ? null : ((string)v).Trim();
                if (d.TryGetValue("seconds", out v) && v != null) try { s.Seconds = Math.Max(0, Convert.ToInt32(v)); } catch { }
                if (d.TryGetValue("game", out v)) s.Game = v as string;
                return s;
            }
            catch { return null; }
        }
        // what the panel says: "Replay 60 s" (red dot), "Clips paused for Discord Clips", or nothing
        public static ClipsLineView Line(ClipsState s)
        {
            if (s == null) return null;
            if (s.PausedFor != null) { var p = s.PausedFor.Length > 24 ? s.PausedFor.Substring(0, 23) + "\u2026" : s.PausedFor; return new ClipsLineView { Icon = "film", Text = "Clips paused for " + p }; }
            if (!s.Recording) return null;
            return new ClipsLineView { Icon = RecIcon, Text = s.Seconds > 0 ? "Replay " + Secs(s.Seconds) : "Replay on" };
        }
        // 60 -> "60 s", 120 -> "2 min", 90 -> "90 s"
        public static string Secs(int s) { return s >= 120 && s % 60 == 0 ? (s / 60) + " min" : s + " s"; }

        // Clips' pipe (HALLOW_CLIPS_PIPE: tests use a name nobody has)
        public static string Pipe { get { var e = Environment.GetEnvironmentVariable("HALLOW_CLIPS_PIPE"); return string.IsNullOrEmpty(e) ? "HallowFamily.Clips." + Environment.UserName : e; } }
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool WaitNamedPipe(string name, int timeout);
        static bool PipeThere(string name) { return WaitNamedPipe(@"\\.\pipe\" + name, 1) || Marshal.GetLastWin32Error() != 2; }   // 2 = no such pipe; busy = there
        public static Func<bool> ClipsRunning = () => PipeThere(Pipe);
        public static Func<string> File = () => Path.Combine(ClipsLink.Dir, "status.json");
        public static ClipsState SnapState;   // --snap: made-up state (never the real status)

        static readonly object gate = new object(); static DateTime readAt = DateTime.MinValue, pipeAt = DateTime.MinValue, fileTime = DateTime.MinValue; static ClipsState cached; static bool running;
        // the file looked at every 3 s at most (read again only when it changed), the pipe every 10 s
        public static ClipsState Read(DateTime now)
        {
            if (Snap.On) return SnapState;
            lock (gate)
            {
                if ((now - readAt).TotalSeconds >= 3)
                {
                    readAt = now;
                    try
                    {
                        var f = File();
                        if (!System.IO.File.Exists(f)) { cached = null; fileTime = DateTime.MinValue; }
                        else { var t = System.IO.File.GetLastWriteTimeUtc(f); if (t != fileTime) { fileTime = t; cached = Parse(System.IO.File.ReadAllText(f)); } }
                    }
                    catch { cached = null; }
                }
                if (cached == null || (!cached.Recording && cached.PausedFor == null)) return cached;
                if ((now - pipeAt).TotalSeconds >= 10) { pipeAt = now; try { running = ClipsRunning(); } catch { running = false; } }
                return running ? cached : null;
            }
        }
        public static void Forget() { lock (gate) { readAt = pipeAt = fileTime = DateTime.MinValue; cached = null; running = false; } }
    }
}
