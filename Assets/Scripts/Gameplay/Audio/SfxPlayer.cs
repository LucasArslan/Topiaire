using UnityEngine;

namespace Topiaire.Gameplay
{
    /// <summary>
    /// Joue les bruitages (<see cref="SfxSynth"/>, synthétisés une fois au démarrage) sur une petite réserve
    /// d'AudioSource. Créé au premier son et conservé entre les scènes ; volume = <c>GameConfig.sfxVolume</c> ×
    /// réglage du joueur (<see cref="GameSettings.SfxVolume"/>). Hors Play mode, <see cref="Play"/> ne fait rien.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SfxPlayer : MonoBehaviour
    {
        private const int Voices = 10;
        private const float MinInterval = 0.03f;

        private static SfxPlayer _instance;

        private AudioClip[] _clips;
        private AudioSource[] _sources;
        private float[] _lastPlayed;
        private int _next;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => _instance = null;

        /// <summary>Joue un bruitage (hauteur et volume relatifs).</summary>
        public static void Play(SfxId id, float pitch = 1f, float volume = 1f)
        {
            if (!Application.isPlaying) return;
            if (_instance == null)
            {
                var go = new GameObject("SfxPlayer");
                DontDestroyOnLoad(go);
                _instance = go.AddComponent<SfxPlayer>();
            }
            _instance.PlayVoice(id, pitch, volume);
        }

        private void Awake()
        {
            if (_instance != null && _instance != this)
            {
                Destroy(gameObject);
                return;
            }
            _instance = this;
            Build();
        }

        private void OnDestroy()
        {
            if (_instance == this) _instance = null;
            if (_clips == null) return;
            foreach (AudioClip c in _clips)
                if (c != null) Destroy(c);
        }

        private void Build()
        {
            var ids = (SfxId[])System.Enum.GetValues(typeof(SfxId));
            _clips = new AudioClip[ids.Length];
            _lastPlayed = new float[ids.Length];
            foreach (SfxId id in ids)
            {
                float[] data = SfxSynth.Render(id);
                AudioClip clip = AudioClip.Create("Sfx_" + id, data.Length, 1, SfxSynth.SampleRate, false);
                clip.SetData(data, 0);
                _clips[(int)id] = clip;
                _lastPlayed[(int)id] = -1f;
            }
            _sources = new AudioSource[Voices];
            for (int i = 0; i < Voices; i++)
            {
                AudioSource src = gameObject.AddComponent<AudioSource>();
                src.playOnAwake = false;
                src.spatialBlend = 0f;
                src.ignoreListenerPause = true;
                _sources[i] = src;
            }
        }

        private void PlayVoice(SfxId id, float pitch, float volume)
        {
            if (_clips == null || _sources == null) Build();
            int index = (int)id;
            if (index < 0 || index >= _clips.Length) return;
            // Anti-mitraillage : le même son relancé dans la même trentaine de millisecondes est ignoré.
            float now = Time.unscaledTime;
            if (now - _lastPlayed[index] < MinInterval) return;
            _lastPlayed[index] = now;

            AudioSource src = FreeSource();
            src.clip = _clips[index];
            src.pitch = Mathf.Clamp(pitch, 0.25f, 3f);
            src.volume = Mathf.Clamp01(volume) * MasterVolume;
            src.Play();
        }

        /// <summary>Source libre ; sinon la plus ancienne (tourniquet).</summary>
        private AudioSource FreeSource()
        {
            for (int i = 0; i < _sources.Length; i++)
            {
                int k = (_next + i) % _sources.Length;
                if (_sources[k].isPlaying) continue;
                _next = (k + 1) % _sources.Length;
                return _sources[k];
            }
            AudioSource oldest = _sources[_next];
            _next = (_next + 1) % _sources.Length;
            return oldest;
        }

        private static float MasterVolume
        {
            get
            {
                GameSession s = GameSession.Current;
                float baseVolume = s != null && s.Config != null ? s.Config.sfxVolume : 0.8f;
                return baseVolume * GameSettings.SfxVolume;
            }
        }
    }
}
