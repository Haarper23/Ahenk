# AHENK Phase 9.6 Cross-Display Choreography (`0.9.6`)

## 1. Choreography Modes (`DualChoreographyMode`)
Managed centrally through `DualPerspective.cs`, `MultiDisplayCoordinator.cs`, and `PanoramaStageWindow.cs` via `CrossDisplayChoreographyState`:

1. **`Relay` (Classic Default)**: Preserves Phase 9.5 adjacent line handoff (`Blend` with `0.18s` outgoing fade and `0.10s` incoming ramp) and shared `VirtualSceneSize` light contour.
2. **`WordJourney`**: Distributes word-focus journey (`RelayWordOffset`, `TransferProgress`) smoothly across connected viewports.
3. **`FocusTransfer`**: Balances focal emphasis (`FocusBalance`) dynamically between monitors in sync with audio energy and phase wave.
4. **`CinematicPanorama`**: Unifies viewports into a panoramic scene respecting `PanoramaBezelPx` gaps and safe optical bounds.
5. **`CompanionDisplay`**: Dedicates primary / companion screen to `AlbumCanvas` + upcoming cue text while secondary screen(s) focus cleanly on `Constellation` or `Editorial` typography.
6. **`AdaptiveArrangement`**: Inspects `DisplayDescriptor.IsPortrait` and active display count:
   - **1 Display**: Falls back cleanly to a standalone primary lyric stage without orphaned coordinates.
   - **2 Displays**: Pairs companion album (`IsPrimary`) with Portrait `Editorial` or Landscape `KineticType`.
   - **3+ Heterogeneous Displays** (e.g., `1920x1080 Landscape` + `1080x1920 Portrait` + `1097x617 Compact`): Assigns portrait monitor to a generous `Editorial` reading column while landscape screens synchronize album and relayed lyrics over one shared `LightingEngine` perimeter.

## 2. Heterogeneous & Detach Safety
- `MultiDisplayCoordinator.RebuildWithDisplays` dynamically closes detached monitor windows and re-computes `ActiveViewports` immediately without losing playback clock or crashing when scaling `3 -> 2 -> 1`.
- Corner glow overlap in `Rim.cs` attenuates horizontal+vertical strip intersections (`0.84..1.00`) for balanced framing across adjacent screens.
