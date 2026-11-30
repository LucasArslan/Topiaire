using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Topiaire.Gameplay
{
    /// <summary>
    /// Décor : petite lune cratérisée en orbite autour de la planète. Orbite circulaire dans un plan incliné : elle
    /// passe derrière le haut de la planète (partiellement cachée) puis sous le bas de l'écran, sans masquer le terrain.
    /// Purement visuel : pas de collider, aucune interaction avec le gameplay. Maillage procédural (icosphère + cratères).
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    public sealed class MoonOrbit : MonoBehaviour
    {
        private const string BodyName = "MoonBody";

        [Tooltip("Centre de l'orbite (la planète). Vide : origine du monde.")]
        [SerializeField] private Transform center;
        [SerializeField] private Material moonMaterial;
        [SerializeField] [Min(0.1f)] private float moonRadius = 1.15f;
        [SerializeField] [Min(1f)] private float orbitRadius = 11.5f;
        [Tooltip("Inclinaison du plan d'orbite (degrés) : la partie arrière passe derrière le haut de la planète, " +
                 "la partie avant sous le bas de l'écran.")]
        [SerializeField] [Range(0f, 80f)] private float inclination = 22f;
        [Tooltip("Rotation du plan d'orbite dans l'écran (degrés).")]
        [SerializeField] [Range(-45f, 45f)] private float roll = -12f;
        [Tooltip("Durée d'un tour complet (s).")]
        [SerializeField] [Min(1f)] private float orbitPeriod = 48f;
        [SerializeField] private float startAngle = 200f;
        [Tooltip("Rotation propre de la lune (degrés / s).")]
        [SerializeField] private float spinSpeed = 6f;
        [SerializeField] private int craterSeed = 11;

        private Transform _body;
        private Mesh _mesh;
        private float _angle;

        private void OnEnable()
        {
            _angle = startAngle;
            EnsureBuilt();
            Place();
        }

        private void OnDestroy()
        {
            if (_mesh == null) return;
            if (Application.isPlaying) Destroy(_mesh);
            else DestroyImmediate(_mesh);
        }

        private void Update()
        {
            EnsureBuilt();
            if (Application.isPlaying)
            {
                _angle += 360f / orbitPeriod * Time.deltaTime;
                if (_body != null) _body.Rotate(0f, spinSpeed * Time.deltaTime, 0f, Space.Self);
            }
            Place();
        }

        private void Place()
        {
            if (_body == null) return;
            Vector3 c = center != null ? center.position : Vector3.zero;
            float a = _angle * Mathf.Deg2Rad;
            // Cercle dans le plan horizontal (x, z), incliné autour de x puis tourné dans l'écran.
            var flat = new Vector3(Mathf.Cos(a) * orbitRadius, 0f, Mathf.Sin(a) * orbitRadius);
            Quaternion tilt = Quaternion.Euler(0f, 0f, roll) * Quaternion.Euler(-inclination, 0f, 0f);
            _body.position = c + tilt * flat;
        }

        private void EnsureBuilt()
        {
            if (_body == null)
            {
                Transform existing = transform.Find(BodyName);
                if (existing != null) _body = existing;
                else
                {
                    var go = new GameObject(BodyName);
                    go.transform.SetParent(transform, false);
                    go.transform.localRotation = Quaternion.Euler(18f, 0f, 8f);
                    go.AddComponent<MeshFilter>();
                    var mr = go.AddComponent<MeshRenderer>();
                    mr.shadowCastingMode = ShadowCastingMode.Off;
                    mr.receiveShadows = false;
                    _body = go.transform;
                }
            }
            var mf = _body.GetComponent<MeshFilter>();
            // Maillage procédural non sauvegardé : absent ou vidé après chargement / rechargement de domaine.
            if (_mesh == null || _mesh.vertexCount == 0) _mesh = BuildMoonMesh(moonRadius, craterSeed);
            if (mf.sharedMesh != _mesh) mf.sharedMesh = _mesh;
            var renderer = _body.GetComponent<MeshRenderer>();
            if (moonMaterial != null && renderer.sharedMaterial != moonMaterial) renderer.sharedMaterial = moonMaterial;
        }

        /// <summary>Icosphère subdivisée, creusée de cratères (cuvette + rebord surélevé) et légèrement bosselée.</summary>
        private static Mesh BuildMoonMesh(float radius, int seed)
        {
            var verts = new List<Vector3>();
            var tris = new List<int>();
            Icosphere(4, verts, tris);

            var rnd = new System.Random(seed);
            const int craters = 34;
            var dirs = new Vector3[craters];
            var sizes = new float[craters];
            var depths = new float[craters];
            for (int i = 0; i < craters; i++)
            {
                dirs[i] = new Vector3((float)rnd.NextDouble() * 2f - 1f, (float)rnd.NextDouble() * 2f - 1f, (float)rnd.NextDouble() * 2f - 1f).normalized;
                float big = (float)rnd.NextDouble();
                sizes[i] = Mathf.Lerp(0.10f, 0.42f, big * big);   // rayon angulaire (radians)
                depths[i] = Mathf.Lerp(0.03f, 0.09f, (float)rnd.NextDouble());
            }

            var uvs = new List<Vector2>(verts.Count);
            for (int v = 0; v < verts.Count; v++)
            {
                Vector3 n = verts[v];
                float h = 0f;
                for (int i = 0; i < craters; i++)
                {
                    float ang = Mathf.Acos(Mathf.Clamp(Vector3.Dot(n, dirs[i]), -1f, 1f));
                    float r = ang / sizes[i];
                    if (r < 1f) h -= depths[i] * (1f - r * r);                                  // cuvette
                    h += depths[i] * 0.45f * Mathf.Exp(-Mathf.Pow((r - 1f) / 0.18f, 2f));      // rebord
                }
                // Relief fin : bosses douces.
                h += 0.015f * Mathf.Sin(n.x * 9f + 1.3f) * Mathf.Sin(n.y * 11f + 0.7f) * Mathf.Sin(n.z * 8f + 2.1f);
                verts[v] = n * radius * (1f + h);
                uvs.Add(new Vector2(Mathf.Atan2(n.z, n.x) / (2f * Mathf.PI) + 0.5f, n.y * 0.5f + 0.5f));
            }

            var mesh = new Mesh { name = "MoonCratered", hideFlags = HideFlags.DontSave };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static void Icosphere(int subdivisions, List<Vector3> verts, List<int> tris)
        {
            float t = (1f + Mathf.Sqrt(5f)) * 0.5f;
            Vector3[] p =
            {
                new Vector3(-1, t, 0), new Vector3(1, t, 0), new Vector3(-1, -t, 0), new Vector3(1, -t, 0),
                new Vector3(0, -1, t), new Vector3(0, 1, t), new Vector3(0, -1, -t), new Vector3(0, 1, -t),
                new Vector3(t, 0, -1), new Vector3(t, 0, 1), new Vector3(-t, 0, -1), new Vector3(-t, 0, 1),
            };
            foreach (Vector3 v in p) verts.Add(v.normalized);
            int[] f =
            {
                0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
                3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1,
            };
            tris.AddRange(f);
            var cache = new Dictionary<long, int>();
            for (int s = 0; s < subdivisions; s++)
            {
                var next = new List<int>(tris.Count * 4);
                for (int i = 0; i < tris.Count; i += 3)
                {
                    int a = tris[i], b = tris[i + 1], c = tris[i + 2];
                    int ab = Mid(a, b, verts, cache), bc = Mid(b, c, verts, cache), ca = Mid(c, a, verts, cache);
                    next.AddRange(new[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca });
                }
                tris.Clear();
                tris.AddRange(next);
            }
        }

        private static int Mid(int a, int b, List<Vector3> verts, Dictionary<long, int> cache)
        {
            long key = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
            if (cache.TryGetValue(key, out int idx)) return idx;
            verts.Add(((verts[a] + verts[b]) * 0.5f).normalized);
            cache[key] = verts.Count - 1;
            return verts.Count - 1;
        }
    }
}
