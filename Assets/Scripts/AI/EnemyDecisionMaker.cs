using System.Collections.Generic;
using DoorToHeaven.Combat;
using DoorToHeaven.Grid;

namespace DoorToHeaven.AI
{
    /// <summary>Une cible possible pour un garde, réduite à ce qui compte pour la décision.</summary>
    public readonly struct TargetOption
    {
        public TargetOption(int hitChance, int currentHealth)
        {
            HitChance = hitChance;
            CurrentHealth = currentHealth;
        }

        /// <summary>Chance de toucher cette cible, en pourcentage.</summary>
        public int HitChance { get; }

        /// <summary>Points de vie restants de la cible.</summary>
        public int CurrentHealth { get; }
    }

    /// <summary>
    /// Une case où un garde pourrait se rendre, avec ce qui compte pour la décision.
    /// Préparée par EnemyTurnController (qui fait les calculs de ligne de vue dans la scène).
    /// </summary>
    public readonly struct CellOption
    {
        public CellOption(GridPosition cell, int actionCost, int threatCount, int uncoveredThreats,
            bool fullCoverAgainstAll, int bestHitChance, float distanceToNearestSoldier, bool coveredTowardNearestSoldier)
        {
            Cell = cell;
            ActionCost = actionCost;
            ThreatCount = threatCount;
            UncoveredThreats = uncoveredThreats;
            FullCoverAgainstAll = fullCoverAgainstAll;
            BestHitChance = bestHitChance;
            DistanceToNearestSoldier = distanceToNearestSoldier;
            CoveredTowardNearestSoldier = coveredTowardNearestSoldier;
        }

        public GridPosition Cell { get; }

        /// <summary>Points d'action pour s'y rendre : 1 (zone bleue) ou 2 (zone jaune, sprint).</summary>
        public int ActionCost { get; }

        /// <summary>Nombre de soldats qui verraient le garde sur cette case.</summary>
        public int ThreatCount { get; }

        /// <summary>Parmi eux, ceux face auxquels la case n'offre aucune couverture.</summary>
        public int UncoveredThreats { get; }

        /// <summary>Vrai si au moins un soldat voit la case et qu'elle offre une couverture totale face à chacun d'eux.</summary>
        public bool FullCoverAgainstAll { get; }

        /// <summary>Meilleure chance de toucher un soldat depuis cette case, ou -1 si aucun n'est en vue.</summary>
        public int BestHitChance { get; }

        /// <summary>Distance (en mètres, à vol d'oiseau) jusqu'au soldat le plus proche.</summary>
        public float DistanceToNearestSoldier { get; }

        /// <summary>Vrai si la case offre une couverture du côté du soldat le plus proche (même s'il ne la voit pas).</summary>
        public bool CoveredTowardNearestSoldier { get; }

        /// <summary>À couvert (GameDesign) : couvert face à chaque soldat qui voit la case (vrai aussi si personne ne la voit).</summary>
        public bool IsCovered => UncoveredThreats == 0;

        public bool CanShoot => BestHitChance >= 0;
    }

    /// <summary>Prochaine action d'un garde pendant son tour.</summary>
    public enum EnemyActionKind
    {
        /// <summary>Le garde a fini son tour.</summary>
        EndTurn,

        /// <summary>Tirer sur le meilleur soldat en vue.</summary>
        Shoot,

        /// <summary>Se mettre à couvert (le garde est vu par un soldat face auquel il n'est pas couvert).</summary>
        SeekCover,

        /// <summary>Avancer vers les soldats (aucun soldat en vue).</summary>
        Advance
    }

    /// <summary>
    /// Décisions des gardes (logique pure, testée automatiquement). Règles : GameDesign.md,
    /// section « Intelligence artificielle ennemie ». Résumé : d'abord se mettre à couvert, ensuite tirer.
    /// </summary>
    public static class EnemyDecisionMaker
    {
        /// <summary>Deux chances de toucher séparées d'au plus cet écart sont « presque aussi bonnes » (choix au hasard).</summary>
        public const int NearlyEqualHitChance = 5;

        /// <summary>Deux scores d'avancée séparés d'au plus cet écart (mètres) sont « presque aussi bons ».</summary>
        public const float NearlyEqualAdvanceScore = 0.5f;

        /// <summary>
        /// En avançant, une case sans couverture compte comme si elle était plus loin de cette distance (mètres) :
        /// le garde préfère une case couverte, sauf si une case à découvert le rapproche nettement plus.
        /// </summary>
        public const float UncoveredAdvancePenalty = 3f;

