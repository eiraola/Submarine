using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

namespace Submarine.World
{
    /// <summary>Una pieza del vestido, colocada.</summary>
    public readonly struct DressingPiece
    {
        /// <summary>Su posición en la tabla de modelos.</summary>
        public readonly int Model;
        public readonly float Scale;
        public readonly Vector3 Position;
        public readonly Vector3 Up;

        // Hacia dónde mira, en horizontal.
        readonly Vector3 direction;

        public DressingPiece(int model, float scale, Vector3 position, Vector3 up, Vector3 direction)
        {
            Model = model;
            Scale = scale;
            Position = position;
            Up = up;
            this.direction = direction;
        }

        public Quaternion Rotation => Quaternion.LookRotation(Vector3.ProjectOnPlane(direction, Up), Up);

        /// <summary>Suma esta pieza a una comprobación.</summary>
        public int AddTo(int check)
        {
            check = WorldRandom.Hash(check, Model, WorldRandom.Round(Scale));
            check = WorldRandom.Hash(check, WorldRandom.Round(Position.x), WorldRandom.Round(Position.y), WorldRandom.Round(Position.z));
            check = WorldRandom.Hash(check, WorldRandom.Round(Up.x), WorldRandom.Round(Up.y), WorldRandom.Round(Up.z));
            return WorldRandom.Hash(check, WorldRandom.Round(direction.x), WorldRandom.Round(direction.z));
        }
    }

    /// <summary>
    /// Decide qué piezas visten una capa. Cada nodo tiene su propio azar y no lee las piezas de los demás.
    /// Mismas reglas que el plano: sin física ni trigonometría, para que todos los equipos saquen lo mismo.
    /// </summary>
    public sealed class DressingPlanner
    {
        enum Task { Signs = 101, Node }

        // Una rareza que no cabe se prueba en otro sitio.
        const int RareAttempts = 20;

        // Metros por el ramal en los que aún se está en su boca.
        const float MouthReach = 90f;

        // Metros de más que se aparta su señal de los otros caminos: entre dos ramales no se sabría de cuál es.
        const float MouthSeparation = 10f;

        // La menor escala de chimeneas y ruinas.
        const float SmallMouthScale = 1f;

        readonly WorldPlan plan;
        readonly WorldSettings world;
        readonly DressingSettings settings;
        readonly WorldHeights heights;
        readonly int layerIndex;
        readonly WorldLayerPlan layer;
        readonly DressingLayerSettings table;

        // Las del suelo, y las del techo por el claro que tienen debajo.
        readonly List<WorldSite> breaches;
        readonly int nodesPerSide;

        DressingPlanner(WorldPlan plan, WorldSettings world, DressingSettings settings, WorldHeights heights, int layerIndex)
        {
            this.plan = plan;
            this.world = world;
            this.settings = settings;
            this.heights = heights;
            this.layerIndex = layerIndex;
            layer = plan.Layers[layerIndex];
            table = settings.Layers[layerIndex];
            breaches = new List<WorldSite>(layer.CeilingBreaches);
            breaches.AddRange(layer.FloorBreaches);
            nodesPerSide = 2 * world.HalfSize / WorldMeshes.NodeSize;
        }

        /// <summary>Las piezas de cada nodo de una capa, por filas.</summary>
        public static List<DressingPiece>[] Create(WorldPlan plan, WorldSettings world, DressingSettings settings,
            WorldHeights heights, int layer)
        {
            var planner = new DressingPlanner(plan, world, settings, heights, layer);
            var nodes = new List<DressingPiece>[planner.nodesPerSide * planner.nodesPerSide];
            for (var i = 0; i < nodes.Length; i++)
            {
                nodes[i] = new List<DressingPiece>();
            }

            planner.AddSigns(nodes);
            Parallel.For(0, nodes.Length, i => planner.FillNode(i, nodes[i]));
            return nodes;
        }

        // Manchas

