using System.Collections.Generic;
using DoorToHeaven.Grid;
using UnityEngine;

namespace DoorToHeaven.Combat
{
    /// <summary>Ce qu'un objet lancé laisse sur le terrain (étape 90). Numéros enregistrés : ne jamais les changer.</summary>
    public enum FieldDeviceKind
    {
        /// <summary>Grenade ordinaire : elle explose, et c'est tout.</summary>
        None = 0,

        /// <summary>Fumigène : toucher un personnage qui s'y trouve est plus difficile, dans les deux camps.</summary>
        Smoke = 1,

        /// <summary>Leurre holographique : les ennemis qui le voient lui tirent dessus d'abord.</summary>
        Decoy = 2,

        /// <summary>Balise de détection : tout ce qui l'entoure est montré, murs et camouflage compris.</summary>
        Scanner = 3,

        /// <summary>Voile d'un Ashrak (étape 118) : rien n'est posé, c'est le soldat qui devient invisible (UnitVeil).</summary>
        Veil = 4,

        /// <summary>Trousse de secours (étape 120) : rien n'est posé, elle soigne le soldat ou un voisin (MedkitRules).</summary>
        Medkit = 5,

        /// <summary>Feu d'une grenade incendiaire (étape 124) : personne n'y entre, et ce qui y reste brûle.</summary>
        Fire = 6
    }

    /// <summary>Un objet posé sur le terrain, jusqu'à un certain tour (étape 90).</summary>
    public sealed class FieldDevice
    {
        public FieldDevice(FieldDeviceKind kind, GridPosition cell, int radius, int power, int lastTurn, string owner = null)
        {
            Kind = kind;
            Cell = cell;
            Radius = Mathf.Max(0, radius);
            Power = Mathf.Max(0, power);
            LastTurn = lastTurn;
            Owner = owner ?? string.Empty;
        }

        public FieldDeviceKind Kind { get; }
        public GridPosition Cell { get; }

        /// <summary>Rayon en cases, comme une explosion (2 : 5 × 5 cases).</summary>
        public int Radius { get; }

        /// <summary>Fumigène : malus pour toucher. Leurre : tirs encore supportés. Feu : dégâts par tour.</summary>
        public int Power { get; private set; }

        /// <summary>Dernier tour où il fonctionne, tour ennemi compris.</summary>
        public int LastTurn { get; }

        /// <summary>Nom de l'objet du soldat qui l'a lancé : le leurre lui ressemble.</summary>
        public string Owner { get; }

        /// <summary>Vrai si la case est dans sa zone : au même étage, comme une explosion. Une balise voit aussi à travers les planchers.</summary>
        public bool Covers(GridPosition cell) => Kind == FieldDeviceKind.Scanner ? GrenadeRules.IsInSquare(Cell, Radius, cell) : GrenadeRules.IsInBlast(Cell, Radius, cell);

        /// <summary>Leurre touché : un tir supporté de moins.</summary>
        internal void TakeHit() => Power = Mathf.Max(0, Power - 1);
    }

    /// <summary>Règles et textes des objets posés (logique pure, testée automatiquement).</summary>
    public static class FieldDeviceRules
    {
        /// <summary>Nom du malus dans le détail de la visée.</summary>
        public const string SmokeLabel = "Fumée";

        /// <summary>Malus pour toucher un personnage sur cette case. Deux nuages ne s'ajoutent pas : le plus épais compte.</summary>
        public static int GetSmokePenalty(IReadOnlyList<FieldDevice> devices, GridPosition cell)
        {
            int penalty = 0;
            for (int i = 0; i < devices.Count; i++)
            {
                if (devices[i].Kind == FieldDeviceKind.Smoke && devices[i].Covers(cell))
                {
                    penalty = Mathf.Max(penalty, devices[i].Power);
                }
            }
            return penalty;
        }

