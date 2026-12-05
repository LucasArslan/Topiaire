namespace Topiaire.Gameplay
{
    // Condition d'une étoile, affichée au joueur (pause, victoire). Les étoiles sont cumulatives : la 2e demande la
    // 1re, la 3e demande la 2e.
    public readonly struct StarGoal
    {
        public StarGoal(string label, bool achieved, bool failed)
        {
            Label = label;
            Achieved = achieved;
            Failed = failed;
        }

        public string Label { get; }

        // Étoile gagnée (partie terminée).
        public bool Achieved { get; }

        // Étoile déjà hors d'atteinte.
        public bool Failed { get; }
    }
}
