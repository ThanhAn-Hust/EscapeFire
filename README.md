# EscapeFire

A VR fire-safety and evacuation training simulator built with **Unity 6** and an optional **Edge AI Director** server. Trainees practice fire-suppression, victim rescue, and smoke-evacuation procedures in virtual environments while an adaptive local LLM server (with deterministic offline fallback) tailors challenges and post-session feedback.

---

## Key Features

- **End-to-End Pedagogical Flow** (`Assets/Scenes/`):
  - `00_MainMenu` — VR calibration lobby, course/drill selection, and generated-room launcher.
  - `01_Lesson` — Interactive learning stations and a 12-question fire-safety quiz.
  - `BasicScene` — Computer Lab evacuation & rescue drill: fire alarm & `114` call, electrical panel shutoff, PASS extinguisher operation, door heat checks, Rautek victim drag & escort, and low-crawl evacuation under smoke.
  - `03_Generated` — Dynamic rooms authored from the instructor web UI (`/teacher`) or offline sample scenarios.
  - `02_AAR_Evaluation` — After-Action Review (AAR) featuring Kolb self-assessment, skill radar chart, 2D movement trajectory, and Socratic debriefing.
- **Physics-Based VR Hand & Body Interactions**:
  - **PD-Controlled Physics Hands** (`PhysicsHand`, `PhysicsHandMath`): 72 Hz Rigidbody hands with wall collision, ghost-hand separation indicator, and One Euro jitter filtering (`HandSmoothing`).
  - **Dynamic Finger Curling** (`FingerCurlMath`, `ControllerHand`): Sphere-overlap finger curling around held objects and analog grip/trigger poses.
  - **Realistic Fire Extinguisher & Weight** (`HeavyObjectMath`, `ExtinguisherXRBinding`, `ExtinguisherPin`, `ExtinguisherHorn`): Mass-scaled lag and one-handed tilt (6 kg), two-handed horn aiming, pin pulling, analog spray flow, recoil, and unified `HandHaptics`.
  - **Smoke Crawling & Physical Doors** (`HandCrawlLocomotion`, `PushBarDoor`, `HingeGrab`): Hand-over-hand crawling under smoke without thumbstick input, self-closing fire doors, and body-hold support while rescuing victims.
  - **Trajectory Recording & Replay** (`PoseRecorder`, `XRInputDriver`): Deterministic JSON pose capture and PlayMode replay.
- **12 Fire-Safety Rules** (`Assets/Resources/PcccRules.json`): Grounded in Vietnamese fire-safety regulations (Luật PCCC và CNCH 55/2024/QH15, QCVN 06:2022/BXD, TCVN 7435-1:2004) and international guidelines (OSHA / NFPA).
- **Edge AI Director & Instructor Room Authoring** (`Server/`):
  - FastAPI + WebSocket server receiving headset telemetry every 10 s and issuing macro directives (`enum`, `composer`, `rules`, `rules_weak` modes) with Tier-1 Python validation and Tier-2 C# safety governance (`MicroAIGovernor`).
  - Automatic offline fallback to the on-device `MicroAIGovernor` when the server is unavailable.
  - `/teacher` web interface for structured + LLM-assisted room generation (`GET /catalog`, `POST /rooms/extract`, `POST /rooms`, `GET /rooms/latest`).
  - `POST /aar/debrief` for Socratic AAR feedback and `POST /api/v1/sessions/{session_id}/complete` local LMS mock endpoint.

---

## Tech Stack

| Layer | Technologies |
| :--- | :--- |
| **VR Client** | Unity `6000.3.15f1` (Unity 6), URP `17.3.0`, XR Interaction Toolkit `3.4.1`, OpenXR `1.16.1`, Meta OpenXR `2.5.0`, XR Hands `1.7.3`, Input System `1.19.0` |
| **Edge AI Server** | Python `>=3.11`, FastAPI, Uvicorn, Pydantic, `httpx`, `piper-tts`, `uv` |
| **Local LLM** | Ollama (default: `gemma3:4b`, configurable via `ESCAPEFIRE_LLM_MODEL` and `OLLAMA_HOST`) |

