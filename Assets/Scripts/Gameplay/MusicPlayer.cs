using Topiaire.Gameplay.Config;
using UnityEngine;

namespace Topiaire.Gameplay
{
    /// <summary>
    /// Musique de fond persistante (<c>DontDestroyOnLoad</c>) : joue en boucle en fondu d'entrée sans se couper lors
    /// des rechargements de scène (recommencer, passage au niveau suivant, retour au titre).
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(AudioSource))]
    public sealed class MusicPlayer : MonoBehaviour
    {
        private static MusicPlayer _instance;

        [SerializeField] private AudioClip musicClip;
        [SerializeField] private GameConfig config;
        [SerializeField] private float fadeInSeconds = 1.5f;

        private AudioSource _source;
        private float _fadeTimer;

        public AudioClip Clip => musicClip;

        private void Awake()
        {
            if (_instance != null && _instance != this)
            {
                Destroy(gameObject);
                return;
            }
            _instance = this;
            if (Application.isPlaying) DontDestroyOnLoad(gameObject);

            _source = GetComponent<AudioSource>();
            _source.playOnAwake = false;
            _source.loop = true;
            _source.spatialBlend = 0f;
            if (musicClip != null)
            {
                _source.clip = musicClip;
                _source.volume = fadeInSeconds > 0f ? 0f : TargetVolume;
                _source.Play();
            }
        }

        private void OnDestroy()
        {
            if (_instance == this) _instance = null;
        }

        private float TargetVolume => (config != null ? config.musicVolume : 0.45f) * GameSettings.MusicVolume;

        private void Update()
        {
            if (_source == null || !_source.isPlaying) return;
            float target = TargetVolume;
            // Légère atténuation quand le menu Pause est ouvert, pleine ambiance sinon.
            if (GameSession.Current != null && GameSession.Current.IsPaused) target *= 0.45f;

            if (_fadeTimer < fadeInSeconds && fadeInSeconds > 0f)
            {
                _fadeTimer += Time.unscaledDeltaTime;
                target *= Mathf.Clamp01(_fadeTimer / fadeInSeconds);
            }
            _source.volume = Mathf.MoveTowards(_source.volume, target, Time.unscaledDeltaTime * 0.8f);
        }
    }
}
