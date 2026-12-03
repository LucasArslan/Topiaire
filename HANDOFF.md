# Topiaire — reprise (état au 2026-11-30, fin de J5)

Unity 6000.6.7f1, URP. Le code est dans `Assets/Scripts/` : `Core` (C# pur, géométrie et objectifs), `Core.Boolean` (adaptateur Clipper2 réservé à l'éditeur), `Rendering`, `Gameplay`, `UI`, et `Assets/Tests/EditMode/`.
Le cahier des charges (CdC) v3 est la référence.

## Règles du projet
- `Core` reste du C# pur, sans UnityEngine ni Clipper2, et ses tests sont écrits avant le code.
- 0 erreur et 0 warning à la compilation.
- On n'assouplit jamais un test ni une tolérance ε.
- Les valeurs numériques vivent dans des ScriptableObjects (`GameConfig`, `LevelData`), jamais en dur.
- Les messages de commit ne mentionnent jamais Claude (aucune ligne `Co-Authored-By`) : seuls Lucas et Noah apparaissent sur le dépôt.

## État actuel (J0 à J5 terminés, 193 tests EditMode verts)
- **J1 à J3 faits et documentés** (`GEOMETRY_REPORT.md` v2, `DECISIONS.md`, `PLAN.md`) :
  - ear clipping, découpe et fusion maison (`PlanetCutter`, `GeneralCut`, `PlanetMerger`, 10 cas limites du CdC §5.5), fragments avec UV et cicatrices (`LineSplitter`, `FragmentSet`), animation de forage (`DrillStateMachine`, `DrillSequence`) ;
  - **performance validée** : `Profiler_DrillOn500Vertices_IsUnder4Ms` passe à **3,83 ms** (< 4 ms) grâce à la grille uniforme d'arêtes `EdgeGrid` dans `PlanetMeshBuilder`.
- **J4 terminé** :
  - joueur (`PlayerController` : marche curviligne, saut-fusée, forage et `DrillPreview` pointillé), 3 ennemis (crabe, patrouilleur, fouisseur), score et combos, vies et invulnérabilité, étoiles ;
  - `PercentObjective`, `CoreObjective` (marge `coreMargin` et refus `CoreTooClose`) et `ObjectiveSet` dans `Topiaire.Core`, branchés via `LevelObjectives` sur `Planet` et `GameSession`.
- **J5 terminé** :
  - **Foyers de repousse** : `PlanetGrower` maison en C# pur dans `Core` (union extérieure `P ∪ B` et lobes `B \ P` sans Clipper2, 100 repousses enchaînées + oracle Clipper2 verts) + `GrowthSource` (ancré, annonce visuelle, suspendu pendant `DrillSequence`) ;
  - **Zones mortelles et blindées** : `HazardZoneCycle` (Dormant → Alerte → Actif + déphasage) et `ContourArcZone` dans `Core`, refus `ActiveHazardZone` / `ArmoredZone` sur l'entrée **et** la sortie du forage, dégâts au contact, rendu procédural `HazardZoneRenderer` (zones + noyau + anneau `coreMargin`) ;
  - **Niveaux `1-1` à `2-3`** : 6 assets `LevelData` valides et chaînés (`1-1` Lune d'entraînement → `1-2` Astéroïde denté → `1-3` Cœur de mousse → `2-1` Bourgeons vivaces → `2-2` Épines pulsantes → `2-3` Jardin sauvage), vérifiés par `ConfigTests` ;
  - **Menus et HUD UI Toolkit** : `Assets/UI/TopiaireUI.uxml`, `TopiaireUI.uss`, `TopiaireTheme.tss`, `PanelSettings.asset` et `TopiaireUIController` (remplace l'IMGUI de `GameSession` : HUD, popups de combo, Titre, Sélection de niveau, Pause, Victoire, Défaite), câblés dans `Assets/Scenes/Level_1-1.unity` ;
  - **Sauvegarde JSON** : `SaveSystem` / `PlayerProgress` dans `Application.persistentDataPath/topiaire_save.json` ;
  - **Manette** : bindings clavier + Gamepad complets dans `Assets/Input/Topiaire.inputactions` et `GameSession`.
- **Pack visuel 3D (et bonus des feuilles qui dépassent de la silhouette) fait** :
  - Shaders URP HLSL dédiés compatibles SRP Batcher dans `Assets/Shaders/` : `TopiaireFoliage3D` (galbe sphérique 3D, parallaxe de canopée 3 couches, translucidité SSS, ombres douces et `DepthNormals` pour SSAO), `TopiaireCutWall3D` (transition biseau feuillu → tranche de bois coupé), `TopiaireLeaf3D` (feuilles 3D pliées en V avec ondulation au vent et éclairage macro sphérique), `TopiaireVertexLit3D` (pyramides d'épines 3D, plaques blindées et cristal octaédrique rotatif du noyau).
  - `FoliageCrownRenderer` (couronne 3D triple rangée qui dépasse de la silhouette + touffes 3D sur la face avant), `LeafCutBurstEffect` (gerbe de 32 feuilles 3D tourbillonnantes au forage), `CameraParallaxRig` (parallaxe 3D fluide suivant l'astronaute et la navette), `Character3DVisuals` (mini-astronaute 3D complet : casque bulle à visière réfléchissante, combinaison blanche/orange, sac PLSS à tuyères de saut-fusée, bottes articulées et mèche de foreuse hélicoïdale 3D rotative), `DropshipIntro` (navette-serre 3D qui arrive en début de manche, dépose l'astronaute dans un faisceau lumineux puis repart vers l'espace), SSAO renforcé dans `PC_Renderer.asset`.
- **Pack visuel 3D (et bonus des feuilles qui dépassent de la silhouette) fait** :
  - Shaders URP HLSL dédiés compatibles SRP Batcher dans `Assets/Shaders/` : `TopiaireFoliage3D` (galbe sphérique 3D, parallaxe de canopée 3 couches, translucidité SSS, ombres douces et `DepthNormals` pour SSAO), `TopiaireCutWall3D` (transition biseau feuillu → tranche de bois coupé), `TopiaireLeaf3D` (feuilles 3D pliées en V avec ondulation au vent et éclairage macro sphérique), `TopiaireVertexLit3D` (pyramides d'épines 3D, plaques blindées et cristal octaédrique rotatif du noyau).
  - `FoliageCrownRenderer` (couronne 3D triple rangée qui dépasse de la silhouette + touffes 3D sur la face avant), `LeafCutBurstEffect` (gerbe de 32 feuilles 3D tourbillonnantes au forage), `CameraParallaxRig` (parallaxe 3D fluide suivant l'astronaute et la navette), `Character3DVisuals` (mini-astronaute 3D complet : casque bulle à visière réfléchissante, combinaison blanche/orange, sac PLSS à tuyères de saut-fusée, bottes articulées et mèche de foreuse hélicoïdale 3D rotative), `DropshipIntro` (navette-serre 3D qui arrive en début de manche, dépose l'astronaute dans un faisceau lumineux puis repart vers l'espace), SSAO renforcé dans `PC_Renderer.asset`.
- **Poursuite, niveaux et palettes (branche-teste-jeux)** :
  - les ennemis suivent le robot par le chemin le plus court (`ContourChase` dans `Core`, réglages « Ennemis » de `GameConfig`) ; après un contact, tous marquent une pause (`enemyHitStun`) ;
  - six niveaux redessinés et une palette `LevelTheme` par niveau (`LevelData.theme`, appliquée par `LevelThemeApplier` sur des copies des matériaux) ; `foliageBoost` règle la luminosité du feuillage ;
  - monstres (`Enemy3DVisuals`) : rôdeur (`CrabEnemy`), broyeur (`PatrollerEnemy`), dévoreur (`BurrowerEnemy`) ; formes procédurales non enregistrées dans la scène, remises au chargement d'après le nom (`Fang#Spike`). Le décompte des phases du dévoreur se fige avec le jeu ;
  - cosmonaute à l'accueil (`TitleAstronaut`) et couleur de combinaison (`SuitPalette`, `SuitColors`, `GameSettings.SuitId`) ;
  - musique `SongFinal.mp3` ; musique et bruitages à 25 % par défaut (`GameSettings.DefaultVolume`) ; appel du chef seulement au tutoriel (`LevelData.chiefBriefing`) ;
  - interface « plaque de jardin » vert bouteille, crème, brique et moutarde (`TopiaireUI.uss`) ; feuillages peu saturés, même soleil et même ciel partout ;
  - `Profiler_DrillOn500Vertices_IsUnder4Ms` est proche de sa limite : 3,5 ms au repos, mais 4,1 à 4,3 ms quand la machine vient de faire tourner le mode Play.

## Prochaines étapes — J6 : passage quand le build Windows a été testé sur un autre PC
- **`ShapeObjective` et `ShapeScorer`** : atteindre une silhouette cible, mesurée par IoU (`aire(P ∩ S) / aire(P ∪ S)` dans `Core`, avec tests : 1 pour deux formes identiques, 0 pour deux formes disjointes, symétrie, maintien pendant `holdSeconds` = 3 s) et affichage en pointillé / surimpression de la silhouette cible. *(Note : vérifier la validation enseignant si Clipper2 est utilisé au runtime, ou écrire l'intersection/aire en C# pur dans `Core` comme pour `PlanetGrower`.)*
- **Niveaux des mondes 3 et 4** : assets `LevelData` (monde 3 Topiaire avec `silhouette`, niveau 4-1) ajoutés à la chaîne et au tableau `levels` de `TopiaireUIController` dans `Level_1-1.unity`.
- **Habillage final** : palette finale, VFX en Particle System (feuilles à la découpe, étincelles au rassemblement, spores sur les foyers/zones), audio (musique, forage, impact, boutons UI via `TopiaireUIController.onButtonClicked`), bonus visuel des feuilles qui dépassent de la silhouette.
- **Équilibrage** : vitesses, durées et seuils réglés dans `GameConfig` et les `LevelData` après playtest.
- **Livraison** : build Windows (vérifier architecture cible x86/x64 selon consignes CdC §0.8), test sur un autre PC, et rédaction des `ReleaseNotes`.
