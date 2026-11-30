# Topiaire — Plan de développement (agent Claude + plugin Unity)

Source de vérité : *Cahier des charges Topiaire (Unity/C#) — Version 3* (30/11/2026).
Ce plan traduit le cahier des charges (CdC) en tâches exécutables, jalon par jalon.
Il ne remplace pas le CdC : en cas de conflit, le CdC gagne.

---

## 0. Décisions à prendre avant J1

| # | Question | Pourquoi c'est bloquant | Proposition |
|---|---|---|---|
| D1 | **Version d'Unity** | ✅ **Décidé (30/11/2026) : 6000.6.7f1**, la version de toute l'équipe. Ce n'est pas une LTS, alors que le CdC §0.12 en demande une. L'écart est consigné dans DECISIONS.md, à signaler à l'enseignant. | Ne pas mettre à jour Unity en cours de projet sans accord des 4 membres. |
| D2 | **Dépôt Git de l'équipe** | Le projet n'existe qu'en local (`D:\Unity\Projets\NouveauJeu`, 1 commit). | Créer un dépôt GitHub privé `topiaire`, avec Git LFS pour textures et sons. Renommer le projet `Topiaire`. |
| D3 | **Clipper2** | Il doit être validé par l'enseignant (CdC §12). Ce n'est pas bloquant avant J3 (tests oracle) ni J5 (repousse). | ✅ Intégré le 2026-11-30 (Clipper2 1.5.4), **uniquement** dans l'assembly de tests. Validation de l'enseignant encore à obtenir pour le jeu. |
| D4 | **Prototype Python** | Le CdC §1.5.7 demande de reproduire son protocole (20 000 polygones). | Me fournir le script, pour porter exactement le même générateur et les mêmes filtres. |
| D5 | **Cible x86 (32 bits)** | ✅ **Vérifié en J1 :** Windows 32 bits est supporté par 6000.6.7f1. | Basculer l'architecture en x86 au premier build (J6). |

---

## 1. Architecture imposée par les assemblies

L'intérêt est que le compilateur fasse respecter les interdits du CdC, sans dépendre d'une relecture.

```
Assets/Scripts/Core/          Topiaire.Core.asmdef           noEngineReferences = true, aucune réf. externe
    Vector2d, GeometryConstants, Predicates, PolygonUtils, DrillFrame,
    PlanetCutter, PlanetMerger, EarClippingTriangulator, CutResult, MergeResult,
    IPolygonBooleanOps (interface seulement), LevelObjective & sous-classes
Assets/Scripts/Core.Boolean/  Topiaire.Core.Boolean.asmdef   réf. Core + Clipper2 (seul endroit autorisé)
    ClipperBooleanOps, PlanetGrower, ShapeScorer
Assets/Scripts/Rendering/     Topiaire.Rendering.asmdef      réf. Core (+ UnityEngine)
    PlanetMeshBuilder, FragmentSet, GeometryGizmos
Assets/Scripts/Gameplay/      Topiaire.Gameplay.asmdef       réf. Core, Core.Boolean, Rendering
    Planet, PlayerController, DrillController, GrowthSource, HazardZone, LevelLoader, GameEvents
Assets/Scripts/UI/            Topiaire.UI.asmdef             réf. Gameplay
Assets/Tests/EditMode/        Topiaire.Tests.EditMode.asmdef réf. Core, Core.Boolean, Clipper2 (oracle)
Assets/Tests/PlayMode/        Topiaire.Tests.PlayMode.asmdef
Assets/Data/Levels/           LevelData (ScriptableObject) ; Assets/Data/GameConfig.asset
```

- **« Aucune référence à Clipper2 dans le cas simple »** est garanti mécaniquement : `Topiaire.Core` ne peut pas voir Clipper2. Un test d'architecture le vérifie aussi par réflexion.
- **« Sans UnityEngine »** : `noEngineReferences = true` sur Core. `Vector2d` et `Mathf` sont maison (`System.Math`), donc pas d'exception à prévoir.
- Fichiers de suivi à la racine : `DECISIONS.md`, `CREDITS.md`, `GEOMETRY_REPORT.md`.

---

## 2. Boucle de travail de l'agent (à chaque tâche)

1. Écrire les **tests NUnit d'abord** (CdC §0.11) : cas simples, cas limites, aléatoires avec graine fixe.
2. Écrire l'implémentation, avec un commentaire XML qui donne la formule.
3. `unity command script recompile`, puis `script recompile_status`, puis `console get` : **0 erreur, 0 warning**.
4. `unity command test run` (EditMode) dans l'éditeur ouvert. *(`unity test` refuse de tourner quand le projet est ouvert : on passe par l'éditeur.)*
5. Tous les tests sont verts. Sinon on corrige l'algorithme : jamais d'ε augmenté, de test assoupli ou de try/catch (CdC §1.5).
6. Mettre à jour DECISIONS.md / CREDITS.md si besoin, puis faire un commit par tâche terminée.

