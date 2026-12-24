using System.Collections.Generic;

namespace DoorToHeaven.Maps
{
    /// <summary>
    /// Réglages d'une carte générée (étape 40) : taille, relief, densité des obstacles, groupes d'ennemis.
    /// Préparés par MissionMapRules à partir de l'environnement (MapEnvironmentData) et du type de mission ;
    /// les tests les remplissent directement.
    /// </summary>
    public sealed class MapGenerationSettings
    {
        /// <summary>Plus petit côté accepté : la porte, la zone d'arrivée et les ennemis doivent tenir.</summary>
        public const int MinSize = 32;

        public int Width = 48;
        public int Depth = 48;

        /// <summary>Nombre de soldats envoyés (1 à 9) : leurs positions de départ dans la zone d'arrivée.</summary>
        public int SquadSize = 4;

        // --- Relief ---
        /// <summary>Part de la carte en hauteur (niveau 1 ou plus), environ.</summary>
        public float HillCoverage = 0.22f;
        /// <summary>Part des hauteurs qui montent au niveau 2.</summary>
        public float HighGroundShare = 0.3f;
        /// <summary>Niveau le plus haut (1 à 3).</summary>
        public int MaxLevel = 2;
        /// <summary>Taille des collines, en cases (longueur d'onde du bruit).</summary>
        public float ReliefScale = 11f;
        /// <summary>Un plateau plus petit (en cases) est aplani.</summary>
        public int MinPlateauArea = 8;

        // --- Obstacles ---
        /// <summary>Part moyenne des cases libres qui reçoivent un arbre.</summary>
        public float TreeDensity = 0.08f;
        /// <summary>0 : arbres répartis partout ; 1 : regroupés en bosquets denses avec des clairières.</summary>
        public float ForestPatchiness = 0.7f;
        /// <summary>Taille des bosquets, en cases.</summary>
        public float ForestScale = 9f;
        /// <summary>Part des cases libres qui reçoivent un rocher.</summary>
        public float RockDensity = 0.03f;

        // --- Site principal et éléments isolés (étape 40b) ---
        /// <summary>Sorte du site principal (None : pas de site, pas de bâtiments ni de chemins).</summary>
        public SiteKind Site = SiteKind.None;
        /// <summary>Nombre d'éléments isolés (murets, caisses, colonnes) semés hors du site.</summary>
        public int IsolatedStructureCount = 4;

        // --- Ennemis ---
        /// <summary>Groupes d'ennemis : la clé du type de chaque membre (« jaffa », « officier »…).</summary>
        public List<string[]> EnemyGroups = new List<string[]>();
        /// <summary>Distance de marche minimale (en cases) entre la zone d'arrivée et un groupe (la vue porte à 20 cases).</summary>
        public int MinEnemyDistance = 24;
        /// <summary>Écart souhaité entre deux groupes, en cases.</summary>
        public int MinGroupSpacing = 12;

        /// <summary>Copie indépendante (la liste des groupes est copiée).</summary>
        public MapGenerationSettings Clone()
        {
            var copy = (MapGenerationSettings)MemberwiseClone();
            copy.EnemyGroups = new List<string[]>();
            foreach (string[] group in EnemyGroups ?? new List<string[]>())
            {
                copy.EnemyGroups.Add(group != null ? (string[])group.Clone() : new string[0]);
            }
            return copy;
        }
    }
}
