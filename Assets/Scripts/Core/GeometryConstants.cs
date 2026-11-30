namespace Topiaire.Core
{
    /// <summary>
    /// Constantes géométriques centralisées (CdC §1.4).
    /// Ce sont les seules constantes autorisées hors des ScriptableObject :
    /// elles définissent la précision du modèle, pas l'équilibrage du jeu.
    /// Ne jamais les augmenter pour faire passer un test (CdC §1.5).
    /// </summary>
    public static class GeometryConstants
    {
        /// <summary>ε : longueur d'arête minimale et distance de soudure des sommets (unités).</summary>
        public const double Epsilon = 0.002;

        /// <summary>Pas de la grille d'arrondi des sommets en sortie de chaque opération (unités).</summary>
        public const double SnapGrid = 0.001;

        /// <summary>Inverse exact de <see cref="SnapGrid"/> : Snap(x) = round(x · 1000) / 1000.</summary>
        public const double InverseSnapGrid = 1000.0;

        /// <summary>Tolérance relative de conservation d'aire : 0,01 % = 1e-4.</summary>
        public const double AreaTolerance = 1e-4;

        /// <summary>
        /// Seuil sous lequel un produit vectoriel est considéré comme nul : ½ · grille² = 5e-7.
        /// Pour des points sur la grille, le produit vectoriel exact est un multiple entier de grille² (1e-6) ;
        /// l'erreur d'arrondi binaire (~1e-14) est très inférieure à ce seuil. On distingue donc exactement
        /// « colinéaire » (0) de « plus petit virage possible » (1e-6). Voir DECISIONS.md.
        /// </summary>
        public const double OrientationTolerance = 0.5 * SnapGrid * SnapGrid;

        /// <summary>
        /// Seuil de longueur d'arête au carré : ε² − ½ · grille² = 3,5e-6.
        /// Entre deux points de la grille, la longueur au carré est un multiple entier de grille² (1e-6) :
        /// ce seuil garde exactement les arêtes ≥ ε (4e-6) et rejette les autres (≤ 3e-6), sans dépendre de
        /// l'arrondi binaire (3.002 − 3 vaut un peu moins de 0,002 en double). Voir DECISIONS.md.
        /// </summary>
        public const double MinEdgeLengthSquared = Epsilon * Epsilon - 0.5 * SnapGrid * SnapGrid;
    }
}
