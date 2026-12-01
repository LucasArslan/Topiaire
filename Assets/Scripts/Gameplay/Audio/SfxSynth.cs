using System;

namespace Topiaire.Gameplay
{
    /// <summary>Bruitages du jeu.</summary>
    public enum SfxId
    {
        Drill,
        Impact,
        Swallow,
        Gem,
        Jump,
        Hurt,
        Refuse,
        Click,
        Tick,
        Victory,
        Defeat,
        Combo,
        Bonus,
    }

    /// <summary>
    /// Bruitages synthétisés (aucun fichier audio) : formes d'onde simples, enveloppes, bruit pseudo-aléatoire à
    /// graine fixe (rendu identique à chaque appel). Chaque son est normalisé à son niveau crête puis adouci au début
    /// et à la fin (aucun clic).
    /// </summary>
    public static class SfxSynth
    {
        public const int SampleRate = 44100;
        private const double TwoPi = Math.PI * 2.0;

        /// <summary>Échantillons mono, dans [−1, 1], à <see cref="SampleRate"/> Hz.</summary>
        public static float[] Render(SfxId id)
        {
            switch (id)
            {
                case SfxId.Drill: return Finish(Drill(), 0.6f);
                case SfxId.Impact: return Finish(Impact(), 0.9f);
                case SfxId.Swallow: return Finish(Swallow(), 0.7f);
                case SfxId.Gem: return Finish(Gem(), 0.55f);
                case SfxId.Jump: return Finish(Jump(), 0.45f);
                case SfxId.Hurt: return Finish(Hurt(), 0.6f);
                case SfxId.Refuse: return Finish(Refuse(), 0.5f);
                case SfxId.Click: return Finish(Click(), 0.35f);
                case SfxId.Tick: return Finish(Tick(), 0.4f);
                case SfxId.Victory: return Finish(Victory(), 0.6f);
                case SfxId.Defeat: return Finish(Defeat(), 0.55f);
                case SfxId.Combo: return Finish(Combo(), 0.5f);
                case SfxId.Bonus: return Finish(Bonus(), 0.55f);
                default: throw new ArgumentOutOfRangeException(nameof(id), id, null);
            }
        }

        // ---------- Sons ----------

        /// <summary>Foreuse : grondement qui descend (150 → 70 Hz), bruit grave et vrombissement.</summary>
        private static float[] Drill()
        {
            const double duration = 0.42;
            var s = new float[Len(duration)];
            var noise = new Noise(17);
            double phase = 0, lp = 0;
            for (int i = 0; i < s.Length; i++)
            {
                double t = Time(i), k = t / duration;
                phase += TwoPi * (150 - 80 * k) / SampleRate;
                double body = Math.Sin(phase) + 0.5 * Math.Sin(2 * phase) + 0.33 * Math.Sin(3 * phase);
                lp += 0.18 * (noise.Next() - lp);
                double tremolo = 0.75 + 0.25 * Math.Sin(TwoPi * 32 * t);
                double env = Math.Min(1, t / 0.015) * (k > 0.7 ? (1 - k) / 0.3 : 1);
                s[i] = (float)((0.45 * body + 1.4 * lp) * tremolo * env);
            }
            return s;
        }

        /// <summary>Impact de fermeture : coup sourd (100 → 45 Hz) et craquement bref.</summary>
        private static float[] Impact()
        {
            var s = new float[Len(0.38)];
            var noise = new Noise(29);
            double phase = 0, lp = 0;
            for (int i = 0; i < s.Length; i++)
            {
                double t = Time(i);
                phase += TwoPi * (45 + 55 * Math.Exp(-t / 0.05)) / SampleRate;
                lp += 0.3 * (noise.Next() - lp);
                s[i] = (float)(Math.Sin(phase) * Math.Exp(-t / 0.11) + 1.2 * lp * Math.Exp(-t / 0.025));
            }
            return s;
        }

        /// <summary>Alien avalé : « bloup » montant (260 → 820 Hz).</summary>
        private static float[] Swallow()
        {
            var s = new float[Len(0.22)];
            double phase = 0;
            for (int i = 0; i < s.Length; i++)
            {
                double t = Time(i);
                phase += TwoPi * 260 * Math.Pow(820.0 / 260.0, Math.Min(1, t / 0.12)) / SampleRate;
                double env = Math.Min(1, t / 0.004) * Math.Exp(-t / 0.07);
                s[i] = (float)((Math.Sin(phase) + 0.3 * Math.Sin(2 * phase)) * env);
            }
            return s;
        }

