using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;

namespace Submarine.World
{
    [StructLayout(LayoutKind.Sequential)]
    public struct TerrainVertex
    {
        public Vector3 Position;
        public Vector3 Normal;

        /// <summary>En el rojo, lo clara que es la arena.</summary>
        public Color32 Color;
    }

    /// <summary>Una malla por rellenar. No es de Unity: se puede crear desde cualquier hilo.</summary>
    public sealed class TerrainShape
    {
        public readonly TerrainVertex[] Vertices;
        public readonly List<ushort> Indices = new List<ushort>();

        public TerrainShape(int vertexCount)
        {
            Vertices = new TerrainVertex[vertexCount];
        }

        /// <summary>Se ve por el lado desde el que a, b, c y d van en el sentido de las agujas del reloj.</summary>
        public void AddQuad(int a, int b, int c, int d)
        {
            AddTriangle(a, b, c);
            AddTriangle(a, c, d);
        }

        public void AddTriangle(int a, int b, int c)
        {
            Indices.Add((ushort)a);
            Indices.Add((ushort)b);
            Indices.Add((ushort)c);
        }
    }

    /// <summary>
    /// Formas del terreno, en metros del mapa. Todas las caras miran al agua, porque la física no ve las traseras.
    /// </summary>
    public sealed class WorldMeshes
    {
        /// <summary>Metros de un nodo.</summary>
        public const int NodeSize = 100;

        const int NodeCells = NodeSize / WorldHeights.CellSize;
        const int NodeRow = NodeCells + 1;

        // La corona que tapa el borde irregular del hueco de una brecha.
        internal const float RimWidth = 6f;
        const float RimSkirt = 1f;
        const int RimSides = 64;

        // Bajo la corona, lo que se hunde la rejilla, lo que tarda en empezar y lo que se aparta del pozo.
        // Empieza a más de la diagonal de una celda: fuera de la corona no se nota.
        const float RimDip = 1f;
        const float RimDipStart = 3f;
        const float HoleMargin = 0.5f;

        const int WallCells = 20;
        const float WallAboveWater = 6f;
        const float WallBelowFloor = 6f;

        // Dos ondulaciones de roca, y la parte de la primera.
        const float RockWidth = 45f;
        const float RockDetailWidth = 13f;
        const float RockShare = 0.55f;

        readonly WorldPlan plan;
        readonly WorldSettings settings;
        readonly WorldHeights heights;
        readonly WorldNoise rock, rockDetail;

        public WorldMeshes(WorldPlan plan, WorldSettings settings, WorldHeights heights)
        {
            this.plan = plan;
            this.settings = settings;
            this.heights = heights;
            rock = new WorldNoise(WorldRandom.Hash(plan.NoiseSeed, -1, 1), RockWidth);
            rockDetail = new WorldNoise(WorldRandom.Hash(plan.NoiseSeed, -1, 2), RockDetailWidth);
            WallRows = Mathf.RoundToInt((WallTop - WallBottom) / NodeSize);
        }

        /// <summary>Nodos por lado del mapa.</summary>
        public int NodesPerSide => 2 * settings.HalfSize / NodeSize;

        /// <summary>Tramos de la pared del borde, de abajo arriba.</summary>
        public int WallRows { get; }

        /// <summary>Altura del centro de una fila de la pared.</summary>
        public float WallRowHeight(int row) => Mathf.Lerp(WallBottom, WallTop, (row + 0.5f) / WallRows);

        float WallBottom => settings.Layers[settings.Layers.Count - 1].Floor - WallBelowFloor;
        float WallTop => WallAboveWater;

        // Suelo y techo

        public TerrainShape CreateFloor(int layer, int nodeColumn, int nodeRow)
        {
            // Solo la primera capa tiene los pozos en el suelo.
            var hasHoles = layer == 0;
            return CreateGrid(nodeColumn, nodeRow, hasHoles, facesUp: true, (column, row, position) => new TerrainVertex
            {
                Position = new Vector3(position.x, heights.At(layer, column, row) - (hasHoles ? GetRimDip(position) : 0f),
                    position.y),
                Normal = GetFloorNormal(layer, column, row),
                Color = ToColor(heights.ClarityAt(layer, column, row))
            });
        }

