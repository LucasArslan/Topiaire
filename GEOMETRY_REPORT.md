# GEOMETRY_REPORT.md — Topiaire

Rapport demandé par le CdC §1.6. **Version 1 : fin de J2 (découpe et soudure, cas simple), 2026-11-30.**
La v2 viendra en fin de J3 (cas limites, repli Clipper2, mesures au Profiler).

Tous les chiffres ci-dessous sont produits par les tests EditMode (`DrillRandomTests`), qui les écrivent dans
`Logs/GeometryStats_*.txt`. Graines fixes : les chiffres sont reproductibles.

---

## 1. Algorithmes implémentés

Tout est dans `Topiaire.Core` (C# pur, `noEngineReferences`, aucune bibliothèque externe). Coordonnées en `double`,
sommets arrondis sur la grille de 0,001 en sortie de chaque opération, ε = 0,002.

| Classe / méthode | Rôle | Formule / méthode | Coût |
|---|---|---|---|
| `DrillFrame` | Repère de forage | Origine E, ŝ = d/‖d‖, t̂ = ŝ tourné de +90°. Local : (s, t) = ((p−E)·ŝ, (p−E)·t̂). Repère direct : aires et sens conservés | O(1) par point |
| `DrillFrame.TryFindExit` | Sortie X | Arêtes qui traversent t = 0 (test strict), s = sP + k(sQ−sP), k = −tP/(tQ−tP) ; plus petit s > ε | O(n) |
| `DrillFrame.Crossings` | Intersections avec t = c | Test strict `(tP < c) != (tQ < c)` ; arête presque parallèle (\|Δt\| < ε) : milieu, sans division ; tri par s | O(n) |
| `PolygonUtils.Arc` | Arc entre deux intersections | Point de départ, sommets from.Edge+1 … to.Edge modulo n, point d'arrivée | O(longueur de l'arc) |
| `PlanetCutter.Cut` | Destruction (§5.2) | A = arc a0 → a1 (côté t < −w/2), B = arc b1 → b0 (côté t > +w/2). Refus typés | O(n) |
| `PlanetMerger.Merge` | Rassemblement (§5.3) | A translaté de +w/2·t̂, B de −w/2·t̂ ; contour = arc A puis arc B (jonctions implicites sur t = 0) ; contrôle d'aire ; Clean local ; retour monde ; Snap ; Clean ; Validate | O(n) + Validate |
| `PolygonUtils.Clean` | Nettoyage | Jusqu'à stabilité : soudure des sommets à moins de ε, retrait des colinéaires (dont pics aller-retour) et des aiguilles plus fines que ε | O(n) en pratique |
| `PolygonUtils.Validate` | Invariants §5.1 | ≥ 3 sommets, arêtes ≥ ε, pas de colinéaire, pas de croisement ni contact, aire > 0 | O(n log n + k) |
| `PolygonUtils.HasSelfIntersection` | Croisements | Balayage : arêtes triées par x minimal, comparées seulement si leurs intervalles en x se recouvrent | O(n log n + k) |
| `PolygonUtils.ClosestPointOnContour`, `InwardNormal` | Point d'entrée et direction du forage de debug | Projection bornée sur chaque arête ; normale = arête tournée de +90°, normalisée | O(n) |

**Pourquoi l'aire est conservée exactement avant arrondi.** Après translation, les deux segments de jonction
(a1 → b1 et b0 → a0) sont sur la droite t = 0. En repère local, un segment posé sur t = 0 ne contribue pas à la
formule du lacet. Translater selon t un arc fermé par une corde sur une droite t = constante ne change pas son aire.
On a donc aire(fusion) = aire(A) + aire(B), aux erreurs de calcul flottant près. Écart mesuré : au plus 1,0e-15.

**Critère du « cas simple ».** Exactement 2 intersections sur chacune des trois droites t = −w/2, t = 0, t = +w/2.
Toute autre situation part dans `GeneralCut`, qui refuse en J2 (`ComplexCase`) et sera écrit en J3.

---

## 2. Cas non couverts en J2 (refusés proprement, ancien contour conservé)

| Refus | Situation | Prévu en |
|---|---|---|
| `ComplexCase` | Plus de 2 intersections sur une des trois droites (forme concave traversée, galerie qui coupe une dent) | J3 : GeneralCut maison, puis repli Clipper2 |
| `PiecesDisconnected` | Partie commune des deux cordes ≤ ε : les morceaux ne se toucheraient plus | J3 : éjecter le plus petit (§5.5) |
| `Overlap` | Chevauchement après translation | J3 : ResolveOverlap. **Jamais observé** en J2 après les corrections ci-dessous |
| `TooShort`, `NoExit` | Galerie < 2w, rayon sans sortie | Refus définitifs (règles du CdC) |

---

## 3. Usages de Clipper2

