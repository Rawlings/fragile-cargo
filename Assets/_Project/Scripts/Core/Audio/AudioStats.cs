using System;

namespace FragileCargo.Core.Audio
{
    /// <summary>Waveform health numbers for the audio audit (pure maths, no engine): peak, RMS, DC offset, spectral centroid, silence.</summary>
    public readonly struct AudioStats
    {
        public readonly float Peak, Rms, Dc, CentroidHz, Seconds, TailPeak;
        public readonly bool Finite;

        public AudioStats(float peak, float rms, float dc, float centroidHz, float seconds, float tailPeak, bool finite)
        { Peak = peak; Rms = rms; Dc = dc; CentroidHz = centroidHz; Seconds = seconds; TailPeak = tailPeak; Finite = finite; }

        public float RmsDb => 20f * (float)Math.Log10(Math.Max(1e-6f, Rms));

        public static AudioStats Analyse(float[] d, int count, int rate)
        {
            double sum = 0, sq = 0; float peak = 0f, tail = 0f; bool finite = true;
            for (int i = 0; i < count; i++)
            {
                float v = d[i];
                if (float.IsNaN(v) || float.IsInfinity(v)) { finite = false; continue; }
                sum += v; sq += (double)v * v; peak = Math.Max(peak, Math.Abs(v));
                if (i >= count - 8) tail = Math.Max(tail, Math.Abs(v));
            }

            return new AudioStats(peak, (float)Math.Sqrt(sq / Math.Max(1, count)), (float)(sum / Math.Max(1, count)), Centroid(d, count, rate), count / (float)rate, tail, finite);
        }

        /// <summary>Magnitude-weighted mean frequency over up to 8 windows of 1024 samples (naive radix-2 FFT).</summary>
        public static float Centroid(float[] d, int count, int rate)
        {
            const int N = 1024;
            if (count < N) return 0f;
            var re = new double[N]; var im = new double[N];
            double num = 0, den = 0;
            int windows = Math.Min(8, count / N);
            for (int w = 0; w < windows; w++)
            {
                int start = windows == 1 ? 0 : (int)((long)(count - N) * w / (windows - 1));
                for (int i = 0; i < N; i++) { re[i] = d[start + i] * (0.5 - 0.5 * Math.Cos(2 * Math.PI * i / N)); im[i] = 0; }
                Fft(re, im);
                for (int k = 1; k < N / 2; k++) { double m = Math.Sqrt(re[k] * re[k] + im[k] * im[k]); num += m * k * rate / N; den += m; }
            }

            return den < 1e-9 ? 0f : (float)(num / den);
        }

        private static void Fft(double[] re, double[] im)
        {
            int n = re.Length;
            for (int i = 1, j = 0; i < n; i++)
            {
                int bit = n >> 1;
                for (; (j & bit) != 0; bit >>= 1) j ^= bit;
                j ^= bit;
                if (i < j) { double t = re[i]; re[i] = re[j]; re[j] = t; t = im[i]; im[i] = im[j]; im[j] = t; }
            }

            for (int len = 2; len <= n; len <<= 1)
            {
                double ang = -2 * Math.PI / len;
                for (int i = 0; i < n; i += len)
                    for (int k = 0; k < len / 2; k++)
                    {
                        double wr = Math.Cos(ang * k), wi = Math.Sin(ang * k);
                        int a = i + k, b = i + k + len / 2;
                        double xr = re[b] * wr - im[b] * wi, xi = re[b] * wi + im[b] * wr;
                        re[b] = re[a] - xr; im[b] = im[a] - xi; re[a] += xr; im[a] += xi;
                    }
            }
        }
    }
}