        /// <summary>Gemme : tintement en trois notes (mi, si, mi aigus).</summary>
        private static float[] Gem()
        {
            var s = new float[Len(0.55)];
            for (int i = 0; i < s.Length; i++)
            {
                double t = Time(i);
                s[i] = (float)(Bell(t, 0.0, 1318.51, 0.10) + Bell(t, 0.07, 1975.53, 0.16) + 0.5 * Bell(t, 0.14, 2637.02, 0.12));
            }
            return s;
        }

        /// <summary>Saut-fusée : souffle qui s'éclaircit et petite note montante.</summary>
        private static float[] Jump()
        {
            const double duration = 0.34;
            var s = new float[Len(duration)];
            var noise = new Noise(41);
            double phase = 0, lp = 0, lp2 = 0;
            for (int i = 0; i < s.Length; i++)
            {
                double t = Time(i), k = t / duration;
                double cutoff = 0.04 + 0.25 * k;
                lp += cutoff * (noise.Next() - lp);
                lp2 += cutoff * (lp - lp2);
                phase += TwoPi * (180 + 420 * k) / SampleRate;
                double env = Math.Min(1, t / 0.04) * (1 - k) * (1 - k);
                s[i] = (float)((2.5 * lp2 + 0.25 * Math.Sin(phase)) * env);
            }
            return s;
        }

        /// <summary>Dégât : onde saturée qui chute (420 → 160 Hz) avec vibrato.</summary>
        private static float[] Hurt()
        {
            const double duration = 0.36;
            var s = new float[Len(duration)];
            double phase = 0;
            for (int i = 0; i < s.Length; i++)
            {
                double t = Time(i), k = t / duration;
                phase += TwoPi * (420 - 260 * k) * (1 + 0.04 * Math.Sin(TwoPi * 24 * t)) / SampleRate;
                double env = Math.Min(1, t / 0.006) * Math.Exp(-t / 0.13);
                s[i] = (float)(Math.Tanh(3 * Math.Sin(phase)) * env);
            }
            return s;
        }

        /// <summary>Forage refusé : deux bourdonnements graves et dissonants.</summary>
        private static float[] Refuse()
        {
            var s = new float[Len(0.27)];
            double p1 = 0, p2 = 0;
            for (int i = 0; i < s.Length; i++)
            {
                double t = Time(i);
                p1 += TwoPi * 150 / SampleRate;
                p2 += TwoPi * 113 / SampleRate;
                double gate = Gate(t, 0.0, 0.09) + Gate(t, 0.13, 0.22);
                s[i] = (float)((Math.Tanh(4 * Math.Sin(p1)) + 0.5 * Math.Tanh(4 * Math.Sin(p2))) * gate);
            }
            return s;
        }

        /// <summary>Clic d'interface.</summary>
        private static float[] Click()
        {
            var s = new float[Len(0.05)];
            for (int i = 0; i < s.Length; i++)
            {
                double t = Time(i);
                s[i] = (float)(Math.Sin(TwoPi * 1500 * t) * Math.Min(1, t / 0.001) * Math.Exp(-t / 0.012));
            }
            return s;
        }

        /// <summary>Tic du chrono (dernières secondes).</summary>
        private static float[] Tick()
        {
            var s = new float[Len(0.07)];
            for (int i = 0; i < s.Length; i++)
            {
                double t = Time(i);
                double env = Math.Min(1, t / 0.001) * Math.Exp(-t / 0.018);
                s[i] = (float)((Math.Sin(TwoPi * 980 * t) + 0.4 * Math.Sin(TwoPi * 1960 * t)) * env);
            }
            return s;
        }

        /// <summary>Victoire : arpège majeur do-mi-sol-do.</summary>
        private static float[] Victory()
        {
            double[] f = { 523.25, 659.25, 783.99, 1046.50 };
            var s = new float[Len(1.4)];
            for (int i = 0; i < s.Length; i++)
            {
                double t = Time(i), a = 0;
                for (int j = 0; j < f.Length; j++) a += Pluck(t, j * 0.11, f[j], j == f.Length - 1 ? 0.45 : 0.18);
                s[i] = (float)a;
            }
            return s;
        }

