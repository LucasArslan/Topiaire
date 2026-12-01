using System;
using UnityEngine;

namespace Topiaire.Gameplay
{
    /// <summary>
    /// Réglages du joueur (menu Options), conservés dans les PlayerPrefs : volumes de la musique et des bruitages
    /// (multiplicateurs de 0 à 1 appliqués aux volumes de <c>GameConfig</c>), secousses de caméra.
    /// </summary>
    public static class GameSettings
    {
        private const string MusicKey = "Topiaire.MusicVolume";
        private const string SfxKey = "Topiaire.SfxVolume";
        private const string ShakeKey = "Topiaire.ScreenShake";

        private static bool _loaded;
        private static float _music = 1f;
        private static float _sfx = 1f;
        private static bool _shake = true;

        /// <summary>Un réglage a changé.</summary>
        public static event Action Changed;

        public static float MusicVolume
        {
            get { Load(); return _music; }
            set
            {
                Load();
                _music = Mathf.Clamp01(value);
                PlayerPrefs.SetFloat(MusicKey, _music);
                Changed?.Invoke();
            }
        }

        public static float SfxVolume
        {
            get { Load(); return _sfx; }
            set
            {
                Load();
                _sfx = Mathf.Clamp01(value);
                PlayerPrefs.SetFloat(SfxKey, _sfx);
                Changed?.Invoke();
            }
        }

        public static bool ScreenShake
        {
            get { Load(); return _shake; }
            set
            {
                Load();
                _shake = value;
                PlayerPrefs.SetInt(ShakeKey, value ? 1 : 0);
                Changed?.Invoke();
            }
        }

        /// <summary>Écrit les réglages sur le disque (à la fermeture du menu Options).</summary>
        public static void Save() => PlayerPrefs.Save();

        private static void Load()
        {
            if (_loaded) return;
            _loaded = true;
            _music = Mathf.Clamp01(PlayerPrefs.GetFloat(MusicKey, 1f));
            _sfx = Mathf.Clamp01(PlayerPrefs.GetFloat(SfxKey, 1f));
            _shake = PlayerPrefs.GetInt(ShakeKey, 1) != 0;
        }
    }
}
