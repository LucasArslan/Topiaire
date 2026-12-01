using System;

namespace Topiaire.Core
{
    /// <summary>
    /// Chaîne de forages rapprochés (score) : un forage enregistré au plus <see cref="Window"/> secondes après le
    /// précédent fait monter le multiplicateur d'un cran (×1, ×2, ×3…, plafonné à <see cref="MaxMultiplier"/>) ;
    /// au-delà, la chaîne repart à ×1. Le temps est fourni par l'appelant (temps de jeu, hors pause).
    /// </summary>
    public sealed class ComboChain
    {
        private double _last = double.NegativeInfinity;

        public ComboChain(double window, int maxMultiplier)
        {
            if (double.IsNaN(window) || double.IsInfinity(window) || window <= 0)
                throw new ArgumentOutOfRangeException(nameof(window), "La fenêtre doit être finie et positive.");
            if (maxMultiplier < 1)
                throw new ArgumentOutOfRangeException(nameof(maxMultiplier), "Le plafond doit valoir au moins 1.");
            Window = window;
            MaxMultiplier = maxMultiplier;
        }

        /// <summary>Délai maximal entre deux forages pour prolonger la chaîne (s).</summary>
        public double Window { get; }

        /// <summary>Plafond du multiplicateur.</summary>
        public int MaxMultiplier { get; }

        /// <summary>Multiplicateur du dernier forage enregistré (0 avant le premier).</summary>
        public int Multiplier { get; private set; }

        /// <summary>Plus haut multiplicateur atteint depuis la création ou le dernier <see cref="Reset"/>.</summary>
        public int Best { get; private set; }

        /// <summary>Enregistre un forage à l'instant <paramref name="now"/> et renvoie le multiplicateur qui s'y applique.</summary>
        public int Register(double now)
        {
            if (double.IsNaN(now)) throw new ArgumentException("Instant invalide.", nameof(now));
            if (now < _last) throw new ArgumentOutOfRangeException(nameof(now), "Le temps ne peut pas reculer.");
            Multiplier = NextMultiplier(now);
            _last = now;
            if (Multiplier > Best) Best = Multiplier;
            return Multiplier;
        }

        /// <summary>La chaîne est-elle ouverte, c'est-à-dire un forage maintenant la prolongerait-il ?</summary>
        public bool IsAlive(double now) => Multiplier > 0 && now - _last <= Window;

        /// <summary>Temps restant pour prolonger la chaîne, dans [0, 1] : 1 juste après un forage, 0 chaîne fermée.</summary>
        public double Remaining01(double now) => IsAlive(now) ? Math.Max(0.0, 1.0 - (now - _last) / Window) : 0.0;

        /// <summary>Multiplicateur qu'aurait un forage enregistré maintenant.</summary>
        public int NextMultiplier(double now) => IsAlive(now) ? Math.Min(Multiplier + 1, MaxMultiplier) : 1;

        /// <summary>Ferme la chaîne et oublie le meilleur multiplicateur (nouvelle partie).</summary>
        public void Reset()
        {
            Multiplier = 0;
            Best = 0;
            _last = double.NegativeInfinity;
        }
    }
}
