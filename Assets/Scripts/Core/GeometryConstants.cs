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

        /// <summary>Tolérance relative de conservation d'aire : 0,01 % = 1e-4.</summary>
        public const double AreaTolerance = 1e-4;
    }
}
