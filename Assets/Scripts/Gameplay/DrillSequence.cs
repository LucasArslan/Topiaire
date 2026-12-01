using System.Collections.Generic;
using Topiaire.Core;
using Topiaire.Gameplay.Config;
using Topiaire.Rendering;
using UnityEngine;

namespace Topiaire.Gameplay
{
    /// <summary>
    /// Animation du forage (CdC §5.6) : la forme finale est calculée d'un seul coup au départ (<see cref="DrillPlan"/>),
    /// l'animation ne fait que la montrer, puis la planète l'applique.
    /// <list type="bullet">
    /// <item>Drilling : une bande sombre (la galerie) avance de l'entrée E à la sortie X.</item>
    /// <item>Splitting : la planète est remplacée par ses morceaux (objets temporaires) ; galerie et éclats partent.</item>
    /// <item>Closing : chaque morceau glisse de ±w/2·t̂ avec un ease-in ; secousse de caméra à l'impact.</item>
    /// </list>
    /// Les morceaux sont construits depuis les fragments du forage déjà appliqué sur une copie : la texture des
    /// morceaux est exactement celle de la planète avant et après (aucun saut au moment de l'application).
    /// Hors Play mode, <see cref="Drill(Vector2)"/> applique le forage immédiatement.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Planet))]
    public sealed class DrillSequence : MonoBehaviour
    {
        private const float GalleryZ = -0.02f;
        private const float DebrisSpeed = 1.5f;

        [SerializeField] private CameraShake cameraShake;

        private Planet _planet;
        private DrillStateMachine _machine;
        private readonly PlanetMeshBuilder _builder = new PlanetMeshBuilder();
        private readonly List<Piece> _pieces = new List<Piece>(8);
        private GameObject _gallery;
        private Mesh _galleryMesh;

        private sealed class Piece
        {
            public GameObject Go;
            public Mesh Mesh;
            public Vector3 Final;     // position locale à la fin
            public Vector3 Start;     // position locale au début de Closing
            public Vector3 Velocity;  // éclats éjectés
            public bool Ejected;
        }

        public DrillState State => _machine?.State ?? DrillState.Walking;
        public bool IsBusy => _machine != null && _machine.IsBusy;

        /// <summary>Raison du dernier refus (None si le dernier forage a été accepté).</summary>
        public DrillRefusal LastRefusal { get; private set; }

        public DrillStateMachine Machine => EnsureMachine();

        private void Awake() => _planet = GetComponent<Planet>();

        private Planet Target => _planet != null ? _planet : (_planet = GetComponent<Planet>());

        private DrillStateMachine EnsureMachine()
        {
            if (_machine != null) return _machine;
            _planet ??= GetComponent<Planet>();
            var cfg = _planet.Config;
            _machine = cfg != null
                ? new DrillStateMachine(cfg.drillingDuration, cfg.splittingDuration, cfg.closingDuration)
                : new DrillStateMachine(0.3f, 0.15f, 0.25f);
            _machine.Entered += OnEntered;
            _machine.Impact += OnImpact;
            _machine.Completed += OnCompleted;
            return _machine;
        }

        /// <summary>Fore depuis un point du monde. Renvoie false si un forage est en cours ou si le forage est refusé.</summary>
        public bool Drill(Vector2 worldPoint)
        {
            if (IsBusy) return false;
            DrillPlan plan = Target != null ? Target.PlanDrill(worldPoint) : null;
            return Run(plan);
        }

        /// <summary>Joue un forage déjà calculé (rejouer en debug).</summary>
        public bool Run(DrillPlan plan)
        {
            if (IsBusy) return false;
            LastRefusal = plan == null ? DrillRefusal.InvalidResult : plan.Refusal;
            if (plan == null || !plan.IsAccepted) return false;
            if (!Application.isPlaying) return Target.ApplyDrill(plan);
            return EnsureMachine().Begin(plan);
        }

        private void Update()
        {
            if (_machine == null || !_machine.IsBusy) return;
            _machine.Tick(Time.deltaTime);
            Animate(Time.deltaTime);
        }

        private void OnDisable()
        {
            _machine?.Skip();
        }

        // ---------- États ----------

        private void OnEntered(DrillState state)
        {
            DrillPlan plan = _machine.Plan;
            switch (state)
            {
                case DrillState.Drilling:
                    CreateGallery(plan);
                    SfxPlayer.Play(SfxId.Drill);
                    break;
                case DrillState.Splitting:
                    CreatePieces(plan);
                    SetPlanetVisible(false);
                    if (_gallery != null) _gallery.SetActive(false);
                    break;
                case DrillState.Closing:
                    foreach (Piece p in _pieces) p.Start = p.Go.transform.localPosition;
                    break;
            }
        }

