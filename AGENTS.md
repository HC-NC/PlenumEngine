# Plenum engine contributor rules

## Architecture boundaries
- `Plenum.Core`: pure data, geometry, scene manifests, and archives. No Raylib or OpenGL references.
- `Plenum.Simulation`: physics, particles, vessel rig, and solver. References `Core` only.
- `Plenum.Render`: Raylib/OpenGL mesh loading, shaders, passes, and scene rendering. May reference `Core` and `Simulation`.
- `Plenum.App`: window loop, input, UI, import/export workflows. References all other projects.
- Never add a Raylib dependency to `Core` or `Simulation`. Simulation code must stay headless.

## Build
- `Directory.Build.props` enables `TreatWarningsAsErrors`. Keep `dotnet build Plenum.sln` at zero warnings and zero errors.

## Assets and git hygiene
- `assets/` is tracked by git and holds project-owned models and `.plenum` packages.
- `local_assets/` is ignored by git and holds external/downloaded models. Never add global ignore rules for `*.glb`, `*.obj`, or `*.plenum`; never remove `!assets/**/*.obj` from `.gitignore`.
- Exporting a raw import writes the `.plenum` next to its source model, so exports from `local_assets/` stay ignored.

## Tests
- `Plenum.Tests` is a minimal xUnit project referencing only `Core` and `Simulation`. It must run headless, without Raylib, a window, or external files.
- Keep tests lean: accuracy tests for geometry/collision math and a small set of `Smoke_*` integration tests for key simulation scenarios. No redundant or broad UI/render tests.

## Git commits
- After completing a task and verifying `dotnet build Plenum.sln` (0 warnings, 0 errors) and `dotnet test`, stage and commit changes as small, logical atomic commits using Conventional Commits (`feat(...)`, `fix(...)`, `chore(...)`, `refactor(...)`).
- Always pass `--no-gpg-sign` (`git commit --no-gpg-sign -m "..."`) so commits never hang or fail on GPG signing.
- Verify `git status` is clean and never commit anything from `local_assets/`.
