using DoorToHeaven.Combat;
using UnityEngine;

namespace DoorToHeaven.Units
{
    /// <summary>
    /// Corps provisoire d'un canon de défense goa'uld (étape 94) : un socle doré, une tourelle à deux tubes et un cristal, rouge tant qu'il sert
    /// l'ennemi, bleu une fois piraté. La tourelle balaie le terrain, et se tourne vers ce qu'elle vise.
    /// </summary>
    public sealed class CannonView : BlockBodyView
    {
        private const float TurnSpeed = 260f;
        private const float SweepAngle = 35f;
        private const float SweepSpeed = 0.5f;

        /// <summary>Temps pendant lequel la tourelle reste tournée vers sa dernière cible.</summary>
        private const float AimDuration = 6f;

        private static readonly Color EnemyCrystal = new Color(1f, 0.22f, 0.12f);
        private static readonly Color HackedCrystal = new Color(0.35f, 0.75f, 1f);

        private Transform turret;
        private Material crystal;
        private ShotController shots;
        private float restYaw;
        private float aimYaw;
        private float aimTime;

        /// <summary>Remplace le modèle humanoïde de cet ennemi. Sans effet s'il a déjà son corps de blocs.</summary>
        public static void Attach(GameObject enemy, EnemyTypeData type) => Attach<CannonView>(enemy, type);

        protected override void Build(EnemyTypeData type)
        {
            MaterialPropertyBlock gold = Paint(type.Tint);
            MaterialPropertyBlock dark = Paint(type.Tint * 0.45f);
            AddBlock(Body, new Vector3(0f, 0.08f, 0f), new Vector3(0.84f, 0.16f, 0.84f), dark);
            AddBlock(Body, new Vector3(0f, 0.22f, 0f), new Vector3(0.62f, 0.14f, 0.62f), gold).localRotation = Quaternion.Euler(0f, 45f, 0f);
            AddBlock(Body, new Vector3(0f, 0.60f, 0f), new Vector3(0.26f, 0.66f, 0.26f), dark);
            for (int i = 0; i < 4; i++)
            {
                // Quatre contreforts inclinés autour de la colonne.
                Quaternion side = Quaternion.Euler(0f, 90f * i, 0f);
                AddBlock(Body, side * new Vector3(0f, 0.46f, 0.20f), new Vector3(0.10f, 0.50f, 0.10f), gold).localRotation = side * Quaternion.Euler(-16f, 0f, 0f);
            }

            turret = new GameObject("Turret").transform;
            turret.SetParent(Body, false);
            turret.localPosition = new Vector3(0f, 1.12f, 0f);
            AddBlock(turret, Vector3.zero, new Vector3(0.44f, 0.32f, 0.50f), gold);
            AddBlock(turret, new Vector3(0f, 0.20f, -0.08f), new Vector3(0.26f, 0.12f, 0.32f), dark);
            foreach (float side in new[] { -1f, 1f })
            {
                AddBlock(turret, new Vector3(0.13f * side, 0.02f, 0.46f), new Vector3(0.11f, 0.11f, 0.62f), dark);
                AddBlock(turret, new Vector3(0.13f * side, 0.02f, 0.76f), new Vector3(0.15f, 0.15f, 0.10f), gold);
                AddBlock(turret, new Vector3(0.27f * side, 0.04f, -0.06f), new Vector3(0.06f, 0.40f, 0.34f), gold).localRotation = Quaternion.Euler(0f, 0f, -14f * side);
            }
            crystal = new Material(Shader.Find("Sprites/Default")) { name = "CannonCrystal", color = EnemyCrystal };
            AddBlock(turret, new Vector3(0f, 0.32f, -0.08f), new Vector3(0.13f, 0.18f, 0.13f), null, crystal).localRotation = Quaternion.Euler(0f, 45f, 0f);
            AddBlock(turret, new Vector3(0f, 0.04f, 0.26f), new Vector3(0.09f, 0.09f, 0.04f), null, crystal);
            restYaw = transform.eulerAngles.y;
        }

        protected override void Start()
        {
            base.Start();
            shots = FindAnyObjectByType<ShotController>();
            if (shots != null)
            {
                shots.ShotResolved += OnShotResolved;
                shots.CoverShot += OnCoverShot;
            }
            if (Unit != null && Unit.IsHacked)
            {
                crystal.color = HackedCrystal; // mission reprise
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
            Destroy(crystal);
        }

        protected override void Animate()
        {
            aimTime -= Time.deltaTime;
            float yaw = aimTime > 0f ? aimYaw : restYaw + SweepAngle * Mathf.Sin(Time.time * SweepSpeed + transform.position.x);
            turret.rotation = Quaternion.RotateTowards(turret.rotation, Quaternion.Euler(0f, yaw, 0f), TurnSpeed * Time.deltaTime);
        }

        /// <summary>Tourne la tourelle vers ce point du monde.</summary>
        public void AimAt(Vector3 point)
        {
            Vector3 direction = point - transform.position;
            direction.y = 0f;
            if (direction.sqrMagnitude > 0.0001f)
            {
                aimYaw = Quaternion.LookRotation(direction).eulerAngles.y;
                restYaw = aimYaw;
                aimTime = AimDuration;
            }
        }

        /// <summary>Piraté, il reste debout et change de camp ; détruit, il tombe en morceaux.</summary>
        protected override void OnEliminated(Unit eliminated)
        {
            if (eliminated.IsHacked)
            {
                crystal.color = HackedCrystal;
                return;
            }
            base.OnEliminated(eliminated);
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
            if (shooter == Unit)
            {
                AimAt(point);
                turret.rotation = Quaternion.Euler(0f, aimYaw, 0f); // le tir part tout de suite
            }
        }
    }
}
