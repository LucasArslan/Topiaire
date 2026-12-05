using System.Collections.Generic;
using Clipper2Lib;

namespace Topiaire.Core.Boolean
{
    // Adaptateur Clipper2 de IPolygonBooleanOps : le seul endroit du code de jeu où Clipper2 est appelé.
    public sealed class ClipperBooleanOps : IPolygonBooleanOps
    {
        private const int Precision = 6;

        public List<List<Vector2d>> Difference(IReadOnlyList<Vector2d> subject, IReadOnlyList<Vector2d> clip) =>
            FromPaths(Clipper.Difference(ToPaths(subject), ToPaths(clip), FillRule.NonZero, Precision));

        public List<List<Vector2d>> Union(IReadOnlyList<Vector2d> a, IReadOnlyList<Vector2d> b) =>
            FromPaths(Clipper.Union(ToPaths(a), ToPaths(b), FillRule.NonZero, Precision));

        private static PathsD ToPaths(IReadOnlyList<Vector2d> pts)
        {
            var path = new PathD(pts.Count);
            for (int i = 0; i < pts.Count; i++) path.Add(new PointD(pts[i].X, pts[i].Y));
            return new PathsD { path };
        }

        private static List<List<Vector2d>> FromPaths(PathsD paths)
        {
            var result = new List<List<Vector2d>>(paths.Count);
            foreach (PathD path in paths)
            {
                var list = new List<Vector2d>(path.Count);
                foreach (PointD p in path) list.Add(new Vector2d(p.x, p.y));
                result.Add(list);
            }
            return result;
        }
    }
}
