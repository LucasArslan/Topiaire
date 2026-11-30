using System;

namespace Topiaire.Core
{
    /// <summary>
    /// Forme de la planète : seule source de vérité (CdC §0.4 et §5.1).
    /// Le mesh et le PolygonCollider2D sont toujours reconstruits depuis <see cref="Contour"/>.
    /// Le contour est toujours valide : remplacer par un contour invalide est une erreur de
    /// programmation (l'appelant doit valider et refuser le forage avant).
    /// </summary>
    public sealed class PlanetShape
    {
        public Polygon Contour { get; private set; }

        /// <summary>Incrémenté à chaque remplacement du contour.</summary>
        public int Revision { get; private set; }

        public PlanetShape(Polygon contour)
        {
            Contour = RequireValid(contour);
        }

        public void Replace(Polygon contour)
        {
            Contour = RequireValid(contour);
            Revision++;
        }

        private static Polygon RequireValid(Polygon contour)
        {
            if (contour == null) throw new ArgumentNullException(nameof(contour));
            var r = PolygonUtils.Validate(contour);
            if (!r.IsValid) throw new ArgumentException("Contour invalide : " + r, nameof(contour));
            return contour;
        }
    }
}
