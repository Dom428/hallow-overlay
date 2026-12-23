// Hallow Overlay tests (1.28) - Hallow Mixer 3.31's hush (the badge, the API / status.json / pipe reply, the quick action) and Hallow
// Clips 1.18's replay state on the panel. Made-up JSON, a fake Mixer pipe and a fake Clips pipe only: nothing here talks to the real
// Mixer or Clips, mutes anything or reads their real status files.
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;

namespace HallowOverlay.Tests
{
    public static partial class Run
    {
        // what Mixer 3.31 writes (its StatusJson around ApiState: app, updated, running, ..., hushed, hushedChannels)
        static string Mixer331(DateTime updated, string hush) { return "{\"app\":\"Mixer\",\"updated\":\"" + Iso(updated) + "\",\"running\":true,\"hallowIcon\":false,\"lastCrash\":null,\"version\":\"3.31\",\"channels\":[],\"mic\":{\"level\":80,\"muted\":false},\"spotifyAdMuted\":false" + hush + ",\"micSounds\":true,\"pttDelayMs\":200,\"hotkeysOff\":[]}"; }
        // what Clips 1.18 writes (StatusJson): recording, pausedFor, game, seconds, ... library
        static string Clips118(string recording, string pausedFor, string seconds) { return "{\"app\":\"Clips\",\"version\":\"1.18\",\"updated\":\"2026-12-22T20:00:00\",\"recording\":" + recording + ",\"pausedFor\":" + pausedFor + ",\"game\":\"Delta Force\",\"installDir\":null,\"seconds\":" + seconds + ",\"folder\":\"C:\\\\Clips\",\"trayHosted\":false,\"lastCrash\":null,\"lastSave\":null,\"replaySaved\":null,\"highlights\":null,\"library\":{\"clips\":3,\"bytes\":1000},\"clips\":[]}"; }

