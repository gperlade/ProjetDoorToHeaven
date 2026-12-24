using DoorToHeaven.Units;

namespace DoorToHeaven.Skills
{
    /// <summary>
    /// Effets des compétences passives, lus par les systèmes concernés (vigilance, grenades, points de vie).
    /// Le passif vient de la classe du soldat (UnitClass, SoldierClassData.Passive). Sans passif, la valeur normale s'applique.
    /// </summary>
    public static class PassiveRules
    {
        /// <summary>Passif du personnage s'il est du type demandé.</summary>
        public static bool TryGetPassive(Unit unit, PassiveKind kind, out PassiveData passive)
        {
            passive = GetPassive(unit);
            if (passive != null && passive.Kind == kind)
            {
                return true;
            }
            passive = null;
            return false;
        }

        /// <summary>Passif de la classe du personnage, ou null.</summary>
        public static PassiveData GetPassive(Unit unit)
        {
            return unit != null && unit.TryGetComponent(out UnitClass unitClass) && unitClass.Data != null
                ? unitClass.Data.Passive
                : null;
        }

        /// <summary>Discipline : malus du tir de réaction de ce soldat.</summary>
        /// <remarks>Les compétences de l'arbre (étape 37, « Sang-froid »…) le réduisent encore, sans descendre sous 0.</remarks>
        public static int GetReactionPenalty(Unit shooter, int normalPenalty)
        {
            int penalty = TryGetPassive(shooter, PassiveKind.Discipline, out PassiveData passive) ? passive.IntValue : normalPenalty;
            int reduction = UnitPerks.Get(shooter, PerkType.ReactionAim);
            return reduction > 0 ? System.Math.Max(0, penalty - reduction) : penalty;
        }

        /// <summary>Observateur : ouverture du cône de vigilance de ce soldat, en degrés.</summary>
        public static float GetOverwatchConeAngle(Unit watcher, float normalAngle)
        {
            return TryGetPassive(watcher, PassiveKind.Observer, out PassiveData passive) && passive.Value > 0f ? passive.Value : normalAngle;
        }

        /// <summary>Gadgets : nombre de grenades de ce soldat au début de la mission.</summary>
        public static int GetStartingGrenades(Unit unit, int normalCount)
        {
            return TryGetPassive(unit, PassiveKind.Gadgets, out PassiveData passive) ? passive.IntValue : normalCount;
        }

        /// <summary>Symbiote : points de vie récupérés au début du tour (0 sans ce passif).</summary>
        /// <remarks>Les compétences de l'arbre (étape 37, « Symbiote vigoureux ») en ajoutent.</remarks>
        public static int GetRegeneration(Unit unit)
        {
            int regeneration = TryGetPassive(unit, PassiveKind.Symbiote, out PassiveData passive) ? passive.IntValue : 0;
            return regeneration + UnitPerks.Get(unit, PerkType.Regeneration);
        }
    }
}
