using System;
using Unity.Netcode;

namespace Submarine.Piloting
{
    /// <summary>Lo que hay en un sitio de avería. El valor por defecto es «sitio libre».</summary>
    public struct Fault : INetworkSerializeByMemcpy, IEquatable<Fault>
    {
        public const int MaxLevel = 3;

        // Sumar muchas partes pequeñas no da exactamente 1.
        const float Tolerance = 0.0001f;

        /// <summary>De 1 a <see cref="MaxLevel"/>, con el que se abrió. 0 si el sitio está libre.</summary>
        public byte Level;

        /// <summary>El paso pendiente.</summary>
        public FaultStep Step;

        /// <summary>Del paso pendiente, de 0 a 1.</summary>
        public float Progress;

        public bool IsOpen => Level > 0;

        /// <summary>Recién abierta: tiene tantos pasos como su nivel, y el último siempre es la brecha.</summary>
        public static Fault Create(int level)
        {
            return new Fault { Level = (byte)level, Step = (FaultStep)(MaxLevel - level) };
        }

        /// <summary>Como queda al avanzar el paso pendiente. Al completarlo empieza el siguiente, a cero, y tras el último el sitio queda libre.</summary>
        /// <param name="share">Parte del paso, de 0 a 1.</param>
        public Fault Advanced(float share)
        {
            var next = this;
            next.Progress += share;
            if (next.Progress < 1f - Tolerance)
            {
                return next;
            }

            return Step == FaultStep.Leak ? default : new Fault { Level = Level, Step = Step + 1 };
        }

        // Todos los campos y exactos: Netcode no envía un cambio si el valor nuevo es igual.
        public bool Equals(Fault other) => Level == other.Level && Step == other.Step && Progress == other.Progress;
    }
}
