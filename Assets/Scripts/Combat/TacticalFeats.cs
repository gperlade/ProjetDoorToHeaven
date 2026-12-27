using System;
using System.Collections.Generic;
using DoorToHeaven.Units;
using UnityEngine;

namespace DoorToHeaven.Combat
{
    /// <summary>Faits d'armes d'une mission (étape 114). Les valeurs sont enregistrées en mission : ne jamais les renuméroter (la prochaine : 128).</summary>
    [Flags]
    public enum TacticalFeat
    {
        None = 0,
        Ambush = 1,
        Flank = 2,
        HighGround = 4,
        Reaction = 8,
        Melee = 16,
        Capture = 32,
        Untouched = 64,
        /// <summary>Un ennemi emporté par le vortex de la porte (étape 142).</summary>
        Vortex = 128
    }

    /// <summary>Règles des faits d'armes, logique pure : chacun ne compte qu'une fois par mission et vaut un point de tactique.</summary>
    public static class FeatRules
    {
        /// <summary>Soldats qu'il faut avoir emmenés pour que « Sans une égratignure » compte.</summary>
        public const int MinUntouchedSquad = 3;

        public static readonly TacticalFeat[] All =
        {
            TacticalFeat.Ambush, TacticalFeat.Flank, TacticalFeat.HighGround, TacticalFeat.Reaction, TacticalFeat.Melee, TacticalFeat.Capture,
            TacticalFeat.Untouched, TacticalFeat.Vortex
        };

        public static bool Has(TacticalFeat feats, TacticalFeat feat) => (feats & feat) != 0;

        public static string GetName(TacticalFeat feat)
        {
            switch (feat)
            {
                case TacticalFeat.Ambush: return "Embuscade";
                case TacticalFeat.Flank: return "Prise de flanc";
                case TacticalFeat.HighGround: return "Tir en hauteur";
                case TacticalFeat.Reaction: return "Tir de réaction";
                case TacticalFeat.Melee: return "Corps à corps";
                case TacticalFeat.Capture: return "Capture";
                case TacticalFeat.Untouched: return "Sans une égratignure";
                case TacticalFeat.Vortex: return "Par le vortex";
                default: return string.Empty;
            }
        }

        /// <summary>Points de tactique gagnés.</summary>
        public static int Count(TacticalFeat feats)
        {
            int count = 0;
            foreach (TacticalFeat feat in All)
            {
                count += Has(feats, feat) ? 1 : 0;
            }
            return count;
        }

        /// <summary>« Embuscade, Prise de flanc », ou vide.</summary>
        public static string FormatList(TacticalFeat feats)
        {
            var names = new List<string>();
            foreach (TacticalFeat feat in All)
            {
                if (Has(feats, feat))
                {
                    names.Add(GetName(feat));
                }
            }
            return string.Join(", ", names);
        }

        /// <summary>Faits d'armes d'un tir qui vient d'éliminer sa cible, d'après sa prévision.</summary>
        public static TacticalFeat FromShot(ShotPrediction prediction, bool isReaction)
        {
            TacticalFeat feats = isReaction ? TacticalFeat.Reaction : TacticalFeat.None;
            if (prediction == null)
            {
                return feats;
            }
            feats |= prediction.IsTargetFlanked ? TacticalFeat.Flank : TacticalFeat.None;
            foreach (HitModifier modifier in prediction.Modifiers)
            {
                feats |= modifier.Label == AI.ConcealmentRules.AmbushLabel ? TacticalFeat.Ambush
                    : modifier.Label == HitChanceCalculator.HeightLabel ? TacticalFeat.HighGround : TacticalFeat.None;
            }
            return feats;
        }
    }

    /// <summary>
    /// Suit les faits d'armes de l'escouade pendant une mission (étape 114). Ceux du combat sont notés quand un ennemi tombe ; la capture et
    /// « Sans une égratignure » sont décidées au retour (CampaignTactics). Créé par MissionMapBuilder.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class TacticalFeats : MonoBehaviour
    {
        private ShotController shots;
        private MeleeController melee;
        private ReactionFireController reactions;

        /// <summary>Un soldat vient de réussir un ou plusieurs faits d'armes, nouveaux dans cette mission.</summary>
        public static event Action<Unit, TacticalFeat> Earned;

        public static TacticalFeats Active { get; private set; }

        /// <summary>Faits d'armes déjà réussis dans cette mission.</summary>
        public TacticalFeat Done { get; private set; }

        private void OnEnable()
        {
            Active = this;
            shots = FindAnyObjectByType<ShotController>();
            melee = FindAnyObjectByType<MeleeController>();
            reactions = FindAnyObjectByType<ReactionFireController>();
            if (shots != null)
            {
                shots.TargetEliminated += OnTargetEliminated;
            }
            if (melee != null)
            {
                melee.Struck += OnStruck;
            }
            Objectives.GateVortex.Swept += OnSwept;
        }

        private void OnDisable()
        {
            if (Active == this)
            {
                Active = null;
            }
            if (shots != null)
            {
                shots.TargetEliminated -= OnTargetEliminated;
            }
            if (melee != null)
            {
                melee.Struck -= OnStruck;
            }
            Objectives.GateVortex.Swept -= OnSwept;
        }

        private void OnTargetEliminated(ShotPrediction prediction)
        {
            if (Counts(prediction.Shooter, prediction.Target))
            {
                Earn(prediction.Shooter, FeatRules.FromShot(prediction, reactions != null && reactions.IsResolving));
            }
        }

        private void OnStruck(Unit attacker, Unit target, ShotResult result)
        {
            if (Counts(attacker, target) && target.IsEliminated)
            {
                Earn(attacker, TacticalFeat.Melee);
            }
        }

        /// <summary>Étape 142 : la porte ouverte sur un ennemi, au bon moment.</summary>
        private void OnSwept(System.Collections.Generic.IReadOnlyList<Unit> victims)
        {
            foreach (Unit victim in victims)
            {
                Unit dialer = victim.TryGetComponent(out Health health) ? health.LastAttacker : null;
                if (Counts(dialer, victim))
                {
                    Earn(dialer, TacticalFeat.Vortex);
                    return;
                }
            }
        }

        /// <summary>Un soldat contre un ennemi ; le tir d'un canon piraté ou d'un véhicule n'apprend rien à personne.</summary>
        private static bool Counts(Unit attacker, Unit target)
        {
            return attacker != null && target != null && attacker.Team == UnitTeam.Player && target.Team == UnitTeam.Enemy
                && !attacker.IsHacked && !attacker.IsVehicle;
        }

        private void Earn(Unit soldier, TacticalFeat feats)
        {
            TacticalFeat added = feats & ~Done;
            if (added != TacticalFeat.None)
            {
                Done |= added;
                Earned?.Invoke(soldier, added);
            }
        }

        /// <summary>Reprise d'une mission sauvegardée.</summary>
        internal void RestoreState(TacticalFeat done) => Done = done;
    }
}
