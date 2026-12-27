using System.Collections.Generic;
using DoorToHeaven.AI;

namespace DoorToHeaven.Maps
{
    /// <summary>Eau ou lave d'une carte générée (étape 40c), d'après la description de l'adresse.</summary>
    public enum LiquidKind
    {
        None = 0,
        /// <summary>Mares d'eau profonde (marais).</summary>
        Ponds = 1,
        /// <summary>Mer le long d'un bord de la carte (littoral).</summary>
        Sea = 2,
        /// <summary>Coulées et bassins de lave (plateau volcanique).</summary>
        Lava = 3
    }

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

        /// <summary>Type de mission (étape 40d) : un objectif est posé dans le site pour tous les types sauf l'élimination.</summary>
        public MissionType Mission = MissionType.Elimination;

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
        /// <summary>
        /// Étape 40c (canyon) : une partie du relief coupée du reste reçoit d'abord une rampe qui l'y relie, au lieu d'être aplanie ;
        /// les hauteurs restent. Faux par défaut : les cartes d'avant ne changent pas.
        /// </summary>
        public bool ConnectIsolatedHighGround;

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
        /// <summary>Tas de caisses et de fûts en plus (étape 93 : dépôt de munitions).</summary>
        public int DepotClusterCount;
        /// <summary>
        /// Chances de chaque sorte de site (étape 40c), dans l'ordre de MissionMapRules.SiteKinds : village, temple en ruine,
        /// temple goa'uld, camp jaffa, avant-poste terrien. Null ou toutes égales : chances égales.
        /// </summary>
        public int[] SiteWeights;
        /// <summary>Parts des maisons de pierre, de terre crue et de bois dans un village (étape 40c ; le reste en bois).</summary>
        public float VillageStoneShare = 0.45f;
        public float VillageAdobeShare = 0.40f;
        public float VillageWoodShare = 0.15f;

        /// <summary>Habitants cachés dans le site (étape 149), si c'est un lieu où des gens vivent (InhabitantRules).</summary>
        public int Inhabitants;

        // --- Eau et lave (étape 40c) ---
        /// <summary>Eau ou lave : mares, mer le long d'un bord, coulées de lave (None : rien).</summary>
        public LiquidKind Liquid = LiquidKind.None;
        /// <summary>Part de la carte couverte d'eau ou de lave, environ.</summary>
        public float LiquidCoverage = 0.08f;

        // --- Ennemis ---
        /// <summary>Groupes d'ennemis : la clé du type de chaque membre (« jaffa », « officier »…).</summary>
        public List<string[]> EnemyGroups = new List<string[]>();
        /// <summary>Comportement de chaque groupe (étape 41), dans le même ordre ; un groupe sans comportement est en Assaut.</summary>
        public List<EnemyGroupBehavior> GroupBehaviors = new List<EnemyGroupBehavior>();
        /// <summary>Distance de marche minimale (en cases) entre la zone d'arrivée et un groupe (la vue porte à 20 cases).</summary>
        public int MinEnemyDistance = 24;
        /// <summary>Écart souhaité entre deux groupes, en cases.</summary>
        public int MinGroupSpacing = 12;

        /// <summary>Copie indépendante (la liste des groupes est copiée).</summary>
        public MapGenerationSettings Clone()
        {
            var copy = (MapGenerationSettings)MemberwiseClone();
            copy.SiteWeights = SiteWeights != null ? (int[])SiteWeights.Clone() : null;
            copy.EnemyGroups = new List<string[]>();
            foreach (string[] group in EnemyGroups ?? new List<string[]>())
            {
                copy.EnemyGroups.Add(group != null ? (string[])group.Clone() : new string[0]);
            }
            copy.GroupBehaviors = new List<EnemyGroupBehavior>(GroupBehaviors ?? new List<EnemyGroupBehavior>());
            return copy;
        }
    }
}
