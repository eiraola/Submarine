using System;

namespace Submarine.Fauna
{
    /// <summary>
    /// Nodo que decide si una rama puede empezar. Cada pez tiene su copia: puede guardar estado en campos privados sin serializar, y lo borra en <see cref="Reset"/>.
    /// </summary>
    [Serializable]
    public abstract class FishCondition
    {
        /// <summary>La copia pasa a otro pez. Solo hace falta si guarda algo, como un tiempo.</summary>
        public virtual void Reset() { }

        public abstract bool IsMet(FishContext fish);
    }
}
