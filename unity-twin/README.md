# Member C — Unity Digital Twin

Unity scenes for the four scenarios (parking, home, traffic, sorting), talking to Member A's backend
over the MQTT contract in *Backend Interface Specification v0.1*, section 6.

## Setup (once)

1. Unity Hub → **Add project from disk** → pick this `unity-twin` folder. Tested with Unity 6000.3.19f1 (URP 17.3).
   MQTTnet 4.3.7 (MIT) is already in `Assets/Plugins`.
2. Open a scene in `Assets/Twin/Scenes/` (already built), or rebuild with **Twin → Build Parking / Home / Traffic / Sorting Scene**.
   **Twin → Setup URP Look** recreates the pipeline, sky and post-processing assets if they go missing.
3. Press Play.

| Parking | Traffic | Traffic, autopilot view (F) at night |
|---|---|---|
| ![](Docs/Parking_main.png) | ![](Docs/Traffic_main.png) | ![](Docs/Traffic_fsd.png) |
| **Home** | **Sorting** | **Parking, autopilot view at dusk** |
| ![](Docs/Home_main.png) | ![](Docs/Sorting_main.png) | ![](Docs/Parking_fsd.png) |

| **Home, evening (homely style)** | **Home, night (neon style, N)** | **Sorting loop: arm moves a parcel onto the return belt** |
| ![](Docs/Home_evening.png) | ![](Docs/Home_neon.png) | ![](Docs/Sorting_simready.png) |

![Kitchen with SimReady fridge, cabinets, kettle, toaster and cups](Docs/Home_kitchen.png)

![SO-ARM101 gripping a SimReady parcel over the roller conveyor](Docs/SoArm_grasp.png)

Without a broker the scene still runs: the status bar says `MQTT: offline`. To drive devices from the
click panel without Member A's backend, clear **Backend Url** on the `Twin` object (commands then run locally).

## Test against a local broker

```powershell
docker run --rm -p 1883:1883 eclipse-mosquitto:2 mosquitto -c /mosquitto-no-auth.conf
```

Watch everything the twin publishes:

```powershell
docker run --rm eclipse-mosquitto:2 mosquitto_sub -h host.docker.internal -t "platform/v1/#" -v
```

Open the parking gate the way Member A will (you should see `accepted`, then `completed` on the acks topic):

```powershell
docker run --rm eclipse-mosquitto:2 mosquitto_pub -h host.docker.internal -q 1 -t platform/v1/smart-parking/devices/actuator-gate-01/commands -m '{\"schema_version\":\"1.0\",\"command_id\":\"11111111-1111-4111-8111-111111111111\",\"device_id\":\"actuator-gate-01\",\"action\":\"open\",\"parameters\":{}}'
```

Contract code check (no Unity needed):

```powershell
dotnet run --project unity-twin\Tests\ContractCheck
```

## Live demo with the web front end (Member D)

Tested end to end on 7 Dec 2026: all four scenes show every device as fresh in the web page's
**C · Unity MQTT** mode, and gate, display and conveyor commands return `accepted` then `completed`.

1. **Broker on 1883.** Use the Mosquitto command above. Without Docker, use the pure-Python `amqtt`
   (`pip install amqtt`, then `amqtt -c broker.yaml`). It must also listen on `[::1]:1883`: Unity
   connects to `localhost`, which resolves to IPv6 first.
   ```yaml
   listeners:
     default: {type: tcp, bind: "127.0.0.1:1883"}
     v6: {type: tcp, bind: "[::1]:1883"}
   plugins:
     amqtt.plugins.authentication.AnonymousAuthPlugin: {allow_anonymous: true}
   ```
2. **Twin bridge.** `cd frontend\twin-bridge; pip install -r requirements.txt; uvicorn app:app --port 8002`
3. **Web page.** `cd frontend; npm ci; npm run dev`, then open http://127.0.0.1:5173/twin.
4. **Unity.** Open a scene, press Play, and pick **C · Unity MQTT** on that scenario's page. Only one
   scene plays at a time.

Member A's backend can share the broker. It adopts every Unity device from the retained `twin/index` under
the same device ID, so `POST /api/v1/devices/{id}/commands` on A reaches Unity, and Unity's acks come back to
A. A's built-in simulator only acks A's own catalog devices. The in-scene device panel posts to A the same way.

