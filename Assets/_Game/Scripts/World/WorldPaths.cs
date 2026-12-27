using System;
using System.Collections.Generic;

namespace Submarine.World
{
    /// <summary>Traza la red de caminos de una capa y le da altura.</summary>
    public sealed class WorldPaths
    {
        // Lo que se desvía una curva a un lado, en partes de su largo. Los primeros son los moderados: se empieza por uno al azar.
        static readonly double[] Bends = { 0.1, -0.1, 0.2, -0.2, 0.0, 0.3, -0.3, 0.4, -0.4 };
        const int ModerateBends = 4;

        // Lo que puede tardar un atajo en separarse de otro camino, en anchos.
        const double ShortcutEnds = 2.0;

        // Entre qué valores del ruido se estrecha un camino, y en cuántos escalones: el 100, 75, 50 y 25 %.
        const double NarrowStart = 0.3;
        const double NarrowEnd = 0.7;
        const int NarrowSteps = 3;

        // Metros desde un cruce, claro o lugar en los que recupera todo su ancho.
        const double OpeningFade = 20.0;

        readonly WorldLayerPlan layer;
        readonly WorldSettings settings;
        readonly WorldRandom random;

        // Todos los puntos trazados, con el sitio al que lleva cada uno.
        readonly List<(WorldPoint Point, WorldSite Site)> network = new List<(WorldPoint, WorldSite)>();

        // Dónde acaba el camino de cada sitio.
        readonly Dictionary<WorldSite, WorldPoint> ends = new Dictionary<WorldSite, WorldPoint>();
        readonly HashSet<(WorldSite, WorldSite)> links = new HashSet<(WorldSite, WorldSite)>();

        public WorldPaths(WorldLayerPlan layer, WorldSettings settings, WorldRandom random)
        {
            this.layer = layer;
            this.settings = settings;
            this.random = random;
        }

        /// <param name="start">De donde sale la red. Puede ser uno de los sitios.</param>
        /// <param name="stops">Los que hay que unir.</param>
        public bool TryTrace(WorldSite start, List<WorldSite> stops)
        {
            var origin = new WorldPoint(start.X, start.Z);
            network.Add((origin, start));
            ends.Add(start, origin);

            var pending = new List<WorldSite>(stops);
            pending.Remove(start);
            while (pending.Count > 0)
            {
                var next = FindNearest(pending);
                pending.Remove(next);
                if (!TryConnect(next))
                {
                    return false;
                }
            }

            AddShortcut(stops);
            SetWidths();
            SetHeights();
            return true;
        }

        // Trazado

        WorldSite FindNearest(List<WorldSite> pending)
        {
            WorldSite nearest = null;
            var nearestDistance = double.MaxValue;
            foreach (var site in pending)
            {
                foreach (var (point, _) in network)
                {
                    var distance = site.SquaredDistanceTo(point.X, point.Z);
                    if (distance < nearestDistance)
                    {
                        nearest = site;
                        nearestDistance = distance;
                    }
                }
            }

            return nearest;
        }

        bool TryConnect(WorldSite site)
        {
            var order = new List<(double Distance, int Index)>(network.Count);
            for (var i = 0; i < network.Count; i++)
            {
                order.Add((site.SquaredDistanceTo(network[i].Point.X, network[i].Point.Z), i));
            }

            order.Sort();
            var firstBend = random.Range(0, ModerateBends - 1);
            var halfWidth = HalfWidth(layer.Settings.PathWidth);
            foreach (var (_, index) in order)
            {
                var (from, owner) = network[index];
                var to = FindEnd(site, from);
                if (TryCurve(from, to, halfWidth, firstBend, out var points))
                {
                    ends.Add(site, to);
                    Add(new WorldPath(site, false, halfWidth, points), owner);
                    return true;
                }
            }

            return false;
        }

