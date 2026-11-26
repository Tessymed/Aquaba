# Aquaba: Below the Surface

A short-form standalone underwater XR experience for **Meta Quest 3** (Unity 6 • URP • OpenXR) exploring freshwater biodiversity loss through an embodied contrast between a thriving aquatic habitat and a degraded one, closing with verified real-world documentary evidence.

---

## Experience Flow

1. **Arrival** — Brief orientation and start prompt.
2. **Healthy Habitat** — Clear tinted water, layered riverbed, submerged root landmark, aquatic vegetation, ambient fish loops, and soft overhead light.
3. **Transition** — Gradual shifts in water turbidity/fog, light intensity, suspended sediment particles, vegetation vitality, and ambient audio (no hard scene cuts).
4. **Degraded Habitat** — Accumulated plastic and discarded fishing material, disturbed silt, sparse damaged plants, fewer fish, and muted ambience.
5. **Evidence Endpoint** — Local offline documentary media (20–40s video clip or 2–3 photographs) with source, location, and date attribution.

---

## Controls (*Mission: ISS*-Style Free-Flowing Underwater Swim)

### Meta Quest 3 (OpenXR)
- **Left Thumbstick**: Swim smoothly in 3D along your **Left Controller** aim (or Head Gaze in Comfort Menu) with underwater drag and glide inertia.
- **Right Thumbstick (Left / Right)**: Snap Turn (`30°`, default) or Smooth Turn.
- **B / A** *(or Right Thumbstick Up / Down)*: Ascend / Dive vertically.
- **Left / Right Grip**: Gentle swim surge (`1.45x`).
- **Trigger**: Point and click UI panels (**BEGIN SWIM**, Comfort Menu, Evidence controls).
- **Left Menu Button**: Open/close the Comfort & Experience Menu (Resume, Recenter View, Turn Mode, Swim Aim Mode, Restart).

### Unity Editor Desktop Fallback
- **`Enter` / `Space` / Mouse Click**: Start from Arrival screen.
- **`WASD`**: Swim in 3D camera direction.
- **Hold Right Mouse Button**: Look around.
- **`E` / `Space`** and **`Q` / `Left Ctrl`**: Ascend / Dive.
- **`Shift`**: Swim surge.
- **`P` / `Esc`**: Pause & Comfort Menu (`R`: Recenter).

---

## Project Structure

```text
Assets/Aquaba/
  Audio/           # Procedural placeholder ambient & swim-flow WAV loops
  Editor/          # AquabaProjectSetup.cs (OpenXR Quest 3 config + greybox scene builder)
  Input/           # AquabaControls.inputactions
  Materials/       # Shared URP Lit & Unlit materials
  Prefabs/         # Reusable modular riverbed, rock, plant, and fish prefabs
  Scenes/          # BelowTheSurface.unity
  Scripts/
    Core/          # AquabaExperienceManager.cs, AquabaZoneState.cs
    Environment/   # EnvironmentZoneController.cs, AquabaAudioController.cs, ZoneTriggerVolume.cs, FishWaypointSwim.cs
    Locomotion/    # UnderwaterSwimLocomotion.cs
    UI/            # AquabaHUDController.cs, EvidenceStationController.cs
```

---

## Tech Stack & Setup

- **Unity**: `6000.6.10f1` (URP `17.6.0`, Input System `1.20.1`)
- **XR**: `com.unity.xr.management` (`4.7.0`), `com.unity.xr.openxr` (`1.18.0`), `com.unity.xr.meta-openxr` (`2.6.1`), `com.unity.xr.interaction.toolkit` (`3.6.1`)
- **Target Device**: Meta Quest 3 (Android `ARM64`, `IL2CPP`, Single-Pass Instanced, `72 Hz` target floor)
- **Setup Menu**: `Aquaba > Run Full Day 1-3 Setup (Configure + Build Scene)` (also includes `Aquaba > Toggle PC Link XR in Editor`)