        private void OnImpact(DrillPlan plan)
        {
            SfxPlayer.Play(SfxId.Impact, plan.Merge != null && plan.Merge.Rejoined ? 1f : 1.2f);
            if (cameraShake == null || _planet.Config == null) return;
            if (plan.Merge != null && plan.Merge.Rejoined)
                cameraShake.Shake(_planet.Config.impactShakeAmplitude, _planet.Config.impactShakeDuration);
        }

        private void OnCompleted(DrillPlan plan)
        {
            _planet.ApplyDrill(plan);
            Cleanup();
            SetPlanetVisible(true);
        }

        private void Animate(float dt)
        {
            if (_machine == null) return;
            switch (_machine.State)
            {
                case DrillState.Drilling:
                    UpdateGallery(_machine.Plan, _machine.Progress);
                    break;
                case DrillState.Splitting:
                case DrillState.Closing:
                    float e = _machine.State == DrillState.Closing ? DrillStateMachine.EaseIn(_machine.Progress) : 0f;
                    foreach (Piece p in _pieces)
                    {
                        if (p.Ejected)
                        {
                            p.Go.transform.localPosition += p.Velocity * dt;
                            p.Go.transform.localScale = Vector3.one * Mathf.Max(0f, p.Go.transform.localScale.x - 2f * dt);
                        }
                        else if (_machine.State == DrillState.Closing)
                            p.Go.transform.localPosition = Vector3.LerpUnclamped(p.Start, p.Final, e);
                    }
                    break;
            }
        }

        // ---------- Galerie ----------

        private void CreateGallery(DrillPlan plan)
        {
            _gallery = NewChild("Gallery", out _galleryMesh, 1);
            UpdateGallery(plan, 0f);
        }

        private void UpdateGallery(DrillPlan plan, float progress)
        {
            if (_galleryMesh == null) return;
            CutResult c = plan.Cut;
            double length = c.SExit * progress;
            double h = c.Width * 0.5;
            Vector2d e = c.Frame.Origin, s = c.Frame.S * length, t = c.Frame.T * h;
            var v = new List<Vector3>(4)
            {
                V3(e - t, GalleryZ), V3(e + s - t, GalleryZ), V3(e + s + t, GalleryZ), V3(e + t, GalleryZ),
            };
            _galleryMesh.Clear();
            _galleryMesh.SetVertices(v);
            _galleryMesh.SetUVs(0, new List<Vector2> { Vector2.zero, Vector2.right, Vector2.one, Vector2.up });
            // Le repère (s, t) est direct : (0, 1, 2) est anti-horaire, donc (0, 2, 1) est vu depuis −z.
            _galleryMesh.SetTriangles(new[] { 0, 2, 1, 0, 3, 2 }, 0);
            _galleryMesh.RecalculateBounds();
        }

        // ---------- Morceaux ----------

        /// <summary>
        /// Morceaux temporaires : fragments du forage appliqué sur une copie, regroupés par translation reçue
        /// (A : +w/2·t̂, B : −w/2·t̂, ou nulle), placés à leur position de départ ; plus les éclats éjectés.
        /// </summary>
        private void CreatePieces(DrillPlan plan)
        {
            Cleanup();
            _builder.BevelWidth = _planet.Config.bevelWidth;
            _builder.BevelSegments = _planet.Config.bevelSegments;
            _builder.EdgeShadeWidth = _planet.Config.edgeShadeWidth;
            _builder.EdgeShadeAlpha = _planet.Config.edgeShadeAlpha;
            CutResult c = plan.Cut;
            MergeResult m = plan.Merge;
            GameConfig cfg = _planet.Config;

            FragmentSet after = _planet.Fragments.Clone();
            after.ApplyDrill(c, m, m.Polygon, cfg.minFragmentArea, cfg.maxFragments);
            Vector2d largestOffset = LargestOffset(_planet.Fragments);

            if (c.Kind == CutKind.Notch)
                AddGroup(after, Vector2d.Zero, c.RemainingWorld(), largestOffset, true);
            else if (m.Rejoined)
            {
                AddGroup(after, c.ShiftA, Translate(c.PieceAWorld(), c.ShiftA), largestOffset, false);
                AddGroup(after, c.ShiftB, Translate(c.PieceBWorld(), c.ShiftB), largestOffset, false);
            }
            else
                AddGroup(after, Vector2d.Zero, c.AreaA >= c.AreaB ? c.PieceAWorld() : c.PieceBWorld(), largestOffset, true);

            foreach (Polygon ejected in m.Ejected) AddDebris(c, ejected, largestOffset);
        }

