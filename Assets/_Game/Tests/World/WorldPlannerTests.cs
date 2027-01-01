using System;
using System.Collections.Generic;
using System.Diagnostics;
using NUnit.Framework;
using Submarine.Piloting;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Submarine.World.Tests
{
    /// <summary>Con los números reales del mapa: también comprueba que dan mapas válidos.</summary>
    public sealed class WorldPlannerTests
    {
        const int MaxNormalAttempts = 10;
        const int ContactCount = 33;
        const double Tolerance = 1e-6;

        // Tres puntos de la curva dan un radio algo distinto del exacto.
        const double RadiusTolerance = 0.5;

        WorldSettings settings;

        [OneTimeSetUp]
        public void LoadSettings()
        {
            settings = AssetDatabase.LoadAssetAtPath<WorldSettings>("Assets/_Game/Settings/WorldSettings.asset");
        }

        [Test]
        public void TheSameSeedGivesTheSameMapInAnyOrder()
        {
            var seeds = new[] { 1, -20, int.MaxValue };
            var checks = Array.ConvertAll(seeds, seed => WorldPlanner.Create(seed, settings).Check);
            Assert.That(checks, Is.Unique);
            for (var i = seeds.Length - 1; i >= 0; i--)
            {
                Assert.AreEqual(checks[i], WorldPlanner.Create(seeds[i], settings).Check);
            }
        }

        [Test]
        public void TheBasesOfOneSizeNeverLookTheSameInAMap()
        {
            var large = new HashSet<int>();
            for (var seed = 1; seed <= 40; seed++)
            {
                var seen = new HashSet<Place>();
                var plan = WorldPlanner.Create(seed, settings);
                var again = WorldPlanner.Create(seed, settings);
                for (var layer = 0; layer < plan.Layers.Length; layer++)
                {
                    for (var i = 0; i < plan.Layers[layer].Places.Count; i++)
                    {
                        var type = plan.Layers[layer].Settings.Places[i];
                        var prefab = plan.Layers[layer].PrefabOf(i);
                        Assert.AreSame(prefab, again.Layers[layer].PrefabOf(i), $"Semilla {seed}, {type.Name}");
                        if (type.HasInterior)
                        {
                            Assert.IsTrue(seen.Add(prefab), $"Semilla {seed}, {type.Name} repetida");
                        }

                        if (type.Name == "Base grande")
                        {
                            large.Add(plan.Layers[layer].Places[i].Variant);
                        }
                    }
                }
            }

            Assert.AreEqual(2, large.Count, "Siempre sale la misma base grande");
        }

        // El inicial, los medianos y los pequeños comparten los cinco modelos.
        [Test]
        public void TheWrecksShareTheirModelsWithoutRepeatingInARow()
        {
            var initial = new HashSet<Place>();
            var others = new HashSet<Place>();
            for (var seed = 1; seed <= 50; seed++)
            {
                var plan = WorldPlanner.Create(seed, settings);
                var last = settings.InitialWreckPrefabs[plan.InitialWreckVariant];
                initial.Add(last);
                foreach (var layer in plan.Layers)
                {
                    for (var i = 0; i < layer.Places.Count; i++)
                    {
                        if (!layer.Settings.Places[i].Name.StartsWith("Naufragio"))
                        {
                            continue;
                        }

                        Assert.AreNotSame(last, layer.PrefabOf(i), $"Semilla {seed}");
                        last = layer.PrefabOf(i);
                        others.Add(last);
                    }
                }
            }

            Assert.AreEqual(5, initial.Count, "Iniciales");
            Assert.AreEqual(5, others.Count, "Los demás");
        }

        // Mil tardan más de un minuto: se piden a mano al cambiar un número del mapa.
        [TestCase(200)]
        [TestCase(1000, Explicit = true)]
        public void EverySeedGivesAValidMap(int seedCount)
        {
            var attempts = 0;
            var maxAttempts = 0;
            var slowSeeds = 0;
            var reduced = 0;
            var withoutShortcut = 0;
            var watch = new Stopwatch();
            for (var seed = 1; seed <= seedCount; seed++)
            {
                watch.Start();
                var plan = WorldPlanner.Create(seed, settings);
                watch.Stop();
                attempts += plan.Attempt + 1;
                maxAttempts = Math.Max(maxAttempts, plan.Attempt + 1);
                slowSeeds += plan.Attempt >= MaxNormalAttempts ? 1 : 0;
                reduced += CountReduced(plan);
                withoutShortcut += Array.FindAll(plan.Layers, layer => !layer.Paths.Exists(path => path.IsShortcut)).Length;
                AssertIsValid(plan, settings);
            }

            TestContext.WriteLine($"Intentos: {(double)attempts / seedCount:F2} de media, {maxAttempts} como mucho. "
                + $"Separaciones bajadas: {reduced}. Redes sin atajo: {withoutShortcut} de {settings.Layers.Count * seedCount}. Por mapa: {watch.Elapsed.TotalMilliseconds / seedCount:F1} ms.");
            Assert.LessOrEqual(slowSeeds, seedCount / 20, "Demasiadas semillas con más de 10 intentos");
        }

        [Test]
        public void ABiggerHullWidensThePathsAndStillFits()
        {
            var bigger = Object.Instantiate(settings);
            try
            {
                var serialized = new SerializedObject(bigger);
                serialized.FindProperty("passageSize").vector3Value = new Vector3(10f, 10f, 27f);
                serialized.ApplyModifiedPropertiesWithoutUndo();
                for (var seed = 1; seed <= 50; seed++)
                {
                    AssertIsValid(WorldPlanner.Create(seed, bigger), bigger);
                }

                Assert.AreEqual(12.26, WorldPlanner.Create(1, settings).Layers[0].Paths[0].HalfWidth, 0.01);
                Assert.AreEqual(14.4, WorldPlanner.Create(1, bigger).Layers[0].Paths[0].HalfWidth, 0.01);
            }
            finally
            {
                Object.DestroyImmediate(bigger);
            }
        }

        [Test]
        public void ThePathsNarrowAwayFromTheirEnds()
        {
            int narrow = 0, total = 0;
            for (var seed = 1; seed <= 50; seed++)
            {
                foreach (var layer in WorldPlanner.Create(seed, settings).Layers)
                {
                    foreach (var path in layer.Paths)
                    {
                        var points = path.Points;
                        Assert.AreEqual(path.HalfWidth, points[0].HalfWidth, Tolerance, $"Semilla {seed}: sale estrecho");
                        Assert.AreEqual(path.HalfWidth, points[points.Length - 1].HalfWidth, Tolerance, $"Semilla {seed}: llega estrecho");
                        foreach (var point in points)
                        {
                            Assert.That(point.HalfWidth / path.HalfWidth,
                                Is.InRange(settings.NarrowestShare - Tolerance, 1.0 + Tolerance), $"Semilla {seed}");
                            narrow += point.HalfWidth < path.HalfWidth / 2.0 ? 1 : 0;
                            total++;
                        }
                    }
                }
            }

            Assert.Greater((float)narrow / total, 0.1f, "Casi no se estrechan");
        }

        static int CountReduced(WorldPlan plan)
        {
            var count = Count(plan.Hollows);
            foreach (var layer in plan.Layers)
            {
                count += Count(layer.FloorBreaches) + Count(layer.Places) + Count(layer.Portals);
            }

            return count;

            int Count(List<WorldSite> sites) => sites.FindAll(site => site.Reduction > 0).Count;
        }

        static void AssertIsValid(WorldPlan plan, WorldSettings settings)
        {
            void Check(bool isValid, string what)
            {
                if (!isValid)
                {
                    Assert.Fail($"Semilla {plan.Seed}: {what}");
                }
            }

            CheckBreaches(plan, Check);
            Check(plan.Hollows.Count == settings.HollowCount, "faltan depresiones");
            Check(plan.Contacts.Count == ContactCount, "el radar no tiene 33 contactos, los de las cuatro fosas");
            CheckPlacement(plan, settings, Check);
            foreach (var layer in plan.Layers)
            {
                CheckNetwork(layer, plan, settings, Check);
                CheckHeights(layer, settings, Check);
            }
        }

        // Las del suelo de una fosa son las del techo de la siguiente, con su claro debajo y un aro en el radar de cada una.
        static void CheckBreaches(WorldPlan plan, Action<bool, string> check)
        {
            var counts = new[] { 3, 2, 2, 0 };
            check(plan.Layers.Length == counts.Length, "no hay cuatro fosas");
            for (var i = 0; i < counts.Length; i++)
            {
                var layer = plan.Layers[i];
                check(layer.FloorBreaches.Count == counts[i], "faltan o sobran brechas en el suelo");
                check(layer.CeilingBreaches.Count == (i == 0 ? 0 : counts[i - 1]), "faltan o sobran brechas en el techo");
                var rings = plan.Contacts.FindAll(contact => contact.Layer == i && contact.Shape == RadarShape.Ring);
                check(rings.Count == layer.CeilingBreaches.Count + layer.FloorBreaches.Count, "el radar no dibuja todas las brechas");
                for (var breach = 0; breach < layer.CeilingBreaches.Count; breach++)
                {
                    var above = plan.Layers[i - 1].FloorBreaches[breach];
                    var below = layer.CeilingBreaches[breach];
                    check(above.X == below.X && above.Z == below.Z && above.Width == below.Width, "una brecha no coincide en las dos fosas");
                    check(layer.Flats[breach].DistanceTo(above.X, above.Z) == 0.0, "una brecha sin claro debajo");
                }
            }
        }

        static void CheckPlacement(WorldPlan plan, WorldSettings settings, Action<bool, string> check)
        {
            var dock = new List<WorldSite> { new WorldSite(0, 0) };
            var initialFloat = new List<WorldSite> { new WorldSite(settings.FloatPosition.x, settings.FloatPosition.y) };
            var first = plan.Layers[0];

            check(first.FloorBreaches[0].DistanceTo(0, 0) <= settings.FirstBreachReach, "la primera brecha está lejos del muelle");
            CheckApart(first.FloorBreaches, initialFloat, settings.EventSeparation);
            CheckApart(first.FloorBreaches, dock, settings.DockSeparation);
            CheckApart(first.Places, initialFloat, settings.EventSeparation);
            CheckApart(first.Places, dock, settings.DockSeparation);
            CheckInside(plan.Hollows, settings.BorderMargin);
            foreach (var others in new[] { plan.Hollows, first.FloorBreaches, first.Places, dock, initialFloat })
            {
                CheckApart(plan.Hollows, others, settings.HollowSeparation);
            }

            CheckApart(first.Portals, initialFloat, settings.PortalToWreck);
            foreach (var layer in plan.Layers)
            {
                CheckInside(layer.FloorBreaches, settings.BorderMargin);
                CheckApart(layer.FloorBreaches, layer.FloorBreaches, settings.BreachSeparation);
                CheckApart(layer.FloorBreaches, layer.CeilingBreaches, settings.BreachSeparation);

                check(layer.Places.Count == layer.Settings.Places.Count, "faltan lugares");
                CheckInside(layer.Places, settings.BorderMargin);
                CheckApart(layer.Places, layer.Places, settings.EventSeparation);
                CheckApart(layer.Places, layer.CeilingBreaches, settings.EventSeparation);
                CheckApart(layer.Places, layer.FloorBreaches, settings.EventSeparation);

                check(layer.Portals.Count == layer.Settings.PortalCount, "faltan portales");
                CheckInside(layer.Portals, settings.PortalBorderMargin);
                CheckApart(layer.Portals, layer.Portals, settings.PortalSeparation);
                CheckApart(layer.Portals, layer.Places, settings.PortalToSite);
                CheckApart(layer.Portals, layer.CeilingBreaches, settings.PortalToSite);
                CheckApart(layer.Portals, layer.FloorBreaches, settings.PortalToSite);
                CheckApart(layer.Portals, dock, settings.PortalToDock);
                var heights = layer.Settings.PortalHeights;
                check(layer.Portals.TrueForAll(portal => portal.Height >= heights.x && portal.Height <= heights.y),
                    "un portal fuera de su altura");
            }

            void CheckInside(List<WorldSite> sites, int margin)
            {
                var limit = settings.HalfSize - margin;
                check(sites.TrueForAll(site => Math.Abs(site.X) <= limit && Math.Abs(site.Z) <= limit),
                    "algo está demasiado cerca del borde");
            }

            void CheckApart(List<WorldSite> sites, List<WorldSite> others, int separation)
            {
                foreach (var site in sites)
                {
                    foreach (var other in others)
                    {
                        var reduction = Math.Max(site.Reduction, other.Reduction);
                        var min = Math.Max(Math.Min(separation, settings.MinSeparation), separation - reduction);
                        check(site == other || site.DistanceTo(other.X, other.Z) >= min, "dos sitios demasiado juntos");
                    }
                }
            }
        }

        static void CheckNetwork(WorldLayerPlan layer, WorldPlan plan, WorldSettings settings, Action<bool, string> check)
        {
            var isFirst = layer == plan.Layers[0];
            var breaches = layer.Flats.GetRange(0, layer.CeilingBreaches.Count + layer.FloorBreaches.Count);
            var reached = new List<WorldSite>();
            var network = new List<WorldPoint> { isFirst ? new WorldPoint(0, 0) : new WorldPoint(breaches[0].X, breaches[0].Z) };
            if (!isFirst)
            {
                reached.Add(breaches[0]);
            }

            foreach (var path in layer.Paths)
            {
                var points = path.Points;
                var end = points[points.Length - 1];
                var diagonals = path.IsShortcut ? layer.Settings.ShortcutWidth : layer.Settings.PathWidth;
                check(Math.Abs(2.0 * path.HalfWidth - diagonals * settings.PassageDiagonal) < Tolerance, "ancho de un camino");
                check(IsInNetwork(points[0]), "un camino no sale de la red");
                check(!path.IsShortcut || IsInNetwork(end), "el atajo no vuelve a la red");

                var arrival = breaches.Contains(path.Destination)
                    ? 0.0
                    : path.Destination.FlatRadius + settings.PassageSize.z / 2.0;
                check(path.Destination.DistanceTo(end.X, end.Z) <= arrival + Tolerance, "un camino no llega a su destino");
                for (var i = 0; i < points.Length; i++)
                {
                    check(i == 0 || Distance(points[i - 1], points[i]) <= settings.PathStep + Tolerance, "puntos separados");
                    check(i < 2 || Radius(points[i - 2], points[i - 1], points[i]) >= settings.PathRadius - RadiusTolerance,
                        "curva demasiado cerrada");
                    for (var place = 0; place < layer.Places.Count; place++)
                    {
                        var site = layer.Places[place];
                        check(layer.Settings.Places[place].HasPath
                            || site.DistanceTo(points[i].X, points[i].Z) >= site.FlatRadius + path.HalfWidth - Tolerance,
                            "un camino pisa un claro que no es su destino");
                    }
                }

                if (!path.IsShortcut)
                {
                    reached.Add(path.Destination);
                }

                network.AddRange(points);
            }

            var shortcuts = layer.Paths.FindAll(path => path.IsShortcut);
            check(shortcuts.Count <= 1, "más de un atajo");
            shortcuts.ForEach(path => CheckShortcut(path, layer, check));
            check(breaches.TrueForAll(reached.Contains), "una brecha sin camino");
            for (var place = 0; place < layer.Places.Count; place++)
            {
                check(reached.Contains(layer.Places[place]) == layer.Settings.Places[place].HasPath,
                    "un lugar sin su camino, o con uno que no le toca");
            }

            bool IsInNetwork(WorldPoint point) => network.Exists(other => Distance(point, other) < Tolerance);
        }

        // A más de dos anchos de sus extremos, no pisa ningún otro camino.
        static void CheckShortcut(WorldPath shortcut, WorldLayerPlan layer, Action<bool, string> check)
        {
            var points = shortcut.Points;
            var end = 4.0 * shortcut.HalfWidth;
            var middle = Array.FindAll(points,
                point => Distance(point, points[0]) >= end && Distance(point, points[points.Length - 1]) >= end);
            check(middle.Length > 0, "un atajo que no llega a separarse");
            foreach (var path in layer.Paths)
            {
                check(path == shortcut || Array.TrueForAll(middle, point => Array.TrueForAll(path.Points,
                    other => Distance(point, other) >= shortcut.HalfWidth + path.HalfWidth - Tolerance)), "un atajo pegado a otro camino");
            }
        }

        // Cuestas en todo lo ancho, y sin escalones donde el terreno une los llanos.
        static void CheckHeights(WorldLayerPlan layer, WorldSettings settings, Action<bool, string> check)
        {
            var lowest = layer.Settings.Floor - layer.Settings.MaxPathDepth;
            for (var i = 0; i < layer.Paths.Count; i++)
            {
                var path = layer.Paths[i];
                foreach (var point in path.Points)
                {
                    check(point.Height >= lowest - Tolerance, "un camino demasiado hondo");
                    for (var j = i; j < layer.Paths.Count; j++)
                    {
                        var reach = path.HalfWidth + layer.Paths[j].HalfWidth;
                        foreach (var other in layer.Paths[j].Points)
                        {
                            var distance = Distance(point, other);
                            check(distance > reach
                                || Math.Abs(point.Height - other.Height) <= distance * settings.PathSlope + Tolerance,
                                "cuesta de más de 10 grados");
                        }
                    }

                    // En un cañón mandan sus paredes. Un naufragio sube con la montaña.
                    foreach (var flat in layer.Flats)
                    {
                        var gap = Math.Max(flat.DistanceTo(point.X, point.Z) - flat.FlatRadius - path.HalfWidth, 0.0);
                        check(layer.Settings.IsCanyon || flat.AllowsMountain
                            || Math.Abs(point.Height - flat.Height) <= gap * settings.JoinSlope + Tolerance,
                            "escalón entre un camino y un llano");
                    }
                }
            }
        }

        static double Distance(WorldPoint a, WorldPoint b) => Math.Sqrt(a.SquaredDistanceTo(b));

        // El del círculo que pasa por los tres. Infinito si están en línea.
        static double Radius(WorldPoint a, WorldPoint b, WorldPoint c)
        {
            var twiceArea = Math.Abs((b.X - a.X) * (c.Z - a.Z) - (b.Z - a.Z) * (c.X - a.X));
            return Distance(a, b) * Distance(b, c) * Distance(c, a) / (2.0 * twiceArea);
        }
    }
}
