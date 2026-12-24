namespace DoorToHeaven.Grid
{
    /// <summary>
    /// Ce qui sépare une case de sa voisine (étape 40b : murs fins entre les cases, comme dans XCOM).
    /// </summary>
    public enum EdgeKind
    {
        /// <summary>Rien : passage libre.</summary>
        None = 0,

        /// <summary>Mur plein (maison, temple, palissade, toile de tente) : bloque le passage et la vue.</summary>
        Wall = 1,

        /// <summary>Muret, sacs de sable, parapet de toit : bloque le passage, couverture partielle, on voit et tire par-dessus.</summary>
        LowWall = 2,

        /// <summary>Fenêtre : bloque le passage, mais on voit et tire au travers.</summary>
        Window = 3,

        /// <summary>Porte fermée : on la franchit (elle s'ouvre toute seule), elle cache l'intérieur tant qu'elle est fermée.</summary>
        Door = 4
    }

    /// <summary>Contrat « porte de la grille » : la grille peut l'ouvrir sans dépendre du code du décor.</summary>
    public interface IGridDoor
    {
        bool IsOpen { get; }

        /// <summary>Ouvre la porte (sans effet si elle l'est déjà) : elle ne cache plus rien.</summary>
        void Open();
    }

    /// <summary>
    /// Un côté d'une case : ce qui la sépare de la voisine dans cette direction, et la couverture que cela offre
    /// à un personnage placé dans la case.
    /// </summary>
    public readonly struct CellEdge
    {
        public static readonly CellEdge Open = new CellEdge(EdgeKind.None, CoverLevel.None, null);

        public EdgeKind Kind { get; }
        public CoverLevel Cover { get; }

        /// <summary>La porte (seulement si Kind vaut Door).</summary>
        public IGridDoor Door { get; }

        public CellEdge(EdgeKind kind, CoverLevel cover, IGridDoor door = null)
        {
            Kind = kind;
            Cover = kind == EdgeKind.None ? CoverLevel.None : cover;
            Door = kind == EdgeKind.Door ? door : null;
        }

        /// <summary>Vrai si on ne peut pas passer par ce côté (mur, muret, fenêtre). Une porte se franchit.</summary>
        public bool BlocksMovement => Kind == EdgeKind.Wall || Kind == EdgeKind.LowWall || Kind == EdgeKind.Window;

        /// <summary>
        /// Degré de fermeture d'une sorte de côté (mur 4, porte 3, fenêtre 2, muret 1, rien 0) : quand deux objets
        /// se partagent un même passage, le plus fermé compte.
        /// </summary>
        public static int GetClosureRank(EdgeKind kind)
        {
            switch (kind)
            {
                case EdgeKind.Wall: return 4;
                case EdgeKind.Door: return 3;
                case EdgeKind.Window: return 2;
                case EdgeKind.LowWall: return 1;
                default: return 0;
            }
        }

        /// <summary>Couverture par défaut de chaque sorte de côté (GameDesign, étape 40b).</summary>
        public static CoverLevel GetDefaultCover(EdgeKind kind)
        {
            switch (kind)
            {
                case EdgeKind.Wall:
                case EdgeKind.Door:
                    return CoverLevel.Full;
                case EdgeKind.LowWall:
                case EdgeKind.Window:
                    return CoverLevel.Partial;
                default:
                    return CoverLevel.None;
            }
        }
    }
}