**3D view on the web page.** Each scenario page shows the Unity scene in 3D (three.js), loaded from
`frontend/public/twin3d/{scenario}.glb`. After changing a scene, stop Play and run **Twin › Export Web 3D**:
it writes all four files with glTFast and Draco compression (about 60 MB in total). Anything named `Cupboard`
is left out, because that model must never be published. Device markers come live from the twin bridge.

## AI agents

Every device carries a name, location, aliases and a description, plus a description and JSON-Schema
parameters for each action. When Unity connects to the broker, it publishes all of this as a retained
scene index on `platform/v1/{scenario}/twin/index`. It also listens on `platform/v1/{scenario}/twin/view`,
so an agent can move the camera. Both topics are proposed by C and are not in spec v0.1.

[`../twin-agent`](../twin-agent/README.md) is an MCP server that turns the index into tools any AI agent
can call, e.g. "open the car park gate" or "stop the robot arm now". Set the AI index fields in each
device's inspector; the scene builder fills them in for the generated scenes.

## Models and look

Bundled CC0 Kenney kits live in `Assets/Twin/Models/Kenney/<kit>/` (car, city commercial/roads/suburban,
furniture, nature; licence files included). The `Kenney` table in `TwinSceneBuilder.cs` maps part names to them
(`Car` → sedan, `Sofa` → loungeSofa, ...). A file named after the part in `Assets/Twin/Models/`
(`.prefab`, `.fbx`, `.obj`) overrides the bundled one. Models are scaled into the greybox slot, stand on its floor,
and turn 90° when their long side doesn't match the slot. Device scripts and IDs stay the same; rebuild the scene
after changing models. Rendering is URP: soft-shadow sun, procedural sky, haze, ACES tonemapping, bloom, SSAO, SMAA.
The renders above were captured through the Unity MCP relay (`relay_win.exe`) from the built scenes.

To add or replace models, use these names:

| Name to save as | Used in | Good free source (commercial use allowed) |
|---|---|---|
| `Car`, `Building`, `Tree` | parking, traffic | Kenney *Car Kit*, *City Kit (Commercial / Roads)*; Quaternius cars and nature packs |
| `GuardBooth`, `Post` | parking | Kenney *City Kit*; Poly Haven models |
| `Sofa`, `Bed`, `Counter`, `Fridge`, `TV`, `Toilet`, `Bathtub` | home | Kenney *Furniture Kit*; Quaternius furniture packs |
| `Shelf`, `Bin`, `Parcel`, `Desk`, `RackClosed` | sorting | Kenney *Furniture Kit* |
| `Housing`, `Pole` | traffic | Kenney *City Kit (Roads)* |

Kenney (kenney.nl), Quaternius (quaternius.com) and Poly Haven (polyhaven.com) publish under CC0:
commercial use is fine and no attribution is required. If the team has to match the real lab 1:1,
replace these with models of the real equipment and keep the same names.

### SO-ARM101 robot arm (sorting scene)

