using System;
using System.Collections.Generic;

namespace Topiaire.Core
{
    /// <summary>État d'une zone mortelle intermittente (CdC §4.2).</summary>
    public enum HazardState
    {
        Dormant,
        Alert,
        Active,
    }

    /// <summary>
    /// Cycle périodique Dormant → Alerte → Actif d'une zone mortelle (CdC §4.2), avec déphasage configurable.
    /// Pur calcul sans UnityEngine.
    /// </summary>
    public readonly struct HazardZoneCycle
    {
        public readonly double DormantDuration;
        public readonly double AlertDuration;
        public readonly double ActiveDuration;
        public readonly double PhaseOffset;

        public double Period => DormantDuration + AlertDuration + ActiveDuration;

        public HazardZoneCycle(double dormantDuration, double alertDuration, double activeDuration, double phaseOffset = 0)
        {
            if (dormantDuration < 0 || alertDuration < 0 || activeDuration < 0)
                throw new ArgumentOutOfRangeException("Les durées d'une zone mortelle doivent être ≥ 0.");
            DormantDuration = dormantDuration;
            AlertDuration = alertDuration;
            ActiveDuration = activeDuration;
            PhaseOffset = phaseOffset;
        }

        public HazardState StateAt(double time)
        {
            double p = Period;
            if (p <= 0) return HazardState.Dormant;
            double phase = ((time + PhaseOffset) % p + p) % p;
            if (phase < DormantDuration) return HazardState.Dormant;
            if (phase < DormantDuration + AlertDuration) return HazardState.Alert;
            return ActiveDuration > 0 ? HazardState.Active : HazardState.Dormant;
        }

        /// <summary>Avancement dans [0, 1[ à l'intérieur de la phase courante (clignotement d'alerte).</summary>
        public double PhaseProgressAt(double time)
        {
            double p = Period;
            if (p <= 0) return 0;
            double phase = ((time + PhaseOffset) % p + p) % p;
            if (phase < DormantDuration) return DormantDuration > 0 ? phase / DormantDuration : 0;
            phase -= DormantDuration;
            if (phase < AlertDuration) return AlertDuration > 0 ? phase / AlertDuration : 0;
            phase -= AlertDuration;
            return ActiveDuration > 0 ? phase / ActiveDuration : 0;
        }
    }

    /// <summary>
    /// Arc orienté [StartArc, StartArc + Span] le long du contour fermé (CdC §4.2 zones mortelles, §4.3 zones blindées).
    /// Gère le bouclage autour de s = 0, le test d'appartenance d'un point de surface et le transfert après forage ou repousse.
    /// </summary>
    public readonly struct ContourArcZone
    {
        public readonly double StartArc;
        public readonly double Span;
        public readonly double ContourLength;

        public double EndArc => ContourPath.Wrap(StartArc + Span, ContourLength);

        public ContourArcZone(double startArc, double endArc, double contourLength)
        {
            ContourLength = contourLength > 0 ? contourLength : 0;
            if (ContourLength <= 0)
            {
                StartArc = 0;
                Span = 0;
                return;
            }
            StartArc = ContourPath.Wrap(startArc, ContourLength);
            double rawDiff = endArc - startArc;
            if (rawDiff >= ContourLength)
                Span = ContourLength;
            else if (rawDiff > 0)
                Span = rawDiff;
            else
                Span = ContourPath.Wrap(rawDiff, ContourLength);
        }

        private ContourArcZone(double wrappedStart, double span, double contourLength, bool direct)
        {
            ContourLength = contourLength;
            StartArc = ContourPath.Wrap(wrappedStart, contourLength);
            Span = Math.Min(contourLength, Math.Max(0, span));
        }

        public bool ContainsArc(double s, double tolerance = GeometryConstants.Epsilon)
        {
            if (ContourLength <= 0 || Span <= 0) return false;
            if (Span >= ContourLength) return true;
            double wrapped = ContourPath.Wrap(s, ContourLength);
            double d = ContourPath.Wrap(wrapped - StartArc, ContourLength);
            return d <= Span + tolerance || ContourLength - d <= tolerance;
        }

        /// <summary>Vrai si <paramref name="point"/> est sur le contour (à <paramref name="tolerance"/> près) et dans l'arc.</summary>
        public bool ContainsContourPoint(IReadOnlyList<Vector2d> contour, Vector2d point,
                                         double tolerance = GeometryConstants.Epsilon)
        {
            if (contour == null || contour.Count < 3 || Span <= 0) return false;
            Vector2d proj = PolygonUtils.ClosestPointOnContour(contour, point, out int edge, out double t);
            if ((proj - point).LengthSquared > tolerance * tolerance) return false;
            double s = ContourPath.ArcLengthOf(contour, edge, t);
            return ContainsArc(s, tolerance);
        }

        /// <summary>
        /// Transfère l'arc à travers un forage (échantillonnage le long de l'arc). Renvoie false si toute la zone était
        /// dans la galerie ou dans un morceau éjecté.
        /// </summary>
        public bool TransferAfterDrill(Polygon before, CutResult cut, MergeResult merge, Polygon after,
                                       out ContourArcZone moved)
        {
            moved = default;
            if (before == null || after == null || Span <= GeometryConstants.Epsilon) return false;

            int samples = Math.Max(9, (int)Math.Ceiling(Span / 0.1) + 1);
            var kept = new List<double>(samples);
            for (int i = 0; i < samples; i++)
            {
                double s = StartArc + Span * i / (samples - 1);
                ContourPath.PointAt(before, s, out int edge, out double t);
                if (AnchorTransfer.Transfer(before, new EdgeAnchor(edge, t), cut, merge, after, out EdgeAnchor next))
                    kept.Add(ContourPath.ArcLengthOf(after, next.Edge, next.T));
            }
            return RebuildFromOrderedSamples(kept, ContourPath.Length(after), out moved);
        }

        /// <summary>Reprojette l'arc sur le contour après une repousse (la matière existante n'a pas translaté).</summary>
        public ContourArcZone TransferAfterGrowth(Polygon before, Polygon after)
        {
            double newLen = ContourPath.Length(after);
            if (before == null || after == null || newLen <= 0 || Span <= 0) return default;
            int samples = Math.Max(9, (int)Math.Ceiling(Span / 0.2) + 1);
            var projected = new List<double>(samples);
            for (int i = 0; i < samples; i++)
            {
                Vector2d p = ContourPath.PointAt(before, StartArc + Span * i / (samples - 1), out _, out _);
                PolygonUtils.ClosestPointOnContour(after, p, out int edge, out double t);
                projected.Add(ContourPath.ArcLengthOf(after, edge, t));
            }
            return RebuildFromOrderedSamples(projected, newLen, out ContourArcZone moved)
                ? moved
                : new ContourArcZone(StartArc, Math.Min(Span, newLen), newLen, true);
        }

        private static bool RebuildFromOrderedSamples(List<double> kept, double newLength, out ContourArcZone moved)
        {
            moved = default;
            if (kept.Count < 2 || newLength <= 0) return false;
            double first = kept[0];
            double last = kept[kept.Count - 1];
            double span = ContourPath.Wrap(last - first, newLength);
            if (span < GeometryConstants.Epsilon) return false;
            moved = new ContourArcZone(first, span, newLength, true);
            return true;
        }
    }
}
