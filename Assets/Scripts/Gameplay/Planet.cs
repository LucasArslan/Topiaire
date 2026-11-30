using System.Collections.Generic;
using Topiaire.Core;
using Topiaire.Gameplay.Config;
using Topiaire.Rendering;
using UnityEngine;

namespace Topiaire.Gameplay
{
    /// <summary>
    /// La planète-buisson : possède la forme (<see cref="PlanetShape"/>, seule source de vérité) et
    /// reconstruit le Mesh et le PolygonCollider2D depuis elle, jamais l'inverse (CdC §0.4, §5.1).
    /// Fonctionne aussi en mode édition pour voir la forme du niveau sans lancer le jeu.
    /// J1 : chargement depuis le LevelData et affichage. Forage et événements arrivent en J2 et J4.
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer), typeof(PolygonCollider2D))]
    public sealed class Planet : MonoBehaviour
    {
        [SerializeField] private GameConfig config;
        [SerializeField] private LevelData level;

        [Header("Mode debug (Gizmos)")]
        [SerializeField] private GizmoOptions gizmos = GizmoOptions.Default;

        private PlanetMeshBuilder _builder;
        private Mesh _mesh;
        private readonly List<Vector2> _colliderPath = new List<Vector2>(512);

        /// <summary>Forme courante ; null tant qu'aucun contour valide n'a été chargé.</summary>
        public PlanetShape Shape { get; private set; }

        public GameConfig Config => config;
        public LevelData Level => level;

        private void OnEnable()
        {
            _builder ??= new PlanetMeshBuilder();
            if (_mesh == null)
            {
                _mesh = PlanetMeshBuilder.CreateDynamicMesh("PlanetMesh");
                GetComponent<MeshFilter>().sharedMesh = _mesh;
            }
            Shape = null;
            if (config != null && level != null) LoadFromLevel();
        }

        private void OnDisable()
        {
            if (_mesh == null) return;
            if (Application.isPlaying) Destroy(_mesh);
            else DestroyImmediate(_mesh);
            _mesh = null;
        }

        /// <summary>Assigne la configuration et le niveau, puis charge le contour initial.</summary>
        public bool Configure(GameConfig gameConfig, LevelData levelData)
        {
            config = gameConfig;
            level = levelData;
            return LoadFromLevel();
        }

        /// <summary>
        /// Charge le contour initial du niveau : conversion float → double, arrondi sur la grille, validation.
        /// Un contour invalide est refusé avec un message d'erreur (le niveau est à corriger, pas le code).
        /// </summary>
        public bool LoadFromLevel()
        {
            if (config == null || level == null)
            {
                Debug.LogError("[Planet] GameConfig et LevelData sont requis.", this);
                return false;
            }

            var points = new List<Vector2d>(level.initialContour.Count);
            foreach (Vector2 v in level.initialContour)
                points.Add(PolygonUtils.Snap(new Vector2d(v.x, v.y)));
            return TrySetContour(new Polygon(points));
        }

        /// <summary>
        /// Remplace le contour s'il est valide et reconstruit mesh et collider.
        /// Sinon : message d'erreur, ancien contour conservé, renvoie false.
        /// </summary>
        public bool TrySetContour(Polygon contour)
        {
            ValidationResult r = PolygonUtils.Validate(contour);
            if (!r.IsValid)
            {
                Debug.LogError("[Planet] Contour invalide : " + r + ". Forme non appliquée.", this);
                return false;
            }

            if (Shape == null) Shape = new PlanetShape(contour);
            else Shape.Replace(contour);
            Rebuild();
            return true;
        }

        /// <summary>
        /// Prépare un forage depuis un point du monde, sans rien modifier : le point d'entrée est le point du contour
        /// le plus proche, la direction est la normale entrante de cette arête (CdC §5.2), la largeur vient du niveau.
        /// Sert à l'aperçu de la galerie et au forage lui-même.
        /// </summary>
        public CutResult PreviewCut(Vector2 worldPoint)
        {
            if (Shape == null || level == null) return null;
            Vector3 local = transform.InverseTransformPoint(worldPoint);
            Polygon contour = Shape.Contour;
            Vector2d entry = PolygonUtils.ClosestPointOnContour(contour, new Vector2d(local.x, local.y), out int edge, out _);
            Vector2d direction = PolygonUtils.InwardNormal(contour, edge);
            _cutter ??= new PlanetCutter();
            return _cutter.Cut(contour, entry, direction, level.drillWidth);
        }

        /// <summary>
        /// Forage complet (J2, sans animation) : coupe, rassemblement, remplacement du contour.
        /// En cas de refus, l'ancien contour est conservé et la raison est renvoyée (CdC §5.5).
        /// Les états animés (Splitting, Rejoining) et les événements arrivent en J4.
        /// </summary>
        public DrillRefusal TryDrill(Vector2 worldPoint)
        {
            CutResult cut = PreviewCut(worldPoint);
            if (cut == null) return DrillRefusal.InvalidResult;
            if (!cut.IsSuccess) return cut.Refusal;
            _merger ??= new PlanetMerger();
            MergeResult merged = _merger.Merge(cut);
            if (!merged.IsSuccess) return merged.Refusal;
            return TrySetContour(merged.Polygon) ? DrillRefusal.None : DrillRefusal.InvalidResult;
        }

        private PlanetCutter _cutter;
        private PlanetMerger _merger;

        private void Rebuild()
        {
            if (config == null || _mesh == null || Shape == null) return;
            Polygon contour = Shape.Contour;

            if (!_builder.Build(_mesh, contour, Vector2.zero, config.textureScale, config.wallDepth))
            {
                // Ne doit pas arriver pour un contour validé : c'est un défaut de l'algorithme à corriger.
                Debug.LogError("[Planet] Échec de triangulation d'un contour valide (" + contour.Count + " sommets).", this);
                return;
            }

            _colliderPath.Clear();
            for (int i = 0; i < contour.Count; i++) _colliderPath.Add(PlanetMeshBuilder.ToVector2(contour[i]));
            var col = GetComponent<PolygonCollider2D>();
            col.pathCount = 1;
            col.SetPath(0, _colliderPath);
        }

        private void OnDrawGizmos()
        {
            if (Shape == null || _builder == null) return;
            GeometryGizmos.Draw(transform, Shape.Contour, _builder.LastTriangles, gizmos);
        }
    }
}
