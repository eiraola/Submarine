using System;
using System.Collections.Generic;
using UnityEngine;

namespace Submarine.World.Editor
{
    /// <summary>
    /// Piezas y sólidos de un exterior, en los ejes del LEEME del paquete: Z hacia arriba, frente hacia -Y y giros
    /// contra el reloj vistos desde arriba. <see cref="BaseBuilder"/> los pasa a los de Unity.
    /// </summary>
    sealed class BaseKit
    {
        // Metros. Rejilla, suelo de la planta baja y lo que se hunde lo apoyado.
        public const float Cell = 3f;
        public const float Ground = 1f;
        const float Sunk = 0.3f;

        // Del centro de un módulo a su puerta, y la altura del centro de la puerta para el juego.
        const float DoorReach = 3.42f;
        const float DoorCenter = Ground + Interior.DoorHeight + 0.01f;

        // El muelle asoma del fondo: el paquete lo pone a ras de suelo.
        const float DockLift = 0.6f;

        const float LampHeight = 4.6f;

        public readonly List<Piece> Pieces = new List<Piece>();
        public readonly List<Solid> Solids = new List<Solid>();
        public readonly List<Bounds> Barriers = new List<Bounds>();
        public readonly List<Lamp> Lamps = new List<Lamp>();

        /// <param name="center">Punto del plano que queda en el centro del lugar.</param>
        public BaseKit(float centerX, float centerY)
        {
            Center = new Vector3(centerX, centerY, 0f);
        }

        public Vector3 Center { get; }
        public Vector3 Door { get; private set; }

        public struct Piece
        {
            public string Name;
            public Vector3 Position;
            public float Turn;

            /// <summary>Un tubo que sube en lugar de avanzar.</summary>
            public bool IsUpright;
        }

        public struct Solid
        {
            public Vector3 Center, Size;
            public float Turn;

            /// <summary>Grados que se inclina su altura hacia su -X.</summary>
            public float Tilt;

            /// <summary>De ocho lados, con el eje en vertical o a lo largo de su X.</summary>
            public bool IsRound, IsLying;
        }

        public struct Lamp
        {
            public Vector3 Position;
            public float Turn;
        }

        public void Add(string name, float x, float y, float z, float turn = 0f, bool isUpright = false)
        {
            Pieces.Add(new Piece { Name = name, Position = new Vector3(x, y, z), Turn = Mathf.Repeat(turn, 360f), IsUpright = isUpright });
        }

        /// <summary>Cambia la pieza de ese sitio y giro cuyo nombre empieza así.</summary>
        public void Replace(string start, string name, float x, float y, float z, float turn, float extraTurn = 0f)
        {
            var index = Pieces.FindIndex(piece => piece.Name.StartsWith(start) && piece.Position == new Vector3(x, y, z)
                && Mathf.Approximately(piece.Turn, turn));
            if (index < 0)
            {
                throw new ArgumentException($"No hay {start} en {x}, {y}, {z} con giro {turn}");
            }

            var changed = Pieces[index];
            changed.Name = name;
            changed.Turn += extraTurn;
            Pieces[index] = changed;
        }

        void AddSolid(Vector3 min, Vector3 max, bool isRound = false)
        {
            Solids.Add(new Solid { Center = (min + max) / 2f, Size = max - min, IsRound = isRound });
        }

        void AddBarrier(Vector3 min, Vector3 max) => Barriers.Add(new Bounds((min + max) / 2f, max - min));

        // Bloque industrial

