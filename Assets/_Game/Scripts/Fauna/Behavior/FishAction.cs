using System;

namespace Submarine.Fauna
{
    public enum FishStatus
    {
        Running,

        /// <summary>Pasa a la acción siguiente de la rama.</summary>
        Done,

        /// <summary>Abandona la rama.</summary>
        Failed
    }

    /// <summary>
    /// Nodo que mueve al pez. Cada pez tiene su copia: guarda su estado en campos privados sin serializar y lo inicia en <see cref="Begin"/>.
    /// </summary>
    [Serializable]
    public abstract class FishAction
    {
        /// <summary>Si una rama urgente puede cortarla.</summary>
        public virtual bool CanBeCut => true;

        public virtual void Begin(FishContext fish) { }

        /// <summary>Cada 0,1 s y en cuanto acaba un tramo. También justo después de <see cref="Begin"/>.</summary>
        public abstract FishStatus Tick(FishContext fish);
    }
}
