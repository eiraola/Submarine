using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Submarine.Piloting.Tests
{
    /// <summary>
    /// De lo que depende el daño: BoxCast, con la caja del casco, da la normal de la superficie y no ve lo que ya solapa.
    /// </summary>
    public sealed class HullContactTests
    {
        const float Tolerance = 0.01f;

        // Vessel.ContactMargin.
        const float ContactMargin = 0.05f;

        // Metros.
        const float WallSide = 300f;
        const float LedgeSide = 60f;

        // Lejos del origen, como el fondo.
        static readonly Vector3 Start = new Vector3(95f, -495f, -120f);

        static readonly PrimitiveType[] Shapes = { PrimitiveType.Cube, PrimitiveType.Plane };

        Scene scene;
        PhysicsScene physics;
        Vector3 hullSize;

        [SetUp]
        public void SetUp()
        {
            scene = EditorSceneManager.NewPreviewScene();
            physics = scene.GetPhysicsScene();
            hullSize = AssetDatabase.LoadAssetAtPath<VesselSettings>("Assets/_Game/Settings/VesselSettings.asset").HullSize;
        }

        [TearDown]
        public void TearDown() => EditorSceneManager.ClosePreviewScene(scene);

        // Con rumbo distinto de 0 toca una arista del casco, no una cara.
        [Test]
        public void AWallGivesItsNormal([ValueSource(nameof(Shapes))] PrimitiveType shape,
            [Values(0f, 10f, 45f, 80f)] float heading, [Values(1f, -1f)] float sign)
        {
            var direction = Quaternion.Euler(0f, heading, 0f) * Vector3.forward * sign;
            AddSurface(shape, Start + Vector3.forward * (10f * sign), Vector3.back * sign);
            AssertNormal(Vector3.back * sign, direction, heading);
        }

        [Test]
        public void TheFloorAndTheCeilingGiveTheirNormal([ValueSource(nameof(Shapes))] PrimitiveType shape,
            [Values(0f, 37f)] float heading, [Values(1f, -1f)] float sign)
        {
            AddSurface(shape, Start + Vector3.up * (5f * sign), Vector3.down * sign);
            AssertNormal(Vector3.down * sign, Vector3.up * sign, heading);
        }

        [Test]
        public void ASlopeGivesItsNormalBothWays([ValueSource(nameof(Shapes))] PrimitiveType shape,
            [Values(0f, 25f)] float heading, [Values(20f, 45f)] float slope)
        {
            // Sube hacia +Z.
            var normal = Quaternion.Euler(-slope, 0f, 0f) * Vector3.up;
            AddSurface(shape, Start - normal * 9f, normal);
            AssertNormal(normal, Vector3.down, heading);
            AssertNormal(normal, Quaternion.Euler(0f, heading, 0f) * Vector3.forward, heading);
        }

        // Una esquina del terreno contra la proa: la superficie que cuenta es la cara plana del casco.
        [Test]
        public void ACornerAgainstTheBowCountsAsHeadOn([Values(0f, 30f)] float heading)
        {
            var rotation = Quaternion.Euler(0f, heading, 0f);
            var direction = rotation * Vector3.forward;
            AddBox(Start + direction * 14f, rotation * Quaternion.Euler(0f, 45f, 0f), new Vector3(6f, 20f, 6f));
            AssertNormal(-direction, direction, heading);
        }

        // El borde de una repisa: una arista paralela a la cara de la proa.
        [Test]
        public void ALedgeEdgeAgainstTheBowCountsAsHeadOn()
        {
            AddBox(Start + new Vector3(0f, -1f, 12f), Quaternion.Euler(45f, 0f, 0f), new Vector3(20f, 4f, 4f));
            AssertNormal(Vector3.back, Vector3.forward, 0f);
        }

        [Test]
        public void DoesNotSeeWhatItAlreadyOverlaps([ValueSource(nameof(Shapes))] PrimitiveType shape)
        {
            // La proa, metida 2 cm.
            AddSurface(shape, Start + Vector3.forward * (hullSize.z / 2f - 0.02f), Vector3.back);
            Assert.IsFalse(Cast(hullSize, Vector3.forward, 0.3f, 0f, out _));
        }

        // Con 60 m, como la repisa. Contra cajas de 200 m o más (muros y lecho), BoxCast no ve un hueco de solo 3 cm.
        [Test]
        public void AShrunkHullSeesWhatTheBowOverlaps([ValueSource(nameof(Shapes))] PrimitiveType shape)
        {
            AddSurface(shape, Start + Vector3.forward * (hullSize.z / 2f - 0.02f), Vector3.back, LedgeSide);
            Assert.IsTrue(Cast(ShrunkSize, Vector3.forward, 0.3f + 2f * ContactMargin, 0f, out var hit));
            Assert.Less(Vector3.Distance(Vector3.back, hit.normal), Tolerance, $"Normal {hit.normal}");
        }

        // Muros grandes sin solape: la proa a 0, 1 y 3 cm de la superficie.
        [Test]
        public void AShrunkHullSeesALargeWallBeforeTheBowOverlaps([ValueSource(nameof(Shapes))] PrimitiveType shape,
            [Values(300f, 705f)] float side, [Values(0f, 0.01f, 0.03f)] float gap)
        {
            AddSurface(shape, Start + Vector3.forward * (hullSize.z / 2f + gap), Vector3.back, side);
            Assert.IsTrue(Cast(ShrunkSize, Vector3.forward, 0.3f + 2f * ContactMargin, 0f, out var hit), "Sin contacto");
            Assert.Less(Vector3.Distance(Vector3.back, hit.normal), Tolerance, $"Normal {hit.normal}");
        }

        [Test]
        public void AShrunkHullIgnoresASideScrape([ValueSource(nameof(Shapes))] PrimitiveType shape,
            [Values(0f, 45f, 90f, 180f, 270f)] float heading, [Values(1f, -1f)] float side)
        {
            // El costado, metido 2 cm.
            var rotation = Quaternion.Euler(0f, heading, 0f);
            var normal = rotation * Vector3.left * side;
            AddSurface(shape, Start - normal * (hullSize.x / 2f - 0.02f), normal);
            Physics.SyncTransforms();
            Assert.IsFalse(Vessel.TryFindOverlap(physics, Start, hullSize, heading, rotation * Vector3.forward, 0.3f,
                Physics.AllLayers, out _));
        }

        Vector3 ShrunkSize => hullSize - Vector3.one * (2f * ContactMargin);

        void AssertNormal(Vector3 expected, Vector3 direction, float heading)
        {
            Assert.IsTrue(Cast(hullSize, direction, 60f, heading, out var hit), "Sin contacto");
            Assert.Less(Vector3.Distance(expected, hit.normal), Tolerance, $"Esperada {expected:F3}, normal {hit.normal:F3}");
        }

        bool Cast(Vector3 size, Vector3 direction, float distance, float heading, out RaycastHit hit)
        {
            Physics.SyncTransforms();
            return physics.BoxCast(Start, size / 2f, direction, out hit, Quaternion.Euler(0f, heading, 0f), distance,
                Physics.AllLayers, QueryTriggerInteraction.Ignore);
        }

        // El plano es una malla de 10 x 10 m con 200 triángulos.
        void AddSurface(PrimitiveType shape, Vector3 point, Vector3 normal, float side = WallSide)
        {
            var rotation = Quaternion.FromToRotation(Vector3.up, normal);
            if (shape == PrimitiveType.Cube)
            {
                AddBox(point - normal, rotation, new Vector3(side, 2f, side));
                return;
            }

            Add(shape, point, rotation, new Vector3(side / 10f, 1f, side / 10f));
        }

        void AddBox(Vector3 center, Quaternion rotation, Vector3 size) => Add(PrimitiveType.Cube, center, rotation, size);

        void Add(PrimitiveType shape, Vector3 position, Quaternion rotation, Vector3 scale)
        {
            var item = GameObject.CreatePrimitive(shape);
            SceneManager.MoveGameObjectToScene(item, scene);
            item.transform.SetPositionAndRotation(position, rotation);
            item.transform.localScale = scale;
        }
    }
}
