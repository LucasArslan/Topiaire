using System;
using System.Collections.Generic;
using Topiaire.Core;
using Topiaire.Gameplay.Config;
using Topiaire.Gameplay.Enemies;
using Topiaire.Rendering;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Topiaire.Gameplay
{
    /// <summary>
    /// Partie en cours (version jouable minimale, J4) : vies et invulnérabilité, objectif « % détruit »
    /// (CdC §3.1 : progression = (A0 − A) / (A0 − Acible)), chrono optionnel, score (aire détruite + combo),
    /// pause, victoire ou défaite, recommencer. HUD en IMGUI (provisoire, voir DECISIONS.md).
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public sealed class GameSession : MonoBehaviour
    {
        public enum Outcome { Playing, Won, Lost }

        [SerializeField] private Planet planet;
        [SerializeField] private GameConfig config;
        [SerializeField] private LevelData level;
        [SerializeField] private bool showTitleOnFirstBoot = true;

        private double _initialArea;
        private float _invulnerableUntil;
        private float _elapsed;
        private int _drills;
        private int _swallowedThisDrill;
        private ComboChain _combo;
        private float _lastRefusalTime = -10f;
        private int _enemiesTotal;
        private int _enemiesLeft;
        private int _gemsTotal;
        private int _gemsCollected;

        private const float RefusalCooldown = 0.4f;

        private static bool _bootedOnce;
        private static bool _forceTitleNextLoad;

        public static GameSession Current { get; private set; }

        public int Lives { get; private set; }
        public Outcome State { get; private set; } = Outcome.Playing;
        public bool IsPaused { get; private set; }
        public bool IsInMenu { get; private set; }
        public bool IsIntroPlaying { get; private set; }

        /// <summary>Message du Chef affiché sur le téléphone en début de partie : le jeu attend qu'il se referme.</summary>
        public bool IsBriefing { get; private set; }
        public bool IsPlaying => State == Outcome.Playing && !IsPaused && !IsInMenu && !IsIntroPlaying && !IsBriefing;
        public float Score { get; private set; }
        public int Drills => _drills;
        public float Elapsed => _elapsed;
        public float RemainingTime => level != null && level.timeLimit > 0 ? Mathf.Max(0f, level.timeLimit - _elapsed) : 0f;
        public bool IsInvulnerable => Time.time < _invulnerableUntil;
        public Planet Planet => planet;
        public GameConfig Config => config;

        /// <summary>Détail du score (écran de victoire) : forages, aliens, gemmes, bonus, temps restant.</summary>
        public float AreaScore { get; private set; }
        public float EnemyScore { get; private set; }
        public float GemScore { get; private set; }
        public float BonusScore { get; private set; }
        public float TimeBonus { get; private set; }

        /// <summary>Multiplicateur de la chaîne de forages en cours (0 : aucune chaîne ouverte).</summary>
        public int ComboMultiplier => _combo != null && _combo.IsAlive(_elapsed) ? _combo.Multiplier : 0;

        /// <summary>Multiplicateur qu'aurait un forage terminé maintenant.</summary>
        public int NextComboMultiplier => _combo != null ? _combo.NextMultiplier(_elapsed) : 1;

        /// <summary>Temps restant pour prolonger la chaîne, dans [0, 1].</summary>
        public float ComboRemaining01 => _combo != null ? (float)_combo.Remaining01(_elapsed) : 0f;

        /// <summary>Plus haut multiplicateur atteint pendant la partie.</summary>
        public int BestCombo => _combo != null ? _combo.Best : 0;

        public int GemsTotal => _gemsTotal;
        public int GemsCollected => _gemsCollected;
        public int EnemiesTotal => _enemiesTotal;
        public int EnemiesLeft => _enemiesLeft;

        /// <summary>Meilleur score enregistré pour ce niveau avant cette partie.</summary>
        public float PreviousBestScore { get; private set; }

        /// <summary>Le niveau avait déjà été réussi avant cette partie.</summary>
        public bool HadPreviousBest { get; private set; }

        public bool IsNewRecord => State == Outcome.Won && HadPreviousBest && Score > PreviousBestScore;

        public string DefeatReason =>
            planet != null && planet.CoreLost ? "Le noyau a été détruit."
            : level != null && level.timeLimit > 0 && _elapsed >= level.timeLimit ? "Le temps est écoulé."
            : "Plus de vies.";

        /// <summary>État lu par les objectifs (CdC §3) : aires initiale et courante, noyau.</summary>
        private ObjectiveState ObjectiveState =>
            new ObjectiveState(_initialArea, planet.Shape != null ? Predicates.SignedArea(planet.Shape.Contour) : _initialArea,
                               !planet.CoreLost);

        /// <summary>Pourcentage de l'aire initiale détruit (peut baisser avec la repousse).</summary>
        public float DestroyedPercent => planet.Shape != null ? (float)ObjectiveState.DestroyedPercent : 0f;

        /// <summary>Plus grand pourcentage demandé par les objectifs du niveau (affichage).</summary>
        public float TargetPercent =>
            planet.Objectives != null ? (float)planet.Objectives.TargetPercent : LevelObjectives.DefaultTargetPercent;

        /// <summary>Avancement de l'objectif le moins avancé, dans [0, 1].</summary>
        public float ObjectiveProgress => planet.Objectives != null ? (float)planet.Objectives.Progress(ObjectiveState) : 0f;

        public event Action<int> LivesChanged;
        public event Action<Outcome> Ended;
        public event Action<Vector3, string> ScorePopupSpawned;

        /// <summary>Bulle d'avertissement (forage refusé).</summary>
        public event Action<Vector3, string> WarningPopupSpawned;

        /// <summary>Grande annonce au centre de l'écran (titre, sous-titre).</summary>
        public event Action<string, string> Announced;

        private void Awake()
        {
            Current = this;
            Time.timeScale = 1f;
            if (_pendingLevel != null) level = _pendingLevel;
            LevelThemeApplier theme = FindAnyObjectByType<LevelThemeApplier>();
            if (theme != null && level != null) theme.Apply(level.theme);
        }

        /// <summary>Appelé par le contrôleur UI pour afficher l'écran titre au premier lancement.</summary>
        public bool ShouldOpenTitleOnStart()
        {
            if (_forceTitleNextLoad)
            {
                _forceTitleNextLoad = false;
                IsInMenu = true;
                return true;
            }
            if (showTitleOnFirstBoot && !_bootedOnce && _pendingLevel == null)
            {
                _bootedOnce = true;
                IsInMenu = true;
                return true;
            }
            _bootedOnce = true;
            return false;
        }

        public void StartPlay()
        {
            IsInMenu = false;
            IsPaused = false;
            Time.timeScale = 1f;
            _invulnerableUntil = Time.time + 2f;
            DropshipIntro intro = FindAnyObjectByType<DropshipIntro>();
            if (intro != null) intro.Begin();
        }

        public void SetIntroPlaying(bool active)
        {
            IsIntroPlaying = active;
            if (!active) _invulnerableUntil = Time.time + 2f;
        }

        public void SetBriefing(bool active)
        {
            IsBriefing = active;
            if (!active) _invulnerableUntil = Time.time + 2f;
        }

        public void OpenMenuOverlay()
        {
            IsInMenu = true;
            IsPaused = false;
            Time.timeScale = 1f;
        }

        public void PlayLevel(LevelData target)
        {
            if (target == null) return;
            _pendingLevel = target;
            _bootedOnce = true;
            _forceTitleNextLoad = false;
            Restart();
        }

        public void ReturnToTitle()
        {
            _pendingLevel = null;
            _forceTitleNextLoad = true;
            Restart();
        }

        private void OnDestroy()
        {
            if (Current == this) Current = null;
            Time.timeScale = 1f;
        }

        private void Start()
        {
            if (planet != null && config != null && level != null) planet.Configure(config, level);
            _initialArea = planet.Shape != null ? Predicates.SignedArea(planet.Shape.Contour) : 0;
            Lives = level != null ? level.lives : config.defaultLives;
            _invulnerableUntil = Time.time + 2f; // le temps de voir le niveau
            if (config != null) _combo = new ComboChain(config.comboWindow, config.comboMaxMultiplier);
            if (Application.isPlaying && level != null)
            {
                PlayerProgress progress = SaveSystem.Current;
                HadPreviousBest = progress.GetStars(level.levelId) > 0;
                PreviousBestScore = progress.GetBestScore(level.levelId);
            }
            planet.Drilled += OnDrilled;
            planet.ContourGrew += OnContourGrew;
            SpawnEnemies();
            SpawnPlantFeatures();
            SpawnGems();
        }

        private void OnContourGrew(Polygon before, Polygon after) => CheckObjectives();

        private void SpawnPlantFeatures()
        {
            if (planet == null || planet.Shape == null || level == null) return;
            for (int i = 0; i < level.growthSources.Count; i++)
            {
                GrowthSourceDefinition def = level.growthSources[i];
                var go = new GameObject("GrowthSource_" + i);
                go.transform.SetParent(planet.transform, false);
                go.AddComponent<PlanetAnchor>();
                var src = go.AddComponent<GrowthSource>();
                src.Setup(planet, new Core.EdgeAnchor(def.anchor.edgeIndex, def.anchor.t), def.intervalOverride);
            }
            if (level.hasCore || level.hazardZones.Count > 0 || level.armoredZones.Count > 0)
            {
                var hzGo = new GameObject("PlanetOverlays");
                hzGo.AddComponent<HazardZoneRenderer>().Attach(planet);
            }
        }

        [Header("Gemmes")]
        [SerializeField] private Material gemMaterial;

        /// <summary>Gemmes du niveau (LevelData.gems), qui flottent au-dessus du contour.</summary>
        private void SpawnGems()
        {
            if (planet == null || planet.Shape == null || level == null || config == null || level.gems.Count == 0) return;
            if (gemMaterial == null)
            {
                Debug.LogWarning("[GameSession] Aucun matériau de gemme assigné : gemmes ignorées.", this);
                return;
            }
            Transform root = new GameObject("Gems").transform;
            for (int i = 0; i < level.gems.Count; i++)
            {
                var anchor = level.gems[i];
                var go = new GameObject("Gem_" + i);
                go.transform.SetParent(root, false);
                double s = ContourPath.ArcLengthOf(planet.Shape.Contour, anchor.edgeIndex, anchor.t);
                go.AddComponent<Gem>().Setup(planet, s, config.gemHoverHeight, config.gemCollectRadius, gemMaterial);
                _gemsTotal++;
            }
        }

        [Header("Modèles d'ennemis (désactivés dans la scène), instanciés pour chaque ennemi du niveau")]
        [SerializeField] private EnemyBase crabTemplate;
        [SerializeField] private EnemyBase patrollerTemplate;
        [SerializeField] private EnemyBase burrowerTemplate;

        /// <summary>Ennemis du niveau (LevelData) : le niveau se modifie sans toucher au code (CdC §6).</summary>
        private void SpawnEnemies()
        {
            if (planet.Shape == null) return;
            foreach (EnemyBase t in new[] { crabTemplate, patrollerTemplate, burrowerTemplate })
                if (t != null) t.gameObject.SetActive(false);
            foreach (EnemyDefinition def in level.enemies)
            {
                EnemyBase template = def.underground || def.kind == EnemyKind.Burrower ? burrowerTemplate
                    : def.kind == EnemyKind.Patroller ? patrollerTemplate : crabTemplate;
                if (template == null) continue;
                EnemyBase enemy = Instantiate(template, template.transform.parent);
                enemy.name = def.kind.ToString();
                double s = ContourPath.ArcLengthOf(planet.Shape.Contour, def.anchor.edgeIndex, def.anchor.t);
                s = AwayFromPlayer(s);
                enemy.gameObject.SetActive(true);
                enemy.Setup(planet, s, def.speed);
                _enemiesTotal++;
            }
            _enemiesLeft = _enemiesTotal;
        }

        /// <summary>Distance minimale (le long du contour) entre un ennemi et le robot au départ.</summary>
        private const double SafeSpawnDistance = 4.0;

        /// <summary>Un ennemi placé trop près du départ du robot est repoussé (erreur de niveau tolérée, signalée).</summary>
        private double AwayFromPlayer(double s)
        {
            PlayerController player = FindAnyObjectByType<PlayerController>();
            if (player == null) return s;
            double l = ContourPath.Length(planet.Shape.Contour);
            double start = ContourPath.Wrap(player.StartArcLength, l);
            if (ContourPath.Distance(s, start, l) >= SafeSpawnDistance) return s;
            double d = ContourPath.Wrap(s - start, l);
            double side = d <= l * 0.5 ? 1 : -1;
            Debug.LogWarning("[GameSession] Ennemi trop près du départ du robot (niveau " + level.levelId + ") : déplacé.", this);
            return ContourPath.Wrap(start + side * SafeSpawnDistance, l);
        }

        /// <summary>Niveau à charger au prochain chargement de scène (enchaînement des niveaux).</summary>
        private static LevelData _pendingLevel;

        public LevelData Level => level;

        /// <summary>Passe au niveau suivant (LevelData.nextLevel), en rechargeant la scène.</summary>
        public void NextLevel()
        {
            if (level == null || level.nextLevel == null) return;
            _pendingLevel = level.nextLevel;
            Restart();
        }

        private void Update()
        {
            if (IsInMenu) return;
            if (State != Outcome.Playing)
            {
                if (Input.Keyboard("enter") && State == Outcome.Won && level.nextLevel != null) NextLevel();
                else if (Input.Keyboard("r") || Input.Keyboard("enter")) Restart();
                return;
            }
            if (Input.Keyboard("r")) Restart();
            if (IsPaused || IsBriefing) return;
            _elapsed += Time.deltaTime;
            if (planet != null) planet.SetHazardTime(_elapsed);
            if (level.timeLimit > 0 && _elapsed >= level.timeLimit) End(Outcome.Lost);
        }

        public void TogglePause()
        {
            if (State != Outcome.Playing || IsInMenu || IsIntroPlaying || IsBriefing) return;
            IsPaused = !IsPaused;
            Time.timeScale = IsPaused ? 0f : 1f;
        }

        /// <summary>Contact dangereux : −1 vie, puis invulnérabilité (CdC §2, §4.2). Renvoie true si le coup a porté.</summary>
        public bool Damage()
        {
            if (!IsPlaying || IsInvulnerable) return false;
            Lives--;
            _invulnerableUntil = Time.time + config.invulnerabilityDuration;
            LivesChanged?.Invoke(Lives);
            SfxPlayer.Play(SfxId.Hurt);
            if (Lives <= 0) End(Outcome.Lost);
            return true;
        }

        /// <summary>
        /// Un ennemi pris par le forage : 50 points, puis 100, 150… dans le même forage (combo, CdC §2) ; bonus quand
        /// le dernier alien du niveau disparaît.
        /// </summary>
        public void EnemySwallowed(Vector3 where)
        {
            _swallowedThisDrill++;
            int points = (config != null ? config.enemyPoints : 50) * _swallowedThisDrill;
            Score += points;
            EnemyScore += points;
            string text = "+" + points + (_swallowedThisDrill > 1 ? "  combo x" + _swallowedThisDrill : "");
            ScorePopupSpawned?.Invoke(where, text);
            SfxPlayer.Play(SfxId.Swallow, 1f + 0.12f * Mathf.Min(_swallowedThisDrill - 1, 5));

            if (_enemiesLeft > 0 && --_enemiesLeft == 0 && config != null && config.allEnemiesBonus > 0 &&
                State == Outcome.Playing)
            {
                Score += config.allEnemiesBonus;
                BonusScore += config.allEnemiesBonus;
                Announced?.Invoke("SERRE NETTOYÉE !", "Tous les aliens sont éliminés   +" + config.allEnemiesBonus);
                SfxPlayer.Play(SfxId.Bonus);
            }
        }

        /// <summary>Le joueur a tenté un forage refusé : bulle rouge qui dit pourquoi (au plus une toutes les 0,4 s).</summary>
        public void ReportRefusal(DrillRefusal refusal, Vector3 where)
        {
            if (!IsPlaying || refusal == DrillRefusal.None) return;
            if (Time.time - _lastRefusalTime < RefusalCooldown) return;
            _lastRefusalTime = Time.time;
            WarningPopupSpawned?.Invoke(where, DrillRefusalText.For(refusal));
            SfxPlayer.Play(SfxId.Refuse);
        }

        /// <summary>Une gemme ramassée (saut-fusée ou forage).</summary>
        public void GemCollected(Vector3 where)
        {
            _gemsCollected++;
            int points = config != null ? config.gemPoints : 100;
            Score += points;
            GemScore += points;
            ScorePopupSpawned?.Invoke(where, "+" + points + "  \u2666");
            SfxPlayer.Play(SfxId.Gem, 1f + 0.06f * Mathf.Min(_gemsCollected - 1, 6));
        }

        /// <summary>Conditions des trois étoiles (cumulatives, voir <see cref="Stars"/>), avec leur état à cet instant.</summary>
        public StarGoal[] GetStarGoals()
        {
            if (level == null) return Array.Empty<StarGoal>();
            bool won = State == Outcome.Won, lost = State == Outcome.Lost;
            bool noLoss = Lives >= level.lives;
            var goals = new List<StarGoal>(3)
            {
                new StarGoal("Tailler le buisson", won, lost),
                new StarGoal("\u2026 sans perdre de vie", won && noLoss, lost || !noLoss),
            };
            bool byDrills = level.starMaxDrills > 0, byTime = level.starTargetTime > 0;
            if (byDrills || byTime)
            {
                string crit = byDrills && byTime
                    ? $"en {level.starMaxDrills} forages max ou en moins de {level.starTargetTime:F0} s"
                    : byDrills ? $"en {level.starMaxDrills} forages maximum" : $"en moins de {level.starTargetTime:F0} s";
                if (State == Outcome.Playing && byDrills) crit += $"   ({_drills} / {level.starMaxDrills})";
                bool fastStill = (byDrills && _drills <= level.starMaxDrills) || (byTime && _elapsed <= level.starTargetTime);
                goals.Add(new StarGoal("\u2026 et " + crit, won && Stars == 3, lost || !noLoss || !fastStill));
            }
            return goals.ToArray();
        }

        private void OnDrilled(DrillPlan plan)
        {
            _drills++;
            // La session est abonnée avant les ennemis (créés dans son Start) : remise à zéro puis combo.
            _swallowedThisDrill = 0;
            int multiplier = _combo != null ? _combo.Register(_elapsed) : 1;
            float perArea = config != null ? config.pointsPerArea : 10f;
            float points = (float)(plan.Cut.AreaBefore - Predicates.SignedArea(plan.Merge.Polygon)) * perArea * multiplier;
            Score += points;
            AreaScore += points;
            if (points >= 1f)
                ScorePopupSpawned?.Invoke(DrillCentre(plan), "+" + points.ToString("F0") + (multiplier > 1 ? "   \u00d7" + multiplier : ""));
            if (multiplier > 1) SfxPlayer.Play(SfxId.Combo, 1f + 0.08f * (multiplier - 2));
            CheckObjectives();
        }

        /// <summary>Milieu de la galerie, en coordonnées monde (bulle de score).</summary>
        private Vector3 DrillCentre(DrillPlan plan)
        {
            CutResult c = plan.Cut;
            Vector2d mid = c.Frame.ToWorld(new Vector2d(c.SExit * 0.5, 0));
            return planet.transform.TransformPoint(PlanetMeshBuilder.ToVector2(mid));
        }

        /// <summary>Victoire quand tous les objectifs sont satisfaits, défaite dès que l'un échoue (CdC §3).</summary>
        private void CheckObjectives()
        {
            if (State != Outcome.Playing || planet.Objectives == null) return;
            ObjectiveState s = ObjectiveState;
            if (planet.Objectives.IsFailed(s)) End(Outcome.Lost);
            else if (planet.Objectives.IsSatisfied(s)) End(Outcome.Won);
        }

        private void End(Outcome outcome)
        {
            if (State != Outcome.Playing) return;
            State = outcome;
            if (outcome == Outcome.Won && level != null)
            {
                if (level.timeLimit > 0)
                {
                    TimeBonus = Mathf.Max(0f, level.timeLimit - _elapsed) * (config != null ? config.timeBonusPerSecond : 5f);
                    Score += TimeBonus;
                }
                if (Application.isPlaying)
                {
                    PlayerProgress progress = SaveSystem.Current;
                    progress.RecordVictory(level.levelId, Stars, Score, level.nextLevel != null ? level.nextLevel.levelId : null);
                    SaveSystem.Save(progress);
                }
            }
            SfxPlayer.Play(outcome == Outcome.Won ? SfxId.Victory : SfxId.Defeat);
            Ended?.Invoke(outcome);
        }

        public int Stars
        {
            get
            {
                if (State != Outcome.Won) return 0;
                int stars = 1;
                if (Lives >= level.lives) stars++;
                bool fast = (level.starMaxDrills > 0 && _drills <= level.starMaxDrills) ||
                            (level.starTargetTime > 0 && _elapsed <= level.starTargetTime);
                if (stars == 2 && fast) stars++;
                return stars;
            }
        }

        public void Restart()
        {
            Time.timeScale = 1f;
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex >= 0
                ? SceneManager.GetActiveScene().buildIndex : 0);
        }

        /// <summary>Espace / Entrée / bouton A (Sud) pressé cette frame : fait avancer un message à l'écran.</summary>
        public static bool ContinuePressedThisFrame()
        {
            var kb = UnityEngine.InputSystem.Keyboard.current;
            var gp = UnityEngine.InputSystem.Gamepad.current;
            return (kb != null && (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame)) ||
                   (gp != null && gp.buttonSouth.wasPressedThisFrame);
        }

        /// <summary>Touches système (clavier + manette) pour recommencer ou enchaîner un niveau.</summary>
        private static class Input
        {
            public static bool Keyboard(string key)
            {
                var kb = UnityEngine.InputSystem.Keyboard.current;
                var gp = UnityEngine.InputSystem.Gamepad.current;
                switch (key)
                {
                    case "r":
                        return (kb != null && kb.rKey.wasPressedThisFrame) ||
                               (gp != null && (gp.buttonNorth.wasPressedThisFrame || gp.selectButton.wasPressedThisFrame));
                    case "enter":
                        return (kb != null && kb.enterKey.wasPressedThisFrame) ||
                               (gp != null && gp.buttonSouth.wasPressedThisFrame);
                    default:
                        return false;
                }
            }
        }
    }
}
