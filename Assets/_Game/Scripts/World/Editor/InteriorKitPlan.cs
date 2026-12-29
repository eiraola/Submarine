using System.Collections.Generic;
using UnityEngine;

namespace Submarine.World.Editor
{
    /// <summary>Medidas y piezas de la estructura de las salas. Los muebles, en <see cref="InteriorKitFurniture"/>.</summary>
    public static class InteriorKitPlan
    {
        public const float Cell = Interior.CellSize;
        public const float Height = Interior.RoomHeight;

        /// <summary>Del centro de la celda a la cara de una pared.</summary>
        public const float Inner = Interior.InnerSize / 2f;

        public const float WallDepth = Interior.WallThickness;
        public const float FloorDepth = 0.2f;
        public const float CeilingDepth = 0.15f;
        public const float DoorWidth = Interior.DoorWidth;
        public const float DoorTop = Interior.DoorTop;
        public const float ShaftSize = Interior.ShaftSize;

        const float WallZ = -Inner - WallDepth / 2f;

        const int UsualTriangles = 1500;

        // Los ojos de buey y la puerta de salida pesan más, y salen pocas veces.
        const int WindowTriangles = 2000;

        // El marco verde: lo que sobresale, su ancho y lo que rodea.
        public const string Green = "InteriorExit";
        const float FrameDepth = 0.03f;
        const float FrameWidth = 0.15f;
        static readonly Vector2 DoorFrame = new Vector2(1.8f, 2.55f);
        const float ShaftFrame = 3.3f;

        /// <summary>En el orden de la tabla de acabados de <see cref="WorldInteriors"/>.</summary>
        public static readonly string[] Finishes = { "Recepcion", "Habitable", "Laboratorio", "Hangar" };

        public static List<InteriorKit> Create()
        {
            var kits = new List<InteriorKit>();
            foreach (var finish in Finishes)
            {
                kits.Add(CreateWall(finish));
                kits.Add(CreateDoor(finish));
                if (finish != "Hangar")
                {
                    kits.Add(CreateWindow(finish));
                }
            }

            foreach (var floor in new[] { "Madera", "Laboratorio", "Hormigon" })
            {
                kits.Add(CreatePlane("Floor_" + floor, $"Suelo_{floor}_3x3", 0f, -FloorDepth));
            }

            kits.Add(CreatePlane("Ceiling_Panel", "Techo_Panel_3x3", Height, CeilingDepth));
            kits.Add(CreatePlane("Ceiling_Hangar", "Techo_Hangar_3x3", Height, CeilingDepth));
            kits.Add(CreateHole("FloorHole_Madera", "Suelo_Madera_1_5x1_5", 0f, -FloorDepth));
            kits.Add(CreateHole("FloorHole_Hormigon", "Suelo_Hormigon_1_5x1_5", 0f, -FloorDepth));
            var ceilingHole = CreateHole("CeilingHole", "Techo_Panel_1_5x1_5", Height, CeilingDepth);

            // Enganchada al borde y entre dos puntos de botín: sube medio metro por encima del piso siguiente.
            ceilingHole.Add("Escala_Vertical_3m", 0.82f, 0f, -ShaftSize / 2f);
            kits.Add(ceilingHole);
            kits.Add(CreateExit());
            AddFrames(kits);
            InteriorKitFurniture.AddTo(kits);
            return kits;
        }

        static InteriorKit CreateStructure(string name, int maxTriangles = UsualTriangles)
        {
            // Con lo que asoma la escala por el piso de encima.
            var zone = new Bounds();
            zone.SetMinMax(new Vector3(-Cell / 2f, -FloorDepth, -Cell / 2f), new Vector3(Cell / 2f, Height + 0.9f, Cell / 2f));
            return new InteriorKit(name, zone, maxTriangles) { HasGlass = false };
        }

        static InteriorKit CreateWall(string finish)
        {
            var kit = CreateStructure("Wall_" + finish);
            AddWallEnds(kit, finish);
            kit.AddOnWall($"Pared_{finish}_3m", 0f);
            AddTrim(kit, finish);
            AddSolid(kit, -Cell / 2f, Cell / 2f, 0f, Height);
            return kit;
        }

        static InteriorKit CreateDoor(string finish)
        {
            var kit = CreateStructure("WallDoor_" + finish);
            AddWallEnds(kit, finish);
            kit.AddOnWall($"Pared_{finish}_Puerta", 0f);
            AddTrim(kit, finish);
            AddSolid(kit, -Cell / 2f, -DoorWidth / 2f, 0f, Height);
            AddSolid(kit, DoorWidth / 2f, Cell / 2f, 0f, Height);
            AddSolid(kit, -DoorWidth / 2f, DoorWidth / 2f, DoorTop, Height);
            return kit;
        }

        static InteriorKit CreateWindow(string finish)
        {
            var kit = CreateStructure("WallWindow_" + finish, WindowTriangles);
            if (finish == "Recepcion")
            {
                kit.AddOnWall("Ventanal_Extremo_Izq", 1.5f);
                kit.AddOnWall("Ventanal_Extremo_Der", -1.5f);
                kit.AddOnWall("Ventanal_Montante", 0f);
                AddSea(kit, new Vector3(0.7f, 0.77f, 0.03f), 0f);
            }
            else
            {
                AddWallEnds(kit, finish);
                kit.AddOnWall($"Pared_{finish}_OjoBuey", 0f);
                AddSea(kit, new Vector3(0.5f, 0.5f, 0.03f), 0.7f);
            }

            AddTrim(kit, finish);
            AddSolid(kit, -Cell / 2f, Cell / 2f, 0f, Height);
            return kit;
        }

