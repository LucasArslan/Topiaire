using System.Collections.Generic;
using Topiaire.Core;
using UnityEngine;

namespace Topiaire.Gameplay.Config
{
    /// <summary>
    /// Traduit les objectifs d'un <see cref="LevelData"/> en objectifs de Core (CdC §3) : le niveau se modifie sans
    /// toucher au code. L'objectif Silhouette (§3.3) arrive en J6 : il est ignoré, avec un avertissement.
    /// </summary>
    public static class LevelObjectives
    {
        /// <summary>Objectif par défaut d'un niveau qui n'en déclare aucun utilisable.</summary>
        public const float DefaultTargetPercent = 40f;

        public static ObjectiveSet Build(LevelData level, GameConfig config)
        {
            var list = new List<LevelObjective>();
            if (level != null)
            {
                foreach (ObjectiveDefinition o in level.objectives)
                {
                    float p = Mathf.Clamp(o.targetDestroyedPercent, 0f, 99.9f);
                    switch (o.type)
                    {
                        case ObjectiveType.Percent:
                            list.Add(new PercentObjective(p));
                            break;
                        case ObjectiveType.Core:
                            if (!level.hasCore)
                            {
                                Debug.LogWarning("[LevelObjectives] Objectif Cœur sans noyau (niveau " + level.levelId + ") : traité comme un pourcentage.");
                                list.Add(new PercentObjective(p));
                            }
                            else list.Add(new CoreObjective(p, config != null ? config.coreMargin : 0f));
                            break;
                        case ObjectiveType.Shape:
                            Debug.LogWarning("[LevelObjectives] Objectif Silhouette pas encore disponible (J6), ignoré (niveau " + level.levelId + ").");
                            break;
                    }
                }
            }
            if (list.Count == 0) list.Add(new PercentObjective(DefaultTargetPercent));
            return new ObjectiveSet(list);
        }
    }
}
