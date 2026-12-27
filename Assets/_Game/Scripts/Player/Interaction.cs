namespace Submarine.Player
{
    /// <summary>Qué hace la tecla E en este momento, o por qué no hace nada.</summary>
    public enum Interaction
    {
        None,
        Board,
        Disembark,
        NoSpace,
        ExitToWater,
        EnterFromWater,
        EnterBase,
        LeaveBase,
        ClimbLadder,
        DescendLadder,
        Sit,
        SeatTaken,
        StandUp,
        PickUp,
        Deposit,

        /// <summary>El baúl, sin ruedas ni tesoro que guardar.</summary>
        TrunkInfo,
        OpenStore,

        /// <summary>El mostrador, con una inmersión en curso.</summary>
        StoreClosed,
        SitAtRadar,
        CarryBody,

        /// <summary>Apunta a un cuerpo y ya lleva otro.</summary>
        AlreadyCarrying,
        PutDownBody,

        /// <summary>Un cuerpo del suelo de la cabina.</summary>
        Revive,

        /// <summary>Igual, pero su dueño está desconectado.</summary>
        BodyOffline,
        DefibrillatorInUse,
        TakeTool,

        /// <summary>Apunta a una herramienta de su hueco y ya lleva otra.</summary>
        SwapTool,

        /// <summary>El hueco de la que lleva.</summary>
        ReturnTool,

        /// <summary>El hueco de la que lleva otro.</summary>
        ToolTaken
    }
}
