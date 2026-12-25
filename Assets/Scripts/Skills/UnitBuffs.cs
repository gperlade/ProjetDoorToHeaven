using System;
using System.Collections.Generic;
using DoorToHeaven.Core;
using DoorToHeaven.Campaign;
using UnityEngine;
using DoorToHeaven.Units;

namespace DoorToHeaven.Skills
{
    /// <summary>Effet temporaire posé par une compétence (étape 37).</summary>
    public enum BuffType
    {
        /// <summary>Précision en plus pour ses tirs (Cri de guerre).</summary>
        Aim = 0,
        /// <summary>Les tirs contre lui ont un malus pour toucher (Bouclier personnel, Kel'no'reem).</summary>
        Defense = 1,
        /// <summary>Cible analysée : les tirs contre elle ont un bonus pour toucher et pour le critique (Analyse tactique).</summary>
        Marked = 2
    }

    /// <summary>Un effet temporaire en cours : type, valeur, valeur secondaire (critique), fin et nom affiché.</summary>
    public readonly struct ActiveBuff
    {
        public ActiveBuff(BuffType type, int value, int secondary, int expiresAtTurn, string label)
        {
            Type = type;
            Value = value;
            Secondary = secondary;
            ExpiresAtTurn = expiresAtTurn;
            Label = label;
        }

        public BuffType Type { get; }
        public int Value { get; }
        public int Secondary { get; }
        /// <summary>Premier tour du joueur où l'effet n'agit plus.</summary>
        public int ExpiresAtTurn { get; }
        public string Label { get; }

        /// <summary>
        /// Vrai tant que l'effet agit : un effet de 1 tour posé au tour 3 agit pendant le reste du tour 3 et le tour ennemi
        /// qui suit, et cesse au début du tour 4.
        /// </summary>
        public bool IsActiveAt(int currentTurn) => currentTurn < ExpiresAtTurn;
    }

    /// <summary>
    /// Effets temporaires d'un personnage (soldat ou garde), ajouté à la première compétence qui le vise.
    /// Durée comptée en tours du joueur, avec le numéro de tour de TurnManager (tour 1 sans gestionnaire).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class UnitBuffs : MonoBehaviour
    {
        private readonly List<ActiveBuff> buffs = new List<ActiveBuff>();
        private TurnManager turnManager;
        private bool turnManagerSearched;

        /// <summary>Prévient qu'un effet a été posé.</summary>
        public event Action<UnitBuffs> Changed;

        /// <summary>Numéro du tour en cours (1 sans gestionnaire des tours).</summary>
        public int CurrentTurn
        {
            get
            {
                if (!turnManagerSearched)
                {
                    turnManagerSearched = true;
                    turnManager = FindAnyObjectByType<TurnManager>();
                }
                return turnManager != null ? turnManager.TurnNumber : 1;
            }
        }

        /// <summary>
        /// Pose un effet pour durationTurns tours (1 au minimum). Le même effet (même type, même nom) est remplacé :
        /// il ne se cumule pas avec lui-même.
        /// </summary>
        public void Apply(BuffType type, int value, int secondary, int durationTurns, string label)
        {
            int expiresAt = CurrentTurn + Mathf.Max(1, durationTurns);
            for (int i = buffs.Count - 1; i >= 0; i--)
            {
                if (buffs[i].Type == type && buffs[i].Label == label)
                {
                    buffs.RemoveAt(i);
                }
            }
            buffs.Add(new ActiveBuff(type, value, secondary, expiresAt, label));
            Changed?.Invoke(this);
        }

        /// <summary>Ajoute à results les effets encore actifs, pour la sauvegarde en mission (étape 55).</summary>
        internal void Capture(List<BuffSnapshot> results)
        {
            foreach (ActiveBuff buff in buffs)
            {
                if (buff.IsActiveAt(CurrentTurn))
                {
                    results.Add(new BuffSnapshot
                    {
                        type = (int)buff.Type, value = buff.Value, secondary = buff.Secondary, expiresAtTurn = buff.ExpiresAtTurn, label = buff.Label
                    });
                }
            }
        }

        internal void RestoreState(List<BuffSnapshot> saved)
        {
            buffs.Clear();
            foreach (BuffSnapshot buff in saved)
            {
                buffs.Add(new ActiveBuff((BuffType)buff.type, buff.value, buff.secondary, buff.expiresAtTurn, buff.label));
            }
            Changed?.Invoke(this);
        }

        /// <summary>Somme des valeurs des effets d'un type encore actifs.</summary>
        public int GetTotal(BuffType type)
        {
            int turn = CurrentTurn;
            int total = 0;
            for (int i = 0; i < buffs.Count; i++)
            {
                if (buffs[i].Type == type && buffs[i].IsActiveAt(turn))
                {
                    total += buffs[i].Value;
                }
            }
            return total;
        }

        /// <summary>Somme des valeurs secondaires (critique) des effets d'un type encore actifs.</summary>
        public int GetSecondaryTotal(BuffType type)
        {
            int turn = CurrentTurn;
            int total = 0;
            for (int i = 0; i < buffs.Count; i++)
            {
                if (buffs[i].Type == type && buffs[i].IsActiveAt(turn))
                {
                    total += buffs[i].Secondary;
                }
            }
            return total;
        }

        /// <summary>Remplit results (vidée d'abord) avec les effets encore actifs.</summary>
        public void GetActive(List<ActiveBuff> results)
        {
            results.Clear();
            int turn = CurrentTurn;
            for (int i = 0; i < buffs.Count; i++)
            {
                if (buffs[i].IsActiveAt(turn))
                {
                    results.Add(buffs[i]);
                }
            }
        }

        /// <summary>Effets d'un type sur ce personnage (0 sans effet).</summary>
        public static int GetTotal(Component unit, BuffType type)
        {
            return unit != null && unit.TryGetComponent(out UnitBuffs buffs) ? buffs.GetTotal(type) : 0;
        }

        /// <summary>Composant des effets du personnage, ajouté s'il manque.</summary>
        public static UnitBuffs GetOrAdd(Unit unit)
        {
            if (unit == null)
            {
                return null;
            }
            return unit.TryGetComponent(out UnitBuffs buffs) ? buffs : unit.gameObject.AddComponent<UnitBuffs>();
        }
    }
}
