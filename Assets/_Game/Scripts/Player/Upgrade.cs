namespace Submarine.Player
{
    /// <summary>Todo lo que se compra. Las estaciones van en el orden de <see cref="Piloting.Station"/>.</summary>
    public enum Upgrade : byte
    {
        Depth,
        Speed,
        SuitStation,
        Kitchen,
        Periscope,

        /// <summary>La primera línea del traje: de aquí al final, todas. Indexan <see cref="SuitLevels"/>.</summary>
        Cargo,
        Oxygen,
        Fins,
        Armor,
        HarpoonWait,
        HarpoonSpeed
    }
}
