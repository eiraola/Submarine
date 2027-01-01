using System;
using System.Collections.Generic;
using Submarine.Piloting;

namespace Submarine.World
{
    /// <summary>El mapa de una semilla, solo con datos. Lo crea <see cref="WorldPlanner"/> y después no cambia.</summary>
    public sealed class WorldPlan
    {
        public WorldPlan(int seed, int attempt, WorldSettings settings)
        {
            Seed = seed;
            Attempt = attempt;
            NoiseSeed = WorldRandom.Hash(seed, attempt);
            Layers = new WorldLayerPlan[settings.Layers.Count];
            for (var i = 0; i < Layers.Length; i++)
            {
                var above = i == 0 ? new List<WorldSite>() : Layers[i - 1].FloorBreaches;
                Layers[i] = new WorldLayerPlan(settings.Layers[i], settings, WorldRandom.Hash(NoiseSeed, i), above);
            }
        }

        public int Seed { get; }

        /// <summary>Desde 0. Los anteriores no valían.</summary>
        public int Attempt { get; }

        /// <summary>De la que salen los sorteos y el relieve de este intento.</summary>
        public int NoiseSeed { get; }
        public WorldLayerPlan[] Layers { get; }

        /// <summary>Cuál de sus prefabs le toca al naufragio inicial.</summary>
        public int InitialWreckVariant { get; internal set; }

        /// <summary>Solo en la primera capa.</summary>
        public List<WorldSite> Hollows { get; } = new List<WorldSite>();

        /// <summary>Lo que detecta el radar en cada fosa, siempre en el mismo orden.</summary>
        public List<WorldContact> Contacts { get; } = new List<WorldContact>();

        /// <summary>Resume el mapa: dos equipos con la misma cifra tienen el mismo.</summary>
        public int Check { get; internal set; }
    }

    public sealed class WorldLayerPlan
    {
        // Entre qué valores del ruido crece una montaña: casi nunca sale de ellos.
        const double MountainStart = 0.2;
        const double MountainEnd = 0.8;

        readonly WorldSettings world;
        readonly WorldNoise broadNoise, mountainNoise;

        // Si no, el centro del mapa caería siempre en el mismo punto del ruido, el que vale la mitad.
        readonly double mountainX, mountainZ;

        /// <param name="ceilingBreaches">Las del suelo de la capa de encima: son las mismas.</param>
        public WorldLayerPlan(WorldLayerSettings settings, WorldSettings world, int seed, List<WorldSite> ceilingBreaches)
        {
            Settings = settings;
            CeilingBreaches = ceilingBreaches;
            this.world = world;
            broadNoise = new WorldNoise(seed, settings.BroadNoise.Width);
            mountainNoise = new WorldNoise(WorldRandom.Hash(seed, 1), world.Mountains.Width);
            var random = new WorldRandom(WorldRandom.Hash(seed, 2));
            mountainX = random.Unit() * world.Mountains.Width;
            mountainZ = random.Unit() * world.Mountains.Width;
        }

        public WorldLayerSettings Settings { get; }

        /// <summary>Por las que se vuelve a la capa de encima. Ninguna en la primera.</summary>
        public List<WorldSite> CeilingBreaches { get; }

        /// <summary>Por las que se baja a la siguiente. Ninguna en la última.</summary>
        public List<WorldSite> FloorBreaches { get; } = new List<WorldSite>();

        /// <summary>En el orden de la tabla de la capa.</summary>
        public List<WorldSite> Places { get; } = new List<WorldSite>();
        public List<WorldSite> Portals { get; } = new List<WorldSite>();

        /// <summary>El de un lugar en este mapa.</summary>
        public Place PrefabOf(int place) => Settings.Places[place].Prefabs[Places[place].Variant];

        /// <summary>Todo lo que allana el terreno, menos los caminos: muelle, brechas, depresiones y lugares. También, sin allanarlo, el sitio del flotador.</summary>
        public List<WorldSite> Flats { get; } = new List<WorldSite>();
        public List<WorldPath> Paths { get; } = new List<WorldPath>();

