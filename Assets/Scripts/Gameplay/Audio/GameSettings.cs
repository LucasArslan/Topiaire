using System;
using UnityEngine;

namespace Topiaire.Gameplay
{
    // Réglages du joueur (menu Options), conservés dans les PlayerPrefs : volumes de la musique et des bruitages
    // (multiplicateurs de 0 à 1 appliqués aux volumes de GameConfig), secousses de caméra, combinaison du cosmonaute.
    public static class GameSettings
    {
        // Volume de la musique et des bruitages tant que le joueur n'a rien réglé.
        public const float DefaultVolume = 0.25f;

        // " Level " : les réglages enregistrés avant le passage à 25 % (clés " Volume ") sont ignorés.
        private const string MusicKey = "Topiaire.MusicLevel";
        private const string SfxKey = "Topiaire.SfxLevel";
        private const string ShakeKey = "Topiaire.ScreenShake";

        private const string SuitKey = "Topiaire.Suit";

        private static bool _loaded;
        private static float _music = DefaultVolume;
        private static float _sfx = DefaultVolume;
        private static bool _shake = true;
        private static string _suit = "";

        // Un réglage a changé.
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

        // Identifiant de la combinaison choisie (SuitPalette) ; vide : celle par défaut.
        public static string SuitId
        {
            get { Load(); return _suit; }
            set
            {
                Load();
                _suit = value ?? "";
                PlayerPrefs.SetString(SuitKey, _suit);
                Changed?.Invoke();
            }
        }

        // Écrit les réglages sur le disque (à la fermeture du menu Options).
        public static void Save() => PlayerPrefs.Save();

        private static void Load()
        {
            if (_loaded) return;
            _loaded = true;
            _music = Mathf.Clamp01(PlayerPrefs.GetFloat(MusicKey, DefaultVolume));
            _sfx = Mathf.Clamp01(PlayerPrefs.GetFloat(SfxKey, DefaultVolume));
            _shake = PlayerPrefs.GetInt(ShakeKey, 1) != 0;
            _suit = PlayerPrefs.GetString(SuitKey, "");
        }
    }
}