        static FrameworkElement ByTag(DependencyObject d, string tag)
        {
            var fe = d as FrameworkElement; if (fe != null && Equals(fe.Tag, tag)) return fe;
            foreach (var c in LogicalTreeHelper.GetChildren(d)) { var o = c as DependencyObject; if (o == null) continue; var r = ByTag(o, tag); if (r != null) return r; }
            return null;
        }
        static void HushTests()
        {
            // Mixer's /state
            var m = NowPlaying.ParseMixer("{\"mic\":{\"muted\":false},\"hushed\":true,\"hushedChannels\":[\"game\",\"music\"],\"rev\":7}");
            Ok(m.HasHushField && m.Hushed, "Mixer 3.31 /state: hushed true read");
            var old = NowPlaying.ParseMixer(Fx("mixer-state-song.json"));
            Ok(!old.HasHushField && !old.Hushed, "an older Mixer's /state (no hushed): says nothing");
            Ok(!NowPlaying.ParseMixer("{\"hushed\":\"yes\"}").HasHushField, "hushed as text: ignored");
            // status.json
            var now = new DateTime(2026, 12, 22, 20, 0, 0);
            Eq((bool?)true, HushLink.InStatus(Mixer331(now.AddSeconds(-20), ",\"hushed\":true,\"hushedChannels\":[\"game\"]"), now), "status.json: hushed true");
            Eq((bool?)false, HushLink.InStatus(Mixer331(now.AddSeconds(-20), ",\"hushed\":false,\"hushedChannels\":[]"), now), "status.json: hushed false");
            Eq(null, HushLink.InStatus(Mixer331(now.AddSeconds(-20), ""), now), "Mixer 3.30 (no hushed): nothing");
            Eq(null, HushLink.InStatus(Mixer331(now.AddMinutes(-10), ",\"hushed\":true"), now), "10 minutes old: nothing");
            Eq(null, HushLink.InStatus(Mixer331(now, ",\"hushed\":true").Replace("\"running\":true", "\"running\":false"), now), "Mixer quit: nothing");
            Eq(null, HushLink.InStatus("{\"app\":\"Clips\",\"updated\":\"" + Iso(now) + "\",\"hushed\":true}", now), "another app's file: ignored");
            Eq(null, HushLink.InStatus("{broken", now), "broken: nothing");
            // which source wins
            Ok(HushLink.Pick(true, m, false, null), "the live API wins over the file");
            Ok(!HushLink.Pick(true, old, null, null) && HushLink.Pick(true, old, true, null), "an API without the field: the file decides");
            Ok(!HushLink.Pick(false, null, null, null), "no Mixer at all: no badge");
            Ok(!HushLink.Pick(true, m, null, false), "our own hush's reply wins for a moment (Mixer said hush off)");
            // the file through the 2 s cache
            var f = Path.Combine(NowPlaying.MixerDir, "status.json"); NowPlaying.Forget();
            File.WriteAllText(f, Mixer331(DateTime.Now, ",\"hushed\":true"));
            Eq((bool?)true, NowPlaying.HushedNow(DateTime.Now), "HushedNow reads Mixer's status.json (HALLOW_MIXER_DIR)");
            Eq((bool?)false, NowPlaying.AdMutedNow(DateTime.Now), "...and the ad field from the same file still works");
            File.Delete(f); NowPlaying.Forget();
            // the pipe line and reply
            Eq("hush", HushLink.Line(""), "toggle: \"hush\""); Eq("hush on", HushLink.Line(" ON "), "\"hush on\""); Eq("hush off", HushLink.Line("0"), "\"hush off\""); Eq("hush", HushLink.Line("bogus"), "anything else: toggle");
            Eq((bool?)true, HushLink.Hushed("ok {\"msg\":\"Hushed: Game, Music muted - Chat stays on\",\"hushed\":true}"), "Mixer's reply: hushed true");
            Eq(HushLink.OnText, HushLink.Message("ok {\"msg\":\"x\",\"hushed\":true}"), "flash: Hushed - only Chat");
            Eq(HushLink.OffText, HushLink.Message("ok {\"msg\":\"Sound back: Game\",\"hushed\":false}"), "flash: Sound back");
            Eq(HushLink.NoMixer, HushLink.Message(null), "no Mixer pipe: Hallow Mixer isn't running");
            Eq(HushLink.OldMixer, HushLink.Message("error unknown command"), "an older Mixer: needs 3.31");
            Eq("Hallow Mixer: Hallow Mixer is closing", HushLink.Message("error Hallow Mixer is closing"), "other errors are passed on");
            Ok(HushLink.Pipe.StartsWith("HallowOverlayTest.FakeMixer."), "tests use a fake Mixer pipe (HALLOW_MIXER_PIPE), never the real Mixer");
            var got = new List<string>(); var th = FakeHubServer(HushLink.Pipe, l => "ok {\"msg\":\"Hushed\",\"hushed\":" + (l == "hush off" ? "false" : "true") + "}", got, 2);
            Eq((bool?)true, HushLink.Hushed(HushLink.Send("")), "a fake Mixer answers the toggle"); Eq((bool?)false, HushLink.Hushed(HushLink.Send("off")), "...and hush off");
            th.Join(3000); Ok(got.SequenceEqual(new[] { "hush", "hush off" }), "the fake Mixer got exactly: hush, hush off");
            // the panel
            var s = new OverlaySettings(); var x = new Sample { Hushed = true, Cpu = 20 };
            var p = (FrameworkElement)Panel.Build(s, x, "Delta Force", null);
            Ok(Texts(p).Contains("Hushed"), "panel: the Hushed badge");
            Ok(ByTag(p, "hushed") is Border, "panel: the badge is its own pill");
            x.MicMuted = true; var tx = Texts((FrameworkElement)Panel.Build(s, x, null, null));
            Ok(tx.IndexOf("MIC MUTED") >= 0 && tx.IndexOf("MIC MUTED") < tx.IndexOf("Hushed"), "panel: MIC MUTED first, then the badge");
            s.HushBadge = false; Ok(!Texts((FrameworkElement)Panel.Build(s, x, null, null)).Contains("Hushed"), "Hushed badge off: no badge");
            s.HushBadge = true; s.OnlyBad = true; Ok(Texts((FrameworkElement)Panel.Build(s, x, null, null)).Contains("Hushed"), "only when something's wrong: the badge still shows");
            Ok(!Texts((FrameworkElement)Panel.Build(new OverlaySettings(), x, null, null, "Clip saved", false, true)).Contains("Hushed"), "a message-only panel: no badge");
            x.Hushed = false; Ok(!Texts((FrameworkElement)Panel.Build(new OverlaySettings(), x, null, null)).Contains("Hushed"), "not hushed: no badge");
            // the quick action
            Ok(HotkeySet.Find("hush") != null && HotkeySet.Find("hush").Default == "", "hotkey action \"hush\", off until you set one");
            Ok(HotkeySet.Actions.Select(a => a.Id).Distinct().Count() == HotkeySet.Actions.Length, "hotkey ids are unique");
            // settings
            var mig = LoadFx("overlay-1.23.json"); Ok(mig.HushBadge && mig.ClipsRec, "an older settings file: Hushed badge and Clips replay on");
            var look = new OverlaySettings { HushBadge = false }.LookCopy(); Ok(!look.HushBadge, "the badge switch is part of the look (per game)");
        }

