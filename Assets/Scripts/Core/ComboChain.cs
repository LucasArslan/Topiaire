using System;

namespace Topiaire.Core
{
    // Chaîne de forages rapprochés (score) : un forage enregistré au plus Window secondes après le précédent fait
    // monter le multiplicateur d'un cran (x1, x2, x3..., plafonné à MaxMultiplier) ; au-delà, la chaîne repart à x1.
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

        // Délai maximal entre deux forages pour prolonger la chaîne (s).
        public double Window { get; }

        // Plafond du multiplicateur.
        public int MaxMultiplier { get; }

        // Multiplicateur du dernier forage enregistré (0 avant le premier).
        public int Multiplier { get; private set; }

        // Plus haut multiplicateur atteint depuis la création ou le dernier Reset.
        public int Best { get; private set; }

        // Enregistre un forage à l'instant now et renvoie le multiplicateur qui s'y applique.
        public int Register(double now)
        {
            if (double.IsNaN(now)) throw new ArgumentException("Instant invalide.", nameof(now));
            if (now < _last) throw new ArgumentOutOfRangeException(nameof(now), "Le temps ne peut pas reculer.");
            Multiplier = NextMultiplier(now);
            _last = now;
            if (Multiplier > Best) Best = Multiplier;
            return Multiplier;
        }

        // La chaîne est-elle ouverte, c'est-à-dire un forage maintenant la prolongerait-il ?
        public bool IsAlive(double now) => Multiplier > 0 && now - _last <= Window;

        // Temps restant pour prolonger la chaîne, dans [0, 1] : 1 juste après un forage, 0 chaîne fermée.
        public double Remaining01(double now) => IsAlive(now) ? Math.Max(0.0, 1.0 - (now - _last) / Window) : 0.0;

        // Multiplicateur qu'aurait un forage enregistré maintenant.
        public int NextMultiplier(double now) => IsAlive(now) ? Math.Min(Multiplier + 1, MaxMultiplier) : 1;

        // Ferme la chaîne et oublie le meilleur multiplicateur (nouvelle partie).
        public void Reset()
        {
            Multiplier = 0;
            Best = 0;
            _last = double.NegativeInfinity;
        }
    }
}