The arm is built from the official SO-101 URDF and STL meshes ([TheRobotStudio/SO-ARM100](https://github.com/TheRobotStudio/SO-ARM100),
`Simulation/SO101`, Apache-2.0, copied to `Assets/Twin/Models/SO101/`), scaled 5x. `StlMesh` loads each STL at
load time and `Urdf` converts ROS frames to Unity. Joint names, axes, zero pose and limits match the real arm, so
twin degrees are LeRobot degrees. The arm picks parcels off the belt with numeric IK on the real chain. It aims
the point between the fingers and closes the gripper only until the jaws touch the parcel (30 %), then drops it in the bin.

Link modes (`set_link_mode {mode}`):

| Mode | What happens |
|---|---|
| `sim` | Twin only (default). |
| `drive` | The twin publishes `platform/v1/{s}/devices/robot-arm-01/joints/target`; `soarm-bridge` moves the real arm. |
| `mirror` | The real arm publishes `.../joints/state`; the twin copies it and refuses motion commands. |

Other actions: `home`, `set_joints {shoulder_pan, shoulder_lift, elbow_flex, wrist_flex, wrist_roll, gripper}`, `gripper {position 0-100}`.
See `../soarm-bridge/README.md` for the hardware side.

### Sorting floor: parcel loop, racks and smart carry car

- **Parcel loop.** The infeed belt (`conveyor-01`) carries parcels to the arm and queues them at its end stop. The arm
  sets each one down on the return belt (`conveyor-return-01`). The transfer belt (`conveyor-transfer-01`) moves it back
  onto the infeed. A belt hands a parcel to its `next` belt at the end and keeps a 0.3 m gap between queued parcels.
- **Racks.** Five long-span pallet racks and a steel shelf, stocked with pallets, parcels, totes and crates.
- **Smart carry car (`agv-01`).** It loops: north rack (loads a crate) → aisle → dispatch dock (unloads) → aisle.
  When the battery drops below 30 % it detours to its charging pad. The status strip shows green when driving,
  amber when stopped at a station, blue when charging and red when stopped by command.

### Photoreal assets (NVIDIA SimReady)

The sorting floor and the home use NVIDIA SimReady assets from [SimReady Central](https://huggingface.co/spaces/nvidia/simready-central).
- **Sorting floor:** roller conveyors, parcels, pallets, racks, totes, crates, a monitor, an office chair and a waste bin.
- **Home:** a sofa, a fridge, kitchen cabinets, a kettle, a toaster, cups, a wall-mounted sink, a coffee table, plants and a painting.

- **Parking and Traffic:** a coach bus, street lights, and office and bank buildings from [UrbanVerse SimReady](https://huggingface.co/datasets/UCLA-VAIL/UrbanVerse-SimReady-Validated) (CC-BY-4.0).
- **Home:** an LG OLED77G6 TV from [LG's SimReady assets](https://huggingface.co/datasets/LGElectronics/simready-assets) (CC-BY-4.0).
- **Home:** doors from [ForgeCAD's SimReady assets](https://huggingface.co/datasets/ForgeCAD/simready-assets) (CC-BY-4.0).

The parked car and the self-driving car in the Parking and Traffic scenes are a Mercedes-Benz GLS 580 model (`Assets/Twin/Models/Car.fbx`, supplied by the team).
Kerbs and sidewalks use the ambientCG *PavingStones091* texture (CC0, `Models/Road/Paving.jpg`).
The bedroom cupboard slot (`Cupboard`) uses `Models/Cupboard.prefab` when it exists locally; that model (Soviet Cupboard (Rework)) is all rights reserved,
so it is git-ignored and never committed, and other checkouts get the Kenney closed bookcase instead.
The other cars are a Tesla Cybertruck (`Models/Cybertruck.prefab`), "Tesla Cybertruck" by [Lexyc16](https://sketchfab.com/3d-models/tesla-cybertruck-f12e67159f75486bb21213e573520612) (CC-BY-4.0),
and a Tesla Roadster (`Models/Roadster.prefab`, textures cut to 512 px). The traffic signals are `Models/TrafficLight.prefab`, a trimmed "trafic stop light" model
(bolts and the second head removed). The Roadster and traffic-light packs were supplied by the team; their licences are not recorded.
The `.glb`/`.gltf` cars load through Unity's glTFast package (`com.unity.cloud.gltfast`).
The home's front door (`Models/EntranceDoor.prefab`) is *Entrance Door* by Likhandristov Sergei (CC-BY-4.0, `Models/EntranceDoor/LICENSE.txt`).
The home's windows (`Models/Window.prefab`, from `Models/Window/Window.fbx`, closed variant, textures cut to 1024 px) are a painted timber window pack supplied by the team; its licence is not recorded.
The bed (`Models/Bed.prefab`, from `Models/Bed/Bed_01.obj`), the grass (`Models/GrassPatch.prefab` and `Models/Grass/GrassGround.jpg`, baked from a realtime-grass pack)
and the asphalt (`Models/Road/Asphalt.jpg`, cut from a road texture pack) were supplied by the team; their licences are not recorded.
The trees in Parking and Traffic (`Models/Tree.prefab`, `Models/SmallTree.prefab`, from `Models/Trees/LowPolyTrees.fbx`) are a low-poly tree pack supplied by the team; its licence is not recorded.
Any model saved as `Assets/Twin/Models/<PartName>.fbx` replaces that part automatically.

They are CC-BY-4.0; see
`Assets/Twin/Models/SimReady/ATTRIBUTION.md`. Unity cannot read OpenUSD, so `Tools/usd2unity.py` (`pip install usd-core pillow`)
converts an asset into a gzip mesh, textures and `materials.json`.

The scene builder turns each converted asset into URP Lit materials and a prefab (`SimReadyImport.cs`).
`SimReadyMesh.cs` loads the mesh when the scene opens. To add another asset:

1. Download it: `huggingface_hub.snapshot_download("nvidia/simready-assets", repo_type="dataset", allow_patterns=["<asset>/simready_usd/*", ...])`.
2. Convert it: `python Tools/usd2unity.py <asset>/simready_usd/sm_<asset>_01.usd Assets/Twin/Models/SimReady/<asset>`.
3. Map a part name to it in the `SimReady` table in `TwinSceneBuilder.cs`.

### Home styles (after NeonPlan 3D)

The Home scene takes its looks from [NeonPlan 3D](https://github.com/Mastershort/neonplan3d) (concept only, no code copied):

| Style | Look |
|---|---|
| Homely (day) | Oak floorboards, kitchen and bath tiles, warm walls, doorways and a window. |
| Neon (night) | The house turns navy with glowing cyan wall and floor edges. Lights keep their warm glow and devices keep their signal colours. |

Auto switches between them with `DayCycle`. **N** cycles Auto → Homely → Neon, and agents can use the view action `style {name: auto|homely|neon}`.

### Time of day

`DayCycle` follows the PC clock by default: sun angle and colour, ambient light, fog and sky exposure.
Street lamps, neon signs and building windows switch on after sunset. **T** cycles morning 7:30 → noon → afternoon →
evening → night → clock. Agents can set it with view action `time {hour}` or `time {mode: "auto"}` on
`platform/v1/{s}/twin/view`, and toggle the autopilot view with `autopilot {on}`.

## Controls

| Input | Effect |
|---|---|
| Right mouse + move | Look around (roam mode) |
| W A S D / Q E / Shift / scroll | Move / down-up / fast / dolly |
| Left click on a device | Panel: live state + action buttons + JSON parameters |
| 1 – 9 | Jump to a functional zone (listed on screen) |
| L / G / O | MQTT packet log / radio network topology / open the web app for this scene |
| Panel → Focus | Fly to the device (micro view) |
| Tab | Back to the overview (macro view) |
| F | Autopilot view: chase camera behind the ego car, blue path ribbon, chevrons, driving HUD |
| T | Cycle time of day (morning, noon, afternoon, evening, night, follow clock) |
| N | Home style: auto, homely, neon |

## Files

| Path | What |
|---|---|
| `Assets/Twin/Scripts/Contract.cs` | Topics, envelopes, command parsing, dedup. Pure C#, unit-checked |
| `Assets/Twin/Scripts/TwinBridge.cs` | MQTT client: subscribes to commands, publishes telemetry / state / acks |
| `Assets/Twin/Scripts/TwinDevice.cs` | Base class for every device: `Actions`, `Reject`, `Run`, `Readings`, `State` |
| `Assets/Twin/Scripts/Devices/*.cs` | Barrier, GeomagneticSensor, ParkingDisplay, LightSwitch, Curtain, ParticleDevice (AC / humidifier), TrafficIntersection, Conveyor, SoArm101, Agv, EnvSensor, TwinCamera |
| `Assets/Twin/Scripts/StlMesh.cs` | STL loader and URDF → Unity frame conversion |
| `Assets/Twin/Scripts/SimReadyMesh.cs`, `Editor/SimReadyImport.cs`, `Tools/usd2unity.py` | NVIDIA SimReady (OpenUSD) → Unity pipeline |
| `Assets/Twin/Scripts/HomeStyle.cs` | Homely / neon home styles |
| `Assets/Twin/Scripts/DayCycle.cs`, `EgoDrive.cs`, `TwinStyle.cs` | Time of day; ego car driving its route; autopilot view and HUD |
| `Assets/Twin/Scripts/RoamCamera.cs`, `DeviceInspector.cs` | Roam mode, click-to-control panel |
| `Assets/Twin/Editor/TwinSceneBuilder.cs` | Greybox scene generator for all four scenarios |

New device type: subclass `TwinDevice`, list its actions, animate in `Run`, report numbers in `Readings`.
`TwinBridge` finds it automatically at Start.

## Command handling (what A can rely on)

1. Command arrives on `platform/v1/{scenario}/devices/+/commands` (QoS 1).
2. Same `command_id` seen before → ignored (never executes twice).
3. Unknown device or invalid action/parameters → ack `rejected` with a reason.
4. Past `expires_at` → ack `expired`.
5. Otherwise ack `accepted`, run the animation, then ack `completed` and publish the new retained `state`.

Telemetry goes out every 2 s (configurable) with `simulation: true` and an increasing `sequence` per device.
On quit each device's retained state is republished with `online: false`.

## Device inventory (proposed, for Member A's registry)

| scenario_id | device_id | Actions | Telemetry readings |
|---|---|---|---|
| smart-parking | `actuator-gate-01` | open, close, etc_pass {plate} | arm_angle (deg); state has last_plate |
| smart-parking | `geomag-space-01` … `08` | — | occupied (bool) |
| smart-parking | `display-entry-01` | show_text {text}, auto | free_spaces, total_spaces (count) |
| smart-parking | `env-parking-01` | set_source {scene, random, file} | temperature (Cel), humidity (%), illuminance (lx) |
| smart-parking | `alarm-entrance-01` | trigger, clear, test | alarm (bool); state has active, cause |
| smart-parking | `camera-entry-01` | capture | camera metadata topic |
| smart-home | `light-living-01`, `light-kitchen-01`, `light-bedroom-01`, `light-bathroom-01` | on, off, toggle, set_brightness {0–100} | power (bool), brightness (%) |
| smart-home | `curtain-living-01` | open, close, set_position {position 0–100} | position (%) |
| smart-home | `ac-living-01`, `humidifier-bedroom-01` | on, off | power (bool) |
| smart-home | `env-living-01` | set_source | temperature, humidity, illuminance |
| smart-home | `alarm-kitchen-01` | trigger, clear, test | alarm (bool) |
| smart-home | `camera-door-01` | capture | camera metadata topic |
| smart-traffic | `signal-intersection-01` | auto, ns_green, ew_green, all_red | ns_phase, ew_phase (0 red, 1 yellow, 2 green), vehicles_waiting, vehicles_passed; state has north/south/east/west |
| smart-traffic | `env-intersection-01` | set_source | temperature, humidity, illuminance |
| smart-traffic | `camera-intersection-01` | capture | camera metadata topic |
| smart-sorting | `conveyor-01`, `conveyor-return-01`, `conveyor-transfer-01` | start, stop, set_speed {speed 0–3 m/s} | speed (m/s), running (bool) |
| smart-sorting | `agv-01` | start, stop, go_to {station: rack-north, aisle, dispatch, charger} | battery (%), speed (m/s); state has state, loaded, position |
| smart-sorting | `robot-arm-01` | start, stop, emergency_stop, reset, home, set_joints, gripper, set_link_mode | joint angles (deg), gripper (%), running, cycles, link_mode |
| smart-sorting | `env-workshop-01` | set_source | temperature, humidity, illuminance |
| smart-sorting | `alarm-line-01` | trigger, clear, test | alarm (bool) |
| smart-sorting | `tank-wash-01` | pump_on, pump_off | level (m), level_percent (%), pump (bool) |
| smart-sorting | `camera-sorting-01` | capture | camera metadata topic |

IDs are set in each component's **Device Id** field. If A's registry uses different IDs, change them there.

## Requirement checklist (Member C, customer spec section III)

Tested live with the web front end on 7 Dec 2026.

| Requirement | How the twin meets it |
|---|---|
| III.1.1, 2.1.1 Unity scenes with sensors, actuators, alarms, cameras | Four scenes, 35 devices. Alarm beacons in parking, home and sorting. |
| III.2.1.2 Roaming and quick view switching | WASD, mouse and Q/E roaming. Keys **1–9** jump to each functional zone (devices grouped by location). Tab gives the overview; clicking a device and then Focus gives the close-up. |
| III.2.1.3 Environment responds to devices | `EnvSensor` source `scene`: a running AC cools toward 18 °C and dries the air, the humidifier raises humidity, lights and daylight set the lux level, all gradually. In the sorting workshop the pump raises the wash-water tank level and the drain lowers it. |
| III.2.1.4 Random, file or scene data | `set_source` on every environment sensor: `scene`, `random`, or `file` (plays back `Resources/EnvPlayback.csv`). |
| III.2.2.1 ZigBee, BLE, Wi-Fi, LoRa mapping | Each index entry has `network`: protocol (ZigBee, BLE, Wi-Fi, LoRa, NB-IoT, Z-Wave), a stable EUI-64 `ieee_address`, the parent gateway and RSSI. |
| III.2.2.2 Simulation and twin modes, auto-detected | Simulation mode is offline: every reading is generated in the scene. Twin mode starts when the broker connects. A device that gets readings on `devices/{id}/physical` mirrors them and reports `data_source: physical`. It returns to simulation 10 s after they stop. |
| III.2.3.1 Upload, packet debugging, topology | Telemetry, state and acks go over MQTT. **L** shows the last 40 MQTT packets. **G** draws the radio topology (device to gateway lines, coloured by protocol, with IEEE address and RSSI). |
| III.2.3.2 Control in under 1 s | Commands are acked `accepted` with their latency (e.g. "3 ms after issue"). The status bar shows the last command's latency. |
| III.2.3.3 Integration into configuration apps | The retained scene index (actions with JSON Schema, units, protocol) is consumed by Member D's twin page and SCADA tools. |
| III.2.4.1 Unity camera streaming to the middleware | `cameras/{id}/frame`: base64 JPEG at about 2 fps (640×360). The twin-bridge re-serves it as EventSource (`/scenes/{s}/cameras/{id}/stream`), and the web page plays it with boxes drawn over it. |
| B: map Unity objects to 2D boxes | Camera metadata and frames carry `objects`: targets inside the frustum and not occluded (raycast). Each has a pixel box `{object_id,label,x,y,width,height}` in Member B's input format, plus world position, distance and device state. Parcels carry their sort `category`. |
| III.3.1 Parking | Guard booth, bays, geomagnetic sensors, LED display, ETC barrier. `etc_pass {plate}` shows the plate, raises the arm, then lowers it. |
| III.3.2 Home | Living room, bedroom, kitchen and bathroom. Lights (dimmable), curtain, AC airflow, humidifier mist and a kitchen fire alarm. |
| III.3.3 Traffic | A four-way intersection with synchronized heads. `TrafficFlow` vehicles queue at red and drive on green. Remote overrides are available. |
| III.3.4 Sorting | Conveyors, the SO-101 arm doing pick and place, colour-labelled parcels, and an AGV. E-stop raises the line alarm. Macro and micro views use zones and Focus. |
| III.3.x.4 Web app with the scene | **O** opens Member D's scenario page, which shows the live camera, device data and controls. An embedded web view inside Unity is not done (it needs a plugin). |

## Member C answers to the spec's checklist (section 13)

| Item | Answer |
|---|---|
| Engine choice | Unity, standalone build (Windows). |
| Scenario/device inventory | Table above. `smart-sorting` is a new scenario_id. |
| Telemetry ownership | C produces scene-coupled readings, all flagged `simulation: true`. |
| MQTT details | Topics and QoS 1 exactly as spec section 6; MQTT 3.1.1 over TCP 1883. No browser MQTT needed by C. |
| Ack and state | C sends accepted → completed (or rejected / expired); duplicate `command_id` never runs twice. State is retained. |
| Camera | Metadata topic at 1 Hz with `image_ref = sim://camera/{device_id}/frame-NNNNN` and detected `objects`; JPEG frames (base64) on `cameras/{id}/frame` at ~2 fps. |

## Not done yet, needs a decision from the team

- **WebGL / embedding in Member D's web page.** WebGL has no raw TCP, so `TwinBridge` would need MQTT over WebSocket through a JavaScript plugin. Standalone build works today.
- **Web app inside the 3D scene (spec 3.x.4).** Needs a web-view plugin, or D's page wrapping the twin instead. Not started.
- **Command REST body.** `DeviceInspector` posts `{"action","parameters","requested_by"}` to `POST /api/v1/devices/{id}/commands`; confirm with Member A.
- **1:1 models.** Warehouse and kitchen props are NVIDIA SimReady models, other props are stylised Kenney models, and the robot arm is the real SO-101 CAD. The barrier, signals and AGV body are built from detailed primitives. Replace them with models of the real equipment and keep the device components.
- **Gaussian splatting.** Needs a capture of the real site (phone video → Postshot / Luma / Polycam `.ply`) plus the MIT *UnityGaussianSplatting* package (D3D12/Vulkan). Devices would sit on top of the splat as they do now.
