using System.Collections.Generic;
using Twin.Devices;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Twin.EditorTools
{
    // Menu "Twin > Build ... Scene": generates a playable greybox scene per scenario with every device wired.
    // ponytail: primitives only. Swap in real 1:1 models later; keep the device components and IDs.
    public static class TwinSceneBuilder
    {
        static readonly Color Grey = new Color(.55f, .55f, .55f), Dark = new Color(.2f, .2f, .22f),
            Asphalt = new Color(.15f, .15f, .15f), Wood = new Color(.6f, .45f, .3f), White = Color.white,
            Yellow = new Color(1f, .8f, .1f), Wall = new Color(.85f, .85f, .82f), Grass = new Color(.3f, .5f, .3f), Blue = new Color(.2f, .4f, .9f), Floor = new Color(.62f, .5f, .38f);

        [MenuItem("Twin/Build Parking Scene")]
        static void Parking()
        {
            var root = Begin("smart-parking", "Parking", new Vector3(0, 14, -24), new Vector3(0, 0, 0));
            Box("Grass", root, new Vector3(0, -0.12f, 0), new Vector3(60, 0.1f, 60), Grass);
            Box("Ground", root, new Vector3(0, -0.05f, 0), new Vector3(30, 0.1f, 30), Asphalt);
            var booth = Box("GuardBooth", root, new Vector3(-7, 1.25f, -10), new Vector3(2.5f, 2.5f, 2.5f), White);
            Device<EnvSensor>(Box("EnvSensor", booth.transform, new Vector3(0, 0.55f, 0), Vector3.one * 0.1f, Blue), "env-parking-01", "Car park weather sensor", "guard booth", "temperature sensor", "humidity sensor");

            // ETC barrier: arm pivots at the post top.
            var gate = new GameObject("Gate"); gate.transform.SetParent(root); gate.transform.position = new Vector3(-4, 0, -10);
            Box("Post", gate.transform, new Vector3(-4, 0.6f, -10), new Vector3(0.4f, 1.2f, 0.4f), Yellow);
            var pivot = new GameObject("ArmPivot").transform; pivot.SetParent(gate.transform); pivot.position = new Vector3(-4, 1.1f, -10);
            Box("Arm", pivot, new Vector3(-2f, 1.1f, -10), new Vector3(4f, 0.12f, 0.12f), Color.red);
            Device<Barrier>(gate, "actuator-gate-01", "Entrance barrier", "car park entrance", "gate", "boom gate", "ETC barrier", "entry barrier").arm = pivot;

            // Display board with live free-space count.
            var board = Box("EntryDisplay", root, new Vector3(-9.5f, 2.5f, -10), new Vector3(3, 1, 0.2f), Dark);
            Box("Pole", board.transform, new Vector3(-9.5f, 1f, -10), new Vector3(0.15f, 2f, 0.15f), Grey);
            var tm = Text(board.transform, new Vector3(-9.5f, 2.5f, -10.15f), "FREE");
            Device<ParkingDisplay>(board, "display-entry-01", "Entrance display", "car park entrance", "LED screen", "sign", "free space board").text = tm;

            // 2 rows x 4 spaces, each one geomagnetic sensor (space turns red when occupied).
            int n = 1;
            for (int row = 0; row < 2; row++)
                for (int col = 0; col < 4; col++)
                {
                    var s = Box($"Space{n:00}", root, new Vector3(-4.5f + col * 3f, 0.02f, 2 + row * 7f), new Vector3(2.6f, 0.04f, 5f), new Color(.2f, .62f, .35f));
                    var g = Device<GeomagneticSensor>(s, $"geomag-space-{n:00}", $"Parking space {n}", row == 0 ? "front row" : "back row", $"space {n}", $"bay {n}", "parking spot");
                    n++;
                    g.indicator = s.GetComponentInChildren<Renderer>();
                }

            // Props: replaced by Assets/Twin/Models/Car.fbx, Tree.fbx etc. when present.
            Box("Car", root, new Vector3(-2f, 0.75f, -14f), new Vector3(1.9f, 1.5f, 4.2f), Blue);
            Box("Taxi", root, new Vector3(9f, 0.75f, -4f), new Vector3(1.9f, 1.5f, 4.2f), Color.red);
            for (int i = 0; i < 4; i++) Box("Tree", root, new Vector3(13f, 2f, -12f + i * 7f), new Vector3(2f, 4f, 2f), new Color(.2f, .5f, .2f));
            for (int i = 0; i < 3; i++) Box("Cone", root, new Vector3(1f + i * 0.8f, 0.35f, -10.6f), new Vector3(0.4f, 0.7f, 0.4f), new Color(1f, .5f, 0));
            foreach (var x in new[] { -8f, 4f }) Box("StreetLight", root, new Vector3(x, 2.5f, 12f), new Vector3(1.2f, 5f, 1.2f), Grey);
            Cam(root, "camera-entry-01", "Entrance camera", "car park entrance", new Vector3(-6, 4, -14), new Vector3(-2, 0.5f, -9));
            End("Parking");
        }

        [MenuItem("Twin/Build Home Scene")]
        static void Home()
        {
            var root = Begin("smart-home", "Home", new Vector3(0, 9, -9), new Vector3(0, 0, 0.5f));
            // 2x2 rooms, 5x5 m each, cut-away 1 m walls so the roam camera can see in.
            var rooms = new[] { ("living", "living room", -2.5f, -2.5f), ("kitchen", "kitchen", 2.5f, -2.5f), ("bedroom", "bedroom", -2.5f, 2.5f), ("bathroom", "bathroom", 2.5f, 2.5f) };
            foreach (var (name, room, x, z) in rooms)
            {
                var r = Box(name, root, new Vector3(x, -0.05f, z), new Vector3(5, 0.1f, 5), Floor);
                Box("WallN", r.transform, new Vector3(x, 0.5f, z + 2.45f), new Vector3(5, 1, 0.1f), Wall);
                Box("WallW", r.transform, new Vector3(x - 2.45f, 0.5f, z), new Vector3(0.1f, 1, 5), Wall);
                Lamp(root, $"light-{name}-01", room, new Vector3(x, 2.4f, z));
            }
            Box("Sofa", root, new Vector3(-3, 0.4f, -3.5f), new Vector3(2.2f, 0.8f, 0.9f), Blue);
            Box("Bed", root, new Vector3(-3, 0.3f, 3.5f), new Vector3(1.8f, 0.6f, 2.2f), Wood);
            for (int i = 0; i < 3; i++) Box("Counter", root, new Vector3(0.9f + i * 0.9f, 0.45f, -4.6f), new Vector3(0.9f, 0.9f, 0.6f), Grey);
            Box("Stove", root, new Vector3(3.6f, 0.45f, -4.6f), new Vector3(0.9f, 0.9f, 0.6f), Dark);
            Box("Sink", root, new Vector3(4.5f, 0.45f, 4.6f), new Vector3(0.6f, 0.9f, 0.5f), White);
            Box("CoffeeTable", root, new Vector3(-3f, 0.2f, -2.2f), new Vector3(1.2f, 0.4f, 0.6f), Wood);
            Box("Rug", root, new Vector3(-3f, 0.01f, -2.4f), new Vector3(2.6f, 0.02f, 1.8f), new Color(.6f, .3f, .3f));
            Box("Plant", root, new Vector3(-0.6f, 0.4f, -4.5f), new Vector3(0.5f, 0.8f, 0.5f), new Color(.2f, .5f, .2f));
            Box("Fridge", root, new Vector3(4.5f, 0.9f, -4.4f), new Vector3(0.8f, 1.8f, 0.7f), White);
            Box("TV", root, new Vector3(-3f, 0.8f, -0.4f), new Vector3(1.4f, 0.8f, 0.1f), Dark);
            Box("Toilet", root, new Vector3(4.4f, 0.4f, 1f), new Vector3(0.45f, 0.8f, 0.7f), White);
            Box("Bathtub", root, new Vector3(3.5f, 0.3f, 3.5f), new Vector3(1.6f, 0.6f, 0.8f), White);

            // Curtain on the living-room south window, anchored at the left edge so it shrinks sideways.
            var curtainGo = new GameObject("Curtain"); curtainGo.transform.SetParent(root); curtainGo.transform.position = new Vector3(-4.5f, 1.2f, -4.95f);
            var panel = new GameObject("PanelPivot").transform; panel.SetParent(curtainGo.transform); panel.localPosition = Vector3.zero;
            Box("Cloth", panel, new Vector3(-3f, 1.2f, -4.95f), new Vector3(3, 1.6f, 0.05f), new Color(.7f, .2f, .3f));
            Device<Curtain>(curtainGo, "curtain-living-01", "Living room curtain", "living room", "blinds", "drapes", "window curtain").panel = panel;

            var ac = Box("AirConditioner", root, new Vector3(-0.4f, 2.2f, -3f), new Vector3(0.25f, 0.3f, 1f), White);
            Device<ParticleDevice>(ac, "ac-living-01", "Living room air conditioner", "living room", "AC", "aircon", "air conditioning", "cooler").effect = Particles(ac.transform, new Color(.7f, .9f, 1f), Vector3.left);
            var hum = Box("Humidifier", root, new Vector3(-1f, 0.25f, 4f), new Vector3(0.3f, 0.5f, 0.3f), White, PrimitiveType.Cylinder);
            Device<ParticleDevice>(hum, "humidifier-bedroom-01", "Bedroom humidifier", "bedroom", "mister", "diffuser").effect = Particles(hum.transform, new Color(1, 1, 1, .6f), Vector3.up);

            Device<EnvSensor>(Box("EnvSensor", root, new Vector3(-0.3f, 1.5f, -1f), Vector3.one * 0.12f, Blue), "env-living-01", "Living room climate sensor", "living room", "thermometer", "temperature sensor");
            Cam(root, "camera-door-01", "Front door camera", "front door", new Vector3(4.6f, 2.3f, -4.6f), new Vector3(0, 0.5f, 0));
            End("Home");
        }

        [MenuItem("Twin/Build Traffic Scene")]
        static void Traffic()
        {
            var root = Begin("smart-traffic", "Traffic", new Vector3(18, 16, -18), Vector3.zero);
            Box("Ground", root, new Vector3(0, -0.06f, 0), new Vector3(60, 0.1f, 60), new Color(.3f, .5f, .3f));
            Box("RoadNS", root, new Vector3(0, 0, 0), new Vector3(8, 0.02f, 60), Asphalt);
            Box("RoadEW", root, new Vector3(0, 0.005f, 0), new Vector3(60, 0.02f, 8), Asphalt);
            for (float d = -28; d <= 28; d += 3)
                if (Mathf.Abs(d) > 6)
                {
                    Box("LaneMark", root, new Vector3(0, 0.02f, d), new Vector3(0.15f, 0.01f, 1.5f), White);
                    Box("LaneMark", root, new Vector3(d, 0.02f, 0), new Vector3(1.5f, 0.01f, 0.15f), White);
                }

            var go = new GameObject("Intersection"); go.transform.SetParent(root);
            var ti = Device<TrafficIntersection>(go, "signal-intersection-01", "Main intersection signals", "main crossroads", "traffic lights", "traffic signal", "stoplight");
            // Each head sits on the far-right corner for traffic approaching from that direction.
            ti.north = Signal(go.transform, "North", new Vector3(-5, 0, 5), 180);
            ti.south = Signal(go.transform, "South", new Vector3(5, 0, -5), 0);
            ti.east = Signal(go.transform, "East", new Vector3(5, 0, 5), 270);
            ti.west = Signal(go.transform, "West", new Vector3(-5, 0, -5), 90);

            foreach (var (b, x, z) in new[] { ("Building", 14f, 14f), ("Building2", -14f, 14f), ("Building3", 14f, -14f), ("Shop", -14f, -14f) })
                Box(b, root, new Vector3(x, 6f, z), new Vector3(16f, 12f, 16f), new Color(.6f, .6f, .65f));
            Box("Car", root, new Vector3(-2f, 0.75f, 14f), new Vector3(1.9f, 1.5f, 4.2f), Blue);
            Box("Taxi", root, new Vector3(14f, 0.75f, 2f), new Vector3(4.2f, 1.5f, 1.9f), Color.red);
            Box("Van", root, new Vector3(2f, 1f, -16f), new Vector3(2f, 2f, 4.6f), White);
            foreach (var (x, z) in new[] { (5.5f, 12f), (-5.5f, -12f), (12f, -5.5f), (-12f, 5.5f) })
                Box("StreetLight", root, new Vector3(x, 2.5f, z), new Vector3(1.2f, 5f, 1.2f), Grey);
            Device<EnvSensor>(Box("EnvSensor", root, new Vector3(6, 3, -6), Vector3.one * 0.2f, Blue), "env-intersection-01", "Roadside weather sensor", "main crossroads", "temperature sensor");
            Cam(root, "camera-intersection-01", "Intersection camera", "main crossroads", new Vector3(-7, 7, -7), Vector3.zero);
            End("Traffic");
        }

        [MenuItem("Twin/Build Sorting Scene")]
        static void Sorting()
        {
            var root = Begin("smart-sorting", "Sorting", new Vector3(8, 9, -9), new Vector3(0, 0.8f, 0));
            Box("Floor", root, new Vector3(0, -0.05f, 0), new Vector3(14, 0.1f, 14), Grey);
            var belt = Box("Conveyor", root, new Vector3(0, 0.7f, 0), new Vector3(1.2f, 0.2f, 8f), Dark);
            var items = new List<Transform>();
            var colors = new[] { Color.red, Color.green, Blue, Yellow, Color.red };
            for (int i = 0; i < colors.Length; i++)
                items.Add(Box($"Item{i}", root, new Vector3(0, 0.95f, -3.5f + i * 1.6f), Vector3.one * 0.3f, colors[i]).transform);
            var conv = Device<Conveyor>(belt, "conveyor-01", "Sorting conveyor", "sorting line", "belt", "conveyor belt", "line");
            conv.items = items.ToArray();

            var arm = new GameObject("RobotArm"); arm.transform.SetParent(root); arm.transform.position = new Vector3(1.6f, 0, 2.5f);
            Box("Base", arm.transform, new Vector3(1.6f, 0.4f, 2.5f), new Vector3(0.6f, 0.4f, 0.6f), Yellow, PrimitiveType.Cylinder);
            var basePivot = Pivot("BasePivot", arm.transform, new Vector3(1.6f, 0.8f, 2.5f));
            Box("UpperArm", basePivot, new Vector3(1.6f, 1.3f, 2.5f), new Vector3(0.2f, 1f, 0.2f), Yellow);
            var elbow = Pivot("Elbow", basePivot, new Vector3(1.6f, 1.8f, 2.5f));
            Box("Forearm", elbow, new Vector3(1.0f, 1.8f, 2.5f), new Vector3(1.2f, 0.15f, 0.15f), Yellow);
            var ra = Device<RobotArm>(arm, "robot-arm-01", "Sorting robot arm", "sorting line", "robot", "manipulator", "picker", "gripper");
            ra.basePivot = basePivot; ra.elbow = elbow;
            Box("Shelf", root, new Vector3(-5f, 1.5f, 4f), new Vector3(3f, 3f, 1f), Wood);
            Box("ControlPanel", root, new Vector3(-1.5f, 0.6f, -4.5f), new Vector3(0.8f, 1.2f, 0.5f), Blue);
            Box("Bin", root, new Vector3(3.5f, 0.4f, 2.5f), new Vector3(1f, 0.8f, 1f), Wood);
            for (int i = 0; i < 3; i++) Box("Parcel", root, new Vector3(-5.8f + i * 0.8f, 0.3f, 2.8f), Vector3.one * 0.6f, Wood);
            Box("Desk", root, new Vector3(-3.5f, 0.4f, -4.5f), new Vector3(1.6f, 0.8f, 0.8f), Wood);
            Box("Monitor", root, new Vector3(-3.5f, 1.05f, -4.6f), new Vector3(0.6f, 0.5f, 0.2f), Dark);

            Device<EnvSensor>(Box("EnvSensor", root, new Vector3(-3, 1.5f, 0), Vector3.one * 0.15f, Blue), "env-workshop-01", "Workshop climate sensor", "workshop", "temperature sensor");
            Cam(root, "camera-sorting-01", "Sorting line camera", "sorting line", new Vector3(0, 4, -4), new Vector3(0, 0.8f, 0));
            End("Sorting");
        }

        // ---------- helpers ----------

        static Transform Begin(string scenario, string name, Vector3 camPos, Vector3 lookAt)
        {
            EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            var root = new GameObject(name).transform;

            var cam = Camera.main;
            cam.transform.position = camPos;
            cam.transform.LookAt(lookAt);
            var roam = cam.gameObject.AddComponent<RoamCamera>();
            Look(cam);

            var twin = new GameObject("Twin");
            twin.AddComponent<TwinBridge>().scenarioId = scenario;
            twin.AddComponent<DeviceInspector>().roam = roam;
            twin.AddComponent<TwinStyle>();
            return root;
        }

        // URP lighting: soft-shadow sun, procedural sky + ambient, light haze, global post-processing, SMAA.
        static void Look(Camera cam)
        {
            if (!(GraphicsSettings.defaultRenderPipeline is UniversalRenderPipelineAsset)) TwinRenderSetup.Setup();
            var data = cam.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            data.antialiasingQuality = AntialiasingQuality.High;
            cam.fieldOfView = 50;

            var sun = Object.FindFirstObjectByType<Light>();
            sun.shadows = LightShadows.Soft; sun.intensity = 1.25f; sun.color = new Color(1f, .95f, .86f);
            sun.transform.rotation = Quaternion.Euler(38, -40, 0);

            var skyPath = "Assets/Twin/Rendering/Sky.mat";
            var sky = AssetDatabase.LoadAssetAtPath<Material>(skyPath);
            if (sky == null)
            {
                sky = new Material(Shader.Find("Skybox/Procedural"));
                sky.SetFloat("_SunSize", 0.035f); sky.SetFloat("_AtmosphereThickness", 0.9f); sky.SetFloat("_Exposure", 1.15f);
                sky.SetColor("_SkyTint", new Color(.45f, .6f, .85f)); sky.SetColor("_GroundColor", new Color(.35f, .37f, .4f));
                AssetDatabase.CreateAsset(sky, skyPath);
            }
            RenderSettings.skybox = sky;
            RenderSettings.sun = sun;
            RenderSettings.ambientMode = AmbientMode.Skybox;
            RenderSettings.ambientIntensity = 1.1f;
            RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Exponential; RenderSettings.fogDensity = 0.006f;
            RenderSettings.fogColor = new Color(.72f, .78f, .86f);
            DynamicGI.UpdateEnvironment();

            var vol = new GameObject("PostFX").AddComponent<Volume>();
            vol.isGlobal = true; vol.sharedProfile = TwinRenderSetup.Profile();
        }

        static void End(string name)
        {
            Folder("Assets/Twin/Scenes");
            var path = $"Assets/Twin/Scenes/{name}.unity";
            EditorSceneManager.SaveScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene(), path);
            Debug.Log($"[Twin] built {path}");
        }

        static T Device<T>(GameObject go, string id, string title, string location, params string[] aliases) where T : TwinDevice
        {
            var d = go.AddComponent<T>();
            d.deviceId = id; d.displayName = title; d.location = location; d.aliases = aliases;
            return d;
        }

        // scale is world size: divided by the parent's scale so children of scaled boxes don't stretch.
        // If Assets/Twin/Models/<name>.(prefab|fbx|obj|glb|gltf) exists, that model is used instead of the primitive.
        static GameObject Box(string name, Transform parent, Vector3 worldPos, Vector3 scale, Color c, PrimitiveType type = PrimitiveType.Cube)
        {
            var model = FindModel(name);
            if (model != null) return ModelIn(model, name, parent, worldPos, scale);
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = worldPos;
            var ps = parent != null ? parent.lossyScale : Vector3.one;
            go.transform.localScale = new Vector3(scale.x / ps.x, scale.y / ps.y, scale.z / ps.z);
            go.GetComponentInChildren<Renderer>().sharedMaterial = Mat(c);
            return go;
        }

        // Bundled CC0 Kenney models (kenney.nl) used for a part name when no Assets/Twin/Models/<name>.* override exists.
        static readonly Dictionary<string, string> Kenney = new Dictionary<string, string>
        {
            ["Car"] = "car-kit/sedan", ["Taxi"] = "car-kit/taxi", ["SUV"] = "car-kit/suv", ["Van"] = "car-kit/van",
            ["Police"] = "car-kit/police", ["Cone"] = "car-kit/cone",
            ["Tree"] = "city-kit-suburban/tree-large", ["SmallTree"] = "city-kit-suburban/tree-small",
            ["Planter"] = "city-kit-suburban/planter", ["Fence"] = "city-kit-suburban/fence-1x4",
            ["Building"] = "city-kit-commercial/building-skyscraper-a", ["Building2"] = "city-kit-commercial/building-skyscraper-b",
            ["Building3"] = "city-kit-commercial/building-skyscraper-c", ["Building4"] = "city-kit-commercial/building-skyscraper-e",
            ["Shop"] = "city-kit-commercial/building-a",
            ["StreetLight"] = "city-kit-roads/light-square", ["StopSign"] = "city-kit-roads/road-sign-stop",
            ["RoadBarrier"] = "city-kit-roads/construction-barrier", ["Dumpster"] = "city-kit-roads/dumpster",
            ["Sofa"] = "furniture-kit/loungeSofa", ["Bed"] = "furniture-kit/bedDouble", ["Counter"] = "furniture-kit/kitchenCabinet",
            ["Stove"] = "furniture-kit/kitchenStove", ["Fridge"] = "furniture-kit/kitchenFridgeLarge", ["TV"] = "furniture-kit/televisionModern",
            ["Toilet"] = "furniture-kit/toilet", ["Bathtub"] = "furniture-kit/bathtub", ["Sink"] = "furniture-kit/bathroomSink",
            ["CoffeeTable"] = "furniture-kit/tableCoffee", ["Plant"] = "furniture-kit/pottedPlant", ["Rug"] = "furniture-kit/rugRectangle",
            ["Desk"] = "furniture-kit/desk", ["Monitor"] = "furniture-kit/computerScreen",
            ["Shelf"] = "furniture-kit/bookcaseOpen", ["Bin"] = "furniture-kit/cardboardBoxOpen", ["Parcel"] = "furniture-kit/cardboardBoxClosed",
        };

        static GameObject FindModel(string name)
        {
            foreach (var ext in new[] { "prefab", "fbx", "obj", "glb", "gltf" })
            {
                var m = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Twin/Models/{name}.{ext}");
                if (m != null) return m;
            }
            return Kenney.TryGetValue(name, out var k) ? AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Twin/Models/Kenney/{k}.fbx") : null;
        }

        // Model uniformly scaled to fit the greybox size, centred on it, with a BoxCollider for clicking.
        static GameObject ModelIn(GameObject model, string name, Transform parent, Vector3 worldPos, Vector3 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = worldPos;
            var ps = parent != null ? parent.lossyScale : Vector3.one;
            go.transform.localScale = new Vector3(1 / ps.x, 1 / ps.y, 1 / ps.z); // world scale 1
            go.AddComponent<BoxCollider>().size = size;

            var vis = (GameObject)PrefabUtility.InstantiatePrefab(model, go.transform);
            vis.transform.localPosition = Vector3.zero;
            var b = Bounds(vis);
            // ponytail: footprint heuristic; long side of the model follows the long side of the slot. Add a yaw arg if a model faces backwards.
            if (Mathf.Abs(size.x - size.z) > 0.1f && (size.x > size.z) != (b.size.x > b.size.z))
            {
                vis.transform.Rotate(0, 90, 0, Space.World);
                b = Bounds(vis);
            }
            if (b.size.x > 0 && b.size.y > 0 && b.size.z > 0)
            {
                vis.transform.localScale *= Mathf.Min(size.x / b.size.x, size.y / b.size.y, size.z / b.size.z);
                var nb = Bounds(vis); // centred in x/z, standing on the bottom of the slot
                vis.transform.position += new Vector3(worldPos.x - nb.center.x, worldPos.y - size.y / 2 - nb.min.y, worldPos.z - nb.center.z);
            }
            return go;
        }

        static Bounds Bounds(GameObject g)
        {
            var rs = g.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return new Bounds(g.transform.position, Vector3.zero);
            var b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            return b;
        }

        static Transform Pivot(string name, Transform parent, Vector3 worldPos)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.position = worldPos;
            return t;
        }

        static TextMesh Text(Transform parent, Vector3 worldPos, string s)
        {
            var go = new GameObject("Text");
            go.transform.SetParent(parent, true);
            go.transform.position = worldPos;
            go.transform.rotation = Quaternion.identity;
            go.transform.localScale = new Vector3(0.1f / parent.lossyScale.x, 0.1f / parent.lossyScale.y, 1);
            var tm = go.AddComponent<TextMesh>();
            tm.text = s; tm.anchor = TextAnchor.MiddleCenter; tm.fontSize = 48; tm.characterSize = 0.35f; tm.color = Color.green;
            tm.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            go.GetComponent<MeshRenderer>().sharedMaterial = tm.font.material;
            return tm;
        }

        static void Lamp(Transform root, string id, string room, Vector3 pos)
        {
            var bulb = Box(id, root, pos, Vector3.one * 0.25f, Color.gray, PrimitiveType.Sphere);
            var l = bulb.AddComponent<Light>();
            l.type = LightType.Point; l.range = 6; l.intensity = 1.5f; l.enabled = false; // LightSwitch starts off
            var sw = Device<LightSwitch>(bulb, id, $"{room} light", room, "lamp", "ceiling light", "lights");
            sw.lamp = l; sw.bulb = bulb.GetComponentInChildren<Renderer>();
        }

        static ParticleSystem Particles(Transform parent, Color c, Vector3 dir)
        {
            var go = new GameObject("Effect");
            go.transform.SetParent(parent, false);
            go.transform.rotation = Quaternion.LookRotation(dir);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false; main.startSpeed = 1.2f; main.startSize = 0.15f; main.startLifetime = 1.5f; main.startColor = c;
            var shape = ps.shape; shape.angle = 15f;
            go.GetComponent<ParticleSystemRenderer>().sharedMaterial = AssetDatabase.GetBuiltinExtraResource<Material>("Default-ParticleSystem.mat");
            return ps;
        }

        static TrafficIntersection.Head Signal(Transform parent, string name, Vector3 pos, float facingY)
        {
            var pole = new GameObject($"Signal{name}").transform;
            pole.SetParent(parent, false);
            pole.position = pos; pole.rotation = Quaternion.Euler(0, facingY, 0);
            Box("Pole", pole, pos + Vector3.up * 1.75f, new Vector3(0.2f, 3.5f, 0.2f), Grey);
            var housing = Box("Housing", pole, pos + Vector3.up * 3.6f, new Vector3(0.5f, 1.4f, 0.4f), Dark);
            housing.transform.rotation = pole.rotation;
            Renderer Bulb(float y, Color c)
            {
                var s = Box("Lamp", pole, pos + Vector3.up * y - pole.forward * 0.22f, Vector3.one * 0.32f, c * 0.15f, PrimitiveType.Sphere);
                return s.GetComponentInChildren<Renderer>();
            }
            return new TrafficIntersection.Head { red = Bulb(4.05f, Color.red), yellow = Bulb(3.6f, Color.yellow), green = Bulb(3.15f, Color.green) };
        }

        // Disabled Camera = no extra rendering; it only provides pose/FOV for the metadata topic.
        static void Cam(Transform root, string id, string title, string location, Vector3 pos, Vector3 lookAt)
        {
            var go = new GameObject(id);
            go.transform.SetParent(root, false);
            go.transform.position = pos;
            go.transform.LookAt(lookAt);
            var cam = go.AddComponent<Camera>();
            cam.enabled = false;
            Device<TwinCamera>(go, id, title, location, "camera", "CCTV", "webcam");
            var body = Box("Body", go.transform, pos, new Vector3(0.3f, 0.25f, 0.5f), Dark);
            body.transform.rotation = go.transform.rotation;
        }

        static readonly Dictionary<Color, Material> mats = new Dictionary<Color, Material>();

        // Saved as assets so the materials survive scene save/reload. Works in Built-in and URP projects.
        static Material Mat(Color c)
        {
            if (mats.TryGetValue(c, out var m) && m != null) return m;
            Folder("Assets/Twin/Generated");
            var path = $"Assets/Twin/Generated/{ColorUtility.ToHtmlStringRGBA(c)}.mat";
            m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                var shader = Shader.Find("Universal Render Pipeline/Lit");
                if (shader == null) shader = Shader.Find("Standard");
                m = new Material(shader) { color = c };
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
                if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.35f);
                AssetDatabase.CreateAsset(m, path);
            }
            return mats[c] = m;
        }

        static void Folder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            var parent = System.IO.Path.GetDirectoryName(path).Replace('\\', '/');
            Folder(parent);
            AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(path));
        }
    }
}
