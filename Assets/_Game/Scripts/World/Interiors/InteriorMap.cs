namespace Submarine.World
{
    /// <summary>Las salas y puertas de una base por dentro. La primera sala es la entrada, y su salida da a −Z.</summary>
    public sealed class InteriorMap
    {
        public InteriorMap(InteriorRoom[] rooms, InteriorDoor[] doors, int treasureRoom, int attempt)
        {
            Rooms = rooms;
            Doors = doors;
            TreasureRoom = treasureRoom;
            Attempt = attempt;
        }

        public InteriorRoom[] Rooms { get; }
        public InteriorDoor[] Doors { get; }

        /// <summary>La más lejana. Si hay tesoro lo decide la tabla de botín.</summary>
        public int TreasureRoom { get; }

        /// <summary>Si su tipo de base lleva tesoro. Lo pone <see cref="Interior.CreateMaps"/>.</summary>
        public bool HasTreasure { get; internal set; }

        /// <summary>El vestido de cada sala. Lo pone <see cref="Interior.CreateMap"/>.</summary>
        public RoomDecor[] Decor { get; set; }

        /// <summary>Intentos descartados antes de este.</summary>
        public int Attempt { get; }
    }

    public sealed class InteriorRoom
    {
        public InteriorRoom(InteriorCell[] cells, int distance, int loot)
        {
            Cells = cells;
            Distance = distance;
            Loot = loot;
        }

        public InteriorCell[] Cells { get; }

        /// <summary>Puertas hasta la entrada.</summary>
        public int Distance { get; }

        /// <summary>Ruedas dentadas.</summary>
        public int Loot { get; }
    }

    /// <summary>Paso entre dos celdas vecinas de salas distintas. Si cambia el piso, es un hueco en el suelo.</summary>
    public readonly struct InteriorDoor
    {
        public InteriorDoor(int roomA, int roomB, InteriorCell cellA, InteriorCell cellB)
        {
            RoomA = roomA;
            RoomB = roomB;
            CellA = cellA;
            CellB = cellB;
        }

        public int RoomA { get; }
        public int RoomB { get; }
        public InteriorCell CellA { get; }
        public InteriorCell CellB { get; }
        public bool IsShaft => CellA.Floor != CellB.Floor;

        public bool Joins(InteriorCell a, InteriorCell b) => CellA.IsSame(a) && CellB.IsSame(b) || CellA.IsSame(b) && CellB.IsSame(a);
    }

    public readonly struct InteriorCell
    {
        public InteriorCell(int x, int z, int floor)
        {
            X = x;
            Z = z;
            Floor = floor;
        }

        public int X { get; }
        public int Z { get; }

        /// <summary>0 en la entrada. Negativo, hacia abajo.</summary>
        public int Floor { get; }

        public bool IsSame(InteriorCell other) => X == other.X && Z == other.Z && Floor == other.Floor;

        public static InteriorCell operator +(InteriorCell a, InteriorCell b) => new InteriorCell(a.X + b.X, a.Z + b.Z, a.Floor + b.Floor);
        public static InteriorCell operator -(InteriorCell a, InteriorCell b) => new InteriorCell(a.X - b.X, a.Z - b.Z, a.Floor - b.Floor);
    }
}
