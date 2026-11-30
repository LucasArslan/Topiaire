using Topiaire.Core;
using Topiaire.Gameplay.Enemies;
using Topiaire.Rendering;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace Topiaire.Gameplay
{
    /// <summary>
    /// Séquence d'introduction de début de manche : une navette-serre 3D plonge depuis l'espace, se stabilise au-dessus
    /// du point d'ancrage initial, dépose le robot-jardinier dans un faisceau tracteur lumineux (le joueur récupère le
    /// contrôle dès que ses pieds touchent le buisson à 1,25 s, ou immédiatement s'il appuie sur Espace / A), puis la
    /// navette repart vers les étoiles.
    /// </summary>
    [DefaultExecutionOrder(60)]
    [DisallowMultipleComponent]
    public sealed class DropshipIntro : MonoBehaviour
    {
        public enum Phase { Idle, Swooping, Dropping, Departing, Done }

        [SerializeField] private Planet planet;
        [SerializeField] private PlayerController player;
        [SerializeField] private CameraShake cameraShake;

        [Header("Durées (s)")]
        [SerializeField] private float swoopDuration = 0.68f;
        [SerializeField] private float dropDuration = 0.57f;
        [SerializeField] private float departDuration = 0.70f;

        private Transform _shipRoot;
        private Transform _beamCone;
        private Transform _thrusterL, _thrusterR;
        private Light _beamLight;
        private Vector3 _playerBaseScale = Vector3.one;
        private bool _playerScaleCaptured;

        private Phase _phase = Phase.Idle;
        private float _phaseTime;
        private Vector3 _landWorld;
        private Vector3 _upWorld;
        private Vector3 _rightWorld;
        private Vector3 _hoverWorld;
        private Vector3 _entryWorld;
        private Vector3 _exitWorld;

        public Phase CurrentPhase => _phase;
        public bool IsDelivering => _phase == Phase.Swooping || _phase == Phase.Dropping;
        public Vector3 ShipWorldPosition => _shipRoot != null ? _shipRoot.position : Vector3.zero;

        private void Start()
        {
            if (planet == null) planet = FindAnyObjectByType<Planet>();
            if (player == null) player = FindAnyObjectByType<PlayerController>();
            if (cameraShake == null && Camera.main != null) cameraShake = Camera.main.GetComponent<CameraShake>();

            CachePlayerVisual();
            BuildShipIfNeeded();
            SetShipVisible(false);

            GameSession session = GameSession.Current;
            if (session != null && session.IsInMenu)
            {
                // Sur l'écran titre, le robot attend à bord de la navette jusqu'au clic sur Jouer.
                SetPlayerVisualVisible(false);
                return;
            }

            if (Application.isPlaying && planet != null && player != null)
                Begin();
        }

        private void CachePlayerVisual()
        {
            if (player == null || _playerScaleCaptured) return;
            _playerBaseScale = player.transform.localScale;
            _playerScaleCaptured = true;
        }

        /// <summary>Lance l'arrivée du vaisseau et la dépose du robot au point de départ du niveau.</summary>
        public void Begin()
        {
            if (planet == null || planet.Shape == null || player == null) return;
            CachePlayerVisual();
            BuildShipIfNeeded();

            Polygon contour = planet.Shape.Contour;
            Vector2d localSurface = ContourPath.PointAt(contour, player.StartArcLength, out int edge, out _);
            Vector2d localOutward = -PolygonUtils.InwardNormal(contour, edge);

            _landWorld = planet.transform.TransformPoint(PlanetMeshBuilder.ToVector2(localSurface));
            _upWorld = planet.transform.TransformDirection(PlanetMeshBuilder.ToVector2(localOutward)).normalized;
            if (_upWorld.sqrMagnitude < 1e-4f) _upWorld = Vector3.up;
            _rightWorld = new Vector3(_upWorld.y, -_upWorld.x, 0f).normalized;

            _hoverWorld = _landWorld + _upWorld * 2.75f + new Vector3(0f, 0f, -0.35f);
            _entryWorld = _hoverWorld - _rightWorld * 9.5f + _upWorld * 6.5f + new Vector3(0f, 0f, -7.0f);
            _exitWorld = _hoverWorld + _rightWorld * 10.5f + _upWorld * 7.5f + new Vector3(0f, 0f, 7.5f);

            player.Place(planet, player.StartArcLength);
            SetPlayerVisualVisible(false);
            SetShipVisible(true);
            SetBeamFactor(0f);

            _phase = Phase.Swooping;
            _phaseTime = 0f;
            GameSession.Current?.SetIntroPlaying(true);
            UpdateVisuals(0f);
        }

        /// <summary>Passe immédiatement à l'atterrissage (touche Espace / Entrée / A pendant la descente).</summary>
        public void SkipToTouchdown()
        {
            if (!IsDelivering) return;
            CompleteTouchdown(withEffects: false);
            _phase = Phase.Departing;
            _phaseTime = 0f;
            SetBeamFactor(0f);
        }

        private void Update()
        {
            if (_phase == Phase.Idle || _phase == Phase.Done) return;
            bool pastLaunchFrame = !(_phase == Phase.Swooping && _phaseTime < 0.08f);
            if (IsDelivering && pastLaunchFrame && WasSkipPressed())
            {
                SkipToTouchdown();
                return;
            }
            Step(Time.deltaTime);
        }

        /// <summary>Avance l'animation de <paramref name="dt"/> secondes (appelable directement en test unitaire).</summary>
        public void Step(float dt)
        {
            if (_phase == Phase.Idle || _phase == Phase.Done) return;
            _phaseTime += dt;

            switch (_phase)
            {
                case Phase.Swooping:
                {
                    float u = swoopDuration > 0f ? Mathf.Clamp01(_phaseTime / swoopDuration) : 1f;
                    UpdateVisuals(u);
                    if (_phaseTime >= swoopDuration)
                    {
                        _phase = Phase.Dropping;
                        _phaseTime = 0f;
                        SetPlayerVisualVisible(true);
                    }
                    break;
                }
                case Phase.Dropping:
                {
                    float u = dropDuration > 0f ? Mathf.Clamp01(_phaseTime / dropDuration) : 1f;
                    UpdateVisuals(u);
                    if (_phaseTime >= dropDuration)
                    {
                        CompleteTouchdown(withEffects: Application.isPlaying);
                        _phase = Phase.Departing;
                        _phaseTime = 0f;
                    }
                    break;
                }
                case Phase.Departing:
                {
                    float u = departDuration > 0f ? Mathf.Clamp01(_phaseTime / departDuration) : 1f;
                    UpdateVisuals(u);
                    if (_phaseTime >= departDuration)
                    {
                        _phase = Phase.Done;
                        SetShipVisible(false);
                    }
                    break;
                }
            }
        }

        private void CompleteTouchdown(bool withEffects)
        {
            SetBeamFactor(0f);
            SetPlayerVisualVisible(true);
            if (player != null) player.transform.localScale = _playerBaseScale;
            if (player != null && planet != null && planet.Shape != null)
                player.Place(planet, player.StartArcLength);

            GameSession.Current?.SetIntroPlaying(false);
            if (withEffects)
            {
                cameraShake?.Shake(0.06f, 0.11f);
                PopEffect.Spawn(_landWorld, new Color(0.55f, 0.92f, 0.35f, 1f), 6);
            }
        }

        private void UpdateVisuals(float u)
        {
            if (_shipRoot == null) return;

            if (_phase == Phase.Swooping)
            {
                // Courbe cubique freinée avec léger roulis d'approche puis cabré de freinage.
                float ease = 1f - Mathf.Pow(1f - u, 3f);
                Vector3 arcLift = _upWorld * (Mathf.Sin(u * Mathf.PI) * 1.6f);
                _shipRoot.position = Vector3.Lerp(_entryWorld, _hoverWorld, ease) + arcLift;

                float bankZ = Mathf.Lerp(26f, -8f, ease) * (1f - u * 0.65f);
                Quaternion baseRot = Quaternion.LookRotation(Vector3.forward, _upWorld);
                _shipRoot.rotation = baseRot * Quaternion.Euler(Mathf.Lerp(-18f, 0f, ease), 0f, bankZ);
                SetThrusterScale(Mathf.Lerp(1.35f, 0.85f, ease));
                SetBeamFactor(0f);
            }
            else if (_phase == Phase.Dropping)
            {
                float hoverBob = Mathf.Sin(_phaseTime * 10f) * 0.06f;
                _shipRoot.position = _hoverWorld + _upWorld * hoverBob;
                _shipRoot.rotation = Quaternion.LookRotation(Vector3.forward, _upWorld);
                SetThrusterScale(0.75f + 0.12f * Mathf.Sin(_phaseTime * 35f));

                // Faisceau tracteur : s'allume vite, maintient pendant la descente, s'éteint à l'impact.
                float beamAlpha = Mathf.Sin(Mathf.Clamp01(u) * Mathf.PI);
                SetBeamFactor(Mathf.Max(0.35f, beamAlpha));

                if (player != null)
                {
                    float dropEase = SmoothStep01(u);
                    Vector3 hatchPos = _shipRoot.position - _upWorld * 0.55f;
                    player.transform.position = Vector3.Lerp(hatchPos, _landWorld, dropEase);
                    player.transform.rotation = Quaternion.LookRotation(Vector3.forward, _upWorld);
                    player.transform.localScale = _playerBaseScale * Mathf.Lerp(0.42f, 1f, dropEase);
                }
            }
            else if (_phase == Phase.Departing)
            {
                float easeIn = u * u * (1.6f - 0.6f * u);
                Vector3 climb = _upWorld * (u * 1.4f);
                _shipRoot.position = Vector3.Lerp(_hoverWorld, _exitWorld, easeIn) + climb;
                Quaternion baseRot = Quaternion.LookRotation(Vector3.forward, _upWorld);
                _shipRoot.rotation = baseRot * Quaternion.Euler(-22f * u, 18f * u, -28f * u);
                SetThrusterScale(1.6f + 0.25f * Mathf.Sin(_phaseTime * 45f));
                SetBeamFactor(Mathf.Max(0f, 1f - u * 5f) * 0.4f);
            }
        }

        private static float SmoothStep01(float x)
        {
            x = Mathf.Clamp01(x);
            return x * x * (3f - 2f * x);
        }

        private static bool WasSkipPressed()
        {
            Keyboard kb = Keyboard.current;
            if (kb != null && (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame)) return true;
            Gamepad gp = Gamepad.current;
            return gp != null && gp.buttonSouth.wasPressedThisFrame;
        }

        private void SetPlayerVisualVisible(bool visible)
        {
            if (player == null) return;
            for (int i = 0; i < player.transform.childCount; i++)
                player.transform.GetChild(i).gameObject.SetActive(visible);
        }

        private void SetShipVisible(bool visible)
        {
            if (_shipRoot != null) _shipRoot.gameObject.SetActive(visible);
        }

        private void SetThrusterScale(float intensity)
        {
            Vector3 s = new Vector3(0.18f, 0.28f * intensity, 0.18f);
            if (_thrusterL != null) _thrusterL.localScale = s;
            if (_thrusterR != null) _thrusterR.localScale = s;
        }

        private void SetBeamFactor(float k)
        {
            if (_beamCone != null)
            {
                _beamCone.gameObject.SetActive(k > 0.01f);
                float w = 0.85f * Mathf.Clamp01(k + 0.35f);
                _beamCone.localScale = new Vector3(w, 1.35f, w);
            }
            if (_beamLight != null) _beamLight.intensity = k * 2.6f;
        }

        // ---------- Construction procédurale 3D de la navette-serre ----------

        private void BuildShipIfNeeded()
        {
            if (_shipRoot != null) return;
            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            Shader beamSh = Shader.Find("Topiaire/VertexLit3D") ?? unlit;
            if (lit == null) return;

            var hullMat = MakePbr(lit, new Color(0.92f, 0.94f, 0.88f, 1f), 0.25f, 0.78f, Color.black);
            var trimMat = MakePbr(lit, new Color(0.20f, 0.56f, 0.28f, 1f), 0.30f, 0.70f, Color.black);
            var brassMat = MakePbr(lit, new Color(0.92f, 0.70f, 0.24f, 1f), 0.82f, 0.75f, Color.black);
            var canopyMat = MakePbr(lit, new Color(0.45f, 0.92f, 1.0f, 1f), 0.10f, 0.92f, new Color(0.25f, 0.85f, 1.1f, 1f));
            var flameMat = new Material(unlit) { hideFlags = HideFlags.DontSave };
            flameMat.SetColor("_BaseColor", new Color(0.40f, 0.95f, 1.0f, 1f));
            flameMat.SetColor("_Color", new Color(0.40f, 0.95f, 1.0f, 1f));

            var shipGo = new GameObject("TopiaryDropship3D");
            shipGo.transform.SetParent(transform, false);
            _shipRoot = shipGo.transform;

            // Coque principale profilée + ceinture botanique verte + anneau d'écoutille en laiton.
            Part("HullBody", PrimitiveType.Sphere, _shipRoot, Vector3.zero, Quaternion.identity, new Vector3(1.55f, 0.78f, 1.15f), hullMat);
            Part("GreenBelt", PrimitiveType.Cylinder, _shipRoot, new Vector3(0f, -0.04f, 0f), Quaternion.identity, new Vector3(1.62f, 0.10f, 1.20f), trimMat);
            Part("BellyHatch", PrimitiveType.Cylinder, _shipRoot, new Vector3(0f, -0.34f, 0f), Quaternion.identity, new Vector3(0.76f, 0.08f, 0.76f), brassMat);

            // Dôme de serre vitré lumineux + antenne supérieure.
            Part("GlassCanopy", PrimitiveType.Sphere, _shipRoot, new Vector3(0f, 0.28f, -0.06f), Quaternion.identity, new Vector3(0.92f, 0.58f, 0.78f), canopyMat);
            Part("TopMast", PrimitiveType.Cylinder, _shipRoot, new Vector3(0f, 0.66f, -0.06f), Quaternion.identity, new Vector3(0.05f, 0.16f, 0.05f), brassMat);
            Part("MastBeacon", PrimitiveType.Sphere, _shipRoot, new Vector3(0f, 0.84f, -0.06f), Quaternion.identity, new Vector3(0.13f, 0.13f, 0.13f), flameMat);

            // Nacelles moteurs latérales + ailerons + cônes de poussée.
            Part("PodL", PrimitiveType.Capsule, _shipRoot, new Vector3(-0.86f, -0.06f, 0f), Quaternion.Euler(0f, 0f, 14f), new Vector3(0.32f, 0.36f, 0.32f), brassMat);
            Part("PodR", PrimitiveType.Capsule, _shipRoot, new Vector3(0.86f, -0.06f, 0f), Quaternion.Euler(0f, 0f, -14f), new Vector3(0.32f, 0.36f, 0.32f), brassMat);
            Part("WingL", PrimitiveType.Cube, _shipRoot, new Vector3(-0.68f, 0.02f, 0.05f), Quaternion.Euler(0f, 0f, -12f), new Vector3(0.45f, 0.07f, 0.42f), trimMat);
            Part("WingR", PrimitiveType.Cube, _shipRoot, new Vector3(0.68f, 0.02f, 0.05f), Quaternion.Euler(0f, 0f, 12f), new Vector3(0.45f, 0.07f, 0.42f), trimMat);

            _thrusterL = Part("ThrusterFlameL", PrimitiveType.Sphere, _shipRoot, new Vector3(-0.92f, -0.44f, 0f), Quaternion.identity, new Vector3(0.18f, 0.28f, 0.18f), flameMat, castShadow: false);
            _thrusterR = Part("ThrusterFlameR", PrimitiveType.Sphere, _shipRoot, new Vector3(0.92f, -0.44f, 0f), Quaternion.identity, new Vector3(0.18f, 0.28f, 0.18f), flameMat, castShadow: false);

            // Faisceau tracteur translucide sous l'écoutille + projecteur ponctuel éclairant le buisson.
            _beamCone = BuildTractorBeam(_shipRoot, beamSh);
            var lightGo = new GameObject("TractorBeamLight");
            lightGo.transform.SetParent(_shipRoot, false);
            lightGo.transform.localPosition = new Vector3(0f, -1.1f, -0.35f);
            _beamLight = lightGo.AddComponent<Light>();
            _beamLight.type = LightType.Point;
            _beamLight.color = new Color(0.55f, 0.98f, 0.85f, 1f);
            _beamLight.range = 5.5f;
            _beamLight.intensity = 0f;
            _beamLight.shadows = LightShadows.None;
        }

        private static Transform BuildTractorBeam(Transform parent, Shader shader)
        {
            var go = new GameObject("TractorBeam");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, -1.45f, 0f);

            var mesh = new Mesh { name = "TractorBeamCone", hideFlags = HideFlags.DontSave };
            const int segs = 18;
            var verts = new Vector3[(segs + 1) * 2];
            var norms = new Vector3[(segs + 1) * 2];
            var cols = new Color32[(segs + 1) * 2];
            var tris = new int[segs * 6];

            for (int i = 0; i <= segs; i++)
            {
                float a = i * Mathf.PI * 2f / segs;
                Vector3 dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                verts[2 * i] = dir * 0.28f + new Vector3(0f, 1.05f, 0f);
                verts[2 * i + 1] = dir * 0.68f + new Vector3(0f, -1.05f, 0f);
                norms[2 * i] = dir;
                norms[2 * i + 1] = dir;
                cols[2 * i] = new Color32(135, 250, 235, 130);
                cols[2 * i + 1] = new Color32(165, 255, 180, 12);
            }
            for (int i = 0; i < segs; i++)
            {
                int b0 = 2 * i, b1 = b0 + 2;
                int t = i * 6;
                tris[t] = b0; tris[t + 1] = b1; tris[t + 2] = b1 + 1;
                tris[t + 3] = b0; tris[t + 4] = b1 + 1; tris[t + 5] = b0 + 1;
            }
            mesh.vertices = verts;
            mesh.normals = norms;
            mesh.colors32 = cols;
            mesh.triangles = tris;
            mesh.RecalculateBounds();

            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = new Material(shader) { hideFlags = HideFlags.DontSave };
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return go.transform;
        }

        private static Material MakePbr(Shader lit, Color albedo, float metallic, float smoothness, Color emission)
        {
            var m = new Material(lit) { hideFlags = HideFlags.DontSave };
            m.SetColor("_BaseColor", albedo);
            m.SetFloat("_Metallic", metallic);
            m.SetFloat("_Smoothness", smoothness);
            if (emission.maxColorComponent > 0.01f)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", emission);
            }
            return m;
        }

        private static Transform Part(string partName, PrimitiveType type, Transform parent,
                                      Vector3 pos, Quaternion rot, Vector3 scale, Material mat, bool castShadow = true)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = partName;
            Collider col = go.GetComponent<Collider>();
            if (col != null)
            {
                if (Application.isPlaying) Destroy(col);
                else DestroyImmediate(col);
            }
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot;
            go.transform.localScale = scale;
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = castShadow ? ShadowCastingMode.On : ShadowCastingMode.Off;
            return go.transform;
        }
    }
}