        void FillNode(int node, List<DressingPiece> pieces)
        {
            var random = new WorldRandom(WorldRandom.Hash(plan.NoiseSeed, (int)Task.Node, layerIndex, node));
            var corner = new Vector2(node % nodesPerSide, node / nodesPerSide) * WorldMeshes.NodeSize - Vector2.one * world.HalfSize;
            if (random.Unit() < settings.RareShare)
            {
                for (var attempt = 0; attempt < RareAttempts; attempt++)
                {
                    if (TryAdd(random, table.Rare, NextPoint(random, corner), pieces))
                    {
                        break;
                    }
                }
            }

            for (var patch = 0; patch < table.PatchesPerNode; patch++)
            {
                var center = NextPoint(random, corner);
                var row = FindRow(center);
                var count = random.Range(settings.PatchSize.x, settings.PatchSize.y);
                for (var i = 0; i < count; i++)
                {
                    TryAdd(random, row, center + NextInCircle(random) * row.PatchRadius, pieces);
                }
            }
        }

        DressingRow FindRow(Vector2 point)
        {
            if (IsSlope(point))
            {
                return table.Slope;
            }

            var toBreach = double.MaxValue;
            foreach (var breach in breaches)
            {
                toBreach = Math.Min(toBreach, breach.DistanceTo(point.x, point.y) - breach.Width / 2.0);
            }

            var toBase = double.MaxValue;
            for (var i = 0; i < layer.Places.Count; i++)
            {
                // Las bases son los lugares con camino.
                if (layer.Settings.Places[i].HasPath)
                {
                    var place = layer.Places[i];
                    toBase = Math.Min(toBase, place.DistanceTo(point.x, point.y) - place.Width / 2.0);
                }
            }

            return Math.Min(toBreach, toBase) > settings.LandmarkReach ? table.Flat
                : toBreach < toBase ? table.NearBreach : table.NearBase;
        }

        bool IsSlope(Vector2 point)
        {
            var toBorder = world.HalfSize - Mathf.Max(Mathf.Abs(point.x), Mathf.Abs(point.y));
            var reach = settings.WallReach;
            return heights.Slope(layerIndex, point.x, point.y) > settings.Slope
                || toBorder < world.BorderRoughness + reach
                || IsWall(point + Vector2.right * reach) || IsWall(point + Vector2.left * reach)
                || IsWall(point + Vector2.up * reach) || IsWall(point + Vector2.down * reach);
        }

        bool IsWall(Vector2 point) => heights.Slope(layerIndex, point.x, point.y) > settings.WallSlope;

        bool TryAdd(WorldRandom random, DressingRow row, Vector2 point, List<DressingPiece> pieces)
        {
            var (model, scale) = NextModel(random, row);
            var direction = NextDirection(random);
            if (!IsFree(point, model, scale) || IsCrowded(point, model, scale, pieces)
                || !TryRest(model, scale, point, direction, out var piece))
            {
                return false;
            }

            pieces.Add(piece);
            return true;
        }

        bool IsCrowded(Vector2 point, int model, float scale, List<DressingPiece> pieces)
        {
            foreach (var other in pieces)
            {
                var reach = settings.Models[model].Radius * scale + settings.Models[other.Model].Radius * other.Scale;
                reach *= settings.Spacing;
                var offset = point - ToFlat(other.Position);
                if (offset.x * offset.x + offset.y * offset.y < reach * reach)
                {
                    return true;
                }
            }

            return false;
        }

        // Zonas libres

        bool IsFree(Vector2 point, int model, float scale)
        {
            var radius = settings.Models[model].Radius * scale;
            var isSolid = settings.Models[model].IsSolid;
            var toWall = world.HalfSize - world.BorderRoughness - Mathf.Max(Mathf.Abs(point.x), Mathf.Abs(point.y));
            if (toWall < radius || IsInClearing(point, radius))
            {
                return false;
            }

            if (isSolid)
            {
                foreach (var flat in layer.Flats)
                {
                    if (flat.DistanceTo(point.x, point.y) < flat.FlatRadius + radius)
                    {
                        return false;
                    }
                }

                foreach (var portal in layer.Portals)
                {
                    if (portal.DistanceTo(point.x, point.y) < settings.PortalClearing + radius)
                    {
                        return false;
                    }
                }
            }

            // Lo último, porque es lo que más tarda.
            return WorldHeights.DistanceToPath(layer, point.x, point.y) > radius + (isSolid ? settings.PathMargin : 0f);
        }