        /// <summary>Vrai si une balise de détection montre cette case.</summary>
        public static bool IsScanned(IReadOnlyList<FieldDevice> devices, GridPosition cell)
        {
            for (int i = 0; i < devices.Count; i++)
            {
                if (devices[i].Kind == FieldDeviceKind.Scanner && devices[i].Covers(cell))
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>Le feu qui brûle sur cette case (null : aucun). Deux feux ne s'ajoutent pas : le plus vif compte.</summary>
        public static FieldDevice FindFire(IReadOnlyList<FieldDevice> devices, GridPosition cell)
        {
            FieldDevice strongest = null;
            for (int i = 0; i < devices.Count; i++)
            {
                if (devices[i].Kind == FieldDeviceKind.Fire && devices[i].Covers(cell) && (strongest == null || devices[i].Power > strongest.Power))
                {
                    strongest = devices[i];
                }
            }
            return strongest;
        }

        /// <summary>Tours restants, celui-ci compris.</summary>
        public static int GetTurnsLeft(FieldDevice device, int turn) => Mathf.Max(0, device.LastTurn - turn + 1);

        /// <summary>Vrai s'il doit disparaître : trop vieux, ou leurre qui a pris trop de tirs.</summary>
        public static bool IsOver(FieldDevice device, int turn)
        {
            return GetTurnsLeft(device, turn) <= 0 || (device.Kind == FieldDeviceKind.Decoy && device.Power <= 0);
        }

        /// <summary>Un leurre a besoin d'une case libre : un soldat imaginaire dans un mur ne trompe personne.</summary>
        public static bool NeedsFreeCell(FieldDeviceKind kind) => kind == FieldDeviceKind.Decoy;

        /// <summary>Nom court, sur le bouton d'action.</summary>
        public static string GetButtonName(FieldDeviceKind kind)
        {
            switch (kind)
            {
                case FieldDeviceKind.Smoke: return "FUMIGÈNE";
                case FieldDeviceKind.Decoy: return "LEURRE";
                case FieldDeviceKind.Scanner: return "BALISE";
                case FieldDeviceKind.Veil: return "VOILE";
                case FieldDeviceKind.Medkit: return "TROUSSE";
                case FieldDeviceKind.Fire: return "INCENDIE";
                default: return "GRENADE";
            }
        }

        /// <summary>Effet en une ligne, pour l'armurerie, l'atelier et la fiche du soldat.</summary>
        public static string FormatStats(FieldDeviceKind kind, int radius, int power, int turns)
        {
            int zone = Mathf.Max(0, radius) * 2 + 1;
            string duration = FormatTurns(turns);
            switch (kind)
            {
                case FieldDeviceKind.Smoke: return $"−{power} pour toucher dans la fumée, zone {zone} × {zone}, {duration}";
                case FieldDeviceKind.Decoy: return $"attire {power} tir{(power > 1 ? "s" : string.Empty)} ennemi{(power > 1 ? "s" : string.Empty)}, {duration}";
                case FieldDeviceKind.Scanner: return $"montre tout à {radius} cases, {duration}";
                case FieldDeviceKind.Veil: return $"invisible à plus de {UnitVeil.RevealRadius} cases, {duration}, une fois par mission, réutilisable";
                case FieldDeviceKind.Medkit: return $"rend {power} PV à lui-même ou à un voisin, une fois par mission, réutilisable";
                default: return string.Empty;
            }
        }

        /// <summary>Texte affiché au-dessus de l'objet : « FUMÉE · 2 tours », « LEURRE · 3 tirs · 1 tour ».</summary>
        public static string FormatLabel(FieldDevice device, int turn)
        {
            string duration = FormatTurns(GetTurnsLeft(device, turn));
            switch (device.Kind)
            {
                case FieldDeviceKind.Smoke: return "FUMÉE · " + duration;
                case FieldDeviceKind.Decoy: return $"LEURRE · {device.Power} tir{(device.Power > 1 ? "s" : string.Empty)} · {duration}";
                case FieldDeviceKind.Scanner: return "BALISE · " + duration;
                case FieldDeviceKind.Fire: return "FEU · " + duration;
                default: return string.Empty;
            }
        }

        public static string FormatTurns(int turns) => $"{turns} tour{(turns > 1 ? "s" : string.Empty)}";
    }
}
