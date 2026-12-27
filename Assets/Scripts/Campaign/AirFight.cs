using System;
using System.Collections.Generic;

namespace DoorToHeaven.Campaign
{
    /// <summary>Manœuvre de l'escadrille pendant une passe (étape 138).</summary>
    public enum AirManeuver
    {
        /// <summary>Approche normale.</summary>
        Attack = 0,

        /// <summary>Au plus près : on touche presque à coup sûr, l'al'kesh aussi.</summary>
        CloseRun = 1,

        /// <summary>De loin : peu de coups au but, peu de risques.</summary>
        Distance = 2,

        /// <summary>Attaque normale, plus un missile au naquadah (une fois par combat).</summary>
        Missile = 3
    }

    /// <summary>Où en est le combat, ou comment il s'est terminé.</summary>
    public enum AirFightResult
    {
        InProgress = 0,

        /// <summary>L'al'kesh est abattu.</summary>
        ShotDown = 1,

        /// <summary>Il a tenu jusqu'au saut en hyperespace.</summary>
        Escaped = 2,

        /// <summary>L'escadrille a rompu le combat.</summary>
        BrokenOff = 3,

        /// <summary>Tous les F-302 engagés sont détruits.</summary>
        Defeated = 4
    }

    /// <summary>Un F-302 engagé dans le combat.</summary>
    public sealed class AirFighter
    {
        public readonly int Number;
        public readonly int MaxHull;
        public int Hull;

        public AirFighter(int number, int maxHull)
        {
            Number = number;
            MaxHull = Hull = Math.Max(1, maxHull);
        }

        public bool IsFlying => Hull > 0;
        public int Damage => MaxHull - Hull;
        public string Name => "F-302 n°\u00A0" + Number;
    }

    /// <summary>Un tir de la dernière passe : la phrase à afficher, qui a tiré, et les dégâts (0 : manqué).</summary>
    public readonly struct AirShot
    {
        public readonly string Text;
        public readonly bool ByScout;
        public readonly int Damage;

        public AirShot(string text, bool byScout, int damage)
        {
            Text = text;
            ByScout = byScout;
            Damage = damage;
        }
    }

    /// <summary>
    /// Combat aérien contre un al'kesh (étape 138), logique pure et testable, sur le modèle des interceptions de XCOM. Le combat dure quelques
    /// passes : à chacune, tous les F-302 suivent la même manœuvre et tirent, puis l'al'kesh répond. S'il n'est pas abattu à temps, il s'enfuit.
    /// Rien n'est changé dans la campagne avant la fin (CampaignAirspace.ApplyFight).
    /// </summary>
    public sealed class AirFight
    {
        private readonly AirspaceRules rules;
        private readonly Random random;
        private readonly List<AirFighter> fighters = new List<AirFighter>();
        private readonly List<AirShot> log = new List<AirShot>();

        public AirFight(IEnumerable<int> fighterNumbers, int threatLevel, AirspaceRules airspaceRules, Random dice)
        {
            rules = airspaceRules ?? new AirspaceRules();
            random = dice ?? new Random();
            foreach (int number in fighterNumbers)
            {
                fighters.Add(new AirFighter(number, rules.FighterHull));
            }
            MaxScoutHull = ScoutHull = rules.GetScoutHull(threatLevel);
            ScoutShots = rules.GetScoutShots(threatLevel);
            Result = fighters.Count == 0 ? AirFightResult.BrokenOff : AirFightResult.InProgress;
        }

        public IReadOnlyList<AirFighter> Fighters => fighters;
        public int ScoutHull { get; private set; }
        public int MaxScoutHull { get; }
        /// <summary>Tirs de l'al'kesh à chaque passe.</summary>
        public int ScoutShots { get; }
        /// <summary>Passe en cours, à partir de 1.</summary>
        public int Round { get; private set; } = 1;
        public int Rounds => Math.Max(1, rules.Rounds);
        public bool MissileUsed { get; private set; }
        public AirFightResult Result { get; private set; }
        public bool IsOver => Result != AirFightResult.InProgress;
        /// <summary>Tirs de la dernière passe, dans l'ordre.</summary>
        public IReadOnlyList<AirShot> Log => log;

        /// <summary>Joue une passe. Retourne false si le combat est fini, ou si le missile est déjà parti.</summary>
        public bool Play(AirManeuver maneuver)
        {
            if (IsOver || (maneuver == AirManeuver.Missile && MissileUsed))
            {
                return false;
            }
            log.Clear();
            if (maneuver == AirManeuver.Missile)
            {
                MissileUsed = true;
                Shoot(rules.MissileChance, "Le missile au naquadah", rules.MissileDamage, rules.MissileDamage);
            }
            foreach (AirFighter fighter in fighters)
            {
                if (fighter.IsFlying && ScoutHull > 0)
                {
                    Shoot(rules.GetHitChance(maneuver), fighter.Name, rules.FighterMinDamage, rules.FighterMaxDamage);
                }
            }
            if (ScoutHull <= 0)
            {
                Result = AirFightResult.ShotDown;
                return true;
            }
            for (int i = 0; i < ScoutShots; i++)
            {
                Answer(rules.GetRisk(maneuver));
            }
            if (!fighters.Exists(fighter => fighter.IsFlying))
            {
                Result = AirFightResult.Defeated;
            }
            else if (Round >= Rounds)
            {
                Result = AirFightResult.Escaped;
            }
            else
            {
                Round++;
            }
            return true;
        }

        /// <summary>ROMPRE : les F-302 rentrent, l'al'kesh s'en va.</summary>
        public bool BreakOff()
        {
            if (IsOver)
            {
                return false;
            }
            log.Clear();
            Result = AirFightResult.BrokenOff;
            return true;
        }

        private void Shoot(int chance, string shooter, int minDamage, int maxDamage)
        {
            if (random.Next(0, 100) >= chance)
            {
                log.Add(new AirShot($"{shooter} manque l'al'kesh.", false, 0));
                return;
            }
            int damage = Math.Min(ScoutHull, random.Next(minDamage, Math.Max(minDamage, maxDamage) + 1));
            ScoutHull -= damage;
            log.Add(new AirShot($"{shooter} touche l'al'kesh : −{damage}.", false, damage));
        }

        private void Answer(int chance)
        {
            List<AirFighter> targets = fighters.FindAll(fighter => fighter.IsFlying);
            if (targets.Count == 0)
            {
                return;
            }
            AirFighter target = targets[random.Next(0, targets.Count)];
            if (random.Next(0, 100) >= chance)
            {
                log.Add(new AirShot($"L'al'kesh manque le {target.Name}.", true, 0));
                return;
            }
            int damage = Math.Min(target.Hull, random.Next(rules.ScoutMinDamage, Math.Max(rules.ScoutMinDamage, rules.ScoutMaxDamage) + 1));
            target.Hull -= damage;
            log.Add(new AirShot(target.IsFlying ? $"L'al'kesh touche le {target.Name} : −{damage}."
                : $"Le {target.Name} est détruit ! Son pilote s'est éjecté.", true, damage));
        }
    }
}
