# DECISIONS.md — Topiaire

Journal des décisions et des écarts au cahier des charges (CdC v3). Une entrée par décision : date, sujet, décision, raison, impact.

---

## 2026-11-30 — Version d'Unity : 6000.6.7f1 (pas une LTS)

- **CdC :** §0.12 « Unity LTS (version exacte à confirmer par l'équipe) ».
- **Décision :** 6000.6.7f1 (Unity 6.6), pour tous les membres de l'équipe.
- **Raison :** c'est la version déjà installée par toute l'équipe.
- **Écart :** ce n'est pas une version LTS (la LTS courante est la 6000.3). Elle a donc une durée de support plus courte. À signaler à l'enseignant.
- **Impact :** ne pas changer de version en cours de projet sans l'accord des 4 membres. Vérifier en J1 que la cible Windows x86 (32 bits) existe dans cette version.

## 2026-11-30 — Les assemblies font respecter les interdits du CdC

- **CdC :** §0.2 (géométrie en C# pur, sans UnityEngine), §0.10 et §1.2 (pas de Clipper2 dans le cas simple).
- **Décision :** `Topiaire.Core` est compilé avec `noEngineReferences = true` et sans aucune référence externe. Le compilateur refuse donc tout `using UnityEngine` ou tout appel à Clipper2 dans la géométrie. Un test d'architecture (`ArchitectureTests`) le vérifie aussi.
- **Report :** l'assembly `Topiaire.Core.Boolean` (seul endroit autorisé pour Clipper2 dans le code de jeu : repousse, IoU, repli des cas complexes) sera créé quand Clipper2 sera ajouté, en J2 ou J5, après validation par l'enseignant.

## 2026-11-30 — Touches clavier Q/D sur clavier AZERTY

- **CdC :** §2 « Marcher : flèches ou Q/D ».
- **Décision :** les actions sont liées à la **position physique** des touches (`<Keyboard>/a` et `<Keyboard>/d`, notation QWERTY du Input System). Sur un clavier AZERTY, ce sont bien les touches Q et D ; sur un clavier QWERTY, ce sont A et D, au même endroit.
- **Raison :** règle la plus simple, indépendante de la langue du clavier.

## 2026-11-30 — Valeurs de départ absentes du CdC

Le CdC ne donne pas ces valeurs. Valeurs de départ choisies, toutes réglables dans `GameConfig` :

| Paramètre | Valeur | Remarque |
|---|---|---|
| Profondeur des parois extrudées `h` | 1,0 unité | À régler au rendu (J1) |
| Vitesse de marche du robot | 3,0 unités/s | À régler au playtest (J4) |
| Largeur de galerie `w` par défaut | 0,5 unité | Dans `LevelData`, réglée niveau par niveau |
| Échelle des UV `textureScale` | 0,5 | Ajoutée en J1 ; à régler avec les vraies textures (J6) |

## 2026-11-30 — Projet renommé « Topiaire »

- Dossier `D:\Unity\Projets\NouveauJeu` renommé en `D:\Unity\Projets\Topiaire` ; `PlayerSettings.productName = "Topiaire"`.
- L'ancienne entrée « NouveauJeu » dans la liste de Unity Hub est obsolète : la retirer et ajouter `Topiaire`.
- Le modèle Unity a laissé `Assets/InputSystem_Actions.inputactions` ; les actions du jeu sont dans `Assets/Input/Topiaire.inputactions`. Le fichier du modèle sera supprimé quand le joueur sera branché (J4).

## 2026-11-30 — J1 : tolérance des prédicats (« colinéaire » sur la grille)

- **CdC :** §1.4 (prédicats écrits une fois), §5.1 (aucun triplet colinéaire inutile) ; le CdC ne fixe pas de seuil.
- **Décision :** un produit vectoriel est considéré nul si |valeur| ≤ ½ · grille² = 5e-7 (`GeometryConstants.OrientationTolerance`).
- **Raison :** tous les sommets sont arrondis sur la grille de 0,001. Pour de tels points, le produit vectoriel exact est un multiple entier de grille² = 1e-6 ; l'erreur d'arrondi binaire (~1e-14) est négligeable devant le seuil. On distingue donc exactement « aligné » (0) du plus petit virage possible (1e-6), sans tolérance arbitraire.
- **Conséquence :** `Validate`, l'ear clipping et le test de croisement supposent des points arrondis sur la grille. `Planet` arrondit le contour du niveau au chargement ; toute opération de J2 arrondira sa sortie avec `PolygonUtils.Snap`.
- **Rejeté :** un seuil en distance au segment égal à ε. Il aurait déclaré invalides les contours lisses (un cercle de 500 sommets de rayon 5 a des sommets à 0,0001 de la corde).

## 2026-11-30 — J1 : contacts entre arêtes et contour du niveau

- Deux arêtes non adjacentes qui se **touchent** (sans se croiser) rendent le contour invalide (`SelfIntersection`) : un contour qui se touche n'est pas simple, et l'ear clipping comme la découpe le supposent.
- Un contour de niveau en sens horaire est **refusé** avec un message d'erreur, et non retourné automatiquement : c'est la règle la plus simple, et le message dit au level designer quoi corriger.

## 2026-11-30 — J1 : cible Windows x86 disponible

- Vérifié dans l'éditeur 6000.6.7f1 : `BuildTarget.StandaloneWindows` (32 bits) est supporté (players `win32_*` installés). La cible du CdC §0.8 est donc tenable ; le basculement de l'architecture (actuellement x64) se fera au premier build (J6).

## 2026-11-30 — J2 : critère du « cas simple »

- **CdC :** §5.2 et §5.5 (GeneralCut pour les cas complexes), sans définition précise du cas simple.
- **Décision :** cas simple = exactement 2 intersections sur **chacune** des trois droites t = −w/2, t = 0 et t = +w/2, sur **toute** la droite (on ne filtre pas sur s ≤ sExit). Sinon, `GeneralCut` (refus `ComplexCase` en J2).
- **Raison :** avec 2 intersections par droite sur un contour simple anti-horaire, l'arc a0 → a1 est entièrement du côté t < −w/2 et l'arc b1 → b0 du côté t > +w/2. Le résultat est alors garanti sans croisement, et la preuve est courte. Filtrer sur s aurait laissé passer des formes concaves où un arc revient traverser la galerie.

## 2026-11-30 — J2 : arête presque parallèle à une droite de coupe

- Si |tQ − tP| < ε, on ne divise pas : le point d'intersection est le milieu de l'arête (elle est alors entièrement à moins de ε de la droite). Le test de traversée reste strict, `(tP < c) != (tQ < c)` : un sommet posé sur la droite compte du côté t ≥ c, et une arête posée sur la droite n'est pas une traversée.

## 2026-11-30 — J2 : seuil de longueur d'arête adapté à la grille

- **Constat :** en `double`, 3.002 − 3 vaut un peu moins de 0,002 ; une arête de longueur exactement ε sur la grille était déclarée trop courte.
- **Décision :** `GeometryConstants.MinEdgeLengthSquared = ε² − ½ · grille² = 3,5e-6`, utilisé par `Validate` et `Clean`. Entre points de la grille, la longueur au carré est un multiple entier de 1e-6 : le seuil garde exactement les arêtes ≥ ε (4e-6) et rejette les autres (≤ 3e-6). ε n'est pas modifié.

## 2026-11-30 — J2 : nettoyage avant arrondi et aiguilles

- **Constat :** le protocole aléatoire a trouvé deux formes valides dont le contour fusionné se touchait **après** arrondi : une pointe où a1 et b1 sont à 0,001 l'un de l'autre, et une aiguille de 0,00017 d'épaisseur (arête posée sur la droite de coupe). Exactes avant arrondi, elles ne sont pas représentables sur la grille.
- **Décision :** (1) `Merge` fait un premier `Clean` dans le repère de forage, avant le retour au monde et l'arrondi, puis un second après. (2) `Clean` retire la pointe d'une **aiguille** : angle aigu au sommet et épaisseur (distance du voisin le plus proche à la droite de l'autre arête) inférieure à ε, avec le même seuil que la soudure. Un virage presque plat (angle obtus) n'est jamais concerné : le choix de J1 pour les cercles lisses reste valable.
- **Conséquence :** l'aire retirée est de l'ordre de ε × longueur de la pointe (≤ 1e-5 dans les cas observés). Les deux cas sont des tests de régression.

## 2026-11-30 — J2 : `Overlap` dans le cas simple

- Après translation, A est du côté t ≤ 0 et B du côté t ≥ 0 : un vrai chevauchement est impossible dans le cas simple ; seuls des contacts dus à l'arrondi sont possibles, et ils sont traités par le nettoyage ci-dessus. `ResolveOverlap` reste un refus en J2. Les tests aléatoires vérifient zéro `Overlap` sur 30 200 forages.

## 2026-11-30 — J2 : écart d'aire, avant ou après arrondi ?

- **CdC :** §10, écart d'aire < 0,01 %.
- **Mesure :** avant arrondi, l'écart est ≈ 1e-15 (l'algorithme est exact). Après arrondi, la moyenne est de 0,007 % à 0,016 % selon la série, et le maximum atteint 0,31 % sur des formes de rayon 1 (protocole des 20 000 polygones).
- **Décision provisoire :** les tests vérifient le critère **avant arrondi** (`MergeResult.RawRelativeAreaError`) et publient l'écart après arrondi dans GEOMETRY_REPORT.md. **À confirmer avec l'équipe ou l'enseignant en J3.** Le CdC impose la grille de 0,001 : sur une forme de quelques unités d'aire, l'arrondi seul dépasse 0,01 %.

## 2026-11-30 — J2 : protocole « prototype Python » reconstitué

- Le script d'origine n'a pas été fourni (PLAN.md, D4). Le protocole des 20 000 polygones est reconstitué dans `DrillRandomTests.PythonProtocol_TwentyThousandConvexOrStarPolygons` : moitié convexes, moitié étoilés, 3 à 29 sommets, rayon 1 à 5, graine 2026. À remplacer par le générateur d'origine s'il est fourni.

## 2026-11-30 — J2 : Clipper2 comme oracle des tests

- **CdC :** §1.3 (Clipper2 autorisé dans les tests), §1.5 étape 4, §12 (validation par l'enseignant).
- **Décision :** Clipper2 **1.5.4** (NuGet, Boost 1.0) placé dans `Assets/Tests/ThirdParty/Clipper2/`, importé pour l'**éditeur seulement** et en **référence explicite** : seule l'assembly `Topiaire.Tests.EditMode` le déclare. Il n'entre dans aucun build.
- **Version :** 1.5.4 plutôt que 2.0.0, sortie récemment avec un changement de version majeure ; à revoir si le repli de J3 en a besoin.
- **Oracle :** même découpe et même union faites par Clipper2 dans le repère de forage. Borne de comparaison : aire(XOR) ≤ périmètre × grille, car chaque sommet arrondi se déplace d'au plus ½·grille·√2. Résultat : 0 désaccord sur 3 337 forages (puis 4 128 forages dont 801 cas complexes en J3).
- **Reste à faire :** obtenir la validation de l'enseignant avant d'activer Clipper2 dans les builds du jeu (repli de `GeneralCut` / `ResolveOverlap`, repousse en J5, IoU en J6).

## 2026-11-30 — J3 : `GeneralCut` maison et isolation de `Topiaire.Core.Boolean`

- **CdC :** §1.3 (étapes 2 et 3), §5.5 (10 cas limites), §12 (validation de Clipper2).
- **Décision :** `PlanetCutter.GeneralCut` résout en C# pur (sans Clipper2) les formes concaves à multiples intersections, les entailles, les forages rasants et la séparation en 3 morceaux ou plus en parcourant la composante connexe M* de P ∩ {|t| ≤ w/2} contenant [E, X]. Seuls deux sous-cas passent par l'interface `IPolygonBooleanOps` : (1) M* déborde longitudinalement au-delà de s ∈ [−w, sExit + w] ; (2) `ResolveOverlap` quand deux bras concaves se chevauchent après translation ±w/2·t̂.
- **Isolation :** `ClipperBooleanOps` vit dans `Topiaire.Core.Boolean` avec `includePlatforms: ["Editor"]`. Tant que la validation enseignant n'est pas acquise, aucun binaire Clipper2 n'entre dans un build joueur ; si `Fallback == null`, ces deux sous-cas renvoient un refus propre (`ComplexCase` / `Overlap`) en conservant l'ancien contour.

## 2026-11-30 — J4 : valeurs de gameplay, rendu 2,5D et HUD provisoire

- **Valeurs ajoutées dans `GameConfig` / composants (absentes du CdC, réglables sans recompiler) :**
  - durées d'animation du forage : `drillingDuration = 0,30 s`, `splittingDuration = 0,15 s`, `closingDuration = 0,25 s` ;
  - seuil d'éclat `splinterArea = 0,05` unité², secousse caméra `impactShakeAmplitude = 0,12`, `impactShakeDuration = 0,15 s` ;
  - rendu 2,5D : bord arrondi `bevelWidth = 0,32` (`bevelSegments = 6`), ombre de bord `edgeShadeWidth = 0,7`, cicatrice `scarWidth = 0,05`.
- **Performance du rendu (< 4 ms pour 500 sommets, CdC §10) :** `RecalculateNormals`/`RecalculateTangents` ont été remplacés par des normales et tangentes analytiques, et `RayToContour` (ombre de bord) interroge une grille uniforme d'arêtes (`EdgeGrid`, O(n) au lieu de O(n²)). Médiane mesurée sur 500 sommets : **3,83 ms** tout compris (dont 1,17 ms pour le mesh).
- **HUD provisoire :** `GameSession` affiche l'état de la partie en IMGUI en J4 afin de valider immédiatement la boucle de jeu complète ; le remplacement par **UI Toolkit** est planifié en J5.

## 2026-11-30 — J4 : `PercentObjective` et `CoreObjective` dans `Topiaire.Core`

- **CdC :** §3.1 (`PercentObjective`), §3.2 (`CoreObjective`, marge `coreMargin`), §0.2 (logique testable dans `Core`).
- **Décision :** `LevelObjective`, `PercentObjective`, `CoreObjective`, `ObjectiveState` et `ObjectiveSet` sont dans `Topiaire.Core` (sans `UnityEngine`). `CoreObjective.GalleryClearsCore` calcule la distance exacte du noyau au rectangle de la galerie dans le repère de forage ; un forage qui entre dans `coreMargin` est refusé avec `DrillRefusal.CoreTooClose` avant la fusion. `LevelObjectives` traduit `LevelData` en `ObjectiveSet` au chargement du niveau.

## 2026-11-30 — J5 : repousse `PlanetGrower` en C# pur dans `Topiaire.Core`

- **CdC :** §4.1 (foyers de repousse, bourgeons), §12 (Clipper2 non encore validé pour les builds joueur).
- **Décision :** `PlanetGrower` calcule en C# pur dans `Topiaire.Core` (sans Clipper2) le contour extérieur de `P ∪ B` ainsi que les lobes ajoutés `B \ P` (pour conserver intacts les fragments UV existants dans `FragmentSet.ApplyGrowth`), par parcours des intersections alternantes entre le contour et l'octogone du bourgeon, suivi de `Snap`, `Clean` et `Validate` (et repli optionnel `IPolygonBooleanOps` si fourni). Si un invariant échoue, la repousse est annulée et l'ancien contour est conservé.
- **Validation :** 0 désaccord avec `ClipperBooleanOps` sur formes convexes, en peigne et étoilées ; 100 repousses enchaînées et alternance forage/repousse sans erreur (`PlanetGrowerTests`).

## 2026-11-30 — J5 : sauvegarde JSON et UI Toolkit

- **Sauvegarde :** enregistrée en JSON dans `Application.persistentDataPath/topiaire_save.json` (`SaveSystem` / `PlayerProgress`), stockant les identifiants de niveaux débloqués (`"1-1"` par défaut), les meilleures étoiles et le meilleur score par niveau.
- **UI :** remplacement intégral de l'IMGUI provisoire de `GameSession` par **UI Toolkit** (`Assets/UI/TopiaireUI.uxml`, `TopiaireUI.uss`, `TopiaireTheme.tss`, `PanelSettings.asset`, `TopiaireUIController` dans `Topiaire.UI`), couvrant le HUD temps réel, les popups de combo et les 5 écrans (Titre, Sélection de niveau, Pause, Victoire, Défaite) navigables à la souris, au clavier et à la manette.


