# GEOMETRY_REPORT.md — Topiaire

Rapport demandé par le CdC §1.6. **Version 2 : fin de J3 / J4 (cas limites, GeneralCut maison, repli Clipper2 isolé, fragments UV, mesures au Profiler), 2026-11-30.**

Tous les chiffres ci-dessous sont produits par les tests EditMode (`DrillRandomTests`, `ClipperOracleTests`, `DrillSequenceTests`), qui les écrivent dans `Logs/GeometryStats_*.txt`. Graines fixes : les chiffres sont reproductibles.

---

## 1. Algorithmes implémentés

Tout le cœur géométrique est dans `Topiaire.Core` (C# pur, `noEngineReferences = true`, aucune bibliothèque externe). Coordonnées en `double`, sommets arrondis sur la grille de 0,001 en sortie de chaque opération, ε = 0,002.

| Classe / méthode | Rôle | Formule / méthode | Coût |
|---|---|---|---|
| `DrillFrame` | Repère de forage | Origine E, ŝ = d/‖d‖, t̂ = ŝ tourné de +90°. Local : (s, t) = ((p−E)·ŝ, (p−E)·t̂). Repère direct : aires et sens conservés | O(1) par point |
| `DrillFrame.TryFindExit` | Sortie X | Arêtes qui traversent t = 0 (test strict), s = sP + k(sQ−sP), k = −tP/(tQ−tP) ; doublons à moins de ε fusionnés ; plus petit s > ε | O(n) |
| `DrillFrame.Crossings` | Intersections avec t = c | Test strict `(tP < c) != (tQ < c)` ; arête presque parallèle (\|Δt\| < ε) : milieu, sans division ; tri par s | O(n) |
| `PolygonUtils.Arc` | Arc entre deux intersections | Point de départ, sommets from.Edge+1 … to.Edge modulo n, point d'arrivée | O(longueur de l'arc) |
| `PlanetCutter.Cut` | Destruction, cas simple (§5.2) | 2 intersections sur t = −w/2, 0, +w/2 : A = arc a0 → a1, B = arc b1 → b0 ; si A ou B est un éclat (< `splinterArea`), éjecté (`Notch`) | O(n) |
| `PlanetCutter.GeneralCut` | Destruction, cas complexes (§5.5) | Parcours de la composante connexe M* de P ∩ {\|t\| ≤ w/2} contenant [E, X] ; P \ M* obtenu par cordes inversées ; garde l'entaille ou les 2 plus grands morceaux de part et d'autre ; repli `IPolygonBooleanOps` si M* déborde de s ∈ [−w, sExit + w] | O(n + k log k) |
| `PlanetMerger.Merge` | Rassemblement (§5.3, §5.5) | Entaille (`Notch`) : inchangé. Cordes disjointes (partie commune ≤ ε) : garde le plus grand, éjecte l'autre. Sinon : translation ±w/2·t̂, contrôle d'aire, Clean local, Snap, Clean, Validate ; en cas de chevauchement (`Overlap` / `NeedsUnion`), `ResolveOverlap` via `IPolygonBooleanOps` (poche fermée comblée, contour extérieur gardé) | O(n) + Validate |
| `LineSplitter` | Découpe de fragments UV (§5.4) | Découpe d'un polygone quelconque par un demi-plan t ≤ c ou t ≥ c (parcours d'arcs et cordes sur la droite) pour mettre à jour les fragments de texture sans Clipper2 | O(m log m) par fragment |
| `AnchorTransfer` / `ContourPath` | Suivi des objets ancrés (§5.6) | Abscisse curviligne cyclique, transfert d'une ancre (arête, t) ou d'un point intérieur (noyau, zone) à travers la coupe et la translation ±w/2·t̂ | O(n) |
| `PolygonUtils.Clean` | Nettoyage | Jusqu'à stabilité : soudure des sommets à moins de ε, retrait des colinéaires (dont pics aller-retour) et des aiguilles d'angle aigu plus fines que ε | O(n) en pratique |
| `PolygonUtils.Validate` | Invariants §5.1 | ≥ 3 sommets, arêtes ≥ ε, pas de colinéaire, pas de croisement ni contact (`HasSelfIntersection` par balayage), aire > 0 | O(n log n + k) |
| `LevelObjective` (`PercentObjective`, `CoreObjective`) | Objectifs de niveau (§3.1, §3.2) | Progression = (A0 − A) / (A0 − Acible) bornée à [0, 1] ; distance point-rectangle de galerie ≥ `coreMargin` | O(1) |

**Pourquoi l'aire est conservée exactement avant arrondi (cas sans chevauchement ni poche).** Après translation, les segments de jonction sont sur la droite t = 0. En repère local, un segment posé sur t = 0 ne contribue pas à la formule du lacet, et translater selon t un arc fermé par une corde sur une droite t = constante ne change pas son aire. On a donc aire(fusion) = aire(A) + aire(B), aux erreurs flottantes près (écart mesuré ≤ 1,1e-15).

