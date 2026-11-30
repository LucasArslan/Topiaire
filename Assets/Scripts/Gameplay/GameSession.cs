using System;
using Topiaire.Core;
using Topiaire.Gameplay.Config;
using Topiaire.Gameplay.Enemies;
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

        private double _initialArea;
        private float _invulnerableUntil;
        private float _elapsed;
        private int _drills;
        private int _swallowedThisDrill;

        public static GameSession Current { get; private set; }

        public int Lives { get; private set; }
        public Outcome State { get; private set; } = Outcome.Playing;
        public bool IsPaused { get; private set; }
        public bool IsPlaying => State == Outcome.Playing && !IsPaused;
        public float Score { get; private set; }
        public int Drills => _drills;
        public bool IsInvulnerable => Time.time < _invulnerableUntil;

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

        private void Awake()
        {
            Current = this;
            Time.timeScale = 1f;
            if (_pendingLevel != null) level = _pendingLevel;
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
            planet.Drilled += OnDrilled;
            planet.ContourGrew += OnContourGrew;
            SpawnEnemies();
            SpawnPlantFeatures();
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
            }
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
            if (State != Outcome.Playing)
            {
                if (Input.Keyboard("enter") && State == Outcome.Won && level.nextLevel != null) NextLevel();
                else if (Input.Keyboard("r") || Input.Keyboard("enter")) Restart();
                return;
            }
            if (Input.Keyboard("r")) Restart();
            if (IsPaused) return;
            _elapsed += Time.deltaTime;
            if (planet != null) planet.SetHazardTime(_elapsed);
            if (level.timeLimit > 0 && _elapsed >= level.timeLimit) End(Outcome.Lost);
        }

        public void TogglePause()
        {
            if (State != Outcome.Playing) return;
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
            if (Lives <= 0) End(Outcome.Lost);
            return true;
        }

        /// <summary>Un ennemi pris par le forage : 50 points, puis 100, 150… dans le même forage (combo, CdC §2).</summary>
        public void EnemySwallowed(Vector3 where)
        {
            _swallowedThisDrill++;
            int points = 50 * _swallowedThisDrill;
            Score += points;
            _popups.Add(new Popup
            {
                World = where, Until = Time.time + 1.2f,
                Text = "+" + points + (_swallowedThisDrill > 1 ? "  combo x" + _swallowedThisDrill : ""),
            });
        }

        private struct Popup
        {
            public Vector3 World;
            public float Until;
            public string Text;
        }

        private readonly System.Collections.Generic.List<Popup> _popups = new System.Collections.Generic.List<Popup>();

        private void OnDrilled(DrillPlan plan)
        {
            _drills++;
            // La session est abonnée avant les ennemis (créés dans son Start) : remise à zéro puis combo.
            _swallowedThisDrill = 0;
            Score += (float)(plan.Cut.AreaBefore - Predicates.SignedArea(plan.Merge.Polygon)) * 10f;
            CheckObjectives();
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
                if (level.timeLimit > 0) Score += Mathf.Max(0f, level.timeLimit - _elapsed) * 5f;
                if (Application.isPlaying)
                {
                    PlayerProgress progress = SaveSystem.Current;
                    progress.RecordVictory(level.levelId, Stars, Score, level.nextLevel != null ? level.nextLevel.levelId : null);
                    SaveSystem.Save(progress);
                }
            }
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

        // ---------- HUD provisoire ----------

        private GUIStyle _big, _small;

        private void OnGUI()
        {
            _small ??= new GUIStyle(GUI.skin.label) { fontSize = 22, normal = { textColor = Color.white } };
            _big ??= new GUIStyle(GUI.skin.label)
            {
                fontSize = 48, alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, normal = { textColor = Color.white },
            };

            string hearts = new string('♥', Mathf.Max(0, Lives));
            GUI.Label(new Rect(20, 15, 600, 32), "Vies : " + hearts + (IsInvulnerable ? "  (invulnérable)" : ""), _small);
            GUI.Label(new Rect(20, 45, 600, 32),
                      "Taillé : " + DestroyedPercent.ToString("F0") + " % / " + TargetPercent.ToString("F0") + " %", _small);
            GUI.Label(new Rect(20, 75, 600, 32), "Score : " + Score.ToString("F0") + "   Forages : " + _drills, _small);
            if (level != null && level.timeLimit > 0)
                GUI.Label(new Rect(20, 105, 600, 32), "Temps : " + Mathf.Max(0, level.timeLimit - _elapsed).ToString("F0") + " s", _small);
            DrawPopups();
            if (level != null)
                GUI.Label(new Rect(20, level.timeLimit > 0 ? 135 : 105, 600, 32), "Niveau " + level.levelId + " — " + level.displayName, _small);
            GUI.Label(new Rect(20, Screen.height - 40, 1200, 32),
                      "Q/D ou flèches : marcher   Espace : forer   Maj : saut-fusée   Échap : pause   R : recommencer", _small);

            var centre = new Rect(0, Screen.height * 0.35f, Screen.width, 80);
            if (IsPaused) GUI.Label(centre, "PAUSE", _big);
            else if (State == Outcome.Won)
            {
                GUI.Label(centre, "Buisson taillé ! " + new string('★', Stars) + new string('☆', 3 - Stars), _big);
                GUI.Label(new Rect(0, Screen.height * 0.35f + 80, Screen.width, 40),
                          "Score " + Score.ToString("F0") +
                          (level.nextLevel != null ? " — Entrée : niveau suivant, R : rejouer" : " — R pour rejouer"),
                          new GUIStyle(_small) { alignment = TextAnchor.MiddleCenter });
            }
            else if (State == Outcome.Lost)
            {
                GUI.Label(centre, "Perdu…", _big);
                GUI.Label(new Rect(0, Screen.height * 0.35f + 80, Screen.width, 40), "R pour recommencer",
                          new GUIStyle(_small) { alignment = TextAnchor.MiddleCenter });
            }
        }

        private void DrawPopups()
        {
            Camera cam = Camera.main;
            if (cam == null) return;
            var style = new GUIStyle(_small)
            {
                alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, normal = { textColor = new Color(1f, 0.9f, 0.3f) },
            };
            for (int i = _popups.Count - 1; i >= 0; i--)
            {
                Popup p = _popups[i];
                if (Time.time > p.Until)
                {
                    _popups.RemoveAt(i);
                    continue;
                }
                Vector3 sp = cam.WorldToScreenPoint(p.World);
                float rise = (1.2f - (p.Until - Time.time)) * 40f;
                GUI.Label(new Rect(sp.x - 150, Screen.height - sp.y - 40 - rise, 300, 30), p.Text, style);
            }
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
