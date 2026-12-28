namespace StardustFalls.Controls
{
    /// <summary>
    /// Toutes les actions du jeu. Le reste du code parle d'actions, jamais de touches :
    /// c'est InputService qui sait quelle touche déclenche quoi.
    /// Pour ajouter une action : l'ajouter ici, puis la déclarer dans InputService.BuildActions.
    /// </summary>
    public enum GameAction
    {
        // Déplacement
        MoveForward, MoveBack, MoveLeft, MoveRight, Jump, Sprint,

        // Construction
        BreakBlock, PlaceBlock, CycleShape,

        // Interaction et objets
        Interact, Inventory, HotbarPrevious, HotbarNext,
        Hotbar1, Hotbar2, Hotbar3, Hotbar4, Hotbar5, Hotbar6, Hotbar7, Hotbar8, Hotbar9,

        // Caméra
        ToggleView,

        // Carte
        Map, MapZoom,

        // Système
        Pause, QuickSave, QuickBackup, BackupMenu,

        // Affichage
        ToggleOcclusion, ToggleEdge, ToggleBevel,

        // Navigation dans les menus (non modifiable)
        UiUp, UiDown, UiConfirm,

        Count // nombre d'actions, ne pas utiliser comme action
    }
}
