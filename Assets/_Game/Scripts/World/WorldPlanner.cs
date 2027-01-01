using System;
using System.Collections.Generic;
using Submarine.Piloting;
using UnityEngine;

namespace Submarine.World
{
    /// <summary>
    /// Coloca brechas, lugares, depresiones y portales, y une con caminos lo que los lleva.
    /// Sin física, reloj ni trigonometría: todos los equipos sacan el mismo mapa de la misma semilla.
    /// </summary>
    public sealed class WorldPlanner
    {
        // Cada tarea, con su propio azar.
        enum Task { Breaches = 1, Places, Hollows, Portals, Paths, Variants }

        // Metros de un portal a la montaña que tiene debajo.
        const double PortalLift = 35.0;

        readonly WorldSettings settings;
        readonly WorldPlan plan;
        readonly WorldSite dock = new WorldSite(0, 0);
        readonly WorldSite initialFloat;

        WorldPlanner(int seed, int attempt, WorldSettings settings)
        {
            this.settings = settings;
            plan = new WorldPlan(seed, attempt, settings);
            initialFloat = new WorldSite(settings.FloatPosition.x, settings.FloatPosition.y);
        }

        /// <summary>El primer intento válido.</summary>
        public static WorldPlan Create(int seed, WorldSettings settings)
        {
            for (var attempt = 0; attempt < settings.MaxAttempts; attempt++)
            {
                var planner = new WorldPlanner(seed, attempt, settings);
                if (planner.TryBuild())
                {
                    return planner.plan;
                }
            }

            throw new InvalidOperationException($"La semilla {seed} no da ningún mapa válido.");
        }

        bool TryBuild()
        {
            for (var layer = 0; layer < plan.Layers.Length; layer++)
            {
                if (!TryPlaceLayer(layer))
                {
                    return false;
                }
            }

            ChooseVariants();
            ListContacts();
            plan.Check = ComputeCheck();
            return true;
        }

        // El primero de cada lista de prefabs, al azar. Los demás del mapa, el siguiente de la lista: dos seguidos nunca son iguales.
        // Los naufragios medianos, los pequeños y el inicial comparten la suya, que empieza en el inicial.
        void ChooseVariants()
        {
            var initial = settings.InitialWreckPrefabs;
            plan.InitialWreckVariant = (int)RandomFor(Task.Variants, 1).Next(initial.Count);
            var last = new Dictionary<Place, int> { { initial[0], plan.InitialWreckVariant } };

            // Un sorteo por tipo, lo use o no: así los de las bases no dependen de qué otros lugares comparten lista.
            var random = RandomFor(Task.Variants, 0);
            var types = new HashSet<string>();
            foreach (var layer in plan.Layers)
            {
                for (var i = 0; i < layer.Places.Count; i++)
                {
                    var type = layer.Settings.Places[i];
                    var count = type.Prefabs.Count;
                    var drawn = types.Add(type.Name) ? (int)random.Next(count) : 0;
                    var variant = last.TryGetValue(type.Prefabs[0], out var previous) ? (previous + 1) % count : drawn;
                    last[type.Prefabs[0]] = variant;
                    layer.Places[i].Variant = variant;
                }
            }
        }

        bool TryPlaceLayer(int layer)
        {
            if (!TryPlaceBreaches(layer))
            {
                return false;
            }

            // El muelle, el flotador y las depresiones son de la primera capa. En las demás se sale del claro de una brecha.
            var isFirst = layer == 0;
            var target = plan.Layers[layer];
            AddFixedFlats(layer);

            // Los sitios que cuentan al repartir: brechas y lugares.
            var anchors = new List<WorldSite>(target.CeilingBreaches);
            anchors.AddRange(target.FloorBreaches);
            var breachCount = anchors.Count;
            if (isFirst)
            {
                anchors.Add(initialFloat);
            }

            if (!TryPlaceEvents(layer, anchors)
                || isFirst && !TryPlaceHollows(anchors)
                || !TryPlacePortals(layer, anchors))
            {
                return false;
            }

            // Los primeros llanos son los de las brechas.
            var stops = target.Flats.GetRange(0, breachCount);
            for (var i = 0; i < target.Places.Count; i++)
            {
                if (target.Settings.Places[i].HasPath)
                {
                    stops.Add(target.Places[i]);
                }
            }

            var paths = new WorldPaths(target, settings, RandomFor(Task.Paths, layer));
            if (!paths.TryTrace(isFirst ? dock : stops[0], stops))
            {
                return false;
            }

            if (!target.Settings.IsCanyon)
            {
                RaiseWrecks(layer);
                LiftPortals(target);
                LowerWrecks(layer);
            }

            return true;
        }