Je ne déclare un jalon terminé qu'avec ses **conditions de passage** prouvées, chiffres à l'appui.

---

## 3. Jalons

### J0 — Mise en place (½ séance) — ✅ terminé le 30/11/2026
- Appliquer D1 (version d'Unity), D2 (dépôt Git), renommage en `Topiaire`.
- Ajouter le paquet `com.unity.test-framework`, créer l'arborescence et les asmdef ci-dessus.
- Créer `GameConfig` (ScriptableObject) et le squelette de `LevelData`, plus DECISIONS.md, CREDITS.md et GEOMETRY_REPORT.md vides.
- Créer le Input System Actions : Marcher, Forer, Saut-fusée, Pause, au clavier et à la manette.
- Ajouter un test d'architecture : Core n'a pas de référence à UnityEngine ni à Clipper2.
- **Passage :** le projet compile, le test d'architecture est vert, le dépôt est partagé.

### J1 — Polygone affiché (CdC §5.1, §5.4) — ✅ terminé le 30/11/2026
1. `Vector2d`, `GeometryConstants` (ε = 0,002 ; grille = 0,001 ; tolérance = 0,01 %), `Snap`.
2. Prédicats testés isolément : orientation, aire signée, point dans polygone, intersection segment-segment.
3. `PolygonUtils.Validate`, avec les 5 invariants de §5.1.
4. `EarClippingTriangulator` : test « n − 2 triangles, même aire » sur des formes convexes, concaves, en étoile et en peigne.
5. `PlanetMeshBuilder` : sous-mesh 0 pour la face, sous-mesh 1 pour les parois extrudées, ordre des indices inversé, mesh réutilisé.
6. `Planet` (MonoBehaviour) : `PlanetShape` vers Mesh et `PolygonCollider2D.SetPath`.
7. Gizmos : sommets, indices, normales, triangles.
- **Passage :** une forme **concave** est rendue correctement, ce que je vérifie par capture d'écran, et ses tests sont verts.

### J2 — Découpe et soudure, cas simple (CdC §1, §5.2, §5.3) — ✅ terminé le 30/11/2026
> **Fait le 2026-11-30.** 114 tests verts, 0 erreur, 0 warning. 30 200 forages aléatoires sans erreur ; aire conservée à 1e-15 près avant arrondi ; coupe + fusion en 0,36 ms pour 500 sommets. Voir GEOMETRY_REPORT.md v1. Oracle Clipper2 ajouté ensuite (tests uniquement) : 3 337 forages comparés, 0 désaccord.
Dans l'ordre, chaque méthode avec ses tests d'abord :
1. `DrillFrame.ToLocal` / `ToWorld`, test aller-retour.
2. `TryFindExit` : rayon depuis E + ε·d, plus petit s positif.
3. `Crossings` : test strict `(tP < c) != (tQ < c)`, arête parallèle sans division.
4. `PolygonUtils.Arc` : arcs cycliques, **avec un test dédié pour un arc qui passe par l'indice 0**.
5. `PlanetCutter.Cut` (cas simple) qui renvoie un `CutResult` typé (statut et raison du refus).
6. `PlanetMerger.Shift` et `Merge` : partie commune [max(a0,b0), min(a1,b1)], décrochements, sens anti-horaire.
7. `PolygonUtils.Clean` : soudure des sommets à moins de ε, suppression des colinéaires et des arêtes dégénérées.
8. Tests §1.5, étapes 1 à 4, plus l'oracle Clipper2 dans les tests uniquement.
9. Brancher un forage de debug dans la scène : clic, puis coupe, puis fusion, puis reconstruction du mesh.
- **Passage :** 100 forages sans erreur sur une forme convexe ; aucune référence à Clipper2 dans le code de jeu (garanti par les asmdef) ; **GEOMETRY_REPORT.md v1**.

### J3 — Cas limites, fragments UV, animation (CdC §5.4 à §5.6) — ✅ terminé le 30/11/2026
> **Fait le 2026-11-30.** `GeneralCut` maison, 10 tests du tableau §5.5 verts (`EdgeCaseTableTests`), `LineSplitter` + `FragmentSet` avec UV et cicatrices, `DrillStateMachine` + `DrillSequence`, `AnchorTransfer`, 10 000 forages enchaînés + protocole 20 000 polygones, oracle Clipper2 sur 4 128 forages (dont 801 complexes, 0 désaccord), forage complet 500 sommets à **3,83 ms** (< 4 ms), **GEOMETRY_REPORT.md v2**.
1. `GeneralCut` en version maison simple (§1.3, étape 2), puis le repli Clipper2 derrière `IPolygonBooleanOps`, journalisé dans DECISIONS.md.
2. `ResolveOverlap`, éjection des petits éclats, « morceaux qui ne se touchent plus », poche comblée.
3. **Un test de régression nommé par ligne du tableau §5.5**, soit 10 tests.
4. Fragments avec `uvOffset` (la texture reste collée à la matière), cicatrice avec sommets de couture dupliqués, consolidation au-delà de 150 fragments.
5. Machine à états du forage : Walking → Drilling → Splitting → Closing (0,25 s, secousse) → Walking.
6. Ancrage (arête, t) et reprojection des objets posés sur la planète.
7. Test de 10 000 forages enchaînés (graine fixe), port du protocole Python (20 000 polygones), mesure au Profiler (< 4 ms pour 500 sommets).
8. Mode debug : rejouer le dernier forage.
- **Passage :** tous les critères géométriques de §10 sont validés, chiffres à l'appui ; **GEOMETRY_REPORT.md v2**.

### J4 — Partie jouable (CdC §2, §3.1, §3.2) — ✅ terminé le 30/11/2026
> **Fait le 2026-11-30.** 173 tests EditMode verts. Joueur (marche, saut-fusée, forage avec aperçu pointillé), 3 ennemis (crabe, patrouilleur, fouisseur), score et combos, vies et invulnérabilité, étoiles, `PercentObjective` et `CoreObjective` dans `Core`, niveaux 1-1 et 1-2 enchaînés, rendu 2,5D (biseau, ombre de bord, post-traitement).
- `PlayerController` en abscisse curviligne, `DrillController` avec un aperçu pointillé rouge ou blanc et toutes les règles de refus de §2.
- `GameEvents` (Observer) et les 10 événements de §7.
- Un ennemi « crabe » lent, les vies (3), l'invulnérabilité, le saut-fusée.
- `PercentObjective`, `CoreObjective` (marge `coreMargin`, refus si le cœur part dans un morceau éjecté).
- `LevelLoader` avec le **niveau 1-1** entièrement défini dans un `LevelData`.
- **Passage :** une partie complète est jouable, du début à la victoire ou à la défaite. **Premier playtest**, puisque le plaisir de jeu est le critère n°1.

### J5 — Minimum du syllabus (CdC §4, §6, §8) — ✅ terminé le 30/11/2026
> **Fait le 2026-11-30.** `PlanetGrower` maison dans `Core` (sans Clipper2, 100 repousses enchaînées + oracle Clipper2) et `GrowthSource` ; `HazardZoneCycle`, `ContourArcZone`, `HazardZoneRenderer` et refus entrée/sortie en zone Active ; sauvegarde JSON dans `Application.persistentDataPath` (`SaveSystem`) ; bindings manette complets ; niveaux `1-1` à `2-3` chaînés en `LevelData` ; HUD et menus complets (Titre, Sélection de niveau, Pause, Victoire, Défaite) en **UI Toolkit**.
- `GrowthSource` et `PlanetGrower` (union Clipper2, Clean maison, revalidation, annulation si invalide, suspension pendant Splitting et Closing). Test : 100 repousses enchaînées.
- `HazardZone` (Dormant → Alerte → Actif, déphasage), zones blindées.
- Niveaux 1-2 à 2-3, menus (titre, sélection, pause, victoire, défaite), HUD, sauvegarde `PlayerPrefs`, étoiles, prise en charge de la manette.
- **Passage :** le minimum du syllabus est couvert (3 niveaux et plus, environ 10 min, flux complet).

### J6 — Silhouette, habillage, livraison
- `ShapeScorer` (IoU, avec les tests : 1 pour deux formes identiques, 0 pour deux formes disjointes, résultat symétrique), `ShapeObjective` avec un maintien de 3 s, monde 3 (Topiaire) et niveau 4-1.
- Habillage : style guide en 4 à 5 couleurs, Shader Graph (contour, cicatrice, alertes), particules, sons, musiques, page de titre et crédits.
- Équilibrage, build Windows, ReleaseNotes.
- **Passage :** le build Windows est testé sur un autre PC.

---

## 4. Ce que je peux faire, et ce qui reste à l'équipe

| L'agent (Claude + plugin Unity) | L'équipe |
|---|---|
| Écrire et tester toute la géométrie (J1 à J3) | Valider Clipper2 et l'IA générative auprès de l'enseignant |
| Créer scènes, prefabs, ScriptableObjects, Input Actions | Fournir le prototype Python et les valeurs d'équilibrage |
| Lancer les tests, lire la console, mesurer au Profiler | Jouer : playtests, ressenti, réglage de w et du rythme |
| Rédiger les rapports et DECISIONS.md | Choisir et importer les assets (licences), logos ESIEE / UGE |
| Faire un commit par tâche | Pousser sur le dépôt, relire les PR, s'organiser entre membres |

**Important pour un projet noté :** le CdC précise qu'un algorithme copié ne remplace pas une implémentation **comprise**. Je commente chaque algorithme avec sa formule. Le membre 1 (géométrie) doit relire et pouvoir expliquer chaque méthode de §1.1 avant la soutenance.

## 5. Choix de modèle
- **Opus** : J0, J2 (Cut / Merge / Clean), J3 (GeneralCut, ResolveOverlap, cas limites) et tout bug géométrique tenace.
- **Sonnet** : J1 (rendu, gizmos), J4 à J6 (gameplay, UI, niveaux, habillage).