**Aucun dans le jeu.** Clipper2 1.5.4 sert uniquement d'**oracle dans les tests** (§1.5, étape 4) :
`ClipperOracleTests`. La DLL est réservée à l'éditeur et seule l'assembly `Topiaire.Tests.EditMode` la référence ;
`Topiaire.Core` ne peut pas la voir (asmdef et test `ArchitectureTests`). Voir CREDITS.md et DECISIONS.md.

---

## 4. Résultats chiffrés

L'« écart brut » est mesuré avant arrondi : c'est l'exactitude de l'algorithme. L'« écart final » est mesuré après
Snap et Clean : c'est l'effet de la grille de 0,001 et des soudures sous ε.

| Série | Forages | Réussis | Refus | Écart brut max | Écart final max | Écart final moyen |
|---|---|---|---|---|---|---|
| 100 forages réussis, formes convexes aléatoires (graine 20261201) | 101 | 100 | TooShort 1 | 4,4e-16 | 2,8e-4 | 6,6e-5 |
| 100 forages enchaînés, planète convexe de 64 sommets, w = 0,4 (graine 42) | 100 | 61 | TooShort 27, ComplexCase 11, PiecesDisconnected 1 | 6,8e-16 | 1,4e-3 | 1,6e-4 |
| 10 000 forages enchaînés jusqu'au refus (graine 1) | 10 000 | 8 123 | TooShort 985, ComplexCase 891, NoExit 1 | 1,0e-15 | 5,4e-4 | 7,2e-5 |
| Protocole « prototype Python » : 20 000 polygones convexes ou étoilés (graine 2026) | 20 000 | 14 239 | TooShort 2 477, ComplexCase 3 284 | 8,9e-16 | 3,1e-3 | 1,3e-4 |

- **Oracle Clipper2** (5 000 formes convexes ou étoilées, graine 31) : 3 337 forages réussis comparés, **0 désaccord**.
  Pour chacun : A = P ∩ {t < −w/2} et B = P ∩ {t > +w/2} calculés par Clipper2 sont d'un seul tenant et ont la même
  aire que les nôtres (écart max 8,7e-6, au niveau de l'arrondi à 1e-6 de Clipper2) ; l'union translatée est un seul
  contour, et aire(XOR avec notre fusion) ≤ 0,47 × (périmètre × grille), soit au plus 0,39 % de l'aire.
- **Aucun** `InvalidResult`, `AreaNotConserved` ni `Overlap`, aucune exception, sur 30 200 forages.
- Tout contour produit passe `Validate` (vérifié dans les tests après chaque succès).
- **Critère du CdC §10** (écart < 0,01 %) :
  - **tenu avant arrondi** : ≈ 1e-15 ;
  - après arrondi, l'écart moyen va de 0,007 % à 0,016 % selon la série ;
  - le maximum atteint 0,31 % sur les plus petites formes du protocole (rayon 1, quelques unités d'aire), où un déplacement de 0,0005 par sommet pèse le plus.

  **À trancher en J3 :** le critère porte-t-il sur l'algorithme (avant arrondi) ou sur le contour final ? Voir DECISIONS.md.
- **Protocole Python :** le script d'origine n'a pas été fourni (PLAN.md, D4), le protocole est donc **reconstitué** :
  - moitié de formes convexes (points sur un cercle), moitié de formes étoilées ;
  - 3 à 29 sommets, rayon 1 à 5 ;
  - entrée aléatoire sur une arête, w entre 0,1 et 0,5.

  181 formes générées étaient invalides après arrondi et ont été écartées avant forage.

### Cas trouvés par les tests aléatoires et corrigés

Deux formes valides donnaient un contour qui se touchait après arrondi (refus `Overlap`) :

1. **Pointe fine à la sortie :** a1 et b1 à 0,001 l'un de l'autre ; les deux bords de la pointe se touchaient
   une fois arrondis.
2. **Arête posée sur la droite de coupe :** une aiguille de 0,00017 d'épaisseur le long de la jonction.

Deux corrections :

- un premier `Clean` dans le repère de forage, avant l'arrondi ;
- dans `Clean`, le retrait des aiguilles plus fines que ε.

Les deux cas sont devenus des tests de régression (`CutMergeTests.Merge_*SurvivesRounding`).

---

## 5. Mesures de temps

| Mesure | Résultat | Budget CdC |
|---|---|---|
| Coupe + fusion (sans mesh), cercle de 500 sommets, éditeur, 30 mesures | médiane 0,36 ms, max 0,39 ms | < 4 ms avec le mesh |

Il s'agit d'une mesure indicative, faite au chronomètre dans l'éditeur. La mesure officielle au Profiler, avec la
reconstruction du mesh et du collider, est prévue en J3.

---

## 6. Démonstration

Scène `Assets/Scenes/Debug/J2_Drill.unity`, avec le composant `DebugDriller` sur la planète :

- **En jeu :** la galerie s'affiche sous la souris (Gizmos verts si le forage est accepté, rouges sinon), et le clic gauche fore.
- **En édition :** menu contextuel « Forer au hasard ».

Capture : `Docs/J2_forages.png` (7 forages réussis sur 12 tentatives ; refus TooShort et ComplexCase).
