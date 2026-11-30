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

## 2026-11-30 — Projet renommé « Topiaire »

- Dossier `D:\Unity\Projets\NouveauJeu` renommé en `D:\Unity\Projets\Topiaire` ; `PlayerSettings.productName = "Topiaire"`.
- L'ancienne entrée « NouveauJeu » dans la liste de Unity Hub est obsolète : la retirer et ajouter `Topiaire`.
- Le modèle Unity a laissé `Assets/InputSystem_Actions.inputactions` ; les actions du jeu sont dans `Assets/Input/Topiaire.inputactions`. Le fichier du modèle sera supprimé quand le joueur sera branché (J4).
