using System.Collections.Generic;
using DoorToHeaven.Combat;
using UnityEngine;

namespace DoorToHeaven.Units
{
    /// <summary>
    /// Corps provisoire du M.A.L.P. armé (étape 106) : un châssis bas à six roues, un mât avec sa caméra, un bras, et une tourelle à deux
    /// mitrailleuses. Il se tourne vers sa route ; sa tourelle, vers ce qu'elle vise.
    /// </summary>
    public sealed class MalpView : BlockBodyView
    {
        private const float TurnSpeed = 320f;
        private const float WheelRadius = 0.17f;

        /// <summary>Temps pendant lequel la tourelle reste tournée vers sa dernière cible.</summary>
        private const float AimDuration = 5f;

        private static readonly Color Paintwork = new Color(0.56f, 0.57f, 0.52f);
        private static readonly Color Lens = new Color(0.35f, 0.75f, 1f);

        private readonly List<Transform> wheels = new List<Transform>();
        private Transform turret;
        private Material lens;
        private ShotController shots;
        private Quaternion facing;
        private Vector3 lastPosition;
        private float aimYaw;
        private float aimTime;

        /// <summary>Remplace le modèle humanoïde. Sans effet s'il a déjà son corps de blocs.</summary>
        public static void Attach(GameObject vehicle) => Attach<MalpView>(vehicle, null);

        protected override void Build(EnemyTypeData type)
        {
            MaterialPropertyBlock light = Paint(Paintwork);
            MaterialPropertyBlock dark = Paint(Paintwork * 0.35f);
            AddBlock(Body, new Vector3(0f, 0.33f, 0f), new Vector3(0.46f, 0.16f, 0.92f), light);
            AddBlock(Body, new Vector3(0f, 0.44f, -0.22f), new Vector3(0.40f, 0.12f, 0.44f), dark);
            AddBlock(Body, new Vector3(0f, 0.36f, 0.48f), new Vector3(0.40f, 0.10f, 0.08f), dark);
            for (int i = 0; i < 3; i++)
            {
                foreach (float side in new[] { -1f, 1f })
                {
                    Transform wheel = new GameObject("Wheel").transform;
                    wheel.SetParent(Body, false);
                    wheel.localPosition = new Vector3(0.32f * side, WheelRadius, 0.32f - 0.32f * i);
                    // Deux pavés croisés : on voit la roue tourner.
                    AddBlock(wheel, Vector3.zero, new Vector3(0.13f, WheelRadius * 1.5f, WheelRadius * 1.5f), dark);
                    AddBlock(wheel, Vector3.zero, new Vector3(0.12f, WheelRadius * 1.5f, WheelRadius * 1.5f), dark).localRotation = Quaternion.Euler(45f, 0f, 0f);
                    AddBlock(wheel, new Vector3(0.05f * side, 0f, 0f), new Vector3(0.06f, 0.10f, 0.10f), light);
                    wheels.Add(wheel);
                }
            }

            // Mât, caméra et bras replié.
            lens = new Material(Shader.Find("Sprites/Default")) { name = "MalpLens", color = Lens };
            AddBlock(Body, new Vector3(-0.15f, 0.70f, 0.30f), new Vector3(0.04f, 0.60f, 0.04f), dark);
            AddBlock(Body, new Vector3(-0.15f, 1.02f, 0.32f), new Vector3(0.16f, 0.10f, 0.16f), light);
            AddBlock(Body, new Vector3(-0.15f, 1.02f, 0.41f), new Vector3(0.07f, 0.06f, 0.02f), null, lens);
            AddBlock(Body, new Vector3(0.16f, 0.50f, 0.38f), new Vector3(0.05f, 0.05f, 0.34f), light).localRotation = Quaternion.Euler(-24f, 0f, 0f);

            turret = new GameObject("Turret").transform;
            turret.SetParent(Body, false);
            turret.localPosition = new Vector3(0.02f, 0.62f, -0.14f);
            AddBlock(turret, new Vector3(0f, -0.06f, 0f), new Vector3(0.12f, 0.16f, 0.12f), dark);
            AddBlock(turret, new Vector3(0f, 0.08f, 0f), new Vector3(0.24f, 0.18f, 0.26f), light);
            foreach (float side in new[] { -1f, 1f })
            {
                AddBlock(turret, new Vector3(0.16f * side, 0.08f, 0.06f), new Vector3(0.07f, 0.12f, 0.30f), dark);
                AddBlock(turret, new Vector3(0.16f * side, 0.09f, 0.34f), new Vector3(0.035f, 0.035f, 0.30f), dark);
            }
            facing = transform.rotation;
            lastPosition = transform.position;
        }

        protected override void Start()
        {
            base.Start();
            lastPosition = transform.position;
            facing = transform.rotation;
            shots = FindAnyObjectByType<ShotController>();
            if (shots != null)
            {
                shots.ShotResolved += OnShotResolved;
                shots.CoverShot += OnCoverShot;
            }
        }

        protected override void OnDestroy()
        {
            base.OnDestroy();
            if (shots != null)
            {
                shots.ShotResolved -= OnShotResolved;
                shots.CoverShot -= OnCoverShot;
            }
            Destroy(lens);
        }

        protected override void Animate()
        {
            Vector3 delta = transform.position - lastPosition;
            lastPosition = transform.position;
            delta.y = 0f;
            float distance = delta.magnitude;
            if (distance > 0.0005f && distance < 1f) // au-delà, il a été posé ailleurs (déploiement, anneaux)
            {
                facing = Quaternion.LookRotation(delta);
                float angle = distance / WheelRadius * Mathf.Rad2Deg;
                foreach (Transform wheel in wheels)
                {
                    wheel.Rotate(angle, 0f, 0f, Space.Self);
                }
            }
            Body.rotation = Quaternion.RotateTowards(Body.rotation, facing, TurnSpeed * Time.deltaTime);
            aimTime -= Time.deltaTime;
            Quaternion aim = aimTime > 0f ? Quaternion.Euler(0f, aimYaw, 0f) : Body.rotation;
            turret.rotation = Quaternion.RotateTowards(turret.rotation, aim, TurnSpeed * Time.deltaTime);
        }

        private void OnShotResolved(Unit shooter, Unit target, ShotResult result)
        {
            if (target != null)
            {
                OnCoverShot(shooter, target.transform.position);
            }
        }

        private void OnCoverShot(Unit shooter, Vector3 point)
        {
            Vector3 direction = point - transform.position;
            direction.y = 0f;
            if (shooter != Unit || direction.sqrMagnitude < 0.0001f)
            {
                return;
            }
            aimYaw = Quaternion.LookRotation(direction).eulerAngles.y;
            aimTime = AimDuration;
            turret.rotation = Quaternion.Euler(0f, aimYaw, 0f); // le tir part tout de suite
        }
    }
}
