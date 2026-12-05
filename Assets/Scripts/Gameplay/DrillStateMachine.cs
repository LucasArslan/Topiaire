using System;

namespace Topiaire.Gameplay
{
    // États du forage.
    public enum DrillState
    {
        // Repos : le joueur marche, un forage peut commencer.
        Walking,
        // La galerie se creuse de l'entrée à la sortie.
        Drilling,
        // La planète se sépare : galerie et éclats disparaissent.
        Splitting,
        // Les morceaux se rapprochent (ease-in) ; secousse à l'impact, puis forme finale appliquée.
        Closing,
    }

    // Machine à états du forage, sans Unity (testable) : Walking -> Drilling -> Splitting -> Closing -> Walking.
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

        // Temps écoulé dans l'état courant (s).
        public float StateTime { get; private set; }

        // Avancement 0 -> 1 dans l'état courant (1 pour un état de durée nulle).
        public float Progress
        {
            get
            {
                float d = Duration(State);
                return d <= 0f ? 1f : Math.Min(1f, StateTime / d);
            }
        }

        // Entrée dans un état (après le changement).
        public event Action<DrillState> Entered;

        // Fin de Closing : les morceaux se touchent (secousse), juste avant Completed.
        public event Action<DrillPlan> Impact;

        // Fin du forage : le plan doit être appliqué à la planète. La machine est revenue à Walking.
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

        // Ease-in quadratique (Closing) : les morceaux accélèrent jusqu'au choc.
        public static float EaseIn(float p) => p * p;

        // Démarre un forage accepté ; refusé si un forage est déjà en cours.
        public bool Begin(DrillPlan plan)
        {
            if (IsBusy || plan == null || !plan.IsAccepted) return false;
            Plan = plan;
            Enter(DrillState.Drilling);
            return true;
        }

        // Avance de dt secondes.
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

        // Termine immédiatement le forage en cours (les événements sont émis).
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
