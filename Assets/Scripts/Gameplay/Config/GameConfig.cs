using UnityEngine;

namespace Topiaire.Gameplay.Config
{
    /// <summary>
    /// Paramètres globaux du jeu, communs à tous les niveaux (CdC §0.7).
    /// Les paramètres propres à un niveau sont dans <see cref="LevelData"/>.
    /// Toutes les valeurs sont des valeurs de départ, à régler au playtest.
    /// </summary>
    [CreateAssetMenu(fileName = "GameConfig", menuName = "Topiaire/Game Config")]
    public sealed class GameConfig : ScriptableObject
    {
        [Header("Joueur")]
        [Tooltip("Vitesse de marche le long du contour (unités/s). Absente du CdC, voir DECISIONS.md.")]
        [Min(0.01f)] public float walkSpeed = 3f;

        [Tooltip("Invulnérabilité après un dégât (s). CdC §4.2.")]
        [Min(0f)] public float invulnerabilityDuration = 1.5f;

        [Header("Forage")]
        [Tooltip("Durée du glissement des deux morceaux en phase Closing (s). CdC §5.6.")]
        [Min(0.01f)] public float closingDuration = 0.25f;

        [Header("Noyau")]
        [Tooltip("Marge de sécurité autour du noyau (unités). CdC §3.2.")]
        [Min(0f)] public float coreMargin = 0.6f;

        [Header("Repousse")]
        [Tooltip("Intervalle entre deux bourgeons d'un foyer (s). CdC §4.1.")]
        [Min(0.1f)] public float growthInterval = 8f;

        [Tooltip("Annonce visuelle avant l'apparition d'un bourgeon (s). CdC §4.1.")]
        [Min(0f)] public float growthAnnounceDelay = 1f;

        [Tooltip("Taille d'un bourgeon (unités). CdC §4.1.")]
        [Min(0.01f)] public float budSize = 0.4f;

        [Tooltip("Gonflement de la repousse diffuse (unités). CdC §4.1.")]
        [Min(0f)] public float diffuseGrowthDelta = 0.05f;

        [Header("Rendu")]
        [Tooltip("Profondeur des parois extrudées h (unités). Absente du CdC, voir DECISIONS.md.")]
        [Min(0.01f)] public float wallDepth = 1f;

        [Tooltip("Échelle des UV : uv = (position + uvOffset) × échelle. Absente du CdC, voir DECISIONS.md.")]
        [Min(0.001f)] public float textureScale = 0.5f;

        [Tooltip("Aire en dessous de laquelle un fragment est supprimé (unités²). CdC §5.4.")]
        [Min(0f)] public float minFragmentArea = 0.01f;

        [Tooltip("Nombre de fragments au-delà duquel on consolide. CdC §5.4.")]
        [Min(1)] public int maxFragments = 150;

        [Header("Vies")]
        [Tooltip("Vies par défaut, si le niveau n'en précise pas. CdC §2.")]
        [Min(1)] public int defaultLives = 3;
    }
}
