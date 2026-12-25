using System.Collections.Generic;
using DoorToHeaven.Campaign;
using UnityEngine;

namespace DoorToHeaven.UI
{
    /// <summary>État de la porte à un instant de la composition (étape 53).</summary>
    public struct GateDialingFrame
    {
        /// <summary>Nombre de chevrons déjà verrouillés.</summary>
        public int LockedCount;
        /// <summary>Position (0 à 6) du symbole en cours ; −1 quand toute l'adresse est composée.</summary>
        public int CurrentIndex;
        /// <summary>Rotation de l'anneau des symboles, en degrés (sens inverse des aiguilles d'une montre).</summary>
        public float RingAngle;
        /// <summary>De 0 à 1 pendant que le chevron se referme sur le symbole.</summary>
        public float Locking;
        /// <summary>De 0 à 1 pendant le jaillissement du vortex.</summary>
        public float Burst;
        /// <summary>De 0 à 1 : la surface bleue de la porte apparaît.</summary>
        public float Horizon;
        public bool Finished;
    }

    /// <summary>
    /// Déroulé de la composition d'une adresse (étape 53) : l'anneau tourne jusqu'à chaque symbole, dans un sens puis dans l'autre,
    /// un chevron se verrouille à chaque arrêt ; après le dernier, le vortex jaillit et le passage s'ouvre.
    /// Calcul seulement, sans affichage : GateDialingHud dessine l'état donné par Evaluate.
    /// </summary>
    public sealed class GateDialingTimeline
    {
        public const float TurnTime = 0.75f;
        public const float LockTime = 0.25f;
        public const float BurstTime = 1.1f;
        public const float HoldTime = 1.2f;

        private readonly int[] sequence;
        /// <summary>Angle de l'anneau avant le premier symbole, puis à l'arrêt sur chaque symbole.</summary>
        private readonly float[] angles;

        /// <param name="dialSequence">Symboles composés, point d'origine compris.</param>
        public GateDialingTimeline(IReadOnlyList<int> dialSequence)
        {
            int count = dialSequence?.Count ?? 0;
            sequence = new int[count];
            angles = new float[count + 1];
            for (int i = 0; i < count; i++)
            {
                sequence[i] = dialSequence[i];
                float direction = i % 2 == 0 ? 1f : -1f;
                float travel = Mathf.Repeat(direction * (GetGlyphAngle(sequence[i]) - angles[i]), 360f);
                angles[i + 1] = angles[i] + direction * travel;
            }
        }

        public int Count => sequence.Length;
        public float DialingDuration => Count * (TurnTime + LockTime);
        public float Duration => DialingDuration + BurstTime + HoldTime;

        /// <summary>Place d'un symbole sur l'anneau, en degrés depuis le haut, dans le sens des aiguilles d'une montre.</summary>
        public static float GetGlyphAngle(int glyph) => (glyph - 1) * 360f / GateGlyphs.Count;

        public int GetGlyph(int index) => index >= 0 && index < sequence.Length ? sequence[index] : 0;

        public GateDialingFrame Evaluate(float time)
        {
            time = Mathf.Max(0f, time);
            var frame = new GateDialingFrame { CurrentIndex = -1, LockedCount = Count, RingAngle = angles[Count] };
            if (time < DialingDuration)
            {
                const float step = TurnTime + LockTime;
                int index = Mathf.Min(Count - 1, Mathf.FloorToInt(time / step));
                float local = time - index * step;
                frame.CurrentIndex = index;
                frame.LockedCount = index;
                frame.RingAngle = Mathf.Lerp(angles[index], angles[index + 1], Mathf.SmoothStep(0f, 1f, local / TurnTime));
                frame.Locking = Mathf.Clamp01((local - TurnTime) / LockTime);
                return frame;
            }
            float opened = time - DialingDuration;
            frame.Burst = Mathf.Clamp01(opened / BurstTime);
            // La surface se forme pendant que le vortex retombe.
            frame.Horizon = Mathf.Clamp01((opened - BurstTime * 0.35f) / (BurstTime * 0.5f));
            frame.Finished = time >= Duration;
            return frame;
        }
    }
}
