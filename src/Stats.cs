// Hallow Overlay - settings (%APPDATA%\HallowOverlay\overlay.json) and the numbers it shows, read in the background once a second.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Threading;
using System.Web.Script.Serialization;

namespace HallowOverlay
{
    [DataContract]
    public class OverlaySettings
    {
        [DataMember] public string Corner = "tl";        // 1.0-1.14: tl, tr, bl, br (still written: the corner nearest the spot)
        // 1.15 spot: one of 9 (tl tc tr ml mc mr bl bc br), the edge offset (1/96 inch), a dragged offset (fraction of the screen) and the screen
        [DataMember] public string Anchor = "tl";
        [DataMember] public double Margin = Placement.DefaultMargin, OffX = 0, OffY = 0;
        [DataMember] public string Screen = "", ScreenId = "", ScreenName = "";   // device name (\\.\DISPLAY2), monitor id, its name then ("" = main screen)
        [DataMember] public bool OwnSpot = false;        // a game's own look: its own spot (false = "use my usual spot")
        [DataMember] public double Scale = 1;
        [DataMember] public double Opacity = 0.85;
        [DataMember] public bool Row = true;             // one line (true) or a column
        [DataMember] public bool OnlyInGame = true;      // show only while a game is running
        [DataMember] public bool Cpu = true, Gpu = true, GpuTemp = true, Ram = true, Ping = true, Clock = true, Session = true, MicWarn = true, Game = false;
        [DataMember] public bool Fps = true;             // frames per second and 1% low (when Windows allows reading them)
        [DataMember] public string PingHost = "1.1.1.1";
        [DataMember] public bool Hotkey = true;          // 1.0-1.13: Ctrl+Shift+O / Ctrl+Shift+F9 on or off (read once into Hotkeys)
        [DataMember] public Dictionary<string, string> Hotkeys;   // your own hotkeys by action ("" = off); null / missing = the defaults
        [DataMember] public bool TrayOnClose = true;
        [DataMember] public List<string> OffGames = new List<string>();   // games the overlay stays off in (set by Hallow Hub through the link)
        [DataMember] public string LastSeenVersion = "";
        [DataMember] public bool OnlyBad = false;        // only show a stat when it's in trouble
        [DataMember] public bool LossJitter = true;      // packet loss and jitter next to ping
        [DataMember] public bool NowPlaying = true;      // the song / video playing (from Hallow Mixer)
        [DataMember] public bool GpuClocks = false, GpuPower = false, Vram = false;   // NVIDIA: core / memory clocks, power draw, VRAM
        [DataMember] public List<StatStyle> Styles;      // layout editor: order, labels, colours, graphs (null = normal)
        [DataMember] public string TextSize = "m";        // s, m, l, xl
        [DataMember] public bool FrameGraph = false; [DataMember] public string GraphSize = "m";   // frame-time graph: s, m, l
        [DataMember] public bool Server = true, Traffic = false;   // the game's server (region, ping, loss, stalls); the game's up / down traffic
        [DataMember] public bool AutoUpdate = true; [DataMember] public string LastUpdateCheck = "", ToldUpdate = "";   // look for updates once a day (always asks first)
        [DataMember] public bool Fps01 = false;
        [DataMember] public bool LogCsv = false;         // every stat once a second to Documents\Hallow Overlay\Logs while a game runs          // 0.1% low next to FPS
        [DataMember] public bool UseHallowAccent = true; // the accent colour picked in Hallow Toolkit
        [DataMember] public string ColorMode = "follow"; // 1.20: the settings windows' look - "follow" (Hallow Toolkit's light / dark), "light" or "dark"
        [DataMember] public string LastCrashShown = ""; // the crash report the notice was shown for
        [DataMember] public bool UseHallowIcon = true;   // let Hallow Hub show one tray icon for all Hallow apps
        [DataMember] public bool HideServerIp = true;    // show the region, never the server's IP (for streaming)
        [DataMember] public double HotGpu = 80, HighPing = 80, RamFull = 85;   // "in trouble" from: GPU °C, ping ms, RAM % used
        [DataMember] public string GearChips = "low";   // 1.22: Hallow Gear battery chips on the panel: "always", "low" (only when low), "off"
        [DataMember] public bool ClockTimer = true;      // 1.26: Hallow Clock's next countdown / "Time's up" / an alarm within the hour (part of the look)
        [DataMember] public bool HushBadge = true;       // 1.28: a small "Hushed" badge while Hallow Mixer 3.31 hushes everything but Chat (part of the look)
        [DataMember] public bool ClipsRec = true;        // 1.28: Hallow Clips' instant replay ("Replay 60 s" with a red dot, "Clips paused for ...") (part of the look)
        // Games with their own corner, size and stats (by game name). Everything above "PingHost" is the look; the rest is global.
        [DataMember(EmitDefaultValue = false)] public Dictionary<string, OverlaySettings> PerGame = new Dictionary<string, OverlaySettings>();
        [OnDeserializing] void D(StreamingContext c)
        {
            Corner = "tl"; Anchor = null; Margin = Placement.DefaultMargin; OffX = OffY = 0; Screen = ScreenId = ScreenName = ""; OwnSpot = false; Scale = 1; Opacity = 0.85; Row = true; OnlyInGame = true; Cpu = Gpu = GpuTemp = Ram = Ping = Clock = Session = MicWarn = true; Game = false; Fps = true; PingHost = "1.1.1.1"; Hotkey = true; Hotkeys = null; TrayOnClose = true;
            OffGames = new List<string>(); LastSeenVersion = "1.0";   // a settings file without it was written by 1.0
            GpuClocks = GpuPower = Vram = FrameGraph = false; Styles = null; TextSize = "m"; GraphSize = "m"; OnlyBad = false; LossJitter = true; NowPlaying = true; Server = true; Traffic = false; HideServerIp = true; UseHallowIcon = true; UseHallowAccent = true; ColorMode = "follow"; LastCrashShown = ""; AutoUpdate = true; LastUpdateCheck = ""; ToldUpdate = ""; Fps01 = false; LogCsv = false; HotGpu = 80; HighPing = 80; RamFull = 85; GearChips = "low"; ClockTimer = true; HushBadge = true; ClipsRec = true; PerGame = null;
        }
        [OnDeserialized] void Fix(StreamingContext c)
        {
            if (OffGames == null) OffGames = new List<string>();
            if (Hotkeys == null && !Hotkey) Hotkeys = new Dictionary<string, string> { { "toggle", "" }, { "bench", "" } };   // hotkeys were turned off before 1.14
        }

