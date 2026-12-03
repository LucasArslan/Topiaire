using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Topiaire.Gameplay.Enemies
{
    /// <summary>
    /// Monstres 3D animés des ennemis (sous <see cref="EnemyBase.Visual"/>) :
    /// <list type="bullet">
    /// <item>rôdeur (<see cref="CrabEnemy"/>) : crâne cornu, mâchoire à crocs, yeux de braise, faux, six pattes d'araignée ;</item>
    /// <item>broyeur (<see cref="PatrollerEnemy"/>) : boule hérissée d'épines, gueule ronde à trois rangs de crocs ;</item>
    /// <item>dévoreur (<see cref="BurrowerEnemy"/>) : ver à crête d'os dont la tête s'ouvre en cinq pétales dentés ; sous
    /// terre, seules ses épines dorsales dépassent de la bosse.</item>
    /// </list>
    /// Purement visuel : aucune règle de jeu ici, l'état est lu sur l'ennemi.
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    public sealed class Enemy3DVisuals : MonoBehaviour
    {
        private const string RigName = "Rig3D";
        private const string MoundRigName = "MoundRig3D";
        private const string FinsName = "Fins3D";

        [SerializeField] private Material shellMaterial;
        [SerializeField] private Material bellyMaterial;
        [SerializeField] private Material eyeMaterial;
        [SerializeField] private Material glintMaterial;
        [SerializeField] private Material darkMaterial;
        [SerializeField] private Material chitinMaterial;
        [SerializeField] private Material fleshMaterial;
        [SerializeField] private Material fleshDarkMaterial;
        [SerializeField] private Material toothMaterial;
        [SerializeField] private Material dirtMaterial;
        [SerializeField] private Material stoneMaterial;

        private EnemyBase _enemy;
        private Transform _rig;

        // Rôdeur
        private readonly List<Transform> _legHip = new List<Transform>();
        private readonly List<Transform> _legUpper = new List<Transform>();
        private readonly List<Transform> _legKnee = new List<Transform>();
        private readonly List<Transform> _scythe = new List<Transform>();
        private Transform _body;

        // Dévoreur
        private readonly List<Transform> _segments = new List<Transform>();
        private readonly List<Transform> _petals = new List<Transform>();
        private readonly List<Transform> _pebbles = new List<Transform>();
        private Transform _fins;
        private Vector3 _moundScale;
        private float _emergedAt = -1f;

        // Communs
        private Transform _head, _jaw;
        private readonly List<Transform> _eyes = new List<Transform>();
        private readonly List<Vector3> _eyeScale = new List<Vector3>();

        private double _prevArc;
        private float _phase;

        private void OnEnable() => EnsureBuilt();

        private void Start()
        {
            EnsureBuilt();
            if (_enemy != null) _prevArc = _enemy.ArcLength;
        }

        /// <summary>Retire le greybox et reconstruit le modèle (appelé par l'outil d'éditeur).</summary>
        public void Rebuild()
        {
            _enemy = GetComponent<EnemyBase>();
            if (_enemy == null || _enemy.Visual == null) return;
            for (int i = _enemy.Visual.childCount - 1; i >= 0; i--) Kill(_enemy.Visual.GetChild(i).gameObject);
            if (_enemy is BurrowerEnemy b && b.Mound != null)
                for (int i = b.Mound.childCount - 1; i >= 0; i--) Kill(b.Mound.GetChild(i).gameObject);
            _rig = null;
            EnsureBuilt();
        }

        private static void Kill(GameObject g)
        {
            if (Application.isPlaying) Destroy(g);
            else DestroyImmediate(g);
        }

        private void EnsureBuilt()
        {
            if (_enemy == null) _enemy = GetComponent<EnemyBase>();
            if (_enemy == null || _enemy.Visual == null) return;
            if (_rig != null) return;
            EnsureFallbackMaterials();

            Transform existing = _enemy.Visual.Find(RigName);
            if (existing != null)
            {
                _rig = existing;
                Bind();
                return;
            }

            _rig = new GameObject(RigName).transform;
            _rig.SetParent(_enemy.Visual, false);
            switch (_enemy)
            {
                case CrabEnemy _: BuildStalker(); break;
                case PatrollerEnemy _: BuildGrinder(); break;
                case BurrowerEnemy b: BuildDevourer(); BuildMound(b.Mound); break;
            }
            Bind();
        }

        // ───────────────────────────── Rôdeur ─────────────────────────────

        /// <summary>Tourné vers +x (sens de marche), pivoté vers la caméra pour montrer sa gueule.</summary>
        private const float StalkerYaw = 38f;
        private static readonly float[] LegYaw = { 28f, 112f, 156f, -22f, -108f, -154f };

        private void BuildStalker()
        {
            Transform facing = Pivot("Facing", _rig, Vector3.zero);
            facing.localRotation = Quaternion.Euler(0f, StalkerYaw, 0f);
            Transform body = Pivot("Body", facing, new Vector3(0f, 0.46f, 0f));
            Part("Abdomen", Shape.Lump, body, new Vector3(-0.28f, 0.14f, 0f), Quaternion.Euler(0f, 0f, -18f), new Vector3(0.60f, 0.46f, 0.46f), shellMaterial);
            Part("Thorax", Shape.Lump, body, new Vector3(0.06f, 0.05f, 0f), Quaternion.identity, new Vector3(0.48f, 0.36f, 0.38f), shellMaterial);
            Part("Gut", Shape.Lump, body, new Vector3(-0.16f, -0.03f, 0f), Quaternion.identity, new Vector3(0.60f, 0.24f, 0.34f), fleshDarkMaterial);
            for (int i = 0; i < 5; i++)
            {
                // Côtes saillantes sur les deux flancs.
                for (int side = -1; side <= 1; side += 2)
                    Part("Rib", PrimitiveType.Capsule, body, new Vector3(0.18f - 0.10f * i, 0.04f, side * (0.175f + 0.012f * i)),
                         Quaternion.Euler(side * 14f, 0f, 10f), new Vector3(0.03f, 0.13f, 0.035f), bellyMaterial);
                // Crête d'épines le long du dos.
                Part("Crest", Shape.Horn, body, new Vector3(0.14f - 0.14f * i, 0.20f + 0.04f * Mathf.Min(i, 3) - 0.03f * Mathf.Max(0, i - 3), 0f),
                     Quaternion.Euler(0f, 0f, 14f + 9f * i) * Quaternion.Euler(0f, 180f, 0f), new Vector3(0.10f, 0.22f + 0.05f * (i % 3), 0.10f), bellyMaterial);
            }

            Transform head = Pivot("Head", body, new Vector3(0.28f, 0.16f, 0f));
            Part("Neck", Shape.Lump, head, new Vector3(-0.08f, -0.06f, 0f), Quaternion.identity, new Vector3(0.26f, 0.24f, 0.24f), shellMaterial);
            Part("Skull", Shape.Lump, head, new Vector3(0.08f, 0.05f, 0f), Quaternion.identity, new Vector3(0.36f, 0.30f, 0.32f), bellyMaterial);
            Part("Snout", Shape.Lump, head, new Vector3(0.27f, 0f, 0f), Quaternion.Euler(0f, 0f, -8f), new Vector3(0.30f, 0.16f, 0.22f), bellyMaterial);
            Part("Nostril", PrimitiveType.Sphere, head, new Vector3(0.39f, 0.03f, 0f), Quaternion.identity, new Vector3(0.05f, 0.05f, 0.08f), darkMaterial);
            Part("Palate", PrimitiveType.Sphere, head, new Vector3(0.18f, -0.07f, 0f), Quaternion.identity, new Vector3(0.36f, 0.08f, 0.18f), fleshDarkMaterial);
            for (int side = -1; side <= 1; side += 2)
            {
                Part("Brow", Shape.Lump, head, new Vector3(0.17f, 0.15f, side * 0.10f), Quaternion.Euler(0f, 0f, -28f), new Vector3(0.18f, 0.06f, 0.11f), bellyMaterial);
                Part("Socket", PrimitiveType.Sphere, head, new Vector3(0.16f, 0.08f, side * 0.135f), Quaternion.identity, new Vector3(0.13f, 0.11f, 0.07f), darkMaterial);
                Part("Eye", PrimitiveType.Sphere, head, new Vector3(0.175f, 0.08f, side * 0.163f), Quaternion.identity, Vector3.one * 0.07f, eyeMaterial, false);
                Part("Eye", PrimitiveType.Sphere, head, new Vector3(0.06f, 0.12f, side * 0.15f), Quaternion.identity, Vector3.one * 0.034f, eyeMaterial, false);
                Part("Eye", PrimitiveType.Sphere, head, new Vector3(0.26f, 0.06f, side * 0.10f), Quaternion.identity, Vector3.one * 0.028f, eyeMaterial, false);
                // Corne : part vers l'arrière puis se redresse.
                Part("SkullHorn", Shape.Horn, head, new Vector3(0.02f, 0.15f, side * 0.10f), Quaternion.Euler(side * 26f, 0f, 46f), new Vector3(0.11f, 0.42f, 0.11f), darkMaterial);
                for (int k = 0; k < 6; k++)
                {
                    float len = k == 5 ? 0.15f : k % 2 == 0 ? 0.10f : 0.065f;
                    Part("Fang", Shape.Spike, head, new Vector3(0.10f + 0.052f * k, -0.055f, side * (0.105f - 0.011f * k)), Quaternion.Euler(side * -6f, 0f, 180f), new Vector3(0.036f, len, 0.036f), toothMaterial);
                }
            }
            Transform jaw = Pivot("Mouth", head, new Vector3(0.04f, -0.09f, 0f));
            Part("Mandible", Shape.Lump, jaw, new Vector3(0.17f, -0.055f, 0f), Quaternion.Euler(0f, 0f, 4f), new Vector3(0.38f, 0.09f, 0.20f), bellyMaterial);
            Part("Gum", PrimitiveType.Sphere, jaw, new Vector3(0.17f, -0.02f, 0f), Quaternion.identity, new Vector3(0.34f, 0.05f, 0.15f), fleshDarkMaterial);
            Part("Tongue", PrimitiveType.Capsule, jaw, new Vector3(0.20f, 0.005f, 0f), Quaternion.Euler(0f, 0f, 86f), new Vector3(0.06f, 0.12f, 0.06f), fleshMaterial);
            for (int side = -1; side <= 1; side += 2)
                for (int k = 0; k < 5; k++)
                    Part("Fang", Shape.Spike, jaw, new Vector3(0.10f + 0.055f * k, -0.025f, side * (0.085f - 0.009f * k)), Quaternion.Euler(side * 8f, 0f, -6f),
                         new Vector3(0.032f, k == 4 ? 0.12f : 0.07f + 0.02f * (k % 2), 0.032f), toothMaterial);

            // Deux faux repliées sous la tête, comme une mante.
            for (int side = -1; side <= 1; side += 2)
            {
                Transform arm = Pivot(side < 0 ? "ScytheNear" : "ScytheFar", body, new Vector3(0.20f, 0f, side * 0.19f));
                Part("Humerus", Shape.Limb, arm, Vector3.zero, Quaternion.Euler(0f, 0f, -48f), new Vector3(0.10f, 0.26f, 0.10f), shellMaterial);
                Part("Elbow", PrimitiveType.Sphere, arm, new Vector3(0.19f, 0.17f, 0f), Quaternion.identity, Vector3.one * 0.09f, bellyMaterial);
                // Lame courbe : pointe vers le bas et l'avant.
                Part("Blade", Shape.Horn, arm, new Vector3(0.19f, 0.17f, 0f), Quaternion.Euler(0f, 0f, -152f), new Vector3(0.11f, 0.50f, 0.07f), bellyMaterial);
            }

            // Six pattes d'araignée : le genou dépasse du dos, la pointe se plante dans le feuillage.
            for (int k = 0; k < LegYaw.Length; k++)
            {
                Transform hip = Pivot("Leg" + k, facing, new Vector3(k % 3 == 0 ? 0.10f : k % 3 == 1 ? -0.06f : -0.18f, 0.46f, k < 3 ? -0.12f : 0.12f));
                hip.localRotation = Quaternion.Euler(0f, LegYaw[k], 0f);
                Transform upper = Pivot("Upper", hip, Vector3.zero);
                upper.localRotation = Quaternion.Euler(0f, 0f, 52f);
                Part("Femur", Shape.Limb, upper, Vector3.zero, Quaternion.Euler(0f, 0f, -90f), new Vector3(0.095f, 0.36f, 0.095f), shellMaterial);
                Transform knee = Pivot("Knee", upper, new Vector3(0.35f, 0f, 0f));
                knee.localRotation = Quaternion.Euler(0f, 0f, -118f);
                Part("Joint", PrimitiveType.Sphere, knee, Vector3.zero, Quaternion.identity, Vector3.one * 0.085f, bellyMaterial);
                Part("KneeSpur", Shape.Spike, knee, Vector3.zero, Quaternion.Euler(0f, 0f, 62f), new Vector3(0.05f, 0.15f, 0.05f), bellyMaterial);
                Part("Tibia", Shape.Spike, knee, Vector3.zero, Quaternion.Euler(0f, 0f, -90f), new Vector3(0.085f, 0.80f, 0.085f), shellMaterial);
            }
        }

        // ───────────────────────────── Broyeur ─────────────────────────────

        private void BuildGrinder()
        {
            Part("Shell", Shape.Shell, _rig, Vector3.zero, Quaternion.identity, Vector3.one, chitinMaterial);
            const int spikes = 11;
            for (int i = 0; i < spikes; i++)
            {
                float a = i * 360f / spikes;
                Vector3 dir = Quaternion.Euler(0f, 0f, a) * Vector3.up;
                Part("Spike", Shape.Horn, _rig, dir * 0.28f, Quaternion.Euler(0f, 0f, a), new Vector3(0.10f, 0.24f, 0.10f), bellyMaterial);
                Quaternion turn = Quaternion.Euler(0f, 0f, a + 180f / spikes);
                Part("Spike", Shape.Spike, _rig, turn * Vector3.up * 0.25f + new Vector3(0f, 0f, -0.15f), turn * Quaternion.Euler(-34f, 0f, 0f),
                     new Vector3(0.07f, 0.16f, 0.07f), bellyMaterial);
            }
            // Gueule ronde, face à la caméra : elle tourne avec la boule comme une scie.
            Transform mouth = Pivot("Mouth", _rig, new Vector3(0f, 0f, -0.25f));
            Part("Gum", PrimitiveType.Sphere, mouth, Vector3.zero, Quaternion.identity, new Vector3(0.46f, 0.46f, 0.12f), fleshDarkMaterial);
            Part("Throat", PrimitiveType.Sphere, mouth, new Vector3(0f, 0f, -0.025f), Quaternion.identity, new Vector3(0.33f, 0.33f, 0.10f), darkMaterial);
            Part("Eye", PrimitiveType.Sphere, mouth, new Vector3(0f, 0f, -0.05f), Quaternion.identity, new Vector3(0.10f, 0.10f, 0.06f), eyeMaterial, false);
            ToothRing(mouth, 15, 0.205f, 0.11f, 0.042f, -0.04f, 34f);
            ToothRing(mouth, 11, 0.150f, 0.08f, 0.034f, -0.05f, 24f);
            ToothRing(mouth, 8, 0.100f, 0.05f, 0.026f, -0.055f, 14f);
            for (int i = 0; i < 4; i++)
            {
                Vector3 dir = Quaternion.Euler(0f, 0f, 45f + 90f * i) * Vector3.up;
                Part("Eye", PrimitiveType.Sphere, _rig, dir * 0.265f + new Vector3(0f, 0f, -0.185f), Quaternion.identity, Vector3.one * 0.05f, eyeMaterial, false);
            }
        }

        /// <summary>Couronne de crocs pointés vers le centre, relevés vers la caméra de <paramref name="lift"/> degrés.</summary>
        private void ToothRing(Transform mouth, int count, float radius, float length, float width, float z, float lift)
        {
            for (int i = 0; i < count; i++)
            {
                float a = i * 360f / count;
                Vector3 dir = Quaternion.Euler(0f, 0f, a) * Vector3.up;
                Part("Fang", Shape.Spike, mouth, dir * radius + new Vector3(0f, 0f, z), Quaternion.Euler(0f, 0f, a + 180f) * Quaternion.Euler(-lift, 0f, 0f),
                     new Vector3(width, length, width), toothMaterial);
            }
        }

        // ──────────────────────────── Dévoreur ────────────────────────────

        private const int WormSegments = 6;
        private const int WormPetals = 5;
        private const float SegmentStep = 0.14f;

        private void BuildDevourer()
        {
            for (int k = 0; k < WormSegments; k++)
            {
                float r = 0.54f - 0.03f * k;
                Transform seg = Pivot("Segment" + k, _rig, new Vector3(0f, 0.08f + SegmentStep * k, 0f));
                Part("Ring", Shape.Lump, seg, Vector3.zero, Quaternion.Euler(0f, 47f * k, 0f), new Vector3(r, 0.22f, r * 0.9f), k % 2 == 0 ? fleshMaterial : fleshDarkMaterial);
                for (int s = -1; s <= 1; s += 2)
                    Part("Thorn", Shape.Horn, seg, new Vector3(s * r * 0.44f, 0f, -0.04f), Quaternion.Euler(0f, s > 0 ? 180f : 0f, 62f), new Vector3(0.08f, 0.20f, 0.08f), bellyMaterial);
                Part("Crest", Shape.Spike, seg, new Vector3(0f, 0.02f, r * 0.40f), Quaternion.Euler(50f, 0f, 0f), new Vector3(0.09f, 0.20f, 0.09f), bellyMaterial);
            }

            Transform head = Pivot("Head", _rig, new Vector3(0f, 0.08f + SegmentStep * WormSegments, 0f));
            Part("Skull", Shape.Lump, head, Vector3.zero, Quaternion.identity, new Vector3(0.42f, 0.30f, 0.40f), fleshMaterial);
            Transform maw = Pivot("Mouth", head, new Vector3(0f, 0.08f, 0f));
            Part("Throat", PrimitiveType.Sphere, maw, Vector3.zero, Quaternion.identity, new Vector3(0.30f, 0.14f, 0.30f), darkMaterial);
            Part("Eye", PrimitiveType.Sphere, maw, new Vector3(0f, 0.045f, 0f), Quaternion.identity, new Vector3(0.10f, 0.06f, 0.10f), eyeMaterial, false);
            for (int i = 0; i < 9; i++)
            {
                Quaternion around = Quaternion.Euler(0f, i * 40f, 0f);
                Part("Fang", Shape.Spike, maw, around * new Vector3(0.13f, 0.03f, 0f), around * Quaternion.Euler(0f, 0f, 42f), new Vector3(0.032f, 0.10f, 0.032f), toothMaterial);
            }
            for (int i = 0; i < WormPetals; i++)
            {
                Transform root = Pivot("PetalRoot" + i, maw, Vector3.zero);
                root.localRotation = Quaternion.Euler(0f, 18f + i * 360f / WormPetals, 0f);
                Transform petal = Pivot("Petal", root, new Vector3(0.14f, 0f, 0f));
                Part("Outer", Shape.Lump, petal, new Vector3(0.03f, 0.15f, 0f), Quaternion.identity, new Vector3(0.10f, 0.36f, 0.22f), fleshMaterial);
                Part("Inner", PrimitiveType.Sphere, petal, new Vector3(-0.005f, 0.15f, 0f), Quaternion.identity, new Vector3(0.07f, 0.31f, 0.17f), fleshDarkMaterial);
                Part("Talon", Shape.Horn, petal, new Vector3(0.03f, 0.29f, 0f), Quaternion.Euler(0f, 180f, 0f), new Vector3(0.07f, 0.17f, 0.07f), bellyMaterial);
                for (int k = 0; k < 3; k++)
                    for (int s = -1; s <= 1; s += 2)
                        Part("Fang", Shape.Spike, petal, new Vector3(-0.015f, 0.08f + 0.075f * k, s * (0.07f - 0.012f * k)), Quaternion.Euler(0f, 0f, 78f), new Vector3(0.03f, 0.09f, 0.03f), toothMaterial);
            }

            // Mottes de terre soulevées autour de la sortie.
            for (int i = 0; i < 5; i++)
                Part("Clod", Shape.Lump, _rig, new Vector3(-0.36f + 0.18f * i, 0.03f, -0.20f + 0.06f * (i % 2)), Quaternion.Euler(0f, i * 37f, 0f), new Vector3(0.18f, 0.10f, 0.14f), dirtMaterial);
        }

        private void BuildMound(Transform mound)
        {
            if (mound == null) return;
            var mr = mound.GetComponent<MeshRenderer>();
            if (mr != null) mr.sharedMaterial = dirtMaterial;
            Vector3 s = mound.localScale;
            var unscale = new Vector3(1f / Mathf.Max(1e-3f, s.x), 1f / Mathf.Max(1e-3f, s.y), 1f / Mathf.Max(1e-3f, s.z));
            Transform rig = Pivot(MoundRigName, mound, Vector3.zero);
            rig.localScale = unscale;
            float[,] p = { { -0.32f, 0.02f }, { -0.16f, 0.12f }, { 0.02f, 0.15f }, { 0.20f, 0.10f }, { 0.34f, 0.01f }, { 0.10f, 0.06f }, { -0.05f, 0.04f } };
            for (int i = 0; i < p.GetLength(0); i++)
            {
                float size = 0.05f + 0.03f * ((i * 7) % 3);
                Part("Pebble", PrimitiveType.Sphere, rig, new Vector3(p[i, 0], p[i, 1], -0.13f), Quaternion.Euler(i * 23f, i * 41f, 0f),
                     new Vector3(size * 1.3f, size, size), i % 3 == 0 ? stoneMaterial : dirtMaterial);
            }
            // Comme un aileron de requin : les épines de sa crête fendent la terre.
            Transform fins = Pivot(FinsName, mound, Vector3.zero);
            fins.localScale = unscale;
            for (int i = 0; i < 3; i++)
                Part("Fin", Shape.Horn, fins, new Vector3(-0.17f + 0.17f * i, 0.06f, -0.04f), Quaternion.Euler(0f, 180f, -10f), new Vector3(0.11f, 0.20f + (i == 1 ? 0.12f : 0f), 0.08f), bellyMaterial);
        }

        // ──────────────────────────── Liaison ────────────────────────────

        private void Bind()
        {
            _legHip.Clear(); _legUpper.Clear(); _legKnee.Clear(); _scythe.Clear();
            _segments.Clear(); _petals.Clear(); _pebbles.Clear(); _eyes.Clear(); _eyeScale.Clear();
            RestoreMeshes(_rig);

            Transform facing = _rig.Find("Facing");
            _body = facing != null ? facing.Find("Body") : null;
            if (_body != null)
            {
                _scythe.Add(_body.Find("ScytheNear"));
                _scythe.Add(_body.Find("ScytheFar"));
                for (int k = 0; k < LegYaw.Length; k++)
                {
                    Transform hip = facing.Find("Leg" + k);
                    _legHip.Add(hip);
                    _legUpper.Add(hip.Find("Upper"));
                    _legKnee.Add(hip.Find("Upper/Knee"));
                }
            }
            for (int k = 0; ; k++)
            {
                Transform seg = _rig.Find("Segment" + k);
                if (seg == null) break;
                _segments.Add(seg);
            }
            _head = _body != null ? _body.Find("Head") : _rig.Find("Head");
            _jaw = _head != null ? _head.Find("Mouth") : _rig.Find("Mouth");
            if (_jaw != null)
                for (int i = 0; i < WormPetals; i++)
                {
                    Transform petal = _jaw.Find("PetalRoot" + i + "/Petal");
                    if (petal != null) _petals.Add(petal);
                }
            foreach (Transform child in _rig.GetComponentsInChildren<Transform>(true))
                if (child.name == "Eye")
                {
                    _eyes.Add(child);
                    _eyeScale.Add(child.localScale);
                }
            if (_enemy is BurrowerEnemy b && b.Mound != null)
            {
                RestoreMeshes(b.Mound);
                _moundScale = b.Mound.localScale;
                _fins = b.Mound.Find(FinsName);
                Transform mr = b.Mound.Find(MoundRigName);
                if (mr != null)
                    for (int i = 0; i < mr.childCount; i++) _pebbles.Add(mr.GetChild(i));
            }
        }

        // ──────────────────────────── Animation ────────────────────────────

        private void LateUpdate()
        {
            if (!Application.isPlaying || _enemy == null || _rig == null) return;
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            double delta = System.Math.Abs(_enemy.ArcLength - _prevArc);
            _prevArc = _enemy.ArcLength;
            float pace = delta < 1.0 ? (float)delta / dt : 0f; // unités / s (un saut de contour au forage est ignoré)
            bool walking = pace > 0.05f;
            if (walking) _phase += dt * (5f + 7f * pace);
            float t = Time.time;

            switch (_enemy)
            {
                case CrabEnemy crab: AnimateStalker(crab, walking, t); break;
                case PatrollerEnemy pat: AnimateGrinder(pat, t); break;
                case BurrowerEnemy bur: AnimateDevourer(bur, walking, t); break;
            }
        }

        private void AnimateStalker(CrabEnemy stalker, bool walking, float t)
        {
            bool alert = stalker.IsAlerted, stunned = stalker.IsStunned, chase = stalker.IsChasing && !stunned;
            float k = 12f * Time.deltaTime;
            if (_body != null)
            {
                float breathe = 1f + 0.03f * Mathf.Sin(t * 2.4f);
                _body.localScale = new Vector3(1f, breathe, breathe);
                // Se cabre pour rugir, se tasse et plonge en avant pour charger.
                float pitch = alert ? 20f : chase ? -7f : stunned ? -14f : 3f * Mathf.Sin(t * 1.1f);
                float bob = walking ? 0.025f * Mathf.Sin(_phase * 2f) : 0f;
                _body.localRotation = Quaternion.Slerp(_body.localRotation, Quaternion.Euler(0f, 0f, pitch + (walking ? Mathf.Sin(_phase) * 2.5f : 0f)), k);
                _body.localPosition = new Vector3(0f, 0.46f + bob, 0f);
            }
            for (int i = 0; i < _legHip.Count; i++)
            {
                float w = _phase + (i % 2) * Mathf.PI; // tripodes alternés
                float lift = walking ? Mathf.Max(0f, Mathf.Sin(w)) : 0.10f * Mathf.Max(0f, Mathf.Sin(t * 1.9f + i * 1.3f));
                _legHip[i].localRotation = Quaternion.Euler(0f, LegYaw[i] + (walking ? 13f * Mathf.Cos(w) : 0f), 0f);
                _legUpper[i].localRotation = Quaternion.Euler(0f, 0f, 52f + 20f * lift);
                _legKnee[i].localRotation = Quaternion.Euler(0f, 0f, -118f + 8f * lift);
            }
            if (_head != null)
            {
                Quaternion look = alert ? Quaternion.Euler(0f, 0f, 14f + 3f * Mathf.Sin(t * 34f))
                                : chase ? Quaternion.Euler(0f, 5f * Mathf.Sin(t * 7f), 6f * Mathf.Sin(t * 9f))
                                : stunned ? Quaternion.Euler(0f, 0f, -22f + 8f * Mathf.Sin(t * 6f))
                                : Quaternion.Euler(0f, 16f * Mathf.Sin(t * 0.9f), 5f * Mathf.Sin(t * 1.3f));
                _head.localRotation = Quaternion.Slerp(_head.localRotation, look, k);
            }
            if (_jaw != null)
            {
                float open = alert ? 48f : chase ? 8f + 34f * Mathf.Abs(Mathf.Sin(t * 8f)) : stunned ? 26f : 12f + 6f * Mathf.Sin(t * 1.6f);
                _jaw.localRotation = Quaternion.Slerp(_jaw.localRotation, Quaternion.Euler(0f, 0f, -open), 1.6f * k);
            }
            for (int i = 0; i < _scythe.Count; i++)
            {
                if (_scythe[i] == null) continue;
                float swing = alert ? 56f + 6f * Mathf.Sin(t * 26f + i)
                            : chase ? 18f + 34f * Mathf.Sin(t * 8f + i * Mathf.PI)
                            : stunned ? -24f : 4f * Mathf.Sin(t * 1.5f + i * 2f);
                _scythe[i].localRotation = Quaternion.Slerp(_scythe[i].localRotation, Quaternion.Euler(0f, 0f, swing), k);
            }
            PulseEyes(alert ? 1.5f : chase ? 1.15f + 0.15f * Mathf.Sin(t * 16f) : stunned ? 0.4f : 1f + 0.08f * Mathf.Sin(t * 2f));
        }

        private void AnimateGrinder(PatrollerEnemy grinder, float t)
        {
            // À l'arrêt, la boule gonfle et la gueule s'ouvre ; en roulant, elle mâche.
            float s = grinder.IsPaused ? 1f + 0.05f * Mathf.Sin(t * 11f) : 1f + 0.015f * Mathf.Sin(_phase * 2f);
            _rig.localScale = new Vector3(s, s, 1f);
            if (_jaw != null)
            {
                float bite = grinder.IsStunned ? 0.75f : grinder.IsAlerted ? 1.18f : 0.95f + 0.12f * Mathf.Abs(Mathf.Sin(t * 7f));
                _jaw.localScale = Vector3.Lerp(_jaw.localScale, new Vector3(bite, bite, grinder.IsAlerted ? 1.4f : 1f), 14f * Time.deltaTime);
            }
            PulseEyes(grinder.IsStunned ? 0.4f : grinder.IsAlerted ? 1.5f : 1f + 0.15f * Mathf.Sin(t * 9f));
        }

        private void AnimateDevourer(BurrowerEnemy bur, bool walking, float t)
        {
            if (bur.IsEmerged)
            {
                if (_emergedAt < 0f) _emergedAt = t;
                float rise = Mathf.Clamp01((t - _emergedAt) / 0.22f);
                float sink = Mathf.Clamp01(bur.PhaseRemaining / BurrowerEnemy.SinkDuration);
                float e = Mathf.SmoothStep(0f, 1f, Mathf.Min(rise, sink));
                _rig.localScale = new Vector3(1f, Mathf.Max(0.05f, e), 1f);
                for (int k = 0; k < _segments.Count; k++)
                {
                    float sway = Mathf.Sin(t * 4.2f - k * 0.75f) * 0.024f * k;
                    _segments[k].localPosition = new Vector3(sway, 0.08f + SegmentStep * k, -0.012f * k);
                    _segments[k].localScale = new Vector3(1f + 0.06f * Mathf.Sin(t * 6f - k), 1f, 1f);
                }
                if (_head != null)
                {
                    float sway = Mathf.Sin(t * 4.2f - _segments.Count * 0.75f) * 0.024f * _segments.Count;
                    _head.localPosition = new Vector3(sway, 0.08f + SegmentStep * _segments.Count, -0.10f);
                    // La gueule se tourne vers la caméra, qui voit jusqu'au fond de la gorge.
                    _head.localRotation = Quaternion.Euler(-58f + 8f * Mathf.Sin(t * 3f), 0f, -sway * 60f);
                }
                float open = bur.IsStunned ? 62f : 14f + 40f * Mathf.Abs(Mathf.Sin(t * 5f));
                if (rise < 1f) open = 70f; // jaillit gueule grande ouverte
                for (int i = 0; i < _petals.Count; i++)
                    _petals[i].localRotation = Quaternion.Slerp(_petals[i].localRotation, Quaternion.Euler(0f, 0f, -open + 4f * Mathf.Sin(t * 13f + i * 2f)), 16f * Time.deltaTime);
                PulseEyes(1f + 0.2f * Mathf.Sin(t * 10f));
            }
            else _emergedAt = -1f;

            if (bur.Mound != null)
            {
                float pulse = bur.IsAlerting ? 0.10f * Mathf.Abs(Mathf.Sin(t * 22f)) : walking ? 0.05f * Mathf.Sin(t * 9f) : 0f;
                bur.Mound.localScale = new Vector3(_moundScale.x * (1f + pulse * 0.5f), _moundScale.y * (1f + pulse), _moundScale.z);
                for (int i = 0; i < _pebbles.Count; i++)
                {
                    Vector3 p = _pebbles[i].localPosition;
                    float hop = bur.IsAlerting ? Mathf.Max(0f, Mathf.Sin(t * 26f + i * 1.9f)) * 0.06f : 0f;
                    p.y = Mathf.Lerp(p.y, BasePebbleY(i) + hop, 20f * Time.deltaTime);
                    _pebbles[i].localPosition = p;
                }
                if (_fins != null)
                {
                    // Les épines se dressent en alerte et se couchent vers l'arrière quand il avance.
                    Vector3 f = _fins.localScale;
                    float unscaledY = 1f / Mathf.Max(1e-3f, _moundScale.y);
                    f.y = Mathf.Lerp(f.y, unscaledY * (bur.IsAlerting ? 1.6f : 1f), 10f * Time.deltaTime);
                    f.x = Mathf.Abs(f.x) * (bur.Facing < 0f ? 1f : -1f);
                    _fins.localScale = f;
                }
            }
        }

        private void PulseEyes(float factor)
        {
            for (int i = 0; i < _eyes.Count; i++)
                if (_eyes[i] != null) _eyes[i].localScale = _eyeScale[i] * Mathf.Max(0.05f, factor);
        }

        private static float BasePebbleY(int i)
        {
            float[] y = { 0.02f, 0.12f, 0.15f, 0.10f, 0.01f, 0.06f, 0.04f };
            return i < y.Length ? y[i] : 0.05f;
        }

        // ──────────────────────────── Maillages ────────────────────────────

        /// <summary>Formes procédurales, de hauteur ou de diamètre 1. Le nom de la pièce garde la forme (« Fang#Spike ») :
        /// les maillages ne sont pas enregistrés dans la scène, ils sont remis au chargement.</summary>
        private enum Shape { Spike, Horn, Limb, Lump, Shell }

        private static readonly Mesh[] Meshes = new Mesh[5];

        private static Mesh MeshOf(Shape shape)
        {
            Mesh m = Meshes[(int)shape];
            if (m != null && m.vertexCount > 0) return m;
            switch (shape)
            {
                // Croc droit, corne recourbée vers +x, os renflé aux deux bouts.
                case Shape.Spike: m = BuildTube("MonsterSpike", 10, 7, 0f, v => 0.5f * Mathf.Pow(1f - v, 0.85f)); break;
                case Shape.Horn: m = BuildTube("MonsterHorn", 10, 14, 0.42f, v => 0.5f * Mathf.Pow(1f - v, 0.8f) * (1f + 0.10f * Mathf.Sin(v * 34f) * (1f - v))); break;
                case Shape.Limb: m = BuildTube("MonsterLimb", 10, 10, 0f, v => 0.30f + 0.20f * Mathf.Pow(Mathf.Abs(2f * v - 1f), 3f)); break;
                case Shape.Lump: m = BuildLump(); break;
                default: m = BuildPlatedShell(); break;
            }
            Meshes[(int)shape] = m;
            return m;
        }

        private static void RestoreMeshes(Transform root)
        {
            foreach (MeshFilter mf in root.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh != null && mf.sharedMesh.vertexCount > 0) continue;
                int hash = mf.name.IndexOf('#');
                if (hash >= 0 && System.Enum.TryParse(mf.name.Substring(hash + 1), out Shape shape)) mf.sharedMesh = MeshOf(shape);
            }
        }

        /// <summary>Tube de y = 0 à y = 1, de rayon variable, dont l'axe se courbe vers +x de <paramref name="bend"/>.</summary>
        private static Mesh BuildTube(string meshName, int sides, int rings, float bend, System.Func<float, float> radius)
        {
            var verts = new List<Vector3>();
            var tris = new List<int>();
            for (int r = 0; r <= rings; r++)
            {
                float v = (float)r / rings;
                for (int s = 0; s < sides; s++)
                {
                    float a = s * Mathf.PI * 2f / sides;
                    verts.Add(new Vector3(Mathf.Cos(a) * radius(v) + bend * v * v, v, Mathf.Sin(a) * radius(v)));
                }
            }
            for (int r = 0; r < rings; r++)
                for (int s = 0; s < sides; s++)
                {
                    int a = r * sides + s, b = r * sides + (s + 1) % sides;
                    tris.Add(a); tris.Add(a + sides); tris.Add(b + sides);
                    tris.Add(a); tris.Add(b + sides); tris.Add(b);
                }
            int top = rings * sides;
            for (int s = 1; s < sides - 1; s++)
            {
                tris.Add(0); tris.Add(s); tris.Add(s + 1);
                tris.Add(top); tris.Add(top + s + 1); tris.Add(top + s);
            }
            return Finish(meshName, verts, null, tris);
        }

        /// <summary>Masse organique : sphère cabossée, plis et veines.</summary>
        private static Mesh BuildLump()
        {
            const int lon = 28, lat = 18;
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            for (int j = 0; j <= lat; j++)
                for (int i = 0; i <= lon; i++)
                {
                    float th = j * Mathf.PI / lat, ph = i * Mathf.PI * 2f / lon;
                    var d = new Vector3(Mathf.Sin(th) * Mathf.Cos(ph), Mathf.Cos(th), Mathf.Sin(th) * Mathf.Sin(ph));
                    float n = Mathf.Sin(d.x * 7f + Mathf.Sin(d.y * 5f) * 1.5f) * Mathf.Sin(d.y * 8f + d.z * 4f) + 0.5f * Mathf.Sin(d.z * 13f + d.x * 6f);
                    verts.Add(d * (0.5f * (1f + 0.055f * n)));
                    uvs.Add(new Vector2((float)i / lon * 2f, (float)j / lat));
                }
            for (int j = 0; j < lat; j++)
                for (int i = 0; i < lon; i++)
                {
                    int a = j * (lon + 1) + i, b = a + lon + 1;
                    tris.Add(a); tris.Add(a + 1); tris.Add(b);
                    tris.Add(b); tris.Add(a + 1); tris.Add(b + 1);
                }
            Mesh m = Finish("MonsterLump", verts, uvs, tris);
            // Pas de couture visible : mêmes normales au premier et au dernier méridien.
            Vector3[] normals = m.normals;
            for (int j = 0; j <= lat; j++)
            {
                int a = j * (lon + 1), b = a + lon;
                normals[a] = normals[b] = (normals[a] + normals[b]).normalized;
            }
            m.normals = normals;
            return m;
        }

        /// <summary>Coque à plaques chevauchantes en dents de scie autour de l'axe de roulis (z).</summary>
        private static Mesh BuildPlatedShell()
        {
            const int lon = 90, lat = 28, plates = 11;
            const float radius = 0.33f;
            var verts = new List<Vector3>((lon + 1) * (lat + 1));
            var uvs = new List<Vector2>((lon + 1) * (lat + 1));
            var tris = new List<int>(lon * lat * 6);
            for (int i = 0; i <= lon; i++)
            {
                float phi = i * Mathf.PI * 2f / lon;
                float frac = Mathf.Repeat(phi * plates / (Mathf.PI * 2f), 1f);
                float plate = Mathf.Pow(1f - frac, 0.6f) * 0.055f - (frac < 0.06f ? 0.025f * (1f - frac / 0.06f) : 0f);
                for (int j = 0; j <= lat; j++)
                {
                    float theta = j * Mathf.PI / lat;
                    float st = Mathf.Max(0f, Mathf.Sin(theta)), ct = Mathf.Cos(theta); // sin(π) ≈ −1e-7 → NaN avec Pow
                    float rim = Mathf.Exp(-Mathf.Pow((st - 0.55f) / 0.08f, 2f)) * 0.03f;
                    float r = radius * (1f + plate * Mathf.Pow(st, 1.5f) + rim);
                    verts.Add(new Vector3(Mathf.Cos(phi) * st * r, Mathf.Sin(phi) * st * r, ct * r * 0.86f));
                    uvs.Add(new Vector2((float)i / lon, (float)j / lat));
                }
            }
            for (int i = 0; i < lon; i++)
                for (int j = 0; j < lat; j++)
                {
                    int a = i * (lat + 1) + j, b = a + lat + 1;
                    tris.Add(a); tris.Add(b); tris.Add(a + 1);
                    tris.Add(b); tris.Add(b + 1); tris.Add(a + 1);
                }
            return Finish("MonsterShell", verts, uvs, tris);
        }

        private static Mesh Finish(string meshName, List<Vector3> verts, List<Vector2> uvs, List<int> tris)
        {
            var mesh = new Mesh { name = meshName, hideFlags = HideFlags.DontSave };
            mesh.SetVertices(verts);
            if (uvs != null) mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        // ──────────────────────────── Outils ────────────────────────────

        private void EnsureFallbackMaterials()
        {
            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit");
            if (lit == null) return;
            if (shellMaterial == null) shellMaterial = Mat(lit, new Color(0.78f, 0.24f, 0.12f), 0.05f, 0.72f);
            if (bellyMaterial == null) bellyMaterial = Mat(lit, new Color(0.93f, 0.80f, 0.62f), 0f, 0.45f);
            if (eyeMaterial == null) eyeMaterial = Mat(lit, new Color(0.03f, 0.03f, 0.04f), 0f, 0.95f);
            if (darkMaterial == null) darkMaterial = Mat(lit, new Color(0.12f, 0.08f, 0.07f), 0f, 0.6f);
            if (chitinMaterial == null) chitinMaterial = Mat(lit, new Color(0.36f, 0.40f, 0.46f), 0.15f, 0.68f);
            if (fleshMaterial == null) fleshMaterial = Mat(lit, new Color(0.80f, 0.45f, 0.42f), 0f, 0.78f);
            if (fleshDarkMaterial == null) fleshDarkMaterial = Mat(lit, new Color(0.60f, 0.28f, 0.30f), 0f, 0.7f);
            if (toothMaterial == null) toothMaterial = Mat(lit, new Color(0.95f, 0.92f, 0.80f), 0f, 0.8f);
            if (dirtMaterial == null) dirtMaterial = Mat(lit, new Color(0.36f, 0.25f, 0.16f), 0f, 0.15f);
            if (stoneMaterial == null) stoneMaterial = Mat(lit, new Color(0.52f, 0.50f, 0.47f), 0f, 0.3f);
            if (glintMaterial == null && unlit != null)
            {
                glintMaterial = new Material(unlit) { hideFlags = HideFlags.DontSave };
                glintMaterial.SetColor("_BaseColor", Color.white);
            }
        }

        private static Material Mat(Shader sh, Color c, float metallic, float smoothness)
        {
            var m = new Material(sh) { hideFlags = HideFlags.DontSave };
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Metallic", metallic);
            m.SetFloat("_Smoothness", smoothness);
            return m;
        }

        private static Transform Pivot(string name, Transform parent, Vector3 localPos)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            return go.transform;
        }

        private static Transform Part(string name, Shape shape, Transform parent, Vector3 localPos, Quaternion localRot,
                                      Vector3 localScale, Material mat, bool castShadow = true)
        {
            var go = new GameObject(name + "#" + shape);
            go.AddComponent<MeshFilter>().sharedMesh = MeshOf(shape);
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = castShadow ? ShadowCastingMode.On : ShadowCastingMode.Off;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            go.transform.localScale = localScale;
            return go.transform;
        }

        private static Transform Part(string name, PrimitiveType type, Transform parent, Vector3 localPos, Quaternion localRot,
                                      Vector3 localScale, Material mat, bool castShadow = true)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            Collider c = go.GetComponent<Collider>();
            if (c != null)
            {
                if (Application.isPlaying) Destroy(c);
                else DestroyImmediate(c);
            }
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            go.transform.localScale = localScale;
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = castShadow ? ShadowCastingMode.On : ShadowCastingMode.Off;
            return go.transform;
        }
    }
}