        /// <summary>Une avancée doit rapprocher le garde du soldat le plus proche d'au moins cette distance (mètres).</summary>
        public const float MinAdvanceProgress = 1f;

        private enum Mode
        {
            Cover,
            CoverFallback,
            Advance
        }

        /// <summary>
        /// Prochaine action du garde, d'après sa situation sur sa case actuelle.
        /// - Plus de point d'action : fin du tour.
        /// - Aucun soldat en vue : avancer, sauf s'il vient de se cacher (il reste caché ce tour-ci).
        /// - À couvert, ou recherche de couverture déjà faite ce tour : tirer.
        /// - Sinon : se mettre à couvert.
        /// </summary>
        public static EnemyActionKind DecideNextAction(int actionPoints, int visibleSoldiers, int uncoveredThreatsHere, bool coverAlreadySought)
        {
            if (actionPoints <= 0)
            {
                return EnemyActionKind.EndTurn;
            }
            if (visibleSoldiers <= 0)
            {
                return coverAlreadySought ? EnemyActionKind.EndTurn : EnemyActionKind.Advance;
            }
            if (uncoveredThreatsHere <= 0 || coverAlreadySought)
            {
                return EnemyActionKind.Shoot;
            }
            return EnemyActionKind.SeekCover;
        }

        /// <summary>
        /// Choisit la case où se mettre à couvert. Retourne son indice, ou -1 s'il vaut mieux rester sur place et tirer.
        /// Dans l'ordre :
        /// 1. une case couverte de la zone bleue (puis il tire avec son second point) ;
        /// 2. sinon, avec 2 points, une case couverte de la zone jaune (sprint, pas de tir) ;
        /// 3. sinon, une case de la zone bleue qui protège de plus de soldats que la case actuelle ;
        /// 4. sinon, -1 : il reste sur place et tire.
        /// Entre cases couvertes : d'où il peut tirer, puis couverture totale, puis meilleure chance de toucher.
        /// </summary>
        public static int ChooseCoverCell(IReadOnlyList<CellOption> options, int actionPoints, int currentUncoveredThreats, IRandomSource random)
        {
            int choice = ChooseCoveredCell(options, 1, random);
            if (choice >= 0)
            {
                return choice;
            }
            if (actionPoints >= 2)
            {
                choice = ChooseCoveredCell(options, 2, random);
                if (choice >= 0)
                {
                    return choice;
                }
            }
            return ChooseBetterProtectedCell(options, currentUncoveredThreats, random);
        }

        /// <summary>
        /// Étapes 1 et 2 de ChooseCoverCell : meilleure case couverte parmi celles qui coûtent actionCost points
        /// (1 = zone bleue, 2 = zone jaune). Retourne -1 s'il n'y en a pas.
        /// Séparée pour que la zone jaune ne soit évaluée que si la zone bleue n'offre aucune couverture.
        /// </summary>
        public static int ChooseCoveredCell(IReadOnlyList<CellOption> options, int actionCost, IRandomSource random)
        {
            return Choose(options, Mode.Cover, actionCost, 0, 0f, random);
        }

        /// <summary>
        /// Étape 3 de ChooseCoverCell : case de la zone bleue exposée à moins de soldats que la case actuelle.
        /// Retourne -1 s'il n'y en a pas (le garde reste et tire).
        /// </summary>
        public static int ChooseBetterProtectedCell(IReadOnlyList<CellOption> options, int currentUncoveredThreats, IRandomSource random)
        {
            return Choose(options, Mode.CoverFallback, 1, currentUncoveredThreats, 0f, random);
        }

        /// <summary>
        /// Choisit la case où avancer (zone bleue) quand aucun soldat n'est en vue : la plus proche du soldat
        /// le plus proche, en préférant les cases couvertes (voir UncoveredAdvancePenalty).
        /// Retourne -1 si aucune case ne le rapproche d'au moins MinAdvanceProgress.
        /// </summary>
        public static int ChooseAdvanceCell(IReadOnlyList<CellOption> options, float currentDistanceToNearestSoldier, IRandomSource random)
        {
            return Choose(options, Mode.Advance, 1, 0, currentDistanceToNearestSoldier, random);
        }

