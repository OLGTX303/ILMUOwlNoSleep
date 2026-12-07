using System.Collections.Generic;
using Twin.Devices;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Twin.EditorTools;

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
            var root = Begin("smart-parking", "Parking", new Vector3(0, 21, -34), new Vector3(0, 0, 4));
            Surface(Box("Grass", root, new Vector3(0, -0.12f, 0), new Vector3(100, 0.1f, 100), Grass), "Grass/GrassGround.jpg", 4f, 0.1f);
            // Lot: x -25..25, z -15..25, ringed by a 0.3 m paved kerb (open at the entrance lane x -5..1).
            Surface(Box("Ground", root, new Vector3(0, -0.05f, 5), new Vector3(50, 0.1f, 40), Asphalt), "Road/Asphalt.jpg", 4f, 0.55f);
            foreach (var (c, sz) in new[] { (new Vector3(0, 0.075f, 25.15f), new Vector3(50.6f, 0.15f, 0.3f)), (new Vector3(-25.15f, 0.075f, 5), new Vector3(0.3f, 0.15f, 40.6f)),
                                            (new Vector3(25.15f, 0.075f, 5), new Vector3(0.3f, 0.15f, 40.6f)), (new Vector3(-15.15f, 0.075f, -15.15f), new Vector3(20.3f, 0.15f, 0.3f)),
                                            (new Vector3(13.15f, 0.075f, -15.15f), new Vector3(24.3f, 0.15f, 0.3f)) })
                Surface(Box("Kerb", root, c, sz, new Color(.68f, .68f, .66f)), "Road/Paving.jpg", 1f, 0.2f);
            var rng = new System.Random(7); // fixed seed: same tufts every build
            for (int placed = 0; placed < 48;)
            {
                float gx = (float)rng.NextDouble() * 96 - 48, gz = (float)rng.NextDouble() * 96 - 48, k = 0.6f + (float)rng.NextDouble() * 0.5f;
                if (Mathf.Abs(gx) < 27 && gz > -17 && gz < 27) continue; // keep off the lot
                Box("GrassPatch", root, new Vector3(gx, -0.07f + 0.18f * k, gz), new Vector3(1.84f, 0.36f, 1.86f) * k, Grass, PrimitiveType.Cube, new Vector3(0, rng.Next(360), 0));
                placed++;
            }
            var booth = Box("GuardBooth", root, new Vector3(-8.5f, 2f, -12.4f), new Vector3(4.4f, 4f, 4.4f), White); // set back from the gate, clear of the display board
            var parkEnv = Device<EnvSensor>(Box("EnvSensor", booth.transform, new Vector3(0, 0.55f, 0), Vector3.one * 0.1f, Blue), "env-parking-01", "Car park weather sensor", "guard booth", "temperature sensor", "humidity sensor");

            // ETC barrier: arm pivots at the post top.
            var gate = new GameObject("Gate"); gate.transform.SetParent(root); gate.transform.position = new Vector3(-4, 0, -10);
            Box("Post", gate.transform, new Vector3(-4, 0.55f, -10), new Vector3(0.35f, 1.1f, 0.3f), Yellow);
            Box("PostCap", gate.transform, new Vector3(-4, 1.12f, -10), new Vector3(0.4f, 0.05f, 0.35f), Dark);
            Box("Plinth", gate.transform, new Vector3(-4, 0.04f, -10), new Vector3(0.6f, 0.08f, 0.5f), Grey);
            var pivot = new GameObject("ArmPivot").transform; pivot.SetParent(gate.transform); pivot.position = new Vector3(-4, 1.0f, -10);
            Box("Arm", pivot, new Vector3(-2f, 1.0f, -10), new Vector3(0.09f, 4f, 0.09f), White, PrimitiveType.Cylinder, Vector3.forward * 90);
            for (int i = 0; i < 4; i++) Box("Stripe", pivot, new Vector3(-0.7f - i * 0.95f, 1.0f, -10), new Vector3(0.1f, 0.4f, 0.1f), Color.red, PrimitiveType.Cylinder, Vector3.forward * 90);
            Box("Rest", gate.transform, new Vector3(-0.2f, 0.5f, -10), new Vector3(0.08f, 1f, 0.08f), Yellow, PrimitiveType.Cylinder);
            Device<Barrier>(gate, "actuator-gate-01", "Entrance barrier", "car park entrance", "gate", "boom gate", "ETC barrier", "entry barrier").arm = pivot;

            // Display board with live free-space count.
            var board = Box("EntryDisplay", root, new Vector3(-9.5f, 2.5f, -10), new Vector3(3, 1, 0.2f), Dark);
            Box("Pole", board.transform, new Vector3(-9.5f, 1f, -10), new Vector3(0.15f, 2f, 0.15f), Grey);
            var tm = Text(board.transform, new Vector3(-9.5f, 2.5f, -10.15f), "FREE");
            Device<ParkingDisplay>(board, "display-entry-01", "Entrance display", "car park entrance", "LED screen", "sign", "free space board").text = tm;
            AlarmAt(root, "alarm-entrance-01", "Entrance alarm beacon", "car park entrance", new Vector3(-10.7f, 3f, -10f), parkEnv, "alarm", "beacon", "warning light"); // on the display board

            // 2 rows x 4 spaces, each one geomagnetic sensor (space turns red when occupied).
            int n = 1;
            for (int row = 0; row < 2; row++)
                for (int col = 0; col < 4; col++)
                {
                    // Real bays: painted asphalt, sensor puck in the middle, bay-guidance LED on a short post at the head.
                    float bx = -4.5f + col * 3f, bz = 2 + row * 7f, head = bz + (row == 0 ? -2.3f : 2.3f);
                    var s = Box($"Space{n:00}", root, new Vector3(bx, 0.015f, bz), new Vector3(2.6f, 0.03f, 5f), new Color(.19f, .19f, .2f));
                    Box("Sensor", s.transform, new Vector3(bx, 0.035f, bz), new Vector3(0.18f, 0.01f, 0.18f), Dark, PrimitiveType.Cylinder);
                    Box("LedPost", s.transform, new Vector3(bx + 1.1f, 0.5f, head), new Vector3(0.05f, 1f, 0.05f), Grey, PrimitiveType.Cylinder);
                    var led = Box("BayLed", s.transform, new Vector3(bx + 1.1f, 1.05f, head), Vector3.one * 0.16f, new Color(.2f, .62f, .35f), PrimitiveType.Sphere);
                    var g = Device<GeomagneticSensor>(s, $"geomag-space-{n:00}", $"Parking space {n}", row == 0 ? "front row" : "back row", $"space {n}", $"bay {n}", "parking spot");
                    n++;
                    g.indicator = led.GetComponentInChildren<Renderer>();
                }

            for (int row = 0; row < 2; row++)
                for (int col = 0; col < 5; col++)
                    Box("BayLine", root, new Vector3(-6f + col * 3f, 0.03f, 2 + row * 7f), new Vector3(0.14f, 0.01f, 5.2f), White);

            // More painted bays (no sensors): a west block beside the sensor bays and a long north row.
            foreach (var bz in new[] { 2f, 9f }) BayRow(root, -16.5f, bz, 4);
            BayRow(root, -16.5f, 19f, 12);
            // Bus bays on the east side: 4 m x 13 m, yellow lines.
            for (int c = 0; c <= 3; c++) Box("BusBayLine", root, new Vector3(12f + c * 4f, 0.03f, 9f), new Vector3(0.18f, 0.01f, 13f), Yellow);
            Box("BusBayLine", root, new Vector3(18f, 0.03f, 15.5f), new Vector3(12.2f, 0.01f, 0.18f), Yellow);
            for (int c = 0; c < 3; c++) { var t = Text(root, new Vector3(14f + c * 4f, 0.04f, 3.6f), "BUS"); t.transform.rotation = Quaternion.Euler(90, 0, 0); t.transform.localScale *= 2.5f; t.color = Yellow; }

            // Parked cars: Models/Car.fbx (Mercedes-Benz GLS 580), Models/Roadster.prefab, Models/Cybertruck.prefab (nose +z, nose-in).
            Box("Car", root, new Vector3(-4.5f, 0.91f, 2f), new Vector3(2.05f, 1.82f, 5.2f), Blue, PrimitiveType.Cube, new Vector3(0, 180, 0)); // sensor bay 1
            Box("Cybertruck", root, new Vector3(-16.5f, 0.95f, 2f), new Vector3(2.03f, 1.9f, 5.89f), Grey, PrimitiveType.Cube, new Vector3(0, 180, 0));
            Box("Car", root, new Vector3(-10.5f, 0.91f, 2f), new Vector3(2.05f, 1.82f, 5.2f), Blue, PrimitiveType.Cube, new Vector3(0, 180, 0));
            Box("Roadster", root, new Vector3(-13.5f, 0.625f, 9f), new Vector3(1.99f, 1.25f, 4.23f), Color.red);
            Box("Cybertruck", root, new Vector3(-7.5f, 0.95f, 9f), new Vector3(2.03f, 1.9f, 5.89f), Grey);
            Box("Cybertruck", root, new Vector3(-13.5f, 0.95f, 19f), new Vector3(2.03f, 1.9f, 5.89f), Grey);
            Box("Roadster", root, new Vector3(-4.5f, 0.625f, 19f), new Vector3(1.99f, 1.25f, 4.23f), Color.red);
            Box("Car", root, new Vector3(1.5f, 0.91f, 19f), new Vector3(2.05f, 1.82f, 5.2f), Blue);
            Box("Cybertruck", root, new Vector3(10.5f, 0.95f, 19f), new Vector3(2.03f, 1.9f, 5.89f), Grey);
            Box("Bus", root, new Vector3(14f, 1.75f, 9f), new Vector3(2.77f, 3.5f, 11.24f), Yellow, PrimitiveType.Cube, new Vector3(0, 180, 0)); // UrbanVerse SimReady bus, bus bay 1
            Box("Bus", root, new Vector3(22f, 1.75f, 9f), new Vector3(2.77f, 3.5f, 11.24f), Yellow, PrimitiveType.Cube, new Vector3(0, 180, 0)); // bus bay 3
            Box("Roadster", root, new Vector3(9f, 0.625f, -4f), new Vector3(1.99f, 1.25f, 4.23f), Color.red); // driving in the aisle
            for (int i = 0; i < 6; i++) { Box("Tree", root, new Vector3(28f, 2f, -12f + i * 7f), new Vector3(2f, 4f, 2f), Grass); Box("Tree", root, new Vector3(-28f, 2f, -12f + i * 7f), new Vector3(2f, 4f, 2f), Grass); }
            for (int i = 0; i < 3; i++) Box("Cone", root, new Vector3(1f + i * 0.8f, 0.35f, -10.6f), new Vector3(0.4f, 0.7f, 0.4f), new Color(1f, .5f, 0));
            StreetLamp(root, new Vector3(4f, 0, 12f), Vector3.back);
            foreach (var z in new[] { -6f, 6f }) StreetLamp(root, new Vector3(-24.4f, 0, z), Vector3.right); // west kerb
            Neon(root, "NeonSign", new Vector3(-7f, 2.7f, -10.1f), new Vector3(2f, 0.25f, 0.05f), new Color(.1f, .8f, 1f));
            var egoP = Ego(root, "Parking space 3", 15, 3.5f, new[] { new Vector3(-2, 0, -24), new Vector3(-2, 0, -11.8f), new Vector3(-2, 0, -5), new Vector3(0, 0, -3.2f), new Vector3(1.5f, 0, -1), new Vector3(1.5f, 0, 2.5f) });
            egoP.gate = gate.GetComponent<Barrier>(); egoP.gateStopIndex = 1;
            Cam(root, "camera-entry-01", "Entrance camera", "car park entrance", new Vector3(-6, 4, -14), new Vector3(-2, 0.5f, -9));
            End("Parking");
        }

        [MenuItem("Twin/Build Home Scene")]
        static void Home()
        {
            var root = Begin("smart-home", "Home", new Vector3(0, 9, -9), new Vector3(0, 0, 0.5f));
            // 2x2 rooms, 5x5 m each. Cut-away 1.4 m walls (so the camera sees in) with doorways and a living-room window.
            // Look after NeonPlan 3D: homely wood/tile by day, HomeStyle turns it neon at night.
            root.gameObject.AddComponent<HomeStyle>();
            var oak = new Color(.46f, .31f, .19f); // real interior albedos: the top-down sun view blows out lighter values
            var rooms = new[] { ("living", "living room", -2.5f, -2.5f, oak), ("kitchen", "kitchen", 2.5f, -2.5f, new Color(.5f, .49f, .46f)),
                ("bedroom", "bedroom", -2.5f, 2.5f, new Color(.55f, .4f, .26f)), ("bathroom", "bathroom", 2.5f, 2.5f, new Color(.42f, .5f, .54f)) };
            foreach (var (name, room, x, z, floorC) in rooms)
            {
                Box(name, root, new Vector3(x, -0.05f, z), new Vector3(5, 0.1f, 5), floorC);
                if (name == "kitchen" || name == "bathroom") // tile grout
                    for (float g = -2.5f + 0.5f; g < 2.5f; g += 0.5f)
                    {
                        Box("Grout", root, new Vector3(x + g, 0.001f, z), new Vector3(0.015f, 0.002f, 5), floorC * 0.8f);
                        Box("Grout", root, new Vector3(x, 0.001f, z + g), new Vector3(5, 0.002f, 0.015f), floorC * 0.8f);
                    }
                else // floorboards
                    for (float g = -2.5f + 0.18f; g < 2.5f; g += 0.18f)
                        Box("Board", root, new Vector3(x, 0.001f, z + g), new Vector3(5, 0.002f, 0.008f), floorC * 0.82f);
                // neon floor outline (night style)
                foreach (var (dx, dz, sx, sz) in new[] { (0f, -2.38f, 4.76f, .04f), (0f, 2.38f, 4.76f, .04f), (-2.38f, 0f, .04f, 4.76f), (2.38f, 0f, .04f, 4.76f) })
                    Glow("NeonEdge", root, new Vector3(x + dx, 0.012f, z + dz), new Vector3(sx, 0.01f, sz), new Color(.1f, .9f, 1f), 3f).SetActive(false);
                Lamp(root, $"light-{name}-01", room, new Vector3(x, 2.1f, z));
            }
            const float H = 1.4f;
            // Outer walls; gaps are doorways (and the living-room window, which keeps a low sill).
            WallSeg(root, new Vector2(-5, -5), new Vector2(0, -5), 0.3f);                    // living room: low sill under the big window
            WallSeg(root, new Vector2(0, -5), new Vector2(0.8f, -5), H);
            WallSeg(root, new Vector2(0.8f, -5), new Vector2(2f, -5), 1.15f);                // kitchen window sill, above the counter
            WallSeg(root, new Vector2(2f, -5), new Vector2(5, -5), H);
            WallSeg(root, new Vector2(-5, 5), new Vector2(3.6f, 5), H);
            WallSeg(root, new Vector2(3.6f, 5), new Vector2(4.6f, 5), 1.3f);                 // high bathroom window
            WallSeg(root, new Vector2(4.6f, 5), new Vector2(5, 5), H);
            WallSeg(root, new Vector2(-5, -5), new Vector2(-5, 2.1f), H);
            WallSeg(root, new Vector2(-5, 2.1f), new Vector2(-5, 3.3f), 0.8f);              // bedroom window beside the bed
            WallSeg(root, new Vector2(-5, 3.3f), new Vector2(-5, 5), H);
            // Models/Window.prefab (painted timber casement): real size like the doors, so frames rise above the cut-away walls.
            // (centre on the wall line, width, sill height, yaw: 0 = wall along x, 90 = wall along z)
            foreach (var (cx, cz, w, sill, yaw) in new[] { (-4.05f, -5.03f, 1.6f, 0.3f, 0f), (-2.45f, -5.03f, 1.6f, 0.3f, 0f), (-0.85f, -5.03f, 1.6f, 0.3f, 0f), (1.4f, -5f, 1.2f, 1.15f, 0f),
                                                             (4.1f, 5f, 1.0f, 1.3f, 0f), (-5f, 2.7f, 1.2f, 0.8f, 90f) })
            {
                float h = w * 2.271f / 2.373f;
                Box("Window", root, new Vector3(cx, sill + h / 2, cz), new Vector3(w, h, w * 0.231f / 2.373f), White, PrimitiveType.Cube, new Vector3(0, yaw, 0));
            }
            WallSeg(root, new Vector2(5, -5), new Vector2(5, -2.65f), H);                   // front door z -2.65..-1.65
            WallSeg(root, new Vector2(5, -1.65f), new Vector2(5, 5), H);
            // Inner walls with doors: living-kitchen, bedroom-bathroom, living-bedroom.
            WallSeg(root, new Vector2(0, -5), new Vector2(0, -2.04f), H); WallSeg(root, new Vector2(0, -0.26f), new Vector2(0, 1.16f), H); WallSeg(root, new Vector2(0, 2.94f), new Vector2(0, 5), H);
            WallSeg(root, new Vector2(-5, 0), new Vector2(-2.44f, 0), H); WallSeg(root, new Vector2(-0.66f, 0), new Vector2(5, 0), H);
            // SimReady (ForgeCAD) interior door: a 1.78 x 2.4 m door-in-wall module, wall plane on its local x axis,
            // bounds reach 0.36 m past the plane (door stop), hence the offset. Taller than the cut-away walls on purpose.
            void Door(Vector3 c, float yaw) => Box("InteriorDoor", root, c + Quaternion.Euler(0, yaw, 0) * new Vector3(0, 1.2f, 0.36f),
                new Vector3(1.78f, 2.4f, 0.84f), White, PrimitiveType.Cube, new Vector3(0, yaw, 0));
            Box("EntranceDoor", root, new Vector3(5, 1f, -2.15f), new Vector3(1f, 2f, 0.13f), White, PrimitiveType.Cube, new Vector3(0, 90, 0)); // Models/EntranceDoor.prefab
            Door(new Vector3(0, 0, -1.15f), 90);   // living - kitchen
            Door(new Vector3(0, 0, 2.05f), 90);    // bedroom - bathroom
            Door(new Vector3(-1.55f, 0, 0), 0);    // living - bedroom
            Box("BigPlant", root, new Vector3(-4.5f, 0.615f, -0.55f), new Vector3(0.71f, 1.23f, 0.63f), new Color(.2f, .5f, .2f));
            Box("Sofa", root, new Vector3(-3, 0.45f, -3.6f), new Vector3(2.3f, 0.9f, 0.95f), Blue, PrimitiveType.Cube, new Vector3(0, 180, 0)); // faces the TV
            Box("Bed", root, new Vector3(-3, 0.63f, 3.95f), new Vector3(2.08f, 1.26f, 2f), Wood, PrimitiveType.Cube, new Vector3(0, -90, 0)); // Models/Bed.prefab (bed-01): pillows at model +x, turned to the north wall
            // Kitchen run along the south wall: cabinets, sink, stove, fridge; worktop clutter; dining table in the middle.
            // ponytail: cabinets sit 0.2 m off the wall so their fronts line up with the deeper Kenney sink/stove.
            foreach (var x in new[] { 0.45f, 1.13f, 2.41f, 3.69f }) Box("BaseCabinet", root, new Vector3(x, 0.45f, -4.55f), new Vector3(0.68f, 0.9f, 0.39f), Grey, PrimitiveType.Cube, new Vector3(0, 180, 0));
            Box("KitchenSink", root, new Vector3(1.77f, 0.45f, -4.65f), new Vector3(0.6f, 0.9f, 0.6f), Grey);
            Box("Stove", root, new Vector3(3.05f, 0.45f, -4.65f), new Vector3(0.6f, 0.9f, 0.6f), Dark);
            Box("Kettle", root, new Vector3(0.95f, 1.02f, -4.55f), new Vector3(0.15f, 0.24f, 0.21f), White);
            foreach (var x in new[] { 1.25f, 1.35f }) Box("Cup", root, new Vector3(x, 0.94f, -4.45f), Vector3.one * 0.08f, White);
            Box("Toaster", root, new Vector3(2.55f, 0.99f, -4.6f), new Vector3(0.31f, 0.18f, 0.15f), Grey);
            Box("Blender", root, new Vector3(3.55f, 1.05f, -4.6f), new Vector3(0.15f, 0.3f, 0.15f), Grey);
            Box("DiningTable", root, new Vector3(2.5f, 0.38f, -2.4f), new Vector3(1.4f, 0.76f, 0.85f), Wood);
            foreach (var (x, z, yaw) in new[] { (2.1f, -1.8f, 180f), (2.9f, -1.8f, 180f), (2.1f, -3.0f, 0f), (2.9f, -3.0f, 0f) })
                Box("Chair", root, new Vector3(x, 0.45f, z), new Vector3(0.45f, 0.9f, 0.45f), Wood, PrimitiveType.Cube, new Vector3(0, yaw, 0));
            Box("Cup", root, new Vector3(2.2f, 0.8f, -2.3f), Vector3.one * 0.08f, White);
            Box("TablePlant", root, new Vector3(2.6f, 0.86f, -2.4f), new Vector3(0.2f, 0.2f, 0.2f), new Color(.2f, .5f, .2f));
            Box("Plant", root, new Vector3(4.55f, 0.34f, -0.45f), new Vector3(0.5f, 0.68f, 0.5f), new Color(.2f, .5f, .2f));
            Box("Sink", root, new Vector3(4.5f, 0.62f, 4.62f), new Vector3(0.51f, 0.58f, 0.7f), White, PrimitiveType.Cube, new Vector3(0, 90, 0));
            Box("BathroomCabinet", root, new Vector3(3.7f, 0.4f, 4.7f), new Vector3(0.7f, 0.8f, 0.45f), White);
            Box("Painting", root, new Vector3(-4.93f, 0.95f, -2.6f), new Vector3(0.03f, 0.49f, 0.59f), Wood);
            Box("TVCabinet", root, new Vector3(-3f, 0.25f, -0.33f), new Vector3(1.5f, 0.5f, 0.45f), Wood);
            Box("LoungeChair", root, new Vector3(-1.1f, 0.4f, -3.3f), new Vector3(0.8f, 0.8f, 0.8f), Blue, PrimitiveType.Cube, new Vector3(0, -60, 0));
            Box("RoundRug", root, new Vector3(-3f, 0.005f, 3.6f), new Vector3(2.4f, 0.01f, 2.4f), new Color(.5f, .45f, .4f));
            Box("CoffeeTable", root, new Vector3(-3f, 0.2f, -2.2f), new Vector3(1.2f, 0.4f, 0.6f), Wood);
            Box("Rug", root, new Vector3(-3f, 0.01f, -2.4f), new Vector3(2.6f, 0.02f, 1.8f), new Color(.6f, .3f, .3f));
            Box("Plant", root, new Vector3(-0.6f, 0.4f, -4.5f), new Vector3(0.5f, 0.8f, 0.5f), new Color(.2f, .5f, .2f));
            Box("Fridge", root, new Vector3(4.5f, 0.9f, -4.55f), new Vector3(0.75f, 1.8f, 0.92f), White, PrimitiveType.Cube, new Vector3(0, -90, 0));
            Box("TV", root, new Vector3(-3f, 0.99f, -0.3f), new Vector3(0.04f, 0.98f, 1.71f), Dark, PrimitiveType.Cube, new Vector3(0, 90, 0)); // LG OLED77G6, model faces +x
            Box("Toilet", root, new Vector3(4.4f, 0.4f, 1f), new Vector3(0.45f, 0.8f, 0.7f), White);
            Box("Bathtub", root, new Vector3(3.5f, 0.3f, 3.5f), new Vector3(1.6f, 0.6f, 0.8f), White);
            Box("Microwave", root, new Vector3(0.45f, 1.05f, -4.6f), new Vector3(0.5f, 0.3f, 0.35f), White);
            Box("CoffeeMachine", root, new Vector3(2.2f, 1.05f, -4.62f), new Vector3(0.25f, 0.3f, 0.25f), Dark);
            Box("FloorLamp", root, new Vector3(-4.5f, 0.75f, -4.4f), new Vector3(0.4f, 1.5f, 0.4f), White);
            Box("Cupboard", root, new Vector3(-4.68f, 1.05f, 1.2f), new Vector3(1f, 2.1f, 0.54f), Wood, PrimitiveType.Cube, new Vector3(0, 90, 0)); // bedroom west wall
            Box("SideTable", root, new Vector3(-4.45f, 0.25f, 4.6f), new Vector3(0.5f, 0.5f, 0.5f), Wood);   // bedside, by the pillows
            Box("TableLamp", root, new Vector3(-4.45f, 0.65f, 4.6f), new Vector3(0.25f, 0.3f, 0.25f), White);
            Box("Washer", root, new Vector3(1.0f, 0.42f, 4.6f), new Vector3(0.6f, 0.85f, 0.6f), White);
            Box("Bookcase", root, new Vector3(-1.2f, 0.9f, 4.7f), new Vector3(1.2f, 1.8f, 0.4f), Wood);
            Box("Trashcan", root, new Vector3(0.35f, 0.25f, -3.9f), new Vector3(0.3f, 0.5f, 0.3f), Grey);

            // Curtain on the living-room south window, anchored at the left edge so it shrinks sideways.
            // Linen curtain on a rail across the big living-room window, anchored at the west end; starts open (bunched at the end).
            Box("CurtainRail", root, new Vector3(-2.45f, 1.9f, -4.86f), new Vector3(0.04f, 4.9f, 0.04f), Dark, PrimitiveType.Cylinder, new Vector3(0, 0, 90));
            var curtainGo = new GameObject("Curtain"); curtainGo.transform.SetParent(root); curtainGo.transform.position = new Vector3(-4.85f, 1.07f, -4.86f);
            var panel = new GameObject("PanelPivot").transform; panel.SetParent(curtainGo.transform); panel.localPosition = Vector3.zero;
            Box("Cloth", panel, new Vector3(-2.45f, 1.07f, -4.86f), new Vector3(4.8f, 1.6f, 0.03f), new Color(.93f, .9f, .83f));
            var curtain = Device<Curtain>(curtainGo, "curtain-living-01", "Living room curtain", "living room", "blinds", "drapes", "window curtain");
            curtain.panel = panel; curtain.position = 100f; panel.localScale = new Vector3(0.1f, 1f, 1f); // same as Curtain.Update at 100 % open

            var ac = Box("AirConditioner", root, new Vector3(-0.2f, 1.15f, -3f), new Vector3(0.25f, 0.3f, 1f), White);
            Device<ParticleDevice>(ac, "ac-living-01", "Living room air conditioner", "living room", "AC", "aircon", "air conditioning", "cooler").effect = Particles(ac.transform, new Color(.7f, .9f, 1f), Vector3.left);
            var hum = Box("Humidifier", root, new Vector3(-1f, 0.25f, 4f), new Vector3(0.3f, 0.5f, 0.3f), White, PrimitiveType.Cylinder);
            Device<ParticleDevice>(hum, "humidifier-bedroom-01", "Bedroom humidifier", "bedroom", "mister", "diffuser").effect = Particles(hum.transform, new Color(1, 1, 1, .6f), Vector3.up);

            var homeEnv = Device<EnvSensor>(Box("EnvSensor", root, new Vector3(-0.11f, 1.1f, -2.2f), new Vector3(0.04f, 0.12f, 0.08f), White), "env-living-01", "Living room climate sensor", "living room", "thermometer", "temperature sensor");
            AlarmAt(root, "alarm-kitchen-01", "Kitchen fire alarm", "kitchen", new Vector3(2.5f, 1.5f, 0f), homeEnv, "smoke alarm", "fire alarm");
            Cam(root, "camera-door-01", "Front door camera", "front door", new Vector3(5.2f, 1.25f, -3.3f), new Vector3(8f, 0.8f, -2.2f)); // doorbell cam beside the front door
            End("Home");
        }

        [MenuItem("Twin/Build Traffic Scene")]
        static void Traffic()
        {
            var root = Begin("smart-traffic", "Traffic", new Vector3(18, 16, -18), Vector3.zero);
            Surface(Box("Ground", root, new Vector3(0, -0.06f, 0), new Vector3(60, 0.1f, 60), new Color(.3f, .5f, .3f)), "Grass/GrassGround.jpg", 4f, 0.1f);
            Surface(Box("RoadNS", root, new Vector3(0, 0, 0), new Vector3(8, 0.02f, 60), Asphalt), "Road/Asphalt.jpg", 4f, 0.55f);
            Surface(Box("RoadEW", root, new Vector3(0, 0.005f, 0), new Vector3(60, 0.02f, 8), Asphalt), "Road/Asphalt.jpg", 4f, 0.55f);
            for (float d = -28; d <= 28; d += 3)
                if (Mathf.Abs(d) > 8)
                {
                    Box("LaneMark", root, new Vector3(0, 0.02f, d), new Vector3(0.15f, 0.01f, 1.5f), White);
                    Box("LaneMark", root, new Vector3(d, 0.02f, 0), new Vector3(1.5f, 0.01f, 0.15f), White);
                }

            var concrete = new Color(.68f, .68f, .66f);
            foreach (var sx in new[] { -1f, 1f })
                foreach (var sz in new[] { -1f, 1f })
                {
                    Surface(Box("Sidewalk", root, new Vector3(sx * 5.5f, 0.075f, sz * 17f), new Vector3(3f, 0.15f, 26f), concrete), "Road/Paving.jpg", 1.5f, 0.2f);
                    Surface(Box("Sidewalk", root, new Vector3(sx * 17f, 0.075f, sz * 5.5f), new Vector3(26f, 0.15f, 3f), concrete), "Road/Paving.jpg", 1.5f, 0.2f);
                    Box("SmallTree", root, new Vector3(sx * 6.4f, 1.6f, sz * 9.5f), new Vector3(1.6f, 3.2f, 1.6f), Grass);
                    Box("SmallTree", root, new Vector3(sx * 9.5f, 1.6f, sz * 6.4f), new Vector3(1.6f, 3.2f, 1.6f), Grass);
                    Box("Tree", root, new Vector3(sx * 6.4f, 2f, sz * 21f), new Vector3(2f, 4f, 2f), Grass);
                }
            for (int k = 0; k < 8; k++) // zebra crossings on all four approaches
            {
                float o = -3.15f + k * 0.9f;
                foreach (var e in new[] { -6.5f, 6.5f })
                {
                    Box("Zebra", root, new Vector3(o, 0.02f, e), new Vector3(0.45f, 0.01f, 2f), White);
                    Box("Zebra", root, new Vector3(e, 0.02f, o), new Vector3(2f, 0.01f, 0.45f), White);
                }
            }
            // Tesla Roadster / Cybertruck (Models/*.prefab, nose +z); yaw = heading: 90 eastbound (z < 0), -90 westbound, 180 southbound (x < 0).
            Box("Cybertruck", root, new Vector3(20f, 0.95f, -2.5f), new Vector3(2.03f, 1.9f, 5.89f), Grey, PrimitiveType.Cube, new Vector3(0, 90, 0));
            Box("Bus", root, new Vector3(14f, 1.75f, 2.1f), new Vector3(11.24f, 3.5f, 2.77f), Yellow, PrimitiveType.Cube, new Vector3(0, 180, 0)); // westbound, waiting at the east approach
            Box("Roadster", root, new Vector3(-22f, 0.625f, 2.5f), new Vector3(1.99f, 1.25f, 4.23f), Color.red, PrimitiveType.Cube, new Vector3(0, -90, 0));

            var go = new GameObject("Intersection"); go.transform.SetParent(root);
            var ti = Device<TrafficIntersection>(go, "signal-intersection-01", "Main intersection signals", "main crossroads", "traffic lights", "traffic signal", "stoplight");
            // Each head sits on the far-right corner for traffic approaching from that direction.
            ti.north = Signal(go.transform, "North", new Vector3(-5, 0, 5), 180);
            ti.south = Signal(go.transform, "South", new Vector3(5, 0, -5), 0);
            ti.east = Signal(go.transform, "East", new Vector3(5, 0, 5), 270);
            ti.west = Signal(go.transform, "West", new Vector3(-5, 0, -5), 90);

            foreach (var (b, x, z) in new[] { ("Building", 17.7f, 12.25f), ("Building3", 17.7f, -12.25f) })
                Box(b, root, new Vector3(x, 6.75f, z), new Vector3(21.43f, 13.5f, 10.46f), new Color(.6f, .6f, .65f)); // office
            foreach (var (b, x, z) in new[] { ("Building2", -14.3f, 14.3f), ("Shop", -14.3f, -14.3f) })
                Box(b, root, new Vector3(x, 5f, z), new Vector3(14.59f, 10f, 14.65f), new Color(.6f, .6f, .65f));      // bank
            Box("Car", root, new Vector3(-2f, 0.91f, 14f), new Vector3(2.05f, 1.82f, 5.2f), Blue); // Models/Car.fbx: Mercedes-Benz GLS 580
            Box("Roadster", root, new Vector3(23f, 0.625f, 2f), new Vector3(1.99f, 1.25f, 4.23f), Color.red, PrimitiveType.Cube, new Vector3(0, -90, 0)); // queued behind the bus
            Box("Cybertruck", root, new Vector3(-2f, 0.95f, -16f), new Vector3(2.03f, 1.9f, 5.89f), White, PrimitiveType.Cube, new Vector3(0, 180, 0));
            Box("Cybertruck", root, new Vector3(-20f, 0.95f, -2f), new Vector3(2.03f, 1.9f, 5.89f), White, PrimitiveType.Cube, new Vector3(0, 90, 0));
            Box("Roadster", root, new Vector3(2f, 0.625f, 20f), new Vector3(1.99f, 1.25f, 4.23f), Color.red);
            Box("Cybertruck", root, new Vector3(-2f, 0.95f, 24f), new Vector3(2.03f, 1.9f, 5.89f), Dark, PrimitiveType.Cube, new Vector3(0, 180, 0)); // southbound, behind the GLS
            foreach (var (x, z, dx, dz) in new[] { (5.5f, 12f, -1f, 0f), (-5.5f, -12f, 1f, 0f), (12f, -5.5f, 0f, 1f), (-12f, 5.5f, 0f, -1f) })
                StreetLamp(root, new Vector3(x, 0, z), new Vector3(dx, 0, dz));
            Device<EnvSensor>(Box("EnvSensor", root, new Vector3(6, 3, -6), Vector3.one * 0.2f, Blue), "env-intersection-01", "Roadside weather sensor", "main crossroads", "temperature sensor");
            foreach (var z in new[] { -24f, -16f, 18f, 26f }) StreetLamp(root, new Vector3(5.5f, 0, z), Vector3.left);
            Neon(root, "NeonSign", new Vector3(-6.2f, 3f, -9f), new Vector3(0.05f, 0.5f, 5f), new Color(1f, .2f, .8f));
            Neon(root, "NeonSign", new Vector3(-9f, 1.5f, -6.2f), new Vector3(5f, 0.3f, 0.05f), new Color(.1f, .8f, 1f));
            var egoT = Ego(root, "Main crossroads, north exit", 25, 6f, new[] { new Vector3(2, 0, -29), new Vector3(2, 0, -7), new Vector3(2, 0, 29) });
            egoT.signal = ti; egoT.signalStopIndex = 1;
            root.gameObject.AddComponent<TrafficFlow>().signal = ti; // parked vehicles on the roads drive and obey the signals
            Cam(root, "camera-intersection-01", "Intersection camera", "main crossroads", new Vector3(-7, 7, -7), Vector3.zero);
            End("Traffic");
        }

        [MenuItem("Twin/Build Sorting Scene")]
        static void Sorting()
        {
            var root = Begin("smart-sorting", "Sorting", new Vector3(8, 9, -9), new Vector3(0, 0.8f, 0));
            Box("Floor", root, new Vector3(0, -0.05f, 0), new Vector3(14, 0.1f, 14), new Color(.5f, .5f, .48f));
            foreach (var x in new[] { -0.65f, 2.35f }) Box("SafetyLine", root, new Vector3(x, 0.002f, -1.2f), new Vector3(0.1f, 0.004f, 9.6f), Yellow);
            // Closed parcel loop: infeed belt A (+z) to the arm, return belt B (-z) back, transfer C (-x) onto A again.
            // The hidden belt boxes are the Conveyor device transforms (items move along local z); SimReady modules are the visuals.
            var alu = new Color(.72f, .74f, .76f);
            var belt = Box("Conveyor", root, new Vector3(0, 0.77f, -1.4f), new Vector3(0.9f, 0.06f, 8.4f), Dark);
            var ret = Box("ConveyorReturn", root, new Vector3(1.7f, 0.77f, -1.0f), new Vector3(0.9f, 0.06f, 8.8f), Dark, PrimitiveType.Cube, new Vector3(0, 180, 0));
            var xfer = Box("ConveyorTransfer", root, new Vector3(0.85f, 0.77f, -5.4f), new Vector3(0.9f, 0.06f, 1.7f), Dark, PrimitiveType.Cube, new Vector3(0, -90, 0));
            foreach (var bx in new[] { belt, ret, xfer }) bx.GetComponent<Renderer>().enabled = false;
            // ponytail: 1.4 m SimReady conveyor modules (scaled 0.7 so the belt top sits at ~0.8 m); retune if the model changes.
            for (int i = 0; i < 6; i++)
            {
                Box("ConveyorModule", root, new Vector3(0, 0.41f, -4.9f + i * 1.4f), new Vector3(0.8f, 0.82f, 1.4f), Dark);
                Box("ConveyorModule", root, new Vector3(1.7f, 0.41f, 2.7f - i * 1.4f), new Vector3(0.8f, 0.82f, 1.4f), Dark);
            }
            Box("ConveyorModule", root, new Vector3(1.05f, 0.41f, -5.4f), new Vector3(1.3f, 0.82f, 0.8f), Dark);
            var items = new List<Transform>();
            var colors = new[] { Color.red, Color.green, Blue, Yellow, Color.red, Color.green, Blue, Yellow };
            for (int i = 0; i < colors.Length; i++)
            {
                var at = i < 4 ? new Vector3(0, 0.91f, -4.6f + i * 1.8f) : new Vector3(1.7f, 0.91f, 2.0f - (i - 4) * 1.9f);
                var parcel = ModelIn(FindModel("Parcel"), $"Item{i}", root, at, Vector3.one * 0.22f);
                Box("Label", parcel.transform, at + new Vector3(0, 0.112f, 0), new Vector3(0.12f, 0.004f, 0.08f), colors[i]); // sort-colour shipping label
                items.Add(parcel.transform);
            }
            var conv = Device<Conveyor>(belt, "conveyor-01", "Infeed conveyor", "sorting line", "belt", "conveyor belt", "line", "infeed");
            var convRet = Device<Conveyor>(ret, "conveyor-return-01", "Return conveyor", "sorting line", "return belt", "return conveyor");
            var convX = Device<Conveyor>(xfer, "conveyor-transfer-01", "Transfer conveyor", "sorting line", "transfer belt", "transfer");
            convRet.summary = "Return belt carrying parcels the arm put down back towards the infeed.";
            convX.summary = "Short transfer belt moving parcels from the return belt onto the infeed belt.";
            foreach (var c in new[] { conv, convRet, convX }) c.items = items.ToArray();
            convRet.next = convX; convX.next = conv;

            Box("Pedestal", root, new Vector3(0.85f, 0.19f, 2.6f), new Vector3(0.45f, 0.38f, 0.45f), new Color(.25f, .27f, .3f), PrimitiveType.Cylinder);
            Box("MountPlate", root, new Vector3(0.85f, 0.39f, 2.6f), new Vector3(0.6f, 0.02f, 0.6f), alu);
            var so = SoArm(root, new Vector3(0.85f, 0.4f, 2.6f), 5f);
            so.transform.rotation = Quaternion.Euler(0, -13, 0); // pick (infeed, -x) and place (return, +x) at pan ~-90 / ~+90, inside the +-110 limit
            so.conveyor = conv;
            so.pickPoint = Pivot("PickPoint", root, new Vector3(0, 0.91f, 2.6f));
            so.placePoint = Pivot("PlacePoint", root, new Vector3(1.7f, 0.91f, 2.6f));
            Racks(root);
            Carrier(root);
            var panelBox = Box("ControlPanel", root, new Vector3(-1.5f, 0.6f, -4.5f), new Vector3(0.8f, 1.2f, 0.5f), new Color(.85f, .85f, .82f));
            Box("HMI", panelBox.transform, new Vector3(-1.5f, 0.85f, -4.24f), new Vector3(0.45f, 0.3f, 0.02f), Dark);
            Box("EStop", panelBox.transform, new Vector3(-1.3f, 0.45f, -4.24f), new Vector3(0.1f, 0.03f, 0.1f), Color.red, PrimitiveType.Cylinder, Vector3.right * 90);
            Box("Start", panelBox.transform, new Vector3(-1.65f, 0.45f, -4.24f), new Vector3(0.07f, 0.03f, 0.07f), Color.green, PrimitiveType.Cylinder, Vector3.right * 90);
            Box("Desk", root, new Vector3(-3.5f, 0.4f, -4.5f), new Vector3(1.6f, 0.8f, 0.8f), Wood);
            Box("Monitor", root, new Vector3(-3.5f, 1.05f, -4.6f), new Vector3(0.6f, 0.5f, 0.2f), Dark);
            Box("Keyboard", root, new Vector3(-3.5f, 0.82f, -4.3f), new Vector3(0.45f, 0.03f, 0.15f), Dark);
            Box("Laptop", root, new Vector3(-2.9f, 0.9f, -4.4f), new Vector3(0.35f, 0.2f, 0.25f), Grey);
            Box("OfficeChair", root, new Vector3(-3.5f, 0.5f, -3.7f), new Vector3(0.6f, 1f, 0.6f), Dark);
            Box("Trashcan", root, new Vector3(-2.4f, 0.25f, -4.6f), new Vector3(0.3f, 0.5f, 0.3f), Grey);

            var shopEnv = Device<EnvSensor>(Box("EnvSensor", root, new Vector3(-4.1f, 0.86f, -4.7f), new Vector3(0.12f, 0.12f, 0.06f), White), "env-workshop-01", "Workshop climate sensor", "workshop", "temperature sensor");
            AlarmAt(root, "alarm-line-01", "Sorting line alarm", "sorting line", new Vector3(-1.5f, 1.32f, -4.5f), shopEnv, "beacon", "siren", "andon");
            Tank(root, new Vector3(-5.6f, 0f, -2.6f));
            Cam(root, "camera-sorting-01", "Sorting line camera", "sorting line", new Vector3(-1.2f, 4, -6.2f), new Vector3(0.8f, 0.8f, 0));
            End("Sorting");
        }

        // Pallet racking round the walls (SimReady long-span racks: decks at 0.47 m and 2.53 m), stocked with pallets and totes.
        static void Racks(Transform root)
        {
            void Stock(Vector3 c, bool alongX)
            {
                Vector3 P(float along, float y, float across) => c + (alongX ? new Vector3(along, y, across) : new Vector3(across, y, along));
                var pallet = alongX ? new Vector3(1.2f, 0.14f, 0.8f) : new Vector3(0.8f, 0.14f, 1.2f);
                var tote = alongX ? new Vector3(0.6f, 0.4f, 0.43f) : new Vector3(0.43f, 0.4f, 0.6f);
                foreach (var a in new[] { -1f, 1f })
                {
                    Box("Pallet", root, P(a, 0.07f, 0), pallet, Wood);
                    Box("Parcel", root, P(a - 0.25f, 0.3f, 0), Vector3.one * 0.3f, Wood); // under the 0.47 m deck
                    Box("Parcel", root, P(a + 0.25f, 0.28f, 0), Vector3.one * 0.26f, Wood);
                    Box("Pallet", root, P(a, 0.55f, 0), pallet, Wood);
                    Box("Tote", root, P(a - 0.3f, 0.82f, 0), tote, Grey);
                    Box("Tote", root, P(a + 0.3f, 0.82f, 0), tote, Grey);
                    Box("Parcel", root, P(a, 2.84f, 0), Vector3.one * 0.6f, Wood);
                }
                Box("Crate", root, P(0, 2.66f, 0), alongX ? new Vector3(0.61f, 0.25f, 0.41f) : new Vector3(0.41f, 0.25f, 0.61f), Blue);
            }
            foreach (var x in new[] { -4.5f, 0f, 4.5f })
            {
                Box("RackLong", root, new Vector3(x, 1.5f, 6.4f), new Vector3(4f, 3f, 1.08f), Grey);
                Stock(new Vector3(x, 0, 6.4f), true);
            }
            Box("RackLong", root, new Vector3(-4.5f, 1.5f, -6.4f), new Vector3(4f, 3f, 1.08f), Grey);
            Stock(new Vector3(-4.5f, 0, -6.4f), true);
            Box("RackLong", root, new Vector3(6.4f, 1.5f, -2.5f), new Vector3(1.08f, 3f, 4f), Grey);
            Stock(new Vector3(6.4f, 0, -2.5f), false);
            Box("Shelf", root, new Vector3(6.6f, 0.98f, 3.0f), new Vector3(0.46f, 1.95f, 2.11f), Grey);
            foreach (var y in new[] { 0.76f, 1.21f }) // light boxes on the small shelf
                foreach (var z in new[] { 2.4f, 3.0f, 3.6f }) Box("Parcel", root, new Vector3(6.6f, y + 0.12f, z), Vector3.one * 0.24f, Wood);
            // Pallet staging at the west wall.
            Box("Pallet", root, new Vector3(-5f, 0.07f, 1.6f), new Vector3(0.8f, 0.14f, 1.2f), Wood);
            foreach (var z in new[] { 1.3f, 1.9f }) Box("Parcel", root, new Vector3(-5f, 0.44f, z), Vector3.one * 0.58f, Wood);
            Box("Parcel", root, new Vector3(-5f, 1.02f, 1.6f), Vector3.one * 0.58f, Wood);
        }

        // Smart carry car (AGV): rack -> aisle -> dispatch dock -> aisle loop, detouring to its charger when low.
        static void Carrier(Transform root)
        {
            var yellow = new Color(.95f, .75f, .1f);
            var charger = new Vector3(-6f, 0, 4.2f);
            Box("ChargePad", root, charger + Vector3.up * 0.005f, new Vector3(1.0f, 0.01f, 1.2f), yellow);
            Box("ChargePost", root, charger + new Vector3(-0.75f, 0.4f, 0), new Vector3(0.15f, 0.8f, 0.3f), Dark);
            Glow("ChargeLed", root, charger + new Vector3(-0.67f, 0.65f, 0), new Vector3(0.02f, 0.06f, 0.2f), new Color(.2f, .5f, 1f), 3f);
            var dock = new Vector3(5.2f, 0, -2.5f);
            foreach (var dz in new[] { -0.75f, 0.75f }) Box("DockLine", root, dock + new Vector3(0, 0.004f, dz), new Vector3(1.2f, 0.008f, 0.06f), yellow);

            Transform St(string n, Vector3 p, float yaw) { var t = Pivot("Station-" + n, root, p); t.rotation = Quaternion.Euler(0, yaw, 0); return t; }
            var rack = new Agv.Station { name = "rack-north", at = St("rack-north", new Vector3(-4.5f, 0, 5.1f), 0), pick = true };
            var aisle = new Agv.Station { name = "aisle", at = St("aisle", new Vector3(3.6f, 0, 4.5f), 180) };
            var drop = new Agv.Station { name = "dispatch", at = St("dispatch", dock, 90), drop = true };
            var chg = new Agv.Station { name = "charger", at = St("charger", charger, -90), charger = true };

            var car = new GameObject("SmartCarryCar").transform;
            car.SetParent(root, false);
            car.position = aisle.at.position; car.rotation = Quaternion.Euler(0, 180, 0);
            Vector3 L(float x, float y, float z) => car.TransformPoint(x, y, z);
            var yaw = car.eulerAngles;
            Box("AgvBody", car, L(0, 0.14f, 0), new Vector3(0.62f, 0.2f, 0.9f), new Color(.16f, .17f, .19f), PrimitiveType.Cube, yaw);
            Box("AgvDeck", car, L(0, 0.25f, 0), new Vector3(0.58f, 0.02f, 0.86f), new Color(.75f, .76f, .78f), PrimitiveType.Cube, yaw);
            foreach (var bz in new[] { 0.46f, -0.46f }) Box("AgvBumper", car, L(0, 0.1f, bz), new Vector3(0.6f, 0.08f, 0.04f), yellow, PrimitiveType.Cube, yaw);
            foreach (var (x, z) in new[] { (-0.3f, 0.3f), (0.3f, 0.3f), (-0.3f, -0.3f), (0.3f, -0.3f) })
                Box("Wheel", car, L(x, 0.06f, z), new Vector3(0.12f, 0.05f, 0.12f), Dark, PrimitiveType.Cylinder, yaw + new Vector3(0, 0, 90));
            Box("Lidar", car, L(0, 0.3f, 0.36f), new Vector3(0.1f, 0.07f, 0.1f), Dark, PrimitiveType.Cylinder);
            var led = Glow("AgvStatus", car, L(0, 0.2f, 0.452f), new Vector3(0.4f, 0.03f, 0.01f), new Color(1f, .75f, .2f), 3f);
            led.transform.rotation = car.rotation;
            var cargo = Box("Crate", car, L(0, 0.385f, -0.05f), new Vector3(0.41f, 0.25f, 0.61f), Blue, PrimitiveType.Cube, yaw);
            var agv = Device<Agv>(car.gameObject, "agv-01", "Smart carry car", "warehouse floor", "AGV", "carry car", "robot cart", "smart cart");
            agv.stations = new[] { rack, aisle, drop, aisle, chg };
            agv.cargo = cargo;
            agv.statusLight = led.GetComponent<Renderer>();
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
            twin.AddComponent<DayCycle>();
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
        static GameObject Box(string name, Transform parent, Vector3 worldPos, Vector3 scale, Color c, PrimitiveType type = PrimitiveType.Cube, Vector3 euler = default)
        {
            var model = FindModel(name);
            if (model != null)
            {
                var m = ModelIn(model, name, parent, worldPos, scale); // scale = slot in the model's frame; euler turns it (e.g. to face a room)
                m.transform.rotation = Quaternion.Euler(euler);
                return m;
            }
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = worldPos;
            go.transform.rotation = Quaternion.Euler(euler); // scale is along the primitive's own axes
            if (type == PrimitiveType.Cylinder) scale.y *= 0.5f; // Unity's cylinder is 2 units tall
            var ps = parent != null ? parent.lossyScale : Vector3.one;
            go.transform.localScale = new Vector3(scale.x / ps.x, scale.y / ps.y, scale.z / ps.z);
            go.GetComponentInChildren<Renderer>().sharedMaterial = Mat(c);
            return go;
        }

        // Bundled CC0 Kenney models (kenney.nl) used for a part name when no Assets/Twin/Models/<name>.* override exists.
        static readonly Dictionary<string, string> Kenney = new Dictionary<string, string>
        {
            ["Car"] = "car-kit/sedan", ["EgoCar"] = "car-kit/suv", ["Taxi"] = "car-kit/taxi", ["SUV"] = "car-kit/suv", ["Van"] = "car-kit/van",
            ["Police"] = "car-kit/police", ["Cone"] = "city-kit-roads/construction-cone",
            ["Delivery"] = "car-kit/delivery", ["SportsCar"] = "car-kit/hatchback-sports", ["LuxurySUV"] = "car-kit/suv-luxury",
            ["GuardBooth"] = "city-kit-suburban/building-type-b",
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
            ["Keyboard"] = "furniture-kit/computerKeyboard", ["Laptop"] = "furniture-kit/laptop", ["OfficeChair"] = "furniture-kit/chairDesk",
            ["Trashcan"] = "furniture-kit/trashcan", ["RackClosed"] = "furniture-kit/bookcaseClosedWide", ["Bookcase"] = "furniture-kit/bookcaseClosedWide", ["Cupboard"] = "furniture-kit/bookcaseClosedWide",
            ["Microwave"] = "furniture-kit/kitchenMicrowave", ["CoffeeMachine"] = "furniture-kit/kitchenCoffeeMachine", ["Washer"] = "furniture-kit/washer",
            ["FloorLamp"] = "furniture-kit/lampRoundFloor", ["TableLamp"] = "furniture-kit/lampSquareTable", ["SideTable"] = "furniture-kit/sideTable",
            ["KitchenSink"] = "furniture-kit/kitchenSink", ["Blender"] = "furniture-kit/kitchenBlender",
            ["DiningTable"] = "furniture-kit/table", ["Chair"] = "furniture-kit/chair", ["TablePlant"] = "furniture-kit/plantSmall1",
            ["BathroomCabinet"] = "furniture-kit/bathroomCabinet", ["TVCabinet"] = "furniture-kit/cabinetTelevision",
            ["LoungeChair"] = "furniture-kit/loungeChair", ["RoundRug"] = "furniture-kit/rugRound",
            ["Shelf"] = "furniture-kit/bookcaseOpen", ["Bin"] = "furniture-kit/cardboardBoxOpen", ["Parcel"] = "furniture-kit/cardboardBoxClosed",
        };

        // Photoreal NVIDIA SimReady assets (CC-BY-4.0, huggingface.co/datasets/nvidia/simready-assets), converted by
        // Tools/usd2unity.py into Assets/Twin/Models/SimReady/<asset>/. They win over the Kenney stand-ins.
        static readonly Dictionary<string, string> SimReady = new Dictionary<string, string>
        {
            ["Parcel"] = "box_cardboard_b02", ["ConveyorModule"] = "conveyor_belt_a05", ["Pallet"] = "pallet_block_a07",
            ["Shelf"] = "rack_f04", ["RackLong"] = "rack_long_empty_a01", ["OfficeChair"] = "chair_office_amf_black_a01",
            ["Trashcan"] = "bin_waste_a04",
            ["Fridge"] = "appliance_refrigerator_twoDoor_a01", ["Sofa"] = "furniture_couch_a01", ["TV"] = "tv_oled77g6wua", ["Bus"] = "urbanverse_bus_1533810c",
            ["Building"] = "urbanverse_office_building_f00c61ef", ["Building3"] = "urbanverse_office_building_f00c61ef",
            ["Building2"] = "urbanverse_bank_8d9a91d6", ["Shop"] = "urbanverse_bank_8d9a91d6", ["StreetLight"] = "urbanverse_street_light_28014931",
            ["InteriorDoor"] = "interior_door", ["BigPlant"] = "decor_plant_big_potted_c01", ["BaseCabinet"] = "fixture_cabinet_single_a01", ["Sink"] = "sanitary_sink_wallMounted_a01",
            ["CoffeeTable"] = "furniture_table_coffee_low_a01", ["Plant"] = "decor_plant_dried_vase_a01", ["Painting"] = "decor_painting_a01",
            ["Kettle"] = "kitchenware_kettle_r01", ["Toaster"] = "appliance_toaster_a01", ["Cup"] = "kitchenware_cup_d01", ["Tote"] = "container_gray_c04", ["Crate"] = "crate_blue_a01", ["Monitor"] = "computer_monitor_office_a01",
        };

        static GameObject FindModel(string name)
        {
            foreach (var ext in new[] { "prefab", "fbx", "obj", "glb", "gltf" })
            {
                var m = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Twin/Models/{name}.{ext}");
                if (m != null) return m;
            }
            if (name == "EgoCar") return FindModel("Car"); // the self-driving car is the same GLS 580 when Models/Car.fbx exists
            if (SimReady.TryGetValue(name, out var sr) && SimReadyImport.Prefab(sr) is GameObject srp) return srp;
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

        // Wall segment between two floor points (x,z), 0.1 m thick, plus its neon top edge for the night style.
        static void WallSeg(Transform root, Vector2 a, Vector2 b, float height)
        {
            var mid = (a + b) / 2; var d = b - a;
            bool alongX = Mathf.Abs(d.x) > Mathf.Abs(d.y);
            float len = d.magnitude + 0.1f;
            var size = alongX ? new Vector3(len, height, 0.1f) : new Vector3(0.1f, height, len);
            Box("Wall", root, new Vector3(mid.x, height / 2, mid.y), size, new Color(.6f, .57f, .52f)); // warm greige, not paper white
            Glow("NeonEdge", root, new Vector3(mid.x, height + 0.01f, mid.y), new Vector3(size.x + 0.02f, 0.03f, size.z + 0.02f), new Color(.1f, .9f, 1f), 4f).SetActive(false);
        }

        static void Lamp(Transform root, string id, string room, Vector3 pos)
        {
            var bulb = Box(id, root, pos, Vector3.one * 0.25f, Color.gray, PrimitiveType.Sphere);
            var l = bulb.AddComponent<Light>();
            l.type = LightType.Point; l.range = 5.5f; l.intensity = 4f; l.color = new Color(1f, .82f, .6f); l.enabled = false; // warm bulb; LightSwitch starts off
            l.shadows = LightShadows.Soft;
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

        // Alarm beacon: red dome + flashing point light; raised by over-temperature on `watch`, an arm e-stop, or a command.
        static void AlarmAt(Transform root, string id, string title, string location, Vector3 pos, EnvSensor watch, params string[] aliases)
        {
            Physics.SyncTransforms(); // sit on whatever is below (booth roof, wall top, panel), not a guessed height
            if (Physics.Raycast(pos + Vector3.up * 1.5f, Vector3.down, out var hit, 3f)) pos.y = hit.point.y;
            var go = new GameObject(id); go.transform.SetParent(root, false); go.transform.position = pos;
            Box("AlarmBase", go.transform, pos + Vector3.up * 0.03f, new Vector3(0.22f, 0.06f, 0.22f), Grey, PrimitiveType.Cylinder);
            var dome = Box("AlarmBeacon", go.transform, pos + Vector3.up * 0.14f, new Vector3(0.18f, 0.18f, 0.18f), new Color(.45f, .1f, .1f), PrimitiveType.Sphere);
            var l = new GameObject("Flash").AddComponent<Light>(); l.transform.SetParent(go.transform, false); l.transform.position = pos + Vector3.up * 0.35f;
            l.type = LightType.Point; l.color = Color.red; l.range = 6f; l.enabled = false;
            var a = Device<Alarm>(go, id, title, location, aliases.Length > 0 ? aliases : new[] { "alarm", "siren", "beacon" });
            a.beacon = dome.GetComponent<Renderer>(); a.flash = l; a.watch = watch;
        }

        // Wash-water tank: clear acrylic shell, blue water box scaled with the level, pump on the side.
        static void Tank(Transform root, Vector3 at)
        {
            var go = new GameObject("WaterTank"); go.transform.SetParent(root, false); go.transform.position = at;
            var shell = Box("TankShell", go.transform, at + Vector3.up * 0.8f, new Vector3(1.0f, 1.6f, 1.0f), new Color(.8f, .9f, 1f), PrimitiveType.Cylinder);
            var sm = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            sm.SetFloat("_Surface", 1); sm.SetFloat("_Blend", 0); sm.SetOverrideTag("RenderType", "Transparent");
            sm.renderQueue = 3000; sm.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha); sm.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            sm.SetInt("_ZWrite", 0); sm.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); sm.SetColor("_BaseColor", new Color(.85f, .95f, 1f, .25f));
            AssetDatabase.CreateAsset(sm, "Assets/Twin/Generated/TankGlass.mat");
            shell.GetComponent<Renderer>().sharedMaterial = sm;
            var waterRoot = new GameObject("WaterLevel").transform; waterRoot.SetParent(go.transform, false); waterRoot.position = at;
            var water = Box("Water", waterRoot, at + Vector3.up * 0.25f, new Vector3(0.9f, 0.5f, 0.9f), new Color(.15f, .45f, .9f), PrimitiveType.Cylinder);
            Object.DestroyImmediate(water.GetComponent<Collider>());
            Box("Pump", go.transform, at + new Vector3(0.75f, 0.2f, 0), new Vector3(0.35f, 0.4f, 0.3f), Blue);
            Box("Pipe", go.transform, at + new Vector3(0.62f, 1.0f, 0), new Vector3(0.06f, 1.6f, 0.06f), Grey, PrimitiveType.Cylinder);
            var t = Device<WaterTank>(go, "tank-wash-01", "Wash-water tank", "workshop", "tank", "water tank", "pump", "water pump");
            t.water = water.transform; t.height = 1.55f;
        }

        // `count` painted 3 m bays (lines only, no sensors), first bay centred on x0, all centred on z.
        static void BayRow(Transform root, float x0, float z, int count)
        {
            for (int c = 0; c <= count; c++) Box("BayLine", root, new Vector3(x0 - 1.5f + c * 3f, 0.03f, z), new Vector3(0.14f, 0.01f, 5.2f), White);
        }

        static TrafficIntersection.Head Signal(Transform parent, string name, Vector3 pos, float facingY)
        {
            var pole = new GameObject($"Signal{name}").transform;
            pole.SetParent(parent, false);
            pole.position = pos; pole.rotation = Quaternion.Euler(0, facingY, 0);
            // Models/TrafficLight.prefab (trafic stop light): pole at the origin, arm along +x, lenses facing +z,
            // so turning it 180 makes the lenses face -forward like the stand-in and swings the arm out over the lanes.
            var model = FindModel("TrafficLight");
            if (model != null)
            {
                var tl = (GameObject)PrefabUtility.InstantiatePrefab(model, pole);
                tl.transform.SetPositionAndRotation(pos, pole.rotation * Quaternion.Euler(0, 180, 0));
                Renderer Lens(string n) => tl.transform.Find("Body/" + n).GetComponent<Renderer>();
                return new TrafficIntersection.Head { red = Lens("Lens_Red"), yellow = Lens("Lens_Yellow"), green = Lens("Lens_Green") };
            }
            Box("Pole", pole, pos + Vector3.up * 1.75f, new Vector3(0.16f, 3.5f, 0.16f), Grey, PrimitiveType.Cylinder);
            var housing = Box("Housing", pole, pos + Vector3.up * 3.6f, new Vector3(0.5f, 1.4f, 0.4f), Dark);
            housing.transform.rotation = pole.rotation;
            Renderer Bulb(float y, Color c)
            {
                var s = Box("Lamp", pole, pos + Vector3.up * y - pole.forward * 0.22f, Vector3.one * 0.32f, c * 0.15f, PrimitiveType.Sphere);
                return s.GetComponentInChildren<Renderer>();
            }
            return new TrafficIntersection.Head { red = Bulb(4.05f, Color.red), yellow = Bulb(3.6f, Color.yellow), green = Bulb(3.15f, Color.green) };
        }

        // Street lamp model + a warm downlight and glowing head that only switch on in the night (autopilot) view.
        // UrbanVerse SimReady street light: pole at model x = +1.79, arm reaching 3.6 m towards -x, head at ~4.7 m.
        // `pole` is the foot of the pole, `over` the (horizontal) direction the arm reaches out over the road.
        static void StreetLamp(Transform root, Vector3 pole, Vector3 over)
        {
            var rot = Quaternion.LookRotation(over) * Quaternion.Euler(0, 90, 0); // model -x -> over
            var lamp = Box("StreetLight", root, pole - rot * new Vector3(1.79f, 0, 0) + Vector3.up * 2.5f, new Vector3(4.29f, 5f, 0.48f), Grey, PrimitiveType.Cube, rot.eulerAngles);
            var head = pole + over * 3.6f + Vector3.up * 4.6f;
            var night = NightRig(lamp.transform, head);
            night.transform.rotation = Quaternion.Euler(90, 0, 0);
            var l = night.AddComponent<Light>();
            l.type = LightType.Spot; l.spotAngle = 130; l.innerSpotAngle = 70; l.range = 22; l.intensity = 28;
            l.color = new Color(1f, .78f, .5f); l.shadows = LightShadows.None;
            Glow("Head", night.transform, head - Vector3.up * 0.05f, new Vector3(.75f, .08f, .375f), new Color(1f, .8f, .55f), 6f).transform.rotation = rot;
        }

        // Emissive sign with a soft coloured light, night view only.
        static void Neon(Transform root, string name, Vector3 pos, Vector3 size, Color c)
        {
            var night = NightRig(root, pos);
            Glow(name, night.transform, pos, size, c, 5f);
            var l = night.AddComponent<Light>();
            l.type = LightType.Point; l.range = 6; l.intensity = 3; l.color = c; l.shadows = LightShadows.None;
        }

        // Objects named NightLight start inactive; TwinStyle switches them on for the night view.
        static GameObject NightRig(Transform parent, Vector3 pos)
        {
            var go = new GameObject("NightLight");
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            var ps = parent.lossyScale;
            go.transform.localScale = new Vector3(1 / ps.x, 1 / ps.y, 1 / ps.z);
            go.SetActive(false);
            return go;
        }

        static GameObject Glow(string name, Transform parent, Vector3 pos, Vector3 size, Color c, float intensity)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            var ps = parent.lossyScale;
            go.transform.localScale = new Vector3(size.x / ps.x, size.y / ps.y, size.z / ps.z);
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = GlowMat(c, intensity);
            r.shadowCastingMode = ShadowCastingMode.Off;
            return go;
        }

        static Material GlowMat(Color c, float intensity)
        {
            Folder("Assets/Twin/Generated");
            var path = $"Assets/Twin/Generated/Glow_{ColorUtility.ToHtmlStringRGB(c)}_{intensity:0}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m != null) return m;
            m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = c };
            m.SetColor("_BaseColor", c);
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", c * intensity);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        // Simulated self-driving car: dark SUV, blue light bar, tail lights, headlights and a red brake-light pool.
        static EgoDrive Ego(Transform root, string destination, int limitMph, float speed, Vector3[] path)
        {
            var dir = (path[1] - path[0]).normalized;
            var car = Box("EgoCar", root, path[0] + Vector3.up * 0.91f, new Vector3(2.05f, 1.82f, 5.2f), Dark);
            // Lights sit on the model's own bounds (measured before turning the car), not on the greybox slot.
            var b = Bounds(car); var c0 = car.transform.position;
            float front = b.max.z - c0.z, rear = b.min.z - c0.z, lamp = b.min.y - c0.y + b.size.y * 0.42f;
            car.transform.rotation = Quaternion.LookRotation(dir);
            Vector3 P(float x, float y, float z) => car.transform.TransformPoint(new Vector3(x, y, z));
            // ponytail: no glow strips any more, the GLS 580 model has its own lamps; add them back for a greybox car.

            var head = NightRig(car.transform, P(0, lamp, front + 0.1f));
            head.transform.rotation = Quaternion.LookRotation(dir + Vector3.down * 0.12f);
            var hl = head.AddComponent<Light>();
            hl.type = LightType.Spot; hl.spotAngle = 70; hl.range = 28; hl.intensity = 20; hl.color = new Color(.85f, .92f, 1f); hl.shadows = LightShadows.Soft;

            var brake = new GameObject("BrakeGlow");
            brake.transform.SetParent(car.transform, false);
            brake.transform.position = P(0, b.min.y - c0.y + 0.35f, rear - 0.7f);
            var bl = brake.AddComponent<Light>();
            bl.type = LightType.Point; bl.range = 4.5f; bl.intensity = 0; bl.color = new Color(1f, .08f, .05f); bl.shadows = LightShadows.None;

            var ego = car.AddComponent<EgoDrive>();
            ego.path = path; ego.destination = destination; ego.speedLimitMph = limitMph; ego.maxSpeed = speed; ego.brakeGlow = bl;
            return ego;
        }

        // SO-ARM101 from the official URDF + STL (TheRobotStudio SO-ARM100 repo, Simulation/SO101, Apache-2.0),
        // scaled `scale` x. Each URDF joint becomes Frame (fixed origin) -> Pivot (rotates about the joint axis) -> child link.
        const string So101Dir = "Assets/Twin/Models/SO101";

        static SoArm101 SoArm(Transform root, Vector3 at, float scale)
        {
            var urdf = System.Xml.Linq.XDocument.Parse(System.IO.File.ReadAllText($"{So101Dir}/so101_new_calib.urdf.txt")).Root;
            var mats = new Dictionary<string, Material>
            {
                ["3d_printed"] = Mat(new Color(.95f, .95f, .93f)), // white PLA print (URDF default is yellow)
                ["sts3215"] = Mat(new Color(.07f, .07f, .08f)),
            };
            var go = new GameObject("SO-ARM101");
            go.transform.SetParent(root, false);
            go.transform.position = at;
            go.transform.localScale = Vector3.one * scale;

            var links = new Dictionary<string, Transform>();
            Transform Link(string name, Transform parent)
            {
                var t = new GameObject(name).transform;
                t.SetParent(parent, false);
                foreach (var link in urdf.Elements("link"))
                {
                    if ((string)link.Attribute("name") != name) continue;
                    foreach (var vis in link.Elements("visual"))
                    {
                        var mesh = (string)vis.Element("geometry")?.Element("mesh")?.Attribute("filename");
                        if (mesh == null) continue;
                        var o = vis.Element("origin");
                        var v = new GameObject(System.IO.Path.GetFileNameWithoutExtension(mesh));
                        v.transform.SetParent(t, false);
                        v.transform.localPosition = Urdf.Pos(Urdf.Vec((string)o?.Attribute("xyz")));
                        v.transform.localRotation = Urdf.Rot(Urdf.Vec((string)o?.Attribute("rpy")));
                        v.AddComponent<MeshFilter>();
                        var stl = v.AddComponent<StlMesh>();
                        stl.stl = AssetDatabase.LoadAssetAtPath<TextAsset>($"{So101Dir}/{mesh}.bytes");
                        var m = StlMesh.Load(stl.stl);
                        v.GetComponent<MeshFilter>().sharedMesh = m;
                        var matName = (string)vis.Element("material")?.Attribute("name") ?? "3d_printed";
                        v.AddComponent<MeshRenderer>().sharedMaterial = mats.TryGetValue(matName, out var mm) ? mm : mats["3d_printed"];
                        var bc = v.AddComponent<BoxCollider>(); bc.center = m.bounds.center; bc.size = m.bounds.size; // click target
                    }
                }
                links[name] = t;
                return t;
            }

            Link("base_link", go.transform);
            var arm = Device<SoArm101>(go, "robot-arm-01", "SO-ARM101 robot arm", "sorting line", "robot", "robot arm", "SO-ARM", "SO101", "manipulator", "picker", "gripper");
            // URDF lists joints child-first; attach in passes until every joint's parent link exists.
            var pending = new List<System.Xml.Linq.XElement>(urdf.Elements("joint"));
            while (pending.Count > 0)
            {
                int before = pending.Count;
                foreach (var j in pending.ToArray())
                {
                    var parent = (string)j.Element("parent").Attribute("link");
                    if (!links.TryGetValue(parent, out var pt)) continue;
                    pending.Remove(j);
                    var name = (string)j.Attribute("name");
                    var o = j.Element("origin");
                    var frame = new GameObject("joint " + name).transform;
                    frame.SetParent(pt, false);
                    frame.localPosition = Urdf.Pos(Urdf.Vec((string)o?.Attribute("xyz")));
                    frame.localRotation = Urdf.Rot(Urdf.Vec((string)o?.Attribute("rpy")));
                    var pivot = new GameObject("pivot " + name).transform;
                    pivot.SetParent(frame, false);
                    var child = Link((string)j.Element("child").Attribute("link"), pivot);
                    int idx = System.Array.IndexOf(SoArm101.Joints, name);
                    if (idx >= 0) { arm.pivots[idx] = pivot; arm.axes[idx] = Urdf.Axis(Urdf.Vec((string)j.Element("axis")?.Attribute("xyz"))); }
                    if (name == "gripper_frame_joint") arm.tip = child;
                }
                if (pending.Count == before) { Debug.LogError("[Twin] SO101 URDF has joints with unknown parents"); break; }
            }
            return arm;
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
            if (pos.y > 1.6f) Box("CamPole", go.transform, new Vector3(pos.x, pos.y / 2 - 0.15f, pos.z), new Vector3(0.1f, pos.y - 0.3f, 0.1f), Grey, PrimitiveType.Cylinder);
        }

        // Tiled texture on a box's top face (grass, asphalt): one repeat every `tile` metres. Keeps the flat colour if the texture is missing.
        static void Surface(GameObject box, string tex, float tile, float smooth)
        {
            var t = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Twin/Models/" + tex);
            if (t == null) return;
            var size = new Vector2(box.transform.lossyScale.x, box.transform.lossyScale.z);
            Folder("Assets/Twin/Generated");
            var path = $"Assets/Twin/Generated/{t.name}_{size.x}x{size.y}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
            m.SetTexture("_BaseMap", t);
            m.SetTextureScale("_BaseMap", size / tile);
            m.SetFloat("_Smoothness", smooth);
            box.GetComponent<Renderer>().sharedMaterial = m;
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
                if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", c == Asphalt ? 0.72f : 0.35f); // asphalt reads wet under lamps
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
