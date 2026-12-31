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
    /// Formas del terreno de una fosa, en metros del mapa. Todas las caras miran al agua, porque la física no ve las traseras.
    /// </summary>
    public sealed class WorldMeshes
    {
        /// <summary>Metros de un nodo.</summary>
        public const int NodeSize = 100;

        const int NodeCells = NodeSize / WorldHeights.CellSize;

        // El techo es liso: sin una brecha cerca, le basta una celda de 20 m. Tiene que dividir a NodeCells.
        const int PlainStep = 10;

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
        const float WallAboveTop = 6f;
        const float WallBelowFloor = 6f;

        // Dos ondulaciones de roca, y la parte de la primera.
        const float RockWidth = 45f;
        const float RockDetailWidth = 13f;
        const float RockShare = 0.55f;

        static readonly List<WorldSite> NoBreaches = new List<WorldSite>();

        readonly List<WorldSite> floorBreaches, ceilingBreaches;
        readonly WorldSettings settings;
        readonly WorldHeights heights;
        readonly int layer;
        readonly int wallPiece;
        readonly WorldNoise rock, rockDetail;

        public WorldMeshes(WorldPlan plan, WorldSettings settings, WorldHeights heights, int layer)
        {
            floorBreaches = plan.Layers[layer].FloorBreaches;
            ceilingBreaches = plan.Layers[layer].CeilingBreaches;
            this.settings = settings;
            this.heights = heights;
            this.layer = layer;
            rock = new WorldNoise(WorldRandom.Hash(plan.NoiseSeed, -1, 1), RockWidth);
            rockDetail = new WorldNoise(WorldRandom.Hash(plan.NoiseSeed, -1, 2), RockDetailWidth);
            wallPiece = settings.Layers[layer].WallPiece;
            WallColumns = 2 * settings.HalfSize / wallPiece;
            WallRows = Mathf.RoundToInt((WallTop - WallBottom) / wallPiece);
        }

        /// <summary>Nodos por lado del mapa.</summary>
        public int NodesPerSide => 2 * settings.HalfSize / NodeSize;

        /// <summary>Piezas de la pared del borde a lo largo de cada lado.</summary>
        public int WallColumns { get; }

        /// <summary>Tramos de la pared del borde, de abajo arriba.</summary>
        public int WallRows { get; }

        /// <summary>El agua de la primera capa no tiene techo.</summary>
        public bool HasCeiling => layer > 0;

        float WallBottom => settings.Layers[layer].Floor - WallBelowFloor;
        float WallTop => settings.Layers[layer].Top + WallAboveTop;

        // Suelo y techo

        public TerrainShape CreateFloor(int nodeColumn, int nodeRow)
        {
            return CreateGrid(nodeColumn, nodeRow, 1, floorBreaches, facesUp: true, (column, row, position) => new TerrainVertex
            {
                Position = new Vector3(position.x, heights.At(layer, column, row) - GetRimDip(position, floorBreaches), position.y),
                Normal = GetFloorNormal(column, row),
                Color = ToColor(heights.ClarityAt(layer, column, row))
            });
        }

        /// <summary>Con los pozos por los que se llega de la capa anterior.</summary>
        public TerrainShape CreateCeiling(int nodeColumn, int nodeRow)
        {
            var height = settings.Layers[layer].Top;
            var isPlain = !IsNearBreach(nodeColumn, nodeRow, ceilingBreaches);
            return CreateGrid(nodeColumn, nodeRow, isPlain ? PlainStep : 1, isPlain ? NoBreaches : ceilingBreaches, facesUp: false, (column, row, position) => new TerrainVertex
            {
                Position = new Vector3(position.x, height + GetRimDip(position, ceilingBreaches), position.y),
                Normal = Vector3.down
            });
        }

        delegate TerrainVertex GridVertex(int column, int row, Vector2 position);

        /// <param name="step">Celdas de WorldHeights por lado de cada una de la malla.</param>
        /// <param name="holes">Las brechas que la agujerean.</param>
        TerrainShape CreateGrid(int nodeColumn, int nodeRow, int step, List<WorldSite> holes, bool facesUp, GridVertex getVertex)
        {
            var cells = NodeCells / step;
            var vertexRow = cells + 1;
            var shape = new TerrainShape(vertexRow * vertexRow);
            var firstColumn = nodeColumn * NodeCells;
            var firstRow = nodeRow * NodeCells;
            for (var row = 0; row < vertexRow; row++)
            {
                for (var column = 0; column < vertexRow; column++)
                {
                    int gridColumn = firstColumn + column * step, gridRow = firstRow + row * step;
                    var position = GetGridPoint(gridColumn, gridRow);
                    var corner = row * vertexRow + column;
                    shape.Vertices[corner] = getVertex(gridColumn, gridRow, position);
                    if (column == cells || row == cells || IsInBreach(position, holes))
                    {
                        continue;
                    }

                    // La misma diagonal que WorldHeights.
                    if (facesUp)
                    {
                        shape.AddQuad(corner, corner + vertexRow, corner + vertexRow + 1, corner + 1);
                    }
                    else
                    {
                        shape.AddTriangle(corner, corner + vertexRow + 1, corner + vertexRow);
                        shape.AddTriangle(corner, corner + 1, corner + vertexRow + 1);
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
        Vector3 GetFloorNormal(int column, int row)
        {
            var last = heights.Side - 1;
            int west = Mathf.Max(column - 1, 0), east = Mathf.Min(column + 1, last);
            int south = Mathf.Max(row - 1, 0), north = Mathf.Min(row + 1, last);
            var slopeX = (heights.At(layer, east, row) - heights.At(layer, west, row)) / (east - west);
            var slopeZ = (heights.At(layer, column, north) - heights.At(layer, column, south)) / (north - south);
            return new Vector3(-slopeX, WorldHeights.CellSize, -slopeZ).normalized;
        }

        static float GetRimDip(Vector2 point, List<WorldSite> breaches)
        {
            var dip = 0f;
            foreach (var breach in breaches)
            {
                var underRim = GetRadius(breach) + RimWidth - Vector2.Distance(point, GetCenter(breach));
                dip = Mathf.Max(dip, RimDip * Mathf.Clamp01((underRim - RimDipStart) / (RimWidth - RimDipStart)));
            }

            return dip;
        }

        static bool IsInBreach(Vector2 cellCorner, List<WorldSite> breaches)
        {
            foreach (var breach in breaches)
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

        // El nodo toca lo que cambia una brecha: el pozo o lo que se hunde bajo su corona.
        bool IsNearBreach(int nodeColumn, int nodeRow, List<WorldSite> breaches)
        {
            var corner = GetGridPoint(nodeColumn * NodeCells, nodeRow * NodeCells);
            foreach (var breach in breaches)
            {
                var center = GetCenter(breach);
                var nearest = Vector2.Max(corner, Vector2.Min(center, corner + Vector2.one * NodeSize));
                if (Vector2.Distance(nearest, center) < GetRadius(breach) + RimWidth)
                {
                    return true;
                }
            }

            return false;
        }

        static Vector2 GetCenter(WorldSite site) => new Vector2(site.X, site.Z);

        static float GetRadius(WorldSite breach) => (float)breach.Width / 2f;

        // Pozos de las brechas. En los perfiles, radio y altura; recorridos así, el agua queda siempre a la derecha.

        /// <summary>El que baja del suelo, con su borde y cerrado abajo.</summary>
        public TerrainShape CreateFloorShaft(WorldSite breach)
        {
            var floor = settings.Layers[layer].Floor;
            var radius = GetRadius(breach);
            var outside = radius + RimWidth;
            return CreateShaft(breach, new[]
            {
                new Vector2(outside, floor - RimSkirt),
                new Vector2(outside, floor),
                new Vector2(radius, floor),
                new Vector2(radius, floor - settings.ShaftDepth),
                new Vector2(0f, floor - settings.ShaftDepth)
            });
        }

        /// <summary>El que sube del techo, con su borde y cerrado arriba.</summary>
        public TerrainShape CreateCeilingShaft(WorldSite breach)
        {
            var ceiling = settings.Layers[layer].Top;
            var radius = GetRadius(breach);
            var outside = radius + RimWidth;
            return CreateShaft(breach, new[]
            {
                new Vector2(0f, ceiling + settings.ShaftDepth),
                new Vector2(radius, ceiling + settings.ShaftDepth),
                new Vector2(radius, ceiling),
                new Vector2(outside, ceiling),
                new Vector2(outside, ceiling + RimSkirt)
            });
        }

        static TerrainShape CreateShaft(WorldSite breach, Vector2[] profile)
        {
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
        public TerrainShape CreateWall(int side, int wallColumn, int row)
        {
            var inward = new[] { Vector3.back, Vector3.left, Vector3.forward, Vector3.right }[side];
            var along = Vector3.Cross(inward, Vector3.up);
            var cell = new Vector2((float)wallPiece / WallCells, (WallTop - WallBottom) / WallRows / WallCells);
            var start = new Vector2(wallColumn * wallPiece - settings.HalfSize, WallBottom + row * WallCells * cell.y);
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