        /// <summary>Altura del terreno solo con el ruido ancho, antes de caminos y llanos.</summary>
        public double BaseHeight(double x, double z)
        {
            var share = Settings.IsCanyon ? (Plateau(x, z) > 0.0 ? 1.0 : 0.0) : broadNoise.At(x, z);
            return Settings.Floor + share * Settings.BroadNoise.Height;
        }

        /// <summary>De 0 a 1, la parte de su altura que sube la montaña en un punto. 0 en caminos y llanos.</summary>
        /// <param name="toPath">Metros al camino más cercano según <see cref="WorldHeights.MeasureToPath"/>, sin estrechar.</param>
        /// <param name="toFlat">Metros al borde del llano más cercano, negativos dentro.</param>
        public double MountainShare(double x, double z, double toPath, double toFlat)
        {
            var noise = (mountainNoise.At(x + mountainX, z + mountainZ) - MountainStart) / (MountainEnd - MountainStart);
            var distance = Math.Min(toPath - world.MountainShoulder, toFlat);
            return Math.Min(Math.Max(noise, 0.0), 1.0) * WorldHeights.Smooth(distance / world.MountainFade);
        }

        /// <summary>En un cañón: positivo en las mesetas, negativo en el suelo y cero en el borde.</summary>
        public double Plateau(double x, double z) => broadNoise.At(x, z) - Settings.PlateauLevel;
    }

    /// <summary>Un punto elegido en la rejilla, con el llano que lo rodea.</summary>
    public sealed class WorldSite
    {
        public WorldSite(int x, int z)
        {
            X = x;
            Z = z;
        }

        public int X { get; }
        public int Z { get; }

        /// <summary>La del llano, o la de un portal.</summary>
        public double Height { get; internal set; }
        public double Width { get; internal set; }
        public double FlatRadius { get; internal set; }

        /// <summary>Hasta aquí el llano es liso del todo, sin desigualdad. 0 si no hay nada apoyado.</summary>
        public double BuiltRadius { get; internal set; }

        /// <summary>La montaña no baja al acercarse: un naufragio se apoya encima de ella y el flotador queda suspendido.</summary>
        public bool AllowsMountain { get; internal set; }

        /// <summary>Hacia dónde mira, con largo 1. Solo en los lugares.</summary>
        public double DirectionX { get; internal set; }
        public double DirectionZ { get; internal set; }

        /// <summary>Cuál de los prefabs de su tipo le toca. Solo en los lugares.</summary>
        public int Variant { get; internal set; }

        /// <summary>Metros que ha habido que bajar sus separaciones para que cupiera.</summary>
        public int Reduction { get; internal set; }

        public double DistanceTo(double x, double z) => Math.Sqrt(SquaredDistanceTo(x, z));

        public double SquaredDistanceTo(double x, double z) => (X - x) * (X - x) + (Z - z) * (Z - z);
    }

    public sealed class WorldPath
    {
        public WorldPath(WorldSite destination, bool isShortcut, double halfWidth, WorldPoint[] points)
        {
            Destination = destination;
            IsShortcut = isShortcut;
            HalfWidth = halfWidth;
            Points = points;
        }

        /// <summary>El primer lugar que se encuentra por él.</summary>
        public WorldSite Destination { get; }
        public bool IsShortcut { get; }

        /// <summary>Donde no se estrecha.</summary>
        public double HalfWidth { get; }

        /// <summary>Del cruce a su destino.</summary>
        public WorldPoint[] Points { get; }
    }

    public struct WorldPoint
    {
        public double X, Z, Height;

        /// <summary>La de su camino en este punto.</summary>
        public double HalfWidth;

        public WorldPoint(double x, double z)
        {
            X = x;
            Z = z;
            Height = 0.0;
            HalfWidth = 0.0;
        }

        public double SquaredDistanceTo(WorldPoint other)
        {
            return (X - other.X) * (X - other.X) + (Z - other.Z) * (Z - other.Z);
        }
    }

    public readonly struct WorldContact
    {
        public readonly int Layer;
        public readonly RadarShape Shape;
        public readonly double Width, X, Height, Z;

        public WorldContact(int layer, RadarShape shape, double width, double x, double height, double z)
        {
            Layer = layer;
            Shape = shape;
            Width = width;
            X = x;
            Height = height;
            Z = z;
        }
    }
}