        static void ClipsReplayTests()
        {
            var r = HallowOverlay.ClipsReplay.Parse(Clips118("true", "null", "60"));
            Ok(r != null && r.Recording && r.PausedFor == null && r.Seconds == 60 && r.Game == "Delta Force", "Clips 1.18: recording, 60 s, the game");
            Eq("Replay 60 s", HallowOverlay.ClipsReplay.Line(r).Text, "line: Replay 60 s"); Eq(HallowOverlay.ClipsReplay.RecIcon, HallowOverlay.ClipsReplay.Line(r).Icon, "line: the red dot");
            Eq("Replay 2 min", HallowOverlay.ClipsReplay.Line(HallowOverlay.ClipsReplay.Parse(Clips118("true", "null", "120"))).Text, "120 s: Replay 2 min");
            Eq("Replay 90 s", HallowOverlay.ClipsReplay.Line(HallowOverlay.ClipsReplay.Parse(Clips118("true", "null", "90"))).Text, "90 s stays in seconds");
            Eq("Replay on", HallowOverlay.ClipsReplay.Line(HallowOverlay.ClipsReplay.Parse(Clips118("true", "null", "null"))).Text, "no length: Replay on");
            var pz = HallowOverlay.ClipsReplay.Line(HallowOverlay.ClipsReplay.Parse(Clips118("false", "\"Discord Clips\"", "60")));
            Ok(pz != null && pz.Text == "Clips paused for Discord Clips" && pz.Icon == "film", "paused for Discord Clips");
            Ok(HallowOverlay.ClipsReplay.Line(HallowOverlay.ClipsReplay.Parse(Clips118("false", "null", "60"))) == null, "not recording: nothing");
            Ok(HallowOverlay.ClipsReplay.Parse("{\"app\":\"Clips\",\"seconds\":60}") == null, "no recording field (older Clips): nothing");
            Ok(HallowOverlay.ClipsReplay.Parse("{\"app\":\"Mixer\",\"recording\":true}") == null && HallowOverlay.ClipsReplay.Parse("nope") == null && HallowOverlay.ClipsReplay.Parse(null) == null, "another app / broken / null: nothing");
            Ok(HallowOverlay.ClipsReplay.Parse("{\"app\":\"Clips\",\"recording\":\"yes\"}") == null, "recording as text: nothing");
            // the reader: only while Clips' pipe is there
            var f = Path.Combine(Dir, "clips", "rec.json"); var oldFile = HallowOverlay.ClipsReplay.File; var oldRun = HallowOverlay.ClipsReplay.ClipsRunning; bool there = true;
            try
            {
                HallowOverlay.ClipsReplay.File = () => f; HallowOverlay.ClipsReplay.ClipsRunning = () => there; HallowOverlay.ClipsReplay.Forget();
                var t0 = DateTime.Now;
                Ok(HallowOverlay.ClipsReplay.Read(t0) == null, "no file: nothing");
                File.WriteAllText(f, Clips118("true", "null", "60"));
                Ok(HallowOverlay.ClipsReplay.Read(t0.AddSeconds(1)) == null, "looked at every 3 s at most");
                var st = HallowOverlay.ClipsReplay.Read(t0.AddSeconds(3)); Ok(st != null && st.Recording, "...then reads recording");
                there = false; Ok(HallowOverlay.ClipsReplay.Read(t0.AddSeconds(6)) != null, "the pipe is looked at every 10 s");
                Ok(HallowOverlay.ClipsReplay.Read(t0.AddSeconds(14)) == null, "Clips quit (its pipe is gone, the file still says recording): nothing");
                there = true; Ok(HallowOverlay.ClipsReplay.Read(t0.AddSeconds(25)) != null, "Clips back: shown again");
                File.WriteAllText(f, Clips118("false", "null", "60")); File.SetLastWriteTimeUtc(f, DateTime.UtcNow.AddSeconds(5));
                var off = HallowOverlay.ClipsReplay.Read(t0.AddSeconds(29)); Ok(off != null && HallowOverlay.ClipsReplay.Line(off) == null, "recording stops: the line goes");
                File.WriteAllText(f, "{broken"); File.SetLastWriteTimeUtc(f, DateTime.UtcNow.AddSeconds(10));
                Ok(HallowOverlay.ClipsReplay.Read(t0.AddSeconds(33)) == null, "a broken file: nothing, no error");
            }
            finally { HallowOverlay.ClipsReplay.File = oldFile; HallowOverlay.ClipsReplay.ClipsRunning = oldRun; HallowOverlay.ClipsReplay.Forget(); try { File.Delete(f); } catch { } }
            Ok(HallowOverlay.ClipsReplay.Pipe.StartsWith("HallowOverlayTest.FakeClips."), "tests use a fake Clips pipe name (HALLOW_CLIPS_PIPE)");
            // the panel
            var s = new OverlaySettings(); var x = new Sample { Cpu = 20, ClipsText = "Replay 60 s", ClipsIcon = HallowOverlay.ClipsReplay.RecIcon };
            var p = (FrameworkElement)Panel.Build(s, x, null, null); var tx = Texts(p);
            Ok(tx.Contains("Replay 60 s"), "panel: Replay 60 s");
            var ids = Stats.All.Select(a => a.Item1).ToList(); Ok(ids.IndexOf("clips") == ids.IndexOf("nowplaying") + 1 && ids.IndexOf("clips") < ids.IndexOf("timer"), "layout: clips sits right after now playing (before the Clock timer)");
            s.ClipsRec = false; Ok(!Texts((FrameworkElement)Panel.Build(s, x, null, null)).Contains("Replay 60 s"), "Clips replay off: nothing");
            s.ClipsRec = true; s.OnlyBad = true; Ok(!Texts((FrameworkElement)Panel.Build(s, x, null, null)).Contains("Replay 60 s"), "only when something's wrong: the replay line is hidden (nothing's wrong)");
            Ok(!Texts((FrameworkElement)Panel.Build(new OverlaySettings(), x, null, null, "Clip saved", false, true)).Contains("Replay 60 s"), "a message-only panel: no replay line");
            Ok(Icons.Make(HallowOverlay.ClipsReplay.RecIcon, 10, System.Windows.Media.Brushes.Red) != null, "the red dot icon exists");
        }

