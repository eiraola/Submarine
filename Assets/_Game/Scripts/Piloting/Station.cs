namespace Submarine.Piloting
{
    /// <summary>Lo que se compra para una sala. El orden es el de <see cref="VesselSettings.StationPrices"/> y el de los bits guardados.</summary>
    public enum Station : byte
    {
        Suits,
        Kitchen,
        Periscope
    }
}
