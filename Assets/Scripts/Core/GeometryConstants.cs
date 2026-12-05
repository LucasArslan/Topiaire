namespace Topiaire.Core
{
    // Constantes géométriques centralisées.
    public static class GeometryConstants
    {
        // Ε : longueur d'arête minimale et distance de soudure des sommets (unités).
        public const double Epsilon = 0.002;

        // Pas de la grille d'arrondi des sommets en sortie de chaque opération (unités).
        public const double SnapGrid = 0.001;

        // Inverse exact de SnapGrid : Snap(x) = round(x · 1000) / 1000.
        public const double InverseSnapGrid = 1000.0;

        // Tolérance relative de conservation d'aire : 0,01 % = 1e-4.
        public const double AreaTolerance = 1e-4;

        // Seuil sous lequel un produit vectoriel est considéré comme nul : ½ · grille² = 5e-7.
        public const double OrientationTolerance = 0.5 * SnapGrid * SnapGrid;

        // Seuil de longueur d'arête au carré : ε² - ½ · grille² = 3,5e-6.
        public const double MinEdgeLengthSquared = Epsilon * Epsilon - 0.5 * SnapGrid * SnapGrid;
    }
}
