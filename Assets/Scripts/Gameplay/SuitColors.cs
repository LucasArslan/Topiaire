using System.Collections.Generic;
using Topiaire.Gameplay.Config;
using UnityEngine;

namespace Topiaire.Gameplay
{
    /// <summary>
    /// Donne au cosmonaute la couleur de combinaison choisie (<see cref="GameSettings.SuitId"/>), tout de suite et à
    /// chaque changement. Travaille sur des copies : les matériaux du projet ne sont jamais modifiés.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SuitColors : MonoBehaviour
    {
        [SerializeField] private SuitPalette palette;
        [SerializeField] private Material suitMaterial;
        [SerializeField] private Material accentMaterial;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        private Material _suit;
        private Material _accent;

        private void Start()
        {
            if (suitMaterial != null) _suit = Swap(suitMaterial);
            if (accentMaterial != null) _accent = Swap(accentMaterial);
            GameSettings.Changed += Apply;
            Apply();
        }

        private void OnDestroy()
        {
            GameSettings.Changed -= Apply;
            if (_suit != null) Destroy(_suit);
            if (_accent != null) Destroy(_accent);
        }

        private void Apply()
        {
            SuitPalette.Suit s = palette != null ? palette.Find(GameSettings.SuitId) : null;
            if (s == null) return;
            if (_suit != null) _suit.SetColor(BaseColorId, s.suit);
            if (_accent != null) _accent.SetColor(BaseColorId, s.accent);
        }

        private Material Swap(Material source)
        {
            var copy = new Material(source) { name = source.name, hideFlags = HideFlags.DontSave };
            foreach (MeshRenderer r in GetComponentsInChildren<MeshRenderer>(true))
                if (r.sharedMaterial == source) r.sharedMaterial = copy;
            return copy;
        }
    }
}
