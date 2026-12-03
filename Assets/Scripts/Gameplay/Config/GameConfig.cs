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

        [Tooltip("Durée de la plongée du robot dans la galerie (s), en attendant le robot (J4). Absente du CdC, voir DECISIONS.md.")]
        [Min(0f)] public float drillingDuration = 0.3f;

        [Tooltip("Durée de l'explosion de la galerie, morceaux immobiles (s). Absente du CdC, voir DECISIONS.md.")]
        [Min(0f)] public float splittingDuration = 0.15f;

        [Tooltip("Un morceau plus petit est un éclat, éjecté et détruit (unités²). CdC §5.5, forage rasant ; valeur absente du CdC.")]
        [Min(0f)] public float splinterArea = 0.05f;

        [Tooltip("Amplitude de la secousse caméra à l'impact (unités). CdC §5.6 ; valeur absente du CdC.")]
        [Min(0f)] public float impactShakeAmplitude = 0.12f;

        [Tooltip("Durée de la secousse caméra à l'impact (s). Valeur absente du CdC.")]
        [Min(0f)] public float impactShakeDuration = 0.15f;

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

        [Tooltip("Bord arrondi de la planète (unités), purement visuel : 0 = parois droites. Absent du CdC, voir DECISIONS.md.")]
        [Min(0f)] public float bevelWidth = 0.22f;

        [Tooltip("Segments du bord arrondi.")]
        [Range(1, 8)] public int bevelSegments = 4;

        [Tooltip("Ombre de bord vers l'intérieur de la face (unités), effet bombé. 0 = aucune. Visuel, absent du CdC.")]
        [Min(0f)] public float edgeShadeWidth = 0.7f;

        [Tooltip("Opacité de l'ombre de bord au contour.")]
        [Range(0f, 1f)] public float edgeShadeAlpha = 0.6f;

        [Tooltip("Échelle des UV : uv = (position + uvOffset) × échelle. Absente du CdC, voir DECISIONS.md.")]
        [Min(0.001f)] public float textureScale = 0.5f;

        [Tooltip("Aire en dessous de laquelle un fragment est supprimé (unités²). CdC §5.4.")]
        [Min(0f)] public float minFragmentArea = 0.01f;

        [Tooltip("Nombre de fragments au-delà duquel on consolide. CdC §5.4.")]
        [Min(1)] public int maxFragments = 150;

        [Tooltip("Largeur de la ligne de cicatrice le long de la greffe (unités). CdC §5.4 ; valeur absente du CdC.")]
        [Min(0f)] public float scarWidth = 0.05f;

        [Header("Vies")]
        [Tooltip("Vies par défaut, si le niveau n'en précise pas. CdC §2.")]
        [Min(1)] public int defaultLives = 3;

        [Header("Ennemis : poursuite du robot")]
        [Tooltip("Distance le long du contour (unités) à laquelle un ennemi repère le robot et charge. Plus loin, il le suit au pas.")]
        [Min(0f)] public float enemyNoticeDistance = 6f;

        [Tooltip("Une fois repéré, le robot est gardé en vue jusqu'à cette fraction de la distance de repérage.")]
        [Min(1f)] public float enemyLoseFactor = 1.4f;

        [Tooltip("Pause d'alerte au moment du repérage (s) : prévient le joueur.")]
        [Min(0f)] public float enemyNoticePause = 0.4f;

        [Tooltip("Facteur de vitesse du crabe et du fouisseur pendant la charge.")]
        [Min(1f)] public float enemyRushFactor = 1.5f;

        [Tooltip("Zone (unités) autour du robot, et autour du point opposé, où un ennemi garde son cap.")]
        [Min(0f)] public float enemyTurnDeadZone = 0.3f;

        [Tooltip("Écart minimal (unités) entre deux ennemis qui vont dans le même sens.")]
        [Min(0f)] public float enemySpacing = 1.1f;

        [Tooltip("Durée (s) pendant laquelle tous les ennemis sont sonnés après que l'un d'eux a touché le robot.")]
        [Min(0f)] public float enemyHitStun = 1.6f;

        [Tooltip("Accélération du rouleur (unités/s²) : faible = il dépasse sa cible avant de faire demi-tour.")]
        [Min(0.1f)] public float rollerAcceleration = 2.6f;

        [Tooltip("Facteur de vitesse du rouleur pendant la charge.")]
        [Min(1f)] public float rollerRushFactor = 1.15f;

        [Tooltip("Distance (unités) au robot à laquelle le fouisseur peut surgir.")]
        [Min(0f)] public float burrowerEmergeDistance = 1.6f;

        [Header("Score")]
        [Tooltip("Points par unité² de planète taillée (avant multiplicateur de combo).")]
        [Min(0f)] public float pointsPerArea = 10f;

        [Tooltip("Points du premier alien pris dans un forage ; le n-ième du même forage en rapporte n fois plus.")]
        [Min(0)] public int enemyPoints = 50;

        [Tooltip("Bonus quand tous les aliens du niveau sont éliminés.")]
        [Min(0)] public int allEnemiesBonus = 300;

        [Tooltip("Bonus de victoire par seconde restante au chrono.")]
        [Min(0f)] public float timeBonusPerSecond = 5f;

        [Header("Combo de forages")]
        [Tooltip("Délai maximal (s) entre deux forages pour enchaîner le combo.")]
        [Min(0.1f)] public float comboWindow = 3f;

        [Tooltip("Plafond du multiplicateur de combo.")]
        [Min(1)] public int comboMaxMultiplier = 5;

        [Header("Gemmes")]
        [Tooltip("Points d'une gemme ramassée.")]
        [Min(0)] public int gemPoints = 100;

        [Tooltip("Hauteur de flottaison au-dessus du contour (unités) : au-dessus de la tête du robot, il faut sauter.")]
        [Min(0f)] public float gemHoverHeight = 1.6f;

        [Tooltip("Rayon de ramassage autour du corps du robot (unités).")]
        [Min(0.01f)] public float gemCollectRadius = 0.45f;

        [Header("Interface")]
        [Tooltip("Le chrono passe en alerte (rouge, tic-tac) sous ce nombre de secondes.")]
        [Min(0f)] public float timerWarningSeconds = 10f;

        [Header("Audio")]
        [Tooltip("Volume de la musique de fond (0-1).")]
        [Range(0f, 1f)] public float musicVolume = 0.45f;

        [Tooltip("Volume des bruitages (0-1).")]
        [Range(0f, 1f)] public float sfxVolume = 0.8f;
    }
}