        // Los lugares sin camino suben a la superficie de la montaña, hasta donde deja un camino o llano que tengan cerca.
        void RaiseWrecks(int index)
        {
            var layer = plan.Layers[index];
            for (var i = 0; i < layer.Places.Count; i++)
            {
                layer.Places[i].AllowsMountain = !layer.Settings.Places[i].HasPath;
            }

            foreach (var wreck in layer.Places.FindAll(place => place.AllowsMountain))
            {
                wreck.Height = WorldHeights.SurfaceAt(plan, index, settings, wreck.X, wreck.Z);
                LimitWreck(wreck, (x, z) => WorldHeights.LedgeLimitAt(plan, index, settings, x, z));
            }
        }

        // Lo que se rebaja la montaña bajo un portal o el flotador no puede llevarse el suelo de un naufragio.
        void LowerWrecks(int index)
        {
            foreach (var wreck in plan.Layers[index].Places.FindAll(place => place.AllowsMountain))
            {
                LimitWreck(wreck, (x, z) => WorldHeights.CutAt(plan, index, settings, x, z));
            }
        }

        // Todo su llano tiene que quedar por debajo del límite. Cae en puntos de la rejilla de alturas.
        static void LimitWreck(WorldSite wreck, Func<double, double, double> getLimit)
        {
            var reach = (int)WorldHeights.LedgeRadius(wreck);
            for (var x = -reach; x <= reach; x += WorldHeights.CellSize)
            {
                for (var z = -reach; z <= reach; z += WorldHeights.CellSize)
                {
                    if (x * x + z * z <= reach * reach)
                    {
                        wreck.Height = Math.Min(wreck.Height, getLimit(wreck.X + x, wreck.Z + z));
                    }
                }
            }
        }

        // Por encima de la montaña y de los naufragios que les hayan tocado cerca, sin pasar de su altura máxima.
        void LiftPortals(WorldLayerPlan layer)
        {
            foreach (var portal in layer.Portals)
            {
                var (_, toPath) = WorldHeights.MeasureToPath(layer, portal.X, portal.Z);
                var toFlat = WorldHeights.DistanceToFlat(layer, portal.X, portal.Z);
                var ground = layer.BaseHeight(portal.X, portal.Z)
                    + layer.MountainShare(portal.X, portal.Z, toPath, toFlat) * settings.Mountains.Height;
                var height = Math.Max(portal.Height, ground + PortalLift);
                foreach (var wreck in layer.Places.FindAll(place => place.AllowsMountain))
                {
                    var gap = wreck.DistanceTo(portal.X, portal.Z) - WorldHeights.LedgeRadius(wreck);
                    height = Math.Max(height, wreck.Height - WorldHeights.PortalCut(gap));
                }

                portal.Height = Math.Min(layer.Settings.PortalHeights.y, height);
            }
        }

        WorldRandom RandomFor(Task task, int layer = 0)
        {
            return new WorldRandom(WorldRandom.Hash(plan.NoiseSeed, (int)task, layer));
        }

        // Colocación