        /// <summary>El de la segunda capa, con los pozos de las brechas.</summary>
        public TerrainShape CreateCeiling(int nodeColumn, int nodeRow)
        {
            var height = settings.Layers[1].Top;
            return CreateGrid(nodeColumn, nodeRow, hasHoles: true, facesUp: false, (column, row, position) => new TerrainVertex
            {
                Position = new Vector3(position.x, height + GetRimDip(position), position.y),
                Normal = Vector3.down
            });
        }

        delegate TerrainVertex GridVertex(int column, int row, Vector2 position);

        TerrainShape CreateGrid(int nodeColumn, int nodeRow, bool hasHoles, bool facesUp, GridVertex getVertex)
        {
            var shape = new TerrainShape(NodeRow * NodeRow);
            var firstColumn = nodeColumn * NodeCells;
            var firstRow = nodeRow * NodeCells;
            for (var row = 0; row < NodeRow; row++)
            {
                for (var column = 0; column < NodeRow; column++)
                {
                    var position = GetGridPoint(firstColumn + column, firstRow + row);
                    var corner = row * NodeRow + column;
                    shape.Vertices[corner] = getVertex(firstColumn + column, firstRow + row, position);
                    if (column == NodeCells || row == NodeCells || hasHoles && IsInBreach(position))
                    {
                        continue;
                    }

                    // La misma diagonal que WorldHeights.
                    if (facesUp)
                    {
                        shape.AddQuad(corner, corner + NodeRow, corner + NodeRow + 1, corner + 1);
                    }
                    else
                    {
                        shape.AddTriangle(corner, corner + NodeRow + 1, corner + NodeRow);
                        shape.AddTriangle(corner, corner + 1, corner + NodeRow + 1);
                    }
                }
            }

            return shape;
        }

        Vector2 GetGridPoint(int column, int row)
        {
            return new Vector2(column, row) * WorldHeights.CellSize - Vector2.one * settings.HalfSize;
        }

        // De la rejilla entera, no de la malla: dos nodos vecinos tienen la misma en su borde.
        Vector3 GetFloorNormal(int layer, int column, int row)
        {
            var last = heights.Side - 1;
            int west = Mathf.Max(column - 1, 0), east = Mathf.Min(column + 1, last);
            int south = Mathf.Max(row - 1, 0), north = Mathf.Min(row + 1, last);
            var slopeX = (heights.At(layer, east, row) - heights.At(layer, west, row)) / (east - west);
            var slopeZ = (heights.At(layer, column, north) - heights.At(layer, column, south)) / (north - south);
            return new Vector3(-slopeX, WorldHeights.CellSize, -slopeZ).normalized;
        }

        float GetRimDip(Vector2 point)
        {
            var dip = 0f;
            foreach (var breach in plan.Breaches)
            {
                var underRim = GetRadius(breach) + RimWidth - Vector2.Distance(point, GetCenter(breach));
                dip = Mathf.Max(dip, RimDip * Mathf.Clamp01((underRim - RimDipStart) / (RimWidth - RimDipStart)));
            }

            return dip;
        }

        bool IsInBreach(Vector2 cellCorner)
        {
            foreach (var breach in plan.Breaches)
            {
                var center = GetCenter(breach);
                var nearest = Vector2.Max(cellCorner, Vector2.Min(center, cellCorner + Vector2.one * WorldHeights.CellSize));
                if (Vector2.Distance(nearest, center) < GetRadius(breach) + HoleMargin)
                {
                    return true;
                }
            }

            return false;
        }

        static Vector2 GetCenter(WorldSite site) => new Vector2(site.X, site.Z);

        static float GetRadius(WorldSite breach) => (float)breach.Width / 2f;

        // Borde de la brecha

