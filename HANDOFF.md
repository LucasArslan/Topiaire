# Topiaire — reprise (état au 2026-11-30)

Unity 6000.6.7f1, URP. Le code est dans `Assets/Scripts/` : `Core` (C# pur, géométrie), `Rendering`, `Gameplay`, `Tests`.
Le cahier des charges (CdC) v3 est la référence.

## Règles du projet
- `Core` reste du C# pur, sans UnityEngine, et ses tests sont écrits avant le code.
- 0 erreur et 0 warning à la compilation.
- On n'assouplit jamais un test ni une tolérance ε.
- Les valeurs numériques vivent dans des ScriptableObjects (`GameConfig`, `LevelData`), jamais en dur.
- Les messages de commit se terminent par la ligne `Co-Authored-By` habituelle.

## État actuel
- **J1 à J3 faits** : ear clipping, découpe et fusion maison, cas limites, fragments avec UV, animation de forage.
- **J4 presque fait.** Déjà en place :
  - joueur (marche, saut-fusée, forage) ;
  - 3 ennemis (crabe, patrouilleur, fouisseur) ;
  - score et combos, vies, pourcentage détruit avec étoiles ;
  - niveaux 1-1 et 1-2 enchaînés ;
  - HUD en IMGUI ;
  - rendu 2,5D réaliste (bord arrondi, ombre de bord, post-traitement).
- **Non commité depuis d907b36.** À commiter en premier.
- **Performance à vérifier.** Le test `Profiler_DrillOn500Vertices_IsUnder4Ms` mesurait 9,7 ms. Normales et tangentes du mesh ont été optimisées depuis, sans nouvelle mesure. Si ça dépasse encore 4 ms :
  - passer `bevelSegments` de 6 à 4 dans `Assets/Data/GameConfig.asset` ;
  - accélérer `RayToContour` dans `PlanetMeshBuilder.cs` (aujourd'hui O(n²)).

## Fin du J4
- `PercentObjective` et `CoreObjective` comme classes d'objectif dans `Core`, avec tests. Aujourd'hui, la victoire au pourcentage est codée en dur dans `GameSession`.
- Mettre à jour la documentation J3 : `GEOMETRY_REPORT.md` v2, entrées dans `DECISIONS`, `PLAN`.

## J5 : passage quand le minimum du syllabus est couvert
- **Foyers de repousse** : des points de la planète font repousser le feuillage au fil du temps (fusion inverse, géométrie dans `Core`, avec tests).
- **Zones mortelles** : cycle Dormant → Alerte → Actif, avec durées configurables. Un forage dont l'entrée ou la sortie tombe en zone Active est refusé (critère du CdC).
- **Niveaux 1-2 à 2-3** : uniquement des assets `LevelData`. Un `LevelData` valide doit se jouer sans toucher au code.
- **Menus** : titre, sélection de niveau, pause, victoire et défaite.
- **HUD** : remplacer l'IMGUI de `GameSession` par UI Toolkit.
- **Sauvegarde** : niveaux débloqués et étoiles, en JSON dans `Application.persistentDataPath`.
- **Manette** : bindings Gamepad dans l'InputActionAsset existant.

## J6 : passage quand le build Windows a été testé sur un autre PC
- `ShapeObjective` : atteindre une silhouette cible, mesurée par IoU (`Core`, avec tests).
- Niveaux des mondes 3 et 4.
- Habillage final : palette, VFX en Particle System (feuilles, étincelles, spores), son.
- Équilibrage : vitesses, durées et seuils, réglés dans les ScriptableObjects.
- Build Windows, à tester sur un autre PC.
- `ReleaseNotes`.

## Bonus visuel
Des feuilles qui dépassent de la silhouette de la planète.
