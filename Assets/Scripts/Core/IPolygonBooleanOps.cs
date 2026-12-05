using System.Collections.Generic;

namespace Topiaire.Core
{
    // Opérations booléennes générales, utilisées **uniquement en repli** quand la solution maison simple ne suffit
    // pas.
    public interface IPolygonBooleanOps
    {
        // Subject - clip.
        List<List<Vector2d>> Difference(IReadOnlyList<Vector2d> subject, IReadOnlyList<Vector2d> clip);

        // A ∪ b.
        List<List<Vector2d>> Union(IReadOnlyList<Vector2d> a, IReadOnlyList<Vector2d> b);
    }

    // Réglages d'un forage. Les valeurs viennent du GameConfig / LevelData côté jeu ; Core n'en connaît aucune valeur
    // d'équilibrage en dur.
    public sealed class DrillSettings
    {
        // Un morceau plus petit que cette aire est un éclat : éjecté et détruit.
        public double SplinterArea = 0.05;

        // Point du noyau (objectif Cœur) : un forage qui l'éjecterait est refusé. Null si aucun.
        public Vector2d? ProtectedPoint;

        // Repli booléen. Null : pas de repli, les cas concernés sont refusés.
        public IPolygonBooleanOps Fallback;

        public static readonly DrillSettings Default = new DrillSettings();
    }
}
