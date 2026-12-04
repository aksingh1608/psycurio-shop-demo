using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace PsyCurio.ExposureLab
{
    /// <summary>What the voice reads: plain text, and for the receipt only the total and the closing line.</summary>
    public static class SpeechText
    {
        public static string From(string bubbleText)
        {
            if (string.IsNullOrWhiteSpace(bubbleText)) return null;
            string plain = Regex.Replace(bubbleText, "<[^>]+>", "");
            string[] lines = plain.Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0).ToArray();
            int total = Array.FindIndex(lines, l => l.StartsWith("Total"));
            if (total >= 0) lines = lines.Skip(total).ToArray();
            string text = string.Join(" ", lines).Replace("\u20AC", " euros").Replace("\u2013", ",").Replace("\u2014", ",");
            return Regex.Replace(text, @"\s+", " ").Trim();
        }
    }

    /// <summary>
    /// Optional spoken shopkeeper lines with the system voice (off by default, desktop only):
    /// spd-say or espeak-ng on Linux, say on macOS, System.Speech through PowerShell on Windows.
    /// The text goes in on stdin (or an environment variable for PowerShell), never as a command
    /// argument. Runs in the background, never blocks, and a new line stops the previous one.
    /// No voice found, or Android: the toggle is disabled.
    /// </summary>
    public class SpokenLines : MonoBehaviour
    {
        private enum Backend { None, SpdSay, EspeakNg, Say, PowerShell }

        private ExposureModule module;
        private Backend backend;
        private Process current;

        public bool Available => backend != Backend.None;
        public bool Enabled { get; private set; }
        public string VoiceName => backend switch
        {
            Backend.SpdSay => "spd-say",
            Backend.EspeakNg => "espeak-ng",
            Backend.Say => "say",
            Backend.PowerShell => "Windows speech",
            _ => "none",
        };

        public event Action Changed;

        public void Init(ExposureModule owner)
        {
            module = owner;
            backend = Detect();
            if (module.Shop != null) module.Shop.Activity.Spoke += OnSpoke;
        }

        public void SetEnabled(bool on)
        {
            if (on && !Available) return;
            if (on == Enabled) return;
            Enabled = on;
            if (!on) Stop();
            module.Logger.Log?.LogSetting("spoken_lines", on ? "on" : "off");
            Changed?.Invoke();
        }

        private void OnSpoke(string bubbleText)
        {
            if (!Enabled) return;
            string text = SpeechText.From(bubbleText);
            if (!string.IsNullOrEmpty(text)) Speak(text);
        }

        private static Backend Detect()
        {
            switch (Application.platform)
            {
                case RuntimePlatform.LinuxEditor:
                case RuntimePlatform.LinuxPlayer:
                    if (OnPath("spd-say")) return Backend.SpdSay;
                    if (OnPath("espeak-ng")) return Backend.EspeakNg;
                    return Backend.None;
                case RuntimePlatform.OSXEditor:
                case RuntimePlatform.OSXPlayer:
                    return File.Exists("/usr/bin/say") ? Backend.Say : Backend.None;
                case RuntimePlatform.WindowsEditor:
                case RuntimePlatform.WindowsPlayer:
                    return OnPath("powershell.exe") ? Backend.PowerShell : Backend.None;
                default:
                    return Backend.None; // Android and everything else: no-op
            }
        }

        private static bool OnPath(string exe)
        {
            string path = Environment.GetEnvironmentVariable("PATH") ?? "";
            return path.Split(Path.PathSeparator).Any(dir => !string.IsNullOrEmpty(dir) && File.Exists(Path.Combine(dir, exe)));
        }

        private void Speak(string text)
        {
            Stop();
            try
            {
                ProcessStartInfo info = backend switch
                {
                    Backend.SpdSay => Info("spd-say", "-e"),
                    Backend.EspeakNg => Info("espeak-ng", "--stdin"),
                    Backend.Say => Info("/usr/bin/say", ""),
                    _ => Info("powershell.exe", "-NoProfile -NonInteractive -Command \"Add-Type -AssemblyName System.Speech; " +
                                                "(New-Object System.Speech.Synthesis.SpeechSynthesizer).Speak($env:PSYCURIO_TTS_TEXT)\""),
                };
                if (backend == Backend.PowerShell) info.EnvironmentVariables["PSYCURIO_TTS_TEXT"] = text;
                else info.RedirectStandardInput = true;
                if (backend == Backend.SpdSay) info.RedirectStandardOutput = true; // -e echoes the text; keep it out of the log

                current = Process.Start(info);
                if (current != null && backend != Backend.PowerShell)
                {
                    current.StandardInput.WriteLine(text);
                    current.StandardInput.Close();
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[SpokenLines] Voice unavailable ({e.GetType().Name}); turning spoken lines off.");
                backend = Backend.None;
                Enabled = false;
                Changed?.Invoke();
            }
        }

        private static ProcessStartInfo Info(string file, string args) => new ProcessStartInfo(file, args)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
        };

        /// <summary>Stops the line being spoken (spd-say queues in a daemon, so it is cancelled there).</summary>
        private void Stop()
        {
            try
            {
                if (current != null && !current.HasExited) current.Kill();
            }
            catch (Exception) { }
            current = null;
            if (backend == Backend.SpdSay)
            {
                try { Process.Start(Info("spd-say", "-C"))?.Dispose(); }
                catch (Exception) { }
            }
        }

        private void OnDestroy()
        {
            Stop();
            if (module != null && module.Shop != null) module.Shop.Activity.Spoke -= OnSpoke;
        }
    }
}
