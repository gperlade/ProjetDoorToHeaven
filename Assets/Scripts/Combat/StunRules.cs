namespace DoorToHeaven.Combat
{
    /// <summary>Effet d'un tir de zat'nik'tel sur sa cible (étape 38).</summary>
    public enum StunOutcome
    {
        /// <summary>Pas d'effet particulier (arme ordinaire, tir raté, bouclier qui arrête le tir).</summary>
        None = 0,

        /// <summary>Premier tir : la cible est assommée et perd son prochain tour.</summary>
        Stunned = 1,

        /// <summary>Second tir sur une cible assommée : soldat à terre, ennemi éliminé.</summary>
        Neutralized = 2,

        /// <summary>La cible ne peut pas être assommée (super-soldat) : seulement les dégâts de l'arme.</summary>
        Immune = 3
    }

    /// <summary>Ce qui arrive à un personnage assommé au début d'une phase (StunState.OnPhaseStarted).</summary>
    public enum StunPhaseEffect
    {
        /// <summary>Rien ne change.</summary>
        None = 0,

        /// <summary>Phase de son camp : il perd ce tour (ses points d'action sont retirés).</summary>
        LoseTurn = 1,

        /// <summary>Phase de l'autre camp après son tour perdu : il se réveille.</summary>
        WakeUp = 2
    }

    /// <summary>
    /// État « assommé » d'un personnage (étape 38, logique pure testée, utilisée par UnitStun) :
    /// assommé, il attend la prochaine phase de son camp, la perd entièrement, puis se réveille au début de la phase suivante.
    /// </summary>
    public sealed class StunState
    {
        // Tour à perdre au début de la prochaine phase de son camp, puis tour en cours de perte.
        private bool pending;
        private bool skipping;

        /// <summary>Vrai du tir de zat jusqu'au réveil.</summary>
        public bool IsStunned => pending || skipping;

        /// <summary>Vrai pendant le tour perdu.</summary>
        public bool IsSkippingPhase => skipping;

        /// <summary>Assomme (un personnage déjà assommé le reste, sans perdre un tour de plus).</summary>
        public void Stun()
        {
            if (!skipping)
            {
                pending = true;
            }
        }

        /// <summary>Vrai tant que le tour à perdre n'a pas commencé.</summary>
        public bool IsPending => pending;

        /// <summary>Remet l'état enregistré avec la mission (étape 55).</summary>
        public void Restore(bool isPending, bool isSkipping)
        {
            pending = isPending;
            skipping = isSkipping;
        }

        /// <summary>Réveil immédiat. Retourne vrai s'il était assommé.</summary>
        public bool Clear()
        {
            bool wasStunned = IsStunned;
            pending = false;
            skipping = false;
            return wasStunned;
        }

        /// <summary>Début d'une phase : ownPhase = phase du camp du personnage.</summary>
        public StunPhaseEffect OnPhaseStarted(bool ownPhase)
        {
            if (ownPhase)
            {
                if (!pending)
                {
                    return StunPhaseEffect.None;
                }
                pending = false;
                skipping = true;
                return StunPhaseEffect.LoseTurn;
            }
            if (!skipping)
            {
                return StunPhaseEffect.None;
            }
            skipping = false;
            return StunPhaseEffect.WakeUp;
        }
    }

    /// <summary>
    /// Règles du zat'nik'tel (étape 38, logique pure testée) : comme dans la série, un premier tir assomme, un second
    /// tir sur une cible déjà assommée la neutralise. Un bouclier personnel actif arrête le tir et son effet.
    /// </summary>
    public static class StunRules
    {
        public static StunOutcome Resolve(bool weaponStuns, bool isHit, bool targetShielded, bool targetStunned, bool targetImmune)
        {
            if (!weaponStuns || !isHit || targetShielded)
            {
                return StunOutcome.None;
            }
            if (targetImmune)
            {
                return StunOutcome.Immune;
            }
            return targetStunned ? StunOutcome.Neutralized : StunOutcome.Stunned;
        }

        /// <summary>Texte flottant de l'effet (vide s'il n'y en a pas).</summary>
        public static string FormatOutcome(StunOutcome outcome)
        {
            switch (outcome)
            {
                case StunOutcome.Stunned: return "ASSOMMÉ";
                case StunOutcome.Neutralized: return "NEUTRALISÉ";
                case StunOutcome.Immune: return "INSENSIBLE";
                default: return string.Empty;
            }
        }
    }
}
