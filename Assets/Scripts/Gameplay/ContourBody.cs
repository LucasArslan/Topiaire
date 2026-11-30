using Topiaire.Core;
using Topiaire.Rendering;
using UnityEngine;

namespace Topiaire.Gameplay
{
    /// <summary>
    /// Corps qui se déplace sur le contour de la planète en abscisse curviligne, sans physique (CdC §2) :
    /// robot, crabes. Position = point d'abscisse <see cref="ArcLength"/> + <see cref="Height"/> × normale sortante,
    /// axe Y local orienté selon la normale. Après chaque forage, il reçoit la translation de son côté et il est
    /// reprojeté (<see cref="AnchorTransfer"/>) ; s'il était dans la galerie, <see cref="OnSwallowed"/> est appelé.
    /// </summary>
    public abstract class ContourBody : MonoBehaviour
    {
        [SerializeField] protected Planet planet;

        /// <summary>Abscisse curviligne sur le contour courant (repère de la planète).</summary>
        public double ArcLength { get; protected set; }

        /// <summary>Hauteur au-dessus de la surface, le long de la normale sortante (saut-fusée).</summary>
        public float Height { get; protected set; }

        public Planet Planet => planet;

        protected double ContourLength => planet != null && planet.Shape != null ? ContourPath.Length(planet.Shape.Contour) : 0;

        protected virtual void OnEnable()
        {
            if (planet != null)
            {
                planet.Drilled += HandleDrilled;
                planet.ContourGrew += HandleContourGrew;
            }
        }

        protected virtual void OnDisable()
        {
            if (planet != null)
            {
                planet.Drilled -= HandleDrilled;
                planet.ContourGrew -= HandleContourGrew;
            }
        }

        /// <summary>Pose le corps sur la planète, à l'abscisse donnée.</summary>
        public void Place(Planet target, double arcLength)
        {
            if (isActiveAndEnabled && planet != null)
            {
                planet.Drilled -= HandleDrilled;
                planet.ContourGrew -= HandleContourGrew;
            }
            planet = target;
            if (isActiveAndEnabled && planet != null)
            {
                planet.Drilled += HandleDrilled;
                planet.ContourGrew += HandleContourGrew;
            }
            ArcLength = ContourPath.Wrap(arcLength, ContourLength);
            UpdateTransform();
        }

        private void HandleContourGrew(Polygon before, Polygon after)
        {
            Vector2d oldPos = ContourPath.PointAt(before, ArcLength, out _, out _);
            PolygonUtils.ClosestPointOnContour(after, oldPos, out int edge, out double t);
            ArcLength = ContourPath.ArcLengthOf(after, edge, t);
            UpdateTransform();
        }

        /// <summary>Position locale (repère de la planète) du point du contour sous le corps.</summary>
        public Vector2d SurfacePoint(out Vector2d outward)
        {
            Polygon c = planet.Shape.Contour;
            Vector2d p = ContourPath.PointAt(c, ArcLength, out int edge, out _);
            outward = -PolygonUtils.InwardNormal(c, edge);
            return p;
        }

        protected void UpdateTransform()
        {
            if (planet == null || planet.Shape == null) return;
            Vector2d p = SurfacePoint(out Vector2d outward);
            Transform pt = planet.transform;
            Vector2d at = p + outward * Height;
            transform.position = pt.TransformPoint(PlanetMeshBuilder.ToVector2(at));
            Vector3 up = pt.TransformDirection(PlanetMeshBuilder.ToVector2(outward));
            transform.rotation = Quaternion.LookRotation(Vector3.forward, up);
        }

        private void HandleDrilled(DrillPlan plan)
        {
            if (!OnDrilledOverride(plan)) return;
            Polygon before = plan.Before;
            Vector2d surface = ContourPath.PointAt(before, ArcLength, out int edge, out double t);
            if (Height < -AnchorTransfer.InwardProbe)
            {
                // Sous la surface (fouisseur) : c'est le point intérieur qui décide s'il survit ; la position suit
                // son point de surface (le point le plus proche du point intérieur peut être sur une autre arête).
                Vector2d inside = surface - PolygonUtils.InwardNormal(before, edge) * Height;
                if (!AnchorTransfer.Transfer(inside, plan.Cut, plan.Merge, out Vector2d movedInside))
                {
                    OnSwallowed();
                    return;
                }
                Polygon now = planet.Shape.Contour;
                if (AnchorTransfer.Transfer(before, new Core.EdgeAnchor(edge, t), plan.Cut, plan.Merge, now, out Core.EdgeAnchor kept))
                    ArcLength = ContourPath.ArcLengthOf(now, kept.Edge, kept.T);
                else
                {
                    // Surface emportée mais pas le point intérieur : on remonte au plus près.
                    PolygonUtils.ClosestPointOnContour(now, movedInside, out int e2, out double t2);
                    ArcLength = ContourPath.ArcLengthOf(now, e2, t2);
                }
                UpdateTransform();
                return;
            }
            if (AnchorTransfer.Transfer(before, new Core.EdgeAnchor(edge, t), plan.Cut, plan.Merge, planet.Shape.Contour,
                                        out Core.EdgeAnchor moved))
            {
                ArcLength = ContourPath.ArcLengthOf(planet.Shape.Contour, moved.Edge, moved.T);
                UpdateTransform();
            }
            else OnSwallowed();
        }

        /// <summary>Renvoie false si le corps gère lui-même ce forage (le robot qui fore).</summary>
        protected virtual bool OnDrilledOverride(DrillPlan plan) => true;

        /// <summary>Le corps était dans la galerie ou dans un morceau éjecté.</summary>
        protected abstract void OnSwallowed();
    }
}