        // in the link suite: a fake Mixer answers the test copy's "invoke hush"; a fake Clips pipe makes its replay line count
        static void HushLinkCopy(Func<Dictionary<string, object>> status)
        {
            var got = new List<string>(); var th = FakeHubServer(HushLink.Pipe, l => "ok {\"msg\":\"Hushed\",\"hushed\":true}", got, 1);
            string r; Eq(0, Link.Send("invoke hush", out r), "invoke hush: ok");
            Dictionary<string, object> st = null; string msg = null; var until = DateTime.Now.AddSeconds(8);
            while (DateTime.Now < until) { st = status(); msg = st == null ? null : st["testMessage"] as string; if (msg == HushLink.OnText) break; Thread.Sleep(300); }
            th.Join(3000);
            Ok(got.Count == 1 && got[0] == "hush", "the fake Mixer got \"hush\" from the test copy");
            Eq(HushLink.OnText, msg, "the test copy flashes \"Hushed - only Chat\"");
            Ok(st != null && st.ContainsKey("testHushed") && (bool)st["testHushed"], "...and the badge is on right away (Mixer's reply)");
            Eq(0, Link.Send("hush off", out r), "\"hush off\" over the pipe: ok");
            until = DateTime.Now.AddSeconds(8); while (DateTime.Now < until) { st = status(); msg = st == null ? null : st["testMessage"] as string; if (msg == HushLink.NoMixer) break; Thread.Sleep(300); }
            Eq(HushLink.NoMixer, msg, "no Mixer pipe now: \"Hallow Mixer isn't running\"");
            // Clips: recording in its status.json, but no Clips pipe -> nothing; with the (fake) pipe -> "Replay 60 s"
            File.WriteAllText(Path.Combine(ClipsLink.Dir, "status.json"), Clips118("true", "null", "60"));
            Thread.Sleep(3500); st = status();
            Ok(st != null && st.ContainsKey("testClips") && st["testClips"] == null, "Clips says recording but its pipe is gone: no replay line");
            using (var fake = new NamedPipeServerStream(HallowOverlay.ClipsReplay.Pipe, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous))
            {
                string got2 = null; until = DateTime.Now.AddSeconds(15);
                while (DateTime.Now < until) { st = status(); got2 = st == null ? null : st["testClips"] as string; if (got2 != null) break; Thread.Sleep(500); }
                Eq("Replay 60 s", got2, "with Clips' pipe there: \"Replay 60 s\"");
            }
        }
    }
}