---

## Repository Structure

```text
EscapeFire/
├── Assets/
│   ├── Scenes/           # 00_MainMenu, 01_Lesson, BasicScene, 02_AAR_Evaluation, 03_Generated
│   ├── Scripts/          # Runtime C# modules (VR physics hands, scenario, UI, XR)
│   ├── Editor/           # Scene builders, audits, and editor setup tools
│   ├── Tests/            # EditMode & PlayMode automated tests (with XRInputDriver)
│   └── Resources/        # PcccRules.json, V4Catalog.json, runtime configs
├── Server/
│   ├── escapefire_edge/  # FastAPI app, AI director, scenario/room builder, TTS, /teacher UI
│   ├── tests/            # Pytest suite & shared validation fixtures
│   └── README.md         # Detailed Edge AI server & API documentation
├── Tools/
│   ├── verify.sh         # Fast compile, analyzer, pure-logic EditMode, pytest & scene audit
│   ├── run_playmode.sh   # Run filtered Unity PlayMode tests with screenshot capture
│   └── scene_static_audit.py
├── Packages/             # Unity Package Manager manifest & lockfile
├── ProjectSettings/      # XR, URP, Input System, Tags & Layers configuration
└── docs/                 # Architecture specs, PCCC ground truth, benchmarks & handoff notes
```

---

## Getting Started

### Prerequisites

- **Unity Hub + Unity `6000.3.15f1`** (for opening the project or running `--unity` batchmode tests)
- **Python `>=3.11`** and **[uv](https://docs.astral.sh/uv/)** (for the Edge AI server)
- **Ollama** (optional, for real LLM directives and room extraction):
  ```bash
  ollama pull gemma3:4b
  ```

### 1. Run the Edge AI Server

```bash
cd Server
uv sync

# Option A: Scripted fake LLM (no GPU or Ollama required)
uv run python -m escapefire_edge.app --fake-llm

# Option B: Real local LLM via Ollama
uv run python -m escapefire_edge.app
```

- Server listens on `0.0.0.0:8765`.
- Instructor room authoring UI: `http://localhost:8765/teacher`
- To point the Unity client at a custom server IP, place a one-line `edge_server.txt` file (e.g. `192.168.1.100:8765`) in the application's `persistentDataPath`.

See [`Server/README.md`](Server/README.md) for all endpoints, director modes, and environment variables.

### 2. Open in Unity

1. Open the repository root in **Unity Hub** with **Unity `6000.3.15f1`**.
2. Load `Assets/Scenes/00_MainMenu.unity` (or `Assets/Scenes/BasicScene.unity` for the lab drill) and press **Play** (or connect via Quest Link / Air Link).

---

## Verification & Testing

Run the fast verification suite from the repository root (Git Bash on Windows, no Unity license required):

```bash
bash Tools/verify.sh
```

This runs:
1. Roslyn compilation + `Microsoft.Unity.Analyzers` across Runtime, Editor, EditMode, and PlayMode assemblies.
2. Pure-logic EditMode tests via `MiniRunner`.
3. Edge server tests (`uv run pytest -q` in `Server/`).
4. Static scene audit (`Tools/scene_static_audit.py` on `BasicScene.unity`).

To run the full Unity batchmode suite (close Unity Editor first; ~15–25 minutes):

```bash
bash Tools/verify.sh --unity
```

To run a specific PlayMode test filter with screenshot capture (`Logs/Demo/`):

```bash
bash Tools/run_playmode.sh "V8PhysicsHandTests" v8_hand
```

---

## Current Scope & Notes

- Automated PlayMode verification currently runs against simulated XR input (`XRInputDriver`); physical Meta Quest 2 validation and Android APK builds are pending headset hardware availability.
- Development conventions, benchmarks, and detailed handoff notes are maintained in [`docs/`](docs/).
