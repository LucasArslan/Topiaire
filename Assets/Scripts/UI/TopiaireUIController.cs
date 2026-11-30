using System.Collections.Generic;
using Topiaire.Gameplay;
using Topiaire.Gameplay.Config;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UIElements;

namespace Topiaire.UI
{
    /// <summary>
    /// Contrôleur UI Toolkit complet (J5) : remplace l'IMGUI de GameSession par le HUD temps réel, les popups de
    /// score/combo, et les menus Titre, Sélection de niveau, Pause, Victoire et Défaite.
    /// </summary>
    [DefaultExecutionOrder(50)]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(UIDocument))]
    public sealed class TopiaireUIController : MonoBehaviour
    {
        public enum ScreenState { Hud, Title, LevelSelect, Pause, Victory, Defeat }

        private const string HiddenClass = "hidden";
        private const float PopupDuration = 1.2f;

        [SerializeField] private GameSession session;
        [SerializeField] private LevelData[] levels = new LevelData[0];

        [Header("Audio (accroche J6)")]
        public UnityEvent onButtonClicked;

        private UIDocument _document;
        private VisualElement _root;
        private VisualElement _hudLayer;
        private VisualElement _popupLayer;
        private VisualElement _titleOverlay;
        private VisualElement _titleOptions;
        private VisualElement _levelSelectOverlay;
        private VisualElement _levelGrid;
        private VisualElement _pauseOverlay;
        private VisualElement _victoryOverlay;
        private VisualElement _defeatOverlay;

        private Label _hudLevelTitle;
        private Label _hudHearts;
        private Label _hudInvulnerable;
        private Label _hudObjective;
        private VisualElement _hudProgressFill;
        private Label _hudScore;
        private Label _hudDrills;
        private Label _hudTimer;

        private Label _titleStars;
        private Label _levelSelectSubtitle;
        private Label _pauseLevelLabel;
        private Label _victoryStars;
        private Label _victorySummary;
        private Button _btnVictoryNext;
        private Label _defeatReason;

        private ScreenState _screen = ScreenState.Hud;
        private bool _returnToPauseFromLevels;

        private sealed class ActivePopup
        {
            public Label Element;
            public Vector3 WorldPos;
            public float SpawnTime;
        }

        private readonly List<ActivePopup> _popups = new List<ActivePopup>(8);

        public VisualElement Root => _root;
        public ScreenState ActiveScreen => _screen;

        private void OnEnable()
        {
            _document = GetComponent<UIDocument>();
            if (session == null) session = FindAnyObjectByType<GameSession>();
            if (_document != null && _document.rootVisualElement != null)
                BindTree(_document.rootVisualElement);

            if (session != null)
            {
                session.Ended += OnSessionEnded;
                session.ScorePopupSpawned += OnScorePopupSpawned;
            }
        }

        private void Start()
        {
            EnsureBound();
            if (session == null) session = GameSession.Current;
            if (session != null && session.ShouldOpenTitleOnStart())
                ShowTitle();
            else
                ShowHud();
        }

        private void EnsureBound()
        {
            if (_document == null) _document = GetComponent<UIDocument>();
            if (_document != null && _document.rootVisualElement != null && _root != _document.rootVisualElement)
                BindTree(_document.rootVisualElement);
        }

        private void OnDisable()
        {
            if (session != null)
            {
                session.Ended -= OnSessionEnded;
                session.ScorePopupSpawned -= OnScorePopupSpawned;
            }
        }

        /// <summary>Relie les éléments nommés d'un arbre UXML et branche les boutons (appelable aussi en test).</summary>
        public void BindTree(VisualElement root)
        {
            _root = root;
            if (_root == null) return;

            _hudLayer = _root.Q<VisualElement>("hud-layer");
            _popupLayer = _root.Q<VisualElement>("popup-layer");
            _titleOverlay = _root.Q<VisualElement>("title-overlay");
            _titleOptions = _root.Q<VisualElement>("title-options-panel");
            _levelSelectOverlay = _root.Q<VisualElement>("level-select-overlay");
            _levelGrid = _root.Q<VisualElement>("level-grid");
            _pauseOverlay = _root.Q<VisualElement>("pause-overlay");
            _victoryOverlay = _root.Q<VisualElement>("victory-overlay");
            _defeatOverlay = _root.Q<VisualElement>("defeat-overlay");

            _hudLevelTitle = _root.Q<Label>("hud-level-title");
            _hudHearts = _root.Q<Label>("hud-hearts");
            _hudInvulnerable = _root.Q<Label>("hud-invulnerable");
            _hudObjective = _root.Q<Label>("hud-objective");
            _hudProgressFill = _root.Q<VisualElement>("hud-progress-fill");
            _hudScore = _root.Q<Label>("hud-score");
            _hudDrills = _root.Q<Label>("hud-drills");
            _hudTimer = _root.Q<Label>("hud-timer");

            _titleStars = _root.Q<Label>("title-stars");
            _levelSelectSubtitle = _root.Q<Label>("level-select-subtitle");
            _pauseLevelLabel = _root.Q<Label>("pause-level-label");
            _victoryStars = _root.Q<Label>("victory-stars");
            _victorySummary = _root.Q<Label>("victory-summary");
            _btnVictoryNext = _root.Q<Button>("btn-victory-next");
            _defeatReason = _root.Q<Label>("defeat-reason");

            WireButton("btn-title-play", OnTitlePlayClicked);
            WireButton("btn-title-levels", () => { _returnToPauseFromLevels = false; ShowLevelSelect(); });
            WireButton("btn-title-quit", OnQuitClicked);
            WireButton("btn-title-options", () =>
            {
                // Options : affiche (ou masque) le panneau des commandes à droite du menu.
                bool open = _titleOptions != null && _titleOptions.ClassListContains(HiddenClass);
                SetVisible(_titleOptions, open);
                FocusButton(open ? "btn-options-close" : "btn-title-options");
            });
            WireButton("btn-options-close", () =>
            {
                SetVisible(_titleOptions, false);
                FocusButton("btn-title-options");
            });

            WireButton("btn-levels-back", () =>
            {
                if (_returnToPauseFromLevels) ShowPause();
                else ShowTitle();
            });

            WireButton("btn-pause-resume", () =>
            {
                if (session != null && session.IsPaused) session.TogglePause();
                ShowHud();
            });
            WireButton("btn-pause-restart", () => session?.Restart());
            WireButton("btn-pause-levels", () => { _returnToPauseFromLevels = true; ShowLevelSelect(); });
            WireButton("btn-pause-title", () => session?.ReturnToTitle());

            WireButton("btn-victory-next", () => session?.NextLevel());
            WireButton("btn-victory-retry", () => session?.Restart());
            WireButton("btn-victory-levels", () => { _returnToPauseFromLevels = false; ShowLevelSelect(); });

            WireButton("btn-defeat-retry", () => session?.Restart());
            WireButton("btn-defeat-levels", () => { _returnToPauseFromLevels = false; ShowLevelSelect(); });
            WireButton("btn-defeat-title", () => session?.ReturnToTitle());
        }

        private void WireButton(string name, System.Action callback)
        {
            Button btn = _root?.Q<Button>(name);
            if (btn == null) return;
            btn.clicked += () =>
            {
                onButtonClicked?.Invoke();
                callback?.Invoke();
            };
        }

        private void Update()
        {
            EnsureBound();
            if (_root == null) return;
            if (session == null) session = GameSession.Current;
            if (session == null) return;

            if (session.State == GameSession.Outcome.Playing && !session.IsInMenu)
            {
                if (session.IsPaused && _screen == ScreenState.Hud) ShowPause();
                else if (!session.IsPaused && _screen == ScreenState.Pause) ShowHud();
            }

            if (_screen == ScreenState.Hud) RefreshHudFromSession();
            UpdatePopups();
        }

        private void RefreshHudFromSession()
        {
            LevelData lvl = session.Level;
            bool hasCore = lvl != null && lvl.hasCore;
            string levelLabel = lvl != null ? $"Niveau {lvl.levelId} — {lvl.displayName}" : "Topiaire";
            UpdateHud(levelLabel, session.Lives, session.IsInvulnerable, session.DestroyedPercent,
                      session.TargetPercent, session.ObjectiveProgress, hasCore, session.Score, session.Drills,
                      lvl != null && lvl.timeLimit > 0, session.RemainingTime);
        }

        public void UpdateHud(string levelTitle, int lives, bool invulnerable, float destroyedPct, float targetPct,
                              float progress01, bool hasCoreObjective, float score, int drills, bool showTimer, float remainingSeconds)
        {
            if (_hudLevelTitle != null) _hudLevelTitle.text = levelTitle;
            if (_hudHearts != null) _hudHearts.text = FormatHearts(lives);
            SetVisible(_hudInvulnerable, invulnerable);
            if (_hudObjective != null)
            {
                string prefix = hasCoreObjective ? "Cœur protégé • Taillé : " : "Taillé : ";
                _hudObjective.text = $"{prefix}{destroyedPct:F0} % / {targetPct:F0} %";
            }
            if (_hudProgressFill != null)
                _hudProgressFill.style.width = Length.Percent(Mathf.Clamp01(progress01) * 100f);
            if (_hudScore != null) _hudScore.text = score.ToString("F0");
            if (_hudDrills != null) _hudDrills.text = drills.ToString();
            SetVisible(_hudTimer, showTimer);
            if (showTimer && _hudTimer != null) _hudTimer.text = $"Temps : {Mathf.CeilToInt(remainingSeconds)} s";
        }

        public void ShowHud()
        {
            _screen = ScreenState.Hud;
            SetScreenVisibility(hud: true);
            if (session != null) RefreshHudFromSession();
        }

        public void ShowTitle(PlayerProgress customProgress = null)
        {
            _screen = ScreenState.Title;
            session?.OpenMenuOverlay();
            PlayerProgress p = customProgress ?? SaveSystem.Current;
            int maxStars = Mathf.Max(levels != null ? levels.Length * 3 : 0, 18);
            if (_titleStars != null) _titleStars.text = $"★ {p.TotalStars} / {maxStars} étoiles récoltées";
            SetVisible(_titleOptions, false);
            SetScreenVisibility(title: true);
            FocusButton("btn-title-play");
        }

        public void ShowLevelSelect(PlayerProgress customProgress = null, IReadOnlyList<LevelData> customLevels = null)
        {
            _screen = ScreenState.LevelSelect;
            session?.OpenMenuOverlay();
            PlayerProgress progress = customProgress ?? SaveSystem.Current;
            IReadOnlyList<LevelData> list = customLevels ?? levels;
            RebuildLevelCards(progress, list);
            if (_levelSelectSubtitle != null)
                _levelSelectSubtitle.text = $"★ {progress.TotalStars} étoiles  •  Débloquez la suite en taillant chaque planète";
            SetScreenVisibility(levelSelect: true);
            FocusFirstIn(_levelGrid, "btn-levels-back");
        }

        public void ShowPause()
        {
            _screen = ScreenState.Pause;
            if (_pauseLevelLabel != null && session != null && session.Level != null)
                _pauseLevelLabel.text = $"Niveau {session.Level.levelId} — {session.Level.displayName}";
            SetScreenVisibility(hud: true, pause: true);
            FocusButton("btn-pause-resume");
        }

        public void ShowVictory(int stars, float score, int drills, bool hasNextLevel)
        {
            _screen = ScreenState.Victory;
            int clamped = Mathf.Clamp(stars, 0, 3);
            if (_victoryStars != null)
                _victoryStars.text = new string('★', clamped) + new string('☆', 3 - clamped);
            if (_victorySummary != null)
                _victorySummary.text = $"Score : {score:F0}   •   Forages : {drills}";
            SetVisible(_btnVictoryNext, hasNextLevel);
            SetScreenVisibility(hud: true, victory: true);
            FocusButton(hasNextLevel ? "btn-victory-next" : "btn-victory-retry");
        }

        public void ShowDefeat(string reason)
        {
            _screen = ScreenState.Defeat;
            if (_defeatReason != null) _defeatReason.text = string.IsNullOrEmpty(reason) ? "Plus de vies." : reason;
            SetScreenVisibility(hud: true, defeat: true);
            FocusButton("btn-defeat-retry");
        }

        private void RebuildLevelCards(PlayerProgress progress, IReadOnlyList<LevelData> list)
        {
            if (_levelGrid == null) return;
            _levelGrid.Clear();
            if (list == null) return;

            for (int i = 0; i < list.Count; i++)
            {
                LevelData ld = list[i];
                if (ld == null) continue;
                bool unlocked = i == 0 || progress.IsUnlocked(ld.levelId);
                int stars = progress.GetStars(ld.levelId);

                var card = new Button { name = "level-card-" + ld.levelId };
                card.AddToClassList("level-card");
                if (!unlocked)
                {
                    card.AddToClassList("level-card-locked");
                    card.SetEnabled(false);
                }

                var idLabel = new Label($"MONDE {ld.levelId}") { pickingMode = PickingMode.Ignore };
                idLabel.AddToClassList("level-card-id");
                var nameLabel = new Label(ld.displayName) { pickingMode = PickingMode.Ignore };
                nameLabel.AddToClassList("level-card-name");

                string objTag = ld.hasCore ? $"Cœur + {FirstPercent(ld):F0} %" : $"Objectif {FirstPercent(ld):F0} %";
                var metaLabel = new Label(unlocked ? objTag : "Verrouillé") { pickingMode = PickingMode.Ignore };
                metaLabel.AddToClassList("level-card-meta");

                string starStr = unlocked ? new string('★', stars) + new string('☆', 3 - stars) : "🔒";
                var starsLabel = new Label(starStr) { pickingMode = PickingMode.Ignore };
                starsLabel.AddToClassList("level-card-stars");

                card.Add(idLabel);
                card.Add(nameLabel);
                card.Add(metaLabel);
                card.Add(starsLabel);

                if (unlocked)
                {
                    LevelData captured = ld;
                    card.clicked += () =>
                    {
                        onButtonClicked?.Invoke();
                        if (session != null && session.Level == captured && session.State == GameSession.Outcome.Playing && session.Drills == 0)
                        {
                            session.StartPlay();
                            ShowHud();
                        }
                        else session?.PlayLevel(captured);
                    };
                }
                _levelGrid.Add(card);
            }
        }

        private static float FirstPercent(LevelData ld)
        {
            if (ld.objectives != null)
                foreach (ObjectiveDefinition o in ld.objectives) return o.targetDestroyedPercent;
            return LevelObjectives.DefaultTargetPercent;
        }

        private void OnTitlePlayClicked()
        {
            if (session == null) return;
            LevelData target = ChoosePlayTarget(SaveSystem.Current);
            if (target == null || target == session.Level)
            {
                session.StartPlay();
                ShowHud();
            }
            else session.PlayLevel(target);
        }

        private LevelData ChoosePlayTarget(PlayerProgress progress)
        {
            if (levels == null || levels.Length == 0) return session != null ? session.Level : null;
            LevelData lastUnlocked = levels[0];
            for (int i = 0; i < levels.Length; i++)
            {
                if (levels[i] != null && progress.IsUnlocked(levels[i].levelId))
                {
                    lastUnlocked = levels[i];
                    if (progress.GetStars(levels[i].levelId) == 0) return levels[i];
                }
            }
            return lastUnlocked;
        }

        private static void OnQuitClicked()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private void OnSessionEnded(GameSession.Outcome outcome)
        {
            if (outcome == GameSession.Outcome.Won)
            {
                bool hasNext = session.Level != null && session.Level.nextLevel != null;
                ShowVictory(session.Stars, session.Score, session.Drills, hasNext);
            }
            else if (outcome == GameSession.Outcome.Lost)
            {
                ShowDefeat(session.DefeatReason);
            }
        }

        private void OnScorePopupSpawned(Vector3 worldPos, string text)
        {
            if (_popupLayer == null) return;
            var lbl = new Label(text) { pickingMode = PickingMode.Ignore };
            lbl.AddToClassList("score-popup");
            _popupLayer.Add(lbl);
            _popups.Add(new ActivePopup { Element = lbl, WorldPos = worldPos, SpawnTime = Time.time });
        }

        private void UpdatePopups()
        {
            if (_popups.Count == 0 || _root?.panel == null) return;
            Camera cam = Camera.main;
            if (cam == null) return;

            for (int i = _popups.Count - 1; i >= 0; i--)
            {
                ActivePopup p = _popups[i];
                float age = Time.time - p.SpawnTime;
                if (age >= PopupDuration)
                {
                    p.Element.RemoveFromHierarchy();
                    _popups.RemoveAt(i);
                    continue;
                }
                Vector2 panelPos = RuntimePanelUtils.CameraTransformWorldToPanel(_root.panel, p.WorldPos, cam);
                float rise = (age / PopupDuration) * 44f;
                p.Element.style.left = panelPos.x - 100f;
                p.Element.style.top = panelPos.y - 30f - rise;
                p.Element.style.width = 200f;
                p.Element.style.opacity = 1f - Mathf.Clamp01((age - PopupDuration * 0.6f) / (PopupDuration * 0.4f));
            }
        }

        private void SetScreenVisibility(bool hud = false, bool title = false, bool levelSelect = false,
                                         bool pause = false, bool victory = false, bool defeat = false)
        {
            SetVisible(_hudLayer, hud);
            SetVisible(_titleOverlay, title);
            SetVisible(_levelSelectOverlay, levelSelect);
            SetVisible(_pauseOverlay, pause);
            SetVisible(_victoryOverlay, victory);
            SetVisible(_defeatOverlay, defeat);
        }

        private static void SetVisible(VisualElement el, bool visible)
        {
            if (el == null) return;
            if (visible) el.RemoveFromClassList(HiddenClass);
            else el.AddToClassList(HiddenClass);
        }

        private void FocusButton(string name)
        {
            Button btn = _root?.Q<Button>(name);
            btn?.Focus();
        }

        private void FocusFirstIn(VisualElement container, string fallbackButton)
        {
            Button first = container?.Q<Button>();
            if (first != null && first.enabledSelf) first.Focus();
            else FocusButton(fallbackButton);
        }

        private static string FormatHearts(int count)
        {
            int c = Mathf.Max(0, count);
            if (c == 0) return "♡";
            var sb = new System.Text.StringBuilder(c * 2);
            for (int i = 0; i < c; i++)
            {
                if (i > 0) sb.Append(' ');
                sb.Append('♥');
            }
            return sb.ToString();
        }
    }
}