        // Donde no hay ninguna pieza, sólida o no.
        bool IsInClearing(Vector2 point, float radius)
        {
            foreach (var place in layer.Places)
            {
                if (place.DistanceTo(point.x, point.y) < settings.PlaceClearing + radius)
                {
                    return true;
                }
            }

            foreach (var breach in layer.FloorBreaches)
            {
                if (breach.DistanceTo(point.x, point.y) < breach.Width / 2.0 + settings.BreachClearing + radius)
                {
                    return true;
                }
            }

            return false;
        }

        // Apoyo

        /// <summary>Se inclina con el suelo lo que admite el modelo, y baja hasta que ningún lado de su pie queda en el aire.</summary>
        bool TryRest(int model, float scale, Vector2 point, Vector2 direction, out DressingPiece piece)
        {
            var shape = settings.Models[model];
            var foot = shape.FootRadius * scale;
            var height = shape.Height * scale;
            var ground = HeightAt(point);
            float east = HeightAt(point + Vector2.right * foot) - ground, west = HeightAt(point + Vector2.left * foot) - ground;
            float north = HeightAt(point + Vector2.up * foot) - ground, south = HeightAt(point + Vector2.down * foot) - ground;
            var tilt = Vector2.ClampMagnitude(new Vector2(east - west, north - south) / (2f * foot), shape.MaxTilt);

            // Lo que queda el suelo por encima o por debajo del pie en cada lado.
            east -= tilt.x * foot;
            west += tilt.x * foot;
            north -= tilt.y * foot;
            south += tilt.y * foot;
            var sink = -Mathf.Min(0f, Mathf.Min(Mathf.Min(east, west), Mathf.Min(north, south)));
            var buried = sink + Mathf.Max(0f, Mathf.Max(Mathf.Max(east, west), Mathf.Max(north, south)));
            piece = new DressingPiece(model, scale, new Vector3(point.x, ground - sink, point.y),
                new Vector3(-tilt.x, 1f, -tilt.y).normalized, new Vector3(direction.x, 0f, direction.y));
            return buried < settings.MaxSink * height;
        }

        float HeightAt(Vector2 point) => heights.Height(layerIndex, point.x, point.y);

        // Señales de los caminos

        void AddSigns(List<DressingPiece>[] nodes)
        {
            var random = new WorldRandom(WorldRandom.Hash(plan.NoiseSeed, (int)Task.Signs, layerIndex));
            foreach (var path in layer.Paths)
            {
                if (path.IsShortcut && !table.HasShortcutSigns)
                {
                    continue;
                }

                AddMouth(random, path, nodes);
                AddLights(random, path, -1f, nodes);
                AddLights(random, path, 1f, nodes);
            }
        }

        // Dice adónde va el ramal. Si no hay sitio apartado de los otros, donde quepa.
        void AddMouth(WorldRandom random, WorldPath path, List<DressingPiece>[] nodes)
        {
            var row = layer.Places.Contains(path.Destination) ? table.ToBase : table.ToBreach;
            var (model, scale) = NextModel(random, row);
            var firstSide = random.Unit() < 0.5 ? -1f : 1f;

            // Entre dos paredes a veces solo cabe pequeña.
            if (TryFindMouth(path, model, scale, firstSide, out var piece)
                || TryFindMouth(path, model, SmallMouthScale, firstSide, out piece))
            {
                nodes[FindNode(ToFlat(piece.Position))].Add(piece);
            }
        }

        bool TryFindMouth(WorldPath path, int model, float scale, float firstSide, out DressingPiece piece)
        {
            var margin = settings.PathMargin + settings.Models[model].Radius * scale;
            return TryFindMouth(path, model, scale, margin, firstSide, MouthSeparation, out piece)
                || TryFindMouth(path, model, scale, margin, firstSide, 0f, out piece);
        }

        // El primer sitio de cualquiera de los dos lados del ramal en el que cabe.
        bool TryFindMouth(WorldPath path, int model, float scale, float margin, float firstSide, float separation,
            out DressingPiece piece)
        {
            var start = ToFlat(path.Points[0]);
            for (var i = 0; i < path.Points.Length; i++)
            {
                for (var side = firstSide; side * firstSide >= -1f; side -= 2f * firstSide)
                {
                    // Un poco más lejos: el borde de una curva por dentro queda más cerca.
                    var point = GetSide(path, i, side, margin * 1.1f);
                    var isInMouth = Vector2.Distance(ToFlat(path.Points[i]), start) < MouthReach;
                    if (isInMouth && IsFree(point, model, scale) && IsApart(path, point, margin + separation)
                        && TryRest(model, scale, point, (start - point).normalized, out piece))
                    {
                        return true;
                    }
                }
            }

            piece = default;
            return false;
        }

