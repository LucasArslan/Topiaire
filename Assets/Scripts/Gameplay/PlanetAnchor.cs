using System;
using Topiaire.Core;
using Topiaire.Rendering;
using UnityEngine;
using EdgeAnchor = Topiaire.Core.EdgeAnchor;

namespace Topiaire.Gameplay
{
    // Objet posé sur la planète (gemme, ennemi, source).
    [DisallowMultipleComponent]
    public sealed class PlanetAnchor : MonoBehaviour
    {
        public enum Mode
        {
            // Sur le contour : (arête, t), orienté selon la normale sortante.
            OnContour,
            // À l'intérieur : position locale.
            Inside,
        }

        [SerializeField] private Planet planet;
        [SerializeField] private Mode mode = Mode.OnContour;
        [Tooltip("Hauteur au-dessus de la surface, le long de la normale sortante (mode OnContour).")]
        [SerializeField] private float surfaceOffset;
        [Tooltip("Oriente l'axe Y local selon la normale sortante (mode OnContour).")]
        [SerializeField] private bool alignToSurface = true;

        private EdgeAnchor _edge;
        private Vector2d _inside;
        private bool _attached;

        public Planet Planet => planet;
        public Mode AnchorMode => mode;
        public EdgeAnchor Edge => _edge;
        public bool IsAttached => _attached;

        // L'objet était dans la galerie ou dans un morceau éjecté.
        public event Action<PlanetAnchor> Destroyed;

        private void OnEnable()
        {
            if (planet == null) planet = GetComponentInParent<Planet>();
            if (planet == null) return;
            planet.Drilled += OnDrilled;
            planet.ContourGrew += OnContourGrew;
            if (!_attached) AttachHere();
        }

        private void OnDisable()
        {
            if (planet != null)
            {
                planet.Drilled -= OnDrilled;
                planet.ContourGrew -= OnContourGrew;
            }
        }

        // Ancre l'objet sur la planète, au point le plus proche de sa position actuelle.
        public void Attach(Planet target, Mode anchorMode)
        {
            if (planet != null)
            {
                planet.Drilled -= OnDrilled;
                planet.ContourGrew -= OnContourGrew;
            }
            planet = target;
            mode = anchorMode;
            _attached = false;
            if (planet == null) return;
            if (isActiveAndEnabled)
            {
                planet.Drilled += OnDrilled;
                planet.ContourGrew += OnContourGrew;
            }
            AttachHere();
        }

        // Ancre l'objet à une arête donnée (données de niveau).
        public void Attach(Planet target, EdgeAnchor anchor)
        {
            Attach(target, Mode.OnContour);
            if (planet == null || planet.Shape == null) return;
            _edge = anchor;
            _attached = true;
            Place();
        }

        private void AttachHere()
        {
            if (planet == null || planet.Shape == null) return;
            Vector3 local = planet.transform.InverseTransformPoint(transform.position);
            var p = new Vector2d(local.x, local.y);
            if (mode == Mode.Inside)
                _inside = p;
            else
            {
                PolygonUtils.ClosestPointOnContour(planet.Shape.Contour, p, out int edge, out double t);
                _edge = new EdgeAnchor(edge, t);
            }
            _attached = true;
            Place();
        }

        private void OnDrilled(DrillPlan plan)
        {
            if (!_attached) return;
            bool kept;
            if (mode == Mode.Inside)
            {
                kept = AnchorTransfer.Transfer(_inside, plan.Cut, plan.Merge, out Vector2d moved);
                if (kept) _inside = moved;
            }
            else
            {
                kept = AnchorTransfer.Transfer(plan.Before, _edge, plan.Cut, plan.Merge, planet.Shape.Contour, out EdgeAnchor moved);
                if (kept) _edge = moved;
            }
            if (kept)
            {
                Place();
                return;
            }
            _attached = false;
            Destroyed?.Invoke(this);
            gameObject.SetActive(false);
        }

        private void OnContourGrew(Polygon before, Polygon after)
        {
            if (!_attached || mode != Mode.OnContour) return;
            Vector2d oldPoint = _edge.PointOn(before);
            PolygonUtils.ClosestPointOnContour(after, oldPoint, out int edge, out double t);
            _edge = new EdgeAnchor(edge, t);
            Place();
        }

        // Place l'objet depuis son ancre (repère de la planète vers le monde).
        private void Place()
        {
            Transform pt = planet.transform;
            if (mode == Mode.Inside)
            {
                transform.position = pt.TransformPoint(PlanetMeshBuilder.ToVector2(_inside));
                return;
            }
            Polygon contour = planet.Shape.Contour;
            Vector2d p = _edge.PointOn(contour);
            Vector2d outward = -PolygonUtils.InwardNormal(contour, _edge.Edge);
            Vector2d at = p + outward * surfaceOffset;
            transform.position = pt.TransformPoint(PlanetMeshBuilder.ToVector2(at));
            if (alignToSurface)
            {
                Vector3 up = pt.TransformDirection(PlanetMeshBuilder.ToVector2(outward));
                transform.rotation = Quaternion.LookRotation(Vector3.forward, up);
            }
        }
    }
}
