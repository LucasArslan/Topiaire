using System;

namespace Topiaire.Gameplay
{
    /// <summary>États du forage (CdC §5.6).</summary>
    public enum DrillState
    {
        /// <summary>Repos : le joueur marche, un forage peut commencer.</summary>
        Walking,
        /// <summary>La galerie se creuse de l'entrée à la sortie.</summary>
        Drilling,
        /// <summary>La planète se sépare : galerie et éclats disparaissent.</summary>
        Splitting,
        /// <summary>Les morceaux se rapprochent (ease-in) ; secousse à l'impact, puis forme finale appliquée.</summary>
        Closing,
    }

    /// <summary>
    /// Machine à états du forage, sans Unity (testable) : Walking → Drilling → Splitting → Closing → Walking.
    /// La géométrie est calculée avant (<see cref="DrillPlan"/>) ; la machine ne fait que cadencer l'animation.
    /// Un pas de temps trop long traverse plusieurs états dans l'ordre (aucun état sauté, aucun événement perdu).
    /// </summary>
    public sealed class DrillStateMachine
    {
        private readonly float _drilling, _splitting, _closing;

        public DrillStateMachine(float drillingDuration, float splittingDuration, float closingDuration)
        {
            _drilling = Math.Max(0f, drillingDuration);
            _splitting = Math.Max(0f, splittingDuration);
            _closing = Math.Max(0f, closingDuration);
        }

        public DrillState State { get; private set; } = DrillState.Walking;
        public bool IsBusy => State != DrillState.Walking;
        public DrillPlan Plan { get; private set; }

        /// <summary>Temps écoulé dans l'état courant (s).</summary>
        public float StateTime { get; private set; }

        /// <summary>Avancement 0 → 1 dans l'état courant (1 pour un état de durée nulle).</summary>
        public float Progress
        {
            get
            {
                float d = Duration(State);
                return d <= 0f ? 1f : Math.Min(1f, StateTime / d);
            }
        }

        /// <summary>Entrée dans un état (après le changement).</summary>
        public event Action<DrillState> Entered;

        /// <summary>Fin de Closing : les morceaux se touchent (secousse), juste avant <see cref="Completed"/>.</summary>
        public event Action<DrillPlan> Impact;

        /// <summary>Fin du forage : le plan doit être appliqué à la planète. La machine est revenue à Walking.</summary>
        public event Action<DrillPlan> Completed;

        public float Duration(DrillState state)
        {
            switch (state)
            {
                case DrillState.Drilling: return _drilling;
                case DrillState.Splitting: return _splitting;
                case DrillState.Closing: return _closing;
                default: return 0f;
            }
        }

        /// <summary>Ease-in quadratique (Closing) : les morceaux accélèrent jusqu'au choc.</summary>
        public static float EaseIn(float p) => p * p;

        /// <summary>Démarre un forage accepté ; refusé si un forage est déjà en cours.</summary>
        public bool Begin(DrillPlan plan)
        {
            if (IsBusy || plan == null || !plan.IsAccepted) return false;
            Plan = plan;
            Enter(DrillState.Drilling);
            return true;
        }

        /// <summary>Avance de <paramref name="dt"/> secondes.</summary>
        public void Tick(float dt)
        {
            if (!IsBusy) return;
            StateTime += Math.Max(0f, dt);
            while (IsBusy && StateTime >= Duration(State))
            {
                float rest = StateTime - Duration(State);
                switch (State)
                {
                    case DrillState.Drilling:
                        Enter(DrillState.Splitting);
                        break;
                    case DrillState.Splitting:
                        Enter(DrillState.Closing);
                        break;
                    default:
                        Finish();
                        return;
                }
                StateTime = rest;
            }
        }

        /// <summary>Termine immédiatement le forage en cours (les événements sont émis).</summary>
        public void Skip()
        {
            if (!IsBusy) return;
            while (State != DrillState.Closing) Enter(State + 1);
            Finish();
        }

        private void Finish()
        {
            DrillPlan plan = Plan;
            Impact?.Invoke(plan);
            Plan = null;
            Enter(DrillState.Walking);
            Completed?.Invoke(plan);
        }

        private void Enter(DrillState state)
        {
            State = state;
            StateTime = 0f;
            Entered?.Invoke(state);
        }
    }
}
