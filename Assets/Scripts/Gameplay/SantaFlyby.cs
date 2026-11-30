using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Topiaire.Gameplay
{
    /// <summary>
    /// Décor saisonnier : de temps en temps, le Père Noël traverse le ciel en traîneau tiré par quatre rennes (Rudolph
    /// en tête, nez lumineux), loin derrière la planète, avec une traînée de poussière dorée. Purement visuel : aucun
    /// collider, aucune interaction. Modèle construit en primitives au lancement ; la trajectoire est calculée en
    /// coordonnées d'écran (haut de l'image) pour rester visible quel que soit le cadrage du niveau.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SantaFlyby : MonoBehaviour
    {
        [Tooltip("Premier passage après ce délai (s).")]
        [SerializeField] [Min(0f)] private float firstDelay = 10f;
        [Tooltip("Pause aléatoire entre deux passages (s).")]
        [SerializeField] private Vector2 intervalRange = new Vector2(25f, 45f);
        [Tooltip("Durée d'une traversée de l'écran (s).")]
        [SerializeField] [Min(1f)] private float crossingSeconds = 8f;
        [Tooltip("Hauteur de passage dans l'écran (0 = bas, 1 = haut).")]
        [SerializeField] private Vector2 viewportHeight = new Vector2(0.74f, 0.88f);
        [Tooltip("Distance à la caméra (plus loin que la planète, qui est à ~31).")]
        [SerializeField] [Min(5f)] private float distance = 42f;
        [SerializeField] [Min(0.1f)] private float scale = 1.25f;

        private Transform _rig;
        private Transform _sleigh;
        private Transform _waveArm;
        private readonly List<Transform> _legs = new List<Transform>();
        private readonly List<Transform> _deer = new List<Transform>();
        private TrailRenderer _trail;
        private Light _noseLight;

        private float _nextPass;
        private float _passStart = -1f;
        private Vector3 _from, _to;
        private float _dir;

        private void Start()
        {
            Build();
            _rig.gameObject.SetActive(false);
            _nextPass = Time.time + firstDelay;
        }

        private void Update()
        {
            Camera cam = Camera.main;
            if (cam == null || _rig == null) return;

            if (_passStart < 0f)
            {
                if (Time.time < _nextPass) return;
                BeginPass(cam);
            }

            float u = (Time.time - _passStart) / crossingSeconds;
            if (u >= 1f)
            {
                _passStart = -1f;
                _rig.gameObject.SetActive(false);
                _nextPass = Time.time + Random.Range(intervalRange.x, intervalRange.y);
                return;
            }

            // Vol en légère montée, avec une ondulation douce.
            float t = Time.time;
            Vector3 p = Vector3.Lerp(_from, _to, u);
            p += cam.transform.up * (Mathf.Sin(u * Mathf.PI * 2.2f) * 0.9f);
            _rig.position = p;
            _rig.rotation = Quaternion.LookRotation(cam.transform.forward, cam.transform.up) *
                            Quaternion.Euler(0f, 0f, Mathf.Cos(u * Mathf.PI * 2.2f) * 6f * _dir);

            // Galop des rennes, traîneau qui tangue, salut de la main.
            for (int i = 0; i < _legs.Count; i++)
                _legs[i].localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * 9f + i * 1.7f) * 35f);
            for (int i = 0; i < _deer.Count; i++)
                _deer[i].localPosition = new Vector3(_deer[i].localPosition.x, 0.12f * Mathf.Sin(t * 9f + i * 0.9f), _deer[i].localPosition.z);
            if (_sleigh != null) _sleigh.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * 3f) * 4f);
            if (_waveArm != null) _waveArm.localRotation = Quaternion.Euler(0f, 0f, 140f + Mathf.Sin(t * 8f) * 25f);
            if (_noseLight != null) _noseLight.intensity = 1.6f + 0.6f * Mathf.Sin(t * 6f);
        }

        private void BeginPass(Camera cam)
        {
            _dir = Random.value < 0.5f ? 1f : -1f;
            float y0 = Random.Range(viewportHeight.x, viewportHeight.y);
            float y1 = Mathf.Clamp01(y0 + Random.Range(0.02f, 0.08f));
            float startX = _dir > 0f ? -0.25f : 1.25f;
            _from = cam.ViewportToWorldPoint(new Vector3(startX, y0, distance));
            _to = cam.ViewportToWorldPoint(new Vector3(1f - startX, y1, distance));
            _passStart = Time.time;
            _rig.position = _from;
            // Vers la gauche : modèle mis en miroir (le côté visible reste face à la caméra).
            _rig.localScale = new Vector3(_dir * scale, scale, scale);
            _rig.gameObject.SetActive(true);
            if (_trail != null) _trail.Clear();
        }

        // ───────────────────────────── Modèle ─────────────────────────────
        // Construit vers +x (sens de marche) ; la face visible est −z (vers la caméra).

        private void Build()
        {
            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit");
            Material red = Mat(lit, new Color(0.78f, 0.06f, 0.07f), 0.55f);
            Material white = Mat(lit, new Color(0.96f, 0.95f, 0.92f), 0.2f);
            Material skin = Mat(lit, new Color(0.96f, 0.76f, 0.64f), 0.35f);
            Material black = Mat(lit, new Color(0.05f, 0.05f, 0.06f), 0.6f);
            Material gold = Mat(lit, new Color(0.95f, 0.72f, 0.22f), 0.8f, 0.9f);
            Material wood = Mat(lit, new Color(0.45f, 0.28f, 0.16f), 0.3f);
            Material fur = Mat(lit, new Color(0.52f, 0.34f, 0.20f), 0.2f);
            Material antler = Mat(lit, new Color(0.83f, 0.74f, 0.58f), 0.3f);
            Material sack = Mat(lit, new Color(0.55f, 0.36f, 0.20f), 0.15f);
            Material green = Mat(lit, new Color(0.10f, 0.55f, 0.25f), 0.5f);
            Material blue = Mat(lit, new Color(0.15f, 0.35f, 0.85f), 0.5f);
            Material glow = new Material(unlit) { hideFlags = HideFlags.DontSave };
            glow.SetColor("_BaseColor", new Color(3.2f, 0.25f, 0.2f));

            _rig = new GameObject("SantaRig").transform;
            _rig.SetParent(transform, false);
            _rig.localScale = Vector3.one * scale;

            // Traîneau.
            _sleigh = Pivot("Sleigh", _rig, Vector3.zero);
            Part(PrimitiveType.Cube, _sleigh, new Vector3(0f, 0.35f, 0f), Vector3.zero, new Vector3(1.5f, 0.5f, 0.75f), red);
            Part(PrimitiveType.Cube, _sleigh, new Vector3(-0.55f, 0.75f, 0f), Vector3.zero, new Vector3(0.4f, 0.4f, 0.75f), red);   // dossier
            Part(PrimitiveType.Capsule, _sleigh, new Vector3(0.78f, 0.5f, 0f), new Vector3(0f, 0f, -35f), new Vector3(0.45f, 0.35f, 0.74f), red); // avant galbé
            Part(PrimitiveType.Cube, _sleigh, new Vector3(0f, 0.62f, -0.39f), Vector3.zero, new Vector3(1.5f, 0.06f, 0.03f), gold);  // liseré
            Part(PrimitiveType.Cube, _sleigh, new Vector3(-0.55f, 0.97f, -0.39f), Vector3.zero, new Vector3(0.4f, 0.06f, 0.03f), gold);
            for (int s = -1; s <= 1; s += 2)
            {
                float z = s * 0.3f;
                Part(PrimitiveType.Cube, _sleigh, new Vector3(0f, -0.08f, z), Vector3.zero, new Vector3(1.7f, 0.06f, 0.06f), gold); // patin
                Part(PrimitiveType.Capsule, _sleigh, new Vector3(0.95f, 0.04f, z), new Vector3(0f, 0f, 60f), new Vector3(0.07f, 0.16f, 0.07f), gold);
                Part(PrimitiveType.Cube, _sleigh, new Vector3(-0.4f, 0.03f, z), Vector3.zero, new Vector3(0.05f, 0.22f, 0.05f), gold);
                Part(PrimitiveType.Cube, _sleigh, new Vector3(0.4f, 0.03f, z), Vector3.zero, new Vector3(0.05f, 0.22f, 0.05f), gold);
            }

            // Hotte de cadeaux.
            Part(PrimitiveType.Sphere, _sleigh, new Vector3(-0.5f, 1.05f, 0.1f), Vector3.zero, new Vector3(0.6f, 0.7f, 0.55f), sack);
            Part(PrimitiveType.Cube, _sleigh, new Vector3(-0.35f, 1.4f, -0.05f), new Vector3(0f, 20f, 15f), Vector3.one * 0.22f, green);
            Part(PrimitiveType.Cube, _sleigh, new Vector3(-0.62f, 1.38f, -0.1f), new Vector3(0f, -15f, -10f), Vector3.one * 0.2f, blue);
            Part(PrimitiveType.Cube, _sleigh, new Vector3(-0.5f, 1.5f, 0.12f), new Vector3(10f, 30f, 0f), Vector3.one * 0.18f, gold);

            // Père Noël.
            Transform santa = Pivot("Santa", _sleigh, new Vector3(0.12f, 0.6f, 0f));
            Part(PrimitiveType.Capsule, santa, new Vector3(0f, 0.32f, 0f), Vector3.zero, new Vector3(0.62f, 0.38f, 0.55f), red);   // corps
            Part(PrimitiveType.Cylinder, santa, new Vector3(0f, 0.25f, 0f), Vector3.zero, new Vector3(0.64f, 0.05f, 0.57f), black); // ceinture
            Part(PrimitiveType.Cube, santa, new Vector3(0f, 0.25f, -0.29f), Vector3.zero, new Vector3(0.14f, 0.1f, 0.02f), gold);   // boucle
            Part(PrimitiveType.Sphere, santa, new Vector3(0f, 0.85f, 0f), Vector3.zero, Vector3.one * 0.34f, skin);                // tête
            Part(PrimitiveType.Sphere, santa, new Vector3(0.05f, 0.74f, -0.08f), Vector3.zero, new Vector3(0.36f, 0.32f, 0.3f), white); // barbe
            Part(PrimitiveType.Sphere, santa, new Vector3(0.07f, 0.88f, -0.16f), Vector3.zero, Vector3.one * 0.08f, skin);       // nez
            Part(PrimitiveType.Sphere, santa, new Vector3(0.0f, 0.93f, -0.15f), Vector3.zero, new Vector3(0.04f, 0.04f, 0.02f), black); // œil
            Part(PrimitiveType.Cylinder, santa, new Vector3(0f, 1.0f, 0f), Vector3.zero, new Vector3(0.38f, 0.04f, 0.38f), white);   // bord du bonnet
            Part(PrimitiveType.Capsule, santa, new Vector3(-0.08f, 1.16f, 0f), new Vector3(0f, 0f, 25f), new Vector3(0.26f, 0.2f, 0.26f), red); // bonnet
            Part(PrimitiveType.Sphere, santa, new Vector3(-0.22f, 1.3f, 0f), Vector3.zero, Vector3.one * 0.11f, white);            // pompon
            _waveArm = Pivot("WaveArm", santa, new Vector3(0.05f, 0.5f, -0.3f));
            Part(PrimitiveType.Capsule, _waveArm, new Vector3(0f, 0.18f, 0f), Vector3.zero, new Vector3(0.14f, 0.2f, 0.14f), red);
            Part(PrimitiveType.Sphere, _waveArm, new Vector3(0f, 0.4f, 0f), Vector3.zero, Vector3.one * 0.13f, white);            // gant
            Part(PrimitiveType.Capsule, santa, new Vector3(0.28f, 0.4f, 0.12f), new Vector3(0f, 0f, -70f), new Vector3(0.14f, 0.2f, 0.14f), red); // bras rênes

            // Rennes : deux paires, Rudolph seul en tête.
            float[] xs = { 1.75f, 1.75f, 2.75f, 2.75f, 3.75f };
            float[] zs = { -0.28f, 0.28f, -0.28f, 0.28f, 0f };
            for (int i = 0; i < xs.Length; i++)
            {
                bool rudolph = i == xs.Length - 1;
                Transform deer = Pivot(rudolph ? "Rudolph" : "Reindeer", _rig, new Vector3(xs[i], 0f, zs[i]));
                _deer.Add(deer);
                Transform d = Pivot("Body", deer, new Vector3(0f, 0.55f, 0f));
                Part(PrimitiveType.Capsule, d, Vector3.zero, new Vector3(0f, 0f, 90f), new Vector3(0.32f, 0.38f, 0.3f), fur);       // corps
                Part(PrimitiveType.Sphere, d, new Vector3(-0.08f, -0.05f, 0f), Vector3.zero, new Vector3(0.5f, 0.24f, 0.26f), white); // ventre
                Part(PrimitiveType.Capsule, d, new Vector3(0.38f, 0.22f, 0f), new Vector3(0f, 0f, -35f), new Vector3(0.14f, 0.2f, 0.14f), fur); // cou
                Part(PrimitiveType.Sphere, d, new Vector3(0.52f, 0.42f, 0f), Vector3.zero, new Vector3(0.24f, 0.2f, 0.2f), fur);    // tête
                Part(PrimitiveType.Sphere, d, new Vector3(0.66f, 0.38f, 0f), Vector3.zero, new Vector3(0.14f, 0.11f, 0.12f), fur);  // museau
                Part(PrimitiveType.Sphere, d, rudolph ? new Vector3(0.73f, 0.39f, 0f) : new Vector3(0.72f, 0.39f, 0f), Vector3.zero,
                     Vector3.one * (rudolph ? 0.1f : 0.05f), rudolph ? glow : black);                                              // nez
                Part(PrimitiveType.Sphere, d, new Vector3(0.56f, 0.47f, -0.09f), Vector3.zero, new Vector3(0.04f, 0.04f, 0.02f), black); // œil
                for (int s = -1; s <= 1; s += 2)
                {
                    Part(PrimitiveType.Capsule, d, new Vector3(0.48f, 0.62f, s * 0.06f), new Vector3(s * 15f, 0f, 20f), new Vector3(0.03f, 0.12f, 0.03f), antler);
                    Part(PrimitiveType.Capsule, d, new Vector3(0.55f, 0.72f, s * 0.08f), new Vector3(s * 15f, 0f, -40f), new Vector3(0.025f, 0.07f, 0.025f), antler);
                    Part(PrimitiveType.Capsule, d, new Vector3(0.42f, 0.72f, s * 0.08f), new Vector3(s * 15f, 0f, 50f), new Vector3(0.025f, 0.07f, 0.025f), antler);
                }
                Part(PrimitiveType.Cube, d, new Vector3(0.05f, 0.02f, 0f), Vector3.zero, new Vector3(0.12f, 0.33f, 0.31f), red);   // harnais
                Part(PrimitiveType.Sphere, d, new Vector3(0.05f, -0.1f, -0.16f), Vector3.zero, Vector3.one * 0.06f, gold);         // grelot
                // Pattes (pivots à la hanche, animées).
                float[] lx = { 0.22f, 0.22f, -0.22f, -0.22f };
                float[] lz = { -0.08f, 0.08f, -0.08f, 0.08f };
                for (int k = 0; k < 4; k++)
                {
                    Transform leg = Pivot("Leg", d, new Vector3(lx[k], -0.1f, lz[k]));
                    Part(PrimitiveType.Capsule, leg, new Vector3(0f, -0.2f, 0f), Vector3.zero, new Vector3(0.07f, 0.2f, 0.07f), fur);
                    Part(PrimitiveType.Sphere, leg, new Vector3(0f, -0.4f, 0f), Vector3.zero, new Vector3(0.08f, 0.05f, 0.08f), black); // sabot
                    _legs.Add(leg);
                }
                if (rudolph)
                {
                    var lightGo = new GameObject("NoseLight");
                    lightGo.transform.SetParent(d, false);
                    lightGo.transform.localPosition = new Vector3(0.85f, 0.4f, -0.2f);
                    _noseLight = lightGo.AddComponent<Light>();
                    _noseLight.type = LightType.Point;
                    _noseLight.color = new Color(1f, 0.25f, 0.2f);
                    _noseLight.range = 2.5f;
                    _noseLight.shadows = LightShadows.None;
                }
            }

            // Rênes dorées : du traîneau à la première paire, puis entre les paires.
            Rein(_rig, new Vector3(0.95f, 0.75f, 0f), new Vector3(1.75f, 0.62f, 0f), gold);
            Rein(_rig, new Vector3(1.9f, 0.62f, 0f), new Vector3(2.75f, 0.62f, 0f), gold);
            Rein(_rig, new Vector3(2.9f, 0.62f, 0f), new Vector3(3.75f, 0.62f, 0f), gold);

            // Traînée de poussière d'étoiles dorée derrière le traîneau.
            var trailGo = new GameObject("StarDust");
            trailGo.transform.SetParent(_sleigh, false);
            trailGo.transform.localPosition = new Vector3(-0.9f, 0.1f, 0f);
            _trail = trailGo.AddComponent<TrailRenderer>();
            _trail.time = 1.1f;
            _trail.minVertexDistance = 0.1f;
            _trail.widthCurve = new AnimationCurve(new Keyframe(0f, 0.18f * scale), new Keyframe(1f, 0f));
            _trail.colorGradient = new Gradient
            {
                colorKeys = new[] { new GradientColorKey(new Color(1f, 0.85f, 0.4f), 0f), new GradientColorKey(new Color(1f, 0.55f, 0.9f), 1f) },
                alphaKeys = new[] { new GradientAlphaKey(0.9f, 0f), new GradientAlphaKey(0f, 1f) },
            };
            Shader particle = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (particle != null)
            {
                var tm = new Material(particle) { hideFlags = HideFlags.DontSave };
                tm.SetFloat("_Surface", 1f);
                tm.SetFloat("_Blend", 2f); // additif
                tm.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                tm.SetFloat("_DstBlend", (float)BlendMode.One);
                tm.SetFloat("_ZWrite", 0f);
                tm.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                tm.renderQueue = (int)RenderQueue.Transparent;
                tm.SetColor("_BaseColor", new Color(2f, 1.7f, 1f, 1f));
                _trail.sharedMaterial = tm;
            }
            _trail.shadowCastingMode = ShadowCastingMode.Off;
        }

        private static void Rein(Transform parent, Vector3 a, Vector3 b, Material m)
        {
            Vector3 mid = (a + b) * 0.5f;
            Vector3 d = b - a;
            Transform r = Part(PrimitiveType.Cylinder, parent, mid, Vector3.zero, new Vector3(0.025f, d.magnitude * 0.5f, 0.025f), m);
            r.localRotation = Quaternion.FromToRotation(Vector3.up, d.normalized);
        }

        private static Material Mat(Shader sh, Color c, float smoothness, float metallic = 0f)
        {
            var m = new Material(sh) { hideFlags = HideFlags.DontSave };
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_Metallic", metallic);
            return m;
        }

        private static Transform Pivot(string name, Transform parent, Vector3 localPos)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            return go.transform;
        }

        private static Transform Part(PrimitiveType type, Transform parent, Vector3 pos, Vector3 euler, Vector3 size, Material m)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(euler);
            go.transform.localScale = size;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = ShadowCastingMode.Off;
            return go.transform;
        }
    }
}
