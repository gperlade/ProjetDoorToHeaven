using System;
using DoorToHeaven.Grid;
using System.Collections.Generic;
using UnityEngine;

namespace DoorToHeaven.Units
{
    /// <summary>
    /// Un personnage sur la grille : soldat de l'escouade ou ennemi (voir Team).
    /// Au démarrage, il se pose au centre de la case située sous lui (à la hauteur du relief)
    /// et s'inscrit comme occupant de cette case dans la grille tactique.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class Unit : MonoBehaviour, IGridOccupant
    {
        private const string LogPrefix = "[Unit] ";
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        [SerializeField] private string displayName = "Soldat";
        [SerializeField] private Color color = Color.white;
        [SerializeField] private UnitTeam team = UnitTeam.Player;
        [Tooltip("Portrait du soldat (liste des personnages). Vide pour l'instant : l'initiale du nom est affichée à la place.")]
        [SerializeField] private Sprite portrait;
        [Tooltip("Rendu coloré du soldat. Si vide, le premier rendu enfant est utilisé.")]
        [SerializeField] private Renderer bodyRenderer;
        [Tooltip("Teinte le rendu du corps avec la couleur du personnage (capsule provisoire). Désactivé pour les modèles 3D réalistes.")]
        [SerializeField] private bool tintBody = true;
        [Tooltip("Grille sur laquelle le soldat se place. Si vide, la grille de la scène est recherchée.")]
        [SerializeField] private GridManager gridManager;

        private MaterialPropertyBlock propertyBlock;

        public string DisplayName => displayName;
        public Color Color => color;
        public UnitTeam Team => team;
        public Sprite Portrait => portrait;
        public string OccupantName => displayName;

        /// <summary>
        /// Véhicule (étape 106, UnitVehicle) : ni couverture pour lui, ni moral, ni soins, ni étourdissement ; il ne compte pas parmi les soldats.
        /// </summary>
        public bool IsVehicle { get; private set; }

        /// <summary>On peut s'abriter derrière un véhicule : il protège comme un muret.</summary>
        public CoverLevel OccupantCover => IsVehicle ? CoverLevel.Partial : CoverLevel.None;

        /// <summary>Marque ce personnage comme un véhicule, avant son démarrage (UnitVehicle.Setup).</summary>
        internal void SetVehicle()
        {
            IsVehicle = true;
        }

        /// <summary>Case occupée par le soldat (valide seulement si IsPlacedOnGrid).</summary>
        public GridPosition GridPosition { get; private set; }
        public bool IsPlacedOnGrid { get; private set; }

        /// <summary>Vrai une fois le personnage éliminé (retiré du jeu) : il ne peut plus être sélectionné ni visé.</summary>
        public bool IsEliminated { get; private set; }

        /// <summary>
        /// Soldat à terre (étape 33) : à 0 point de vie, il reste sur sa case sans pouvoir agir ; il peut encore être secouru.
        /// </summary>
        public bool IsDowned { get; private set; }

        /// <summary>Prévient que le soldat vient de tomber à terre ou de se relever.</summary>
        public event Action<Unit> DownedChanged;

        /// <summary>
        /// Prisonnier à libérer (étape 40d) : sur la carte, mais pas en jeu (ni sélectionnable, ni visé, ni blessé) tant qu'un soldat
        /// ne l'a pas libéré.
        /// </summary>
        public bool IsCaptive { get; private set; }

        /// <summary>
        /// Soldat sous l'emprise du Nish'ta (étape 119, UnitNishta) : sur sa case et vivant, mais il n'est plus dans aucun camp tant qu'il
        /// n'est pas revenu à lui (ni sélectionnable, ni visé).
        /// </summary>
        public bool IsControlled { get; private set; }

        /// <summary>Prisonnier de cette mission, libéré ou non : l'ennemi veut le reprendre vivant et vise d'abord les autres (étape 76).</summary>
        public bool IsWantedAlive { get; private set; }

        /// <summary>Ennemi capturé (étape 80) : hors du combat comme un éliminé, mais vivant. Il est interrogé à la base.</summary>
        public bool IsDetained { get; private set; }

        /// <summary>
        /// Canon de défense piraté (étape 94) : hors du combat pour l'ennemi, comme un capturé, mais il reste debout sur sa case et tire pour
        /// l'escouade.
        /// </summary>
        public bool IsHacked { get; private set; }

        /// <summary>Chef à capturer dans cette mission (étape 81) : à bout de forces, il peut être pris sans être assommé.</summary>
        public bool IsPrimaryTarget { get; private set; }

        /// <summary>Cet ennemi a refusé de se rendre (étape 139) : inutile de le lui redemander pendant cette mission.</summary>
        public bool HasRefusedSurrender { get; private set; }

        /// <summary>Soldat qui a capturé cet ennemi (null : aucun).</summary>
        public Unit Captor { get; private set; }

        /// <summary>Vrai une fois rentré par la porte des étoiles (étape 40d) : hors de la carte, mais vivant.</summary>
        public bool IsEvacuated { get; private set; }

        /// <summary>Prévient que le personnage vient de passer la porte des étoiles.</summary>
        public event Action<Unit> Evacuated;

        /// <summary>Prévient que le prisonnier vient d'être libéré, ou qu'un soldat passe sous contrôle ou revient à lui (étape 119).</summary>
        public event Action<Unit> CaptivityChanged;

        /// <summary>Prévient que le personnage vient d'être éliminé (ex. la sélection passe au soldat suivant).</summary>
        public event Action<Unit> Eliminated;

        /// <summary>Grille sur laquelle le soldat est placé (null s'il n'est pas placé).</summary>
        public TacticalGrid Grid => IsPlacedOnGrid && gridManager != null ? gridManager.Grid : null;

        /// <summary>
        /// Transfère l'occupation du soldat vers une autre case : la nouvelle case est réservée,
        /// l'ancienne libérée. Ne déplace pas le modèle 3D (c'est le rôle de UnitMovement).
        /// Retourne false, sans rien changer, si la case n'est pas disponible.
        /// </summary>
        public bool MoveOccupancyTo(GridPosition destination)
        {
            TacticalGrid grid = Grid;
            if (grid == null || !grid.SetOccupant(destination, this))
            {
                return false;
            }

            if (destination != GridPosition)
            {
                grid.ClearOccupant(GridPosition, this);
                GridPosition = destination;
            }
            return true;
        }

        /// <summary>
        /// Déploiement : pose le personnage directement sur une case libre (occupation et modèle 3D), sans trajet.
        /// Retourne false, sans rien changer, si la case n'est pas disponible.
        /// </summary>
        public bool PlaceAt(GridPosition destination)
        {
            TacticalGrid grid = Grid;
            if (grid == null || !MoveOccupancyTo(destination))
            {
                return false;
            }
            transform.position = grid.GridToWorld(destination);
            return true;
        }

        /// <summary>Déploiement : échange directement les cases de deux personnages (occupation et modèles 3D).</summary>
        public static bool SwapPlaces(Unit first, Unit second)
        {
            TacticalGrid grid = first != null ? first.Grid : null;
            if (grid == null || second == null || second == first || second.Grid != grid)
            {
                return false;
            }

            GridPosition firstCell = first.GridPosition;
            GridPosition secondCell = second.GridPosition;
            grid.ClearOccupant(firstCell, first);
            grid.ClearOccupant(secondCell, second);
            grid.SetOccupant(secondCell, first);
            grid.SetOccupant(firstCell, second);
            first.GridPosition = secondCell;
            second.GridPosition = firstCell;
            first.transform.position = grid.GridToWorld(secondCell);
            second.transform.position = grid.GridToWorld(firstCell);
            return true;
        }

        /// <summary>
        /// Anneaux de transport (étape 97) : déplace d'un coup plusieurs personnages, qui peuvent prendre la place les uns des autres.
        /// Toutes les cases d'arrivée doivent être libres ou occupées par un personnage du groupe.
        /// </summary>
        public static void Transport(IReadOnlyList<Unit> units, Func<GridPosition, GridPosition> getDestination)
        {
            foreach (Unit unit in units)
            {
                unit.Grid.ClearOccupant(unit.GridPosition, unit);
            }
            foreach (Unit unit in units)
            {
                unit.GridPosition = getDestination(unit.GridPosition);
                unit.Grid.SetOccupant(unit.GridPosition, unit);
                unit.transform.position = unit.Grid.GridToWorld(unit.GridPosition);
            }
        }

        /// <summary>
        /// Marque le personnage comme éliminé : il est retiré de la grille (sa case est libérée)
        /// et ne peut plus être sélectionné ni visé.
        /// </summary>
        public void MarkEliminated()
        {
            if (IsEliminated)
            {
                return;
            }

            IsEliminated = true;
            IsDowned = false;
            LeaveGrid();
            Unit carrier = Carrier;
            if (carrier != null)
            {
                carrier.Unlink(); // mort dans les bras de son porteur
                carrier.CarryChanged?.Invoke(carrier);
            }
            Eliminated?.Invoke(this);
        }

        /// <summary>Capturé par ce soldat (étape 80) : à appeler juste avant de le retirer du combat (EliminationHandler.Eliminate).</summary>
        public void MarkDetained(Unit captor)
        {
            IsDetained = true;
            Captor = captor;
        }

        /// <summary>Il a refusé de se rendre (étape 139).</summary>
        public void RefuseSurrender()
        {
            HasRefusedSurrender = true;
        }

        /// <summary>Machine piratée par ce soldat (étape 94) : elle ne sert plus l'ennemi, sans quitter sa case.</summary>
        public void Hack(Unit hacker)
        {
            if (IsEliminated)
            {
                return;
            }
            IsHacked = true;
            MarkDetained(hacker);
            IsEliminated = true;
            Eliminated?.Invoke(this);
        }

        /// <summary>Cet ennemi est l'objectif de la mission (étape 81).</summary>
        public void MarkPrimaryTarget()
        {
            IsPrimaryTarget = true;
        }

        /// <summary>
        /// Ennemi en réserve (étape 43) : créé avec la mission, mais hors de la carte jusqu'à son arrivée par les anneaux de transport.
        /// </summary>
        public bool IsInReserve { get; private set; }

        /// <summary>Vrai une fois son arrivée annoncée : il compte parmi les ennemis encore à vaincre.</summary>
        public bool IsIncoming { get; private set; }

        /// <summary>Met le personnage en réserve, avant son démarrage (MissionMapBuilder).</summary>
        public void SetInReserve()
        {
            IsInReserve = true;
        }

        /// <summary>L'arrivée du personnage est annoncée au joueur.</summary>
        public void SetIncoming()
        {
            IsIncoming = IsInReserve;
        }

        /// <summary>Vrai si l'arrivée est annulée : le personnage restera en réserve jusqu'à la fin de la mission.</summary>
        public bool IsArrivalCancelled { get; private set; }

        /// <summary>L'arrivée est annulée : le personnage ne viendra pas.</summary>
        public void StayInReserve()
        {
            IsIncoming = false;
            IsArrivalCancelled = true;
        }

        /// <summary>Le personnage en réserve arrive sur une case libre. Retourne false, sans rien changer, si elle ne l'est pas.</summary>
        public bool ArriveFromReserve(GridPosition cell)
        {
            TacticalGrid grid = gridManager != null ? gridManager.Grid : null;
            if (!IsInReserve || IsEliminated || grid == null || !grid.SetOccupant(cell, this))
            {
                return false;
            }
            IsInReserve = false;
            IsIncoming = false;
            GridPosition = cell;
            IsPlacedOnGrid = true;
            transform.position = grid.GridToWorld(cell);
            return true;
        }

        /// <summary>Cases de moins par action de déplacement pour un soldat qui en porte un autre (étape 45).</summary>
        public const int CarryMovementPenalty = 2;

        /// <summary>Soldat à terre porté par celui-ci (null : personne).</summary>
        public Unit Carried { get; private set; }

        /// <summary>Camarade qui porte ce soldat à terre (null : personne). Porté, il n'est plus sur la grille.</summary>
        public Unit Carrier { get; private set; }

        public bool IsCarrying => Carried != null;

        /// <summary>Grille de la scène, même si le personnage n'y est pas placé (corps porté, porteur qui tombe).</summary>
        public TacticalGrid CarryGrid => gridManager != null ? gridManager.Grid : null;

        /// <summary>Prévient, chez le porteur et chez le porté, que l'un prend ou pose l'autre.</summary>
        public event Action<Unit> CarryChanged;

        /// <summary>Prend un soldat à terre sur les épaules : sa case est libérée. Retourne false si c'est impossible.</summary>
        public bool PickUp(Unit downed)
        {
            if (IsCarrying || IsDowned || IsEliminated || !IsPlacedOnGrid || downed == null || downed == this || !downed.IsDowned
                || downed.IsEliminated || !downed.IsPlacedOnGrid)
            {
                return false;
            }
            downed.LeaveGrid();
            Carried = downed;
            downed.Carrier = this;
            NotifyCarryChanged(downed);
            return true;
        }

        /// <summary>Pose le soldat porté, toujours à terre, sur une case libre. Retourne false, sans rien changer, si elle ne l'est pas.</summary>
        public bool PutDown(GridPosition cell)
        {
            TacticalGrid grid = CarryGrid;
            Unit downed = Carried;
            if (downed == null || grid == null || !grid.SetOccupant(cell, downed))
            {
                return false;
            }
            downed.GridPosition = cell;
            downed.IsPlacedOnGrid = true;
            downed.transform.position = grid.GridToWorld(cell);
            Unlink();
            NotifyCarryChanged(downed);
            return true;
        }

        private void Unlink()
        {
            if (Carried != null)
            {
                Carried.Carrier = null;
            }
            Carried = null;
        }

        private void NotifyCarryChanged(Unit downed)
        {
            CarryChanged?.Invoke(this);
            downed.CarryChanged?.Invoke(downed);
        }

        /// <summary>Le blessé porté passe la porte avec son porteur : il rentre à terre, mais vivant.</summary>
        private void EvacuateCarried()
        {
            Unit downed = Carried;
            if (downed == null)
            {
                return;
            }
            Unlink();
            downed.IsEvacuated = true;
            NotifyCarryChanged(downed);
            downed.gameObject.SetActive(false);
            downed.Evacuated?.Invoke(downed);
        }

        /// <summary>Ramené à la base par le rayon des Asgard (étape 83), sans passer par la porte.</summary>
        public bool IsBeamedHome { get; private set; }

        /// <summary>Personne escortée (étape 154) : son départ ne sauve pas l'escouade, qui doit encore rentrer.</summary>
        public bool IsGuest { get; private set; }

        internal void SetGuest() => IsGuest = true;

        /// <summary>Rayon des Asgard : ce soldat à terre, au sol ou porté, quitte la carte vivant. Retourne false s'il n'est pas à terre.</summary>
        public bool BeamHome()
        {
            if (!IsDowned || IsEliminated || IsEvacuated)
            {
                return false;
            }
            IsBeamedHome = true;
            IsEvacuated = true;
            Unit carrier = Carrier;
            if (carrier != null)
            {
                carrier.Unlink();
                carrier.NotifyCarryChanged(this);
            }
            LeaveGrid();
            gameObject.SetActive(false);
            Evacuated?.Invoke(this);
            return true;
        }

        /// <summary>Prisonnier (avant son démarrage) ou libre.</summary>
        public void SetCaptive(bool captive)
        {
            if (IsCaptive == captive)
            {
                return;
            }
            IsCaptive = captive;
            IsWantedAlive |= captive; // il le reste une fois libéré ; au chargement, la mission le remet d'abord dans sa cage
            CaptivityChanged?.Invoke(this);
        }

        /// <summary>Soldat pris ou relâché par le Nish'ta (étape 119, appelé par UnitNishta).</summary>
        internal void SetControlled(bool controlled)
        {
            if (IsControlled != controlled)
            {
                IsControlled = controlled;
                CaptivityChanged?.Invoke(this);
            }
        }

        /// <summary>Prisonnier emmené par l'ennemi : il disparaît de la carte, toujours prisonnier.</summary>
        public void RemoveCaptive()
        {
            if (!IsCaptive)
            {
                return;
            }
            LeaveGrid();
            gameObject.SetActive(false);
        }

        /// <summary>
        /// Rentre par la porte : sa case est libérée et le personnage disparaît de la carte, vivant.
        /// Retourne false s'il n'est pas en état de le faire (à terre, prisonnier, déjà parti).
        /// </summary>
        public bool Evacuate()
        {
            if (IsEvacuated || IsEliminated || IsDowned || IsCaptive || IsControlled)
            {
                return false;
            }
            EvacuateCarried(); // étape 45 : avant son porteur, pour que la mission compte les deux
            IsEvacuated = true;
            LeaveGrid();
            gameObject.SetActive(false);
            Evacuated?.Invoke(this);
            return true;
        }

        /// <summary>Soldat à terre ou relevé (appelé par UnitDowned).</summary>
        public void SetDowned(bool downed)
        {
            if (IsDowned == downed || IsEliminated)
            {
                return;
            }
            IsDowned = downed;
            DownedChanged?.Invoke(this);
        }

        /// <summary>Libère la case : le personnage n'est plus sur la grille.</summary>
        private void LeaveGrid()
        {
            if (IsPlacedOnGrid)
            {
                Grid?.ClearOccupant(GridPosition, this);
                IsPlacedOnGrid = false;
            }
        }

        // ------------------------------------------------------------------
        // Reprise d'une mission sauvegardée (étape 55, MissionRecorder)
        // ------------------------------------------------------------------

        /// <summary>Libère la case de départ avant de remettre tout le monde à sa place.</summary>
        internal void LeaveStartingCell()
        {
            LeaveGrid();
        }

        /// <summary>
        /// Remet le personnage à sa place sauvegardée : sur la grille, ou nulle part (mort, porté, rentré, en réserve).
        /// Retourne false si la case ne peut pas le recevoir.
        /// </summary>
        internal bool RestorePlacement(bool placed, GridPosition cell, bool inReserve, bool incoming, bool arrivalCancelled)
        {
            IsInReserve = inReserve;
            IsIncoming = incoming;
            IsArrivalCancelled = arrivalCancelled;
            GridPosition = cell;
            if (!placed)
            {
                return true;
            }
            TacticalGrid grid = CarryGrid;
            if (grid == null || !grid.SetOccupant(cell, this))
            {
                return false;
            }
            IsPlacedOnGrid = true;
            transform.position = grid.GridToWorld(cell);
            return true;
        }

        /// <summary>Remet un soldat à terre sur les épaules de celui-ci.</summary>
        internal void RestoreCarry(Unit downed)
        {
            Carried = downed;
            downed.Carrier = this;
            NotifyCarryChanged(downed);
        }

        /// <summary>Déjà rentré par la porte au moment de la sauvegarde.</summary>
        internal void RestoreEvacuated(bool beamedHome = false)
        {
            IsBeamedHome = beamedHome;
            IsEvacuated = true;
            gameObject.SetActive(false);
            Evacuated?.Invoke(this);
        }

        /// <summary>Change le nom affiché (campagne : le soldat de la base envoyé à cette position de départ).</summary>
        public void SetDisplayName(string unitName)
        {
            if (!string.IsNullOrEmpty(unitName))
            {
                displayName = unitName;
            }
        }

        /// <summary>Outils d'éditeur : active ou coupe la teinte du corps (coupée pour les modèles 3D réalistes).</summary>
        public void SetBodyTint(bool enabled)
        {
            tintBody = enabled;
            if (!enabled)
            {
                bodyRenderer = null;
            }
            ApplyColor();
        }

        /// <summary>Réglages appliqués par les outils d'éditeur (construction automatique des scènes).</summary>
        public void Configure(string unitName, Color unitColor, GridManager grid, UnitTeam unitTeam = UnitTeam.Player)
        {
            team = unitTeam;
            displayName = unitName;
            color = unitColor;
            gridManager = grid;
            ApplyColor();
        }

        private void Awake()
        {
            ApplyColor();
        }

        private void Start()
        {
            // Start est appelé après tous les Awake : la grille (scannée dans GridManager.Awake) est prête.
            if (!IsInReserve)
            {
                PlaceOnGrid();
            }
        }

        private void OnDestroy()
        {
            if (IsPlacedOnGrid && gridManager != null && gridManager.Grid != null)
            {
                gridManager.Grid.ClearOccupant(GridPosition, this);
            }
        }

        private void PlaceOnGrid()
        {
            if (gridManager == null)
            {
                gridManager = FindAnyObjectByType<GridManager>();
            }

            TacticalGrid grid = gridManager != null ? gridManager.Grid : null;
            if (grid == null)
            {
                Debug.LogError(LogPrefix + displayName + " : aucune grille disponible, le soldat n'est pas placé.", this);
                return;
            }

            GridPosition position = grid.WorldToGrid(transform.position);
            if (!grid.SetOccupant(position, this))
            {
                string reason = !grid.IsInside(position) ? "hors de la grille"
                    : grid.IsOccupied(position) ? "déjà occupée par " + grid.GetCell(position).Occupant.OccupantName
                    : "non praticable";
                Debug.LogError(LogPrefix + $"{displayName} : la case {position} est {reason}.", this);
                return;
            }

            GridPosition = position;
            IsPlacedOnGrid = true;
            transform.position = grid.GridToWorld(position);
        }

        /// <summary>
        /// Applique la couleur sans créer de copie du matériau
        /// (un MaterialPropertyBlock modifie seulement ce rendu-ci).
        /// </summary>
        private void ApplyColor()
        {
            if (!tintBody)
            {
                return;
            }
            if (bodyRenderer == null)
            {
                bodyRenderer = GetComponentInChildren<Renderer>();
            }
            if (bodyRenderer == null)
            {
                return;
            }

            propertyBlock ??= new MaterialPropertyBlock();
            bodyRenderer.GetPropertyBlock(propertyBlock);
            propertyBlock.SetColor(BaseColorId, color);
            bodyRenderer.SetPropertyBlock(propertyBlock);
        }

        // Appelé par Unity quand une valeur change dans l'Inspector : la couleur est visible sans lancer le jeu.
        private void OnValidate()
        {
            ApplyColor();
        }
    }
}
