using System.Collections.Generic;
using UnityEngine;

namespace Submarine.World.Editor
{
    /// <summary>
    /// Un prefab del interior de las bases: sus piezas, sus colisiones y el sitio que puede ocupar. En metros y desde el
    /// centro del suelo de la celda, con la pared en −Z. <see cref="InteriorKitBuilder"/> lo monta.
    /// </summary>
    public sealed class InteriorKit
    {
        public readonly List<Piece> Pieces = new List<Piece>();
        public readonly List<Box> Boxes = new List<Box>();

        /// <summary>Colisiones que no salen de una pieza.</summary>
        public readonly List<Bounds> Solids = new List<Bounds>();

        public InteriorKit(string name, Bounds zone, int maxTriangles)
        {
            Name = name;
            Zone = zone;
            MaxTriangles = maxTriangles;
        }

        public string Name { get; }
        public Bounds Zone { get; }
        public int MaxTriangles { get; }

        /// <summary>Las ventanas van sin cristal: fuera ya hay agua.</summary>
        public bool HasGlass { get; set; } = true;

        /// <summary>Lleva encima el cartel de «Salida».</summary>
        public bool HasSign { get; set; }

        public struct Piece
        {
            public string Name;
            public Vector3 Position;

            /// <summary>Hacia dónde mira el frente: 0, a +Z; 90, a +X.</summary>
            public float Yaw;

            /// <summary>Para tumbarla, antes del giro. Con <see cref="Roll"/> 90, un ducto sube.</summary>
            public float Pitch, Roll;

            /// <summary>Ancho, alto y fondo.</summary>
            public Vector3 Scale;

            /// <summary>Las piezas con el mismo número chocan con una sola caja. Con 0, no chocan.</summary>
            public int Block;
        }

        /// <summary>Una caja lisa de un material del proyecto.</summary>
        public struct Box
        {
            public string Material;
            public Vector3 Center, Size;
            public float Roll;
        }

        public void Add(string name, float x, float h, float z, float yaw = 0f, int block = 0, float pitch = 0f, float roll = 0f,
            Vector3? scale = null)
        {
            Pieces.Add(new Piece
            {
                Name = name, Position = new Vector3(x, h, z), Yaw = yaw, Block = block, Pitch = pitch, Roll = roll, Scale = scale ?? Vector3.one
            });
        }

        /// <summary>Con la espalda en la pared.</summary>
        public void AddOnWall(string name, float x, float h = 0f, int block = 0, Vector3? scale = null)
        {
            Add(name, x, h, -InteriorKitPlan.Inner, 0f, block, scale: scale);
        }

        public void AddBox(string material, Vector3 center, Vector3 size, float roll = 0f)
        {
            Boxes.Add(new Box { Material = material, Center = center, Size = size, Roll = roll });
        }
    }
}
