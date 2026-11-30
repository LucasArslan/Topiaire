using System.Collections.Generic;

namespace Topiaire.Core
{
    /// <summary>
    /// Triangulation par ear clipping, écrite par l'équipe sans bibliothèque (CdC §5.4).
    /// <list type="number">
    /// <item>Les sommets sont chaînés dans une liste circulaire (tableaux prev / next).</item>
    /// <item>Un sommet b, de voisins a et c, est une oreille si le virage a → b → c est convexe
    /// (Orientation(a, b, c) &gt; 0) et si aucun autre sommet n'est dans le triangle abc (bord compris).</item>
    /// <item>On émet le triangle (a, b, c), on retire b, et on recommence jusqu'à 3 sommets.</item>
    /// </list>
    /// Un polygone simple à n sommets donne exactement n − 2 triangles, tous anti-horaires, de même aire
    /// totale (théorème des deux oreilles). Coût O(n²) en pratique, O(n³) au pire.
    /// Les tableaux internes sont réutilisés d'un appel à l'autre (pas d'allocation en régime établi).
    /// </summary>
    public sealed class EarClippingTriangulator
    {
        private int[] _prev = new int[0];
        private int[] _next = new int[0];
        private Vector2d[] _pts = new Vector2d[0];

        /// <summary>
        /// Triangule un contour anti-horaire valide (voir <see cref="PolygonUtils.Validate"/>).
        /// Écrit 3·(n − 2) indices dans <paramref name="triangles"/> (vidée au préalable), chaque triangle
        /// en sens anti-horaire. Renvoie false, sans exception, si aucune oreille n'est trouvée
        /// (contour dégénéré ou non simple) ; la liste est alors vide.
        /// </summary>
        public bool Triangulate(IReadOnlyList<Vector2d> p, List<int> triangles)
        {
            triangles.Clear();
            int n = p.Count;
            if (n < 3) return false;

            EnsureCapacity(n);
            for (int i = 0; i < n; i++)
            {
                _pts[i] = p[i];
                _prev[i] = i == 0 ? n - 1 : i - 1;
                _next[i] = i == n - 1 ? 0 : i + 1;
            }

            int remaining = n;
            int current = 0;
            int stepsWithoutEar = 0;

            while (remaining > 3)
            {
                if (IsEar(current))
                {
                    int a = _prev[current], c = _next[current];
                    triangles.Add(a);
                    triangles.Add(current);
                    triangles.Add(c);

                    // Retire current de la liste circulaire.
                    _next[a] = c;
                    _prev[c] = a;
                    remaining--;
                    stepsWithoutEar = 0;

                    // Les voisins ont changé de forme : on repart du précédent.
                    current = a;
                }
                else
                {
                    current = _next[current];
                    if (++stepsWithoutEar > remaining)
                    {
                        triangles.Clear();
                        return false;
                    }
                }
            }

            // Dernier triangle : il doit être non dégénéré et anti-horaire.
            int la = _prev[current], lc = _next[current];
            if (Predicates.OrientationSign(_pts[la], _pts[current], _pts[lc]) <= 0)
            {
                triangles.Clear();
                return false;
            }
            triangles.Add(la);
            triangles.Add(current);
            triangles.Add(lc);
            return true;
        }

        /// <summary>
        /// b est une oreille si a → b → c tourne à gauche (strictement) et si aucun des autres sommets
        /// encore présents n'est dans le triangle abc, bord compris.
        /// </summary>
        private bool IsEar(int b)
        {
            int ia = _prev[b], ic = _next[b];
            Vector2d a = _pts[ia], vb = _pts[b], c = _pts[ic];

            if (Predicates.OrientationSign(a, vb, c) <= 0) return false;

            double minX = a.X < vb.X ? (a.X < c.X ? a.X : c.X) : (vb.X < c.X ? vb.X : c.X);
            double maxX = a.X > vb.X ? (a.X > c.X ? a.X : c.X) : (vb.X > c.X ? vb.X : c.X);
            double minY = a.Y < vb.Y ? (a.Y < c.Y ? a.Y : c.Y) : (vb.Y < c.Y ? vb.Y : c.Y);
            double maxY = a.Y > vb.Y ? (a.Y > c.Y ? a.Y : c.Y) : (vb.Y > c.Y ? vb.Y : c.Y);

            // Parcourt les autres sommets encore présents : de c+1 jusqu'à a exclu, avec rejet rapide par boîte englobante.
            for (int j = _next[ic]; j != ia; j = _next[j])
            {
                Vector2d pj = _pts[j];
                if (pj.X < minX || pj.X > maxX || pj.Y < minY || pj.Y > maxY) continue;
                if (Predicates.PointInTriangle(pj, a, vb, c)) return false;
            }
            return true;
        }

        private void EnsureCapacity(int n)
        {
            if (_prev.Length >= n) return;
            int size = System.Math.Max(n, _prev.Length * 2);
            _prev = new int[size];
            _next = new int[size];
            _pts = new Vector2d[size];
        }
    }
}
