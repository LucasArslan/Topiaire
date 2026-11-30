using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Topiaire.Gameplay.Enemies
{
    /// <summary>
    /// Habillage 3D réaliste et animé des ennemis (remplace le greybox sous <see cref="EnemyBase.Visual"/>) :
    /// <list type="bullet">
    /// <item>crabe : carapace bosselée, yeux pédonculés, pinces articulées qui claquent, 6 pattes à démarche en tripode ;</item>
    /// <item>patrouilleur : cloporte roulé en boule, coque à plaques chevauchantes (maillage procédural), tête et antennes ;</item>
    /// <item>fouisseur : ver annelé qui jaillit du sol, ondule, bouche circulaire dentée ; bosse de terre avec cailloux.</item>
    /// </list>
    /// Purement visuel : aucune règle de jeu ici, l'état est lu sur l'ennemi.
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    public sealed class Enemy3DVisuals : MonoBehaviour
    {
        private const string RigName = "Rig3D";
        private const string MoundRigName = "MoundRig3D";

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
        private Mesh _shellMesh;

        // Crabe
        private readonly List<Transform> _legUpper = new List<Transform>();
        private readonly List<Transform> _legKnee = new List<Transform>();
        private readonly List<Transform> _legHip = new List<Transform>();
        private readonly List<float> _legSpread = new List<float>();
        private readonly List<float> _legOffset = new List<float>();
        private readonly List<Transform> _clawShoulder = new List<Transform>();
        private readonly List<Transform> _pincer = new List<Transform>();
        private readonly List<Transform> _eyeStalk = new List<Transform>();
        private Transform _body;

        // Fouisseur
        private readonly List<Transform> _segments = new List<Transform>();
        private Transform _head, _jaw;
        private readonly List<Transform> _pebbles = new List<Transform>();
        private Vector3 _moundScale;
        private float _emergedAt = -1f;

        private double _prevArc;
        private float _phase;

        private void OnEnable() => EnsureBuilt();

        private void Start()
        {
            EnsureBuilt();
            if (_enemy != null) _prevArc = _enemy.ArcLength;
        }

        private void OnDestroy()
        {
            if (_shellMesh == null) return;
            if (Application.isPlaying) Destroy(_shellMesh);
            else DestroyImmediate(_shellMesh);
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
                case CrabEnemy _: BuildCrab(); break;
                case PatrollerEnemy _: BuildPillbug(); break;
                case BurrowerEnemy b: BuildWorm(); BuildMound(b.Mound); break;
            }
            Bind();
        }

        // ───────────────────────────── Crabe ─────────────────────────────

        private void BuildCrab()
        {
            Transform body = Pivot("Body", _rig, new Vector3(0f, 0.30f, 0f));
            Part("Carapace", PrimitiveType.Sphere, body, new Vector3(0f, 0.04f, 0f), Quaternion.identity, new Vector3(0.82f, 0.34f, 0.60f), shellMaterial);
            Part("Dome", PrimitiveType.Sphere, body, new Vector3(0f, 0.10f, 0.05f), Quaternion.identity, new Vector3(0.56f, 0.21f, 0.42f), shellMaterial);
            Part("Belly", PrimitiveType.Sphere, body, new Vector3(0f, -0.06f, 0f), Quaternion.identity, new Vector3(0.72f, 0.18f, 0.50f), bellyMaterial);
            // Pièces buccales (maxillipèdes) sous le front, et front denticulé entre les yeux.
            Part("MouthL", PrimitiveType.Capsule, body, new Vector3(-0.035f, -0.03f, -0.255f), Quaternion.Euler(0f, 0f, 8f), new Vector3(0.05f, 0.05f, 0.03f), bellyMaterial);
            Part("MouthR", PrimitiveType.Capsule, body, new Vector3(0.035f, -0.03f, -0.255f), Quaternion.Euler(0f, 0f, -8f), new Vector3(0.05f, 0.05f, 0.03f), bellyMaterial);
            for (int i = -2; i <= 2; i++)
                Part("FrontTooth", PrimitiveType.Sphere, body, new Vector3(0.05f * i, 0.07f, -0.275f), Quaternion.identity, new Vector3(0.05f, 0.035f, 0.04f), shellMaterial);
            // Tubercules de la carapace.
            float[,] bumps = { { -0.18f, -0.06f }, { 0.18f, -0.06f }, { 0f, 0.10f }, { -0.27f, 0.10f }, { 0.27f, 0.10f }, { -0.09f, -0.16f }, { 0.09f, -0.16f } };
            for (int i = 0; i < bumps.GetLength(0); i++)
                Part("Tubercle", PrimitiveType.Sphere, body, new Vector3(bumps[i, 0], 0.165f, bumps[i, 1]), Quaternion.identity, new Vector3(0.09f, 0.055f, 0.09f), shellMaterial);

            for (int side = -1; side <= 1; side += 2)
            {
                // Chaque côté est construit vers +x puis mis en miroir (échelle x = ±1).
                Transform mirror = Pivot(side < 0 ? "Left" : "Right", body, Vector3.zero);
                mirror.localScale = new Vector3(side, 1f, 1f);

                // Épines latérales du bord de carapace.
                Part("Spine", PrimitiveType.Capsule, mirror, new Vector3(0.40f, 0.05f, -0.14f), Quaternion.Euler(0f, 30f, -75f), new Vector3(0.04f, 0.06f, 0.04f), shellMaterial);
                Part("Spine", PrimitiveType.Capsule, mirror, new Vector3(0.42f, 0.05f, 0.02f), Quaternion.Euler(0f, 0f, -80f), new Vector3(0.035f, 0.05f, 0.035f), shellMaterial);

                // Œil pédonculé.
                Transform stalk = Pivot("EyeStalk", mirror, new Vector3(0.10f, 0.10f, -0.22f));
                stalk.localRotation = Quaternion.Euler(-10f, 0f, -12f);
                Part("Stalk", PrimitiveType.Capsule, stalk, new Vector3(0f, 0.07f, 0f), Quaternion.identity, new Vector3(0.045f, 0.08f, 0.045f), shellMaterial);
                Part("Eye", PrimitiveType.Sphere, stalk, new Vector3(0f, 0.16f, 0f), Quaternion.identity, Vector3.one * 0.09f, eyeMaterial);
                Part("Glint", PrimitiveType.Sphere, stalk, new Vector3(0.018f, 0.178f, -0.036f), Quaternion.identity, Vector3.one * 0.026f, glintMaterial, false);

                // Pince : épaule → bras → main (doigt fixe + doigt mobile).
                Transform shoulder = Pivot("ClawShoulder", mirror, new Vector3(0.30f, 0.02f, -0.20f));
                Part("Arm", PrimitiveType.Capsule, shoulder, new Vector3(0.082f, 0.057f, -0.02f), Quaternion.Euler(0f, 0f, -55f), new Vector3(0.08f, 0.10f, 0.08f), shellMaterial);
                Transform hand = Pivot("Hand", shoulder, new Vector3(0.17f, 0.12f, -0.03f));
                Part("Palm", PrimitiveType.Sphere, hand, new Vector3(0.07f, 0.02f, -0.02f), Quaternion.Euler(0f, 0f, -10f), new Vector3(0.23f, 0.15f, 0.14f), shellMaterial);
                Part("Finger", PrimitiveType.Capsule, hand, new Vector3(0.20f, -0.01f, -0.02f), Quaternion.Euler(0f, 0f, -100f), new Vector3(0.06f, 0.085f, 0.06f), shellMaterial);
                Part("FingerTip", PrimitiveType.Sphere, hand, new Vector3(0.28f, -0.025f, -0.02f), Quaternion.identity, Vector3.one * 0.045f, darkMaterial);
                Transform pincer = Pivot("Pincer", hand, new Vector3(0.13f, 0.05f, -0.02f));
                Part("Dactyl", PrimitiveType.Capsule, pincer, new Vector3(0.078f, 0.014f, 0f), Quaternion.Euler(0f, 0f, -80f), new Vector3(0.055f, 0.085f, 0.055f), shellMaterial);
                Part("DactylTip", PrimitiveType.Sphere, pincer, new Vector3(0.155f, 0.026f, 0f), Quaternion.identity, Vector3.one * 0.04f, darkMaterial);

                // Trois pattes marcheuses : hanche (écart), segment haut, genou, segment bas effilé.
                for (int j = 0; j < 3; j++)
                {
                    Transform hip = Pivot("Leg" + j, mirror, new Vector3(0.31f, -0.02f, -0.10f + 0.14f * j));
                    hip.localRotation = Quaternion.Euler(0f, -22f + 22f * j, 0f);
                    Transform upper = Pivot("Upper", hip, Vector3.zero);
                    upper.localRotation = Quaternion.Euler(0f, 0f, 35f);
                    Part("Femur", PrimitiveType.Capsule, upper, new Vector3(0.14f, 0f, 0f), Quaternion.Euler(0f, 0f, 90f), new Vector3(0.065f, 0.15f, 0.065f), shellMaterial);
                    Transform knee = Pivot("Knee", upper, new Vector3(0.28f, 0f, 0f));
                    knee.localRotation = Quaternion.Euler(0f, 0f, -100f);
                    Part("Tibia", PrimitiveType.Capsule, knee, new Vector3(0.25f, 0f, 0f), Quaternion.Euler(0f, 0f, 90f), new Vector3(0.045f, 0.26f, 0.045f), shellMaterial);
                    Part("Claw", PrimitiveType.Capsule, knee, new Vector3(0.50f, 0f, 0f), Quaternion.Euler(0f, 0f, 90f), new Vector3(0.03f, 0.05f, 0.03f), darkMaterial);
                }
            }
        }

        // ──────────────────────────── Cloporte ────────────────────────────

        private void BuildPillbug()
        {
            var shell = new GameObject("Shell");
            shell.transform.SetParent(_rig, false);
            shell.AddComponent<MeshFilter>().sharedMesh = GetShellMesh();
            var mr = shell.AddComponent<MeshRenderer>();
            mr.sharedMaterial = chitinMaterial;
            mr.shadowCastingMode = ShadowCastingMode.On;

            // Tête rentrée entre deux plaques, avec ses antennes repliées : on la voit passer quand il roule.
            Transform head = Pivot("Head", _rig, new Vector3(0.30f, 0f, 0f));
            Part("HeadPlate", PrimitiveType.Sphere, head, Vector3.zero, Quaternion.identity, new Vector3(0.10f, 0.16f, 0.30f), darkMaterial);
            Part("AntennaA", PrimitiveType.Capsule, head, new Vector3(0.04f, 0.06f, -0.10f), Quaternion.Euler(0f, 0f, -60f), new Vector3(0.025f, 0.09f, 0.025f), darkMaterial);
            Part("AntennaB", PrimitiveType.Capsule, head, new Vector3(0.04f, 0.06f, 0.10f), Quaternion.Euler(0f, 0f, -60f), new Vector3(0.025f, 0.09f, 0.025f), darkMaterial);
            Part("EyeA", PrimitiveType.Sphere, head, new Vector3(0.03f, 0.02f, -0.12f), Quaternion.identity, Vector3.one * 0.04f, eyeMaterial);
            Part("EyeB", PrimitiveType.Sphere, head, new Vector3(0.03f, 0.02f, 0.12f), Quaternion.identity, Vector3.one * 0.04f, eyeMaterial);
            // Pattes repliées dépassant à peine du bord, côté ventre.
            for (int i = 0; i < 5; i++)
            {
                float a = (-40f + 20f * i) * Mathf.Deg2Rad;
                Part("TuckedLeg", PrimitiveType.Capsule, _rig, new Vector3(Mathf.Cos(a + Mathf.PI) * 0.29f, Mathf.Sin(a + Mathf.PI) * 0.29f, -0.20f),
                     Quaternion.Euler(0f, 0f, (a + Mathf.PI) * Mathf.Rad2Deg + 90f), new Vector3(0.03f, 0.05f, 0.03f), bellyMaterial);
            }
        }

        private Mesh GetShellMesh()
        {
            if (_shellMesh == null || _shellMesh.vertexCount == 0) _shellMesh = BuildPillbugShell();
            return _shellMesh;
        }

        /// <summary>
        /// Coque de cloporte roulé : sphère dont la longitude autour de l'axe de roulis (z) est découpée en plaques
        /// (tergites) qui se chevauchent en dents de scie, avec un bourrelet latéral (pleurites) près des pôles.
        /// </summary>
        private static Mesh BuildPillbugShell()
        {
            const int lon = 90, lat = 28, plates = 10;
            const float radius = 0.33f;
            var verts = new List<Vector3>((lon + 1) * (lat + 1));
            var uvs = new List<Vector2>((lon + 1) * (lat + 1));
            var tris = new List<int>(lon * lat * 6);
            for (int i = 0; i <= lon; i++)
            {
                float phi = i * Mathf.PI * 2f / lon;
                float frac = Mathf.Repeat(phi * plates / (Mathf.PI * 2f), 1f);
                // Chaque plaque monte doucement puis tombe net sur la suivante (chevauchement).
                float plate = Mathf.Pow(1f - frac, 0.6f) * 0.055f - (frac < 0.06f ? 0.025f * (1f - frac / 0.06f) : 0f);
                for (int j = 0; j <= lat; j++)
                {
                    float theta = j * Mathf.PI / lat;
                    float st = Mathf.Max(0f, Mathf.Sin(theta)), ct = Mathf.Cos(theta); // sin(π) ≈ −1e-7 → NaN avec Pow
                    float rim = Mathf.Exp(-Mathf.Pow((st - 0.55f) / 0.08f, 2f)) * 0.03f; // bourrelet des pleurites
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
            var mesh = new Mesh { name = "PillbugShell3D", hideFlags = HideFlags.DontSave };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        // ──────────────────────────── Fouisseur ────────────────────────────

        private void BuildWorm()
        {
            const int count = 6;
            for (int k = 0; k < count; k++)
            {
                float r = 0.46f - 0.03f * k;
                Transform seg = Pivot("Segment" + k, _rig, new Vector3(0f, 0.08f + 0.14f * k, 0f));
                Part("Ring", PrimitiveType.Sphere, seg, Vector3.zero, Quaternion.identity, new Vector3(r, 0.20f, r * 0.9f), k % 2 == 0 ? fleshMaterial : fleshDarkMaterial);
                // Soies raides sur le flanc avant de chaque anneau.
                for (int s = -1; s <= 1; s += 2)
                    Part("Seta", PrimitiveType.Capsule, seg, new Vector3(s * r * 0.49f, 0f, -r * 0.18f), Quaternion.Euler(0f, 0f, s * -70f), new Vector3(0.010f, 0.035f, 0.010f), darkMaterial);
            }

            _head = Pivot("Head", _rig, new Vector3(0f, 0.08f + 0.14f * count + 0.04f, 0f));
            Part("Skull", PrimitiveType.Sphere, _head, Vector3.zero, Quaternion.identity, new Vector3(0.36f, 0.32f, 0.34f), fleshMaterial);
            Part("Brow", PrimitiveType.Sphere, _head, new Vector3(0f, 0.10f, 0.02f), Quaternion.identity, new Vector3(0.30f, 0.14f, 0.28f), fleshDarkMaterial);
            // Bouche circulaire face à la caméra : gorge sombre, lèvres, couronne de dents inclinées vers l'intérieur.
            _jaw = Pivot("Mouth", _head, new Vector3(0f, -0.01f, -0.15f));
            _jaw.localRotation = Quaternion.Euler(-15f, 0f, 0f);
            Part("Throat", PrimitiveType.Sphere, _jaw, Vector3.zero, Quaternion.identity, new Vector3(0.17f, 0.17f, 0.05f), darkMaterial);
            const int teeth = 10;
            for (int t = 0; t < teeth; t++)
            {
                float a = t * Mathf.PI * 2f / teeth;
                var dir = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                Part("Lip", PrimitiveType.Sphere, _jaw, dir * 0.105f + new Vector3(0f, 0f, 0.005f), Quaternion.identity, new Vector3(0.06f, 0.06f, 0.05f), fleshDarkMaterial);
                Part("Tooth", PrimitiveType.Capsule, _jaw, dir * 0.075f + new Vector3(0f, 0f, -0.015f),
                     Quaternion.Euler(0f, 0f, a * Mathf.Rad2Deg + 90f) * Quaternion.Euler(-25f, 0f, 0f), new Vector3(0.022f, 0.035f, 0.022f), toothMaterial);
            }

            // Mottes de terre soulevées autour de la sortie.
            for (int i = 0; i < 5; i++)
            {
                float x = -0.34f + 0.17f * i;
                Part("Clod", PrimitiveType.Sphere, _rig, new Vector3(x, 0.03f, -0.18f + 0.06f * (i % 2)), Quaternion.Euler(0f, i * 37f, 0f), new Vector3(0.16f, 0.09f, 0.13f), dirtMaterial);
            }
        }

        private void BuildMound(Transform mound)
        {
            if (mound == null) return;
            var mr = mound.GetComponent<MeshRenderer>();
            if (mr != null) mr.sharedMaterial = dirtMaterial;
            Vector3 s = mound.localScale;
            Transform rig = Pivot(MoundRigName, mound, Vector3.zero);
            rig.localScale = new Vector3(1f / Mathf.Max(1e-3f, s.x), 1f / Mathf.Max(1e-3f, s.y), 1f / Mathf.Max(1e-3f, s.z));
            float[,] p = { { -0.32f, 0.02f }, { -0.16f, 0.12f }, { 0.02f, 0.15f }, { 0.20f, 0.10f }, { 0.34f, 0.01f }, { 0.10f, 0.06f }, { -0.05f, 0.04f } };
            for (int i = 0; i < p.GetLength(0); i++)
            {
                float size = 0.05f + 0.03f * ((i * 7) % 3);
                Part("Pebble", PrimitiveType.Sphere, rig, new Vector3(p[i, 0], p[i, 1], -0.13f), Quaternion.Euler(i * 23f, i * 41f, 0f),
                     new Vector3(size * 1.3f, size, size), i % 3 == 0 ? stoneMaterial : dirtMaterial);
            }
        }

        // ──────────────────────────── Liaison ────────────────────────────

        private void Bind()
        {
            _legUpper.Clear(); _legKnee.Clear(); _legHip.Clear(); _legSpread.Clear(); _legOffset.Clear();
            _clawShoulder.Clear(); _pincer.Clear(); _eyeStalk.Clear(); _segments.Clear(); _pebbles.Clear();
            _body = _rig.Find("Body");
            if (_body != null)
            {
                for (int side = 0; side < 2; side++)
                {
                    Transform m = _body.Find(side == 0 ? "Left" : "Right");
                    if (m == null) continue;
                    _eyeStalk.Add(m.Find("EyeStalk"));
                    Transform shoulder = m.Find("ClawShoulder");
                    _clawShoulder.Add(shoulder);
                    _pincer.Add(shoulder.Find("Hand/Pincer"));
                    for (int j = 0; j < 3; j++)
                    {
                        Transform hip = m.Find("Leg" + j);
                        _legHip.Add(hip);
                        _legUpper.Add(hip.Find("Upper"));
                        _legKnee.Add(hip.Find("Upper/Knee"));
                        _legSpread.Add(-22f + 22f * j);
                        _legOffset.Add(((j + side) % 2) * Mathf.PI); // tripodes alternés
                    }
                }
            }
            for (int k = 0; ; k++)
            {
                Transform seg = _rig.Find("Segment" + k);
                if (seg == null) break;
                _segments.Add(seg);
            }
            _head = _rig.Find("Head");
            _jaw = _head != null ? _head.Find("Mouth") : null;
            Transform shell = _rig.Find("Shell");
            if (shell != null)
            {
                var mf = shell.GetComponent<MeshFilter>();
                // Maillage procédural non sauvegardé : absent ou vidé après chargement / rechargement de domaine.
                if (mf.sharedMesh == null || mf.sharedMesh.vertexCount == 0) mf.sharedMesh = GetShellMesh();
            }
            if (_enemy is BurrowerEnemy b && b.Mound != null)
            {
                _moundScale = b.Mound.localScale;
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
                case CrabEnemy crab: AnimateCrab(crab, walking, t); break;
                case PatrollerEnemy pat: AnimatePillbug(pat, t); break;
                case BurrowerEnemy bur: AnimateWorm(bur, walking, t); break;
            }
        }

        private void AnimateCrab(CrabEnemy crab, bool walking, float t)
        {
            bool alert = crab.IsAlerted, chase = crab.IsChasing;
            if (_body != null)
            {
                float breathe = 1f + 0.025f * Mathf.Sin(t * 2.2f);
                _body.localScale = new Vector3(1f, breathe, 1f);
                _body.localRotation = Quaternion.Euler(0f, 0f, walking ? Mathf.Sin(_phase * 2f) * 3f : 0f);
            }
            for (int i = 0; i < _legUpper.Count; i++)
            {
                float w = _phase + _legOffset[i];
                float lift = walking ? Mathf.Max(0f, Mathf.Sin(w)) : 0.08f * Mathf.Max(0f, Mathf.Sin(t * 1.7f + i));
                _legHip[i].localRotation = Quaternion.Euler(0f, _legSpread[i] + (walking ? 9f * Mathf.Cos(w) : 0f), 0f);
                _legUpper[i].localRotation = Quaternion.Euler(0f, 0f, 35f + 24f * lift);
                _legKnee[i].localRotation = Quaternion.Euler(0f, 0f, -100f - 20f * lift);
            }
            for (int i = 0; i < _clawShoulder.Count; i++)
            {
                Quaternion target = alert ? Quaternion.Euler(-20f, 0f, 38f + 6f * Mathf.Sin(t * 30f))
                                  : chase ? Quaternion.Euler(-12f, 0f, 22f + 4f * Mathf.Sin(t * 9f + i))
                                  : Quaternion.Euler(0f, 0f, -4f + 3f * Mathf.Sin(t * 1.3f + i * 1.7f));
                _clawShoulder[i].localRotation = Quaternion.Slerp(_clawShoulder[i].localRotation, target, 14f * Time.deltaTime);
                float open = alert ? Mathf.Abs(Mathf.Sin(t * 18f + i)) * 34f
                           : chase ? Mathf.Abs(Mathf.Sin(t * 9f + i * 1.3f)) * 28f
                           : 8f + 7f * Mathf.Sin(t * 1.1f + i);
                if (_pincer[i] != null) _pincer[i].localRotation = Quaternion.Euler(0f, 0f, open);
            }
            for (int i = 0; i < _eyeStalk.Count; i++)
            {
                if (_eyeStalk[i] == null) continue;
                float raise = alert || chase ? 1.3f : 1f;
                _eyeStalk[i].localScale = Vector3.Lerp(_eyeStalk[i].localScale, new Vector3(1f, raise, 1f), 10f * Time.deltaTime);
                _eyeStalk[i].localRotation = Quaternion.Euler(-10f + 4f * Mathf.Sin(t * 2.6f + i * 2f), 0f, -12f + 5f * Mathf.Sin(t * 1.9f + i));
            }
        }

        private void AnimatePillbug(PatrollerEnemy pat, float t)
        {
            // Au repos en bout de tronçon, la boule « respire » et frémit ; en roulant, léger écrasement au contact du sol.
            float s = pat.IsPaused ? 1f + 0.035f * Mathf.Sin(t * 14f) : 1f + 0.015f * Mathf.Sin(_phase * 2f);
            _rig.localScale = new Vector3(s, s, 1f);
        }

        private void AnimateWorm(BurrowerEnemy bur, bool walking, float t)
        {
            if (bur.IsEmerged)
            {
                if (_emergedAt < 0f) _emergedAt = t;
                float rise = Mathf.Clamp01((t - _emergedAt) / 0.22f);
                float sink = Mathf.Clamp01(bur.PhaseRemaining / 0.3f);
                float e = Mathf.SmoothStep(0f, 1f, Mathf.Min(rise, sink));
                _rig.localScale = new Vector3(1f, Mathf.Max(0.05f, e), 1f);
                for (int k = 0; k < _segments.Count; k++)
                {
                    float sway = Mathf.Sin(t * 4.2f - k * 0.75f) * 0.022f * k;
                    _segments[k].localPosition = new Vector3(sway, 0.08f + 0.14f * k, 0f);
                    _segments[k].localScale = new Vector3(1f + 0.05f * Mathf.Sin(t * 6f - k), 1f, 1f);
                }
                if (_head != null)
                {
                    float sway = Mathf.Sin(t * 4.2f - _segments.Count * 0.75f) * 0.022f * _segments.Count;
                    _head.localPosition = new Vector3(sway, 0.08f + 0.14f * _segments.Count + 0.04f, 0f);
                    _head.localRotation = Quaternion.Euler(-8f + 6f * Mathf.Sin(t * 3f), 0f, -sway * 60f);
                }
                if (_jaw != null)
                {
                    float open = 0.85f + 0.3f * Mathf.Abs(Mathf.Sin(t * 7f));
                    _jaw.localScale = new Vector3(open, open, 1f);
                }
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
            }
        }

        private static float BasePebbleY(int i)
        {
            float[] y = { 0.02f, 0.12f, 0.15f, 0.10f, 0.01f, 0.06f, 0.04f };
            return i < y.Length ? y[i] : 0.05f;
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
