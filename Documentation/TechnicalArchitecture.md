# Architecture technique — Project Door to Heaven

## Environnement

- Unity 6000.7.1f1, Universal Render Pipeline (URP 17.7).
- C#, Visual Studio Code.
- Contrôles : nouvel Input System uniquement. L'ancienne API `UnityEngine.Input` ne fonctionne pas dans ce projet.
- Git et GitHub.

## Principes

- Architecture modulaire, avec une séparation entre la logique de jeu, l'interface et la présentation.
- Scripts spécialisés, chacun avec une responsabilité claire.
- ScriptableObjects pour les données réglables (soldats, armes, ennemis) quand ils apportent un vrai avantage.
- Code et noms (classes, méthodes, variables) en anglais.

## Organisation des dossiers

| Dossier | Contenu |
|---|---|
| `Assets/Art/` | Modèles, textures et animations : `Characters`, `Environments`, `Weapons`, `Effects` |
| `Assets/Audio/` | Sons et musiques |
| `Assets/Materials/` | Matériaux |
| `Assets/Prefabs/` | Objets préconfigurés réutilisables |
| `Assets/Scenes/` | Scènes : `MainMenu`, `CombatTest` |
| `Assets/Scripts/Core/` | Systèmes centraux (gestion des tours, initialisation) |
| `Assets/Scripts/Grid/` | Grille tactique, cases, recherche de chemin |
| `Assets/Scripts/Units/` | Soldats : sélection, déplacement, points d'action |
| `Assets/Scripts/Combat/` | Tir, dégâts, couvertures (étape ultérieure) |
| `Assets/Scripts/AI/` | Intelligence artificielle ennemie (étape ultérieure) |
| `Assets/Scripts/UI/` | Scripts de l'interface |
| `Assets/Data/` | ScriptableObjects de données : `Soldiers`, `Weapons`, `Enemies` |
| `Assets/UI/` | Ressources visuelles de l'interface |
| `Assets/Settings/` | Réglages URP (profils PC et Mobile) |
| `Documentation/` | Documents du projet (hors Unity) |

## Systèmes

Chaque système sera décrit ici une fois son architecture validée par le Game Director.

## Décisions techniques à prendre

- Caméra : Cinemachine ou script maison.
- Recherche de chemin : A* sur la grille ou NavMesh de Unity.
- Rechargement du code au lancement du mode Play (option actuellement désactivée).
- Installation du Test Framework pour les tests automatiques.
