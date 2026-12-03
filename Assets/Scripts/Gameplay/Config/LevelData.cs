using System;
using System.Collections.Generic;
using UnityEngine;

namespace Topiaire.Gameplay.Config
{
    /// <summary>
    /// Description complète d'un niveau (CdC §6). Créer ou modifier un niveau
    /// ne doit jamais demander de modifier du code.
    /// Squelette J0 : les champs sont en place, ils seront consommés à partir de J4.
    /// </summary>
    [CreateAssetMenu(fileName = "Level_", menuName = "Topiaire/Level Data")]
    public sealed class LevelData : ScriptableObject
    {
        [Header("Identité")]
        public string levelId = "1-1";
        public string displayName = "Lune d'entraînement";

        [Tooltip("Le Chef appelle sur le téléphone au début du niveau (tutoriel).")]
        public bool chiefBriefing;

        [Header("Planète")]
        [Tooltip("Contour initial, sens anti-horaire, repère local, sans auto-intersection.")]
        public List<Vector2> initialContour = new List<Vector2>();

        [Tooltip("Largeur w de la galerie (unités).")]
        [Min(0.01f)] public float drillWidth = 0.5f;

        [Header("Règles")]
        [Min(1)] public int lives = 3;

        [Tooltip("Chrono en secondes ; 0 = pas de chrono.")]
        [Min(0f)] public float timeLimit = 0f;

        [Header("Objectifs (tous doivent être satisfaits)")]
        public List<ObjectiveDefinition> objectives = new List<ObjectiveDefinition>();

        [Header("Noyau (objectif Cœur)")]
        public bool hasCore;
        public Vector2 coreAnchor;
        public List<Vector2> corePolygon = new List<Vector2>();

        [Header("Silhouette (objectif Silhouette)")]
        public List<Vector2> silhouette = new List<Vector2>();

        [Header("Plante")]
        public List<GrowthSourceDefinition> growthSources = new List<GrowthSourceDefinition>();
        public bool diffuseGrowth;
        public List<HazardZoneDefinition> hazardZones = new List<HazardZoneDefinition>();
        public List<ArmoredZoneDefinition> armoredZones = new List<ArmoredZoneDefinition>();

        [Header("Objets posés")]
        public List<EnemyDefinition> enemies = new List<EnemyDefinition>();
        public List<EdgeAnchor> gems = new List<EdgeAnchor>();

        [Header("Couleurs")]
        public LevelTheme theme = new LevelTheme();

        [Header("Enchaînement")]
        [Tooltip("Niveau proposé après la victoire (Entrée). Vide : dernier niveau.")]
        public LevelData nextLevel;

        [Header("Étoiles (CdC §2)")]
        [Tooltip("3e étoile : réussir en au plus N forages (0 = critère non utilisé).")]
        [Min(0)] public int starMaxDrills;
        [Tooltip("3e étoile : réussir sous ce temps en secondes (0 = critère non utilisé).")]
        [Min(0f)] public float starTargetTime;
    }

    public enum ObjectiveType { Percent, Core, Shape }

    /// <summary>Paramètres d'un objectif (CdC §3). Seuls les champs de son type sont lus.</summary>
    [Serializable]
    public sealed class ObjectiveDefinition
    {
        public ObjectiveType type = ObjectiveType.Percent;

        [Tooltip("Percent / Core : pourcentage de l'aire initiale à détruire (0-100).")]
        [Range(0f, 100f)] public float targetDestroyedPercent = 40f;

        [Tooltip("Shape : IoU minimale (CdC §3.3).")]
        [Range(0f, 1f)] public float iouThreshold = 0.9f;

        [Tooltip("Shape : durée de maintien de l'IoU (s).")]
        [Min(0f)] public float holdSeconds = 3f;
    }

    /// <summary>Ancrage d'un objet sur une arête du contour (CdC §5.6).</summary>
    [Serializable]
    public struct EdgeAnchor
    {
        [Min(0)] public int edgeIndex;
        [Range(0f, 1f)] public float t;
    }

    [Serializable]
    public sealed class GrowthSourceDefinition
    {
        public EdgeAnchor anchor;
        [Tooltip("0 = valeur de GameConfig.")]
        [Min(0f)] public float intervalOverride;
    }

    /// <summary>Zone mortelle intermittente, en abscisse curviligne (CdC §4.2).</summary>
    [Serializable]
    public sealed class HazardZoneDefinition
    {
        [Min(0f)] public float startArcLength;
        [Min(0f)] public float endArcLength;
        [Min(0f)] public float dormantDuration = 2f;
        [Min(0f)] public float alertDuration = 0.8f;
        [Min(0f)] public float activeDuration = 1.5f;
        [Tooltip("Déphasage par rapport aux autres zones (s).")]
        [Min(0f)] public float phaseOffset;
    }

    /// <summary>Zone blindée, en abscisse curviligne (CdC §4.3).</summary>
    [Serializable]
    public sealed class ArmoredZoneDefinition
    {
        [Min(0f)] public float startArcLength;
        [Min(0f)] public float endArcLength;
    }

    public enum EnemyKind { SlowCrab, Patroller, Burrower }

    [Serializable]
    public sealed class EnemyDefinition
    {
        public EnemyKind kind = EnemyKind.SlowCrab;
        public EdgeAnchor anchor;
        [Tooltip("Ennemi sous la surface (CdC niveau 1-2).")]
        public bool underground;
        [Min(0f)] public float speed = 1f;
    }
}
