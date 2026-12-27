using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace Submarine.World
{
    /// <summary>
    /// Altura del fondo de cada capa, en una rejilla. La malla, la colisión y lo que se apoya en el suelo salen de ella.
    /// Mismas reglas que el plano: sin física ni trigonometría, para que todos los equipos saquen lo mismo.
    /// </summary>
    public sealed class WorldHeights
    {
        /// <summary>Metros entre dos alturas.</summary>
        public const int CellSize = 2;

        enum Noise { Medium = 1, Fine, Wall, PathEdge, Unevenness }

        // En el suelo de un cañón, parte del ruido que hay en las mesetas.
        const double CanyonFloorNoise = 0.5;
        const double WallNoiseWidth = 30.0;

        // Lo que se hunden como mucho los surcos de una pared.
        const double WallGullies = 4.0;

        // Metros que entra y sale una pared por cada metro de desigualdad del suelo: en vertical, en ella no se notaría.
        const double WallUnevenness = 3.0;

        // Metros alrededor de lo construido en los que la desigualdad llega a la suya.
        const double UnevennessFade = 4.0;

        // Metros a cada lado del borde de un camino en los que se pierde la arena clara.
        const double ClarityFade = 4.0;

        // Lo que entra y sale ese borde como mucho, y cada cuántos metros: si no, un camino parece una carretera.
        const double PathEdgeRoughness = 5.0;
        const double PathEdgeWidth = 11.0;

        // Metros por debajo del tope de las montañas en los que empiezan a frenarse.
        const double CapReach = 40.0;

        // Lo que baja como mucho un risco: rompe la meseta que deja el tope.
        const double Crags = 25.0;

        // Hueco de un portal: radio, metros por debajo de él y los que sube la ladera por metro al alejarse.
        const double PortalClearing = 25.0;
        const double PortalDrop = 20.0;

        const double PortalSlope = 4.0;

        // Lo que sobresale como mucho ese llano, los metros en los que se une a la ladera y los que deja a un camino o a otro llano.
        const double LedgeRoughness = 16.0;
        const double LedgeFade = 16.0;
        const double LedgeClearance = 5.0;

        // Bajo el flotador, lo que se ensancha como mucho el hueco y lo que sube su ladera por metro.
        const double FloatRoughness = 45.0;
        const double FloatSlope = 2.0;

        // Metros a cada lado de un camino antes de que suba el terreno: más que la diagonal de una celda, para que ningún triángulo lo pise.
        const double PathMargin = 1.5 * CellSize;

        // Lo que sube como mucho una ladera por metro entre dos puntos vecinos. Con los dos ejes a la vez no llega a 88 grados.
        const double MaxCliffSlope = 20.0;

        const int CheckedEvery = 10;

        readonly WorldPlan plan;
        readonly WorldSettings settings;
        readonly float[][] heights;
        readonly float[][] clarities;

        public WorldHeights(WorldPlan plan, WorldSettings settings)
        {
            this.plan = plan;
            this.settings = settings;
            Side = 2 * settings.HalfSize / CellSize + 1;
            heights = new float[plan.Layers.Length][];
            clarities = new float[plan.Layers.Length][];
            for (var layer = 0; layer < plan.Layers.Length; layer++)
            {
                heights[layer] = new float[Side * Side];
                clarities[layer] = new float[Side * Side];
                if (plan.Layers[layer].Settings.IsCanyon)
                {
                    FillCanyon(layer);
                }
                else
                {
                    FillOpen(layer);
                }
            }

            Check = ComputeCheck();
        }

        /// <summary>Alturas por lado de la rejilla.</summary>
        public int Side { get; }

        /// <summary>La del plano, con las alturas.</summary>
        public int Check { get; }

        /// <summary>La de un punto de la rejilla.</summary>
        public float At(int layer, int column, int row) => heights[layer][row * Side + column];

        /// <summary>De 0 a 1, lo clara que es la arena en un punto de la rejilla.</summary>
        public float ClarityAt(int layer, int column, int row) => clarities[layer][row * Side + column];

        /// <summary>La del suelo, sobre los mismos triángulos que la malla.</summary>
        public float Height(int layer, float x, float z)
        {
            Locate(layer, x, z, out var corner, out var slopeX, out var slopeZ, out var shareX, out var shareZ);
            return corner + slopeX * shareX + slopeZ * shareZ;
        }

        /// <summary>Metros que sube el suelo por metro.</summary>
        public float Slope(int layer, float x, float z)
        {
            Locate(layer, x, z, out _, out var slopeX, out var slopeZ, out _, out _);
            return (float)Math.Sqrt(slopeX * slopeX + slopeZ * slopeZ) / CellSize;
        }

        // Las pendientes, por celda. La diagonal de cada celda va de su esquina menor a la mayor.
        void Locate(int layer, float x, float z, out float corner, out float slopeX, out float slopeZ,
            out float shareX, out float shareZ)
        {
            x = (x + settings.HalfSize) / CellSize;
            z = (z + settings.HalfSize) / CellSize;
            var column = Math.Min(Math.Max((int)x, 0), Side - 2);
            var row = Math.Min(Math.Max((int)z, 0), Side - 2);
            shareX = x - column;
            shareZ = z - row;
            corner = At(layer, column, row);
            var opposite = At(layer, column + 1, row + 1);
            if (shareX > shareZ)
            {
                var side = At(layer, column + 1, row);
                slopeX = side - corner;
                slopeZ = opposite - side;
            }
            else
            {
                var side = At(layer, column, row + 1);
                slopeX = opposite - side;
                slopeZ = side - corner;
            }
        }

        // Capa abierta

        void FillOpen(int index)
        {
            var layer = plan.Layers[index];
            var relief = new Relief(plan, index, settings);
            var clearings = FindClearings(layer);
            var hollows = index == 0 ? plan.Hollows : new List<WorldSite>();
            Parallel.For(0, Side, row =>
            {
                var z = ToMeters(row);
                for (var column = 0; column < Side; column++)
                {
                    var x = ToMeters(column);
                    var (height, ledgeLimit, toOthers, toWidePath) = MeasureSurface(layer, relief, settings, x, z);
                    height = AddLedges(layer, relief, height, x, z, ledgeLimit, toOthers);
                    height = Math.Min(height, CutAt(layer, index, relief, settings, x, z));
                    foreach (var hollow in hollows)
                    {
                        var share = Smooth(1.0 - hollow.DistanceTo(x, z) / hollow.FlatRadius);
                        height += (settings.HollowHeight - hollow.Height) * share;
                    }

                    height += relief.UnevennessAt(x, z) * ShareOfUnevenness(layer, x, z);
                    Store(index, column, row, height, Clarity(clearings, toWidePath, x, z, relief.PathEdgeAt(x, z)));
                }
            });

            LimitCliffs(heights[index]);
        }

        // Baja lo que sube demasiado deprisa desde un punto vecino. Nunca sube nada: con una pasada en cada sentido basta.
        void LimitCliffs(float[] layer)
        {
            const float straight = (float)(MaxCliffSlope * CellSize);
            var diagonal = (float)(MaxCliffSlope * CellSize * Math.Sqrt(2.0));
            for (var i = 0; i < layer.Length; i++)
            {
                LimitFrom(i, -1);
            }

            for (var i = layer.Length - 1; i >= 0; i--)
            {
                LimitFrom(i, 1);
            }

            // Desde los cuatro vecinos por los que ya ha pasado.
            void LimitFrom(int i, int step)
            {
                int column = i % Side, row = i / Side;
                Limit(column + step, row, straight);
                Limit(column - step, row + step, diagonal);
                Limit(column, row + step, straight);
                Limit(column + step, row + step, diagonal);

                void Limit(int otherColumn, int otherRow, float rise)
                {
                    if (otherColumn >= 0 && otherColumn < Side && otherRow >= 0 && otherRow < Side)
                    {
                        layer[i] = Math.Min(layer[i], layer[otherRow * Side + otherColumn] + rise);
                    }
                }
            }
        }

        /// <summary>En una capa abierta, la del terreno con su montaña, sin lo que se allana o rebaja en ella.</summary>
        internal static double SurfaceAt(WorldPlan plan, int layer, WorldSettings settings, double x, double z)
        {
            return MeasureSurface(plan.Layers[layer], new Relief(plan, layer, settings), settings, x, z).Height;
        }

        /// <summary>En una capa abierta, lo más alto que puede quedar el suelo de un naufragio sin cerrar un camino o llano cercano.</summary>
        internal static double LedgeLimitAt(WorldPlan plan, int layer, WorldSettings settings, double x, double z)
        {
            return MeasureSurface(plan.Layers[layer], new Relief(plan, layer, settings), settings, x, z).LedgeLimit;
        }

        /// <summary>En una capa abierta, lo más alto que puede llegar el terreno para dejar sitio a los portales y al flotador.</summary>
        internal static double CutAt(WorldPlan plan, int layer, WorldSettings settings, double x, double z)
        {
            return CutAt(plan.Layers[layer], layer, new Relief(plan, layer, settings), settings, x, z);
        }

        // ToOthers, los metros al camino o llano más cercano.
        static (double Height, double LedgeLimit, double ToOthers, double ToWidePath) MeasureSurface(WorldLayerPlan layer,
            Relief relief, WorldSettings settings, double x, double z)
        {
            var natural = layer.BaseHeight(x, z) + relief.NoiseAt(x, z) + relief.BorderAt(x, z);
            var (toPath, toWidePath) = MeasureToPath(layer, x, z);
            var paths = new Bounds(settings.JoinSlope);
            paths.Add(GetPathHeight(layer, x, z), toPath - PathMargin);

            var flats = new Bounds(settings.JoinSlope);
            foreach (var flat in layer.Flats)
            {
                if (!flat.AllowsMountain)
                {
                    flats.Add(flat.Height, flat.DistanceTo(x, z) - flat.FlatRadius);
                }
            }

            // Los llanos mandan sobre los caminos.
            var toFlat = DistanceToFlat(layer, x, z);
            var low = flats.Fit(paths.Fit(natural));
            var height = AddMountain(layer, relief, settings, low, x, z, toWidePath, toFlat);
            var ledgeLimit = low + Math.Max(Math.Min(toPath - settings.MountainShoulder, toFlat), 0.0) * settings.LedgeSlope;
            return (height, ledgeLimit, Math.Min(toPath, toFlat), toWidePath);
        }

        static double AddMountain(WorldLayerPlan layer, Relief relief, WorldSettings settings, double height, double x, double z,
            double toWidePath, double toFlat)
        {
            // Solo aleja la ladera, para que su pie no salga recto: nunca pisa un camino.
            var wall = relief.WallAt(x, z);
            var inset = wall * settings.CanyonWallRoughness + relief.GulliesAt(x, z) * WallGullies;
            var share = layer.MountainShare(x, z, toWidePath - inset, toFlat - inset);
            return Cap(height + share * settings.Mountains.Height, settings.MountainCeiling) - wall * Math.Min(Crags, settings.Mountains.Height) * share;
        }

        // El suelo de cada naufragio, unido a la ladera con un borde irregular.
        static double AddLedges(WorldLayerPlan layer, Relief relief, double height, double x, double z, double limit,
            double toOthers)
        {
            // Donde la ladera ya pasa del límite, basta con no subirla más.
            limit = Math.Max(limit, height);
            foreach (var place in layer.Places)
            {
                if (place.AllowsMountain)
                {
                    var edge = LedgeRadius(place) + relief.WallAt(x, z) * LedgeRoughness;
                    var share = Smooth(1.0 - (place.DistanceTo(x, z) - edge) / LedgeFade) * Smooth(toOthers / LedgeClearance);
                    height += (Math.Min(place.Height, limit) - height) * share;
                }
            }

            return height;
        }

        static double CutAt(WorldLayerPlan layer, int index, Relief relief, WorldSettings settings, double x, double z)
        {
            var height = double.MaxValue;
            foreach (var portal in layer.Portals)
            {
                height = Math.Min(height, portal.Height + PortalCut(portal.DistanceTo(x, z)));
            }

            // El flotador está en la primera capa.
            if (index == 0)
            {
                var center = settings.FloatPosition;
                var distance = Math.Sqrt((x - center.x) * (x - center.x) + (z - center.y) * (z - center.y));
                var edge = settings.FloatRadius + relief.WallAt(x, z) * FloatRoughness + relief.GulliesAt(x, z) * WallGullies;
                height = Math.Min(height, settings.FloatGroundTop + Math.Max(distance - edge, 0.0) * FloatSlope);
            }

            return height;
        }

        /// <summary>Radio llano seguro alrededor de un naufragio apoyado en la montaña. Una celda menos que su claro.</summary>
        internal static double LedgeRadius(WorldSite wreck) => wreck.FlatRadius - CellSize;

        /// <summary>Metros por encima de un portal a los que puede llegar el terreno a esa distancia de él.</summary>
        internal static double PortalCut(double distance) => Math.Max(distance - PortalClearing, 0.0) * PortalSlope - PortalDrop;

        // Se acerca al tope sin tocarlo y sin arista.
        static double Cap(double height, double ceiling)
        {
            var start = ceiling - CapReach;
            var excess = (height - start) / CapReach;
            return excess <= 0.0 ? height : start + CapReach * excess / (1.0 + excess);
        }

        // Cañón

        // Suelo o meseta, con una pared entre los dos. Su forma sale de la distancia al borde de las mesetas.
        void FillCanyon(int index)
        {
            var layer = plan.Layers[index];
            var relief = new Relief(plan, index, settings);
            var clearings = FindClearings(layer);
            var edges = new double[Side * Side];
            var toFlat = new double[Side * Side];
            Parallel.For(0, Side, row =>
            {
                var z = ToMeters(row);
                for (var column = 0; column < Side; column++)
                {
                    var x = ToMeters(column);
                    var (toPath, toWidePath) = MeasureToPath(layer, x, z);
                    var toLow = toPath;
                    var toHigh = double.MaxValue;
                    foreach (var flat in layer.Flats)
                    {
                        var distance = flat.DistanceTo(x, z) - flat.FlatRadius;
                        if (flat.Height > layer.Settings.Floor)
                        {
                            toHigh = Math.Min(toHigh, distance);
                        }
                        else
                        {
                            toLow = Math.Min(toLow, distance);
                        }
                    }

                    // Más o menos en metros: así se puede comparar con las distancias.
                    var edge = layer.Plateau(x, z) * layer.Settings.BroadNoise.Width;
                    edge = Math.Max(edge, settings.CanyonMargin - toHigh);
                    var margin = settings.CanyonMargin + relief.WallAt(x, z) * settings.CanyonWallRoughness;
                    edges[row * Side + column] = Math.Min(edge, toLow - margin);
                    toFlat[row * Side + column] = Math.Min(toLow, toHigh);
                    Store(index, column, row, 0.0, Clarity(clearings, toWidePath, x, z, relief.PathEdgeAt(x, z)));
                }
            });

            var toEdge = MeasureToEdge(edges);
            Parallel.For(0, Side, row =>
            {
                var z = ToMeters(row);
                for (var column = 0; column < Side; column++)
                {
                    var x = ToMeters(column);
                    var i = row * Side + column;
                    var fade = Smooth(toFlat[i] / (settings.CanyonWallWidth / 2.0));
                    var unevenness = relief.UnevennessAt(x, z) * ShareOfUnevenness(layer, x, z);
                    var fromCenter = (edges[i] > 0.0 ? toEdge[i] : -toEdge[i])
                        + (unevenness * WallUnevenness - relief.GulliesAt(x, z) * WallGullies) * fade;
                    var share = Math.Min(Math.Max(0.5 + fromCenter / settings.CanyonWallWidth, 0.0), 1.0);
                    var noise = relief.NoiseAt(x, z) * (CanyonFloorNoise + (1.0 - CanyonFloorNoise) * share);
                    heights[index][i] = (float)(layer.Settings.Floor + share * layer.Settings.BroadNoise.Height
                        + (noise + relief.BorderAt(x, z)) * fade + unevenness);
                }
            });
        }

        // Metros de cada punto al sitio más cercano en el que el valor cruza el cero, hasta media pared.
        double[] MeasureToEdge(double[] values)
        {
            var reach = settings.CanyonWallWidth / 2.0;
            var squared = new double[values.Length];
            Array.Fill(squared, reach * reach);
            for (var row = 0; row < Side; row++)
            {
                for (var column = 0; column < Side; column++)
                {
                    var i = row * Side + column;
                    if (column < Side - 1 && values[i] > 0.0 != values[i + 1] > 0.0)
                    {
                        Mark(column + values[i] / (values[i] - values[i + 1]), row);
                    }

                    if (row < Side - 1 && values[i] > 0.0 != values[i + Side] > 0.0)
                    {
                        Mark(column, row + values[i] / (values[i] - values[i + Side]));
                    }
                }
            }

            for (var i = 0; i < squared.Length; i++)
            {
                squared[i] = Math.Sqrt(squared[i]);
            }

            return squared;

            void Mark(double column, double row)
            {
                var cells = reach / CellSize;
                var lastRow = Math.Min((int)(row + cells), Side - 1);
                var lastColumn = Math.Min((int)(column + cells), Side - 1);
                for (var z = Math.Max((int)Math.Ceiling(row - cells), 0); z <= lastRow; z++)
                {
                    for (var x = Math.Max((int)Math.Ceiling(column - cells), 0); x <= lastColumn; x++)
                    {
                        var distance = ((x - column) * (x - column) + (z - row) * (z - row)) * CellSize * CellSize;
                        squared[z * Side + x] = Math.Min(squared[z * Side + x], distance);
                    }
                }
            }
        }

        /// <summary>Metros al borde del llano más cercano que aparta la montaña, negativos dentro.</summary>
        internal static double DistanceToFlat(WorldLayerPlan layer, double x, double z)
        {
            var nearest = double.MaxValue;
            foreach (var flat in layer.Flats)
            {
                if (!flat.AllowsMountain)
                {
                    nearest = Math.Min(nearest, flat.DistanceTo(x, z) - flat.FlatRadius);
                }
            }

            return nearest;
        }

        // Caminos

        /// <summary>Metros al borde del camino más cercano, negativos dentro.</summary>
        internal static double DistanceToPath(WorldLayerPlan layer, double x, double z) => MeasureToPath(layer, x, z).ToEdge;

        internal static double DistanceToPath(WorldPath path, double x, double z) => MeasureToPath(path, x, z).ToEdge;

        /// <summary>
        /// ToEdge, los metros de verdad. ToWide, los que habría si el camino no se estrechara: junto a un tramo estrecho
        /// crece más deprisa. Con ella la montaña y la arena se acercan en la misma proporción que el ancho.
        /// </summary>
        internal static (double ToEdge, double ToWide) MeasureToPath(WorldLayerPlan layer, double x, double z)
        {
            double toEdge = double.MaxValue, toWide = double.MaxValue;
            foreach (var path in layer.Paths)
            {
                var measure = MeasureToPath(path, x, z);
                toEdge = Math.Min(toEdge, measure.ToEdge);
                toWide = Math.Min(toWide, measure.ToWide);
            }

            return (toEdge, toWide);
        }

        static (double ToEdge, double ToWide) MeasureToPath(WorldPath path, double x, double z)
        {
            var toEdge = double.MaxValue;
            var wide = double.MaxValue;
            foreach (var point in path.Points)
            {
                var squared = (point.X - x) * (point.X - x) + (point.Z - z) * (point.Z - z);
                var scale = path.HalfWidth / point.HalfWidth;
                wide = Math.Min(wide, squared * scale * scale);

                // La raíz, solo si puede quedar más cerca que el mejor.
                var reach = toEdge + path.HalfWidth;
                if (squared < reach * reach)
                {
                    toEdge = Math.Min(toEdge, Math.Sqrt(squared) - point.HalfWidth);
                }
            }

            return (toEdge, Math.Sqrt(wide) - path.HalfWidth);
        }

        // Media de los puntos casi igual de cercanos: en un cruce, o entre dos caminos, no deja escalón.
        static double GetPathHeight(WorldLayerPlan layer, double x, double z)
        {
            var nearest = double.MaxValue;
            foreach (var path in layer.Paths)
            {
                foreach (var point in path.Points)
                {
                    nearest = Math.Min(nearest, (point.X - x) * (point.X - x) + (point.Z - z) * (point.Z - z));
                }
            }

            nearest = Math.Sqrt(nearest);
            var total = 0.0;
            var height = 0.0;
            foreach (var path in layer.Paths)
            {
                var reach = nearest + path.HalfWidth;
                foreach (var point in path.Points)
                {
                    var squared = (point.X - x) * (point.X - x) + (point.Z - z) * (point.Z - z);
                    if (squared < reach * reach)
                    {
                        var weight = (reach - Math.Sqrt(squared)) / path.HalfWidth;
                        weight *= weight;
                        total += weight;
                        height += point.Height * weight;
                    }
                }
            }

            return height / total;
        }

        // Los llanos de los que sale o a los que llega un camino por su centro: el del muelle y los de las brechas.
        static List<WorldSite> FindClearings(WorldLayerPlan layer)
        {
            return layer.Flats.FindAll(flat => layer.Paths.Exists(path =>
                IsCenter(flat, path.Points[0]) || IsCenter(flat, path.Points[path.Points.Length - 1])));

            bool IsCenter(WorldSite flat, WorldPoint point) => flat.X == point.X && flat.Z == point.Z;
        }

        static double Clarity(List<WorldSite> clearings, double toPath, double x, double z, double edge)
        {
            var distance = toPath;
            foreach (var clearing in clearings)
            {
                distance = Math.Min(distance, clearing.DistanceTo(x, z) - clearing.FlatRadius);
            }

            return Smooth(0.5 - (distance + edge) / (2.0 * ClarityFade));
        }

        // Varios

        // De 0, en lo construido, a 1.
        static double ShareOfUnevenness(WorldLayerPlan layer, double x, double z)
        {
            var share = 1.0;
            foreach (var flat in layer.Flats)
            {
                if (flat.BuiltRadius > 0.0)
                {
                    share = Math.Min(share, Smooth((flat.DistanceTo(x, z) - flat.BuiltRadius) / UnevennessFade));
                }
            }

            return share;
        }

        double ToMeters(int index) => index * CellSize - settings.HalfSize;

        void Store(int layer, int column, int row, double height, double clarity)
        {
            heights[layer][row * Side + column] = (float)height;
            clarities[layer][row * Side + column] = (float)clarity;
        }

        /// <summary>De 0 a 1, sin esquinas al empezar ni al acabar.</summary>
        internal static double Smooth(double share)
        {
            share = Math.Min(Math.Max(share, 0.0), 1.0);
            return share * share * (3.0 - 2.0 * share);
        }

        int ComputeCheck()
        {
            var check = plan.Check;
            foreach (var layer in heights)
            {
                for (var i = 0; i < layer.Length; i += CheckedEvery)
                {
                    check = WorldRandom.Hash(check, WorldRandom.Round(layer[i]));
                }
            }

            return check;
        }

        // Entre qué alturas queda el terreno para unirse sin escalones a lo que tiene cerca.
        struct Bounds
        {
            readonly double slope;
            double min, max;

            public Bounds(double slope)
            {
                this.slope = slope;
                min = double.MinValue;
                max = double.MaxValue;
            }

            /// <summary>Dentro de un llano o camino, su altura. Fuera, tan cerca de ella como pida la cuesta.</summary>
            public void Add(double height, double distance)
            {
                var rise = Math.Max(distance, 0.0) * slope;
                min = Math.Max(min, height - rise);
                max = Math.Min(max, height + rise);
            }

            public double Fit(double height) => Math.Min(Math.Max(height, min), max);
        }

        // Lo que se suma a la forma de una capa.
        readonly struct Relief
        {
            readonly WorldLayerSettings layer;
            readonly WorldNoise medium, fine, wall, pathEdge, unevenness;
            readonly double halfSize, borderWidth, unevennessHeight;

            public Relief(WorldPlan plan, int index, WorldSettings settings)
            {
                layer = plan.Layers[index].Settings;
                medium = Create(Noise.Medium, layer.MediumNoise.Width);
                fine = Create(Noise.Fine, layer.FineNoise.Width);
                wall = Create(Noise.Wall, WallNoiseWidth);
                pathEdge = Create(Noise.PathEdge, PathEdgeWidth);
                unevenness = Create(Noise.Unevenness, settings.Unevenness.Width);
                unevennessHeight = settings.Unevenness.Height;
                halfSize = settings.HalfSize;
                borderWidth = settings.BorderWidth;

                WorldNoise Create(Noise kind, double width)
                {
                    return new WorldNoise(WorldRandom.Hash(plan.NoiseSeed, index, (int)kind), width);
                }
            }

            public double NoiseAt(double x, double z)
            {
                return medium.At(x, z) * layer.MediumNoise.Height + fine.At(x, z) * layer.FineNoise.Height;
            }

            public double WallAt(double x, double z) => wall.At(x, z);

            /// <summary>Metros que se mete en el camino la arena oscura, o los que sale la clara.</summary>
            public double PathEdgeAt(double x, double z) => (pathEdge.At(x, z) * 2.0 - 1.0) * PathEdgeRoughness;

            public double GulliesAt(double x, double z) => fine.At(x, z);

            /// <summary>Metros por encima o por debajo de lo demás.</summary>
            public double UnevennessAt(double x, double z) => (unevenness.At(x, z) - 0.5) * unevennessHeight;

            public double BorderAt(double x, double z)
            {
                var toBorder = halfSize - Math.Max(Math.Abs(x), Math.Abs(z));
                return Smooth(1.0 - toBorder / borderWidth) * layer.BorderRise;
            }
        }
    }
}
