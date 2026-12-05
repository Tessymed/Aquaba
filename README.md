# Aquaba: Below the Surface

An embodied, standalone **Meta Quest 3** underwater VR experience built in **Unity 6** (`URP` • `OpenXR`), contrasting a thriving freshwater habitat against plastic pollution and ecosystem degradation, culminating in a real-world documentary evidence station.

---

## Overview & Experience Flow

Participants swim freely through a continuous, rock-bounded underwater corridor with no hard scene cuts—environmental lighting, exponential fog, seabed caustics, volumetric light shafts, suspended bubbles, vegetation vitality, marine life, and spatial ambience blend seamlessly across **5 stages**:

1. **Arrival (`ArrivalCanvas`)** — Spawns the user in-water slightly above the seabed facing a custom-designed UI menu (`menu UI.png` + `Start Button.png`) at underwater swim height.
2. **Healthy Habitat** — Clear teal water, animated Voronoi overhead surface ripples, synchronized seabed caustics, volumetric god-ray sunbeams, lush swaying eelgrass, and animated bone-driven guppy schools cruising within rock guardrails.
3. **Transition Zone** — Gradual shifts in turbidity and fog density, dimming caustics/shafts, warmer muted foliage tints, rising micro-bubbles, and scattered drifting plastic bottles and cups.
4. **Degraded Habitat** — Dense silt mist, sunken boat landmark, accumulated debris and waste, sparse flora, and a lone slowed guppy.
5. **Documentary Evidence Endpoint (`EvidenceEndpointStation`)** — Proximity-activated, look-away auto-hiding hybrid carousel presenting verified photography and local MP4 video footage with full source credits, dates, notes, and reference links, alongside a hard corridor stop preventing passing behind the panel.

---

## Controls

### Meta Quest 3 (OpenXR / Quest Link)
| Input | Action |
|---|---|
| **Left Thumbstick** | 3D underwater swim along **Left Controller** aim *(or Head Gaze via Comfort Menu)* with water drag and glide inertia |
| **Right Thumbstick (Left / Right)** | Snap Turn (`30°` default) or Smooth Turn |
| **B / A** *(or Right Thumbstick Up / Down)* | Ascend / Dive vertically within safe seabed-to-rock-crest band |
| **Left / Right Grip** | Gentle swim surge (`1.45×`) |
| **Trigger** | Interact with UI cards (controller rays turn ON automatically for Start/Pause menus and when aiming at the active Evidence card, and turn OFF during swimming) |
| **Left Menu Button** | Open / close Pause & Comfort Menu (`Resume`, `Recenter`, `Turn Mode`, `Aim Mode`, `Restart`) |

### Unity Editor Desktop Fallback
- **`Enter` / `Space`** — Start swim from Arrival screen
- **`WASD`** — 3D swim along camera direction
- **Right Mouse Drag** — Look around
- **`E` / `Space`** & **`Q` / `Left Ctrl`** — Ascend / Dive
- **`Shift`** — Swim surge
- **`P` / `Esc`** — Pause Menu &nbsp;|&nbsp; **`R`** — Recenter view

---

## Architecture & Technical Highlights

### 1. Underwater Locomotion & Spatial Containment (`Locomotion/`)
- **`UnderwaterSwimLocomotion.cs`**: *Mission: ISS*-style momentum/drag locomotion with idle buoyancy bobbing, multi-pass `SphereCast` obstacle sliding, `ComputePenetration` solid depenetration, **seabed-only floor height recovery** (`IsSeabedCollider`, preventing side-rock slopes from lifting the swimmer over guardrails), and strict `[X, Y, Z]` corridor clamping enforced continuously across Arrival, Swimming, and Pause states.

### 2. Custom Quest 3 Single-Pass Instanced URP Shaders (`Shaders/`)
| Shader | File | Purpose |
|---|---|---|
| `Aquaba/WaterSurfaceRipples` | `Assets/Aquaba/Shaders/AquabaWaterRipples.shader` | Subdivided surface wave vertex animation, 2-octave domain-warped Voronoi caustics, and overhead Snell's window Fresnel shimmer |
| `Aquaba/SeabedCaustics` | `Assets/Aquaba/Shaders/AquabaSeabedCaustics.shader` | Sun-projected Voronoi seabed floor caustics synchronized to `WaterSurfaceCeiling` and attenuated dynamically by water clarity |
| `Aquaba/UnderwaterGodRay` | `Assets/Aquaba/Shaders/AquabaUnderwaterGodRay.shader` | Additive translucent volumetric light shafts with view-grazing, proximity, and fog attenuation |
| `Aquaba/UnderwaterFoliage` | `Assets/Aquaba/Shaders/AquabaUnderwaterFoliage.shader` | Double-sided alpha-cutout seagrass shader with backlit subsurface translucency, underwater current vertex sway, and mipmap distance alpha compensation |

