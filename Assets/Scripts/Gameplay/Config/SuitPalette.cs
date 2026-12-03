using System;
using System.Collections.Generic;
using UnityEngine;

namespace Topiaire.Gameplay.Config
{
    /// <summary>Couleurs de combinaison proposées au joueur sur l'écran titre. La première est celle par défaut.</summary>
    [CreateAssetMenu(fileName = "SuitPalette", menuName = "Topiaire/Suit Palette")]
    public sealed class SuitPalette : ScriptableObject
    {
        [Serializable]
        public sealed class Suit
        {
            [Tooltip("Identifiant enregistré dans les réglages du joueur : ne pas le changer.")]
            public string id = "blanc";
            public string displayName = "Blanc";
            [Tooltip("Combinaison, casque, sac.")]
            public Color suit = Color.white;
            [Tooltip("Ceinture, écusson, bonbonnes, oreillettes, foreuse.")]
            public Color accent = new Color(0.95f, 0.42f, 0.14f);
        }

        public List<Suit> suits = new List<Suit>();

        /// <summary>La combinaison demandée ; la première si l'identifiant est inconnu ; null si la liste est vide.</summary>
        public Suit Find(string id)
        {
            foreach (Suit s in suits)
                if (s.id == id) return s;
            return suits.Count > 0 ? suits[0] : null;
        }
    }
}
