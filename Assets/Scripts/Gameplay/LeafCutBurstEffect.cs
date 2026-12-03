using System.Collections.Generic;
using Topiaire.Core;
using Topiaire.Rendering;
using UnityEngine;

namespace Topiaire.Gameplay
{
    /// <summary>
    /// Gerbe de vraies feuilles 3D pliées qui tourbillonnent dans l'espace lors d'un forage : un seul Mesh dynamique
    /// (1 seul draw call) de 32 feuilles éjectées le long de la galerie.
    /// </summary>
    public sealed class LeafCutBurstEffect : MonoBehaviour
    {
        private const int LeafCount = 32;
        private const float Lifetime = 1.15f;

        private struct LeafParticle
        {
            public Vector3 Position;
            public Vector3 Velocity;
            public Quaternion Rotation;
            public Vector3 AngularVelocity;
            public float Size;
            public Color32 Color;
        }

        private LeafParticle[] _particles;
        private Mesh _mesh;
        private Material _material;
        private float _age;

        private readonly List<Vector3> _verts = new List<Vector3>(LeafCount * 5);
        private readonly List<Vector3> _norms = new List<Vector3>(LeafCount * 5);
        private readonly List<Vector2> _uvs = new List<Vector2>(LeafCount * 5);
        private readonly List<Color32> _cols = new List<Color32>(LeafCount * 5);
        private readonly List<int> _tris = new List<int>(LeafCount * 12);

        /// <param name="leafMaterial">Matériau des feuilles du niveau (copié) ; null = feuilles vertes.</param>
        /// <param name="tints">Variantes de couleur des feuilles du niveau.</param>
        public static void Spawn(Transform planetTransform, CutResult cut, Material leafMaterial, Color32[] tints)
        {
            if (planetTransform == null || cut == null) return;
            var go = new GameObject("LeafBurst3D");
            go.transform.SetParent(planetTransform, false);
            var mf = go.AddComponent<MeshFilter>();
            var mr = go.AddComponent<MeshRenderer>();

            var fx = go.AddComponent<LeafCutBurstEffect>();
            fx._mesh = new Mesh { name = "LeafBurstMesh", hideFlags = HideFlags.DontSave };
            fx._mesh.MarkDynamic();
            mf.sharedMesh = fx._mesh;

            if (leafMaterial != null) fx._material = new Material(leafMaterial) { hideFlags = HideFlags.DontSave };
            else
            {
                Shader sh = Shader.Find("Topiaire/Leaf3D") ?? Shader.Find("Universal Render Pipeline/Lit");
                fx._material = new Material(sh) { hideFlags = HideFlags.DontSave };
            }
            fx._material.SetFloat("_WindSway", 0f);
            mr.sharedMaterial = fx._material;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;

            fx.InitParticles(cut, tints);
        }

        private void InitParticles(CutResult cut, Color32[] tints)
        {
            _particles = new LeafParticle[LeafCount];
            Vector2 entry = PlanetMeshBuilder.ToVector2(cut.Frame.Origin);
            Vector2 axis = PlanetMeshBuilder.ToVector2(cut.Frame.S);
            Vector2 side = PlanetMeshBuilder.ToVector2(cut.Frame.T);
            float length = Mathf.Max(0.5f, (float)cut.SExit);

            for (int i = 0; i < LeafCount; i++)
            {
                float along = Random.Range(0f, length);
                float across = Random.Range(-0.5f, 0.5f) * (float)cut.Width;
                Vector2 p2 = entry + axis * along + side * across;
                float burstEnd = (i % 3 == 0) ? (Random.value < 0.5f ? -1f : 1f) : Random.Range(-0.4f, 0.4f);
                Vector2 v2 = side * Random.Range(-4.2f, 4.2f) + axis * (burstEnd * Random.Range(2.5f, 5.5f));

                _particles[i] = new LeafParticle
                {
                    Position = new Vector3(p2.x, p2.y, Random.Range(-0.35f, 0.15f)),
                    Velocity = new Vector3(v2.x, v2.y, Random.Range(-3.8f, -0.6f)),
                    Rotation = Random.rotation,
                    AngularVelocity = Random.onUnitSphere * Random.Range(280f, 640f),
                    Size = Random.Range(0.24f, 0.44f),
                    Color = tints[Random.Range(0, tints.Length)],
                };
            }
            RebuildMesh(1f);
        }

        private void OnDestroy()
        {
            if (_mesh != null) Destroy(_mesh);
            if (_material != null) Destroy(_material);
        }

        private void Update()
        {
            _age += Time.deltaTime;
            float life01 = 1f - _age / Lifetime;
            if (life01 <= 0f)
            {
                Destroy(gameObject);
                return;
            }
            float drag = Mathf.Exp(-2.6f * Time.deltaTime);
            for (int i = 0; i < _particles.Length; i++)
            {
                LeafParticle p = _particles[i];
                p.Velocity *= drag;
                p.Position += p.Velocity * Time.deltaTime;
                p.Rotation = Quaternion.Euler(p.AngularVelocity * Time.deltaTime) * p.Rotation;
                _particles[i] = p;
            }
            RebuildMesh(Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(life01 * 1.4f)));
        }

        private void RebuildMesh(float scaleFade)
        {
            _verts.Clear(); _norms.Clear(); _uvs.Clear(); _cols.Clear(); _tris.Clear();
            for (int i = 0; i < _particles.Length; i++)
            {
                LeafParticle p = _particles[i];
                float len = p.Size * scaleFade;
                if (len < 0.01f) continue;
                Vector3 fwd = p.Rotation * Vector3.forward;
                Vector3 right = p.Rotation * Vector3.right;
                Vector3 up = p.Rotation * Vector3.up;
                FoliageCrownRenderer.AddFoldedLeaf3D(p.Position - fwd * (len * 0.4f), fwd, right, up,
                                                     len, len * 0.65f, p.Color,
                                                     _verts, _norms, _uvs, _cols, _tris);
            }
            _mesh.Clear();
            if (_verts.Count == 0) return;
            _mesh.SetVertices(_verts);
            _mesh.SetNormals(_norms);
            _mesh.SetUVs(0, _uvs);
            _mesh.SetColors(_cols);
            _mesh.SetTriangles(_tris, 0, false);
            _mesh.RecalculateBounds();
        }
    }
}
