using System.Runtime.CompilerServices;

// Les tests automatiques peuvent utiliser les fonctions "internal" du jeu
// (par exemple TacticalGrid.SetCell, pour construire une petite grille de test sans scène).
[assembly: InternalsVisibleTo("DoorToHeaven.Tests.EditMode")]
// Tests en mode Play (étape 40) : carte imposée au lancement de la scène de mission (MissionMapBuilder.PlanOverrideForTests).
[assembly: InternalsVisibleTo("DoorToHeaven.Tests.PlayMode")]
