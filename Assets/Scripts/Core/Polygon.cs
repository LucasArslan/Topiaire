using System;
using System.Collections;
using System.Collections.Generic;

namespace Topiaire.Core
{
    /// <summary>
    /// Polygone immuable : liste ordonnée de sommets (en principe anti-horaire, repère local).
    /// Les opérations ne modifient jamais leur entrée et renvoient un nouveau polygone (CdC §1.4),
    /// ce qui permet d'annuler un forage invalide en gardant simplement l'ancien.
    /// La validité (CdC §5.1) n'est pas imposée ici : voir <see cref="PolygonUtils.Validate"/>.
    /// </summary>
    public sealed class Polygon : IReadOnlyList<Vector2d>
    {
        private readonly Vector2d[] _vertices;

        /// <summary>Copie les sommets : le polygone ne partage pas la liste de l'appelant.</summary>
        public Polygon(IReadOnlyList<Vector2d> vertices)
        {
            if (vertices == null) throw new ArgumentNullException(nameof(vertices));
            _vertices = new Vector2d[vertices.Count];
            for (int i = 0; i < _vertices.Length; i++) _vertices[i] = vertices[i];
        }

        public int Count => _vertices.Length;

        public Vector2d this[int index] => _vertices[index];

        /// <summary>Accès cyclique : indice pris modulo n, y compris négatif (CdC §1.4, arcs cycliques).</summary>
        public Vector2d At(int index) => _vertices[Mod(index, _vertices.Length)];

        /// <summary>i mod n dans [0, n), y compris pour i négatif.</summary>
        public static int Mod(int i, int n)
        {
            int r = i % n;
            return r < 0 ? r + n : r;
        }

        public IEnumerator<Vector2d> GetEnumerator() => ((IEnumerable<Vector2d>)_vertices).GetEnumerator();
        IEnumerator IEnumerable.GetEnumerator() => _vertices.GetEnumerator();
    }
}
