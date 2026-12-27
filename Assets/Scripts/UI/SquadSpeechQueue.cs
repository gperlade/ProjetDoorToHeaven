using DoorToHeaven.Units;

namespace DoorToHeaven.UI
{
    /// <summary>Importance d'une réplique : une plus importante coupe la parole.</summary>
    internal enum SpeechPriority
    {
        /// <summary>Couleur locale (arrivée, tir réussi ou raté) : dite seulement si personne ne parle.</summary>
        Ambience,
        /// <summary>Utile (ennemi en vue, renforts, blessure) : attend son tour.</summary>
        Info,
        /// <summary>Un camarade tombe ou meurt : dite tout de suite.</summary>
        Urgent
    }

    /// <summary>
    /// File des répliques (étape 135) : une seule à la fois, un silence entre deux, une seule en attente. Une réplique qui a trop attendu
    /// n'a plus de sens : elle est oubliée. Classe sans scène, testée seule.
    /// </summary>
    internal sealed class SquadSpeechQueue
    {
        internal sealed class Line
        {
            public Unit Speaker;
            public string Text;
            public SpeechPriority Priority;
            public float AskedAt;
        }

        public const float Duration = 3.6f;
        public const float Silence = 1.5f;
        public const float MaxWait = 4f;

        private Line waiting;
        private float endTime;

        /// <summary>Réplique affichée (null : personne ne parle).</summary>
        public Line Current { get; private set; }

        /// <summary>Demande la parole. Retourne false si la réplique est oubliée tout de suite.</summary>
        public bool Request(Unit speaker, string text, SpeechPriority priority, float now)
        {
            bool isBusy = Current != null || waiting != null || now < endTime + Silence && endTime > 0f;
            if (priority == SpeechPriority.Ambience ? isBusy : waiting != null && waiting.Priority > priority)
            {
                return false;
            }
            waiting = new Line { Speaker = speaker, Text = text, Priority = priority, AskedAt = now };
            return true;
        }

        /// <summary>Avance la file. isHeld : rien ne peut s'afficher (caméra d'action). Retourne true si la réplique affichée a changé.</summary>
        public bool Tick(float now, bool isHeld)
        {
            bool changed = false;
            if (Current != null && now >= endTime)
            {
                Current = null;
                changed = true;
            }
            if (waiting != null && now - waiting.AskedAt > MaxWait)
            {
                waiting = null;
            }
            if (waiting == null || isHeld)
            {
                return changed;
            }
            bool isFree = Current == null && (endTime <= 0f || now >= endTime + Silence);
            if (isFree || waiting.Priority == SpeechPriority.Urgent && (Current == null || Current.Priority < SpeechPriority.Urgent))
            {
                Current = waiting;
                waiting = null;
                endTime = now + Duration;
                changed = true;
            }
            return changed;
        }

        public void Clear()
        {
            Current = null;
            waiting = null;
        }
    }
}
