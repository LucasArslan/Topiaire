using System.Collections.Generic;

namespace Topiaire.Core
{
    /// <summary>Ancre d'un objet posé sur le contour : arête et position 0-1 sur l'arête (CdC §5.6).</summary>
    public readonly struct EdgeAnchor
    {
        public readonly int Edge;
        public readonly double T;

        public EdgeAnchor(int edge, double t)
        {
            Edge = edge;
            T = t;
        }

        public Vector2d PointOn(IReadOnlyList<Vector2d> contour)
        {
            int n = contour.Count;
            int e = Polygon.Mod(Edge, n);
            Vector2d a = contour[e], b = contour[(e + 1) % n];
            return a + (b - a) * T;
        }

        public override string ToString() => "(arête " + Edge + ", " + T.ToString("0.###") + ")";
    }

    /// <summary>
    /// Transfert des objets posés sur la planète après un forage (CdC §5.6). Pendant la coupe, l'objet reçoit la
    /// translation de son côté, puis il est reprojeté sur le nouveau contour. S'il était dans la galerie (ou dans un
    /// morceau éjecté), il est détruit.
    /// </summary>
    public static class AnchorTransfer
    {
        /// <summary>
        /// Décalage vers l'intérieur pour classer un point posé sur le bord : un point exactement sur le contour
        /// n'est ni dedans ni dehors. Plus petit que toute galerie (w ≥ 0,1) et plus grand que ε.
        /// </summary>
        public const double InwardProbe = 0.01;

        /// <summary>Objet posé sur le contour : renvoie false s'il est détruit, sinon sa nouvelle ancre.</summary>
        public static bool Transfer(IReadOnlyList<Vector2d> oldContour, EdgeAnchor anchor, CutResult cut, MergeResult merge,
                                    IReadOnlyList<Vector2d> newContour, out EdgeAnchor result)
        {
            result = anchor;
            Vector2d onEdge = anchor.PointOn(oldContour);
            Vector2d probe = onEdge + PolygonUtils.InwardNormal(oldContour, anchor.Edge) * InwardProbe;
            if (DrillOutcome.Locate(cut, merge, probe, out Vector2d shift) == PointFate.Destroyed) return false;
            PolygonUtils.ClosestPointOnContour(newContour, onEdge + shift, out int edge, out double t);
            result = new EdgeAnchor(edge, t);
            return true;
        }

        /// <summary>Objet placé par une position locale (zone, noyau) : false s'il est détruit, sinon sa nouvelle position.</summary>
        public static bool Transfer(Vector2d position, CutResult cut, MergeResult merge, out Vector2d result)
        {
            result = position;
            if (DrillOutcome.Locate(cut, merge, position, out Vector2d shift) == PointFate.Destroyed) return false;
            result = position + shift;
            return true;
        }
    }
}
