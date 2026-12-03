using System;
using UnityEngine;

namespace Topiaire.Gameplay.Config
{
    /// <summary>
    /// Palette d'un niveau : feuillage, écorce, ciel, lumières et accent de l'interface. Les valeurs par défaut sont
    /// celles des matériaux d'origine (buisson vert). Appliquée par <see cref="LevelThemeApplier"/>.
    /// </summary>
    [Serializable]
    public sealed class LevelTheme
    {
        [Header("Feuillage (face de la planète)")]
        public Color canopy = new Color(0.38f, 0.80f, 0.30f);
        public Color canopyDeep = new Color(0.04f, 0.15f, 0.07f);
        public Color canopyMid = new Color(0.16f, 0.50f, 0.19f);
        public Color canopySun = new Color(0.68f, 0.96f, 0.34f);
        public Color canopyGlow = new Color(0.52f, 0.88f, 0.22f);
        public Color canopyShadow = new Color(0.08f, 0.18f, 0.24f);

        [Tooltip("Luminosité du feuillage : les teintes sombres à l'œil (violet, rose, orange) demandent plus de 1.")]
        [Range(0.5f, 2f)] public float foliageBoost = 1f;

        [Header("Couronne de feuilles")]
        public Color leafBase = new Color(0.18f, 0.54f, 0.17f);
        public Color leafTip = new Color(0.58f, 0.90f, 0.28f);
        public Color leafGlow = new Color(0.58f, 0.92f, 0.24f);

        [Tooltip("Variantes multipliées à la couleur des feuilles (une au hasard par touffe).")]
        public Color[] leafTints =
        {
            new Color(0.765f, 0.961f, 0.647f), new Color(0.627f, 0.902f, 0.549f),
            new Color(0.882f, 0.980f, 0.608f), new Color(0.549f, 0.824f, 0.510f),
        };

        [Header("Tranche et cicatrices")]
        public Color wallRim = new Color(0.24f, 0.64f, 0.22f);
        public Color wallWood = new Color(0.38f, 0.24f, 0.12f);
        public Color wallDeep = new Color(0.06f, 0.11f, 0.07f);
        public Color scar = new Color(0.18f, 0.38f, 0.14f);

        [Header("Ciel et lumières")]
        [ColorUsage(false, true)] public Color spaceTint = Color.white;
        [Tooltip("Halo derrière la planète (additif) ; noir = aucun.")]
        public Color halo = Color.black;
        public Color keyLight = new Color(1f, 0.93f, 0.80f);
        public Color rimLight = new Color(0.45f, 0.62f, 1f);

        [Header("Interface")]
        [Tooltip("Accent de l'interface en jeu et de la carte du niveau.")]
        public Color uiAccent = new Color(0.36f, 0.84f, 0.43f);
    }
}
