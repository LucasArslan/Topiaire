using System;

namespace Topiaire.Core
{
    // Forme de la planète : seule source de vérité. Le mesh et le PolygonCollider2D sont toujours reconstruits depuis
    // Contour.
    public sealed class PlanetShape
    {
        public Polygon Contour { get; private set; }

        // Incrémenté à chaque remplacement du contour.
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