        // El otro camino, entre los dos sitios más próximos que no tienen uno directo y pueden tenerlo sin ir pegado a otro.
        void AddShortcut(List<WorldSite> stops)
        {
            var pairs = new List<(double Distance, int A, int B)>();
            for (var a = 0; a < stops.Count; a++)
            {
                for (var b = a + 1; b < stops.Count; b++)
                {
                    if (!links.Contains((stops[a], stops[b])) && !links.Contains((stops[b], stops[a])))
                    {
                        pairs.Add((stops[a].SquaredDistanceTo(stops[b].X, stops[b].Z), a, b));
                    }
                }
            }

            pairs.Sort();
            var firstBend = random.Range(0, ModerateBends - 1);
            var halfWidth = HalfWidth(layer.Settings.ShortcutWidth);
            foreach (var (_, a, b) in pairs)
            {
                if (TryCurve(ends[stops[a]], ends[stops[b]], halfWidth, firstBend, out var points, isShortcut: true))
                {
                    Add(new WorldPath(stops[b], true, halfWidth, points), stops[a]);
                    return;
                }
            }
        }

        void Add(WorldPath path, WorldSite owner)
        {
            layer.Paths.Add(path);
            links.Add((owner, path.Destination));
            foreach (var point in path.Points)
            {
                network.Add((point, path.Destination));
            }
        }

        double HalfWidth(double diagonals) => diagonals * settings.PassageDiagonal / 2.0;

        // A un lugar se llega con el morro en el borde de su llano. A una brecha, al centro.
        WorldPoint FindEnd(WorldSite site, WorldPoint from)
        {
            if (!layer.Places.Contains(site))
            {
                return new WorldPoint(site.X, site.Z);
            }

            var share = (site.FlatRadius + settings.PassageSize.z / 2.0) / site.DistanceTo(from.X, from.Z);
            return new WorldPoint(site.X + (from.X - site.X) * share, site.Z + (from.Z - site.Z) * share);
        }

        bool TryCurve(WorldPoint from, WorldPoint to, double halfWidth, int firstBend, out WorldPoint[] points,
            bool isShortcut = false)
        {
            var length = Math.Sqrt(from.SquaredDistanceTo(to));
            points = null;
            for (var i = -1; i < Bends.Length; i++)
            {
                if (i == firstBend)
                {
                    continue;
                }

                // El punto de control está a media distancia: lo más cerrado queda en el centro, con este radio.
                var bend = Bends[i < 0 ? firstBend : i];
                if (length < 4.0 * Math.Abs(bend) * settings.PathRadius)
                {
                    continue;
                }

                var curve = Sample(from, to, length, bend);
                if (IsClear(curve, halfWidth) && (!isShortcut || IsApart(curve, halfWidth)))
                {
                    points = curve;
                    return true;
                }
            }

            return false;
        }

        // Curva de Bézier con un solo punto de control.
        WorldPoint[] Sample(WorldPoint from, WorldPoint to, double length, double bend)
        {
            var controlX = (from.X + to.X) / 2.0 - (to.Z - from.Z) * bend;
            var controlZ = (from.Z + to.Z) / 2.0 + (to.X - from.X) * bend;

            // Donde más separados quedan los puntos es en los extremos: esto es lo que avanza allí toda la curva.
            var fastest = 2.0 * length * Math.Sqrt(0.25 + bend * bend);
            var count = Math.Max(1, (int)Math.Ceiling(fastest / settings.PathStep));
            var points = new WorldPoint[count + 1];
            for (var i = 0; i <= count; i++)
            {
                var t = (double)i / count;
                var u = 1.0 - t;
                points[i] = new WorldPoint(u * u * from.X + 2.0 * u * t * controlX + t * t * to.X,
                    u * u * from.Z + 2.0 * u * t * controlZ + t * t * to.Z);
            }

            return points;
        }

        bool IsClear(WorldPoint[] points, double halfWidth)
        {
            var limit = settings.HalfSize - settings.BorderMargin;
            foreach (var point in points)
            {
                if (Math.Abs(point.X) > limit || Math.Abs(point.Z) > limit)
                {
                    return false;
                }
            }

            var last = points[points.Length - 1];
            foreach (var flat in layer.Flats)
            {
                // Si el camino empieza o acaba más cerca, es su origen o su destino: basta con no acercarse más.
                var clearance = flat.FlatRadius + halfWidth;
                var min = Math.Min(clearance * clearance, Math.Min(flat.SquaredDistanceTo(points[0].X, points[0].Z),
                    flat.SquaredDistanceTo(last.X, last.Z)));
                foreach (var point in points)
                {
                    if (flat.SquaredDistanceTo(point.X, point.Z) < min)
                    {
                        return false;
                    }
                }
            }

            return true;
        }

