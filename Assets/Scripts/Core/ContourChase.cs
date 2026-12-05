using System;

namespace Topiaire.Core
{
    // Poursuite le long d'un contour fermé : distance signée la plus courte, cap stable (pas de demi-tours répétés au
    // contact ni à l'antipode), accélération limitée, espacement.
    public static class ContourChase
    {
        // Chemin le plus court de from à to, dans ]-L/2, L/2] (positif = anti-horaire).
        public static double SignedDistance(double from, double to, double length)
        {
            if (!(length > 0) || double.IsInfinity(length)) throw new ArgumentOutOfRangeException(nameof(length));
            double d = ContourPath.Wrap(to - from, length);
            return d > length * 0.5 ? d - length : d;
        }

        // Sens de marche (±1) vers une cible à signedDistance. Dans la zone morte, autour de la cible comme autour du
        // point opposé, le cap courant est conservé.
        public static int Steer(double signedDistance, int heading, double deadZone, double length)
        {
            double a = Math.Abs(signedDistance);
            bool ambiguous = a <= deadZone || a >= length * 0.5 - deadZone;
            if (ambiguous && heading != 0) return heading > 0 ? 1 : -1;
            return signedDistance >= 0 ? 1 : -1;
        }

        // Repère la cible à range ; une fois repérée, la garde jusqu'à range x keepFactor.
        public static bool Notices(bool already, double distance, double range, double keepFactor) =>
            Math.Abs(distance) <= (already ? range * keepFactor : range);

        // Rapproche value de target d'au plus maxDelta.
        public static double Approach(double value, double target, double maxDelta)
        {
            double d = target - value;
            return Math.Abs(d) <= maxDelta ? target : value + Math.Sign(d) * maxDelta;
        }

        // Un voisin à signedToOther gêne-t-il l'avance dans le sens heading ?
        public static bool IsBlocked(double signedToOther, int heading, double spacing) =>
            signedToOther * heading > 0 && Math.Abs(signedToOther) < spacing;
    }
}
