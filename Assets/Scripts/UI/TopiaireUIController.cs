using System.Collections.Generic;
using Topiaire.Gameplay;
using Topiaire.Gameplay.Config;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UIElements;

namespace Topiaire.UI
{
    /// <summary>Détail du score affiché sur l'écran de victoire.</summary>
    public sealed class VictoryBreakdown
    {
        public float AreaScore;
        public float EnemyScore;
        public float GemScore;
        public float BonusScore;
        public float TimeBonus;
        public int BestCombo;
        public int GemsCollected;
        public int GemsTotal;
        public bool IsNewRecord;
        public IReadOnlyList<StarGoal> Goals;
    }

    /// <summary>
    /// Contrôleur UI Toolkit complet (J5) : HUD temps réel (vies, objectif, score animé, gemmes, aliens, combo,
    /// chrono en alerte), bulles de score et d'avertissement, flash de dégât, bannières (début de niveau, annonces),
    /// tutoriel du niveau 1-1, et menus Titre, Options, Sélection de niveau, Pause, Victoire et Défaite.
    /// </summary>
    [DefaultExecutionOrder(50)]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(UIDocument))]
    public sealed class TopiaireUIController : MonoBehaviour
    {
        public enum ScreenState { Hud, Title, LevelSelect, Pause, Victory, Defeat }

        private const string HiddenClass = "hidden";
        private const float PopupDuration = 1.2f;
        private const float FlashDuration = 0.45f;
        private const float BannerFade = 0.3f;
        private const float MaxBannerStep = 0.05f;
        private const int CoachStepCount = 6;

        [SerializeField] private GameSession session;
        [SerializeField] private LevelData[] levels = new LevelData[0];

        [Header("Cosmonaute de l'écran titre")]
        [SerializeField] private TitleAstronaut titleAstronaut;
        [SerializeField] private SuitPalette suitPalette;

        [Header("Audio (accroche J6)")]
        public UnityEvent onButtonClicked;

        private UIDocument _document;
        private VisualElement _root;
        private VisualElement _hudLayer;
        private VisualElement _popupLayer;
        private VisualElement _titleOverlay;
        private VisualElement _titleContent;
        private VisualElement _titleOptions;
        private VisualElement _optionsOverlay;
        private VisualElement _levelSelectOverlay;
        private VisualElement _levelGrid;
        private VisualElement _pauseOverlay;
        private VisualElement _pauseGoals;
        private VisualElement _victoryOverlay;
        private VisualElement _victoryBreakdown;
        private VisualElement _victoryGoals;
        private VisualElement _defeatOverlay;
        private VisualElement _damageFlash;
        private VisualElement _banner;
        private VisualElement _coach;

        private Label _hudLevelTitle;
        private Label _hudHearts;
        private Label _hudInvulnerable;
        private Label _hudObjective;
        private VisualElement _hudProgressFill;
        private Label _hudScore;
        private Label _hudDrills;
        private Label _hudTimer;
        private Label _hudGems;
        private Label _hudAliens;
        private VisualElement _hudCombo;
        private Label _hudComboLabel;
        private Label _hudComboNext;
        private VisualElement _hudComboFill;

        private VisualElement _titleSuit;
        private VisualElement _suitSwatches;
        private Label _suitName;
        private Label _titleStars;
        private Label _levelSelectSubtitle;
        private Label _pauseLevelLabel;
        private Label _victoryStars;
        private Label _victoryRecord;
        private Label _victorySummary;
        private Button _btnVictoryNext;
        private Label _defeatReason;
        private Label _bannerTitle;
        private Label _bannerSubtitle;
        private Label _coachStep;
        private Label _coachText;

        private Slider _optMusic;
        private Slider _optSfx;
        private Toggle _optShake;

        private ScreenState _screen = ScreenState.Hud;
        private bool _returnToPauseFromLevels;
        private bool _optionsFromPause;
        private GameSession _subscribed;

        private float _shownScore;
        private int _lastTickSecond = -1;
        private float _flashTimer;
        private float _bannerAge;
        private float _bannerDuration;
        private bool _levelBannerShown;
        private LevelData _accentLevel;
        private float _playingFor;
        private float _victoryShownAt = -10f;

        private int _coachIndex = -1;
        private float _coachTime;
        private double _coachLastArc = double.NaN;
        private float _coachWalked;
        private PlayerController _player;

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
            EnsureSubscribed();
        }

        private void Start()
        {
            EnsureBound();
            if (session == null) session = GameSession.Current;
            EnsureSubscribed();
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

        private void OnDisable() => Unsubscribe();

        private void EnsureSubscribed()
        {
            if (_subscribed == session) return;
            Unsubscribe();
            _subscribed = session;
            if (session == null) return;
            session.Ended += OnSessionEnded;
            session.ScorePopupSpawned += OnScorePopupSpawned;
            session.WarningPopupSpawned += OnWarningPopupSpawned;
            session.Announced += OnAnnounced;
            session.LivesChanged += OnLivesChanged;
        }

        private void Unsubscribe()
        {
            if (_subscribed != null)
            {
                _subscribed.Ended -= OnSessionEnded;
                _subscribed.ScorePopupSpawned -= OnScorePopupSpawned;
                _subscribed.WarningPopupSpawned -= OnWarningPopupSpawned;
                _subscribed.Announced -= OnAnnounced;
                _subscribed.LivesChanged -= OnLivesChanged;
            }
            _subscribed = null;
        }

        /// <summary>Relie les éléments nommés d'un arbre UXML et branche les boutons (appelable aussi en test).</summary>
        public void BindTree(VisualElement root)
        {
            _root = root;
            if (_root == null) return;

            _hudLayer = _root.Q<VisualElement>("hud-layer");
            _popupLayer = _root.Q<VisualElement>("popup-layer");
            _titleOverlay = _root.Q<VisualElement>("title-overlay");
            _titleContent = _root.Q<VisualElement>("title-content");
            _titleOptions = _root.Q<VisualElement>("title-options-panel");
            _optionsOverlay = _root.Q<VisualElement>("options-overlay");
            _levelSelectOverlay = _root.Q<VisualElement>("level-select-overlay");
            _levelGrid = _root.Q<VisualElement>("level-grid");
            _pauseOverlay = _root.Q<VisualElement>("pause-overlay");
            _pauseGoals = _root.Q<VisualElement>("pause-goals");
            _victoryOverlay = _root.Q<VisualElement>("victory-overlay");
            _victoryBreakdown = _root.Q<VisualElement>("victory-breakdown");
            _victoryGoals = _root.Q<VisualElement>("victory-goals");
            _defeatOverlay = _root.Q<VisualElement>("defeat-overlay");
            _damageFlash = _root.Q<VisualElement>("damage-flash");
            _banner = _root.Q<VisualElement>("banner");
            _coach = _root.Q<VisualElement>("coach");

            _hudLevelTitle = _root.Q<Label>("hud-level-title");
            _hudHearts = _root.Q<Label>("hud-hearts");
            _hudInvulnerable = _root.Q<Label>("hud-invulnerable");
            _hudObjective = _root.Q<Label>("hud-objective");
            _hudProgressFill = _root.Q<VisualElement>("hud-progress-fill");
            _hudScore = _root.Q<Label>("hud-score");
            _hudDrills = _root.Q<Label>("hud-drills");
            _hudTimer = _root.Q<Label>("hud-timer");
            _hudGems = _root.Q<Label>("hud-gems");
            _hudAliens = _root.Q<Label>("hud-aliens");
            _hudCombo = _root.Q<VisualElement>("hud-combo");
            _hudComboLabel = _root.Q<Label>("hud-combo-label");
            _hudComboNext = _root.Q<Label>("hud-combo-next");
            _hudComboFill = _root.Q<VisualElement>("hud-combo-fill");

            _titleSuit = _root.Q<VisualElement>("title-suit");
            _suitSwatches = _root.Q<VisualElement>("suit-swatches");
            _suitName = _root.Q<Label>("suit-name");
            _titleStars = _root.Q<Label>("title-stars");
            _levelSelectSubtitle = _root.Q<Label>("level-select-subtitle");
            _pauseLevelLabel = _root.Q<Label>("pause-level-label");
            _victoryStars = _root.Q<Label>("victory-stars");
            _victoryRecord = _root.Q<Label>("victory-record");
            _victorySummary = _root.Q<Label>("victory-summary");
            _btnVictoryNext = _root.Q<Button>("btn-victory-next");
            _defeatReason = _root.Q<Label>("defeat-reason");
            _bannerTitle = _root.Q<Label>("banner-title");
            _bannerSubtitle = _root.Q<Label>("banner-subtitle");
            _coachStep = _root.Q<Label>("coach-step");
            _coachText = _root.Q<Label>("coach-text");

            BindOptionControls();
            BuildSuitSwatches(suitPalette);

            WireButton("btn-title-play", OnTitlePlayClicked);
            WireButton("btn-title-levels", () => { _returnToPauseFromLevels = false; ShowLevelSelect(); });
            WireButton("btn-title-quit", OnQuitClicked);
            WireButton("btn-title-options", () =>
            {
                // Options : affiche (ou masque) le panneau réglages + commandes à droite du menu.
                DockOptionsHome();
                bool open = _titleOptions != null && _titleOptions.ClassListContains(HiddenClass);
                SyncOptionControls();
                SetVisible(_titleOptions, open);
                ShowAstronaut(!open);
                if (open) _optMusic?.Focus();
                else
                {
                    GameSettings.Save();
                    FocusButton("btn-title-options");
                }
            });
            WireButton("btn-options-close", CloseOptions);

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
            WireButton("btn-pause-options", OpenOptionsFromPause);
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
                SfxPlayer.Play(SfxId.Click);
                callback?.Invoke();
            };
        }

        // ---------- Combinaison du cosmonaute (écran titre) ----------

        /// <summary>Une pastille par combinaison, sous le cosmonaute (appelable aussi en test).</summary>
        public void BuildSuitSwatches(SuitPalette palette)
        {
            if (_suitSwatches == null) return;
            _suitSwatches.Clear();
            if (palette == null) return;
            foreach (SuitPalette.Suit suit in palette.suits)
            {
                SuitPalette.Suit s = suit;
                var swatch = new Button { name = $"suit-{s.id}", tooltip = s.displayName };
                swatch.AddToClassList("suit-swatch");
                swatch.style.backgroundColor = s.suit;
                var accent = new VisualElement { pickingMode = PickingMode.Ignore };
                accent.AddToClassList("suit-swatch-accent");
                accent.style.backgroundColor = s.accent;
                swatch.Add(accent);
                swatch.clicked += () => ChooseSuit(palette, s);
                _suitSwatches.Add(swatch);
            }
            SyncSuit(palette);
        }

        private void ChooseSuit(SuitPalette palette, SuitPalette.Suit suit)
        {
            SfxPlayer.Play(SfxId.Click);
            if (palette.Find(GameSettings.SuitId) == suit) return;
            GameSettings.SuitId = suit.id;
            GameSettings.Save();
            SyncSuit(palette);
            if (titleAstronaut != null) titleAstronaut.Spin();
        }

        private void SyncSuit(SuitPalette palette)
        {
            SuitPalette.Suit current = palette.Find(GameSettings.SuitId);
            if (current == null) return;
            if (_suitName != null) _suitName.text = $"Combinaison : {current.displayName}";
            foreach (VisualElement swatch in _suitSwatches.Children())
                swatch.EnableInClassList("suit-swatch-selected", swatch.name == $"suit-{current.id}");
        }

        private void ShowAstronaut(bool visible)
        {
            SetVisible(_titleSuit, visible);
            if (titleAstronaut != null) titleAstronaut.SetVisible(visible);
        }

        // ---------- Options (réglages du joueur) ----------

        private void BindOptionControls()
        {
            _optMusic = _root.Q<Slider>("opt-music");
            _optSfx = _root.Q<Slider>("opt-sfx");
            _optShake = _root.Q<Toggle>("opt-shake");
            if (_optMusic != null)
            {
                _optMusic.pageSize = 0.1f;
                _optMusic.RegisterValueChangedCallback(e => GameSettings.MusicVolume = e.newValue);
            }
            if (_optSfx != null)
            {
                _optSfx.pageSize = 0.1f;
                _optSfx.RegisterValueChangedCallback(e =>
                {
                    GameSettings.SfxVolume = e.newValue;
                    SfxPlayer.Play(SfxId.Click);
                });
            }
            _optShake?.RegisterValueChangedCallback(e => GameSettings.ScreenShake = e.newValue);
            SyncOptionControls();
        }

        private void SyncOptionControls()
        {
            _optMusic?.SetValueWithoutNotify(GameSettings.MusicVolume);
            _optSfx?.SetValueWithoutNotify(GameSettings.SfxVolume);
            _optShake?.SetValueWithoutNotify(GameSettings.ScreenShake);
        }

        /// <summary>Le panneau Options vit dans l'écran titre ; ouvert depuis la pause, il est déplacé dans un calque à part.</summary>
        private void DockOptionsHome()
        {
            if (_titleOptions != null && _titleContent != null && _titleOptions.parent != _titleContent)
                _titleContent.Add(_titleOptions);
            SetVisible(_optionsOverlay, false);
            _optionsFromPause = false;
        }

        private void OpenOptionsFromPause()
        {
            if (_titleOptions == null || _optionsOverlay == null) return;
            _optionsOverlay.Add(_titleOptions);
            _optionsFromPause = true;
            SyncOptionControls();
            SetVisible(_titleOptions, true);
            SetVisible(_optionsOverlay, true);
            SetVisible(_pauseOverlay, false);
            _optMusic?.Focus();
        }

        private void CloseOptions()
        {
            GameSettings.Save();
            SetVisible(_titleOptions, false);
            if (_optionsFromPause)
            {
                DockOptionsHome();
                if (_screen == ScreenState.Pause)
                {
                    SetVisible(_pauseOverlay, true);
                    FocusButton("btn-pause-options");
                }
            }
            else
            {
                ShowAstronaut(true);
                FocusButton("btn-title-options");
            }
        }

        // ---------- Boucle ----------

        private void Update()
        {
            EnsureBound();
            if (_root == null) return;
            if (session == null) session = GameSession.Current;
            EnsureSubscribed();
            if (session == null) return;

            if (session.State == GameSession.Outcome.Playing && !session.IsInMenu)
            {
                if (session.IsPaused && _screen == ScreenState.Hud) ShowPause();
                else if (!session.IsPaused && _screen == ScreenState.Pause) ShowHud();
            }

            if (_screen == ScreenState.Hud)
            {
                RefreshHudFromSession();
                UpdateLevelStart();
                UpdateCoach();
            }
            UpdatePopups();
            UpdateFlash();
            UpdateBanner(Mathf.Min(Time.unscaledDeltaTime, MaxBannerStep));
            UpdateVictoryPop();
        }

        private void RefreshHudFromSession()
        {
            LevelData lvl = session.Level;
            bool hasCore = lvl != null && lvl.hasCore;
            bool showTimer = lvl != null && lvl.timeLimit > 0;
            string levelLabel = lvl != null ? $"Niveau {lvl.levelId} — {lvl.displayName}" : "Topiaire";

            // Le score affiché rattrape le vrai score en roulant (les points « montent »).
            float diff = session.Score - _shownScore;
            _shownScore = Mathf.Abs(diff) < 1f ? session.Score : _shownScore + diff * Mathf.Min(1f, Time.unscaledDeltaTime * 8f);

            UpdateHud(levelLabel, session.Lives, session.IsInvulnerable, session.DestroyedPercent,
                      session.TargetPercent, session.ObjectiveProgress, hasCore, _shownScore, session.Drills,
                      showTimer, session.RemainingTime);
            UpdateHudExtras(session.GemsCollected, session.GemsTotal, session.EnemiesLeft, session.EnemiesTotal,
                            session.ComboMultiplier, session.NextComboMultiplier, session.ComboRemaining01);
            UpdateTimerWarning(showTimer, session.RemainingTime);
            ApplyLevelAccent(lvl);
        }

        /// <summary>La barre de progression prend la couleur du feuillage (une seule fois par niveau).</summary>
        private void ApplyLevelAccent(LevelData lvl)
        {
            if (lvl == null || lvl.theme == null || _accentLevel == lvl || _hudProgressFill == null) return;
            _accentLevel = lvl;
            _hudProgressFill.style.backgroundColor = lvl.theme.uiAccent;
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

        /// <summary>Gemmes ramassées, aliens restants et chaîne de combo (masqués quand ils ne servent pas).</summary>
        public void UpdateHudExtras(int gemsCollected, int gemsTotal, int enemiesLeft, int enemiesTotal,
                                    int comboMultiplier, int nextMultiplier, float comboRemaining01)
        {
            SetVisible(_hudGems, gemsTotal > 0);
            if (_hudGems != null && gemsTotal > 0) _hudGems.text = $"♦ {gemsCollected} / {gemsTotal}";

            SetVisible(_hudAliens, enemiesTotal > 0);
            if (_hudAliens != null && enemiesTotal > 0)
                _hudAliens.text = enemiesLeft > 0 ? $"Aliens : {enemiesLeft} / {enemiesTotal}" : "Aliens éliminés !";

            bool combo = comboMultiplier > 0;
            SetVisible(_hudCombo, combo);
            if (!combo) return;
            if (_hudComboLabel != null) _hudComboLabel.text = comboMultiplier > 1 ? $"COMBO ×{comboMultiplier}" : "ENCHAÎNEZ !";
            if (_hudComboNext != null) _hudComboNext.text = $"prochain forage ×{nextMultiplier}";
            if (_hudComboFill != null) _hudComboFill.style.width = Length.Percent(Mathf.Clamp01(comboRemaining01) * 100f);
        }

        /// <summary>Dernières secondes du chrono : texte rouge qui pulse et tic-tac à chaque seconde.</summary>
        private void UpdateTimerWarning(bool showTimer, float remaining)
        {
            if (_hudTimer == null) return;
            float limit = session.Config != null ? session.Config.timerWarningSeconds : 0f;
            bool warn = showTimer && session.IsPlaying && remaining > 0f && remaining <= limit;
            _hudTimer.EnableInClassList("hud-timer-warning", warn);
            if (!warn)
            {
                _hudTimer.style.scale = StyleKeyword.Null;
                _lastTickSecond = -1;
                return;
            }
            int second = Mathf.CeilToInt(remaining);
            if (second != _lastTickSecond)
            {
                _lastTickSecond = second;
                SfxPlayer.Play(SfxId.Tick);
            }
            float frac = remaining - Mathf.Floor(remaining);
            float s = 1f + 0.2f * Mathf.Max(0f, frac * 2f - 1f);
            _hudTimer.style.scale = new Scale(new Vector2(s, s));
        }

        // ---------- Écrans ----------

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
            Button play = _root?.Q<Button>("btn-title-play");
            LevelData target = ChoosePlayTarget(p);
            if (play != null) play.text = target != null ? $"Jouer  —  niveau {target.levelId}" : "Jouer";
            SetScreenVisibility(title: true);
            SetVisible(_titleOptions, false);
            ShowAstronaut(true);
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
            FillGoals(_pauseGoals, session != null ? session.GetStarGoals() : null, false);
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
            SetVisible(_victoryRecord, false);
            SetVisible(_victoryBreakdown, false);
            SetVisible(_victoryGoals, false);
            SetVisible(_btnVictoryNext, hasNextLevel);
            SetScreenVisibility(hud: true, victory: true);
            _victoryShownAt = Time.unscaledTime;
            FocusButton(hasNextLevel ? "btn-victory-next" : "btn-victory-retry");
        }

        /// <summary>Détail du score, record et conditions des étoiles, sous les étoiles de la victoire.</summary>
        public void ShowVictoryDetails(VictoryBreakdown b)
        {
            if (b == null) return;
            SetVisible(_victoryRecord, b.IsNewRecord);
            if (_victoryBreakdown != null)
            {
                _victoryBreakdown.Clear();
                AddBreakdownRow("Taille de la planète", "+" + b.AreaScore.ToString("F0"));
                if (b.EnemyScore > 0f) AddBreakdownRow("Aliens éliminés", "+" + b.EnemyScore.ToString("F0"));
                if (b.GemsTotal > 0) AddBreakdownRow($"Gemmes ♦ {b.GemsCollected} / {b.GemsTotal}", "+" + b.GemScore.ToString("F0"));
                if (b.BonusScore > 0f) AddBreakdownRow("Serre nettoyée", "+" + b.BonusScore.ToString("F0"));
                if (b.TimeBonus > 0f) AddBreakdownRow("Bonus de temps", "+" + b.TimeBonus.ToString("F0"));
                if (b.BestCombo > 1) AddBreakdownRow("Meilleur combo", $"×{b.BestCombo}");
                SetVisible(_victoryBreakdown, true);
            }
            FillGoals(_victoryGoals, b.Goals, true);
        }

        public void ShowDefeat(string reason)
        {
            _screen = ScreenState.Defeat;
            if (_defeatReason != null) _defeatReason.text = string.IsNullOrEmpty(reason) ? "Plus de vies." : reason;
            SetScreenVisibility(hud: true, defeat: true);
            FocusButton("btn-defeat-retry");
        }

        /// <summary>Grande bannière au centre-haut de l'écran (début de niveau, annonce), en fondu.</summary>
        public void ShowBanner(string title, string subtitle, float duration)
        {
            if (_banner == null) return;
            if (_bannerTitle != null) _bannerTitle.text = title;
            if (_bannerSubtitle != null)
            {
                _bannerSubtitle.text = subtitle ?? string.Empty;
                SetVisible(_bannerSubtitle, !string.IsNullOrEmpty(subtitle));
            }
            _bannerAge = 0f;
            _bannerDuration = Mathf.Max(0.6f, duration);
            SetVisible(_banner, true);
            UpdateBanner(0f);
        }

        private void AddBreakdownRow(string label, string value)
        {
            var row = new VisualElement { pickingMode = PickingMode.Ignore };
            row.AddToClassList("breakdown-row");
            var l = new Label(label) { pickingMode = PickingMode.Ignore };
            l.AddToClassList("breakdown-label");
            var v = new Label(value) { pickingMode = PickingMode.Ignore };
            v.AddToClassList("breakdown-value");
            row.Add(l);
            row.Add(v);
            _victoryBreakdown.Add(row);
        }

        /// <summary>Liste des étoiles : ★ gagnée ou encore possible, ☆ manquée.</summary>
        private static void FillGoals(VisualElement container, IReadOnlyList<StarGoal> goals, bool final)
        {
            if (container == null) return;
            container.Clear();
            bool any = goals != null && goals.Count > 0;
            SetVisible(container, any);
            if (!any) return;
            foreach (StarGoal g in goals)
            {
                bool lit = final ? g.Achieved : !g.Failed;
                var row = new Label((lit ? "★  " : "☆  ") + g.Label) { pickingMode = PickingMode.Ignore };
                row.AddToClassList("goal-row");
                if (final) row.AddToClassList(g.Achieved ? "goal-achieved" : "goal-failed");
                else if (g.Failed) row.AddToClassList("goal-failed");
                container.Add(row);
            }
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
                float best = progress.GetBestScore(ld.levelId);

                var card = new Button { name = "level-card-" + ld.levelId };
                card.AddToClassList("level-card");
                if (!unlocked)
                {
                    card.AddToClassList("level-card-locked");
                    card.SetEnabled(false);
                }

                var idLabel = new Label($"MONDE {ld.levelId}") { pickingMode = PickingMode.Ignore };
                idLabel.AddToClassList("level-card-id");
                if (ld.theme != null)
                {
                    // Pastille de la couleur du feuillage, en haut à droite de la carte.
                    var swatch = new VisualElement { pickingMode = PickingMode.Ignore };
                    swatch.AddToClassList("level-card-swatch");
                    swatch.style.backgroundColor = ld.theme.uiAccent;
                    card.Add(swatch);
                }
                var nameLabel = new Label(ld.displayName) { pickingMode = PickingMode.Ignore };
                nameLabel.AddToClassList("level-card-name");

                string objTag = ld.hasCore ? $"Cœur + {FirstPercent(ld):F0} %" : $"Objectif {FirstPercent(ld):F0} %";
                if (ld.timeLimit > 0) objTag += $"  •  {ld.timeLimit:F0} s";
                if (stars > 0 && best > 0f) objTag += $"  •  Record {best:F0}";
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
                        SfxPlayer.Play(SfxId.Click);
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

        // ---------- Événements de la partie ----------

        private void OnSessionEnded(GameSession.Outcome outcome)
        {
            SetCoachStep(-1);
            if (outcome == GameSession.Outcome.Won)
            {
                bool hasNext = session.Level != null && session.Level.nextLevel != null;
                ShowVictory(session.Stars, session.Score, session.Drills, hasNext);
                ShowVictoryDetails(new VictoryBreakdown
                {
                    AreaScore = session.AreaScore,
                    EnemyScore = session.EnemyScore,
                    GemScore = session.GemScore,
                    BonusScore = session.BonusScore,
                    TimeBonus = session.TimeBonus,
                    BestCombo = session.BestCombo,
                    GemsCollected = session.GemsCollected,
                    GemsTotal = session.GemsTotal,
                    IsNewRecord = session.IsNewRecord,
                    Goals = session.GetStarGoals(),
                });
            }
            else if (outcome == GameSession.Outcome.Lost)
            {
                ShowDefeat(session.DefeatReason);
            }
        }

        private void OnAnnounced(string title, string subtitle) => ShowBanner(title, subtitle, 2.4f);

        private void OnLivesChanged(int lives) => _flashTimer = FlashDuration;

        private void OnScorePopupSpawned(Vector3 worldPos, string text) => SpawnPopup(worldPos, text, null);

        private void OnWarningPopupSpawned(Vector3 worldPos, string text) => SpawnPopup(worldPos, text, "warning-popup");

        private void SpawnPopup(Vector3 worldPos, string text, string extraClass)
        {
            if (_popupLayer == null) return;
            var lbl = new Label(text) { pickingMode = PickingMode.Ignore };
            lbl.AddToClassList("score-popup");
            if (extraClass != null) lbl.AddToClassList(extraClass);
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
                p.Element.style.left = panelPos.x - 160f;
                p.Element.style.top = panelPos.y - 30f - rise;
                p.Element.style.width = 320f;
                p.Element.style.opacity = 1f - Mathf.Clamp01((age - PopupDuration * 0.6f) / (PopupDuration * 0.4f));
            }
        }

        private void UpdateFlash()
        {
            if (_damageFlash == null) return;
            if (_flashTimer > 0f) _flashTimer -= Time.unscaledDeltaTime;
            _damageFlash.style.opacity = Mathf.Clamp01(_flashTimer / FlashDuration);
        }

        /// <param name="dt">Temps écoulé depuis l'image précédente, plafonné : un à-coup ne fait pas disparaître la bannière avant qu'on l'ait vue.</param>
        private void UpdateBanner(float dt)
        {
            if (_banner == null || _banner.ClassListContains(HiddenClass)) return;
            _bannerAge += dt;
            float age = _bannerAge;
            if (age >= _bannerDuration || _screen != ScreenState.Hud)
            {
                SetVisible(_banner, false);
                return;
            }
            float alpha = Mathf.Min(Mathf.Clamp01(age / BannerFade), Mathf.Clamp01((_bannerDuration - age) / BannerFade));
            _banner.style.opacity = alpha;
            float s = 0.92f + 0.08f * Mathf.Clamp01(age / BannerFade);
            _banner.style.scale = new Scale(new Vector2(s, s));
        }

        /// <summary>Les étoiles de la victoire arrivent en grand puis se posent.</summary>
        private void UpdateVictoryPop()
        {
            if (_victoryStars == null || _screen != ScreenState.Victory) return;
            float k = Mathf.Clamp01((Time.unscaledTime - _victoryShownAt) / 0.45f);
            float s = 1f + 0.6f * (1f - k) * (1f - k);
            _victoryStars.style.scale = new Scale(new Vector2(s, s));
        }

        // ---------- Début de niveau et tutoriel ----------

        /// <summary>Quand la partie démarre vraiment (après l'arrivée et le message du Chef) : bannière du niveau.</summary>
        private void UpdateLevelStart()
        {
            if (_levelBannerShown) return;
            // Attend que la partie tourne vraiment : le message du Chef démarre une image après la fin de l'arrivée.
            _playingFor = session.IsPlaying ? _playingFor + Time.unscaledDeltaTime : 0f;
            if (_playingFor < 0.3f) return;
            _levelBannerShown = true;
            LevelData lvl = session.Level;
            if (lvl == null) return;
            ShowBanner($"NIVEAU {lvl.levelId}", $"{lvl.displayName}  —  {ObjectiveSentence(lvl)}", 3.4f);
            StartCoachIfNeeded();
        }

        private string ObjectiveSentence(LevelData lvl)
        {
            string s = $"Taillez {session.TargetPercent:F0} % de la planète";
            if (lvl.hasCore) s += " sans toucher au cœur";
            if (lvl.timeLimit > 0) s += $" en moins de {lvl.timeLimit:F0} s";
            return s;
        }

        /// <summary>Tutoriel : niveau 1-1, tant qu'il n'a jamais été réussi.</summary>
        private void StartCoachIfNeeded()
        {
            LevelData lvl = session.Level;
            if (lvl == null || lvl.levelId != PlayerProgress.FirstLevelId) return;
            if (SaveSystem.Current.GetStars(lvl.levelId) > 0) return;
            _player = FindAnyObjectByType<PlayerController>();
            _coachWalked = 0f;
            _coachLastArc = double.NaN;
            SetCoachStep(0);
        }

        private string CoachText(int step)
        {
            float window = session != null && session.Config != null ? session.Config.comboWindow : 3f;
            switch (step)
            {
                case 0: return "Marchez sur la planète : Q / D, ← / → ou stick gauche.";
                case 1: return "Forez avec Espace (A) : la galerie traverse la planète, puis les deux morceaux se ressoudent.";
                case 2: return $"Enchaînez les forages en moins de {window:0.#} s : chaque forage du combo multiplie vos points !";
                case 3: return "Saut-fusée : Maj (B / LB). Les gemmes ♦ flottent trop haut pour être attrapées en marchant.";
                case 4: return "Les aliens blessent au contact : sautez par-dessus, ou forez sous leurs pieds pour les éliminer !";
                default: return $"Objectif : taillez {(session != null ? session.TargetPercent : 0f):F0} % de la planète. À vous de jouer !";
            }
        }

        private void SetCoachStep(int step)
        {
            _coachTime = 0f;
            if (step < 0 || step >= CoachStepCount)
            {
                _coachIndex = -1;
                SetVisible(_coach, false);
                return;
            }
            _coachIndex = step;
            if (_coachStep != null) _coachStep.text = $"ASTUCE {step + 1} / {CoachStepCount}";
            if (_coachText != null) _coachText.text = CoachText(step);
            SetVisible(_coach, true);
        }

        private void UpdateCoach()
        {
            if (_coachIndex < 0 || !session.IsPlaying) return;
            _coachTime += Time.deltaTime;
            if (_player == null) _player = FindAnyObjectByType<PlayerController>();
            if (_player != null)
            {
                double arc = _player.ArcLength;
                if (!double.IsNaN(_coachLastArc))
                {
                    double d = System.Math.Abs(arc - _coachLastArc);
                    if (d < 1.0) _coachWalked += (float)d; // un saut d'abscisse (tour complet, forage) ne compte pas
                }
                _coachLastArc = arc;
            }

            bool done;
            switch (_coachIndex)
            {
                case 0: done = _coachWalked > 2f; break;
                case 1: done = session.Drills > 0; break;
                case 2: done = session.BestCombo >= 2 || _coachTime > 10f; break;
                case 3: done = (_player != null && _player.IsJumping) || session.GemsCollected > 0; break;
                case 4: done = session.EnemiesLeft < session.EnemiesTotal || session.EnemiesTotal == 0 || _coachTime > 9f; break;
                default: done = _coachTime > 6f; break;
            }
            if (done && _coachTime > 1.2f)
            {
                SetCoachStep(_coachIndex + 1);
                SfxPlayer.Play(SfxId.Click, 1.3f);
            }
        }

        // ---------- Utilitaires ----------

        private void SetScreenVisibility(bool hud = false, bool title = false, bool levelSelect = false,
                                         bool pause = false, bool victory = false, bool defeat = false)
        {
            DockOptionsHome();
            SetVisible(_hudLayer, hud);
            SetVisible(_titleOverlay, title);
            if (!title) ShowAstronaut(false);
            SetVisible(_levelSelectOverlay, levelSelect);
            SetVisible(_pauseOverlay, pause);
            SetVisible(_victoryOverlay, victory);
            SetVisible(_defeatOverlay, defeat);
            if (!hud) SetVisible(_banner, false);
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
