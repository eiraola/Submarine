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
        ExitBlocked,

        /// <summary>El traje, con una inmersión en curso.</summary>
        SuitsClosed,

        /// <summary>La comida, fuera del agua.</summary>
        EatInWater,

        /// <summary>El efecto que ya tiene dura más que el de este plato.</summary>
        LongerEffect,

        /// <summary>El cebo, fuera del agua o dentro de una base.</summary>
        BaitInWater,

        /// <summary>El arpón, sin sitio en el inventario para lo que pesque.</summary>
        NoRoomForTuna
    }
}
