<div align="center">

# OWL — AIoT Workspace

**An Interactive AIoT Learning and Simulation Platform**

IoT · AI Inference · Digital Twin · Low-Code Automation

ILMUcode: Jom Bina Hackathon 2026

**[Live Demo](https://ilmu.olgtx.com/)** · [Digital Twin](https://ilmu.olgtx.com/twin) · [SCADA Studio](https://ilmu.olgtx.com/scada)

<img src="docs/screenshots/01-digital-twin-showcase.gif" alt="OWL interactive 3D showcase: Smart Traffic, Smart Sorting, Smart Parking and Smart Home" width="100%" />

*Explore four interactive 3D environments, from smart cities to industrial automation.*

</div>

## About OWL

Learning IoT and industrial automation often requires access to physical devices, communication tools and programming environments. OWL brings these elements together in a virtual workspace where students can explore connected systems, experiment with AI inference and build automation workflows without purchasing a full hardware setup.

The platform connects virtual sensors, actuators, network simulation, rule-based AI inference and 3D environments through a single web interface. Users can observe how data moves from sensing to decision-making and control.

## Digital Twin Environments

Four interactive 3D environments provide practical contexts for AIoT experiments.

<table>
<tr>
<td width="50%" valign="top"><img src="docs/screenshots/smart-traffic.webp" alt="Smart Traffic 3D intersection" width="100%" /><br/><b>Smart Traffic</b><br/>Intersection monitoring, traffic signal control and virtual camera inspection.</td>
<td width="50%" valign="top"><img src="docs/screenshots/smart-sorting.webp" alt="Smart Sorting 3D conveyor and robot arm" width="100%" /><br/><b>Smart Sorting</b><br/>Explore conveyors, robotic operations and industrial sorting equipment.</td>
</tr>
<tr>
<td width="50%" valign="top"><img src="docs/screenshots/smart-parking.webp" alt="Smart Parking 3D parking lot" width="100%" /><br/><b>Smart Parking</b><br/>Parking occupancy, vehicle movement and entry-gate control.</td>
<td width="50%" valign="top"><img src="docs/screenshots/smart-home.webp" alt="Smart Home 3D apartment" width="100%" /><br/><b>Smart Home</b><br/>Environmental monitoring and appliance automation in a virtual home.</td>
</tr>
</table>

The browser provides interactive scene views. Live Unity telemetry and camera streams require a connected Unity runtime.

## Core Features

### Low-Code SCADA Studio

Build automation logic by adding and connecting sensor, AI inference, condition, actuator and display nodes. Configure device bindings and thresholds, validate a workflow, and execute rules with MQTT command acknowledgment.

<img src="docs/screenshots/02-scada-studio.gif" alt="Configuring and adding nodes in OWL's visual SCADA workflow editor" width="100%" />

*Visual workflow configuration with editable nodes, parameters and conditional branches.*

### AI Vision & Inference

Run rule-based simulated detection on live Unity virtual-camera frames. The AI engine processes scene object metadata and returns bounding boxes and simulated confidence scores, which are overlaid on the camera view. Users can select vehicle, pedestrian or traffic sign detection, adjust confidence thresholds and repeat inference automatically. This demonstrates the perception-to-visualization workflow without claiming trained image-model accuracy.

<img src="docs/screenshots/04-ai-vision-live-camera.gif" alt="Live Unity traffic camera with simulated vehicle detection, moving bounding boxes and confidence scores" width="100%" />

*Live Smart Traffic camera frames with vehicle detection overlays and automatic inference.*

[Explore AI Vision & Inference](https://ilmu.olgtx.com/inference)

### Network Topology & Device Exploration

Explore virtual device networks across six wireless protocol profiles. Inspect node addresses and simulated packet metrics, then navigate directly to device details to generate sensor readings or configure supported actuators.

<img src="docs/screenshots/03-network-device-exploration.gif" alt="Inspecting the virtual network topology, opening an air quality sensor and generating a reading" width="100%" />

*From an interactive network map to individual device monitoring and telemetry generation.*

## Platform Overview

<table>
<tr>
<td width="50%" valign="top"><img src="docs/screenshots/dashboard.webp" alt="OWL system overview dashboard" width="100%" /><br/><b>System Dashboard</b><br/>A unified overview of virtual devices, scenarios and service connectivity.</td>
<td width="50%" valign="top"><img src="docs/screenshots/device-management.webp" alt="OWL device management and temperature humidity sensor" width="100%" /><br/><b>Device Management</b><br/>Inspect sensor readings, generate telemetry and control virtual actuators.</td>
</tr>
<tr>
<td width="50%" valign="top"><img src="docs/screenshots/resource-library.webp" alt="OWL resource library" width="100%" /><br/><b>Resource Library</b><br/>Browse algorithms, virtual hardware profiles, cameras and application templates.</td>
<td width="50%" valign="top"><img src="docs/screenshots/task-monitor.webp" alt="OWL task monitor and service health" width="100%" /><br/><b>Task Monitor</b><br/>Submit simulated AI tasks, observe SSE lifecycle events and inspect service health.</td>
</tr>
</table>

## System Architecture

OWL uses a modular architecture that connects the web workspace to independent middleware, inference and digital twin services.

```mermaid
flowchart TD
    U["OWL Web Workspace<br/>React · TypeScript · SCADA"]
    A["IoT Middleware<br/>FastAPI · Virtual Devices · Tasks"]
    B["AI Inference Engine<br/>Rule-Based Simulation"]
    D["Unity MQTT Bridge<br/>Scene State · Commands"]
    M["MQTT Broker"]
    C["Unity Digital Twin<br/>Parking · Home · Traffic · Sorting"]
    U <-->|REST / SSE| A
    U <-->|REST| B
    U <-->|REST| D
    A <--> M
    D <--> M
    M <--> C
```

The middleware manages virtual devices and asynchronous tasks. The AI engine returns structured inference results, while the digital twin bridge exchanges scene state, telemetry and commands over MQTT. The web interface provides the interaction and visual automation layer.

## Technology Stack

| Layer | Technologies |
| --- | --- |
| Web frontend | React, TypeScript, Vite, CSS, Lucide |
| Visual programming | React Flow |
| Middleware & APIs | Python, FastAPI |
| AI inference | Python, rule-based simulation |
| Digital twins | Unity, C# |
| Communication | MQTT, REST API, Server-Sent Events (SSE) |
| Deployment | Nginx, Docker |
| Development | Git, GitHub |

## Try OWL

Visit **[ilmu.olgtx.com](https://ilmu.olgtx.com/)** and explore the workspace in guest mode. Sign in for protected device-control operations. A connected Unity runtime is needed for live scene telemetry and camera streams.

**Judges' demo access:** Select **Sign in** on the live platform and use the test login details supplied through the hackathon submission to try protected device-control and automation features. Credentials are not published in this public repository.

For local development, refer to the module documentation in [frontend/](frontend/), [member-a-backend/](member-a-backend/), [ai-engine/](ai-engine/) and [unity-twin/](unity-twin/).

## Meet the Team

| Member | Contribution |
| --- | --- |
| [@Bao13364](https://github.com/Bao13364) (Member A) | IoT middleware, virtual device simulation, MQTT and backend APIs |
| [@nadd88](https://github.com/nadd88) (Member B) | AI inference engine, detection rules and structured results |
| [@OLGTX303](https://github.com/OLGTX303) (Member C) | Unity digital twins, 3D environments and scene interaction |
| [@wuyuqi880](https://github.com/wuyuqi880) (Member D) | Web frontend, Low-Code SCADA Studio, network visualization and interactive dashboards |

---

<div align="center">
<b>Explore. Connect. Automate.</b><br/>
Built for hands-on AIoT learning.
</div>
