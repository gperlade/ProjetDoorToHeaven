namespace DoorToHeaven.Core
{
    /// <summary>
    /// Système qui déroule la phase ennemie (l'intelligence artificielle). Le TurnManager lui donne la main
    /// au début de la phase ; il doit appeler TurnManager.CompleteEnemyPhase() quand tous les ennemis ont joué.
    /// </summary>
    public interface IEnemyPhaseRunner
    {
        void BeginEnemyPhase();
    }
}