        private void AddGroup(FragmentSet after, Vector2d shift, Polygon walls, Vector2d fallbackOffset, bool zeroShift)
        {
            var group = new List<Fragment>();
            if (after.LastShifts.Count == after.Fragments.Count)
            {
                for (int i = 0; i < after.Fragments.Count; i++)
                    if ((after.LastShifts[i] - shift).LengthSquared < 1e-12) group.Add(after.Fragments[i]);
            }
            else
            {
                // Fragments consolidés : le morceau entier, avec un seul décalage de texture (V1).
                group.Add(new Fragment(walls, fallbackOffset - shift));
            }
            if (group.Count == 0) return;

            var set = new FragmentSet();
            set.Assign(group);
            GameObject go = NewChild("Piece", out Mesh mesh, -1);
            GameConfig cfg = _planet.Config;
            if (!_builder.Build(mesh, set, walls, cfg.textureScale, cfg.wallDepth, cfg.scarWidth))
            {
                DestroyNow(go, mesh);
                return;
            }
            Vector3 final = Vector3.zero;
            Vector3 start = zeroShift ? final : -V3(shift, 0f);
            go.transform.localPosition = start;
            _pieces.Add(new Piece { Go = go, Mesh = mesh, Final = final, Start = start });
        }

        private void AddDebris(CutResult c, Polygon ejected, Vector2d uvOffset)
        {
            Vector2d centre = Centroid(ejected);
            Polygon local = Translate(ejected, centre * -1);
            GameObject go = NewChild("Debris", out Mesh mesh, -1);
            GameConfig cfg = _planet.Config;
            if (!_builder.Build(mesh, local, PlanetMeshBuilder.ToVector2(centre + uvOffset), cfg.textureScale, cfg.wallDepth))
            {
                DestroyNow(go, mesh);
                return;
            }
            go.transform.localPosition = V3(centre, 0f);
            // Les éclats s'écartent de l'axe de forage, du côté où ils sont.
            Vector2d rel = c.Frame.ToLocal(centre);
            Vector2d away = c.Frame.T * (rel.Y >= 0 ? 1 : -1);
            _pieces.Add(new Piece { Go = go, Mesh = mesh, Ejected = true, Velocity = V3(away, 0f) * DebrisSpeed });
        }

        // ---------- Utilitaires ----------

        /// <summary>Enfant temporaire avec les matériaux de la planète (slot = un seul matériau, −1 = tous).</summary>
        private GameObject NewChild(string name, out Mesh mesh, int materialSlot)
        {
            var go = new GameObject(name) { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(transform, false);
            mesh = PlanetMeshBuilder.CreateDynamicMesh(name);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            Material[] mats = GetComponent<MeshRenderer>().sharedMaterials;
            if (materialSlot >= 0 && mats.Length > 0) r.sharedMaterial = mats[Mathf.Min(materialSlot, mats.Length - 1)];
            else r.sharedMaterials = mats;
            return go;
        }

        private void Cleanup()
        {
            foreach (Piece p in _pieces) DestroyNow(p.Go, p.Mesh);
            _pieces.Clear();
            if (_gallery != null) DestroyNow(_gallery, _galleryMesh);
            _gallery = null;
            _galleryMesh = null;
        }

        private static void DestroyNow(GameObject go, Mesh mesh)
        {
            if (Application.isPlaying)
            {
                Destroy(go);
                if (mesh != null) Destroy(mesh);
            }
            else
            {
                DestroyImmediate(go);
                if (mesh != null) DestroyImmediate(mesh);
            }
        }

        private void SetPlanetVisible(bool visible)
        {
            var r = GetComponent<MeshRenderer>();
            if (r != null) r.enabled = visible;
        }

        private static Vector2d LargestOffset(FragmentSet set)
        {
            Vector2d offset = Vector2d.Zero;
            double best = -1;
            foreach (Fragment f in set.Fragments)
            {
                double a = Predicates.SignedArea(f.Shape);
                if (a > best)
                {
                    best = a;
                    offset = f.UvOffset;
                }
            }
            return offset;
        }

        private static Polygon Translate(Polygon p, Vector2d d)
        {
            var pts = new List<Vector2d>(p.Count);
            for (int i = 0; i < p.Count; i++) pts.Add(p[i] + d);
            return new Polygon(pts);
        }

        private static Vector2d Centroid(Polygon p)
        {
            Vector2d sum = Vector2d.Zero;
            for (int i = 0; i < p.Count; i++) sum = sum + p[i];
            return sum * (1.0 / p.Count);
        }

        private static Vector3 V3(Vector2d v, float z) => new Vector3((float)v.X, (float)v.Y, z);
    }
}
