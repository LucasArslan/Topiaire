using System;
using System.Collections.Generic;

namespace Topiaire.Core
{
    /// <summary>
    /// État de la partie lu par les objectifs : aire initiale A0, aire courante A, présence du noyau.
    /// </summary>
    public readonly struct ObjectiveState
    {
        public readonly double InitialArea;
        public readonly double CurrentArea;
        public readonly bool CorePresent;

        public ObjectiveState(double initialArea, double currentArea, bool corePresent)
        {
            InitialArea = initialArea;
            CurrentArea = currentArea;
            CorePresent = corePresent;
        }

        /// <summary>Pourcentage de A0 détruit : 100 · (A0 − A) / A0 (peut baisser avec la repousse). 0 si A0 ≤ 0.</summary>
        public double DestroyedPercent => InitialArea > 0 ? 100.0 * (InitialArea - CurrentArea) / InitialArea : 0;
    }

    /// <summary>Objectif d'un niveau (CdC §3). Tous les objectifs d'un niveau doivent être satisfaits.</summary>
    public abstract class LevelObjective
    {
        /// <summary>Avancement dans [0, 1].</summary>
        public abstract double Progress(in ObjectiveState state);

        public abstract bool IsSatisfied(in ObjectiveState state);

        /// <summary>Vrai si l'objectif ne peut plus être atteint (défaite).</summary>
        public virtual bool IsFailed(in ObjectiveState state) => false;
    }

    /// <summary>
    /// Objectif « % détruit » (CdC §3.1) : Acible = A0 · (1 − p / 100) ; progression = (A0 − A) / (A0 − Acible),
    /// bornée à [0, 1] ; satisfait quand A ≤ Acible.
    /// </summary>
    public class PercentObjective : LevelObjective
    {
        /// <summary>Pourcentage p de l'aire initiale à détruire, dans [0, 100[.</summary>
        public double TargetPercent { get; }

        public PercentObjective(double targetPercent)
        {
            if (!(targetPercent >= 0 && targetPercent < 100))
                throw new ArgumentOutOfRangeException(nameof(targetPercent), targetPercent, "Pourcentage attendu dans [0, 100[.");
            TargetPercent = targetPercent;
        }

        public double TargetArea(double initialArea) => initialArea * (1 - TargetPercent / 100.0);

        public override double Progress(in ObjectiveState state)
        {
            double toDestroy = state.InitialArea - TargetArea(state.InitialArea);
            if (toDestroy <= 0) return 1;
            double p = (state.InitialArea - state.CurrentArea) / toDestroy;
            return p < 0 ? 0 : p > 1 ? 1 : p;
        }

        public override bool IsSatisfied(in ObjectiveState state) => state.CurrentArea <= TargetArea(state.InitialArea);
    }

    /// <summary>
    /// Objectif « Cœur » (CdC §3.2) : détruire p % de l'aire sans perdre le noyau. Le noyau ne peut pas partir dans
    /// un morceau éjecté (refus géométrique <see cref="DrillRefusal.CoreEjected"/>) ; en plus, une galerie qui passe
    /// à moins de <see cref="Margin"/> du noyau est refusée (<see cref="DrillRefusal.CoreTooClose"/>).
    /// </summary>
    public sealed class CoreObjective : PercentObjective
    {
        /// <summary>Marge de sécurité autour du noyau (unités), GameConfig.coreMargin.</summary>
        public double Margin { get; }

        public CoreObjective(double targetPercent, double margin) : base(targetPercent)
        {
            if (!(margin >= 0)) throw new ArgumentOutOfRangeException(nameof(margin), margin, "Marge attendue ≥ 0.");
            Margin = margin;
        }

        public override bool IsSatisfied(in ObjectiveState state) => state.CorePresent && base.IsSatisfied(state);

        public override bool IsFailed(in ObjectiveState state) => !state.CorePresent;

        /// <summary>
        /// Vrai si le noyau C est à au moins <see cref="Margin"/> de la galerie, rectangle s ∈ [0, L], |t| ≤ w/2 dans le
        /// repère de forage (ŝ = d / ‖d‖, t̂ = ŝ tourné de +90°). Avec (s, t) = ((C − E)·ŝ, (C − E)·t̂) :
        /// dₛ = max(0, −s, s − L), dₜ = max(0, |t| − w/2), distance = √(dₛ² + dₜ²).
        /// </summary>
        public bool GalleryClearsCore(Vector2d entry, Vector2d direction, double width, double length, Vector2d core)
        {
            double len = direction.Length;
            if (len <= 0) return true;
            Vector2d s = direction / len, t = s.PerpendicularCcw, rel = core - entry;
            double ls = rel.Dot(s), lt = rel.Dot(t);
            double ds = Math.Max(0, Math.Max(-ls, ls - length));
            double dt = Math.Max(0, Math.Abs(lt) - width * 0.5);
            return ds * ds + dt * dt >= Margin * Margin;
        }
    }

    /// <summary>Objectifs d'un niveau : satisfaits quand tous le sont, échoués dès que l'un échoue.</summary>
    public sealed class ObjectiveSet
    {
        private readonly LevelObjective[] _objectives;

        public ObjectiveSet(IEnumerable<LevelObjective> objectives)
        {
            _objectives = new List<LevelObjective>(objectives ?? throw new ArgumentNullException(nameof(objectives))).ToArray();
            foreach (LevelObjective o in _objectives)
            {
                if (o is CoreObjective c && Core == null) Core = c;
                if (o is PercentObjective p && p.TargetPercent > TargetPercent) TargetPercent = p.TargetPercent;
            }
        }

        public IReadOnlyList<LevelObjective> Objectives => _objectives;

        /// <summary>Premier objectif Cœur, ou null.</summary>
        public CoreObjective Core { get; }

        /// <summary>Plus grand pourcentage demandé (affichage du HUD). 0 s'il n'y en a pas.</summary>
        public double TargetPercent { get; }

        public bool IsSatisfied(in ObjectiveState state)
        {
            if (_objectives.Length == 0) return false;
            foreach (LevelObjective o in _objectives)
                if (!o.IsSatisfied(state)) return false;
            return true;
        }

        public bool IsFailed(in ObjectiveState state)
        {
            foreach (LevelObjective o in _objectives)
                if (o.IsFailed(state)) return true;
            return false;
        }

        /// <summary>Avancement de l'objectif le moins avancé ; 0 sans objectif.</summary>
        public double Progress(in ObjectiveState state)
        {
            if (_objectives.Length == 0) return 0;
            double min = 1;
            foreach (LevelObjective o in _objectives) min = Math.Min(min, o.Progress(state));
            return min;
        }
    }
}
