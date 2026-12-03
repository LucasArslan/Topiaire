using UnityEngine;

namespace Topiaire.Gameplay
{
    /// <summary>
    /// Cosmonaute qui flotte à droite de l'écran titre. Placé dans l'image (et non dans le monde), il reste à droite
    /// quel que soit le format de l'écran. Il fait un tour sur lui-même quand on change sa combinaison.
    /// Purement visuel : affiché et masqué par l'interface.
    /// </summary>
    [DefaultExecutionOrder(100)]
    [DisallowMultipleComponent]
    public sealed class TitleAstronaut : MonoBehaviour
    {
        [SerializeField] private Transform model;
        [SerializeField] private Transform armLeft;
        [SerializeField] private Transform armRight;
        [SerializeField] private Transform legLeft;
        [SerializeField] private Transform legRight;

        [Header("Place dans l'image")]
        [Tooltip("Position à l'écran : (0, 0) en bas à gauche, (1, 1) en haut à droite.")]
        [SerializeField] private Vector2 viewport = new Vector2(0.84f, 0.57f);
        [SerializeField] [Min(1f)] private float distance = 12f;
        [SerializeField] [Min(0.1f)] private float size = 2.3f;

        [Header("Flottement")]
        [SerializeField] private float driftAmplitude = 0.16f;
        [SerializeField] private float driftSpeed = 0.7f;
        [SerializeField] private float yawAmplitude = 24f;
        [SerializeField] private float rollAmplitude = 8f;
        [SerializeField] private float baseRoll = -10f;
        [SerializeField] private float limbSwing = 10f;
        [Tooltip("Durée du tour sur lui-même au changement de combinaison (s).")]
        [SerializeField] [Min(0.1f)] private float spinSeconds = 0.9f;

        private Camera _camera;
        private float _spin = 1f;
        private Quaternion _armL, _armR, _legL, _legR;

        private void Awake()
        {
            _armL = armLeft.localRotation;
            _armR = armRight.localRotation;
            _legL = legLeft.localRotation;
            _legR = legRight.localRotation;
            SetVisible(false);
        }

        public bool IsVisible => model.gameObject.activeSelf;

        public void SetVisible(bool visible)
        {
            if (model.gameObject.activeSelf == visible) return;
            model.gameObject.SetActive(visible);
            _spin = 1f;
            if (visible) Pose();
        }

        /// <summary>Un tour sur lui-même, pour montrer la nouvelle combinaison.</summary>
        public void Spin() => _spin = 0f;

        private void LateUpdate()
        {
            if (!IsVisible) return;
            _spin = Mathf.MoveTowards(_spin, 1f, Time.unscaledDeltaTime / spinSeconds);
            Pose();
        }

        private void Pose()
        {
            if (_camera == null) _camera = Camera.main;
            if (_camera == null) return;

            float t = Time.unscaledTime * driftSpeed;
            Transform cam = _camera.transform;
            Vector3 drift = cam.right * (Mathf.Sin(t * 0.63f) * driftAmplitude * 0.6f) + cam.up * (Mathf.Sin(t) * driftAmplitude);
            transform.position = _camera.ViewportToWorldPoint(new Vector3(viewport.x, viewport.y, distance)) + drift;
            transform.localScale = Vector3.one * size;

            float turn = Mathf.SmoothStep(0f, 360f, _spin);
            transform.rotation = cam.rotation
                * Quaternion.Euler(Mathf.Sin(t * 0.77f) * 6f, Mathf.Sin(t * 0.52f) * yawAmplitude + turn,
                                   baseRoll + Mathf.Sin(t * 0.41f) * rollAmplitude);

            float s = Mathf.Sin(t * 1.3f) * limbSwing;
            armLeft.localRotation = _armL * Quaternion.Euler(s, 0f, -s * 0.6f);
            armRight.localRotation = _armR * Quaternion.Euler(-s * 0.8f, 0f, -s * 0.6f);
            legLeft.localRotation = _legL * Quaternion.Euler(s * 1.4f, 0f, 0f);
            legRight.localRotation = _legR * Quaternion.Euler(-s * 1.1f, 0f, 0f);
        }
    }
}
