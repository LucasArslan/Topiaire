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