        /// <param name="x">Esquina de menos X y menos Y.</param>
        /// <param name="trims">Lo que se superpone a las paredes de cada planta. Null, nada.</param>
        public void AddBlock(float x, float y, float z, int width, int depth, string wall, string corner, bool hasEdge, params string[] trims)
        {
            float right = x + width * Cell, back = y + depth * Cell, top = z + trims.Length * Cell;
            for (var i = 0; i < 2 * (width + depth); i++)
            {
                var (sideX, sideY, turn) = GetSide(i, x, y, width, depth);
                if (z <= Ground)
                {
                    Add("Ind_Zocalo", sideX, sideY, 0f, turn);
                }

                for (var floor = 0; floor < trims.Length; floor++)
                {
                    Add(wall, sideX, sideY, z + floor * Cell, turn);
                    if (trims[floor] != null)
                    {
                        Add(trims[floor], sideX, sideY, z + floor * Cell, turn);
                    }
                }

                if (hasEdge)
                {
                    Add("Ind_Borde_Techo", sideX, sideY, top, turn);
                }
            }

            foreach (var (cornerX, cornerY) in new[] { (x, y), (right, y), (right, back), (x, back) })
            {
                if (z <= Ground)
                {
                    Add("Ind_Zocalo_Esquina", cornerX, cornerY, 0f);
                }

                for (var floor = 0; floor < trims.Length; floor++)
                {
                    Add(corner, cornerX, cornerY, z + floor * Cell);
                }

                if (hasEdge)
                {
                    Add("Ind_Borde_Techo_Esquina", cornerX, cornerY, top);
                }
            }

            for (var i = 0; i < width * depth; i++)
            {
                Add("Ind_Techo", x + (i % width + 0.5f) * Cell, y + (i / width + 0.5f) * Cell, top);
            }

            const float trim = 0.1f;
            var bottom = z <= Ground ? -Sunk : z;
            AddSolid(new Vector3(x - trim, y - trim, bottom), new Vector3(right + trim, back + trim, top));
            AddBarrier(new Vector3(x, y, Mathf.Max(bottom, 0f)), new Vector3(right, back, top));
        }

        // Los cuatro lados seguidos: delante, derecha, detrás e izquierda.
        static (float X, float Y, float Turn) GetSide(int index, float x, float y, int width, int depth)
        {
            float right = x + width * Cell, back = y + depth * Cell;
            if (index < width)
            {
                return (x + (index + 0.5f) * Cell, y, 0f);
            }

            index -= width;
            if (index < depth)
            {
                return (right, y + (index + 0.5f) * Cell, 90f);
            }

            index -= depth;
            return index < width ? (x + (index + 0.5f) * Cell, back, 180f) : (x, y + (index - width + 0.5f) * Cell, 270f);
        }

        // Módulos y corredores

        /// <summary>Con ojos de buey en todas sus caras: las demás se cambian con <see cref="SetFace"/>.</summary>
        public void AddHab(float x, float y, int floors, string roof)
        {
            const float radius = 3.06f;
            const float roofHeight = 0.15f;
            const float leg = 1.34f;
            for (var floor = 0; floor < floors; floor++)
            {
                var z = Ground + floor * Cell;
                Add("Hab_Base", x, y, z);
                Add(floor == floors - 1 ? roof : "Hab_Anillo_Union", x, y, z);
                for (var turn = 0; turn < 360; turn += 45)
                {
                    Add(turn % 90 == 0 ? "Hab_Cara_OjoGrande" : "Hab_Cara_OjoPequeno", x, y, z, turn);
                }
            }

            foreach (var (sideX, sideY) in new[] { (leg, leg), (-leg, leg), (-leg, -leg), (leg, -leg) })
            {
                Add("Hab_Pata", x + sideX, y + sideY, 0f);
            }

            // Hasta el suelo: debajo no cabe nadie, y lo que se suelte no se pierde.
            var top = Ground + floors * Cell + roofHeight;
            AddSolid(new Vector3(x - radius, y - radius, -Sunk), new Vector3(x + radius, y + radius, top), true);
            AddBarrier(new Vector3(x - radius, y - radius, 0f), new Vector3(x + radius, y + radius, top));
        }

        public void SetFace(string face, float x, float y, int floor, float turn)
        {
            Replace("Hab_Cara", "Hab_Cara_" + face, x, y, Ground + floor * Cell, turn);
        }

        /// <param name="turn">0, a lo largo de X. 90, de Y.</param>
        public void AddCorridor(string name, float x, float y, float z, float turn)
        {
            const float width = 2.8f;
            Add(name, x, y, z, turn);
            AddCorridorSolid(x, y, z, turn, Cell, width);
        }