        // El arrecife pintado, aplanado hasta caber en el grosor de la pared.
        static void AddSea(InteriorKit kit, Vector3 scale, float height)
        {
            kit.Add("Arrecife_Fondo", 0f, height, -Inner - 0.09f, scale: scale);
        }

        static void AddWallEnds(InteriorKit kit, string finish)
        {
            kit.AddOnWall($"Pared_{finish}_1_5m", -2.25f);
            kit.AddOnWall($"Pared_{finish}_1_5m", 2.25f);
        }

        static void AddTrim(InteriorKit kit, string finish)
        {
            foreach (var x in new[] { -1.5f, 1.5f })
            {
                if (finish == "Recepcion")
                {
                    kit.AddOnWall("Viga_Madera_3m", x);
                    kit.AddOnWall("Mensula_Madera", x);
                }
                else if (finish == "Hangar")
                {
                    // Más plano que en el paquete: así pasa entre el marco verde y las vigas del techo.
                    kit.AddOnWall("Tubo_Pared_Rojo_3m", x, 2.79f, 0, new Vector3(1f, 0.6f, 0.8f));
                }
            }
        }

        static void AddSolid(InteriorKit kit, float left, float right, float bottom, float top)
        {
            kit.Solids.Add(new Bounds(new Vector3((left + right) / 2f, (bottom + top) / 2f, WallZ), new Vector3(right - left, top - bottom, WallDepth)));
        }

        /// <param name="depth">Hacia arriba en un techo y, con signo menos, hacia abajo en un suelo.</param>
        static InteriorKit CreatePlane(string name, string piece, float height, float depth)
        {
            var kit = CreateStructure(name);
            foreach (var (x, z) in new[] { (-1.5f, -1.5f), (1.5f, -1.5f), (-1.5f, 1.5f), (1.5f, 1.5f) })
            {
                kit.Add(piece, x, height, z);
            }

            kit.Solids.Add(new Bounds(Vector3.up * (height + depth / 2f), new Vector3(Cell, Mathf.Abs(depth), Cell)));
            return kit;
        }

        static InteriorKit CreateHole(string name, string piece, float height, float depth)
        {
            const float tile = 1.5f;
            const float middle = (Cell + ShaftSize) / 4f;
            const float width = (Cell - ShaftSize) / 2f;
            var kit = CreateStructure(name);
            for (var i = 0; i < 16; i++)
            {
                int column = i % 4, row = i / 4;
                if (column % 3 == 0 || row % 3 == 0)
                {
                    kit.Add(piece, (column - 1.5f) * tile, height, (row - 1.5f) * tile);
                }
            }

            foreach (var side in new[] { -middle, middle })
            {
                var y = height + depth / 2f;
                kit.Solids.Add(new Bounds(new Vector3(0f, y, side), new Vector3(Cell, Mathf.Abs(depth), width)));
                kit.Solids.Add(new Bounds(new Vector3(side, y, 0f), new Vector3(width, Mathf.Abs(depth), ShaftSize)));
            }

            return kit;
        }

        // La única con la puerta del tamaño del paquete: está cerrada.
        static InteriorKit CreateExit()
        {
            const float hinge = 0.54f;
            var kit = CreateStructure("ExitWall", 2400);
            kit.HasGlass = true;
            kit.HasSign = true;
            AddWallEnds(kit, "Recepcion");
            kit.AddOnWall(InteriorKitBuilder.NarrowDoor, 0f);
            kit.AddOnWall("Puerta_Interior", hinge);
            AddSea(kit, new Vector3(0.3f, 0.3f, 0.03f), 1f);
            AddTrim(kit, "Recepcion");
            AddArch(kit, new Vector2(1.36f, 2.24f));
            AddSolid(kit, -Cell / 2f, Cell / 2f, 0f, Height);
            return kit;
        }

        // Los marcos del camino de salida, por la cara de la sala.
        static void AddFrames(List<InteriorKit> kits)
        {
            var wall = CreateStructure("ExitFrameWall");
            AddArch(wall, DoorFrame);
            var floor = CreateStructure("ExitFrameFloor");
            AddRing(floor, FrameDepth / 2f);
            var ceiling = CreateStructure("ExitFrameCeiling");
            AddRing(ceiling, Height - FrameDepth / 2f);
            kits.AddRange(new[] { wall, floor, ceiling });
        }

        /// <param name="inner">Ancho y alto que rodea.</param>
        static void AddArch(InteriorKit kit, Vector2 inner)
        {
            // Por delante de los marcos de las puertas, que sobresalen 0,06.
            const float z = -Inner + 0.06f + FrameDepth / 2f;
            var side = (inner.x + FrameWidth) / 2f;
            kit.AddBox(Green, new Vector3(0f, inner.y + FrameWidth / 2f, z), new Vector3(inner.x + 2f * FrameWidth, FrameWidth, FrameDepth));
            kit.AddBox(Green, new Vector3(-side, inner.y / 2f, z), new Vector3(FrameWidth, inner.y, FrameDepth));
            kit.AddBox(Green, new Vector3(side, inner.y / 2f, z), new Vector3(FrameWidth, inner.y, FrameDepth));
        }

        static void AddRing(InteriorKit kit, float height)
        {
            const float side = (ShaftFrame + FrameWidth) / 2f;
            foreach (var offset in new[] { -side, side })
            {
                kit.AddBox(Green, new Vector3(0f, height, offset), new Vector3(ShaftFrame + 2f * FrameWidth, FrameDepth, FrameWidth));
                kit.AddBox(Green, new Vector3(offset, height, 0f), new Vector3(FrameWidth, FrameDepth, ShaftFrame));
            }
        }
    }
}
