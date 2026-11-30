using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Topiaire.Gameplay
{
    /// <summary>
    /// Mini-astronaute 3D avec foreuse hélicoïdale : combinaison spatiale blanche à parements orange, grand casque à
    /// visière bombée, sac de survie dorsal (PLSS) à double propulseur pour le saut-fusée, jambes articulées à la
    /// marche et foreuse à vis sans fin 3D tenue à deux mains (inclinée au repos, pointée sous les pieds et vibrant à
    /// haute vitesse pendant le forage).
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    public sealed class Character3DVisuals : MonoBehaviour
    {
        [SerializeField] private PlayerController player;
        [SerializeField] private Material suitMaterial;
        [SerializeField] private Material accentMaterial;
        [SerializeField] private Material visorMaterial;
        [SerializeField] private Material metalMaterial;
        [SerializeField] private Material darkMaterial;
        [SerializeField] private Material flameMaterial;

        private Transform _rigRoot;
        private Transform _bodyPivot;
        private Transform _legLeft, _legRight;
        private Transform _drillRig;
        private Transform _drillBit;
        private Transform _flameLeft, _flameRight;
        private Light _suitLight;
        private Mesh _augerMesh;

        private double _prevArc;
        private float _walkPhase;
        private float _facingYaw; // −1 marche à gauche, +1 marche à droite, 0 face caméra

        private void OnEnable()
        {
            if (player == null) player = GetComponent<PlayerController>();
            EnsureBuilt();
        }

        private void Awake()
        {
            if (player == null) player = GetComponent<PlayerController>();
            EnsureBuilt();
        }

        private void Start()
        {
            if (player == null) player = GetComponent<PlayerController>();
            EnsureBuilt();
            if (player != null) _prevArc = player.ArcLength;
        }

        private void OnDestroy()
        {
            if (_augerMesh != null)
            {
                if (Application.isPlaying) Destroy(_augerMesh);
                else DestroyImmediate(_augerMesh);
            }
        }

        public void RebuildAstronaut()
        {
            // Nettoie les anciens enfants greybox ("Visual", "Cube", ou un précédent "AstronautRig").
            for (int i = transform.childCount - 1; i >= 0; i--)
            {
                GameObject child = transform.GetChild(i).gameObject;
                if (Application.isPlaying) Destroy(child);
                else DestroyImmediate(child);
            }
            _rigRoot = null;
            EnsureBuilt();
        }

        private void EnsureBuilt()
        {
            if (_rigRoot != null) return;
            Transform existing = transform.Find("AstronautRig");
            if (existing != null)
            {
                BindExisting(existing);
                if (_drillBit != null && _drillBit.GetComponent<MeshFilter>().sharedMesh == null)
                    _drillBit.GetComponent<MeshFilter>().sharedMesh = GetOrCreateAugerMesh();
                return;
            }

            EnsureFallbackMaterials();

            var rootGo = new GameObject("AstronautRig");
            rootGo.transform.SetParent(transform, false);
            rootGo.transform.localPosition = new Vector3(0f, 0f, -0.32f);
            _rigRoot = rootGo.transform;

            var bodyGo = new GameObject("BodyPivot");
            bodyGo.transform.SetParent(_rigRoot, false);
            _bodyPivot = bodyGo.transform;

            // 1. Jambes & bottes spatiales articulées autour des hanches (y = 0.24).
            _legLeft = CreatePivot("LegL", _bodyPivot, new Vector3(-0.12f, 0.24f, 0f));
            Part("ThighL", PrimitiveType.Capsule, _legLeft, new Vector3(0f, -0.09f, 0f), Quaternion.identity, new Vector3(0.13f, 0.10f, 0.13f), suitMaterial);
            Part("BootL", PrimitiveType.Capsule, _legLeft, new Vector3(0f, -0.19f, -0.03f), Quaternion.Euler(90f, 0f, 0f), new Vector3(0.14f, 0.10f, 0.13f), darkMaterial);

            _legRight = CreatePivot("LegR", _bodyPivot, new Vector3(0.12f, 0.24f, 0f));
            Part("ThighR", PrimitiveType.Capsule, _legRight, new Vector3(0f, -0.09f, 0f), Quaternion.identity, new Vector3(0.13f, 0.10f, 0.13f), suitMaterial);
            Part("BootR", PrimitiveType.Capsule, _legRight, new Vector3(0f, -0.19f, -0.03f), Quaternion.Euler(90f, 0f, 0f), new Vector3(0.14f, 0.10f, 0.13f), darkMaterial);

            // 2. Combinaison gonflée (torse + ceinture orange + collerette de casque).
            Part("Torso", PrimitiveType.Capsule, _bodyPivot, new Vector3(0f, 0.42f, 0f), Quaternion.identity, new Vector3(0.36f, 0.23f, 0.30f), suitMaterial);
            Part("Belt", PrimitiveType.Cylinder, _bodyPivot, new Vector3(0f, 0.28f, 0f), Quaternion.identity, new Vector3(0.37f, 0.035f, 0.31f), accentMaterial);
            Part("ChestPatch", PrimitiveType.Cube, _bodyPivot, new Vector3(0f, 0.45f, -0.14f), Quaternion.identity, new Vector3(0.15f, 0.10f, 0.05f), accentMaterial);
            Part("NeckRing", PrimitiveType.Cylinder, _bodyPivot, new Vector3(0f, 0.58f, 0f), Quaternion.identity, new Vector3(0.32f, 0.03f, 0.32f), metalMaterial);

            // 3. Grand casque bulle d'astronaute + visière bombée réfléchissante + oreillettes + antenne.
            Part("Helmet", PrimitiveType.Sphere, _bodyPivot, new Vector3(0f, 0.78f, 0f), Quaternion.identity, new Vector3(0.46f, 0.44f, 0.45f), suitMaterial);
            Part("Visor", PrimitiveType.Sphere, _bodyPivot, new Vector3(0f, 0.78f, -0.08f), Quaternion.Euler(8f, 0f, 0f), new Vector3(0.38f, 0.30f, 0.34f), visorMaterial);
            Part("EarL", PrimitiveType.Cylinder, _bodyPivot, new Vector3(-0.23f, 0.78f, 0f), Quaternion.Euler(0f, 0f, 90f), new Vector3(0.11f, 0.03f, 0.11f), accentMaterial);
            Part("EarR", PrimitiveType.Cylinder, _bodyPivot, new Vector3(0.23f, 0.78f, 0f), Quaternion.Euler(0f, 0f, 90f), new Vector3(0.11f, 0.03f, 0.11f), accentMaterial);
            Part("AntennaMast", PrimitiveType.Cylinder, _bodyPivot, new Vector3(0.14f, 1.03f, 0.03f), Quaternion.Euler(0f, 0f, -12f), new Vector3(0.025f, 0.09f, 0.025f), metalMaterial);
            Part("AntennaTip", PrimitiveType.Sphere, _bodyPivot, new Vector3(0.16f, 1.13f, 0.03f), Quaternion.identity, new Vector3(0.065f, 0.065f, 0.065f), flameMaterial, castShadow: false);

            // 4. Sac à dos de survie (PLSS) + bonbonnes d'oxygène + tuyères de saut-fusée.
            Part("Backpack", PrimitiveType.Cube, _bodyPivot, new Vector3(0f, 0.46f, 0.19f), Quaternion.identity, new Vector3(0.30f, 0.34f, 0.16f), suitMaterial);
            Part("OxyTankL", PrimitiveType.Capsule, _bodyPivot, new Vector3(-0.10f, 0.47f, 0.25f), Quaternion.identity, new Vector3(0.10f, 0.17f, 0.10f), accentMaterial);
            Part("OxyTankR", PrimitiveType.Capsule, _bodyPivot, new Vector3(0.10f, 0.47f, 0.25f), Quaternion.identity, new Vector3(0.10f, 0.17f, 0.10f), accentMaterial);
            Part("NozzleL", PrimitiveType.Cylinder, _bodyPivot, new Vector3(-0.11f, 0.26f, 0.22f), Quaternion.identity, new Vector3(0.09f, 0.05f, 0.09f), darkMaterial);
            Part("NozzleR", PrimitiveType.Cylinder, _bodyPivot, new Vector3(0.11f, 0.26f, 0.22f), Quaternion.identity, new Vector3(0.09f, 0.05f, 0.09f), darkMaterial);

            _flameLeft = Part("JetFlameL", PrimitiveType.Sphere, _bodyPivot, new Vector3(-0.11f, 0.08f, 0.22f), Quaternion.identity, Vector3.zero, flameMaterial, castShadow: false);
            _flameRight = Part("JetFlameR", PrimitiveType.Sphere, _bodyPivot, new Vector3(0.11f, 0.08f, 0.22f), Quaternion.identity, Vector3.zero, flameMaterial, castShadow: false);

            // 5. Bras gantés + Foreuse hélicoïdale 3D tenue devant l'astronaute.
            _drillRig = CreatePivot("DrillRig", _bodyPivot, new Vector3(0f, 0.44f, -0.18f));
            // Bras gauche et droit reliés aux poignées de la foreuse.
            Part("ArmL", PrimitiveType.Capsule, _drillRig, new Vector3(-0.19f, 0.04f, 0.06f), Quaternion.Euler(32f, 0f, -26f), new Vector3(0.11f, 0.13f, 0.11f), suitMaterial);
            Part("ArmR", PrimitiveType.Capsule, _drillRig, new Vector3(0.19f, 0.04f, 0.06f), Quaternion.Euler(32f, 0f, 26f), new Vector3(0.11f, 0.13f, 0.11f), suitMaterial);
            Part("GloveL", PrimitiveType.Sphere, _drillRig, new Vector3(-0.14f, -0.04f, -0.03f), Quaternion.identity, new Vector3(0.12f, 0.11f, 0.12f), darkMaterial);
            Part("GloveR", PrimitiveType.Sphere, _drillRig, new Vector3(0.14f, -0.04f, -0.03f), Quaternion.identity, new Vector3(0.12f, 0.11f, 0.12f), darkMaterial);

            // Corps moteur de la foreuse + guidon transversal + mèche hélicoïdale 3D rotative.
            Part("HandleBar", PrimitiveType.Cylinder, _drillRig, new Vector3(0f, -0.04f, -0.03f), Quaternion.Euler(0f, 0f, 90f), new Vector3(0.045f, 0.18f, 0.045f), darkMaterial);
            Part("DrillMotor", PrimitiveType.Cylinder, _drillRig, new Vector3(0f, -0.11f, -0.04f), Quaternion.identity, new Vector3(0.20f, 0.10f, 0.20f), accentMaterial);
            Part("DrillChuck", PrimitiveType.Cylinder, _drillRig, new Vector3(0f, -0.21f, -0.04f), Quaternion.identity, new Vector3(0.23f, 0.03f, 0.23f), darkMaterial);

            var bitGo = new GameObject("DrillBit3D");
            bitGo.transform.SetParent(_drillRig, false);
            bitGo.transform.localPosition = new Vector3(0f, -0.23f, -0.04f);
            bitGo.AddComponent<MeshFilter>().sharedMesh = GetOrCreateAugerMesh();
            var bitMr = bitGo.AddComponent<MeshRenderer>();
            bitMr.sharedMaterial = metalMaterial;
            bitMr.shadowCastingMode = ShadowCastingMode.On;
            _drillBit = bitGo.transform;

            // Éclairage doux de la lampe frontale / visière sur le feuillage proche (sans surexposer la combinaison).
            var lightGo = new GameObject("SuitHeadlamp");
            lightGo.transform.SetParent(_bodyPivot, false);
            lightGo.transform.localPosition = new Vector3(0f, 0.65f, -0.55f);
            _suitLight = lightGo.AddComponent<Light>();
            _suitLight.type = LightType.Point;
            _suitLight.color = new Color(0.75f, 0.94f, 1f, 1f);
            _suitLight.range = 2.4f;
            _suitLight.intensity = 0.42f;
            _suitLight.shadows = LightShadows.None;
        }

        private void BindExisting(Transform rig)
        {
            _rigRoot = rig;
            _bodyPivot = rig.Find("BodyPivot");
            if (_bodyPivot == null) return;
            _legLeft = _bodyPivot.Find("LegL");
            _legRight = _bodyPivot.Find("LegR");
            _drillRig = _bodyPivot.Find("DrillRig");
            _drillBit = _drillRig != null ? _drillRig.Find("DrillBit3D") : null;
            _flameLeft = _bodyPivot.Find("JetFlameL");
            _flameRight = _bodyPivot.Find("JetFlameR");
            Transform hl = _bodyPivot.Find("SuitHeadlamp");
            _suitLight = hl != null ? hl.GetComponent<Light>() : null;
        }

        private void EnsureFallbackMaterials()
        {
            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? lit;
            if (lit == null) return;

            if (suitMaterial == null) suitMaterial = MakeRuntimeMat(lit, new Color(0.94f, 0.96f, 0.98f, 1f), 0.08f, 0.58f, Color.black);
            if (accentMaterial == null) accentMaterial = MakeRuntimeMat(lit, new Color(0.94f, 0.42f, 0.14f, 1f), 0.15f, 0.62f, Color.black);
            if (visorMaterial == null) visorMaterial = MakeRuntimeMat(lit, new Color(0.14f, 0.72f, 0.92f, 1f), 0.65f, 0.92f, new Color(0.06f, 0.28f, 0.42f, 1f));
            if (metalMaterial == null) metalMaterial = MakeRuntimeMat(lit, new Color(0.76f, 0.80f, 0.86f, 1f), 0.85f, 0.76f, Color.black);
            if (darkMaterial == null) darkMaterial = MakeRuntimeMat(lit, new Color(0.16f, 0.19f, 0.24f, 1f), 0.25f, 0.48f, Color.black);
            if (flameMaterial == null)
            {
                flameMaterial = new Material(unlit) { hideFlags = HideFlags.DontSave };
                flameMaterial.SetColor("_BaseColor", new Color(0.35f, 0.92f, 1.0f, 1f));
            }
        }

        private static Material MakeRuntimeMat(Shader sh, Color col, float metallic, float smoothness, Color emission)
        {
            var m = new Material(sh) { hideFlags = HideFlags.DontSave };
            m.SetColor("_BaseColor", col);
            m.SetFloat("_Metallic", metallic);
            m.SetFloat("_Smoothness", smoothness);
            if (emission.maxColorComponent > 0.01f)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", emission);
            }
            return m;
        }

        private Mesh GetOrCreateAugerMesh()
        {
            if (_augerMesh != null) return _augerMesh;
            _augerMesh = BuildSpiralDrillMesh();
            return _augerMesh;
        }

        /// <summary>Mèche de foreuse conique 3D à double filet hélicoïdal (de y = 0 vers la pointe y = −0,36).</summary>
        private static Mesh BuildSpiralDrillMesh()
        {
            const int rings = 14;
            const int segs = 20;
            const float length = 0.36f;
            const float baseRadius = 0.135f;

            var verts = new List<Vector3>((rings + 1) * segs + 1);
            var tris = new List<int>(rings * segs * 6 + segs * 3);

            for (int r = 0; r <= rings; r++)
            {
                float v = (float)r / rings;
                float y = -v * length;
                float taper = Mathf.Pow(1f - v, 0.72f);
                for (int s = 0; s < segs; s++)
                {
                    float a = s * Mathf.PI * 2f / segs;
                    // Double filet hélicoïdal en relief pour qu'on voie clairement la vis tourner !
                    float flute = 0.74f + 0.26f * Mathf.Sin(2f * a + v * Mathf.PI * 7f);
                    float rad = Mathf.Max(0.008f, baseRadius * taper * flute);
                    verts.Add(new Vector3(Mathf.Cos(a) * rad, y, Mathf.Sin(a) * rad));
                }
            }

            for (int r = 0; r < rings; r++)
            {
                int r0 = r * segs, r1 = (r + 1) * segs;
                for (int s = 0; s < segs; s++)
                {
                    int sn = (s + 1) % segs;
                    tris.Add(r0 + s); tris.Add(r1 + s); tris.Add(r1 + sn);
                    tris.Add(r0 + s); tris.Add(r1 + sn); tris.Add(r0 + sn);
                }
            }

            // Couvercle supérieur à y = 0.
            int topCenter = verts.Count;
            verts.Add(Vector3.zero);
            for (int s = 0; s < segs; s++)
            {
                int sn = (s + 1) % segs;
                tris.Add(topCenter); tris.Add(sn); tris.Add(s);
            }

            var mesh = new Mesh { name = "HelicalAugerDrill3D", hideFlags = HideFlags.DontSave };
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Transform CreatePivot(string pivotName, Transform parent, Vector3 localPos)
        {
            var go = new GameObject(pivotName);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            return go.transform;
        }

        private static Transform Part(string partName, PrimitiveType type, Transform parent,
                                      Vector3 localPos, Quaternion localRot, Vector3 localScale,
                                      Material mat, bool castShadow = true)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = partName;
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
            mr.receiveShadows = true;
            return go.transform;
        }

        private void LateUpdate()
        {
            if (!Application.isPlaying) return;
            if (player == null || _bodyPivot == null) return;

            bool drilling = player.IsDrilling;
            bool jumping = player.IsJumping;
            bool planReady = player.CurrentPlan != null && player.CurrentPlan.IsAccepted;

            // 1. Rotation de la mèche hélicoïdale + posture de la foreuse.
            if (_drillBit != null)
            {
                float rpm = drilling ? 1800f : planReady ? 520f : 110f;
                _drillBit.Rotate(0f, rpm * Time.deltaTime, 0f, Space.Self);
            }
            if (_drillRig != null)
            {
                Quaternion targetRigRot = drilling
                    ? Quaternion.Euler(0f, 0f, 0f)
                    : Quaternion.Euler(-16f, 0f, 0f);
                Vector3 vib = drilling ? (Vector3)(Random.insideUnitCircle * 0.018f) : Vector3.zero;
                _drillRig.localPosition = new Vector3(0f, 0.44f, -0.18f) + vib;
                _drillRig.localRotation = Quaternion.Slerp(_drillRig.localRotation, targetRigRot, 14f * Time.deltaTime);
            }

            // 2. Flammes des tuyères du sac dorsal pendant le saut-fusée.
            if (_flameLeft != null && _flameRight != null)
            {
                float flicker = jumping ? 0.14f + 0.05f * Mathf.Sin(Time.time * 48f) : 0f;
                Vector3 flameScale = jumping ? new Vector3(0.10f, flicker * 2.4f, 0.10f) : Vector3.zero;
                _flameLeft.localScale = flameScale;
                _flameRight.localScale = flameScale;
                if (_suitLight != null) _suitLight.intensity = jumping ? 1.1f : 0.42f;
            }

            // 3. Marche : foulée alternée des bottes, léger rebond et orientation 3/4 vers la direction de marche.
            double signedDelta = player.ArcLength - _prevArc;
            _prevArc = player.ArcLength;
            double absDelta = System.Math.Abs(signedDelta);

            if (absDelta > 1e-4 && absDelta < 1.0 && !jumping && !drilling)
            {
                _walkPhase += (float)absDelta * 11f;
                // Droite = s décroissante (signedDelta < 0).
                float dirSign = signedDelta < 0 ? 1f : -1f;
                _facingYaw = Mathf.Lerp(_facingYaw, dirSign * 26f, 10f * Time.deltaTime);

                float stride = Mathf.Sin(_walkPhase) * 34f;
                if (_legLeft != null) _legLeft.localRotation = Quaternion.Euler(stride, 0f, 0f);
                if (_legRight != null) _legRight.localRotation = Quaternion.Euler(-stride, 0f, 0f);

                float bob = Mathf.Abs(Mathf.Cos(_walkPhase)) * 0.055f;
                float tiltZ = -dirSign * 6f + Mathf.Sin(_walkPhase) * 3.5f;
                _bodyPivot.localPosition = new Vector3(0f, bob, 0f);
                _bodyPivot.localRotation = Quaternion.Euler(0f, _facingYaw, tiltZ);
            }
            else
            {
                _facingYaw = Mathf.Lerp(_facingYaw, 0f, 8f * Time.deltaTime);
                float jumpPose = jumping ? 22f : 0f;
                if (_legLeft != null) _legLeft.localRotation = Quaternion.Slerp(_legLeft.localRotation, Quaternion.Euler(jumpPose, 0f, 0f), 12f * Time.deltaTime);
                if (_legRight != null) _legRight.localRotation = Quaternion.Slerp(_legRight.localRotation, Quaternion.Euler(-jumpPose * 0.6f, 0f, 0f), 12f * Time.deltaTime);
                _bodyPivot.localPosition = Vector3.Lerp(_bodyPivot.localPosition, Vector3.zero, 12f * Time.deltaTime);
                _bodyPivot.localRotation = Quaternion.Slerp(_bodyPivot.localRotation, Quaternion.Euler(0f, _facingYaw, 0f), 12f * Time.deltaTime);
            }
        }
    }
}
