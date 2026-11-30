using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Topiaire.Gameplay
{
    [Serializable]
    public sealed class LevelSaveEntry
    {
        public string levelId;
        public int stars;
        public float bestScore;
    }

    [Serializable]
    public sealed class PlayerProgressData
    {
        public List<string> unlockedLevelIds = new List<string>();
        public List<LevelSaveEntry> completedLevels = new List<LevelSaveEntry>();
    }

    /// <summary>
    /// Progression du joueur en mémoire : niveaux débloqués, meilleures étoiles (1..3) et meilleur score par niveau.
    /// Le niveau "1-1" est toujours débloqué par défaut.
    /// </summary>
    public sealed class PlayerProgress
    {
        public const string FirstLevelId = "1-1";
        private readonly PlayerProgressData _data;

        public PlayerProgress(PlayerProgressData data = null)
        {
            _data = data ?? new PlayerProgressData();
            _data.unlockedLevelIds ??= new List<string>();
            _data.completedLevels ??= new List<LevelSaveEntry>();
            EnsureUnlocked(FirstLevelId);
        }

        internal PlayerProgressData Data => _data;

        public bool IsUnlocked(string levelId)
        {
            if (string.IsNullOrEmpty(levelId)) return false;
            if (levelId == FirstLevelId) return true;
            return _data.unlockedLevelIds.Contains(levelId);
        }

        public void EnsureUnlocked(string levelId)
        {
            if (string.IsNullOrEmpty(levelId)) return;
            if (!_data.unlockedLevelIds.Contains(levelId)) _data.unlockedLevelIds.Add(levelId);
        }

        public int GetStars(string levelId)
        {
            LevelSaveEntry e = Find(levelId);
            return e != null ? e.stars : 0;
        }

        public float GetBestScore(string levelId)
        {
            LevelSaveEntry e = Find(levelId);
            return e != null ? e.bestScore : 0f;
        }

        public int TotalStars
        {
            get
            {
                int sum = 0;
                foreach (LevelSaveEntry e in _data.completedLevels) sum += Mathf.Clamp(e.stars, 0, 3);
                return sum;
            }
        }

        public void RecordVictory(string levelId, int stars, float score, string nextLevelId = null)
        {
            if (string.IsNullOrEmpty(levelId)) return;
            EnsureUnlocked(levelId);
            int clampedStars = Mathf.Clamp(stars, 1, 3);
            LevelSaveEntry entry = Find(levelId);
            if (entry == null)
            {
                entry = new LevelSaveEntry { levelId = levelId, stars = clampedStars, bestScore = score };
                _data.completedLevels.Add(entry);
            }
            else
            {
                if (clampedStars > entry.stars) entry.stars = clampedStars;
                if (score > entry.bestScore) entry.bestScore = score;
            }
            if (!string.IsNullOrEmpty(nextLevelId)) EnsureUnlocked(nextLevelId);
        }

        private LevelSaveEntry Find(string levelId)
        {
            if (string.IsNullOrEmpty(levelId)) return null;
            for (int i = 0; i < _data.completedLevels.Count; i++)
                if (_data.completedLevels[i].levelId == levelId) return _data.completedLevels[i];
            return null;
        }
    }

    /// <summary>
    /// Sauvegarde et chargement JSON dans <see cref="Application.persistentDataPath"/> (CdC §8 / J5).
    /// Tolère un fichier absent ou corrompu sans lever d'exception.
    /// </summary>
    public static class SaveSystem
    {
        public static string DefaultPath => Path.Combine(Application.persistentDataPath, "topiaire_save.json");

        private static PlayerProgress _cached;

        public static PlayerProgress Current => _cached ??= Load();

        public static PlayerProgress Load(string filePath = null)
        {
            string path = string.IsNullOrEmpty(filePath) ? DefaultPath : filePath;
            if (!File.Exists(path)) return new PlayerProgress();
            try
            {
                string json = File.ReadAllText(path);
                if (string.IsNullOrWhiteSpace(json)) return new PlayerProgress();
                PlayerProgressData parsed = JsonUtility.FromJson<PlayerProgressData>(json);
                return new PlayerProgress(parsed);
            }
            catch (Exception)
            {
                return new PlayerProgress();
            }
        }

        public static void Save(PlayerProgress progress, string filePath = null)
        {
            if (progress == null) return;
            string path = string.IsNullOrEmpty(filePath) ? DefaultPath : filePath;
            try
            {
                string dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);
                string json = JsonUtility.ToJson(progress.Data, true);
                File.WriteAllText(path, json);
                if (filePath == null) _cached = progress;
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[SaveSystem] Impossible d'écrire la sauvegarde : " + ex.Message);
            }
        }
    }
}
