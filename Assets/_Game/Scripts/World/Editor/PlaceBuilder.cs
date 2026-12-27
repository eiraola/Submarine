using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Submarine.World.Editor
{
    /// <summary>
    /// Crea los prefabs provisionales de bases y naufragios, y los apunta en WorldSettings.
    /// Los naufragios son copias del barco de la escena, que se abre sin guardarla.
    /// </summary>
    static class PlaceBuilder
    {
        const string PrefabFolder = "Assets/_Game/Prefabs/Places";
        const string MaterialFolder = "Assets/_Game/Materials/";
        internal const string HullPath = PrefabFolder + "/ModuleHull.asset";
        const string SettingsPath = "Assets/_Game/Settings/WorldSettings.asset";
        const string ScenePath = "Assets/_Game/Scenes/Surface.unity";
        const string SolidLayer = "World";
        const string BarrierLayer = "FishBarrier";

        // Metros. Bajo los módulos caben dos nadadores.
        const float LegHeight = 2.9f;
        const float DoorWidth = 3f;

        // De la repisa de la puerta sobre el pie de los módulos.
        const float LedgeTop = 0.05f;

        // Puntos de más, para que la semilla tenga entre qué elegir, y lo que se apartan del centro y de los sólidos.
        const float SpareShare = 1.4f;
        const float MaxLootDistance = 22f;
        const float LootMargin = 1.5f;
        const int LootCandidates = 160;

        [MenuItem("Submarine/Escenario/Crear lugares")]
        static void Run()
        {
            if (!AssetDatabase.IsValidFolder(PrefabFolder))
            {
                AssetDatabase.CreateFolder("Assets/_Game/Prefabs", "Places");
            }

            var parts = new Parts();
            var settings = new SerializedObject(AssetDatabase.LoadAssetAtPath<WorldSettings>(SettingsPath));
            Create("BaseSmall", "Base pequeña", settings, root => BuildSmallBase(parts, root));
            Create("BaseMedium", "Base mediana", settings, root => BuildMediumBase(parts, root));
            Create("BaseLarge", "Base grande", settings, root => BuildLargeBase(parts, root));

            var source = EditorSceneManager.OpenPreviewScene(ScenePath);
            try
            {
                var ship = Array.Find(source.GetRootGameObjects(), item => item.name == "Wreck").transform;
                Create("WreckMedium", "Naufragio mediano", settings,
                    root => CopyShip(ship, root, float.NegativeInfinity, new Vector3(0f, -1.7f, 0f), new Vector3(9f, 0f, 4f)));
                Create("WreckSmall", "Naufragio pequeño", settings, root => BuildHalfShip(parts, ship, root));
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(source);
            }

            settings.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
        }

        // Bases

        static void BuildSmallBase(Parts parts, Transform root)
        {
            AddModule(parts, root, new Vector3(0f, 0f, 0f), 90f, new Vector3(4.6f, 3.6f, 12f));
            AddAirlock(parts, root, 2.3f);
            AddMast(parts, root, new Vector3(-3.5f, LegHeight + 3.6f, 0f), 3f);
            AddTank(parts, root, new Vector3(-2.2f, 0f, -5f), 90f);
            AddTank(parts, root, new Vector3(2.6f, 0f, -5f), 90f);
            AddLamps(parts, root, 7.5f, 8f);
        }

        static void BuildMediumBase(Parts parts, Transform root)
        {
            AddHub(parts, root, 7f, 5f);
            AddAirlock(parts, root, 3.5f);
            foreach (var side in new[] { -1f, 1f })
            {
                AddCorridor(parts, root, new Vector3(side * 4.2f, 0f, 0f), 90f, 3f);
                AddModule(parts, root, new Vector3(side * 8.5f, 0f, 0f), 90f, new Vector3(4.6f, 3.6f, 7f));
                AddTank(parts, root, new Vector3(side * 5.5f, 0f, -6f), side * 30f);
            }

            AddMast(parts, root, new Vector3(0f, LegHeight + 5f, 0f), 4f);
            AddLamps(parts, root, 9f, 9f);
        }

        static void BuildLargeBase(Parts parts, Transform root)
        {
            AddHub(parts, root, 10f, 6f);
            AddAirlock(parts, root, 5f);
            foreach (var side in new[] { -1f, 1f })
            {
                AddCorridor(parts, root, new Vector3(side * 6.5f, 0f, 0f), 90f, 4.5f);
                AddModule(parts, root, new Vector3(side * 14f, 0f, 0f), 90f, new Vector3(5.4f, 4f, 12f));

                // Dos módulos más, detrás de los primeros.
                AddCorridor(parts, root, new Vector3(side * 14f, 0f, -4f), 0f, 4f);
                AddModule(parts, root, new Vector3(side * 14f, 0f, -10f), 0f, new Vector3(4.6f, 3.6f, 9f));
                AddTank(parts, root, new Vector3(side * 7.5f, 0f, -7.5f), 0f);
                AddTank(parts, root, new Vector3(side * 5f, 0f, -8.5f), 0f);
            }

            AddTurret(parts, root, LegHeight + 6f);
            AddMast(parts, root, new Vector3(3.2f, LegHeight + 6f, -2.2f), 6f);
            AddLamps(parts, root, 12f, 11f);
        }

        /// <param name="size">Ancho, alto y largo.</param>
        static void AddModule(Parts parts, Transform root, Vector3 position, float heading, Vector3 size)
        {
            var module = AddGroup(root, "Module", position, heading);
            var center = LegHeight + size.y / 2f;
            parts.AddHull(module, "Hull", parts.Hull, new Vector3(0f, center, 0f), size, default);
            foreach (var share in new[] { -0.3f, 0f, 0.3f })
            {
                parts.AddHull(module, "Rib", parts.Frame, new Vector3(0f, center, share * size.z),
                    new Vector3(size.x * 1.05f, size.y * 1.05f, 0.45f), default);
            }

            foreach (var side in new[] { -1f, 1f })
            {
                parts.AddBox(module, "Beam", parts.Frame, new Vector3(side * size.x * 0.25f, LegHeight - 0.05f, 0f),
                    new Vector3(0.35f, 0.3f, size.z * 0.85f));
                parts.AddBox(module, "Stripe", parts.Accent, new Vector3(side * size.x / 2f, center - size.y * 0.17f, 0f),
                    new Vector3(0.08f, 0.18f, size.z * 0.8f));
                foreach (var share in new[] { -0.15f, 0.15f })
                {
                    AddWindow(parts, module, new Vector3(side * size.x / 2f, center + 0.15f, share * size.z), 90f);
                }

                foreach (var end in new[] { -1f, 1f })
                {
                    AddLeg(parts, module, new Vector3(side * size.x * 0.33f, 0f, end * size.z * 0.36f));
                }
            }

            // En el techo, una máquina con su tubo.
            parts.AddBox(module, "Unit", parts.Frame, new Vector3(0f, LegHeight + size.y + 0.25f, -size.z * 0.15f),
                new Vector3(size.x * 0.35f, 0.7f, 1.4f));
            parts.AddHull(module, "Pipe", parts.Accent, new Vector3(size.x * 0.12f, LegHeight + size.y + 0.15f, size.z * 0.12f),
                new Vector3(0.3f, 0.3f, size.z * 0.5f), default);
            AddBarrier(module, new Vector3(0f, (LegHeight + size.y) / 2f, 0f), new Vector3(size.x, LegHeight + size.y, size.z));
        }

        static void AddHub(Parts parts, Transform root, float width, float height)
        {
            var hub = AddGroup(root, "Hub", Vector3.zero, 0f);
            var upright = new Vector3(-90f, 0f, 0f);
            var center = LegHeight + height / 2f;
            parts.AddHull(hub, "Hull", parts.Hull, new Vector3(0f, center, 0f), new Vector3(width, width, height), upright);
            foreach (var share in new[] { -0.32f, 0.32f })
            {
                parts.AddHull(hub, "Rib", parts.Frame, new Vector3(0f, center + share * height, 0f),
                    new Vector3(width * 1.04f, width * 1.04f, 0.45f), upright);
            }

            // En las cuatro esquinas: los lados son para los pasillos y la puerta.
            for (var heading = 45f; heading < 360f; heading += 90f)
            {
                var corner = AddGroup(hub, "Corner", Vector3.zero, heading);
                AddWindow(parts, corner, new Vector3(0f, center + 0.2f, width * 0.515f), 0f);
                AddLeg(parts, corner, new Vector3(0f, 0f, width * 0.4f));
            }

            AddBarrier(hub, new Vector3(0f, (LegHeight + height) / 2f, 0f), new Vector3(width, LegHeight + height, width));
        }

        // Mirador sobre el módulo central.
        static void AddTurret(Parts parts, Transform root, float floor)
        {
            var turret = AddGroup(root, "Turret", new Vector3(-0.6f, 0f, 0f), 0f);
            var upright = new Vector3(-90f, 0f, 0f);
            parts.AddHull(turret, "Neck", parts.Frame, new Vector3(0f, floor + 0.2f, 0f), new Vector3(5.4f, 5.4f, 0.8f), upright);
            parts.AddHull(turret, "Hull", parts.Hull, new Vector3(0f, floor + 1.6f, 0f), new Vector3(4.6f, 4.6f, 2.6f), upright);
            for (var heading = 0f; heading < 360f; heading += 45f)
            {
                AddWindow(parts, AddGroup(turret, "Side", Vector3.zero, heading), new Vector3(0f, floor + 1.6f, 2.3f), 0f);
            }
        }

        static void AddCorridor(Parts parts, Transform root, Vector3 position, float heading, float length)
        {
            var corridor = AddGroup(root, "Corridor", position, heading);
            var center = LegHeight + 1.6f;
            parts.AddHull(corridor, "Hull", parts.Frame, new Vector3(0f, center, 0f), new Vector3(2.5f, 2.5f, length), default);
            parts.AddHull(corridor, "Rib", parts.Accent, new Vector3(0f, center, 0f), new Vector3(2.7f, 2.7f, 0.3f), default);
        }

        static void AddLeg(Parts parts, Transform parent, Vector3 position)
        {
            parts.AddBox(parent, "Leg", parts.Frame, position + Vector3.up * (LegHeight / 2f), new Vector3(0.4f, LegHeight, 0.4f));
            parts.AddBox(parent, "Collar", parts.Accent, position + Vector3.up * (LegHeight * 0.6f), new Vector3(0.5f, 0.3f, 0.5f));
            parts.AddBox(parent, "Foot", parts.Frame, position + Vector3.up * 0.1f, new Vector3(1.2f, 0.3f, 1.2f));
        }

        static void AddWindow(Parts parts, Transform parent, Vector3 position, float heading)
        {
            var window = AddGroup(parent, "Window", position, heading);
            parts.AddDecoration(window, "Frame", parts.Hull8, parts.Frame, Vector3.zero, new Vector3(1.3f, 1.3f, 0.3f));
            parts.AddDecoration(window, "Glass", parts.Hull8, parts.Glass, Vector3.zero, new Vector3(0.95f, 0.95f, 0.4f));
        }

        // La puerta está sellada, salvo que la base tenga interior.
        static void AddAirlock(Parts parts, Transform root, float wall)
        {
            var airlock = AddGroup(root, "Airlock", new Vector3(0f, 0f, wall), 0f);
            const float center = LegHeight + 1.6f;
            const float front = 1.9f;
            parts.AddHull(airlock, "Hull", parts.Hull, new Vector3(0f, center, front / 2f - 0.4f),
                new Vector3(DoorWidth, DoorWidth, front + 0.8f), default);
            parts.AddHull(airlock, "Rib", parts.Accent, new Vector3(0f, center, front - 0.4f),
                new Vector3(DoorWidth * 1.06f, DoorWidth * 1.06f, 0.3f), default);
            var door = new Vector3(0f, LegHeight + LedgeTop + Interior.DoorHeight, front);
            parts.AddDecoration(airlock, "Door", parts.Hull8, parts.Frame, door,
                new Vector3(1.7f, 2.2f, 0.25f));
            parts.AddDecoration(airlock, "Bar", parts.Cube, parts.Accent, new Vector3(0f, center - 0.5f, front + 0.13f),
                new Vector3(1.5f, 0.2f, 0.1f));

            // Una repisa delante, con sus barandillas y una escalera hasta el suelo.
            parts.AddBox(airlock, "Ledge", parts.Frame, new Vector3(0f, LegHeight - 0.05f, front + 0.9f), new Vector3(3.4f, 0.2f, 1.9f));
            foreach (var side in new[] { -1f, 1f })
            {
                parts.AddBox(airlock, "Rail", parts.Accent, new Vector3(side * 1.65f, LegHeight + 1f, front + 0.9f),
                    new Vector3(0.08f, 0.08f, 1.9f));
                parts.AddBox(airlock, "Post", parts.Accent, new Vector3(side * 1.65f, LegHeight + 0.5f, front + 1.8f),
                    new Vector3(0.08f, 1f, 0.08f));
                parts.AddBox(airlock, "Ladder", parts.Accent, new Vector3(side * 0.35f, LegHeight / 2f, front + 1.95f),
                    new Vector3(0.08f, LegHeight, 0.08f));
            }

            for (var height = 0.4f; height < LegHeight; height += 0.45f)
            {
                parts.AddDecoration(airlock, "Rung", parts.Cube, parts.Accent, new Vector3(0f, height, front + 1.95f),
                    new Vector3(0.7f, 0.06f, 0.06f));
            }

            // El cartel, encima de la puerta.
            var sign = new Vector3(0f, LegHeight + DoorWidth + 0.45f, front - 0.1f);
            parts.AddDecoration(airlock, "Sign", parts.Cube, parts.Load("Sign"), sign, new Vector3(2.4f, 0.65f, 0.12f));
            parts.AddText(airlock, "Sellada", sign + Vector3.forward * 0.08f);
        }

        static void AddTank(Parts parts, Transform root, Vector3 position, float heading)
        {
            var tank = AddGroup(root, "Tank", position, heading);
            parts.AddHull(tank, "Hull", parts.Hull, new Vector3(0f, 1.2f, 0f), new Vector3(1.8f, 1.8f, 3.8f), default);
            foreach (var end in new[] { -1f, 1f })
            {
                parts.AddHull(tank, "Rib", parts.Accent, new Vector3(0f, 1.2f, end), new Vector3(1.9f, 1.9f, 0.25f), default);
                parts.AddBox(tank, "Cradle", parts.Frame, new Vector3(0f, 0.2f, end), new Vector3(1.9f, 0.5f, 0.5f));
            }
        }

        static void AddMast(Parts parts, Transform root, Vector3 position, float height)
        {
            var mast = AddGroup(root, "Mast", position, 0f);
            parts.AddBox(mast, "Pole", parts.Frame, Vector3.up * (height / 2f), new Vector3(0.18f, height, 0.18f));
            parts.AddDecoration(mast, "Arm", parts.Cube, parts.Frame, Vector3.up * (height * 0.8f), new Vector3(1.6f, 0.08f, 0.08f));
            parts.AddDecoration(mast, "Arm", parts.Cube, parts.Frame, Vector3.up * (height * 0.6f), new Vector3(0.08f, 0.08f, 1.1f));
        }

        // Dos focos fijos, delante de la base y mirando a ella.
        static void AddLamps(Parts parts, Transform root, float side, float front)
        {
            foreach (var x in new[] { -side, side })
            {
                var position = new Vector3(x, 0f, front);
                var lamp = AddGroup(root, "Lamp", position, Quaternion.LookRotation(-position).eulerAngles.y);
                const float height = 5f;
                parts.AddBox(lamp, "Pole", parts.Frame, Vector3.up * (height / 2f), new Vector3(0.25f, height, 0.25f));
                parts.AddBox(lamp, "Foot", parts.Frame, Vector3.up * 0.1f, new Vector3(1.2f, 0.3f, 1.2f));
                parts.AddBox(lamp, "Head", parts.Accent, new Vector3(0f, height, 0.1f), new Vector3(0.9f, 0.6f, 0.6f));
                parts.AddDecoration(lamp, "Glow", parts.Quad, parts.Lamp, new Vector3(0f, height, 0.45f), Vector3.one * 2.5f);

                var light = AddGroup(lamp, "Light", new Vector3(0f, height, 0.5f), 0f).gameObject.AddComponent<Light>();
                light.transform.localRotation = Quaternion.Euler(8f, 0f, 0f);
                light.type = LightType.Spot;
                light.spotAngle = 95f;
                light.innerSpotAngle = 50f;
                light.range = 26f;
                light.intensity = 90f;
                light.shadows = LightShadows.None;

                // Todas las capas de luz del juego: también a los jugadores y al casco.
                light.GetUniversalAdditionalLightData().renderingLayers = 7;
            }
        }

        // Naufragios

        // Solo la proa, partida por la mitad: por la rotura asoman las cuadernas, y al lado hay trozos sueltos.
        static void BuildHalfShip(Parts parts, Transform ship, Transform root)
        {
            var hull = CopyShip(ship, root, 0f, new Vector3(0f, -1.1f, 0f), new Vector3(-10f, 0f, 5f));
            var material = hull.GetComponentInChildren<MeshRenderer>().sharedMaterial;
            const float cut = -7.5f;
            const float ribSpacing = 1.7f;
            var ribHeights = new[] { 6.4f, 5f, 3.2f };
            for (var i = 0; i < ribHeights.Length; i++)
            {
                var x = cut - ribSpacing * (i + 1);
                parts.AddBox(hull, "Rib", material, new Vector3(x, ribHeights[i] / 2f, 3.75f), new Vector3(0.35f, ribHeights[i], 0.4f));
                parts.AddBox(hull, "Rib", material, new Vector3(x, ribHeights[i] * 0.35f, -3.75f),
                    new Vector3(0.35f, ribHeights[i] * 0.7f, 0.4f));
                parts.AddBox(hull, "Rib", material, new Vector3(x, 0.25f, 0f), new Vector3(0.35f, 0.5f, 8f));
            }

            // Una viga larga que las une, y otra atravesada en la entrada.
            parts.AddBox(hull, "Beam", material, new Vector3(cut - 2f, 4.4f, 3.75f), new Vector3(4.6f, 0.3f, 0.3f));
            parts.AddBox(hull, "Beam", material, new Vector3(cut + 0.4f, 3.2f, 0.3f), new Vector3(0.35f, 0.35f, 8.4f))
                .localRotation = Quaternion.Euler(24f, 0f, 0f);
            AddPlate(new Vector3(-15f, 0.2f, 3.5f), new Vector3(3.2f, 0.4f, 2.4f), new Vector3(6f, 35f, 9f));
            AddPlate(new Vector3(-9.5f, 0.5f, -5.6f), new Vector3(2.6f, 0.4f, 3f), new Vector3(38f, -20f, 12f));
            AddPlate(new Vector3(-14.5f, 0.1f, -1.5f), new Vector3(1.6f, 0.4f, 2.6f), new Vector3(-8f, 70f, 5f));

            void AddPlate(Vector3 position, Vector3 size, Vector3 tilt)
            {
                parts.AddBox(root, "Plate", material, position, size).localRotation = Quaternion.Euler(tilt);
            }
        }

        /// <param name="cut">Solo se copia lo que queda a la derecha, y se centra.</param>
        static Transform CopyShip(Transform ship, Transform root, float cut, Vector3 position, Vector3 tilt)
        {
            var hull = AddGroup(root, "Ship", position, 0f);
            hull.localRotation = Quaternion.Euler(tilt);

            // La mitad de lo que ocupa cortado: del corte a la proa hay 15 m.
            var shift = float.IsNegativeInfinity(cut) ? 0f : -7.5f;
            foreach (Transform part in ship)
            {
                if (part.name.StartsWith("Beacon") || part.name == "LootPoints")
                {
                    continue;
                }

                // Son cajas sin girar: se recortan por su ancho. El de la zona de peces está en su colisión.
                var barrier = part.name == BarrierLayer ? part.GetComponent<BoxCollider>() : null;
                var width = barrier == null ? part.localScale.x : barrier.size.x;
                var right = part.localPosition.x + width / 2f;
                var left = Mathf.Max(part.localPosition.x - width / 2f, cut);
                if (right <= left)
                {
                    continue;
                }

                var copy = Object.Instantiate(part.gameObject);
                copy.name = part.name;
                copy.transform.SetParent(hull, false);
                copy.transform.localPosition = new Vector3((left + right) / 2f + shift, part.localPosition.y, part.localPosition.z);
                if (barrier == null)
                {
                    copy.transform.localScale = new Vector3(right - left, part.localScale.y, part.localScale.z);
                }
                else
                {
                    copy.GetComponent<BoxCollider>().size = new Vector3(right - left, barrier.size.y, barrier.size.z);
                }
            }

            return hull;
        }

        // Común

        static Transform AddGroup(Transform parent, string name, Vector3 position, float heading)
        {
            var group = new GameObject(name).transform;
            group.SetParent(parent, false);
            group.SetLocalPositionAndRotation(position, Quaternion.Euler(0f, heading, 0f));
            return group;
        }

        static void AddBarrier(Transform parent, Vector3 center, Vector3 size)
        {
            var barrier = AddGroup(parent, BarrierLayer, center, 0f).gameObject;
            barrier.layer = LayerMask.NameToLayer(BarrierLayer);
            var volume = barrier.AddComponent<BoxCollider>();
            volume.isTrigger = true;
            volume.size = size;
        }

        /// <summary>Construye el lugar en una escena aparte, le busca puntos de botín y lo guarda.</summary>
        static void Create(string prefabName, string placeName, SerializedObject settings, Action<Transform> build)
        {
            var types = FindTypes(settings, placeName);
            var scene = EditorSceneManager.NewPreviewScene();
            try
            {
                var root = new GameObject(prefabName, typeof(Place));
                SceneManager.MoveGameObjectToScene(root, scene);
                build(root.transform);
                Physics.SyncTransforms();
                if (types[0].FindPropertyRelative("interior.cubesPerFloor").intValue > 0)
                {
                    OpenDoor(root.GetComponent<Place>(), types[0].FindPropertyRelative("loot").arraySize);
                }
                else
                {
                    AddLootPoints(root.GetComponent<Place>(), types[0], scene.GetPhysicsScene());
                }

                var prefab = PrefabUtility.SaveAsPrefabAsset(root, $"{PrefabFolder}/{prefabName}.prefab").GetComponent<Place>();
                types.ForEach(type => type.FindPropertyRelative("prefab").objectReferenceValue = prefab);
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        // Con interior, el botín está dentro.
        static void OpenDoor(Place place, int itemCount)
        {
            var airlock = place.transform.Find("Airlock");
            airlock.GetComponentInChildren<TextMesh>().text = "Entrada";

            // Aparte de la pieza, que tiene escala.
            var serialized = new SerializedObject(place);
            serialized.FindProperty("door").objectReferenceValue =
                AddGroup(airlock, "Entry", airlock.Find("Door").localPosition, 0f);
            serialized.FindProperty("loot").arraySize = itemCount;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        // El mismo tipo de lugar puede salir en las dos capas.
        static List<SerializedProperty> FindTypes(SerializedObject settings, string placeName)
        {
            var types = new List<SerializedProperty>();
            var layers = settings.FindProperty("layers");
            for (var layer = 0; layer < layers.arraySize; layer++)
            {
                var places = layers.GetArrayElementAtIndex(layer).FindPropertyRelative("places");
                for (var i = 0; i < places.arraySize; i++)
                {
                    var place = places.GetArrayElementAtIndex(i);
                    if (place.FindPropertyRelative("name").stringValue == placeName)
                    {
                        types.Add(place);
                    }
                }
            }

            return types;
        }

        // En el suelo y repartidos por todo el lugar, con los sólidos a más de un nadador.
        static void AddLootPoints(Place place, SerializedProperty type, PhysicsScene physics)
        {
            var reach = Mathf.Min(MaxLootDistance, type.FindPropertyRelative("flatRadius").floatValue - LootMargin,
                type.FindPropertyRelative("width").floatValue / 2f + 6f);
            var free = new List<Vector3>();
            const float goldenAngle = 137.508f;
            for (var i = 0; i < LootCandidates; i++)
            {
                var distance = reach * Mathf.Sqrt((i + 0.5f) / LootCandidates);
                var point = Quaternion.Euler(0f, i * goldenAngle, 0f) * Vector3.forward * distance;
                if (physics.OverlapCapsule(point, point + Vector3.up * 1.6f, 0.7f, new Collider[1], Physics.AllLayers,
                    QueryTriggerInteraction.Ignore) == 0)
                {
                    free.Add(point);
                }
            }

            var amounts = type.FindPropertyRelative("loot");
            var serialized = new SerializedObject(place);
            var groups = serialized.FindProperty("loot");
            groups.arraySize = amounts.arraySize;
            var root = AddGroup(place.transform, "LootPoints", Vector3.zero, 0f);

            // Primero las bombonas: son menos y así también quedan repartidas.
            for (var item = amounts.arraySize - 1; item >= 0; item--)
            {
                var max = amounts.GetArrayElementAtIndex(item).vector2IntValue.y;
                var count = max == 0 ? 0 : Mathf.Max(Mathf.CeilToInt(max * SpareShare), max + 2);
                var points = groups.GetArrayElementAtIndex(item).FindPropertyRelative("points");
                points.arraySize = count;
                for (var i = 0; i < count; i++)
                {
                    var index = (int)((i + 0.5f) * free.Count / count);
                    var point = AddGroup(root, $"Item{item} Point{i + 1}", free[index] + Vector3.up * Place.GetLootHeight(item), 0f);
                    points.GetArrayElementAtIndex(i).objectReferenceValue = point;
                    free.RemoveAt(index);
                }
            }

            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>Mallas y materiales de las bases, y cómo se añade una pieza.</summary>
        internal sealed class Parts
        {
            public readonly Mesh Hull8 = CreateHull();
            public readonly Mesh Cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            public readonly Mesh Quad = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            public readonly Material Hull = CreateLit("BaseHull", new Color(0.62f, 0.66f, 0.66f), Color.black);
            public readonly Material Frame = CreateLit("BaseFrame", new Color(0.16f, 0.19f, 0.21f), Color.black);
            public readonly Material Accent = CreateLit("BaseAccent", new Color(0.75f, 0.33f, 0.08f), Color.black);
            public readonly Material Glass = CreateLit("BaseGlass", new Color(0.1f, 0.12f, 0.12f), new Color(0.95f, 0.75f, 0.4f) * 1.3f);
            public readonly Material Lamp = CreateLamp();

            /// <summary>Con el casco de ocho lados, macizo.</summary>
            public void AddHull(Transform parent, string name, Material material, Vector3 position, Vector3 size, Vector3 angles)
            {
                var part = AddDecoration(parent, name, Hull8, material, position, size);
                part.localRotation = Quaternion.Euler(angles);
                part.gameObject.layer = LayerMask.NameToLayer(SolidLayer);
                var solid = part.gameObject.AddComponent<MeshCollider>();
                solid.convex = true;
                solid.sharedMesh = Hull8;
            }

            public Transform AddBox(Transform parent, string name, Material material, Vector3 position, Vector3 size)
            {
                var part = AddDecoration(parent, name, Cube, material, position, size);
                part.gameObject.layer = LayerMask.NameToLayer(SolidLayer);
                part.gameObject.AddComponent<BoxCollider>();
                return part;
            }

            /// <summary>Sin colisión.</summary>
            public Transform AddDecoration(Transform parent, string name, Mesh mesh, Material material, Vector3 position, Vector3 size)
            {
                var part = AddGroup(parent, name, position, 0f);
                part.localScale = size;
                part.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
                var view = part.gameObject.AddComponent<MeshRenderer>();
                view.sharedMaterial = material;
                view.shadowCastingMode = ShadowCastingMode.Off;
                return part;
            }

            public void AddText(Transform parent, string content, Vector3 position)
            {
                // Se lee desde fuera: un texto se ve por su lado de atrás.
                var text = AddGroup(parent, "Text", position, 180f).gameObject.AddComponent<TextMesh>();
                text.text = content;
                text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                text.fontSize = 64;
                text.characterSize = 0.06f;
                text.anchor = TextAnchor.MiddleCenter;
                text.alignment = TextAlignment.Center;
                text.color = new Color32(0xFA, 0xF0, 0xF8, 0xFF);
                text.GetComponent<MeshRenderer>().sharedMaterial = Load("SignText");
            }

            public Material Load(string name) => AssetDatabase.LoadAssetAtPath<Material>($"{MaterialFolder}{name}.mat");

            public static Material CreateLit(string name, Color color, Color emission)
            {
                var material = LoadOrCreate(name, "Universal Render Pipeline/Lit");
                material.SetColor("_BaseColor", color);
                material.SetFloat("_Smoothness", 0.3f);
                if (emission != Color.black)
                {
                    material.SetColor("_EmissionColor", emission);
                    material.EnableKeyword("_EMISSION");
                    material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeDirectEmission;
                }

                EditorUtility.SetDirty(material);
                return material;
            }

            // El mismo brillo sin niebla de las balizas, blanco y fijo.
            static Material CreateLamp()
            {
                var material = LoadOrCreate("BaseLamp", "Submarine/BeaconUnlit");
                material.SetColor("_Color", new Color(1.2f, 1.25f, 1.3f));
                material.SetFloat("_Range", 70f);
                material.SetFloat("_BlinkPeriod", 0f);
                EditorUtility.SetDirty(material);
                return material;
            }

            static Material LoadOrCreate(string name, string shader)
            {
                var path = $"{MaterialFolder}{name}.mat";
                var material = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (material == null)
                {
                    material = new Material(Shader.Find(shader));
                    AssetDatabase.CreateAsset(material, path);
                }

                return material;
            }

            // Un tubo de ocho lados y 1 m, con los extremos más estrechos. Cada cara, con sus vértices: aristas marcadas.
            static Mesh CreateHull()
            {
                const int sides = 8;
                const float flat = 0.2071f;
                const float endWidth = 0.84f;
                const float endLength = 0.07f;
                var outline = new[]
                {
                    new Vector3(flat, 0.5f), new Vector3(0.5f, flat), new Vector3(0.5f, -flat), new Vector3(flat, -0.5f),
                    new Vector3(-flat, -0.5f), new Vector3(-0.5f, -flat), new Vector3(-0.5f, flat), new Vector3(-flat, 0.5f)
                };
                var rings = new[] { (-0.5f, endWidth), (endLength - 0.5f, 1f), (0.5f - endLength, 1f), (0.5f, endWidth) };
                var vertices = new List<Vector3>();
                var triangles = new List<int>();
                for (var side = 0; side < sides; side++)
                {
                    var next = (side + 1) % sides;
                    for (var ring = 0; ring < rings.Length - 1; ring++)
                    {
                        AddFace(OnRing(side, ring), OnRing(next, ring), OnRing(next, ring + 1), OnRing(side, ring + 1));
                    }

                    var last = rings.Length - 1;
                    AddFace(Vector3.forward * -0.5f, OnRing(next, 0), OnRing(side, 0));
                    AddFace(Vector3.forward * 0.5f, OnRing(side, last), OnRing(next, last));
                }

                var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(HullPath);
                if (mesh == null)
                {
                    mesh = new Mesh();
                    AssetDatabase.CreateAsset(mesh, HullPath);
                }

                mesh.Clear();
                mesh.SetVertices(vertices);
                mesh.SetTriangles(triangles, 0);
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                EditorUtility.SetDirty(mesh);
                return mesh;

                Vector3 OnRing(int side, int ring) => outline[side] * rings[ring].Item2 + Vector3.forward * rings[ring].Item1;

                void AddFace(params Vector3[] corners)
                {
                    for (var i = 2; i < corners.Length; i++)
                    {
                        triangles.Add(vertices.Count);
                        triangles.Add(vertices.Count + i);
                        triangles.Add(vertices.Count + i - 1);
                    }

                    vertices.AddRange(corners);
                }
            }
        }
    }
}