        /// <summary>Lo que cierra un corredor. Sale hacia donde dice el giro.</summary>
        public void AddCorridorEnd(string name, float x, float y, float z, float turn, float length)
        {
            const float width = 2.8f;
            Add(name, x, y, z, turn);
            var forward = Turned(length / 2f, 0f, turn);
            AddCorridorSolid(x + forward.x, y + forward.y, z, turn, length, width);
        }

        void AddCorridorSolid(float x, float y, float z, float turn, float length, float width)
        {
            var center = new Vector3(x, y, z + Cell / 2f);
            Solids.Add(new Solid { Center = center, Size = new Vector3(length, width, width), Turn = turn, IsRound = true, IsLying = true });
            var size = Mathf.Approximately(Mathf.Repeat(turn, 180f), 0f) ? new Vector3(length, width, Cell) : new Vector3(width, length, Cell);
            if (z <= Ground)
            {
                // Lo mismo que bajo los módulos.
                var under = new Vector3(size.x, 0.7f * width, Ground + Sunk + 0.4f);
                under = size.x > size.y ? under : new Vector3(0.7f * width, size.y, under.z);
                Solids.Add(new Solid { Center = new Vector3(x, y, under.z / 2f - Sunk), Size = under });
                size.z += Ground;
                center.z = size.z / 2f;
            }

            Barriers.Add(new Bounds(center, size));
        }

        /// <summary>La puerta de la base, en la cara de delante de un módulo, con su plataforma.</summary>
        /// <param name="hasWings">Media plataforma más a cada lado.</param>
        public void AddEntrance(float x, float y, bool hasWings, bool hasLeftRail = true)
        {
            SetFace("Puerta", x, y, 0, 0f);
            Door = new Vector3(x, y - DoorReach, DoorCenter);
            var middle = y - 1.5f * Cell;
            var side = hasWings ? Cell : Cell / 2f;
            Add("Plataforma_3x3", x, middle, Ground);
            Add("Soporte_Bajo", x, middle - 1.3f, 0f);
            Add("Soporte_Bajo", x, middle + 1f, 0f);
            if (hasWings)
            {
                foreach (var wing in new[] { -1f, 1f })
                {
                    Add("Plataforma_3x1_5", x + wing * 0.75f * Cell, middle, Ground, 90f);
                    Add("Soporte_Bajo", x + wing * (side - 0.2f), middle, 0f, 90f);
                }
            }

            Add("Barandilla_3m", x + side, middle, Ground, 90f);
            if (hasLeftRail)
            {
                Add("Barandilla_3m", x - side, middle, Ground, 270f);
            }
        }

        public void AddStairs(float x, float y)
        {
            Add("Escalera_1m", x, y, 0f);

            // Una rampa: con la caja de la pieza, las barandas cerrarían el paso.
            const float tilt = 56.3f;
            Solids.Add(new Solid { Center = new Vector3(x, y - 0.78f, 0.42f), Size = new Vector3(0.12f, 1.4f, 1.8f), Turn = 270f, Tilt = tilt });
        }

        // Hangar y muelle

        /// <summary>Punto a un lado y por delante de una boca que mira a -Y con giro 0.</summary>
        static Vector2 InFront(float x, float y, float turn, float side, float forward)
        {
            return new Vector2(x, y) + Turned(side, -forward, turn);
        }

        static Vector2 Turned(float x, float y, float turn)
        {
            var sin = Mathf.Sin(turn * Mathf.Deg2Rad);
            var cos = Mathf.Cos(turn * Mathf.Deg2Rad);
            return new Vector2(x * cos - y * sin, x * sin + y * cos);
        }

        /// <summary>Abierto y con la pared del bloque de fondo.</summary>
        public void AddHangar(float x, float y, float turn, params string[] sections)
        {
            for (var i = 0; i < sections.Length; i++)
            {
                AddInFront(sections[i], x, y, turn, 0f, (i + 0.5f) * Cell, 0f, turn);
            }

            var length = sections.Length * Cell + 1.6f;
            AddInFront("Hangar_Portal", x, y, turn, 0f, sections.Length * Cell + 0.75f, 0f, turn);
            AddShell(x, y, turn, length, new Vector2(3.95f, 1.45f), new Vector2(1.2f, 3.5f), new Vector2(3.24f, 4.05f),
                new Vector2(1f, 2.6f), 5.1f, 0.8f);
        }

