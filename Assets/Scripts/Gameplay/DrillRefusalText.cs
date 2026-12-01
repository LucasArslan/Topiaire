using Topiaire.Core;

namespace Topiaire.Gameplay
{
    /// <summary>Message court affiché dans une bulle rouge quand le joueur tente un forage refusé.</summary>
    public static class DrillRefusalText
    {
        public static string For(DrillRefusal refusal)
        {
            switch (refusal)
            {
                case DrillRefusal.None: return string.Empty;
                case DrillRefusal.NoExit: return "Pas de sortie ici";
                case DrillRefusal.TooShort: return "Galerie trop courte";
                case DrillRefusal.CoreEjected: return "Le noyau serait éjecté !";
                case DrillRefusal.NothingLeft: return "Il ne resterait rien !";
                case DrillRefusal.CoreTooClose: return "Trop près du noyau !";
                case DrillRefusal.ActiveHazardZone: return "Zone mortelle active !";
                case DrillRefusal.ArmoredZone: return "Zone blindée !";
                default: return "Forage impossible ici";
            }
        }
    }
}