        // Las del suelo. Las del techo ya las ha puesto la capa de encima.
        bool TryPlaceBreaches(int layer)
        {
            var target = plan.Layers[layer];
            var random = RandomFor(Task.Breaches, layer);
            var anchors = new List<WorldSite>(target.CeilingBreaches);
            if (layer == 0)
            {
                anchors.Add(initialFloat);
            }

            var diameters = target.Settings.BreachDiameters;
            for (var i = 0; i < diameters.Count; i++)
            {
                var spacings = new List<Spacing>();
                if (layer == 0)
                {
                    spacings.Add(new Spacing(dock, settings.DockSeparation, i == 0 ? settings.FirstBreachReach : int.MaxValue));
                    spacings.Add(new Spacing(initialFloat, settings.EventSeparation));
                }

                AddSpacings(spacings, target.CeilingBreaches, settings.BreachSeparation);
                AddSpacings(spacings, target.FloorBreaches, settings.BreachSeparation);
                if (!TryPlace(random, settings.BorderMargin, spacings, anchors, out var site))
                {
                    return false;
                }

                site.Width = diameters[i];
                site.FlatRadius = site.Width / 2.0 + settings.BreachRing;

                // Dos celdas de más: así ningún triángulo con baches asoma por el borde de roca.
                site.BuiltRadius = site.Width / 2.0 + WorldMeshes.RimWidth + 2 * WorldHeights.CellSize;
                site.Height = target.Settings.Floor;
                target.FloorBreaches.Add(site);
                anchors.Add(site);
            }

            return true;
        }

        void AddFixedFlats(int layer)
        {
            var target = plan.Layers[layer];
            foreach (var breach in target.CeilingBreaches)
            {
                target.Flats.Add(new WorldSite(breach.X, breach.Z)
                {
                    Width = breach.Width, FlatRadius = settings.BreachClearing, Height = target.Settings.Floor
                });
            }

            target.Flats.AddRange(target.FloorBreaches);
            if (layer == 0)
            {
                dock.FlatRadius = settings.DockClearing;
                dock.Height = target.Settings.Floor;
                initialFloat.FlatRadius = settings.FloatRadius;
                initialFloat.Height = target.Settings.Floor;
                initialFloat.AllowsMountain = true;
                target.Flats.Add(dock);
                target.Flats.Add(initialFloat);
            }
        }

        bool TryPlaceEvents(int layer, List<WorldSite> anchors)
        {
            var target = plan.Layers[layer];
            var random = RandomFor(Task.Places, layer);
            var spacings = new List<Spacing>();
            AddSpacings(spacings, anchors, settings.EventSeparation);
            if (layer == 0)
            {
                spacings.Add(new Spacing(dock, settings.DockSeparation));
            }

            var events = new List<WorldSite>();
            foreach (var _ in target.Settings.Places)
            {
                if (!TryPlace(random, settings.BorderMargin, spacings, anchors, out var site))
                {
                    return false;
                }

                (site.DirectionX, site.DirectionZ) = NextDirection(random);
                spacings.Add(new Spacing(site, settings.EventSeparation));
                anchors.Add(site);
                events.Add(site);
            }

            // Lo mejor, a lo más aislado. En empate, el primero sorteado.
            foreach (var type in target.Settings.Places)
            {
                var site = TakeMostIsolated(events, anchors);
                site.Width = type.Width;
                site.FlatRadius = type.FlatRadius;
                site.BuiltRadius = type.BuiltRadius;
                site.Height = Math.Min(target.BaseHeight(site.X, site.Z), target.Settings.Floor + type.MaxRise);
                target.Places.Add(site);
                target.Flats.Add(site);
            }

            return true;
        }

        static WorldSite TakeMostIsolated(List<WorldSite> events, List<WorldSite> anchors)
        {
            var best = 0;
            var bestDistance = -1L;
            for (var i = 0; i < events.Count; i++)
            {
                var distance = SquaredDistanceToNearest(events[i].X, events[i].Z, anchors, events[i]);
                if (distance > bestDistance)
                {
                    best = i;
                    bestDistance = distance;
                }
            }

            var site = events[best];
            events.RemoveAt(best);
            return site;
        }

