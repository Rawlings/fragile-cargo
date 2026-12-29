using System.Collections.Generic;
using System.IO;
using System.Text;
using FragileCargo.Core.Audio;
using UnityEngine;

namespace FragileCargo.Game
{
    /// <summary>
    /// Audio audit: renders every synthesised sound (one-shots, engine loop, ambience bed, tyre layer) offline, writes each as a 16-bit WAV and a stats table
    /// (peak, RMS dB, DC offset, spectral centroid). Run with the <c>-audioaudit DIR</c> launch flag, or from the SynthClipTests test.
    /// </summary>
    public static class AudioAudit
    {
        public readonly struct Entry
        {
            public readonly string Category, Name;
            public readonly float[] Data;
            public readonly int Rate;
            public Entry(string category, string name, float[] data, int rate) { Category = category; Name = name; Data = data; Rate = rate; }
        }

        public static List<Entry> Collect()
        {
            var list = new List<Entry>();
            foreach (ImpactKind k in System.Enum.GetValues(typeof(ImpactKind))) Add(list, "impact", "Impact_" + k, SynthClips.Impact(k));
            foreach (UiBlipKind k in System.Enum.GetValues(typeof(UiBlipKind))) Add(list, "ui", "Blip_" + k, SynthClips.Blip(k));
            foreach (SurfaceKind s in System.Enum.GetValues(typeof(SurfaceKind))) Add(list, "foot", "Step_" + s, SynthClips.Footstep(s));
            foreach (AudioClip c in SfxPlayer.OwnedClips()) Add(list, "sfx", c.name, c);
            // Continuous layers: render 3 s through the real OnAudioFilterRead code at fixed targets.
            list.Add(Layer("ambience", "Ambience_riverside", ProceduralLayer.LayerMode.Ambience, 0.5f, 0.8f, 0.6f, 0.6f, 0f));
            list.Add(Layer("ambience", "Ambience_dry", ProceduralLayer.LayerMode.Ambience, 0.5f, 0f, 0.6f, 0.6f, 0f));
            list.Add(Layer("tyres", "Tyres_skid", ProceduralLayer.LayerMode.Tyres, 1f, 0.2f, 0.1f, 0f, 0f));
            list.Add(Layer("tyres", "Tyres_gravel_roll", ProceduralLayer.LayerMode.Tyres, 0f, 0.8f, 1f, 0f, 0f));
            return list;
        }

        private static void Add(List<Entry> l, string cat, string name, AudioClip c)
        {
            var d = new float[c.samples];
            c.GetData(d, 0);
            l.Add(new Entry(cat, name, d, c.frequency));
        }

        private static Entry Layer(string cat, string name, ProceduralLayer.LayerMode mode, float a, float b, float c, float d, float gain)
        {
            var go = new GameObject("AuditLayer") { hideFlags = HideFlags.HideAndDontSave };
            go.AddComponent<AudioSource>();
            var l = go.AddComponent<ProceduralLayer>();
            l.Mode = mode; l.A = a; l.B = b; l.C = c; l.D = d; l.Gain = 1f;
            l.Reinit(48000);
            const int rate = 48000, frames = rate * 3;
            var buf = new float[frames * 2];
            for (int i = 0; i < buf.Length; i += 4096 * 2) { var chunk = new float[System.Math.Min(4096 * 2, buf.Length - i)]; l.Render(chunk, 2); System.Array.Copy(chunk, 0, buf, i, chunk.Length); }
            var mono = new float[frames];
            for (int i = 0; i < frames; i++) mono[i] = 0.5f * (buf[2 * i] + buf[2 * i + 1]);
            Object.DestroyImmediate(go);
            return new Entry(cat, name, mono, rate);
        }

        /// <summary>Writes WAVs + audio-audit.txt into <paramref name="dir"/> and returns the table text.</summary>
        public static string Dump(string dir)
        {
            Directory.CreateDirectory(dir);
            var sb = new StringBuilder("name | category | seconds | peak | rms dB | dc | centroid Hz\n");
            foreach (Entry e in Collect())
            {
                WriteWav(Path.Combine(dir, e.Name + ".wav"), e.Data, e.Rate);
                AudioStats s = AudioStats.Analyse(e.Data, e.Data.Length, e.Rate);
                sb.AppendLine($"{e.Name} | {e.Category} | {s.Seconds:0.00} | {s.Peak:0.00} | {s.RmsDb:0.0} | {s.Dc:0.0000} | {s.CentroidHz:0}");
            }

            File.WriteAllText(Path.Combine(dir, "audio-audit.txt"), sb.ToString());
            return sb.ToString();
        }

        public static void WriteWav(string path, float[] d, int rate)
        {
            using (var w = new BinaryWriter(File.Create(path)))
            {
                w.Write(Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + d.Length * 2); w.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
                w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(rate); w.Write(rate * 2); w.Write((short)2); w.Write((short)16);
                w.Write(Encoding.ASCII.GetBytes("data")); w.Write(d.Length * 2);
                foreach (float v in d) w.Write((short)(Mathf.Clamp(v, -1f, 1f) * 32767f));
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void MaybeRun()
        {
            string[] a = System.Environment.GetCommandLineArgs();
            int i = System.Array.IndexOf(a, "-audioaudit");
            if (i < 0 || i + 1 >= a.Length) return;
            Debug.Log("[Audio] audit written to " + a[i + 1] + "\n" + Dump(a[i + 1]));
        }
    }
}
