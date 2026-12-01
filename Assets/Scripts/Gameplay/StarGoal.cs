namespace Topiaire.Gameplay
{
    /// <summary>
    /// Condition d'une étoile, affichée au joueur (pause, victoire). Les étoiles sont cumulatives (CdC §2) : la 2e
    /// demande la 1re, la 3e demande la 2e.
    /// </summary>
    public readonly struct StarGoal
    {
        public StarGoal(string label, bool achieved, bool failed)
        {
            Label = label;
            Achieved = achieved;
            Failed = failed;
        }

        public string Label { get; }

        /// <summary>Étoile gagnée (partie terminée).</summary>
        public bool Achieved { get; }

        /// <summary>Étoile déjà hors d'atteinte.</summary>
        public bool Failed { get; }
    }
}