        bool TryPlaceHollows(List<WorldSite> anchors)
        {
            var random = RandomFor(Task.Hollows);
            var spacings = new List<Spacing> { new Spacing(dock, settings.HollowSeparation) };
            AddSpacings(spacings, anchors, settings.HollowSeparation);
            for (var i = 0; i < settings.HollowCount; i++)
            {
                if (!TryPlace(random, settings.BorderMargin, spacings, anchors, out var site))
                {
                    return false;
                }

                site.Width = random.Range(settings.HollowDiameters.x, settings.HollowDiameters.y);
                site.FlatRadius = site.Width / 2.0;
                site.Height = settings.Layers[0].Floor;
                spacings.Add(new Spacing(site, settings.HollowSeparation));
                plan.Hollows.Add(site);
                plan.Layers[0].Flats.Add(site);
            }

            return true;
        }

        bool TryPlacePortals(int layer, List<WorldSite> anchors)
        {
            var target = plan.Layers[layer];
            var random = RandomFor(Task.Portals, layer);
            var spacings = new List<Spacing> { new Spacing(dock, settings.PortalToDock) };
            AddSpacings(spacings, anchors, settings.PortalToSite);
            if (layer == 0)
            {
                spacings.Add(new Spacing(initialFloat, settings.PortalToWreck));
            }

            for (var i = 0; i < target.Settings.PortalCount; i++)
            {
                if (!TryPlace(random, settings.PortalBorderMargin, spacings, anchors, out var site))
                {
                    return false;
                }

                site.Height = random.Range(target.Settings.PortalHeights.x, target.Settings.PortalHeights.y);
                spacings.Add(new Spacing(site, settings.PortalSeparation));
                target.Portals.Add(site);
            }

            return true;
        }

        static void AddSpacings(List<Spacing> spacings, List<WorldSite> sites, int separation)
        {
            foreach (var site in sites)
            {
                spacings.Add(new Spacing(site, separation));
            }
        }

        /// <summary>Sortea un punto de la rejilla. Si no cabe en ninguno, baja las separaciones poco a poco.</summary>
        /// <param name="anchors">Cuanto más lejos del más cercano, más probable, con el cuadrado de la distancia.</param>
        bool TryPlace(WorldRandom random, int margin, List<Spacing> spacings, List<WorldSite> anchors, out WorldSite site)
        {
            var largest = 0;
            foreach (var spacing in spacings)
            {
                largest = Math.Max(largest, spacing.Min);
            }

            for (var reduction = 0; reduction <= largest - settings.MinSeparation; reduction += settings.SeparationStep)
            {
                if (TryPick(random, margin, spacings, anchors, reduction, out site))
                {
                    site.Reduction = reduction;
                    return true;
                }
            }

            site = null;
            return false;
        }

        bool TryPick(WorldRandom random, int margin, List<Spacing> spacings, List<WorldSite> anchors, int reduction,
            out WorldSite site)
        {
            site = null;
            var step = settings.GridStep;
            var limit = (settings.HalfSize - margin) / step * step;
            var candidates = new List<(int X, int Z, long Total)>();
            var total = 0L;
            for (var x = -limit; x <= limit; x += step)
            {
                for (var z = -limit; z <= limit; z += step)
                {
                    if (Fits(x, z, spacings, reduction))
                    {
                        total += SquaredDistanceToNearest(x, z, anchors, null);
                        candidates.Add((x, z, total));
                    }
                }
            }

            if (total == 0)
            {
                return false;
            }

            var ticket = random.Next(total);
            foreach (var candidate in candidates)
            {
                if (ticket < candidate.Total)
                {
                    site = new WorldSite(candidate.X, candidate.Z);
                    break;
                }
            }

            return true;
        }

        bool Fits(int x, int z, List<Spacing> spacings, int reduction)
        {
            foreach (var spacing in spacings)
            {
                // Las que ya eran menores que el mínimo no bajan.
                long min = Math.Max(Math.Min(spacing.Min, settings.MinSeparation), spacing.Min - reduction);
                var distance = SquaredDistance(x, z, spacing.Site);
                if (distance < min * min || distance > (long)spacing.Max * spacing.Max)
                {
                    return false;
                }
            }

            return true;
        }

