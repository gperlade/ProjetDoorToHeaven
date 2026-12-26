using DoorToHeaven.AI;
using DoorToHeaven.Combat;
using DoorToHeaven.Maps;
using DoorToHeaven.Units;

namespace DoorToHeaven.Objectives
{
    /// <summary>
    /// Embuscade (étape 122) : rien à prendre ni à détruire, il faut rentrer. L'objectif est donc atteint dès le départ : la mission est
    /// gagnée si quelqu'un passe la porte, ou si tous les ennemis présents tombent. L'équipe commence dissimulée, mais une porte qui s'ouvre
    /// se voit et s'entend de loin : tous les ennemis accourent.
    /// </summary>
    public sealed class AmbushObjective : MissionObjective
    {
        private EnemyAwareness awareness;

        public override bool IsTimed => false; // les renforts pressent assez le joueur
        public override bool ShouldLeave => true;
        public override string Label => string.Empty;
        public override string MarkerText => string.Empty; // le DHD, puis la porte, ont déjà leur repère

        /// <summary>À appeler juste après Initialize.</summary>
        internal void Begin(EnemyAwareness enemies)
        {
            awareness = enemies;
            Mission.RestoreObjective(true, false); // sans vérifier la fin de mission : les personnages ne sont pas encore là
            if (Extraction != null)
            {
                Extraction.GateOpened += OnGateOpened;
            }
        }

        protected override void OnDestroy()
        {
            if (Extraction != null)
            {
                Extraction.GateOpened -= OnGateOpened;
            }
            base.OnDestroy();
        }

        public override string Describe()
        {
            return Extraction != null && Extraction.IsGateOpen ? "La porte est ouverte : faire passer toute l'équipe."
                : "Atteindre le DHD, composer l'adresse de la base et rentrer.";
        }

        public override bool CanInteract(Unit unit) => false;

        public override void Interact(Unit unit)
        {
        }

        private void OnGateOpened()
        {
            if (awareness != null)
            {
                awareness.CallGroup(AmbushRules.BlockersGroup, "Porte ouverte");
                awareness.CallGroup(AmbushRules.GateGuardsGroup, "Porte ouverte");
            }
        }

        protected override void OnTimeOut()
        {
            // Jamais appelé : IsTimed est faux.
        }
    }
}
