using System.Collections.Generic;
using DoorToHeaven.Combat;
using DoorToHeaven.Grid;

namespace DoorToHeaven.AI
{
    /// <summary>Une cible possible pour un garde, réduite à ce qui compte pour la décision.</summary>
    public readonly struct TargetOption
    {
        public TargetOption(int hitChance, int currentHealth, int currentArmor = 0, bool canBeFinished = false, bool isWantedAlive = false)
        {
            IsWantedAlive = isWantedAlive;
            HitChance = hitChance;
            CurrentHealth = currentHealth;
            CurrentArmor = currentArmor;
            CanBeFinished = canBeFinished;
        }

        /// <summary>Vrai pour un prisonnier libéré, que l'ennemi veut reprendre vivant : visé seulement s'il n'y a personne d'autre (étape 76).</summary>
        public bool IsWantedAlive { get; }

        /// <summary>Vrai si un tir réussi neutraliserait la cible (zat'nik'tel sur un soldat assommé, étape 38).</summary>
        public bool CanBeFinished { get; }

        /// <summary>Chance de toucher cette cible, en pourcentage.</summary>
        public int HitChance { get; }

        /// <summary>Points de vie restants de la cible.</summary>
        public int CurrentHealth { get; }

        /// <summary>Points d'armure restants de la cible.</summary>
        public int CurrentArmor { get; }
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

    /// <summary>
    /// Seuils utilisés par les choix de cases. Valeurs par défaut : Default ; valeurs du jeu : fichier EnemyBehaviorData.
    /// </summary>
    public readonly struct EnemyDecisionSettings
    {
        public EnemyDecisionSettings(int nearlyEqualHitChance, float nearlyEqualAdvanceScore, float uncoveredAdvancePenalty, float minAdvanceProgress)
        {
            NearlyEqualHitChance = nearlyEqualHitChance;
            NearlyEqualAdvanceScore = nearlyEqualAdvanceScore;
            UncoveredAdvancePenalty = uncoveredAdvancePenalty;
            MinAdvanceProgress = minAdvanceProgress;
        }

        /// <summary>Valeurs validées en 10b : 5 points, 0,5 m, 3 m, 1 m.</summary>
        public static EnemyDecisionSettings Default => new EnemyDecisionSettings(5, 0.5f, 3f, 1f);

        /// <summary>Deux chances de toucher séparées d'au plus cet écart sont « presque aussi bonnes » (choix au hasard).</summary>
        public int NearlyEqualHitChance { get; }

        /// <summary>Deux scores d'avancée séparés d'au plus cet écart (mètres) sont « presque aussi bons ».</summary>
        public float NearlyEqualAdvanceScore { get; }

        /// <summary>
        /// En avançant, une case sans couverture compte comme si elle était plus loin de cette distance (mètres) :
        /// le garde préfère une case couverte, sauf si une case à découvert le rapproche nettement plus.
        /// </summary>
        public float UncoveredAdvancePenalty { get; }

        /// <summary>Une avancée doit rapprocher le garde du soldat le plus proche d'au moins cette distance (mètres).</summary>
        public float MinAdvanceProgress { get; }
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
        Advance,

        /// <summary>Recharger son arme (il voudrait tirer, mais son chargeur est vide).</summary>
        Reload,

        /// <summary>Lancer sa grenade au lieu de tirer (plusieurs soldats touchés, ou un soldat difficile à toucher).</summary>
        ThrowGrenade,

        /// <summary>Frapper au corps à corps un soldat au contact (étape 38).</summary>
        Melee,

        /// <summary>Se mettre en vigilance vers le soldat connu le plus proche (étape 42).</summary>
        Overwatch,

        /// <summary>Se mettre à l'abri : blessé, couvert, sans bon tir (étape 42).</summary>
        Hunker,

        /// <summary>Utiliser une compétence de son type au lieu de tirer (étape 42, EnemySkillController).</summary>
        UseSkill
    }

    /// <summary>Case possible pour la grenade d'un garde (case déjà vérifiée : visible et à portée).</summary>
    public readonly struct GrenadeOption
    {
        public GrenadeOption(GridPosition cell, int soldiersHit, int guardsHit, int bestRifleHitChance)
        {
            Cell = cell;
            SoldiersHit = soldiersHit;
            GuardsHit = guardsHit;
            BestRifleHitChance = bestRifleHitChance;
        }

        public GridPosition Cell { get; }

        /// <summary>Soldats dans la zone d'explosion.</summary>
        public int SoldiersHit { get; }

        /// <summary>Gardes dans la zone d'explosion (le lanceur compris).</summary>
        public int GuardsHit { get; }

        /// <summary>Meilleure chance de toucher au fusil l'un des soldats de la zone (0 s'il n'en voit aucun).</summary>
        public int BestRifleHitChance { get; }
    }

    /// <summary>
    /// Décisions des gardes (logique pure, testée automatiquement). Règles : GameDesign.md,
    /// section « Intelligence artificielle ennemie ». Résumé : d'abord se mettre à couvert, ensuite tirer.
    /// </summary>
    public static class EnemyDecisionMaker
    {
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
        /// Grenade d'un garde (GameDesign, « Arsenal ») : parmi les cases possibles, celle qui touche le plus de soldats,
        /// si elle en touche au moins minSoldiers, ou un seul que le garde ne toucherait au fusil qu'à moins de lowHitChance %.
        /// Jamais une case dont la zone toucherait un garde. À égalité : la plus faible chance au fusil, puis la première.
        /// Retourne l'indice de la case, ou -1 s'il vaut mieux tirer.
        /// </summary>
        public static int ChooseGrenadeTarget(IReadOnlyList<GrenadeOption> options, int minSoldiers, int lowHitChance)
        {
            int best = -1;
            for (int i = 0; i < options.Count; i++)
            {
                GrenadeOption option = options[i];
                bool worthIt = option.SoldiersHit >= minSoldiers
                    || (option.SoldiersHit >= 1 && option.BestRifleHitChance < lowHitChance);
                if (option.GuardsHit > 0 || !worthIt)
                {
                    continue;
                }

                if (best < 0 || option.SoldiersHit > options[best].SoldiersHit
                    || (option.SoldiersHit == options[best].SoldiersHit && option.BestRifleHitChance < options[best].BestRifleHitChance))
                {
                    best = i;
                }
            }
            return best;
        }

        /// <summary>
        /// Suppression (GameDesign, « Classes et compétences », modifié le 2026-12-22) : un personnage sous suppression
        /// ne peut pas se déplacer. Au lieu de se mettre à couvert, le garde reste sur place et tire (avec le malus) ;
        /// au lieu d'avancer, il attend. Les autres actions ne changent pas.
        /// </summary>
        public static EnemyActionKind PreventMoveIfSuppressed(EnemyActionKind action, bool isSuppressed)
        {
            if (!isSuppressed)
            {
                return action;
            }
            if (action == EnemyActionKind.SeekCover)
            {
                return EnemyActionKind.Shoot;
            }
            return action == EnemyActionKind.Advance ? EnemyActionKind.EndTurn : action;
        }

        /// <summary>
        /// Corps à corps (étape 38) : un ennemi armé qui a un soldat au contact frappe plutôt que tirer si le coup
        /// (toujours réussi) fait en moyenne au moins autant de dégâts que le meilleur tir (chance × dégâts moyens).
        /// </summary>
        public static bool PreferMelee(float meleeAverageDamage, int bestShotHitChance, float shotAverageDamage)
        {
            if (meleeAverageDamage <= 0f)
            {
                return false;
            }
            float shotExpected = System.Math.Max(0, bestShotHitChance) / 100f * System.Math.Max(0f, shotAverageDamage);
            return meleeAverageDamage >= shotExpected;
        }

        /// <summary>
        /// Approche d'un ennemi de corps à corps (Unas, étape 38) : parmi les cases libres atteignables, une case au contact
        /// d'un soldat, la moins chère en points (1 avant 2 : il pourra encore frapper) ; à égalité, la première.
        /// Retourne l'indice, ou -1 si aucune case au contact n'est atteignable.
        /// </summary>
        public static int ChooseMeleeApproach(IReadOnlyList<int> costs, IReadOnlyList<bool> adjacentToSoldier, int actionPoints)
        {
            int best = -1;
            for (int i = 0; i < costs.Count; i++)
            {
                if (!adjacentToSoldier[i] || costs[i] <= 0 || costs[i] > actionPoints)
                {
                    continue;
                }
                if (best < 0 || costs[i] < costs[best])
                {
                    best = i;
                }
            }
            return best;
        }

        /// <summary>
        /// Rechargement (GameDesign, « Arsenal ») : un garde qui voudrait tirer ou surveiller avec un chargeur vide recharge à la place.
        /// Les autres actions ne changent pas.
        /// </summary>
        public static EnemyActionKind ReloadIfMagazineEmpty(EnemyActionKind action, bool hasAmmo)
        {
            return (action == EnemyActionKind.Shoot || action == EnemyActionKind.Overwatch) && !hasAmmo ? EnemyActionKind.Reload : action;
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
        public static int ChooseCoverCell(IReadOnlyList<CellOption> options, int actionPoints, int currentUncoveredThreats, IRandomSource random,
            EnemyDecisionSettings? settings = null)
        {
            int choice = ChooseCoveredCell(options, 1, random, settings);
            if (choice >= 0)
            {
                return choice;
            }
            if (actionPoints >= 2)
            {
                choice = ChooseCoveredCell(options, 2, random, settings);
                if (choice >= 0)
                {
                    return choice;
                }
            }
            return ChooseBetterProtectedCell(options, currentUncoveredThreats, random, settings);
        }

        /// <summary>
        /// Étapes 1 et 2 de ChooseCoverCell : meilleure case couverte parmi celles qui coûtent actionCost points
        /// (1 = zone bleue, 2 = zone jaune). Retourne -1 s'il n'y en a pas.
        /// Séparée pour que la zone jaune ne soit évaluée que si la zone bleue n'offre aucune couverture.
        /// </summary>
        public static int ChooseCoveredCell(IReadOnlyList<CellOption> options, int actionCost, IRandomSource random,
            EnemyDecisionSettings? settings = null)
        {
            return Choose(options, Mode.Cover, actionCost, 0, 0f, random, settings ?? EnemyDecisionSettings.Default);
        }

        /// <summary>
        /// Étape 3 de ChooseCoverCell : case de la zone bleue exposée à moins de soldats que la case actuelle.
        /// Retourne -1 s'il n'y en a pas (le garde reste et tire).
        /// </summary>
        public static int ChooseBetterProtectedCell(IReadOnlyList<CellOption> options, int currentUncoveredThreats, IRandomSource random,
            EnemyDecisionSettings? settings = null)
        {
            return Choose(options, Mode.CoverFallback, 1, currentUncoveredThreats, 0f, random, settings ?? EnemyDecisionSettings.Default);
        }

        /// <summary>
        /// Choisit la case où avancer (zone bleue) quand aucun soldat n'est en vue : la plus proche du soldat
        /// le plus proche, en préférant les cases couvertes (voir EnemyDecisionSettings.UncoveredAdvancePenalty).
        /// Retourne -1 si aucune case ne le rapproche d'au moins settings.MinAdvanceProgress. Sans réglages : EnemyDecisionSettings.Default.
        /// </summary>
        public static int ChooseAdvanceCell(IReadOnlyList<CellOption> options, float currentDistanceToNearestSoldier, IRandomSource random,
            EnemyDecisionSettings? settings = null)
        {
            return Choose(options, Mode.Advance, 1, 0, currentDistanceToNearestSoldier, random, settings ?? EnemyDecisionSettings.Default);
        }

        /// <summary>
        /// Déplacement gratuit à l'alerte (GameDesign, « Réaction à l'alerte ») : la case la plus protégée parmi les options
        /// (déjà limitées à la distance permise), dans cet ordre : exposée à découvert au moins de soldats, couverte face au
        /// soldat connu le plus proche, couverture complète face à tous, vue par le moins de soldats. À égalité, la première.
        /// Retourne -1 si aucune case n'est strictement mieux protégée que la case actuelle : le garde reste sur place.
        /// </summary>
        public static int ChooseAlertCoverCell(IReadOnlyList<CellOption> options, CellOption here)
        {
            int best = ChooseBestProtectedCell(options);
            return best >= 0 && CompareProtection(options[best], here) > 0 ? best : -1;
        }

        /// <summary>Indice de la case la mieux protégée de la liste, la première à égalité (-1 : liste vide). Étape 124 : sortir des flammes.</summary>
        public static int ChooseBestProtectedCell(IReadOnlyList<CellOption> options)
        {
            int best = -1;
            for (int i = 0; i < options.Count; i++)
            {
                if (best < 0 || CompareProtection(options[i], options[best]) > 0)
                {
                    best = i;
                }
            }
            return best;
        }

        /// <summary>Positif si la case a est mieux protégée que b, négatif si moins, 0 à égalité.</summary>
        private static int CompareProtection(CellOption a, CellOption b)
        {
            if (a.UncoveredThreats != b.UncoveredThreats)
            {
                return b.UncoveredThreats - a.UncoveredThreats;
            }
            if (a.CoveredTowardNearestSoldier != b.CoveredTowardNearestSoldier)
            {
                return a.CoveredTowardNearestSoldier ? 1 : -1;
            }
            if (a.FullCoverAgainstAll != b.FullCoverAgainstAll)
            {
                return a.FullCoverAgainstAll ? 1 : -1;
            }
            return b.ThreatCount - a.ThreatCount;
        }

        /// <summary>
        /// Choisit la cible : un prisonnier libéré en dernier (étape 76) ; d'abord une cible qu'un tir réussi neutraliserait (zat'nik'tel, étape 38) ; puis la meilleure
        /// chance de toucher ; à égalité, celle qui a le moins d'armure, puis le moins de points de vie ;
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
            if (candidate.IsWantedAlive != current.IsWantedAlive)
            {
                return !candidate.IsWantedAlive;
            }
            if (candidate.CanBeFinished != current.CanBeFinished)
            {
                return candidate.CanBeFinished;
            }
            if (candidate.HitChance != current.HitChance)
            {
                return candidate.HitChance > current.HitChance;
            }
            if (candidate.CurrentArmor != current.CurrentArmor)
            {
                return candidate.CurrentArmor < current.CurrentArmor;
            }
            return candidate.CurrentHealth < current.CurrentHealth;
        }

        // ------------------------------------------------------------------
        // Choix d'une case : la meilleure selon le mode, puis un peu de hasard entre les presque aussi bonnes.
        // ------------------------------------------------------------------

        private static int Choose(IReadOnlyList<CellOption> options, Mode mode, int actionCost,
            int currentUncoveredThreats, float currentDistance, IRandomSource random, EnemyDecisionSettings settings)
        {
            int best = -1;
            for (int i = 0; i < options.Count; i++)
            {
                if (!Matches(options[i], mode, actionCost, currentUncoveredThreats, currentDistance, settings))
                {
                    continue;
                }
                if (best < 0 || IsBetterCell(options[i], options[best], mode, settings))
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
            float bestScore = FinalScore(options[best], mode, settings);
            float tolerance = mode == Mode.Advance ? settings.NearlyEqualAdvanceScore : settings.NearlyEqualHitChance;
            for (int i = 0; i < options.Count; i++)
            {
                if (!Matches(options[i], mode, actionCost, currentUncoveredThreats, currentDistance, settings)
                    || CompareStrictKeys(options[i], options[best], mode) != 0
                    || bestScore - FinalScore(options[i], mode, settings) > tolerance)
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

        private static bool Matches(CellOption option, Mode mode, int actionCost, int currentUncoveredThreats, float currentDistance,
            EnemyDecisionSettings settings)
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
                    return option.DistanceToNearestSoldier <= currentDistance - settings.MinAdvanceProgress;
            }
        }

        private static bool IsBetterCell(CellOption candidate, CellOption current, Mode mode, EnemyDecisionSettings settings)
        {
            int strict = CompareStrictKeys(candidate, current, mode);
            if (strict != 0)
            {
                return strict > 0;
            }
            return FinalScore(candidate, mode, settings) > FinalScore(current, mode, settings);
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
        private static float FinalScore(CellOption option, Mode mode, EnemyDecisionSettings settings)
        {
            if (mode != Mode.Advance)
            {
                return option.BestHitChance;
            }

            float score = option.DistanceToNearestSoldier;
            if (!option.CoveredTowardNearestSoldier)
            {
                score += settings.UncoveredAdvancePenalty;
            }
            if (option.UncoveredThreats > 0)
            {
                score += settings.UncoveredAdvancePenalty;
            }
            return -score;
        }
    }
}
