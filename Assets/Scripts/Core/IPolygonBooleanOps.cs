using System.Collections.Generic;

namespace Topiaire.Core
{
    /// <summary>
    /// Opérations booléennes générales, utilisées **uniquement en repli** (CdC §1.3, étape 3) quand la solution maison
    /// simple ne suffit pas. L'implémentation (adaptateur Clipper2) vit dans <c>Topiaire.Core.Boolean</c> :
    /// <c>Topiaire.Core</c> ne voit que cette interface. Chaque cas d'usage est consigné dans DECISIONS.md.
    /// Les contours renvoyés sont orientés : aire signée positive pour un contour extérieur, négative pour un trou.
    /// </summary>
    public interface IPolygonBooleanOps
    {
        /// <summary>subject − clip.</summary>
        List<List<Vector2d>> Difference(IReadOnlyList<Vector2d> subject, IReadOnlyList<Vector2d> clip);

        /// <summary>a ∪ b.</summary>
        List<List<Vector2d>> Union(IReadOnlyList<Vector2d> a, IReadOnlyList<Vector2d> b);
    }

    /// <summary>
    /// Réglages d'un forage. Les valeurs viennent du GameConfig / LevelData côté jeu ; Core n'en connaît aucune
    /// valeur d'équilibrage en dur (CdC §0.7).
    /// </summary>
    public sealed class DrillSettings
    {
        /// <summary>Un morceau plus petit que cette aire est un éclat : éjecté et détruit (CdC §5.5, forage rasant).</summary>
        public double SplinterArea = 0.05;

        /// <summary>Point du noyau (objectif Cœur) : un forage qui l'éjecterait est refusé (CdC §5.5). Null si aucun.</summary>
        public Vector2d? ProtectedPoint;

        /// <summary>Repli booléen (CdC §1.3, étape 3). Null : pas de repli, les cas concernés sont refusés.</summary>
        public IPolygonBooleanOps Fallback;

        public static readonly DrillSettings Default = new DrillSettings();
    }
}
