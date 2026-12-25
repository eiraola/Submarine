namespace Submarine.Player
{
    public enum LifeState : byte
    {
        Alive,
        Dead,

        /// <summary>Ha entrado a mitad de una inmersión. No cuenta como vivo.</summary>
        Waiting
    }
}
