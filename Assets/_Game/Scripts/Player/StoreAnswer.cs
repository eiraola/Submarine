namespace Submarine.Player
{
    /// <summary>Resultado de una venta o una compra. Solo para quien la pidió.</summary>
    public enum StoreAnswer : byte
    {
        Done,
        TrunkEmpty,
        AlreadyBought,

        /// <summary>Otro ha gastado antes.</summary>
        NoMoney,
        Closed
    }
}
