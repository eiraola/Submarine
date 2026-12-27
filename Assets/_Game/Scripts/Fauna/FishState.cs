namespace Submarine.Fauna
{
    /// <summary>Cómo se ve un pez, no qué nodo ejecuta. Solo hace falta otro valor para una animación o un sonido nuevos.</summary>
    // Los assets y la red guardan el número: no se cambian.
    public enum FishState : byte
    {
        Swim = 0,

        /// <summary>Nada con prisa.</summary>
        Rush = 1,

        /// <summary>Quieto y encarado a su objetivo, con coletazos rápidos y sonido.</summary>
        Warning = 4,
        Charge = 5
    }
}