        bool IsApart(WorldPath path, Vector2 point, float distance)
        {
            foreach (var other in layer.Paths)
            {
                if (other != path && WorldHeights.DistanceToPath(other, point.x, point.y) < distance)
                {
                    return false;
                }
            }

            return true;
        }

        // En un lado: la siguiente siempre a la distancia pedida o menos, salvo que ahí haya un cruce o un lugar.
        void AddLights(WorldRandom random, WorldPath path, float side, List<DressingPiece>[] nodes)
        {
            // Un lado empieza a media distancia: así las luces quedan alternas.
            var last = GetSide(path, 0, side, settings.LightMargin);
            var spacing = side < 0f ? 0f : settings.LightSpacing / 2f;
            for (var i = 0; i < path.Points.Length; i++)
            {
                var point = GetSide(path, i, side, settings.LightMargin);
                var isLast = i == path.Points.Length - 1;
                if (!isLast && Vector2.Distance(GetSide(path, i + 1, side, settings.LightMargin), last) <= spacing)
                {
                    continue;
                }

                var (model, scale) = NextModel(random, table.PathLights);
                var isOutside = WorldHeights.DistanceToPath(layer, point.x, point.y) > settings.LightMargin / 2f;
                if (isOutside && !IsInClearing(point, settings.Models[model].Radius * scale)
                    && TryRest(model, scale, point, NextDirection(random), out var piece))
                {
                    nodes[FindNode(point)].Add(piece);
                    last = point;
                    spacing = settings.LightSpacing;
                }
            }
        }

        // Al lado de un punto del camino, a un margen de su borde.
        static Vector2 GetSide(WorldPath path, int index, float side, float margin)
        {
            var before = ToFlat(path.Points[Math.Max(index - 1, 0)]);
            var after = ToFlat(path.Points[Math.Min(index + 1, path.Points.Length - 1)]);
            var along = (after - before).normalized;
            return ToFlat(path.Points[index]) + new Vector2(along.y, -along.x) * (side * ((float)path.Points[index].HalfWidth + margin));
        }

        int FindNode(Vector2 point)
        {
            return ToNode(point.y) * nodesPerSide + ToNode(point.x);

            int ToNode(float meters) => Mathf.Clamp((int)((meters + world.HalfSize) / WorldMeshes.NodeSize), 0, nodesPerSide - 1);
        }

        static Vector2 ToFlat(WorldPoint point) => new Vector2((float)point.X, (float)point.Z);

        static Vector2 ToFlat(Vector3 point) => new Vector2(point.x, point.z);

        // Azar

        static (int Model, float Scale) NextModel(WorldRandom random, DressingRow row)
        {
            var total = 0;
            foreach (var group in row.Groups)
            {
                total += group.Models.Count;
            }

            var ticket = (int)random.Next(total);
            var share = (float)random.Unit();
            foreach (var group in row.Groups)
            {
                if (ticket < group.Models.Count)
                {
                    return (group.Models[ticket] - 1, group.Scales.x + (group.Scales.y - group.Scales.x) * share);
                }

                ticket -= group.Models.Count;
            }

            throw new InvalidOperationException("Fila del vestido sin modelos.");
        }

        static Vector2 NextPoint(WorldRandom random, Vector2 corner)
        {
            var x = (float)random.Unit();
            return corner + new Vector2(x, (float)random.Unit()) * WorldMeshes.NodeSize;
        }

        static Vector2 NextInCircle(WorldRandom random)
        {
            while (true)
            {
                var x = (float)random.Unit() * 2f - 1f;
                var point = new Vector2(x, (float)random.Unit() * 2f - 1f);
                if (point.sqrMagnitude <= 1f)
                {
                    return point;
                }
            }
        }

        static Vector2 NextDirection(WorldRandom random)
        {
            const float tooClose = 0.01f;
            while (true)
            {
                var point = NextInCircle(random);
                if (point.sqrMagnitude > tooClose)
                {
                    return point.normalized;
                }
            }
        }
    }
}
