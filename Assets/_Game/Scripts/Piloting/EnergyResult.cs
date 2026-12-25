namespace Submarine.Piloting
{
    /// <summary>Respuesta al pedir una unidad más o una menos.</summary>
    public enum EnergyResult : byte
    {
        Done,
        AtMaximum,
        NoFreeEnergy,
        AtZero
    }
}