        /// <summary>El de cristal, sobre los muretes de su muelle.</summary>
        public void AddGlassHangar(float x, float y, float turn, int sections)
        {
            for (var i = 0; i < sections; i++)
            {
                AddInFront("HangarCristal_Tramo", x, y, turn, 0f, (i + 0.5f) * Cell, Ground, turn);
            }

            AddInFront("HangarCristal_Arco", x, y, turn, 0f, 0.25f, Ground, turn);
            AddInFront("HangarCristal_Arco", x, y, turn, 0f, sections * Cell, Ground, turn);
            AddShell(x, y, turn, sections * Cell + 0.3f, new Vector2(4.2f, 2.1f), new Vector2(0.3f, 2.4f), new Vector2(3.5f, 4.3f),
                new Vector2(0.3f, 2.6f), 5.35f, 0.3f);
        }

        // Dos paredes, dos faldones y un techo. Los vectores, de lado y de alto.
        void AddShell(float x, float y, float turn, float length, Vector2 wall, Vector2 wallSize, Vector2 slope, Vector2 slopeSize,
            float roof, float roofHeight)
        {
            const float tilt = 33.7f;
            foreach (var side in new[] { -1f, 1f })
            {
                AddPart(side * wall.x, wall.y, wallSize, 0f);
                AddPart(side * slope.x, slope.y, slopeSize, side * tilt);
            }

            AddPart(0f, roof, new Vector2(5.6f, roofHeight), 0f);
            var middle = InFront(x, y, turn, 0f, length / 2f);
            var size = Turned(9f, length, turn);
            Barriers.Add(new Bounds(new Vector3(middle.x, middle.y, 2.75f), new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), 5.5f)));

