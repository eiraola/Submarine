namespace Submarine.Piloting
{
    /// <summary>Sistemas que se reparten la energía, en el orden de <see cref="VesselSettings.EnergySystems"/>.</summary>
    public enum EnergySystem : byte
    {
        Movement,
        Radar,
        Shields
    }
}