        /// <summary>Défaite : trois notes descendantes (sol, mi bémol, do).</summary>
        private static float[] Defeat()
        {
            double[] f = { 392.00, 311.13, 261.63 };
            var s = new float[Len(1.2)];
            for (int i = 0; i < s.Length; i++)
            {
                double t = Time(i), a = 0;
                for (int j = 0; j < f.Length; j++) a += Pluck(t, j * 0.2, f[j], j == f.Length - 1 ? 0.4 : 0.2);
                s[i] = (float)a;
            }
            return s;
        }

        /// <summary>Combo : carillon montant rapide.</summary>
        private static float[] Combo()
        {
            var s = new float[Len(0.4)];
            for (int i = 0; i < s.Length; i++)
            {
                double t = Time(i);
                s[i] = (float)(Pluck(t, 0.0, 880.0, 0.08) + Pluck(t, 0.06, 1318.51, 0.12) + 0.6 * Pluck(t, 0.12, 1760.0, 0.14));
            }
            return s;
        }

        /// <summary>Bonus (tous les aliens éliminés) : petite fanfare.</summary>
        private static float[] Bonus()
        {
            double[] f = { 783.99, 1046.50, 1318.51, 1567.98 };
            var s = new float[Len(0.9)];
            for (int i = 0; i < s.Length; i++)
            {
                double t = Time(i), a = 0;
                for (int j = 0; j < f.Length; j++) a += Pluck(t, j * 0.07, f[j], j == f.Length - 1 ? 0.3 : 0.12);
                s[i] = (float)a;
            }
            return s;
        }

        // ---------- Briques ----------

        private static int Len(double seconds) => (int)(seconds * SampleRate);

        private static double Time(int i) => (double)i / SampleRate;

        /// <summary>Note pincée (fondamentale + 2 harmoniques) qui démarre à <paramref name="start"/>.</summary>
        private static double Pluck(double t, double start, double freq, double tau)
        {
            double u = t - start;
            if (u < 0) return 0;
            double ph = TwoPi * freq * u;
            double env = Math.Min(1, u / 0.004) * Math.Exp(-u / tau);
            return (Math.Sin(ph) + 0.25 * Math.Sin(2 * ph) + 0.1 * Math.Sin(3 * ph)) * env;
        }

        /// <summary>Clochette : fondamentale + harmonique 3, attaque très courte.</summary>
        private static double Bell(double t, double start, double freq, double tau)
        {
            double u = t - start;
            if (u < 0) return 0;
            double ph = TwoPi * freq * u;
            double env = Math.Min(1, u / 0.003) * Math.Exp(-u / tau);
            return (Math.Sin(ph) + 0.2 * Math.Sin(3 * ph)) * env;
        }

        /// <summary>Porte trapézoïdale (rampes de 5 ms) ouverte entre <paramref name="a"/> et <paramref name="b"/>.</summary>
        private static double Gate(double t, double a, double b)
        {
            if (t < a || t > b) return 0;
            return Math.Min(1, Math.Min((t - a) / 0.005, (b - t) / 0.005));
        }

        /// <summary>Normalise au niveau crête voulu, puis fondus d'entrée (3 ms) et de sortie (10 ms).</summary>
        private static float[] Finish(float[] s, float peak)
        {
            float max = 0f;
            for (int i = 0; i < s.Length; i++) max = Math.Max(max, Math.Abs(s[i]));
            float gain = max > 1e-6f ? peak / max : 0f;
            int fadeIn = Math.Max(1, Math.Min(s.Length / 4, SampleRate * 3 / 1000));
            int fadeOut = Math.Max(1, Math.Min(s.Length / 4, SampleRate / 100));
            for (int i = 0; i < s.Length; i++)
            {
                float k = gain;
                if (i < fadeIn) k *= (float)i / fadeIn;
                int fromEnd = s.Length - 1 - i;
                if (fromEnd < fadeOut) k *= (float)fromEnd / fadeOut;
                s[i] *= k;
            }
            return s;
        }

        /// <summary>Bruit blanc pseudo-aléatoire (générateur congruentiel) dans [−1, 1].</summary>
        private struct Noise
        {
            private uint _state;

            public Noise(uint seed) => _state = seed;

            public double Next()
            {
                _state = _state * 1664525u + 1013904223u;
                return (_state >> 8) * (2.0 / 16777216.0) - 1.0;
            }
        }
    }
}