        static long SquaredDistanceToNearest(int x, int z, List<WorldSite> sites, WorldSite ignored)
        {
            var nearest = long.MaxValue;
            foreach (var site in sites)
            {
                if (site != ignored)
                {
                    nearest = Math.Min(nearest, SquaredDistance(x, z, site));
                }
            }

            return nearest;
        }

        static long SquaredDistance(int x, int z, WorldSite site)
        {
            return (long)(site.X - x) * (site.X - x) + (long)(site.Z - z) * (site.Z - z);
        }

        // Un punto al azar dentro de un círculo, llevado a su borde: igual de probable en todas las direcciones.
        static (double X, double Z) NextDirection(WorldRandom random)
        {
            const double tooClose = 0.01;
            while (true)
            {
                var x = random.Unit() * 2.0 - 1.0;
                var z = random.Unit() * 2.0 - 1.0;
                var squaredLength = x * x + z * z;
                if (squaredLength > tooClose && squaredLength <= 1.0)
                {
                    var length = Math.Sqrt(squaredLength);
                    return (x / length, z / length);
                }
            }
        }

        // Radar y comprobación

        // Cada brecha, un aro en las dos capas que une: en el suelo de una y en el techo de la otra. Primero, las del techo.
        void ListContacts()
        {
            for (var layer = 0; layer < plan.Layers.Length; layer++)
            {
                foreach (var breach in plan.Layers[layer].CeilingBreaches)
                {
                    AddContact(layer, RadarShape.Ring, breach, settings.Layers[layer].Top);
                }

                foreach (var breach in plan.Layers[layer].FloorBreaches)
                {
                    AddContact(layer, RadarShape.Ring, breach, settings.Layers[layer].Floor);
                }

                if (layer == 0)
                {
                    var wreck = settings.InitialWreck;
                    plan.Contacts.Add(new WorldContact(layer, RadarShape.Dot, settings.InitialWreckWidth, wreck.x, wreck.y, wreck.z));
                    foreach (var hollow in plan.Hollows)
                    {
                        AddContact(layer, RadarShape.Dot, hollow, settings.HollowHeight);
                    }
                }

                foreach (var place in plan.Layers[layer].Places)
                {
                    AddContact(layer, RadarShape.Dot, place, place.Height);
                }
            }
        }

        void AddContact(int layer, RadarShape shape, WorldSite site, double height)
        {
            plan.Contacts.Add(new WorldContact(layer, shape, site.Width, site.X, height, site.Z));
        }

        int ComputeCheck()
        {
            var check = 0;
            foreach (var contact in plan.Contacts)
            {
                Add(contact.X, contact.Height, contact.Z);
                Add(contact.Width, (int)contact.Shape, 0.0);
            }

            foreach (var layer in plan.Layers)
            {
                foreach (var portal in layer.Portals)
                {
                    Add(portal.X, portal.Height, portal.Z);
                }

                foreach (var flat in layer.Flats)
                {
                    Add(flat.X, flat.Height, flat.Z);
                    Add(flat.FlatRadius, flat.DirectionX, flat.DirectionZ);
                }

                foreach (var path in layer.Paths)
                {
                    Add(path.HalfWidth, path.Points.Length, 0.0);
                    foreach (var point in path.Points)
                    {
                        Add(point.X, point.Height, point.Z);
                        Add(point.HalfWidth, 0.0, 0.0);
                    }
                }

                foreach (var place in layer.Settings.Places)
                {
                    foreach (var amount in place.Loot)
                    {
                        Add(amount.x, amount.y, 0.0);
                    }
                }
            }

            return check;

            void Add(double a, double b, double c)
            {
                check = WorldRandom.Hash(check, WorldRandom.Round(a), WorldRandom.Round(b), WorldRandom.Round(c));
            }
        }

        /// <summary>Lo cerca que se puede estar de un sitio, y lo lejos.</summary>
        readonly struct Spacing
        {
            public readonly WorldSite Site;
            public readonly int Min, Max;

            public Spacing(WorldSite site, int min, int max = int.MaxValue)
            {
                Site = site;
                Min = min;
                Max = max;
            }
        }
    }
}
