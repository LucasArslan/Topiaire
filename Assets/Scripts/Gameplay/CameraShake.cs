using UnityEngine;

namespace Topiaire.Gameplay
{
    // Secousse de caméra (impact de fin de forage) : décalage aléatoire dans le plan, amplitude décroissante
    // linéairement jusqu'à zéro, puis retour exact à la position de repos.
    [DisallowMultipleComponent]
    public sealed class CameraShake : MonoBehaviour
    {
        private Vector3 _rest;
        private float _amplitude, _duration, _time;
        private bool _active;

        public bool IsShaking => _active;

        // Lance (ou relance, si plus forte) une secousse.
        public void Shake(float amplitude, float duration)
        {
            if (amplitude <= 0f || duration <= 0f || !GameSettings.ScreenShake) return;
            if (_active)
            {
                float remaining = _amplitude * (1f - _time / _duration);
                if (remaining > amplitude) return;
            }
            else _rest = transform.localPosition;
            _amplitude = amplitude;
            _duration = duration;
            _time = 0f;
            _active = true;
        }

        private void LateUpdate()
        {
            if (!_active) return;
            _time += Time.deltaTime;
            if (_time >= _duration)
            {
                Stop();
                return;
            }
            float a = _amplitude * (1f - _time / _duration);
            Vector2 offset = Random.insideUnitCircle * a;
            transform.localPosition = _rest + new Vector3(offset.x, offset.y, 0f);
        }

        private void OnDisable() => Stop();

        private void Stop()
        {
            if (!_active) return;
            transform.localPosition = _rest;
            _active = false;
        }
    }
}