---

## 2. Couverture du tableau des 10 cas limites (CdC §5.5)

Chaque ligne du tableau §5.5 possède un test de régression dédié dans `EdgeCaseTableTests` :

| # | Cas limite | Détection | Traitement | Test NUnit |
|---|---|---|---|---|
| 1 | Rayon passant par un sommet | Deux sorties à moins de ε | Fusion des doublons | `Row01_RayThroughAVertex_DuplicateExitsAreMerged` |
| 2 | Arête parallèle à une droite de coupe | \|tQ − tP\| < ε | Pas de division ; les arêtes voisines donnent les points | `Row02_EdgeParallelToACutLine_NoDivision` |
| 3 | Forage rasant | Une droite ne coupe pas le contour, ou morceau < `splinterArea` | Éclat éjecté (`Debris`), le gros morceau ne bouge pas (`Notch`) | `Row03_GrazingDrill_SplinterIsEjectedAndTheBigPieceStays` |
| 4 | Forme concave : encoche dans la galerie | > 2 intersections sur une des trois droites | `GeneralCut` maison : seule la composante M* contenant [E, X] est retirée | `Row04_ConcaveShape_GeneralCutRemovesOnlyTheGallery` |
| 5 | 3 morceaux ou plus | Plusieurs composantes dans P \ M* | Garde les 2 plus grands de part et d'autre ; les autres sont éjectés | `Row05_ThreePieces_KeepTheLargestOnEachSide` |
| 6 | Chevauchement après translation | Croisement détecté après translation ou morceaux multi-cordes | Sans repli : refus `Overlap`. Avec repli : `ResolveOverlap` garde le contour extérieur | `Row06_OverlapAfterTranslation_ResolveOverlapKeepsTheOuterContour` |
| 7 | Poche fermée (trou) après union | Contour intérieur dans l'union | Poche comblée (seul le contour extérieur anti-horaire est conservé), aire recalculée | `Row07_ClosedPocketAfterUnion_IsFilled` |
| 8 | Morceaux qui ne se touchent plus | Partie commune des cordes ≤ ε | Garde le plus grand morceau, éjecte l'autre (`Rejoined = false`) | `Row08_PiecesNoLongerTouching_KeepTheLargest` |
| 9 | Résultat invalide | `PolygonUtils.Validate` échoue | Forage annulé (`InvalidResult`), ancien contour conservé, entrées journalisées | `Row09_InvalidResult_IsRefusedWithoutAContour` |
| 10 | Cœur dans un morceau éjecté (ou trop proche) | Test d'appartenance du noyau au morceau éjecté / distance < `coreMargin` | Forage refusé (`CoreEjected` / `CoreTooClose`), ancien contour conservé | `Row10_CoreInAnEjectedPiece_IsRefused` + `ObjectiveTests` |

---

## 3. Usages de Clipper2 et isolation architecturale

- **`Topiaire.Core`** ne référence ni `UnityEngine` ni `Clipper2` (`ArchitectureTests` le vérifie par réflexion). Le cas simple et `GeneralCut` maison (tant que M* ne déborde pas de s ∈ [−w, sExit + w] et que A+w/2 et B−w/2 ne se chevauchent pas) fonctionnent **100 % sans Clipper2**.
- **`Topiaire.Core.Boolean`** implémente `IPolygonBooleanOps` (`ClipperBooleanOps`, Clipper2 1.5.4) et est compilé pour l'**éditeur uniquement** (`includePlatforms: ["Editor"]`) tant que l'enseignant n'a pas validé Clipper2 pour le jeu (CdC §12). Dans le jeu, `Planet.BooleanOps` vaut `null` par défaut : les rares cas où la bande déborde au-delà de la galerie ou où deux bras concaves se chevauchent après translation sont alors refusés proprement (`ComplexCase` / `Overlap`) sans jamais corrompre la planète.
- **Oracle de test (`ClipperOracleTests`)** : compare la découpe et la fusion maison à Clipper2 sur 5 000 formes convexes et étoilées.

---

## 4. Résultats chiffrés (séries aléatoires reproductibles)

L'« écart brut » est mesuré avant arrondi (hors cas d'union avec recouvrement ou poche comblée). L'« écart final » est mesuré après `Snap` et `Clean`.

