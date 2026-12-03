using System;
using System.Collections.Generic;
using Topiaire.Gameplay;
using Topiaire.Gameplay.Config;
using UnityEngine;
using UnityEngine.UIElements;

namespace Topiaire.UI
{
    /// <summary>
    /// Briefing de début de partie : un smartphone monte du bas de l'écran en vibrant, la messagerie affiche
    /// « Le Chef » en train d'écrire puis ses messages un par un (ordre : se débarrasser des aliens au plus vite),
    /// et le téléphone redescend et disparaît. Le jeu attend pendant ce temps (<see cref="GameSession.IsBriefing"/>).
    /// Seulement au début des niveaux qui le demandent (<see cref="LevelData.chiefBriefing"/> : le tutoriel), et pas
    /// quand on recommence le même. Espace / Entrée / A ou un clic : accélère,
    /// puis referme.
    /// </summary>
    [DefaultExecutionOrder(60)]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(UIDocument))]
    public sealed class ChiefPhoneMessage : MonoBehaviour
    {
        [SerializeField] private string senderName = "Le Chef";
        [SerializeField] [TextArea] private string[] messages =
        {
            "Astronaute, ici le Chef.",
            "Des aliens ont envahi la serre ! Débarrasse-toi d'eux au plus vite.",
            "Pas de quartier. Je compte sur toi.",
        };
        [Tooltip("Durée de l'indicateur « en train d'écrire » avant chaque message (s).")]
        [SerializeField] private float typingSeconds = 0.9f;
        [Tooltip("Temps laissé pour lire après le dernier message avant que le téléphone ne reparte (s).")]
        [SerializeField] private float readSeconds = 3.2f;
        [SerializeField] private float slideSeconds = 0.45f;

        /// <summary>Dernier niveau joué dont le message a été lu, ou qui n'en a pas : le téléphone ne revient pas quand on
        /// recommence le même niveau (R, défaite).</summary>
        private static LevelData _lastShownLevel;

        /// <summary>Remise à zéro à chaque lancement (l'éditeur peut garder les statiques entre deux sessions Play).</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => _lastShownLevel = null;

        private enum Phase { Idle, SlideIn, Messages, Reading, SlideOut, Done }

        private Phase _phase = Phase.Idle;
        private float _t;
        private int _shown;
        private bool _skipRequested;

        private VisualElement _overlay, _phone, _thread, _typing;
        private readonly List<Label> _typingDots = new List<Label>();

        private void Update()
        {
            GameSession session = GameSession.Current;
            if (session == null) return;

            if (_phase == Phase.Idle)
            {
                if (session.Level == _lastShownLevel || session.IsInMenu || session.State != GameSession.Outcome.Playing) return;
                if (session.Level == null || !session.Level.chiefBriefing)
                {
                    _lastShownLevel = session.Level;
                    return;
                }
                if (!Build()) return;
                session.SetBriefing(true);
                Enter(Phase.SlideIn);
                return;
            }
            if (_phase == Phase.Done) return;

            float dt = Time.unscaledDeltaTime;
            _t += dt;
            bool pressed = GameSession.ContinuePressedThisFrame() || _skipRequested;
            _skipRequested = false;

            switch (_phase)
            {
                case Phase.SlideIn:
                {
                    float u = Mathf.Clamp01(_t / slideSeconds);
                    float e = 1f - Mathf.Pow(1f - u, 3f);
                    // Arrivée par le bas, en fondu.
                    SetPhone((1f - e) * 110f, 0f, e);
                    if (u >= 1f) Enter(Phase.Messages);
                    break;
                }
                case Phase.Messages:
                {
                    if (_shown >= messages.Length) { Enter(Phase.Reading); break; }
                    // Vibration courte à l'arrivée du premier message.
                    float buzz = _shown == 0 && _t < 0.35f ? Mathf.Sin(_t * 90f) * 6f * (1f - _t / 0.35f) : 0f;
                    SetPhone(0f, buzz, 1f);
                    AnimateTypingDots();
                    if (pressed)
                    {
                        while (_shown < messages.Length) AddBubble(messages[_shown++]);
                        Enter(Phase.Reading);
                    }
                    else if (_t >= typingSeconds + Mathf.Min(1.2f, 0.02f * messages[_shown].Length))
                    {
                        AddBubble(messages[_shown++]);
                        _t = 0f;
                        if (_shown >= messages.Length) Enter(Phase.Reading);
                    }
                    break;
                }
                case Phase.Reading:
                    SetPhone(0f, 0f, 1f);
                    if (pressed || _t >= readSeconds) Enter(Phase.SlideOut);
                    break;
                case Phase.SlideOut:
                {
                    float u = Mathf.Clamp01(_t / slideSeconds);
                    float e = u * u * u;
                    SetPhone(e * 110f, 0f, 1f - u);
                    if (u >= 1f)
                    {
                        _overlay.RemoveFromHierarchy();
                        session.SetBriefing(false);
                        // Marqué vu seulement une fois lu : un rechargement de scène pendant l'affichage le relance.
                        _lastShownLevel = session.Level;
                        Enter(Phase.Done);
                    }
                    break;
                }
            }
        }

        private void OnDisable()
        {
            // Rechargement de scène pendant le message : ne jamais laisser la partie bloquée.
            if (_phase != Phase.Idle && _phase != Phase.Done) GameSession.Current?.SetBriefing(false);
        }

        private void Enter(Phase p)
        {
            _phase = p;
            _t = 0f;
            if (_typing != null) _typing.style.display = p == Phase.Messages ? DisplayStyle.Flex : DisplayStyle.None;
        }

        /// <summary>offsetPct : décalage vertical en % de la hauteur du téléphone ; alpha : opacité de l'ensemble.</summary>
        private void SetPhone(float offsetPct, float buzzPx, float alpha)
        {
            _phone.style.translate = new Translate(new Length(buzzPx, LengthUnit.Pixel), new Length(offsetPct, LengthUnit.Percent));
            _phone.style.rotate = new Rotate(new Angle(buzzPx * 0.25f, AngleUnit.Degree));
            _overlay.style.opacity = alpha;
        }

        private void AnimateTypingDots()
        {
            for (int i = 0; i < _typingDots.Count; i++)
            {
                float a = 0.35f + 0.65f * Mathf.Max(0f, Mathf.Sin(Time.unscaledTime * 7f - i * 0.9f));
                _typingDots[i].style.opacity = a;
            }
        }

        // ───────────────────────────── Construction ─────────────────────────────

        private bool Build()
        {
            var doc = GetComponent<UIDocument>();
            VisualElement root = doc != null ? doc.rootVisualElement : null;
            if (root == null) return false;

            _overlay = new VisualElement { name = "chief-phone-overlay", pickingMode = PickingMode.Position };
            Fill(_overlay);
            _overlay.style.backgroundColor = new Color(0.01f, 0.02f, 0.04f, 0.55f);
            // Téléphone dans le coin bas droit, au-dessus de la barre d'aide.
            _overlay.style.alignItems = Align.FlexEnd;
            _overlay.style.justifyContent = Justify.FlexEnd;
            _overlay.style.paddingRight = 36;
            _overlay.style.paddingBottom = 64;
            _overlay.RegisterCallback<PointerDownEvent>(_ => _skipRequested = true);

            // Coque du téléphone : bords arrondis, cadre métallique sombre, ombre portée simulée.
            _phone = new VisualElement { name = "chief-phone" };
            _phone.style.width = 300;
            _phone.style.height = 560;
            Round(_phone, 52);
            _phone.style.backgroundColor = new Color(0.05f, 0.05f, 0.06f);
            Border(_phone, 7, new Color(0.30f, 0.31f, 0.34f));
            Pad(_phone, 9);
            _overlay.Add(_phone);

            // Boutons latéraux.
            AddSideButton(_phone, -12, 120, 70);
            AddSideButton(_phone, -12, 200, 46);
            AddSideButton(_phone, 286, 150, 90);

            var screen = new VisualElement { name = "chief-phone-screen" };
            screen.style.flexGrow = 1;
            Round(screen, 42);
            screen.style.backgroundColor = new Color(0.06f, 0.09f, 0.13f);
            screen.style.overflow = Overflow.Hidden;
            _phone.Add(screen);

            // Barre d'état + îlot de caméra.
            var status = Row();
            status.style.justifyContent = Justify.SpaceBetween;
            status.style.paddingLeft = 26;
            status.style.paddingRight = 24;
            status.style.paddingTop = 12;
            status.style.height = 40;
            status.Add(Text(DateTime.Now.ToString("HH:mm"), 14, Color.white, true));
            var island = new VisualElement();
            island.style.width = 92;
            island.style.height = 26;
            Round(island, 13);
            island.style.backgroundColor = Color.black;
            status.Add(island);
            status.Add(Text("5G  ▮▮▮", 12, Color.white, true));
            screen.Add(status);

            // En-tête de conversation.
            var header = Row();
            header.style.paddingLeft = 16;
            header.style.paddingTop = 8;
            header.style.paddingBottom = 10;
            header.style.borderBottomWidth = 1;
            header.style.borderBottomColor = new Color(1f, 1f, 1f, 0.08f);
            var avatar = new VisualElement();
            avatar.style.width = 44;
            avatar.style.height = 44;
            Round(avatar, 22);
            avatar.style.backgroundColor = new Color(0.90f, 0.42f, 0.14f);
            avatar.style.alignItems = Align.Center;
            avatar.style.justifyContent = Justify.Center;
            avatar.Add(Text("C", 22, Color.white, true));
            header.Add(avatar);
            var who = new VisualElement();
            who.style.marginLeft = 12;
            who.Add(Text(senderName, 18, Color.white, true));
            who.Add(Text("en ligne", 12, new Color(0.45f, 0.85f, 0.55f), false));
            header.Add(who);
            screen.Add(header);

            // Fil de messages.
            _thread = new VisualElement { name = "chief-phone-thread" };
            _thread.style.flexGrow = 1;
            _thread.style.justifyContent = Justify.FlexEnd;
            Pad(_thread, 14);
            screen.Add(_thread);

            _typing = Bubble(null);
            _typing.style.flexDirection = FlexDirection.Row;
            for (int i = 0; i < 3; i++)
            {
                var dot = Text("●", 14, new Color(0.75f, 0.80f, 0.86f), true);
                dot.style.marginRight = 3;
                _typingDots.Add(dot);
                _typing.Add(dot);
            }
            _thread.Add(_typing);

            // Barre de saisie factice + consigne.
            var input = Row();
            input.style.marginLeft = 14;
            input.style.marginRight = 14;
            input.style.marginBottom = 8;
            input.style.height = 38;
            Round(input, 19);
            input.style.backgroundColor = new Color(1f, 1f, 1f, 0.07f);
            input.style.paddingLeft = 14;
            input.Add(Text("Message…", 13, new Color(1f, 1f, 1f, 0.35f), false));
            screen.Add(input);
            var hint = Text("Espace / A : continuer", 12, new Color(1f, 1f, 1f, 0.5f), false);
            hint.style.unityTextAlign = TextAnchor.MiddleCenter;
            hint.style.marginBottom = 8;
            screen.Add(hint);
            var bar = new VisualElement();
            bar.style.width = 120;
            bar.style.height = 5;
            Round(bar, 3);
            bar.style.backgroundColor = new Color(1f, 1f, 1f, 0.7f);
            bar.style.alignSelf = Align.Center;
            bar.style.marginBottom = 8;
            screen.Add(bar);

            root.Add(_overlay);
            SetPhone(110f, 0f, 0f);
            return true;
        }

        private void AddBubble(string text)
        {
            VisualElement b = Bubble(text);
            _thread.Insert(_thread.IndexOf(_typing), b);
        }

        private static VisualElement Bubble(string text)
        {
            var b = new VisualElement();
            b.style.alignSelf = Align.FlexStart;
            b.style.maxWidth = new Length(84, LengthUnit.Percent);
            b.style.backgroundColor = new Color(0.16f, 0.21f, 0.28f);
            b.style.borderTopLeftRadius = 6;
            b.style.borderTopRightRadius = 18;
            b.style.borderBottomLeftRadius = 18;
            b.style.borderBottomRightRadius = 18;
            b.style.paddingLeft = 12;
            b.style.paddingRight = 12;
            b.style.paddingTop = 8;
            b.style.paddingBottom = 8;
            b.style.marginBottom = 8;
            if (text != null)
            {
                var l = Text(text, 16, new Color(0.95f, 0.96f, 0.98f), false);
                l.style.whiteSpace = WhiteSpace.Normal;
                b.Add(l);
            }
            return b;
        }

        private static void AddSideButton(VisualElement phone, float left, float top, float height)
        {
            var btn = new VisualElement();
            btn.style.position = Position.Absolute;
            btn.style.left = left;
            btn.style.top = top;
            btn.style.width = 5;
            btn.style.height = height;
            Round(btn, 2);
            btn.style.backgroundColor = new Color(0.26f, 0.27f, 0.30f);
            phone.Add(btn);
        }

        private static Label Text(string s, float size, Color c, bool bold)
        {
            var l = new Label(s);
            l.style.fontSize = size;
            l.style.color = c;
            l.style.unityFontStyleAndWeight = bold ? FontStyle.Bold : FontStyle.Normal;
            l.style.marginLeft = 0;
            l.style.marginRight = 0;
            l.style.paddingLeft = 0;
            l.style.paddingRight = 0;
            return l;
        }

        private static VisualElement Row()
        {
            var r = new VisualElement();
            r.style.flexDirection = FlexDirection.Row;
            r.style.alignItems = Align.Center;
            return r;
        }

        private static void Fill(VisualElement e)
        {
            e.style.position = Position.Absolute;
            e.style.left = 0;
            e.style.right = 0;
            e.style.top = 0;
            e.style.bottom = 0;
        }

        private static void Round(VisualElement e, float r)
        {
            e.style.borderTopLeftRadius = r;
            e.style.borderTopRightRadius = r;
            e.style.borderBottomLeftRadius = r;
            e.style.borderBottomRightRadius = r;
        }

        private static void Border(VisualElement e, float w, Color c)
        {
            e.style.borderLeftWidth = w;
            e.style.borderRightWidth = w;
            e.style.borderTopWidth = w;
            e.style.borderBottomWidth = w;
            e.style.borderLeftColor = c;
            e.style.borderRightColor = c;
            e.style.borderTopColor = c;
            e.style.borderBottomColor = c;
        }

        private static void Pad(VisualElement e, float p)
        {
            e.style.paddingLeft = p;
            e.style.paddingRight = p;
            e.style.paddingTop = p;
            e.style.paddingBottom = p;
        }
    }
}
