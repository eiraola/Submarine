using NUnit.Framework;
using Submarine.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Submarine.Piloting.Tests
{
    /// <summary>El empujón de un pez, con la cápsula del jugador y contra sólidos de verdad.</summary>
    public sealed class KnockTests
    {
        const float Distance = 4f;
        const float Speed = 8f;

        // En reposo, la cápsula queda a su Skin Width del fondo.
        const float RestHeight = 0.08f;

        Scene scene;
        CharacterController body;

        [SetUp]
        public void SetUp()
        {
            scene = EditorSceneManager.NewPreviewScene();
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/PlayerAvatar.prefab");
            var player = new GameObject("Player");
            SceneManager.MoveGameObjectToScene(player, scene);
            body = player.AddComponent<CharacterController>();
            EditorUtility.CopySerialized(prefab.GetComponent<CharacterController>(), body);
            AddBox(new Vector3(0f, -0.5f, 0f), new Vector3(50f, 1f, 50f));
        }

        [TearDown]
        public void TearDown() => EditorSceneManager.ClosePreviewScene(scene);

        void AddBox(Vector3 center, Vector3 size)
        {
            var box = new GameObject("Box");
            SceneManager.MoveGameObjectToScene(box, scene);
            box.transform.position = center;
            box.AddComponent<BoxCollider>().size = size;
        }

        // Hacia -Z y hacia abajo esos grados, como lo hace PlayerAvatar.
        Vector3 Knock(Vector3 from, float angle, float fps)
        {
            body.enabled = false;
            body.transform.position = from;
            body.enabled = true;
            Physics.SyncTransforms();

            var velocity = Quaternion.Euler(-angle, 0f, 0f) * Vector3.back * Speed;
            var left = Distance;
            while (left > 0f)
            {
                var step = PlayerAvatar.TakeKnockStep(velocity, 1f / fps, ref left);
                if (PlayerAvatar.MoveAndCheckKnock(body, step, step, Vector3.zero))
                {
                    break;
                }
            }

            return body.transform.position - from;
        }

        // Hundido 3 cm, como queda tras un traslado: el primer paso lo levanta.
        [Test]
        public void SlidesAlongTheFloor([Values(0.05f, RestHeight)] float height, [Values(0f, 10f, 20f, 30f, 45f, 60f)] float angle,
            [Values(20f, 60f, 144f, 400f, 1000f)] float fps)
        {
            var moved = Knock(Vector3.up * height, angle, fps);
            Assert.AreEqual(-Distance * Mathf.Cos(angle * Mathf.Deg2Rad), moved.z, 0.05f);
            Assert.AreEqual(RestHeight - height, moved.y, 0.02f);
        }

        [Test]
        public void StopsAtAWall([Values(0f, 20f, 45f)] float angle, [Values(20f, 60f, 400f)] float fps)
        {
            AddBox(new Vector3(0f, 2f, -2f), new Vector3(10f, 4f, 1f));
            var moved = Knock(Vector3.up * RestHeight, angle, fps);

            // La cara está a 1,5 m, y la cápsula se queda a su radio y su Skin Width.
            Assert.AreEqual(-1.5f + body.radius + body.skinWidth, moved.z, 0.03f);
        }

        [Test]
        public void StraightDownDoesNotMove()
        {
            Assert.AreEqual(0f, Knock(Vector3.up * RestHeight, 90f, 60f).magnitude, 0.01f);
        }

        [TestCase(0f, -0.1f, 0f, 0f, CollisionFlags.Below, true, TestName = "Aplastado contra el fondo")]
        [TestCase(-0.1f, -0.1f, -0.1f, 0.03f, CollisionFlags.Below, false, TestName = "El fondo lo levanta y avanza")]
        [TestCase(-0.1f, -0.1f, 0f, 0.03f, CollisionFlags.Below, true, TestName = "El fondo lo levanta y no avanza")]
        [TestCase(-0.1f, 0f, -0.1f, 0f, CollisionFlags.Sides, true, TestName = "Roza una pared")]
        [TestCase(-0.1f, 0.1f, 0f, 0f, CollisionFlags.Above, true, TestName = "Encajado en un techo")]
        [TestCase(-0.1f, 0f, -0.1f, 0f, CollisionFlags.None, false, TestName = "Agua libre")]
        [TestCase(-0.1f, 0f, 0f, 0f, CollisionFlags.None, true, TestName = "Sin avance")]
        public void KnowsWhatStopsIt(float stepZ, float stepY, float movedZ, float movedY, CollisionFlags contact, bool expected)
        {
            Assert.AreEqual(expected, PlayerAvatar.IsKnockStopped(new Vector3(0f, stepY, stepZ), new Vector3(0f, movedY, movedZ), contact));
        }
    }
}