        // Que ninguno de los demás caminos lo pise, salvo cerca de sus extremos, donde se juntan.
        bool IsApart(WorldPoint[] points, double halfWidth)
        {
            var last = points[points.Length - 1];
            var end = ShortcutEnds * 2.0 * halfWidth;
            var isEverApart = false;
            foreach (var point in points)
            {
                if (point.SquaredDistanceTo(points[0]) < end * end || point.SquaredDistanceTo(last) < end * end)
                {
                    continue;
                }

                isEverApart = true;
                foreach (var path in layer.Paths)
                {
                    var min = halfWidth + path.HalfWidth;
                    foreach (var other in path.Points)
                    {
                        if (point.SquaredDistanceTo(other) < min * min)
                        {
                            return false;
                        }
                    }
                }
            }

            return isEverApart;
        }

        // Anchos

        // Después de trazar: para separar los caminos cuenta siempre el ancho entero.
        void SetWidths()
        {
            var noise = new WorldNoise(random.Range(0, int.MaxValue), settings.NarrowLength);
            var openings = FindOpenings();
            for (var i = 0; i < layer.Paths.Count; i++)
            {
                var path = layer.Paths[i];
                var line = (i + 0.5) * settings.NarrowLength;
                var traveled = 0.0;
                for (var j = 0; j < path.Points.Length; j++)
                {
                    ref var point = ref path.Points[j];
                    if (j > 0)
                    {
                        traveled += Math.Sqrt(point.SquaredDistanceTo(path.Points[j - 1]));
                    }

                    var narrowness = Narrowness(noise.At(traveled, line));
                    foreach (var (center, radius) in openings)
                    {
                        var distance = Math.Sqrt(point.SquaredDistanceTo(center)) - radius;
                        narrowness = Math.Min(narrowness, WorldHeights.Smooth(distance / OpeningFade));
                    }

                    point.HalfWidth = path.HalfWidth * (1.0 - narrowness * (1.0 - settings.NarrowestShare));
                }
            }
        }

        // Los extremos de todos los caminos: ahí hay un cruce, un claro o un lugar.
        List<(WorldPoint Center, double Radius)> FindOpenings()
        {
            var openings = new List<(WorldPoint, double)>();
            foreach (var path in layer.Paths)
            {
                AddOpening(path.Points[0], path.HalfWidth);
                AddOpening(path.Points[path.Points.Length - 1], path.HalfWidth);
            }

            return openings;

            void AddOpening(WorldPoint point, double radius)
            {
                var clearing = layer.Flats.Find(flat => flat.X == point.X && flat.Z == point.Z);
                openings.Add((point, clearing == null ? radius : Math.Max(radius, clearing.FlatRadius)));
            }
        }

        // De 0 a 1, con tramos seguidos en cada escalón y cuestas suaves entre ellos.
        static double Narrowness(double noise)
        {
            var level = Math.Min(Math.Max((noise - NarrowStart) / (NarrowEnd - NarrowStart), 0.0), 1.0) * NarrowSteps;
            var step = Math.Floor(level);
            return (step + WorldHeights.Smooth((level - step - 0.25) / 0.5)) / NarrowSteps;
        }

        // Alturas

