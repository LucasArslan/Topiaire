using System;

namespace Topiaire.Core
{
    /// <summary>
    /// Poursuite le long d'un contour fermé : distance signée la plus courte, cap stable (pas de demi-tours répétés
    /// au contact ni à l'antipode), accélération limitée, espacement. Fonctions pures, sans Unity.
    /// </summary>
    public static class ContourChase
    {
        /// <summary>Chemin le plus court de <paramref name="from"/> à <paramref name="to"/>, dans ]−L/2, L/2] (positif = anti-horaire).</summary>
        public static double SignedDistance(double from, double to, double length)
        {
            if (!(length > 0) || double.IsInfinity(length)) throw new ArgumentOutOfRangeException(nameof(length));
            double d = ContourPath.Wrap(to - from, length);
            return d > length * 0.5 ? d - length : d;
        }

        /// <summary>
        /// Sens de marche (±1) vers une cible à <paramref name="signedDistance"/>. Dans la zone morte, autour de la
        /// cible comme autour du point opposé, le cap courant est conservé.
        /// </summary>
        public static int Steer(double signedDistance, int heading, double deadZone, double length)
        {
            double a = Math.Abs(signedDistance);
            bool ambiguous = a <= deadZone || a >= length * 0.5 - deadZone;
            if (ambiguous && heading != 0) return heading > 0 ? 1 : -1;
            return signedDistance >= 0 ? 1 : -1;
        }

        /// <summary>Repère la cible à <paramref name="range"/> ; une fois repérée, la garde jusqu'à range × <paramref name="keepFactor"/>.</summary>
        public static bool Notices(bool already, double distance, double range, double keepFactor) =>
            Math.Abs(distance) <= (already ? range * keepFactor : range);

        /// <summary>Rapproche <paramref name="value"/> de <paramref name="target"/> d'au plus <paramref name="maxDelta"/>.</summary>
        public static double Approach(double value, double target, double maxDelta)
        {
            double d = target - value;
            return Math.Abs(d) <= maxDelta ? target : value + Math.Sign(d) * maxDelta;
        }

        /// <summary>Un voisin à <paramref name="signedToOther"/> gêne-t-il l'avance dans le sens <paramref name="heading"/> ?</summary>
        public static bool IsBlocked(double signedToOther, int heading, double spacing) =>
            signedToOther * heading > 0 && Math.Abs(signedToOther) < spacing;
    }
}