        // A copy of the look for a game's own settings (no global lists inside).
        public OverlaySettings LookCopy() { var l = (OverlaySettings)MemberwiseClone(); l.PerGame = null; l.OwnSpot = false; l.Hotkeys = null; l.OffGames = new List<string>(); l.Styles = Styles == null ? null : Styles.Select(x => x.Copy()).ToList(); return l; }
        // The settings a game's own look is stored under (case-insensitive), or null.
        public string PerGameKey(string game)
        {
            if (game == null || PerGame == null) return null;
            foreach (var k in PerGame.Keys) if (string.Equals(k, game, StringComparison.OrdinalIgnoreCase)) return k;
            return null;
        }
        // What the panel looks like over this game: its own look if it has one (with the global "in trouble" limits), else the normal one.
        public OverlaySettings LookFor(string game)
        {
            var k = PerGameKey(game); if (k == null) return this;
            var own = PerGame[k].OwnSpot; var l = PerGame[k].LookCopy(); l.HotGpu = HotGpu; l.HighPing = HighPing; l.RamFull = RamFull;
            if (own) l.OwnSpot = true; else Placement.CopySpot(this, l);   // "use my usual spot"
            return l;
        }
        // HALLOW_OVERLAY_DIR (developer tests, 1.19): a test copy with its own data folder, pipe and single-instance names
        public static string TestDir { get { var e = Environment.GetEnvironmentVariable("HALLOW_OVERLAY_DIR"); return string.IsNullOrEmpty(e) ? null : e; } }
        public static string Dir { get { return TestDir ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "HallowOverlay"); } }
        public static string FilePath { get { return Path.Combine(Dir, "overlay.json"); } }
        public static bool Frozen;
        public static OverlaySettings Load() { return Load(FilePath); }
        public static OverlaySettings Load(string path)
        {
            try { if (File.Exists(path)) using (var f = File.OpenRead(path)) { var s = (OverlaySettings)new DataContractJsonSerializer(typeof(OverlaySettings)).ReadObject(f); if (s != null) { if (s.PerGame == null) s.PerGame = new Dictionary<string, OverlaySettings>(); Placement.Migrate(s); return s; } } } catch { }
            return new OverlaySettings();
        }
        public bool Save() { return Frozen || Save(FilePath); }
        // 1.19: atomic - written to overlay.json.tmp, then swapped in, so a crash, a kill or a full disk mid-write never leaves
        // a cut-off file (which loaded as "no settings" and put the panel back top left). A failed save is retried once.
        public bool Save(string path)
        {
            for (int attempt = 0; attempt < 2; attempt++)
            {
                try
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(path)); var tmp = path + ".tmp";
                    using (var f = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None)) { new DataContractJsonSerializer(typeof(OverlaySettings)).WriteObject(f, this); f.Flush(true); }
                    if (File.Exists(path)) File.Replace(tmp, path, null, true); else File.Move(tmp, path);
                    return true;
                }
                catch { Thread.Sleep(60); }
            }
            return false;
        }
    }

    public class Sample
    {
        public double Cpu = -1, RamUsedGB = -1, RamTotalGB = -1, Gpu = -1, GpuTemp = -1, PingMs = -1, Fps = -1, FpsLow = -1, FpsLow01 = -1, LossPct = -1, JitterMs = -1;
        public bool MicMuted, MixerOn;
        public double BenchSeconds = -1;   // a benchmark is running (seconds so far)
        public double GpuClock = -1, MemClock = -1, PowerW = -1, PowerLimitW = -1, VramUsedMB = -1, VramTotalMB = -1;   // NVIDIA
        public double[] FrameMs; public int FrameCount;   // the last few seconds of frame times (for the graph), oldest first
        public string ServerLabel; public double ServerMs = -1, ServerLoss = -1, UpKbps = -1, DownKbps = -1; public bool ServerApprox; public int Stalls;   // the game's server (from NetMonitor)
        public string NowPlaying;   // "Artist - Title" while something plays (Hallow Mixer), else null; "Advertisement" / "Ad muted" (1.24)
        public bool AdMuted;        // 1.24: Hallow Mixer is muting a Spotify ad right now
        public List<GearChip> Gear; public string GearAlert; public int GearAlertLevel = 1;   // 1.22: Hallow Gear's battery chips and its held low-battery alert
        public string ClockText, ClockIcon; public int ClockLevel;   // 1.26: Hallow Clock's line ("12:34", "Time's up", "Alarm 21:30"), its icon, 1 = amber
        public string SleepText; public int SleepLevel;              // 1.27: Hallow Clock 1.6's sleep timer ("Sleep 24:59", "Sleep after this game"), 1 = amber
        public bool Hushed;                                          // 1.28: Hallow Mixer has everything but Chat hushed
        public string ClipsText, ClipsIcon;                          // 1.28: Hallow Clips' replay ("Replay 60 s", "Clips paused for Discord Clips")
        public Sample Copy() { return (Sample)MemberwiseClone(); }
    }

    // Everything is read off the game's thread and off the overlay's thread; the overlay just shows the latest Sample.
    public class Sampler
    {
        [StructLayout(LayoutKind.Sequential)]
        class MEMORYSTATUSEX { public uint dwLength = 64; public uint dwMemoryLoad; public ulong ullTotalPhys, ullAvailPhys, ullTotalPageFile, ullAvailPageFile, ullTotalVirtual, ullAvailVirtual, ullAvailExtendedVirtual; }
        [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx([In, Out] MEMORYSTATUSEX m);

        readonly object gate = new object(); Sample last = new Sample();
        public Sample Latest { get { lock (gate) return last; } }
        public string PingHost = "1.1.1.1";
        double gpu = -1, gpuTemp = -1, gpuClock = -1, memClock = -1, power = -1, powerLimit = -1, vramUsed = -1, vramTotal = -1; Process smi; volatile bool stop;

        public void Start()
        {
            EndOrphans(); StartSmi();
            new Thread(Loop) { IsBackground = true, Priority = ThreadPriority.BelowNormal, Name = "overlay stats" }.Start();
        }
        public void Stop() { stop = true; try { if (smi != null && !smi.HasExited) smi.Kill(); } catch { } }

        // nvidia-smi goes into a job that Windows closes when Overlay ends - even when it's killed - so it never keeps running alone.
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr CreateJobObject(IntPtr attrs, string name);
        [DllImport("kernel32.dll")] static extern bool SetInformationJobObject(IntPtr job, int cls, IntPtr info, uint len);
        [DllImport("kernel32.dll")] static extern bool AssignProcessToJobObject(IntPtr job, IntPtr process);
        static IntPtr job;
        static void KillWithUs(Process p)
        {
            try
            {
                if (job == IntPtr.Zero)
                {
                    job = CreateJobObject(IntPtr.Zero, null); if (job == IntPtr.Zero) return;
                    // JOBOBJECT_EXTENDED_LIMIT_INFORMATION (x64: 144 bytes), LimitFlags at 16 = JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE
                    int size = IntPtr.Size == 8 ? 144 : 112; var info = Marshal.AllocHGlobal(size);
                    try { for (int i = 0; i < size; i++) Marshal.WriteByte(info, i, 0); Marshal.WriteInt32(info, 16, 0x2000); SetInformationJobObject(job, 9, info, (uint)size); }
                    finally { Marshal.FreeHGlobal(info); }
                }
                AssignProcessToJobObject(job, p.Handle);
            }
            catch { }
        }
        // Older versions could leave their nvidia-smi running when Overlay was killed: end those (ours only - same query, owner gone).
        public static void EndOrphans()
        {
            try
            {
                using (var q = new System.Management.ManagementObjectSearcher("SELECT ProcessId, ParentProcessId, CommandLine FROM Win32_Process WHERE Name = 'nvidia-smi.exe'"))
                    foreach (System.Management.ManagementObject o in q.Get())
                    {
                        var cmd = o["CommandLine"] as string ?? "";
                        if (!cmd.Contains("--query-gpu=utilization.gpu,temperature.gpu") || !cmd.Contains("--format=csv,noheader,nounits -lms 1000")) continue;
                        int parent = Convert.ToInt32(o["ParentProcessId"]); bool alive;
                        try { using (var pp = Process.GetProcessById(parent)) alive = !pp.HasExited && pp.ProcessName.StartsWith("Hallow", StringComparison.OrdinalIgnoreCase); } catch { alive = false; }
                        if (alive) continue;
                        try { using (var dead = Process.GetProcessById(Convert.ToInt32(o["ProcessId"]))) dead.Kill(); } catch { }
                    }
            }
            catch { }
        }

        // nvidia-smi keeps running and prints one line a second (-lms), so nothing is started over and over
        void StartSmi()
        {
            var exe = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "nvidia-smi.exe"); if (!File.Exists(exe)) return;
            try
            {
                smi = new Process { StartInfo = new ProcessStartInfo(exe, "--query-gpu=utilization.gpu,temperature.gpu,clocks.gr,clocks.mem,power.draw,enforced.power.limit,memory.used,memory.total --format=csv,noheader,nounits -lms 1000") { UseShellExecute = false, RedirectStandardOutput = true, CreateNoWindow = true } };
                smi.OutputDataReceived += (s, e) =>
                {
                    if (e.Data == null) return; var p = e.Data.Split(','); double u, t;
                    if (p.Length >= 2 && double.TryParse(p[0].Trim(), out u) && double.TryParse(p[1].Trim(), out t)) { gpu = u; gpuTemp = t; }
                    // the rest may be "[N/A]" on some cards: each one on its own
                    Func<int, double> f = i => { double v; return p.Length > i && double.TryParse(p[i].Trim(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out v) ? v : -1; };
                    gpuClock = f(2); memClock = f(3); power = f(4); powerLimit = f(5); vramUsed = f(6); vramTotal = f(7);
                };
                smi.Start(); KillWithUs(smi); smi.BeginOutputReadLine();
            }
            catch { smi = null; }
        }

        void Loop()
        {
            PerformanceCounter cpu = null; try { cpu = new PerformanceCounter("Processor Information", "% Processor Utility", "_Total"); cpu.NextValue(); } catch { try { cpu = new PerformanceCounter("Processor", "% Processor Time", "_Total"); cpu.NextValue(); } catch { } }
            int tick = 0;
            new Thread(PingLoop) { IsBackground = true, Priority = ThreadPriority.BelowNormal, Name = "overlay ping" }.Start();
            new Thread(MixerLoop) { IsBackground = true, Priority = ThreadPriority.BelowNormal, Name = "overlay mixer" }.Start();
            new Thread(WinMediaLoop) { IsBackground = true, Priority = ThreadPriority.BelowNormal, Name = "overlay media" }.Start();
            while (!stop)
            {
                Thread.Sleep(1000); tick++;
                var s = new Sample();
                try { if (cpu != null) s.Cpu = Math.Min(100, cpu.NextValue()); } catch { }
                try { var m = new MEMORYSTATUSEX(); if (GlobalMemoryStatusEx(m)) { s.RamTotalGB = m.ullTotalPhys / 1073741824.0; s.RamUsedGB = (m.ullTotalPhys - m.ullAvailPhys) / 1073741824.0; } } catch { }
                s.Gpu = gpu; s.GpuTemp = gpuTemp; s.GpuClock = gpuClock; s.MemClock = memClock; s.PowerW = power; s.PowerLimitW = powerLimit; s.VramUsedMB = vramUsed; s.VramTotalMB = vramTotal;
                lock (gate) { s.PingMs = pingMs; s.LossPct = lossPct; s.JitterMs = jitterMs; s.MicMuted = muted; s.MixerOn = mixerOn; s.AdMuted = AdMutedNow(); s.NowPlaying = NowText(s.AdMuted); s.Hushed = HushedNow(); last = s; }
                if (smi != null && smi.HasExited && tick % 30 == 0) StartSmi();
            }
        }

        // One ping a second; packet loss and jitter over the last minute (jitter = average change between replies).
        double pingMs = -1, lossPct = -1, jitterMs = -1;
        void PingLoop()
        {
            var ping = new Ping(); var last = new Queue<long>();   // round trip ms, -1 = lost
            while (!stop)
            {
                var t0 = DateTime.UtcNow; long rtt = -1;
                try { var r = ping.Send(PingHost, 900); if (r.Status == IPStatus.Success) rtt = r.RoundtripTime; } catch { }
                last.Enqueue(rtt); while (last.Count > 60) last.Dequeue();
                var a = last.ToArray(); int lost = a.Count(v => v < 0);
                double jit = 0; int pairs = 0;
                for (int i = 1; i < a.Length; i++) if (a[i] >= 0 && a[i - 1] >= 0) { jit += Math.Abs(a[i] - a[i - 1]); pairs++; }
                lock (gate)
                {
                    pingMs = rtt;
                    lossPct = a.Length >= 10 ? lost * 100.0 / a.Length : -1;
                    jitterMs = pairs >= 5 ? jit / pairs : -1;
                }
                var wait = 1000 - (int)(DateTime.UtcNow - t0).TotalMilliseconds; if (wait > 0) Thread.Sleep(wait);
            }
        }

        // ---- Hallow Mixer's local API: is the mic muted, and what's playing?
        // Mixer 3.14+ has GET /api/wait?rev=<n>: it answers as soon as something changes (or after 25 s), so the MIC MUTED warning
        // shows up at once. Older Mixers answer 404 there: then /state is asked every 2 seconds, like before.
        public static string MixerApiFile = Path.Combine(NowPlaying.MixerDir, "api.json");   // 1.24: HALLOW_MIXER_DIR for test copies
        bool muted, mixerOn; MixerState mixerNow;
        // 1.24: Mixer mutes a Spotify ad: its status.json says so as soon as an ad starts or ends; its API (which may wait up to 25 s) otherwise
        bool AdMutedNow()
        {
            if (Snap.On) return false;
            bool? file = NowPlaying.AdMutedNow(DateTime.Now);
            if (file.HasValue) return file.Value;
            return mixerOn && mixerNow != null && mixerNow.AdMuted;
        }
        // 1.28: Hallow Mixer 3.31's hush - its API, else its status.json, else (for 5 s) what it replied to our own "hush"
        bool? replied; DateTime repliedUntil;
        bool HushedNow()
        {
            if (Snap.On) return false;
            var r = DateTime.UtcNow < repliedUntil ? replied : null;
            return HushLink.Pick(mixerOn, mixerNow, r.HasValue || (mixerOn && mixerNow != null && mixerNow.HasHushField) ? null : NowPlaying.HushedNow(DateTime.Now), r);
        }
        public void Replied(bool? hushed)
        {
            lock (gate) { replied = hushed; repliedUntil = DateTime.UtcNow.AddSeconds(5); if (hushed.HasValue && last.Hushed != hushed.Value) { var s = last.Copy(); s.Hushed = hushed.Value; last = s; } }
        }
        // what the panel says (under the lock)
        string NowText(bool adMuted)
        {
            if (mixerOn) return mixerNow == null ? (adMuted ? NowPlaying.AdMutedText : null) : NowPlaying.Display(mixerNow.Title, mixerNow.Artist, mixerNow.Playing, adMuted);
            return NowPlaying.Display(winNow, adMuted);
        }
        void MixerLoop()
        {
            var js = new JavaScriptSerializer(); int rev = 0; string waitFor = null;   // waitFor: the api.json the wait call works with (null = not tried yet / unknown)
            string noWait = null;   // the api.json whose Mixer answered 404 to /api/wait
            while (!stop)
            {
                string port = null, key = null, file = null;
                try { if (File.Exists(MixerApiFile)) { file = File.ReadAllText(MixerApiFile); var a = js.Deserialize<Dictionary<string, object>>(file); port = Convert.ToString(a["port"]); key = a["key"] as string; } } catch { }
                if (port == null || key == null) { SetMixer(false, false, null); rev = 0; Thread.Sleep(2000); continue; }
                bool useWait = file != noWait;
                if (file != waitFor) { rev = 0; waitFor = file; }   // Mixer restarted: start over
                var t0 = DateTime.UtcNow;
                try
                {
                    var req = (HttpWebRequest)WebRequest.Create("http://127.0.0.1:" + port + (useWait ? "/api/wait?rev=" + rev : "/state"));
                    req.Headers["X-Hallow-Key"] = key; req.Proxy = null; req.KeepAlive = false;
                    req.Timeout = req.ReadWriteTimeout = useWait ? 32000 : 1500;
                    using (var r = req.GetResponse()) using (var rd = new StreamReader(r.GetResponseStream()))
                    {
                        var st = NowPlaying.ParseMixer(rd.ReadToEnd()); if (st == null) throw new InvalidDataException("not JSON");
                        SetMixer(true, st.MicMuted, st);
                        int newRev = st.Rev >= 0 ? st.Rev : rev;
                        if (useWait && newRev == rev && (DateTime.UtcNow - t0).TotalMilliseconds < 500) Thread.Sleep(1000);   // answered at once with nothing new: don't spin
                        rev = newRev;
                    }
                    if (!useWait) Thread.Sleep(2000);
                }
                catch (WebException e)
                {
                    var hr = e.Response as HttpWebResponse;
                    if (useWait && hr != null && hr.StatusCode == HttpStatusCode.NotFound) { noWait = file; continue; }   // older Mixer: poll /state
                    SetMixer(false, false, null); rev = 0; Thread.Sleep(2000);
                }
                catch { SetMixer(false, false, null); rev = 0; Thread.Sleep(2000); }
            }
        }
        // Without Hallow Mixer: what's playing, straight from Windows (Spotify, a browser, any media app), every 2 seconds.
        MediaInfo winNow;
        void WinMediaLoop()
        {
            while (!stop)
            {
                bool on; lock (gate) on = mixerOn;
                var now = on ? null : WinMedia.ReadInfo();
                lock (gate)
                {
                    winNow = now;
                    if (!mixerOn) { var ad = AdMutedNow(); var text = NowText(ad); if (text != last.NowPlaying || ad != last.AdMuted) { var s = last.Copy(); s.NowPlaying = text; s.AdMuted = ad; last = s; } }
                }
                Thread.Sleep(2000);
            }
        }
        void SetMixer(bool on, bool m, MixerState now)
        {
            lock (gate)
            {
                mixerOn = on; muted = m; mixerNow = now;
                if (now != null && now.HasHushField) replied = null;   // 1.28: Mixer's own word wins over our reply as soon as it has one
                var ad = AdMutedNow(); var text = NowText(ad); var hu = HushedNow();
                bool changed = on != last.MixerOn || m != last.MicMuted || text != last.NowPlaying || ad != last.AdMuted || hu != last.Hushed;
                if (changed) { var s = last.Copy(); s.MixerOn = on; s.MicMuted = m; s.NowPlaying = text; s.AdMuted = ad; s.Hushed = hu; last = s; }   // show it now, not at the next second
            }
        }
    }
}
