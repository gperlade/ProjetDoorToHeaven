using System.Collections.Generic;
using UnityEngine;

namespace DoorToHeaven.Units
{
    /// <summary>
    /// Corps provisoire d'un Réplicateur (étape 85) : une araignée de petits blocs de métal. Elle tourne dans le sens de la marche et remue les
    /// pattes. Ajoutée par UnitEnemyType quand la fiche coche « Corps de blocs ».
    /// </summary>
    public sealed class ReplicatorView : BlockBodyView
    {
        private const int LegPairs = 4;
        private const float TurnSpeed = 540f;

        private readonly List<Transform> legs = new List<Transform>();
        private Vector3 lastPosition;
        private Quaternion facing = Quaternion.identity;
        private float walk;

        /// <summary>Remplace le modèle humanoïde de cet ennemi. Sans effet s'il a déjà son corps de blocs.</summary>
        public static void Attach(GameObject enemy, EnemyTypeData type) => Attach<ReplicatorView>(enemy, type);

        /// <summary>Corps, tête et pattes.</summary>
        protected override void Build(EnemyTypeData type)
        {
            MaterialPropertyBlock light = Paint(type.Tint);
            MaterialPropertyBlock dark = Paint(type.Tint * 0.55f);
            AddBlock(Body, new Vector3(0f, 0.30f, -0.12f), new Vector3(0.34f, 0.16f, 0.36f), light);
            AddBlock(Body, new Vector3(0f, 0.41f, -0.16f), new Vector3(0.22f, 0.10f, 0.22f), dark);
            AddBlock(Body, new Vector3(0f, 0.28f, 0.14f), new Vector3(0.22f, 0.13f, 0.20f), light);
            AddBlock(Body, new Vector3(-0.07f, 0.30f, 0.27f), new Vector3(0.06f, 0.07f, 0.10f), dark);
            AddBlock(Body, new Vector3(0.07f, 0.30f, 0.27f), new Vector3(0.06f, 0.07f, 0.10f), dark);
            for (int pair = 0; pair < LegPairs; pair++)
            {
                float along = 0.18f - 0.13f * pair;
                float spread = 25f - 22f * pair; // en éventail, de l'avant vers l'arrière
                AddLeg(new Vector3(0.14f, 0.30f, along), 90f - spread, light, dark);
                AddLeg(new Vector3(-0.14f, 0.30f, along), -90f + spread, light, dark);
            }
            facing = transform.rotation;
            lastPosition = transform.position;
        }

        /// <summary>Une patte : la cuisse monte, le tibia redescend jusqu'au sol.</summary>
        private void AddLeg(Vector3 hip, float yaw, MaterialPropertyBlock light, MaterialPropertyBlock dark)
        {
            Transform leg = new GameObject("Leg").transform;
            leg.SetParent(Body, false);
            leg.localPosition = hip;
            leg.localRotation = Quaternion.Euler(0f, yaw, 0f);
            AddBlock(leg, new Vector3(0f, 0.07f, 0.13f), new Vector3(0.05f, 0.05f, 0.27f), light).localRotation = Quaternion.Euler(-28f, 0f, 0f);
            AddBlock(leg, new Vector3(0f, -0.08f, 0.30f), new Vector3(0.04f, 0.42f, 0.04f), dark).localRotation = Quaternion.Euler(-14f, 0f, 0f);
            legs.Add(leg);
        }

        protected override void Start()
        {
            base.Start();
            lastPosition = transform.position;
        }

        protected override void Animate()
        {
            Vector3 delta = transform.position - lastPosition;
            lastPosition = transform.position;
            delta.y = 0f;
            float distance = delta.magnitude;
            if (distance > 0.0005f)
            {
                facing = Quaternion.LookRotation(delta);
                walk += distance * 14f;
                for (int i = 0; i < legs.Count; i++)
                {
                    // Une patte sur deux avance pendant que l'autre pose.
                    float phase = walk + (i % 4 < 2 ? 0f : Mathf.PI) + i * 0.4f;
                    Vector3 angles = legs[i].localEulerAngles;
                    legs[i].localRotation = Quaternion.Euler(-14f * Mathf.Max(0f, Mathf.Sin(phase)), angles.y, 0f);
                }
            }
            Body.rotation = Quaternion.RotateTowards(Body.rotation, facing, TurnSpeed * Time.deltaTime);
        }
    }
}
