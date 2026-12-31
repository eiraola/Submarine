using System;
using Submarine.Piloting;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace Submarine.Player
{
    /// <summary>El cuerpo de un muerto, tal como viaja por la red.</summary>
    public struct BodyEntry : INetworkSerializeByMemcpy, IEquatable<BodyEntry>
    {
        // Metros. El modelo está tendido por encima de su raíz.
        const float CenterHeight = 0.8f;

        /// <summary>Desde 1. No se repite en la sesión: quien lo coge lo guarda y nunca acierta a otro cuerpo.</summary>
        public ushort Id;
        public FixedString64Bytes Name;

        /// <summary>Cliente del muerto. <see cref="Seat.Nobody"/> si está desconectado.</summary>
        public ulong OwnerId;

        /// <summary><see cref="Seat.Nobody"/> si no lo lleva nadie.</summary>
        public ulong CarrierId;

        /// <summary>La raíz del modelo. En la copia de la cabina si está en su suelo. Sin valor mientras lo llevan.</summary>
        public Vector3 Position;
        public Quaternion Rotation;

        /// <summary>Reloj de red. Infinito si ya está rescatado.</summary>
        public double Deadline;

        public bool IsCarried => CarrierId != Seat.Nobody;

        /// <summary>En el mar, en una base o en el muelle, sin nadie que lo lleve.</summary>
        public bool IsOutside => !IsCarried && !Vessel.IsInCabin(Position);

        /// <summary>Ha llegado a bordo: ya no caduca.</summary>
        public bool IsRescued => double.IsPositiveInfinity(Deadline);

        /// <summary>A donde se apunta.</summary>
        public Vector3 Center => Position + Vector3.up * CenterHeight;

        // Todos los campos y exactos: Netcode no envía un cambio si el valor nuevo es igual.
        public bool Equals(BodyEntry other)
        {
            return Id == other.Id
                && Name.Equals(other.Name)
                && OwnerId == other.OwnerId
                && CarrierId == other.CarrierId
                && Position.Equals(other.Position)
                && Rotation.Equals(other.Rotation)
                && Deadline.Equals(other.Deadline);
        }
    }
}