            void AddPart(float side, float height, Vector2 size, float tilt)
            {
                var center = InFront(x, y, turn, side, length / 2f);
                Solids.Add(new Solid
                {
                    Center = new Vector3(center.x, center.y, height), Size = new Vector3(size.x, length, size.y), Turn = turn, Tilt = tilt
                });
            }
        }

        /// <summary>Dos brazos de 1,5 m a los lados del paso, con sus remates.</summary>
        /// <param name="isWall">De 1 m de alto, para el hangar de cristal.</param>
        public void AddDock(float x, float y, float turn, int sections, bool isWall)
        {
            const float inner = 3f;
            const float outer = 4.5f;
            var name = isWall ? "Muelle_Murete" : "Muelle_Borde";
            var end = isWall ? "Muelle_Murete_Extremo" : "Muelle_Extremo";
            var z = isWall ? 0f : DockLift;
            for (var i = 0; i < sections; i++)
            {
                AddInFront(name, x, y, turn, inner, (i + 0.5f) * Cell, z, turn + 270f);
                AddInFront(name, x, y, turn, -inner, (i + 0.5f) * Cell, z, turn + 90f);
            }

            AddInFront(end, x, y, turn, inner, sections * Cell, z, turn + 270f);
            AddInFront(end, x, y, turn, -outer, sections * Cell, z, turn + 270f);
        }

        public void AddBollards(float x, float y, float turn, params float[] distances)
        {
            foreach (var distance in distances)
            {
                AddInFront("Noray", x, y, turn, 3.9f, distance, DockLift + 0.05f, turn);
                AddInFront("Noray", x, y, turn, -3.9f, distance, DockLift + 0.05f, turn);
            }
        }

        void AddInFront(string name, float x, float y, float turn, float side, float forward, float z, float pieceTurn)
        {
            var point = InFront(x, y, turn, side, forward);
            Add(name, point.x, point.y, z, pieceTurn);
        }

        // Lo demás

        /// <summary>Sale de una pared, dobla y baja.</summary>
        /// <param name="turn">Hacia dónde sale: 0, hacia +X.</param>
        /// <param name="height">Sobre la base, 0,75 m más que un múltiplo de 0,75.</param>
        public void AddWallPipe(float x, float y, float turn, float bottom, float height)
        {
            const float elbow = 0.75f;
            var z = bottom + height;
            var out_ = Turned(elbow, 0f, turn);
            Add("Tubo_Brida", x, y, z, turn);
            Add("Tubo_Codo", x + out_.x, y + out_.y, z, turn);
            Add("Tubo_Brida", x + out_.x, y + out_.y, bottom, turn, true);
            AddUprightPipe(x + out_.x, y + out_.y, bottom, height - elbow, turn);
        }

        void AddUprightPipe(float x, float y, float bottom, float length, float turn = 0f)
        {
            foreach (var (name, size) in new[] { ("Tubo_3m", 3f), ("Tubo_1_5m", 1.5f), ("Tubo_0_75m", 0.75f) })
            {
                for (; length > size - 0.01f; length -= size, bottom += size)
                {
                    Add(name, x, y, bottom, turn, true);
                }
            }
        }

        public void AddTower(float x, float y)
        {
            Add("Torre_Zocalo", x, y, 0f);
            Add("Torre_Tramo_Puerta", x, y, 1f, 90f);
            Add("Torre_Tramo_Liso", x, y, 4f);
            Add("Torre_Tramo_Ventana", x, y, 7f);
            Add("Torre_Balcon", x, y, 10f);
            Add("Torre_Cabina", x, y, 10.25f);
            Add("Antena_Mastil", x - 0.6f, y - 0.3f, 12.75f);
            Add("Antena_Corta", x + 0.6f, y + 0.6f, 12.75f);
            AddBarrier(new Vector3(x - 1.75f, y - 1.75f, 0f), new Vector3(x + 1.75f, y + 1.75f, 12.75f));
        }

        /// <summary>Con un contenedor colgado.</summary>
        public void AddCrane(float x, float y, float z, string mast, int masts, float turn)
        {
            Add("Grua_Base", x, y, z);
            for (var i = 0; i < masts; i++)
            {
                Add(mast, x, y, z + 0.5f + i * Cell);
            }

            z += 0.5f + masts * Cell;
            Add("Grua_Superior", x, y, z, turn);
            var tip = Turned(6.4f, 0f, turn);
            Add("Grua_Gancho", x + tip.x, y + tip.y, z + 5.1f);
            Add("Grua_Eslinga", x + tip.x, y + tip.y, z + 2.15f, turn);
            Add("Contenedor", x + tip.x, y + tip.y, z - 0.3f, turn);

            // La cabina y la pluma.
            var cabin = Turned(-0.6f, 0f, turn);
            var arm = Turned(3.7f, 0f, turn);
            Solids.Add(new Solid { Center = new Vector3(x + cabin.x, y + cabin.y, z + 1f), Size = new Vector3(3f, 1.9f, 2f), Turn = turn });
            Solids.Add(new Solid { Center = new Vector3(x + arm.x, y + arm.y, z + 3.4f), Size = new Vector3(0.7f, 0.9f, 6.6f), Turn = turn, Tilt = -56f });
        }

        /// <summary>Un poste con sus focos y una luz de verdad, que alumbra hacia ese punto.</summary>
        public void AddLamp(float x, float y, float targetX, float targetY)
        {
            // El frente de las piezas mira a -Y.
            var turn = Mathf.Atan2(targetY - y, targetX - x) * Mathf.Rad2Deg + 90f;
            Add("Tubo_Brida", x, y, 0f, 0f, true);
            AddUprightPipe(x, y, -0.02f, 4.5f);
            Add("Tubo_Brida", x, y, LampHeight - 0.25f, 0f, true);
            foreach (var side in new[] { -0.28f, 0.28f })
            {
                var point = Turned(side, 0f, turn);
                Add("Foco_Pared", x + point.x, y + point.y, LampHeight, turn);
            }

            Lamps.Add(new Lamp { Position = new Vector3(x, y, LampHeight), Turn = turn });
        }
    }
}