        /// <summary>
        /// Choisit la cible : la meilleure chance de toucher ; à égalité, celle qui a le moins de points de vie ;
        /// à égalité parfaite, la première de la liste. Retourne l'indice, ou -1 si la liste est vide.
        /// </summary>
        public static int ChooseTarget(IReadOnlyList<TargetOption> options)
        {
            int best = -1;
            for (int i = 0; i < options.Count; i++)
            {
                if (best < 0 || IsBetterTarget(options[i], options[best]))
                {
                    best = i;
                }
            }
            return best;
        }

        private static bool IsBetterTarget(TargetOption candidate, TargetOption current)
        {
            if (candidate.HitChance != current.HitChance)
            {
                return candidate.HitChance > current.HitChance;
            }
            return candidate.CurrentHealth < current.CurrentHealth;
        }

        // ------------------------------------------------------------------
        // Choix d'une case : la meilleure selon le mode, puis un peu de hasard entre les presque aussi bonnes.
        // ------------------------------------------------------------------

        private static int Choose(IReadOnlyList<CellOption> options, Mode mode, int actionCost,
            int currentUncoveredThreats, float currentDistance, IRandomSource random)
        {
            int best = -1;
            for (int i = 0; i < options.Count; i++)
            {
                if (!Matches(options[i], mode, actionCost, currentUncoveredThreats, currentDistance))
                {
                    continue;
                }
                if (best < 0 || IsBetterCell(options[i], options[best], mode))
                {
                    best = i;
                }
            }

            if (best < 0 || random == null)
            {
                return best;
            }

            // Tirage équitable parmi les cases presque aussi bonnes que la meilleure (la meilleure comprise).
            int chosen = best;
            int candidates = 0;
            float bestScore = FinalScore(options[best], mode);
            float tolerance = mode == Mode.Advance ? NearlyEqualAdvanceScore : NearlyEqualHitChance;
            for (int i = 0; i < options.Count; i++)
            {
                if (!Matches(options[i], mode, actionCost, currentUncoveredThreats, currentDistance)
                    || CompareStrictKeys(options[i], options[best], mode) != 0
                    || bestScore - FinalScore(options[i], mode) > tolerance)
                {
                    continue;
                }

                candidates++;
                if (random.Range(0, candidates) == 0)
                {
                    chosen = i;
                }
            }
            return chosen;
        }

        private static bool Matches(CellOption option, Mode mode, int actionCost, int currentUncoveredThreats, float currentDistance)
        {
            if (option.ActionCost != actionCost)
            {
                return false;
            }

            switch (mode)
            {
                case Mode.Cover:
                    return option.IsCovered;
                case Mode.CoverFallback:
                    return option.UncoveredThreats < currentUncoveredThreats;
                default:
                    return option.DistanceToNearestSoldier <= currentDistance - MinAdvanceProgress;
            }
        }

        private static bool IsBetterCell(CellOption candidate, CellOption current, Mode mode)
        {
            int strict = CompareStrictKeys(candidate, current, mode);
            if (strict != 0)
            {
                return strict > 0;
            }
            return FinalScore(candidate, mode) > FinalScore(current, mode);
        }

        /// <summary>Critères stricts, dans l'ordre (positif si candidate est meilleure). Le dernier critère est FinalScore.</summary>
        private static int CompareStrictKeys(CellOption candidate, CellOption current, Mode mode)
        {
            if (mode == Mode.Advance)
            {
                return 0;
            }

            if (mode == Mode.CoverFallback && candidate.UncoveredThreats != current.UncoveredThreats)
            {
                return candidate.UncoveredThreats < current.UncoveredThreats ? 1 : -1;
            }
            if (candidate.CanShoot != current.CanShoot)
            {
                return candidate.CanShoot ? 1 : -1;
            }
            if (candidate.FullCoverAgainstAll != current.FullCoverAgainstAll)
            {
                return candidate.FullCoverAgainstAll ? 1 : -1;
            }
            return 0;
        }

        /// <summary>Dernier critère (plus grand = meilleur) : chance de toucher, ou proximité pour l'avancée.</summary>
        private static float FinalScore(CellOption option, Mode mode)
        {
            if (mode != Mode.Advance)
            {
                return option.BestHitChance;
            }

            float score = option.DistanceToNearestSoldier;
            if (!option.CoveredTowardNearestSoldier)
            {
                score += UncoveredAdvancePenalty;
            }
            if (option.UncoveredThreats > 0)
            {
                score += UncoveredAdvancePenalty;
            }
            return -score;
        }
    }
}