### 3. Dynamic Environment, Marine Life & Debris (`Core/`, `Environment/`)
- **`AquabaExperienceManager.cs` & `AquabaZoneState.cs`**: Experience stage state machine (`Arrival → Healthy → Transition → Degraded → Evidence`), 72 Hz frame target, screen fade transitions, and zone atmosphere presets.
- **`EnvironmentZoneController.cs` & `ZoneTriggerVolume.cs`**: Smooth spatial interpolation of `RenderSettings` fog (including heavy entry fog near the `Seabed1` start cutoff), lighting, bubble emission rate/color, foliage tint, caustic/god-ray intensity, and multi-track audio weights (`AquabaAudioController.cs`).
- **`FishWaypointSwim.cs`**: Bone-aligned (`VisualAlign`) and `Animator`-driven guppies (`swim1.FBX` / `swim2.FBX`) swimming along bounded loops inside the rock corridor with obstacle look-ahead reflection.
- **`FloatingDebrisDrift.cs`**: Buoyant bobbing, current sway, and slow tumble for auto-scaled, solid convex-collidable scattered bottles and cups (`PF_WaterBottle`, `PF_PlasticCup`, `PF_PlasticCup_Crushed_White`, `PF_PlasticCup_Crushed_Clear`).

### 4. Smart XR UI & Controller Integration (`UI/`)
- **`AquabaHUDController.cs`**: Arrival & Pause/Comfort UI management.
- **`AquabaRayVisibilityController.cs`**: Context-aware `XRRayInteractor`, `XRInteractorLineVisual`, and `LineRenderer` toggling (rays hidden during immersion, revealed on menus or when pointing toward the active Evidence card).
- **`EvidenceStationController.cs`**: Hybrid `PhotoSlideshow` + `VideoPlayer` carousel (`Video_360p.mp4` + documentary photographs) with `CanvasGroup` fade-in, proximity reveal, and automatic hide when turning away to swim back.

### 5. Non-Destructive Editor Automation (`Editor/`)
- **`AquabaProjectSetup.cs`**: Configures Android/OpenXR/Meta Quest 3 graphics & player settings (`Single-Pass Instanced`, `ARM64`, `IL2CPP`), input actions, and PC Link toggle (`Aquaba > Toggle PC Link XR in Editor`).
- **`AquabaEnvironmentTools.cs`**: Idempotent scene polish & asset-wiring pipeline (`Aquaba > Environment Tools > Apply Full Environment Polish`) handling collider setup, rock-corridor raycast measurement, eelgrass scattering, guppy rig alignment/animation, bubble sprite generation, custom Arrival UI layout, Quest 3 Touch Plus 3D controller visuals (`PF_QuestController_Left` / `Right`), and non-overlapping debris scattering.

---

## Project Structure

```text
Assets/Aquaba/
  Audio/           # Spatial ambient & swim-flow audio clips
  Editor/          # AquabaProjectSetup.cs, AquabaEnvironmentTools.cs
  Input/           # AquabaControls.inputactions
  Materials/       # URP Lit, Particle, Water, Caustics, GodRay, Foliage & Plastic mats + Textures/
  Prefabs/         # Seabed, rocks, boat, coral, eelgrass LODs, guppy & animations, cups/bottles, Touch Plus controllers
  Scenes/          # BelowTheSurface.unity
  Scripts/
    Core/          # AquabaExperienceManager.cs, AquabaZoneState.cs
    Environment/   # EnvironmentZoneController.cs, AquabaAudioController.cs, FishWaypointSwim.cs, FloatingDebrisDrift.cs, ZoneTriggerVolume.cs
    Locomotion/    # UnderwaterSwimLocomotion.cs
    UI/            # AquabaHUDController.cs, AquabaRayVisibilityController.cs, EvidenceStationController.cs
  Shaders/         # AquabaWaterRipples.shader, AquabaSeabedCaustics.shader, AquabaUnderwaterGodRay.shader, AquabaUnderwaterFoliage.shader
  UI/              # menu UI.png, Start Button.png, Aq ba Reference.png, moonlight-bold.ttf
  Visuals/         # Verified documentary photos & Video_360p.mp4
```

---

## Documentary Evidence Sources

Embedded locally inside `EvidenceEndpointStation` for offline Meta Quest 3 playback:
1. **Collab Media (Pexels, Jan 8, 2023)** — Polluted riverbank covered with plastic waste and debris.
2. **Sebnem Coskun / Anadolu Agency via Getty (June 27, 2020)** — Free-diver Sahika Encumen diving amid plastic waste along the Ortakoy coastline, Bosphorus, Istanbul.
3. **RU_DIVING (Reddit, 2021)** — Scuba diver freeing marine life entangled in underwater plastic pollution (`Video_360p.mp4`).

---

## Tech Stack & Build Target

- **Engine**: Unity `6000.6.10f1` (`Universal Render Pipeline 17.6.0`, `Input System 1.20.1`)
- **XR SDK**: `com.unity.xr.management` (`4.7.0`), `com.unity.xr.openxr` (`1.18.0`), `com.unity.xr.meta-openxr` (`2.6.1`), `com.unity.xr.interaction.toolkit` (`3.6.1`)
- **Platform**: Meta Quest 3 (Android `ARM64`, `IL2CPP`, `Single-Pass Instanced`, `72 Hz` target)

### Opening & Building
1. Open the repository in **Unity `6000.6.10f1`** and open `Assets/Aquaba/Scenes/BelowTheSurface.unity`.
2. Verify everything plays cleanly in Editor / Quest Link (`Aquaba > Toggle PC Link XR in Editor` if switching between Quest Link and standalone Android build).
3. Switch Build Target to **Android**, ensure `BelowTheSurface.unity` is in **Build Profiles**, and build & run the `.apk` directly to **Meta Quest 3**.