        /// <summary>El pozo entre dos capas, con su borde arriba y abajo.</summary>
        public TerrainShape CreateRim(int index)
        {
            var breach = plan.Breaches[index];
            var floor = settings.Layers[0].Floor;
            var ceiling = settings.Layers[1].Top;
            var radius = GetRadius(breach);
            var outside = radius + RimWidth;

            // Radio y altura. Recorrido así, el agua queda siempre a la derecha.
            var profile = new[]
            {
                new Vector2(outside, floor - RimSkirt),
                new Vector2(outside, floor),
                new Vector2(radius, floor),
                new Vector2(radius, ceiling),
                new Vector2(outside, ceiling),
                new Vector2(outside, ceiling + RimSkirt)
            };

            // Cada franja lleva sus propios vértices, para que las aristas se vean marcadas.
            var strips = profile.Length - 1;
            var shape = new TerrainShape(strips * RimSides * 2);
            for (var strip = 0; strip < strips; strip++)
            {
                var along = profile[strip + 1] - profile[strip];
                var normal = new Vector2(along.y, -along.x).normalized;
                var first = strip * RimSides * 2;
                for (var side = 0; side < RimSides; side++)
                {
                    var direction = GetDirection(side, RimSides);
                    var current = first + side * 2;
                    var next = first + (side + 1) % RimSides * 2;
                    for (var end = 0; end < 2; end++)
                    {
                        shape.Vertices[current + end] = new TerrainVertex
                        {
                            Position = GetCenter3(breach) + OnRing(direction, profile[strip + end]),
                            Normal = OnRing(direction, normal),
                            Color = ToColor(1f)
                        };
                    }

                    shape.AddQuad(current, current + 1, next + 1, next);
                }
            }

            return shape;
        }

        static Vector3 GetCenter3(WorldSite site) => new Vector3(site.X, 0f, site.Z);

        static Vector2 GetDirection(int side, int sides)
        {
            var angle = 2f * Mathf.PI * side / sides;
            return new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
        }

        static Vector3 OnRing(Vector2 direction, Vector2 radiusAndHeight)
        {
            return new Vector3(direction.x * radiusAndHeight.x, radiusAndHeight.y, direction.y * radiusAndHeight.x);
        }

        // Pared del borde

        /// <param name="side">De 0 a 3, por orden: norte, este, sur y oeste.</param>
        public TerrainShape CreateWall(int side, int nodeColumn, int row)
        {
            var inward = new[] { Vector3.back, Vector3.left, Vector3.forward, Vector3.right }[side];
            var along = Vector3.Cross(inward, Vector3.up);
            var cell = new Vector2((float)NodeSize / WallCells, (WallTop - WallBottom) / WallRows / WallCells);
            var start = new Vector2(nodeColumn * NodeSize - settings.HalfSize, WallBottom + row * WallCells * cell.y);
            const int vertexRow = WallCells + 1;
            var shape = new TerrainShape(vertexRow * vertexRow);
            for (var z = 0; z < vertexRow; z++)
            {
                for (var x = 0; x < vertexRow; x++)
                {
                    var point = start + new Vector2(x, z) * cell;
                    var slope = new Vector2(
                        GetDepth(point + Vector2.right * cell.x) - GetDepth(point - Vector2.right * cell.x),
                        GetDepth(point + Vector2.up * cell.y) - GetDepth(point - Vector2.up * cell.y)) / (2f * cell);
                    var corner = z * vertexRow + x;
                    shape.Vertices[corner] = new TerrainVertex
                    {
                        Position = along * point.x + Vector3.up * point.y - inward * (settings.HalfSize - GetDepth(point)),
                        Normal = (inward - along * slope.x - Vector3.up * slope.y).normalized
                    };
                    if (x < WallCells && z < WallCells)
                    {
                        shape.AddQuad(corner, corner + vertexRow, corner + vertexRow + 1, corner + 1);
                    }
                }
            }

            return shape;

            // Lo que se mete hacia el agua. Cada lado mira a su propia zona del ruido.
            float GetDepth(Vector2 point)
            {
                return RockAt(point.x + side * 4f * settings.HalfSize, point.y) * settings.BorderRoughness;
            }
        }

        // De 0 a 1.
        float RockAt(float along, float height)
        {
            return (float)(rock.At(along, height) * RockShare + rockDetail.At(along, height) * (1f - RockShare));
        }

        static Color32 ToColor(float clarity) => new Color(clarity, 0f, 0f, 1f);
    }
}
