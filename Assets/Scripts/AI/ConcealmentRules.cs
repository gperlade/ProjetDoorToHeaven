namespace DoorToHeaven.AI
{
    /// <summary>Pourquoi un groupe d'ennemis passe en alerte (étape 79).</summary>
    public enum AlertCause
    {
        /// <summary>Il a vu un soldat.</summary>
        Spotted,
        /// <summary>Le joueur l'a attaqué.</summary>
        Attacked,
        /// <summary>Un autre groupe l'a prévenu, ou il arrive en renfort.</summary>
        Called
    }

    /// <summary>
    /// Approche discrète (étape 79, sans scène, testé), sur le modèle de XCOM 2 : au début d'une mission, l'ennemi ne sait pas que
    /// l'escouade est là. Il ne la remarque que de près, et la première attaque est une embuscade.
    /// </summary>
    public static class ConcealmentRules
    {
        public const float DefaultVisionFactor = 0.5f;
        public const float DefaultSentinelFactor = 0.7f;
        public const string AmbushLabel = "Embuscade";

        /// <summary>L'approche discrète existe (réglage à 1 : ancienne règle, les gardes voient toujours à 20 cases).</summary>
        public static bool IsEnabled(EnemyBehaviorData behavior) => behavior == null || behavior.ConcealedVisionFactor < 1f;

        /// <summary>Part de sa vue à laquelle un groupe au repos remarque une escouade dissimulée ; les sentinelles font plus attention.</summary>
        public static float GetVisionFactor(EnemyBehaviorData behavior, EnemyGroupBehavior group)
        {
            float normal = behavior != null ? behavior.ConcealedVisionFactor : DefaultVisionFactor;
            float sentinel = behavior != null ? behavior.SentinelVisionFactor : DefaultSentinelFactor;
            return group == EnemyGroupBehavior.Sentinel && sentinel > normal ? sentinel : normal;
        }

        /// <summary>Personne ne passe à moins de tant de cases d'un garde sans être vu, même bien équipé.</summary>
        public const float MinNoticeRange = 4f;

        /// <summary>Distance à laquelle ce soldat est remarqué, avec sa tenue (étape 163) ; range : celle des autres.</summary>
        public static float GetNoticeRange(float range, UnityEngine.Component soldier)
        {
            int stealth = soldier != null ? Skills.UnitPerks.Get(soldier, Skills.PerkType.Stealth) : 0;
            return stealth <= 0 ? range : UnityEngine.Mathf.Max(UnityEngine.Mathf.Min(range, MinNoticeRange), range - stealth);
        }
    }
}
