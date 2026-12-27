# PlenumEngine
A real-time spherical environment &amp; particle simulation engine built with C# and Raylib. Shake, swirl, and simulate enclosed micro-worlds with custom 3D models.

## Where files live
- `assets/`: project-owned models (`.glb`, `.obj`) and exported `.plenum` packages, tracked by git.
- `local_assets/`: external or downloaded models for local experiments. Ignored by git, never committed.
- Exporting a raw import writes the `.plenum` next to its source model, so exports from `local_assets/` stay untracked.
