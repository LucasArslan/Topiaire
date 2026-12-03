using System.Collections.Generic;
using Topiaire.Gameplay.Config;
using UnityEngine;

namespace Topiaire.Gameplay
{
    /// <summary>
    /// Applique la palette du niveau (<see cref="LevelTheme"/>) à la scène, au lancement de la partie. Travaille sur des
    /// copies des matériaux : les matériaux du projet ne sont jamais modifiés.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class LevelThemeApplier : MonoBehaviour
    {
        [SerializeField] private MeshRenderer planet;
        [SerializeField] private MeshRenderer crown;
        [SerializeField] private MeshRenderer space;
        [SerializeField] private MeshRenderer halo;
        [SerializeField] private Light keyLight;
        [SerializeField] private Light rimLight;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int DeepColorId = Shader.PropertyToID("_DeepColor");
        private static readonly int MidColorId = Shader.PropertyToID("_MidColor");
        private static readonly int SunTipColorId = Shader.PropertyToID("_SunTipColor");
        private static readonly int SubsurfaceColorId = Shader.PropertyToID("_SubsurfaceColor");
        private static readonly int ShadowTintId = Shader.PropertyToID("_ShadowTint");
        private static readonly int TipColorId = Shader.PropertyToID("_TipColor");
        private static readonly int RimFoliageColorId = Shader.PropertyToID("_RimFoliageColor");
        private static readonly int CutWoodColorId = Shader.PropertyToID("_CutWoodColor");
        private static readonly int DeepBarkColorId = Shader.PropertyToID("_DeepBarkColor");

        private readonly List<Material> _copies = new List<Material>();

        public void Apply(LevelTheme theme)
        {
            if (theme == null || !Application.isPlaying) return;

            if (planet != null)
            {
                Material[] mats = planet.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    Material m = mats[i];
                    if (m == null) continue;
                    if (m.HasProperty(SunTipColorId)) mats[i] = Foliage(Copy(m), theme);
                    else if (m.HasProperty(RimFoliageColorId)) mats[i] = Wall(Copy(m), theme);
                    else if (m.name.Contains("Scar")) mats[i] = Tint(Copy(m), theme.scar);
                }
                planet.sharedMaterials = mats;
            }
            if (crown != null && crown.sharedMaterial != null)
            {
                Material m = Copy(crown.sharedMaterial);
                m.SetColor(BaseColorId, Boost(theme.leafBase, theme));
                m.SetColor(TipColorId, theme.leafTip);
                m.SetColor(SubsurfaceColorId, theme.leafGlow);
                crown.sharedMaterial = m;
            }
            if (space != null && space.sharedMaterial != null) space.sharedMaterial = Tint(Copy(space.sharedMaterial), theme.spaceTint);
            if (halo != null && halo.sharedMaterial != null)
            {
                halo.sharedMaterial = Tint(Copy(halo.sharedMaterial), theme.halo);
                halo.enabled = theme.halo.maxColorComponent > 0.001f;
            }
            if (keyLight != null) keyLight.color = theme.keyLight;
            if (rimLight != null) rimLight.color = theme.rimLight;
        }

        private static Color Boost(Color c, LevelTheme t) =>
            new Color(c.r * t.foliageBoost, c.g * t.foliageBoost, c.b * t.foliageBoost, c.a);

        private static Material Foliage(Material m, LevelTheme t)
        {
            m.SetColor(BaseColorId, Boost(t.canopy, t));
            m.SetColor(DeepColorId, Boost(t.canopyDeep, t));
            m.SetColor(MidColorId, Boost(t.canopyMid, t));
            m.SetColor(SunTipColorId, t.canopySun);
            m.SetColor(SubsurfaceColorId, t.canopyGlow);
            m.SetColor(ShadowTintId, t.canopyShadow);
            return m;
        }

        private static Material Wall(Material m, LevelTheme t)
        {
            m.SetColor(RimFoliageColorId, t.wallRim);
            m.SetColor(CutWoodColorId, t.wallWood);
            m.SetColor(DeepBarkColorId, t.wallDeep);
            return m;
        }

        private static Material Tint(Material m, Color c)
        {
            m.SetColor(BaseColorId, c);
            return m;
        }

        private Material Copy(Material source)
        {
            var copy = new Material(source) { name = source.name, hideFlags = HideFlags.DontSave };
            _copies.Add(copy);
            return copy;
        }

        private void OnDestroy()
        {
            foreach (Material m in _copies)
                if (m != null) Destroy(m);
            _copies.Clear();
        }
    }
}
