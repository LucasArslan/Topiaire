using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Topiaire.Core;
using Topiaire.Gameplay.Config;
using Topiaire.Rendering;
using Unity.Profiling;
using UnityEngine;

namespace Topiaire.Gameplay
{
    /// <summary>
    /// Un forage calculé d'un seul coup (CdC §5.6 : « la géométrie finale est calculée d'un seul coup à la fin du
    /// forage ; l'animation ne fait que la montrer »). Contient le contour d'avant, les entrées et les résultats.
    /// </summary>
    public sealed class DrillPlan
    {
        public Polygon Before;
        public Vector2d Entry, Direction;
        public double Width;
        public CutResult Cut;
        public MergeResult Merge;
        public DrillRefusal Refusal;
        public bool IsAccepted => Refusal == DrillRefusal.None;

        /// <summary>État d'avant le forage (rejouer en debug) : noyau, et fragments au moment de l'application.</summary>
        public Vector2d? CoreBefore;
        public FragmentSet FragmentsBefore;
    }

    /// <summary>
    /// La planète-buisson : possède la forme (<see cref="PlanetShape"/>, seule source de vérité) et
    /// reconstruit le Mesh et le PolygonCollider2D depuis elle, jamais l'inverse (CdC §0.4, §5.1).
    /// Fonctionne aussi en mode édition pour voir la forme du niveau sans lancer le jeu.
    /// J3 : fragments de texture, cicatrices, forage en deux temps (<see cref="PlanDrill(Vector2)"/> puis
    /// <see cref="ApplyDrill"/>) pour l'animation, objets ancrés prévenus par <see cref="Drilled"/>.
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer), typeof(PolygonCollider2D))]
    public sealed class Planet : MonoBehaviour
    {
        private static readonly ProfilerMarker DrillMarker = new ProfilerMarker("Topiaire.Drill");
        private static readonly ProfilerMarker CutMarker = new ProfilerMarker("Topiaire.Drill.Cut");
        private static readonly ProfilerMarker MergeMarker = new ProfilerMarker("Topiaire.Drill.Merge");
        private static readonly ProfilerMarker ApplyMarker = new ProfilerMarker("Topiaire.Drill.Apply");
        private static readonly ProfilerMarker FragmentsMarker = new ProfilerMarker("Topiaire.Drill.Fragments");
        private static readonly ProfilerMarker MeshMarker = new ProfilerMarker("Topiaire.Drill.Mesh");
        private static readonly ProfilerMarker ColliderMarker = new ProfilerMarker("Topiaire.Drill.Collider");

        [SerializeField] private GameConfig config;
        [SerializeField] private LevelData level;

        [Header("Mode debug (Gizmos)")]
        [SerializeField] private GizmoOptions gizmos = GizmoOptions.Default;

        private PlanetMeshBuilder _builder;
        private Mesh _mesh;
        private PolygonCollider2D _collider;
        private MeshRenderer _meshRenderer;
        private MaterialPropertyBlock _planetBlock;
        private static readonly int PlanetCenterRadiusId = Shader.PropertyToID("_PlanetCenterRadius");
        private readonly List<Vector2> _colliderPath = new List<Vector2>(512);
        private readonly FragmentSet _fragments = new FragmentSet();
        private readonly DrillSettings _settings = new DrillSettings();
        private PlanetCutter _cutter;
        private PlanetMerger _merger;
        private PlanetGrower _grower;
        private readonly List<HazardZoneTrack> _hazardZones = new List<HazardZoneTrack>();
        private readonly List<ContourArcZone> _armoredZones = new List<ContourArcZone>();

        /// <summary>État courant d'une zone mortelle portée par la planète (CdC §4.2).</summary>
        public sealed class HazardZoneTrack
        {
            public HazardZoneCycle Cycle;
            public ContourArcZone Arc;
            public HazardState State;
            public double PhaseProgress;
            public bool Alive = true;
        }

        /// <summary>Forme courante ; null tant qu'aucun contour valide n'a été chargé.</summary>
        public PlanetShape Shape { get; private set; }

        /// <summary>Incrémenté quand le contour ou l'état d'une zone mortelle change (invalidation d'aperçu).</summary>
        public int StateVersion { get; private set; }

        public IReadOnlyList<HazardZoneTrack> HazardZones => _hazardZones;
        public IReadOnlyList<ContourArcZone> ArmoredZones => _armoredZones;

        public GameConfig Config => config;
        public LevelData Level => level;
        public FragmentSet Fragments => _fragments;

        /// <summary>Position courante du noyau (repère de la planète), si le niveau en a un. Suit les forages.</summary>
        public Vector2d? CorePoint { get; private set; }

        /// <summary>Le niveau avait un noyau et il a été détruit par un forage (objectif Cœur perdu).</summary>
        public bool CoreLost { get; private set; }

        /// <summary>Objectifs du niveau (CdC §3), reconstruits à chaque chargement du niveau.</summary>
        public ObjectiveSet Objectives { get; private set; }

        /// <summary>
        /// Repli booléen (CdC §1.3, étape 3). Null dans le jeu tant que Clipper2 n'est pas validé par l'enseignant :
        /// les cas concernés sont alors refusés. Les tests et l'éditeur peuvent le fournir.
        /// </summary>
        public IPolygonBooleanOps BooleanOps { get; set; }

        /// <summary>Dernier forage accepté (rejouable en debug).</summary>
        public DrillPlan LastDrill { get; private set; }

        /// <summary>Après chaque forage appliqué : les objets ancrés se transfèrent sur le nouveau contour.</summary>
        public event Action<DrillPlan> Drilled;

        /// <summary>Après chaque repousse appliquée : (ancien contour, nouveau contour).</summary>
        public event Action<Polygon, Polygon> ContourGrew;

        /// <summary>Après chaque reconstruction du mesh (édition et jeu).</summary>
        public event Action Rebuilt;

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
            CorePoint = level.hasCore ? new Vector2d(level.coreAnchor.x, level.coreAnchor.y) : (Vector2d?)null;
            CoreLost = false;
            Objectives = LevelObjectives.Build(level, config);
            LastDrill = null;
            if (!TrySetContour(new Polygon(points))) return false;
            LoadZonesFromLevel();
            return true;
        }

        private void LoadZonesFromLevel()
        {
            _hazardZones.Clear();
            _armoredZones.Clear();
            if (level == null || Shape == null) return;
            double len = ContourPath.Length(Shape.Contour);
            foreach (HazardZoneDefinition h in level.hazardZones)
            {
                var cycle = new HazardZoneCycle(h.dormantDuration, h.alertDuration, h.activeDuration, h.phaseOffset);
                _hazardZones.Add(new HazardZoneTrack
                {
                    Cycle = cycle,
                    Arc = new ContourArcZone(h.startArcLength, h.endArcLength, len),
                    State = cycle.StateAt(0),
                    PhaseProgress = cycle.PhaseProgressAt(0),
                    Alive = true,
                });
            }
            foreach (ArmoredZoneDefinition a in level.armoredZones)
                _armoredZones.Add(new ContourArcZone(a.startArcLength, a.endArcLength, len));
            StateVersion++;
        }

        /// <summary>Avance le cycle de toutes les zones mortelles au temps <paramref name="time"/> (s).</summary>
        public void SetHazardTime(double time)
        {
            bool changed = false;
            for (int i = 0; i < _hazardZones.Count; i++)
            {
                HazardZoneTrack z = _hazardZones[i];
                if (!z.Alive) continue;
                HazardState next = z.Cycle.StateAt(time);
                if (next != z.State) { z.State = next; changed = true; }
                z.PhaseProgress = z.Cycle.PhaseProgressAt(time);
            }
            if (changed) StateVersion++;
        }

        /// <summary>Vrai si l'abscisse <paramref name="arcLength"/> se trouve dans une zone mortelle actuellement Active.</summary>
        public bool IsInActiveHazard(double arcLength)
        {
            for (int i = 0; i < _hazardZones.Count; i++)
            {
                HazardZoneTrack z = _hazardZones[i];
                if (z.Alive && z.State == HazardState.Active && z.Arc.ContainsArc(arcLength)) return true;
            }
            return false;
        }

        private bool HitsBlockedZone(Polygon contour, Vector2d point, out DrillRefusal refusal)
        {
            for (int i = 0; i < _armoredZones.Count; i++)
            {
                if (_armoredZones[i].ContainsContourPoint(contour, point))
                {
                    refusal = DrillRefusal.ArmoredZone;
                    return true;
                }
            }
            for (int i = 0; i < _hazardZones.Count; i++)
            {
                HazardZoneTrack z = _hazardZones[i];
                if (z.Alive && z.State == HazardState.Active && z.Arc.ContainsContourPoint(contour, point))
                {
                    refusal = DrillRefusal.ActiveHazardZone;
                    return true;
                }
            }
            refusal = DrillRefusal.None;
            return false;
        }

        /// <summary>
        /// Remplace le contour s'il est valide et reconstruit mesh et collider ; les fragments repartent d'un seul.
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
            _fragments.Reset(contour);
            Rebuild();
            return true;
        }

        // ---------- Forage ----------

        /// <summary>
        /// Point d'entrée et direction d'un forage depuis un point du monde : point du contour le plus proche,
        /// normale entrante de cette arête (CdC §5.2).
        /// </summary>
        public bool EntryFromWorld(Vector2 worldPoint, out Vector2d entry, out Vector2d direction)
        {
            entry = direction = default;
            if (Shape == null) return false;
            Vector3 local = transform.InverseTransformPoint(worldPoint);
            Polygon contour = Shape.Contour;
            entry = PolygonUtils.ClosestPointOnContour(contour, new Vector2d(local.x, local.y), out int edge, out _);
            direction = PolygonUtils.InwardNormal(contour, edge);
            return true;
        }

        /// <summary>Calcule un forage depuis un point du monde, sans rien modifier.</summary>
        public DrillPlan PlanDrill(Vector2 worldPoint)
        {
            if (!EntryFromWorld(worldPoint, out Vector2d entry, out Vector2d direction) || level == null) return null;
            return PlanDrill(entry, direction, level.drillWidth);
        }

        /// <summary>
        /// Calcule un forage complet (coupe et rassemblement) sans rien modifier. Un résultat invalide est journalisé
        /// avec ses entrées, pour être rejoué en test (CdC §5.5).
        /// </summary>
        public DrillPlan PlanDrill(Vector2d entry, Vector2d direction, double width)
        {
            if (Shape == null) return null;
            using (DrillMarker.Auto())
            {
                _cutter ??= new PlanetCutter();
                _merger ??= new PlanetMerger();
                _settings.SplinterArea = config != null ? config.splinterArea : DrillSettings.Default.SplinterArea;
                _settings.ProtectedPoint = CorePoint;
                _settings.Fallback = BooleanOps;

                var plan = new DrillPlan
                {
                    Before = Shape.Contour, Entry = entry, Direction = direction, Width = width, CoreBefore = CorePoint,
                };
                using (CutMarker.Auto()) plan.Cut = _cutter.Cut(plan.Before, entry, direction, width, _settings);
                plan.Refusal = plan.Cut.Refusal;
                if (HitsBlockedZone(plan.Before, entry, out DrillRefusal entryZoneRefusal))
                    plan.Refusal = entryZoneRefusal;
                else if (plan.Cut.SExit > 0 && HitsBlockedZone(plan.Before, plan.Cut.Exit, out DrillRefusal exitZoneRefusal))
                    plan.Refusal = exitZoneRefusal;

                CoreObjective coreRule = Objectives?.Core;
                if (plan.Refusal == DrillRefusal.None && plan.Cut.IsSuccess && CorePoint.HasValue && coreRule != null &&
                    !coreRule.GalleryClearsCore(entry, direction, width, plan.Cut.SExit, CorePoint.Value))
                    plan.Refusal = DrillRefusal.CoreTooClose;
                if (plan.Refusal == DrillRefusal.None)
                {
                    using (MergeMarker.Auto()) plan.Merge = _merger.Merge(plan.Cut);
                    plan.Refusal = plan.Merge.Refusal;
                }
                if (plan.Refusal == DrillRefusal.InvalidResult || plan.Refusal == DrillRefusal.AreaNotConserved)
                    Debug.LogWarning("[Planet] Forage annulé (" + plan.Refusal + "), ancien contour conservé. Entrées : " + Describe(plan), this);
                return plan;
            }
        }

        /// <summary>
        /// Applique un forage accepté : nouveau contour, fragments, mesh, collider, noyau ; puis prévient les objets
        /// ancrés (<see cref="Drilled"/>). Renvoie false si le plan n'est pas applicable (refusé, ou contour changé).
        /// </summary>
        public bool ApplyDrill(DrillPlan plan)
        {
            if (plan == null || !plan.IsAccepted || Shape == null || !ReferenceEquals(plan.Before, Shape.Contour)) return false;
            using (ApplyMarker.Auto())
            {
                plan.FragmentsBefore = _fragments.Clone();
                Polygon next = plan.Merge.Polygon;
                Shape.Replace(next);
                using (FragmentsMarker.Auto())
                    _fragments.ApplyDrill(plan.Cut, plan.Merge, next, config.minFragmentArea, config.maxFragments);
                if (CorePoint.HasValue)
                {
                    if (AnchorTransfer.Transfer(CorePoint.Value, plan.Cut, plan.Merge, out Vector2d core)) CorePoint = core;
                    else
                    {
                        CorePoint = null; // détruit par la galerie
                        CoreLost = true;
                    }
                }
                TransferZonesAfterDrill(plan.Before, plan.Cut, plan.Merge, next);
                StateVersion++;
                Rebuild();
            }
            LastDrill = plan;
            Drilled?.Invoke(plan);
            return true;
        }

        private void TransferZonesAfterDrill(Polygon before, CutResult cut, MergeResult merge, Polygon after)
        {
            for (int i = 0; i < _hazardZones.Count; i++)
            {
                HazardZoneTrack z = _hazardZones[i];
                if (!z.Alive) continue;
                if (z.Arc.TransferAfterDrill(before, cut, merge, after, out ContourArcZone moved)) z.Arc = moved;
                else z.Alive = false;
            }
            for (int i = _armoredZones.Count - 1; i >= 0; i--)
            {
                if (_armoredZones[i].TransferAfterDrill(before, cut, merge, after, out ContourArcZone moved))
                    _armoredZones[i] = moved;
                else _armoredZones.RemoveAt(i);
            }
        }

        /// <summary>
        /// Repousse d'un bourgeon en <paramref name="origin"/> selon <paramref name="outwardNormal"/> (CdC §4.1).
        /// Renvoie false et conserve l'ancien contour si l'union échoue ou invalide un invariant.
        /// </summary>
        public bool TryGrowBud(Vector2d origin, Vector2d outwardNormal, double budSize)
        {
            if (Shape == null || config == null) return false;
            _grower ??= new PlanetGrower();
            Polygon before = Shape.Contour;
            GrowResult r = _grower.GrowBud(before, origin, outwardNormal, budSize, BooleanOps);
            if (!r.IsSuccess) return false;

            Shape.Replace(r.Polygon);
            _fragments.ApplyGrowth(r.AddedLobes, r.Polygon, config.minFragmentArea, config.maxFragments);
            for (int i = 0; i < _hazardZones.Count; i++)
                if (_hazardZones[i].Alive) _hazardZones[i].Arc = _hazardZones[i].Arc.TransferAfterGrowth(before, r.Polygon);
            for (int i = 0; i < _armoredZones.Count; i++)
                _armoredZones[i] = _armoredZones[i].TransferAfterGrowth(before, r.Polygon);
            StateVersion++;
            Rebuild();
            ContourGrew?.Invoke(before, r.Polygon);
            return true;
        }

        /// <summary>
        /// Debug : remet la planète dans l'état d'avant <paramref name="plan"/> (contour, fragments, noyau), pour
        /// rejouer ce forage. Les objets ancrés ne sont pas restaurés.
        /// </summary>
        public bool Restore(DrillPlan plan)
        {
            if (plan == null || !TrySetContour(plan.Before)) return false;
            if (plan.FragmentsBefore != null) _fragments.CopyFrom(plan.FragmentsBefore);
            CorePoint = plan.CoreBefore;
            if (CorePoint.HasValue) CoreLost = false;
            Rebuild();
            return true;
        }

        /// <summary>Forage immédiat, sans animation (debug, tests). Renvoie la raison du refus, ou None.</summary>
        public DrillRefusal TryDrill(Vector2 worldPoint)
        {
            DrillPlan plan = PlanDrill(worldPoint);
            if (plan == null) return DrillRefusal.InvalidResult;
            if (plan.IsAccepted) ApplyDrill(plan);
            return plan.Refusal;
        }

        /// <summary>Aperçu de la galerie (Gizmos de debug) : la coupe seule.</summary>
        public CutResult PreviewCut(Vector2 worldPoint)
        {
            if (!EntryFromWorld(worldPoint, out Vector2d entry, out Vector2d direction) || level == null) return null;
            _cutter ??= new PlanetCutter();
            _settings.SplinterArea = config != null ? config.splinterArea : DrillSettings.Default.SplinterArea;
            _settings.ProtectedPoint = CorePoint;
            _settings.Fallback = BooleanOps;
            return _cutter.Cut(Shape.Contour, entry, direction, level.drillWidth, _settings);
        }

        /// <summary>Entrées d'un forage, rejouables : « w=… E=x,y d=x,y P=x,y,x,y… » (culture invariante).</summary>
        public static string Describe(DrillPlan plan)
        {
            CultureInfo inv = CultureInfo.InvariantCulture;
            var sb = new StringBuilder();
            sb.Append("w=").Append(plan.Width.ToString("R", inv))
              .Append(" E=").Append(plan.Entry.X.ToString("R", inv)).Append(',').Append(plan.Entry.Y.ToString("R", inv))
              .Append(" d=").Append(plan.Direction.X.ToString("R", inv)).Append(',').Append(plan.Direction.Y.ToString("R", inv))
              .Append(" P=");
            for (int i = 0; i < plan.Before.Count; i++)
                sb.Append(i > 0 ? "," : "").Append(plan.Before[i].X.ToString("R", inv)).Append(',').Append(plan.Before[i].Y.ToString("R", inv));
            return sb.ToString();
        }

        private void Rebuild()
        {
            if (config == null || _mesh == null || Shape == null) return;
            Polygon contour = Shape.Contour;
            _builder.BevelWidth = config.bevelWidth;
            _builder.BevelSegments = config.bevelSegments;
            _builder.EdgeShadeWidth = config.edgeShadeWidth;
            _builder.EdgeShadeAlpha = config.edgeShadeAlpha;

            bool built;
            using (MeshMarker.Auto())
                built = _builder.Build(_mesh, _fragments, contour, config.textureScale, config.wallDepth, config.scarWidth);
            if (!built)
            {
                // Ne doit pas arriver pour un contour validé : c'est un défaut de l'algorithme à corriger.
                Debug.LogError("[Planet] Échec de construction du mesh (" + contour.Count + " sommets, " +
                               _fragments.Fragments.Count + " fragments).", this);
                return;
            }
            if (_builder.LastSkippedFragments > 0)
                Debug.LogWarning("[Planet] " + _builder.LastSkippedFragments + " fragment(s) non triangulé(s).", this);

            using (ColliderMarker.Auto())
            {
                _colliderPath.Clear();
                for (int i = 0; i < contour.Count; i++) _colliderPath.Add(PlanetMeshBuilder.ToVector2(contour[i]));
                _collider ??= GetComponent<PolygonCollider2D>();
                _collider.pathCount = 1;
                _collider.SetPath(0, _colliderPath);
            }

            _meshRenderer ??= GetComponent<MeshRenderer>();
            if (_meshRenderer != null)
            {
                _planetBlock ??= new MaterialPropertyBlock();
                Bounds b = _mesh.bounds;
                float radius = Mathf.Max(1f, Mathf.Max(b.extents.x, b.extents.y));
                _planetBlock.SetVector(PlanetCenterRadiusId, new Vector4(b.center.x, b.center.y, radius, 0f));
                _meshRenderer.SetPropertyBlock(_planetBlock);
            }
            Rebuilt?.Invoke();
        }

        private void OnDrawGizmos()
        {
            if (Shape == null || _builder == null) return;
            GeometryGizmos.Draw(transform, Shape.Contour, _builder.LastTriangles, gizmos);
        }
    }
}
