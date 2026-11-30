using UnityEngine;

namespace Topiaire.Gameplay
{
    /// <summary>
    /// Enrichissement procédural 3D du robot-jardinier : foreuse conique rotative sous le châssis, réacteurs dorsaux
    /// avec flamme lumineuse pendant le saut-fusée, antenne lumineuse et dandinage 3D à la marche.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class Character3DVisuals : MonoBehaviour
    {
        [SerializeField] private PlayerController player;

        private Transform _visualRoot;
        private Transform _drillCone;
        private Transform _flameLeft, _flameRight;
        private Light _visorGlow;
        private double _prevArc;
        private float _walkPhase;

        private void Start()
        {
            if (player == null) player = GetComponent<PlayerController>();
            _visualRoot = transform.Find("Visual");
            if (_visualRoot == null) return;

            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit");
            if (lit == null) return;

            var metalMat = new Material(lit) { hideFlags = HideFlags.DontSave };
            metalMat.SetColor("_BaseColor", new Color(0.78f, 0.82f, 0.88f, 1f));
            metalMat.SetFloat("_Metallic", 0.85f);
            metalMat.SetFloat("_Smoothness", 0.72f);

            var brassMat = new Material(lit) { hideFlags = HideFlags.DontSave };
            brassMat.SetColor("_BaseColor", new Color(0.92f, 0.68f, 0.24f, 1f));
            brassMat.SetFloat("_Metallic", 0.78f);
            brassMat.SetFloat("_Smoothness", 0.68f);

            var flameMat = new Material(unlit != null ? unlit : lit) { hideFlags = HideFlags.DontSave };
            flameMat.SetColor("_BaseColor", new Color(0.35f, 0.92f, 1.0f, 1f));

            // Foreuse rotative sous les pieds (orientée vers l'intérieur de la planète).
            _drillCone = CreatePart("DrillBit3D", PrimitiveType.Cylinder, _visualRoot,
                                    new Vector3(0f, 0.06f, -0.3f), new Vector3(0.18f, 0.14f, 0.18f), metalMat);
            CreatePart("DrillCollar3D", PrimitiveType.Cylinder, _visualRoot,
                       new Vector3(0f, 0.16f, -0.3f), new Vector3(0.28f, 0.04f, 0.28f), brassMat);

            // Antenne dorée + perle lumineuse sur la tête.
            CreatePart("AntennaStem", PrimitiveType.Cylinder, _visualRoot,
                       new Vector3(0f, 0.70f, -0.3f), new Vector3(0.035f, 0.12f, 0.035f), brassMat);
            CreatePart("AntennaBulb", PrimitiveType.Sphere, _visualRoot,
                       new Vector3(0f, 0.84f, -0.3f), new Vector3(0.10f, 0.10f, 0.10f), flameMat);

            // Deux propulseurs dorsaux + flammes de saut-fusée.
            CreatePart("JetPodL", PrimitiveType.Cylinder, _visualRoot,
                       new Vector3(-0.22f, 0.34f, -0.10f), new Vector3(0.11f, 0.14f, 0.11f), metalMat);
            CreatePart("JetPodR", PrimitiveType.Cylinder, _visualRoot,
                       new Vector3(0.22f, 0.34f, -0.10f), new Vector3(0.11f, 0.14f, 0.11f), metalMat);

            _flameLeft = CreatePart("JetFlameL", PrimitiveType.Sphere, _visualRoot,
                                    new Vector3(-0.22f, 0.10f, -0.10f), Vector3.zero, flameMat);
            _flameRight = CreatePart("JetFlameR", PrimitiveType.Sphere, _visualRoot,
                                     new Vector3(0.22f, 0.10f, -0.10f), Vector3.zero, flameMat);

            // Petite lumière ponctuelle douce émise par le robot sur le feuillage 3D sous ses pieds.
            var lightGo = new GameObject("RobotKeyLight");
            lightGo.transform.SetParent(_visualRoot, false);
            lightGo.transform.localPosition = new Vector3(0f, 0.55f, -0.75f);
            _visorGlow = lightGo.AddComponent<Light>();
            _visorGlow.type = LightType.Point;
            _visorGlow.color = new Color(0.55f, 0.92f, 1f, 1f);
            _visorGlow.range = 2.8f;
            _visorGlow.intensity = 0.85f;
            _visorGlow.shadows = LightShadows.None;

            if (player != null) _prevArc = player.ArcLength;
        }

        private static Transform CreatePart(string partName, PrimitiveType type, Transform parent,
                                            Vector3 localPos, Vector3 localScale, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = partName;
            Collider c = go.GetComponent<Collider>();
            if (c != null) Destroy(c);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            return go.transform;
        }

        private void LateUpdate()
        {
            if (player == null || _visualRoot == null) return;

            // Rotation rapide de la foreuse quand l'aperçu est accepté ou pendant le forage.
            if (_drillCone != null)
            {
                bool ready = player.IsDrilling || (player.CurrentPlan != null && player.CurrentPlan.IsAccepted);
                float spinSpeed = player.IsDrilling ? 1440f : ready ? 420f : 90f;
                _drillCone.Rotate(0f, spinSpeed * Time.deltaTime, 0f, Space.Self);
            }

            // Flammes des propulseurs pendant le saut-fusée.
            bool jumping = player.IsJumping;
            if (_flameLeft != null && _flameRight != null)
            {
                float flicker = jumping ? 0.16f + 0.05f * Mathf.Sin(Time.time * 45f) : 0f;
                Vector3 flameScale = jumping ? new Vector3(0.11f, flicker * 2.2f, 0.11f) : Vector3.zero;
                _flameLeft.localScale = flameScale;
                _flameRight.localScale = flameScale;
                if (_visorGlow != null) _visorGlow.intensity = jumping ? 1.8f : 0.85f;
            }

            // Petit rebond 3D quand le robot marche sur le contour.
            double delta = System.Math.Abs(player.ArcLength - _prevArc);
            _prevArc = player.ArcLength;
            if (delta > 1e-4 && delta < 1.0 && !jumping && !player.IsDrilling)
            {
                _walkPhase += (float)delta * 9f;
                float bob = Mathf.Abs(Mathf.Sin(_walkPhase)) * 0.06f;
                float sway = Mathf.Sin(_walkPhase) * 6f;
                _visualRoot.localPosition = new Vector3(0f, bob, 0f);
                _visualRoot.localRotation = Quaternion.Euler(0f, 0f, sway);
            }
            else
            {
                _visualRoot.localPosition = Vector3.Lerp(_visualRoot.localPosition, Vector3.zero, 12f * Time.deltaTime);
                _visualRoot.localRotation = Quaternion.Slerp(_visualRoot.localRotation, Quaternion.identity, 12f * Time.deltaTime);
            }
        }
    }
}
