using UnityEngine;

namespace Topiaire.Gameplay
{
    /// <summary>
    /// Pivot parent de la caméra principale : incline et décale doucement le point de vue en 3D selon la position du
    /// robot sur la planète (et respire lentement sur l'écran titre), révélant le biseau, les parois coupées, le
    /// parallaxe du feuillage et la couronne de feuilles 3D sans gêner <see cref="CameraShake"/> sur l'enfant.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CameraParallaxRig : MonoBehaviour
    {
        [SerializeField] private PlayerController player;
        [SerializeField] private DropshipIntro dropship;
        [SerializeField] private float maxYawDegrees = 5.2f;
        [SerializeField] private float maxPitchDegrees = 3.6f;
        [SerializeField] private float positionFollow = 0.22f;
        [SerializeField] private float smoothSpeed = 4.5f;

        private void Start()
        {
            if (player == null) player = FindAnyObjectByType<PlayerController>();
            if (dropship == null) dropship = FindAnyObjectByType<DropshipIntro>();
        }

        private void LateUpdate()
        {
            Vector3 targetPos = Vector3.zero;
            Quaternion targetRot = Quaternion.identity;

            GameSession session = GameSession.Current;
            if (session != null && session.IsInMenu)
            {
                float t = Time.unscaledTime * 0.55f;
                targetRot = Quaternion.Euler(Mathf.Sin(t * 0.8f) * 2.6f, Mathf.Cos(t) * 4.2f, 0f);
            }
            else if (dropship != null && dropship.IsDelivering)
            {
                Vector3 sp = dropship.ShipWorldPosition;
                Vector2 clamped = Vector2.ClampMagnitude(new Vector2(sp.x, sp.y) / 9f, 1f);
                targetPos = new Vector3(clamped.x * positionFollow * 3.2f, clamped.y * positionFollow * 2.4f, 0f);
                targetRot = Quaternion.Euler(-clamped.y * maxPitchDegrees, clamped.x * maxYawDegrees, 0f);
            }
            else if (player != null)
            {
                Vector3 p = player.transform.position;
                Vector2 clamped = Vector2.ClampMagnitude(new Vector2(p.x, p.y) / 6f, 1f);
                targetPos = new Vector3(clamped.x * positionFollow * 4f, clamped.y * positionFollow * 3f, 0f);
                targetRot = Quaternion.Euler(-clamped.y * maxPitchDegrees, clamped.x * maxYawDegrees, 0f);
            }

            float k = 1f - Mathf.Exp(-smoothSpeed * Time.unscaledDeltaTime);
            transform.localPosition = Vector3.Lerp(transform.localPosition, targetPos, k);
            transform.localRotation = Quaternion.Slerp(transform.localRotation, targetRot, k);
        }
    }
}
