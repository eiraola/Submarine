namespace Submarine.Player
{
    /// <summary>Por qué no se ha podido hacer algo, o que se ha guardado un tesoro. Solo para quien lo intenta.</summary>
    public enum ActionNotice
    {
        NoSlots,
        TooHeavy,
        AlreadyTaken,
        OxygenFull,
        TrunkFull,

        /// <summary>El tesoro sigue encima: no cabe entero en el baúl.</summary>
        TreasureNeedsRoom,
        TreasureStored,
        OnlyCargo,
        ExitBlocked
    }
}