| Série | Forages | Réussis | GeneralCut | Repli Clipper2 | Refus | Écart brut max | Écart final max | Écart final moyen |
|---|---|---|---|---|---|---|---|---|
| 100 forages réussis, convexes (graine 20261201) | 101 | 100 | 0 | 0 | TooShort 1 | 4,4e-16 | 2,8e-4 | 6,6e-5 |
| 100 forages enchaînés, convexe 64 sommets (graine 42) | 100 | 62 | 5 | 0 | TooShort 32, ComplexCase 6 | 7,0e-16 | 1,4e-3 | 1,3e-4 |
| 10 000 enchaînés, **sans repli** (graine 1) | 10 000 | 8 445 | 701 | 0 | TooShort 1 061, ComplexCase 483, Overlap 10, NoExit 1 | 9,7e-16 | 9,3e-4 | 6,6e-5 |
| 10 000 enchaînés, **avec repli** (graine 1) | 10 000 | 8 851 | 1 479 | 641 | TooShort 1 148, NoExit 1 (**0 ComplexCase, 0 Overlap**) | 1,1e-15 | 9,1e-4 | 6,1e-5 |
| Protocole Python 20 000 polygones, **sans repli** (graine 2026) | 20 000 | 16 809 | 2 613 | 0 | TooShort 2 477, ComplexCase 671, Overlap 43 | 8,9e-16 | 3,1e-3 | 1,2e-4 |
| Protocole Python 20 000 polygones, **avec repli** (graine 2026) | 20 000 | 17 523 | 3 284 | 714 | TooShort 2 477 (**0 ComplexCase, 0 Overlap**) | 8,9e-16 | 3,1e-3 | 1,2e-4 |

- **Oracle Clipper2** (5 000 formes convexes ou étoilées, graine 31) : **4 128 forages réussis comparés (dont 801 cas complexes : `GeneralCut`, entailles, éjections), 0 désaccord**. Écart max d'aire des morceaux : 1,04e-4 ; aire(XOR) / (périmètre × grille) ≤ 0,467 (au plus 0,39 % de l'aire).
- **Zéro `InvalidResult`, zéro `AreaNotConserved`, zéro exception** sur l'ensemble des > 60 000 forages testés. Tout contour produit passe `PolygonUtils.Validate`.

---

## 5. Mesures de performance au Profiler (< 4 ms pour 500 sommets, CdC §10)

Test automatisé `DrillSequenceTests.Profiler_DrillOn500Vertices_IsUnder4Ms` sur un contour étoilé/ondulé de **500 sommets** (`Blob500`), forage complet incluant découpe, fusion, découpe des fragments UV, reconstruction du Mesh 2,5D (face, parois biseautées à 6 segments, cicatrices, ombre de bord) et mise à jour du `PolygonCollider2D` :

| Étape | Médiane (33 à 40 mesures, éditeur) | Détail d'optimisation |
|---|---|---|
| Coupe + fusion (`Topiaire.Drill`) | **0,42 ms** | Parcours O(n) + balayage O(n log n) |
| Fragments UV (`Topiaire.Drill.Fragments`) | **0,85 ms** | Triangulation mise en cache par fragment ; seuls les fragments coupés sont retriangulés |
| Mesh complet (`Topiaire.Drill.Mesh`) | **1,17 ms** | Normales et tangentes analytiques (sans `RecalculateNormals`/`Tangents`) ; rayon d'ombre de bord `RayToContour` accéléré en O(n) par grille uniforme d'arêtes (`EdgeGrid`) |
| Collider (`Topiaire.Drill.Collider`) | **0,94 ms** | `PolygonCollider2D.SetPath` avec liste pré-allouée |
| **Total forage complet** | **3,83 ms** (budget CdC : **< 4,0 ms**) | Test `Profiler_DrillOn500Vertices_IsUnder4Ms` vert |

*(Coupe + fusion seules, sans mesh ni fragments : médiane **0,36 ms**, max **0,38 ms** sur 30 mesures.)*

---

## 6. Fragments UV, animation de forage et démonstration

- **Fragments UV (`FragmentSet`, `PlanetMeshBuilder`)** : chaque fragment garde son `UvOffset` et sa triangulation ; lors d'un forage, `LineSplitter` découpe les fragments le long des droites de la galerie, décale ceux de A et B de ±w/2·t̂, supprime ceux d'aire < `minFragmentArea` (0,01) et consolide au-delà de `maxFragments` (150). Les coutures sont rendues sur le sous-mesh des cicatrices.
- **Animation (`DrillStateMachine`, `DrillSequence`)** : la géométrie finale est calculée d'un seul coup au déclenchement ; l'animation traverse `Walking → Drilling → Splitting → Closing (0,25 s, secousse caméra) → Walking` puis applique le contour final et transfère les ancres (`PlanetAnchor`).
- **Scène jouable** : `Assets/Scenes/Level_1-1.unity` (enchaînement vers `Level_1-2` via `LevelData.nextLevel`), et `DebugDriller` (aperçu et rejeu du dernier forage).
