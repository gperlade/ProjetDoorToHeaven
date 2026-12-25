namespace DoorToHeaven.Audio
{
    /// <summary>
    /// Tous les sons du jeu (étape 54). Le code demande un son par son nom ; le fichier joué, son volume et ses variantes sont
    /// réglés dans le catalogue (SoundCatalog). Les nombres sont enregistrés dans le catalogue : ne pas les changer.
    /// </summary>
    public enum SoundId
    {
        None = 0,

        // Interface
        UiClick = 1,
        UiRefused = 2,
        News = 3,
        ProjectDone = 4,

        // Porte des étoiles
        GateTurn = 10,
        ChevronLock = 11,
        Vortex = 12,
        GateOpen = 13,

        // Armes
        RifleShot = 20,
        AssaultRifleShot = 21,
        SidearmShot = 22,
        StaffShot = 23,
        ZatShot = 24,
        KullShot = 25,

        // Impacts
        BulletHit = 30,
        BulletMiss = 31,
        EnergyHit = 32,
        ShieldHit = 33,
        ArmorHit = 34,

        // Grenades et décor
        GrenadeThrow = 40,
        Explosion = 41,
        StunExplosion = 42,
        CoverDestroyed = 43,
        DoorOpen = 44,
        TransportRings = 45,

        // Personnages
        MeleeHit = 50,
        Reload = 51,
        Overwatch = 52,
        Hunker = 53,
        Heal = 54,
        Skill = 55,
        Interact = 56,
        BodyFall = 57,

        // Pas, selon le sol
        FootstepEarth = 60,
        FootstepSand = 61,
        FootstepSnow = 62,
        FootstepStone = 63,
        FootstepMud = 64,

        // Déroulement de la mission
        PlayerTurn = 70,
        EnemyTurn = 71,
        Alert = 72,
        Reinforcements = 73,
        Victory = 74,
        Defeat = 75,

        // Ambiances (en boucle)
        AmbienceMenu = 90,
        AmbienceBase = 91,
        AmbienceForest = 92,
        AmbienceWind = 93,
        AmbienceColdWind = 94,
        AmbienceNight = 95,
        AmbienceSwamp = 96,
        AmbienceVolcano = 97
    }

    /// <summary>Famille d'un son : chacune a son volume dans le menu des options.</summary>
    public enum SoundChannel
    {
        Effects = 0,
        Interface = 1,
        Ambience = 2
    }
}