        void SetHeights()
        {
            // En un cañón, los caminos van por el suelo y los llanos se quedan donde están.
            if (layer.Settings.IsCanyon)
            {
                foreach (var path in layer.Paths)
                {
                    for (var i = 0; i < path.Points.Length; i++)
                    {
                        path.Points[i].Height = layer.Settings.Floor;
                    }
                }

                LowerBlockedClearings();
                return;
            }

            // Los lugares sin camino suben después con la montaña. Bajo el flotador no se allana nada.
            var settled = layer.Flats.FindAll(site => !layer.Places.Contains(site) && !site.AllowsMountain);
            foreach (var place in layer.Places.FindAll(ends.ContainsKey))
            {
                // Entre dos llanos tiene que caber la cuesta del camino que los une.
                foreach (var flat in settled)
                {
                    var gap = flat.DistanceTo(place.X, place.Z) - flat.FlatRadius - place.FlatRadius
                        - 2.0 * HalfWidth(layer.Settings.PathWidth);
                    place.Height = Limit(place.Height, flat.Height, gap, settings.PathSlope);
                }

                settled.Add(place);
            }

            foreach (var path in layer.Paths)
            {
                for (var i = 0; i < path.Points.Length; i++)
                {
                    path.Points[i].Height = InitialHeight(path.Points[i], path.HalfWidth, settled);
                }
            }

            SmoothSlopes();
        }

        // Un claro sobre una meseta, si no queda sitio para la pared entre él y un camino, baja al suelo.
        void LowerBlockedClearings()
        {
            foreach (var place in layer.Places)
            {
                foreach (var path in layer.Paths)
                {
                    var min = place.FlatRadius + path.HalfWidth + settings.CanyonGap;
                    if (Array.Exists(path.Points, point => place.SquaredDistanceTo(point.X, point.Z) < min * min))
                    {
                        place.Height = layer.Settings.Floor;
                    }
                }
            }
        }

        static double Limit(double height, double other, double gap, double slope)
        {
            var rise = Math.Max(gap, 0.0) * slope;
            return Math.Min(Math.Max(height, other - rise), other + rise);
        }

        // Algo hundido en el terreno, y a la altura de cada llano al llegar a él.
        double InitialHeight(WorldPoint point, double halfWidth, List<WorldSite> flats)
        {
            var height = Math.Max(layer.BaseHeight(point.X, point.Z) - layer.Settings.PathDepth,
                layer.Settings.Floor - layer.Settings.MaxPathDepth);
            foreach (var flat in flats)
            {
                var gap = flat.DistanceTo(point.X, point.Z) - flat.FlatRadius - halfWidth;
                height = Limit(height, flat.Height, gap, settings.PathSlope);
            }

            return height;
        }

        // Baja lo que haga falta en toda la red a la vez, también entre caminos que se cruzan o van juntos.
        void SmoothSlopes()
        {
            var neighbors = FindNeighbors();
            var hasChanged = true;
            while (hasChanged)
            {
                hasChanged = false;
                foreach (var (a, b, rise) in neighbors)
                {
                    ref var first = ref layer.Paths[a.Path].Points[a.Index];
                    ref var second = ref layer.Paths[b.Path].Points[b.Index];
                    if (first.Height > second.Height + rise)
                    {
                        first.Height = second.Height + rise;
                        hasChanged = true;
                    }
                    else if (second.Height > first.Height + rise)
                    {
                        second.Height = first.Height + rise;
                        hasChanged = true;
                    }
                }
            }
        }

        // Parejas de puntos cuyos anchos se tocan, con lo que puede cambiar la altura entre ellos.
        List<((int Path, int Index) A, (int Path, int Index) B, double Rise)> FindNeighbors()
        {
            var all = new List<(int Path, int Index)>();
            for (var path = 0; path < layer.Paths.Count; path++)
            {
                for (var index = 0; index < layer.Paths[path].Points.Length; index++)
                {
                    all.Add((path, index));
                }
            }

            var neighbors = new List<((int, int), (int, int), double)>();
            for (var i = 0; i < all.Count; i++)
            {
                var first = layer.Paths[all[i].Path];
                for (var j = i + 1; j < all.Count; j++)
                {
                    var second = layer.Paths[all[j].Path];
                    var reach = first.HalfWidth + second.HalfWidth;
                    var distance = first.Points[all[i].Index].SquaredDistanceTo(second.Points[all[j].Index]);
                    if (distance <= reach * reach)
                    {
                        neighbors.Add((all[i], all[j], Math.Sqrt(distance) * settings.PathSlope));
                    }
                }
            }

            return neighbors;
        }
    }
}
