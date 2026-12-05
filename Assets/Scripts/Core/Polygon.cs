using System;
using System.Collections;
using System.Collections.Generic;

namespace Topiaire.Core
{
    // Polygone immuable : liste ordonnée de sommets (en principe anti-horaire, repère local).
    public sealed class Polygon : IReadOnlyList<Vector2d>
    {
        private readonly Vector2d[] _vertices;

        // Copie les sommets : le polygone ne partage pas la liste de l'appelant.
        public Polygon(IReadOnlyList<Vector2d> vertices)
        {
            if (vertices == null) throw new ArgumentNullException(nameof(vertices));
            _vertices = new Vector2d[vertices.Count];
            for (int i = 0; i < _vertices.Length; i++) _vertices[i] = vertices[i];
        }

        public int Count => _vertices.Length;

        public Vector2d this[int index] => _vertices[index];

        // Accès cyclique : indice pris modulo n, y compris négatif.
        public Vector2d At(int index) => _vertices[Mod(index, _vertices.Length)];

        // I mod n dans [0, n), y compris pour i négatif.
        public static int Mod(int i, int n)
        {
            int r = i % n;
            return r < 0 ? r + n : r;
        }

        public IEnumerator<Vector2d> GetEnumerator() => ((IEnumerable<Vector2d>)_vertices).GetEnumerator();
        IEnumerator IEnumerable.GetEnumerator() => _vertices.GetEnumerator();
    }
}
