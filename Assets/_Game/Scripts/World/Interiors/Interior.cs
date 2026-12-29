using System.Collections.Generic;
using Submarine.Loot;
using UnityEngine;

namespace Submarine.World
{
    /// <summary>Un interior en su sitio, lejos del mapa. Su origen es el suelo de la entrada, y la salida queda en −Z.</summary>
    public sealed class Interior
    {
        // Metros. Las piezas van por dentro de la celda, con el centro de su suelo como origen.
        public const float CellSize = 6f;
        public const float WallThickness = 0.15f;

        /// <summary>De un suelo al del piso siguiente, con el grosor del techo y del suelo.</summary>
        public const float CellHeight = 3.35f;

        /// <summary>Del suelo al techo.</summary>
        public const float RoomHeight = 3f;

        public const float DoorWidth = 1.5f;
        public const float DoorTop = 2.4f;

        /// <summary>Lado del hueco entre pisos.</summary>
        public const float ShaftSize = 3f;

        /// <summary>Del suelo al centro de una puerta, dentro y fuera.</summary>
        public const float DoorHeight = 1.45f;

        /// <summary>De la cara de un panel a la de enfrente.</summary>
        public const float InnerSize = CellSize - 2f * WallThickness;

        const int Task = 202;
        const float PositionX = 1500f;
        const float Spacing = 450f;

        // El del centro. Con cinco bases, de −900 a 900 m.
        const int MiddleIndex = 2;

        // Del centro de la celda a cada punto de botín: el anillo que los muebles dejan libre, fuera del hueco del suelo.
        const float LootOffset = 1.65f;

        static readonly Vector3[] LootOffsets = CreateLootOffsets();

        readonly Vector3 origin;
        readonly Quaternion rotation;

        /// <param name="index">Su puesto entre las bases con interior.</param>
        public Interior(InteriorMap map, Transform outsideDoor, int index)
        {
            Map = map;
            OutsideDoor = outsideDoor;

            // Media vuelta: quien entra mirando la puerta aparece mirando al interior.
            rotation = Quaternion.LookRotation(-outsideDoor.forward);
            origin = new Vector3(PositionX, outsideDoor.position.y - DoorHeight, (index - MiddleIndex) * Spacing);
        }

        public InteriorMap Map { get; }

        /// <summary>El centro de la puerta de la base, con el frente hacia el agua.</summary>
        public Transform OutsideDoor { get; }

        /// <summary>El centro de la puerta de salida, con el frente hacia la entrada.</summary>
        public Pose InsideDoor => new Pose(ToWorld(new Vector3(0f, DoorHeight, -InnerSize / 2f)), rotation);

        public Pose Pose => new Pose(origin, rotation);

        /// <summary>Puesto del interior que hay en una posición de dentro.</summary>
        public static int FindIndex(Vector3 position) => Mathf.RoundToInt(position.z / Spacing) + MiddleIndex;

        /// <summary>Un mapa por lugar, por capas y en el orden de su tabla. Null donde no hay interior.</summary>
        public static InteriorMap[] CreateMaps(WorldPlan plan)
        {
            var maps = new List<InteriorMap>();
            var index = 0;
            foreach (var layer in plan.Layers)
            {
                foreach (var type in layer.Settings.Places)
                {
                    maps.Add(type.HasInterior ? CreateMap(plan.NoiseSeed, type, index++) : null);
                }
            }

            return maps.ToArray();
        }

        /// <param name="index">Su puesto entre las bases con interior.</param>
        public static InteriorMap CreateMap(int noiseSeed, WorldPlaceSettings type, int index)
        {
            var cogs = type.Loot[LootSettings.Cog];
            var amount = new WorldRandom(WorldRandom.Hash(noiseSeed, Task, index, 1)).Range(cogs.x, cogs.y);
            var map = InteriorGenerator.Create(WorldRandom.Hash(noiseSeed, Task, index), type.Interior, amount);
            map.HasTreasure = type.Loot.Count > LootSettings.Treasure;

            // Sorteo aparte: ni el mapa ni el botín cambian.
            map.Decor = InteriorDecor.Create(WorldRandom.Hash(noiseSeed, Task, index, 2), map);
            return map;
        }

        /// <summary>El centro del suelo de una celda, desde el origen del interior.</summary>
        public Vector3 GetFloor(InteriorCell cell)
        {
            var offset = cell - Map.Rooms[0].Cells[0];
            return new Vector3(offset.X * CellSize, offset.Floor * CellHeight, offset.Z * CellSize);
        }

        public Vector3 ToWorld(Vector3 local) => origin + rotation * local;

        /// <summary>En el suelo, los sitios de una sala en los que cabe un objeto.</summary>
        public List<Vector3> ListLootPoints(InteriorRoom room)
        {
            var points = new List<Vector3>();
            foreach (var cell in room.Cells)
            {
                foreach (var offset in LootOffsets)
                {
                    points.Add(ToWorld(GetFloor(cell) + offset));
                }
            }

            return points;
        }

        /// <summary>
        /// Añade a una comprobación el mapa, el vestido, que también choca, la puerta del prefab y las medidas.
        /// Sin pasar por el giro, para que salga la misma en todos los equipos.
        /// </summary>
        public static int AddToCheck(int check, InteriorMap map, Place prefab)
        {
            foreach (var room in map.Rooms)
            {
                check = WorldRandom.Hash(check, room.Cells.Length, room.Loot);
                foreach (var cell in room.Cells)
                {
                    check = AddCell(check, cell);
                }
            }

            foreach (var door in map.Doors)
            {
                check = AddCell(AddCell(check, door.CellA), door.CellB);
            }

            foreach (var decor in map.Decor)
            {
                check = WorldRandom.Hash(check, (int)decor.Kind, decor.Stage, decor.Variant);
                foreach (var prop in decor.Props)
                {
                    check = AddCell(WorldRandom.Hash(check, (int)prop.Part, prop.Turn, prop.Variant), prop.Cell);
                }
            }

            check = AddVector(check, prefab.transform.InverseTransformPoint(prefab.Door.position));
            check = AddVector(check, prefab.transform.InverseTransformDirection(prefab.Door.forward));
            foreach (var offset in LootOffsets)
            {
                check = AddVector(check, offset);
            }

            check = AddVector(check, new Vector3(CellSize, CellHeight, RoomHeight));
            check = AddVector(check, new Vector3(DoorWidth, DoorTop, ShaftSize));
            return AddVector(check, new Vector3(PositionX, DoorHeight, Spacing));
        }

        static int AddCell(int check, InteriorCell cell) => WorldRandom.Hash(check, cell.X, cell.Z, cell.Floor);

        static int AddVector(int check, Vector3 value) =>
            WorldRandom.Hash(check, WorldRandom.Round(value.x), WorldRandom.Round(value.y), WorldRandom.Round(value.z));

        // En las esquinas y a los lados.
        static Vector3[] CreateLootOffsets()
        {
            var offsets = new List<Vector3>();
            for (var x = -1; x <= 1; x++)
            {
                for (var z = -1; z <= 1; z++)
                {
                    if (x != 0 || z != 0)
                    {
                        offsets.Add(new Vector3(x, 0f, z) * LootOffset);
                    }
                }
            }

            return offsets.ToArray();
        }
    }
}
