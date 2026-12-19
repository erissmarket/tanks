# Tank Artillery

Android-first 2D artillery game using **Unity 6000.5.10f1**. This checkout includes the current gameplay, AI, artwork and LAN implementation, including previously uncommitted development work.

## Start here

1. Install Unity **6000.5.10f1** through Unity Hub, activate its Editor license and install matching Android Build Support, SDK, NDK and OpenJDK modules.
2. Clone the repository, then run `git lfs install` and `git lfs pull` for artwork.
3. Open the repository root in Unity Hub and let packages resolve.
4. Open **Assets/_Game/Scenes/MainMenu.unity** and press Play.
5. Select offline, same-device or LAN play through the menu. Public internet matchmaking/server hosting is unfinished.

The current implementation includes turn-based and simultaneous combat, computer opponents, local two-player modes, LAN rooms, configurable weapons, destructible terrain and local progression. Fresh runtime acceptance remains required; see validation below.

## Enabled scenes — keep this order

| Order | Scene | Purpose |
| --- | --- | --- |
| 0 | Assets/_Game/Scenes/MainMenu.unity | Normal application entry |
| 1 | Assets/_Game/Scenes/MVPIntegrated.unity | Current offline battlefield |
| 2 | Assets/_Game/Multiplayer/LanGameplayTest.unity | Current LAN battlefield |

The last two names are historical: both are current game dependencies. Obsolete BackendTest, standalone LanTest and template scenes were archived.

## Android build

Use the existing Android build profile and shared scene list. Current player settings: **ARM64, IL2CPP, minimum API 26, target API 36, landscape**.

The included Editor validator audits scenes and builds the enabled scene list:

```powershell
& '<Unity installation>/Editor/Unity.exe' -batchmode -quit -projectPath "$PWD" -buildTarget Android -executeMethod HandoffValidation.BuildAndroid -logFile Builds/Handoff/AndroidEditor.log
```

Output: `Builds/Handoff/TankArtillery_Handoff.apk`. A valid Unity license and matching Android modules are required. Close any other Editor using this project first.

## Project map

| Folder | Responsibility |
| --- | --- |
| Assets/_Game/Core | Match flow, action authorization, progression and saves |
| Assets/_Game/Player, Tank | Controller abstraction and tank systems |
| Assets/_Game/Weapons, Projectiles, Data | Weapon configuration, projectile behavior and damage |
| Assets/_Game/AI | Weapon-aware shot planning and computer control |
| Assets/_Game/Multiplayer | Host-authoritative LAN, room discovery and synchronization |
| Assets/_Game/Presentation | Menus, HUD, controls and feedback |
| Assets/_Game/Terrain, Art, Resources | Battlefield behavior and current artwork/resources |
| Assets/_Game/Testing | Legacy-named bootstrap/player components still used by current scenes |
| Assets/Editor | Scene validation and Android build entry point |
| AntiCheat | Independent C#, C and C++ experiments; not wired into gameplay |
| Tools, Docs | Source checks, maintained discovery tests and handoff documentation |

Keep gameplay intent routed through `GameplayActionController`. Preserve Unity `.meta` files and GUIDs. Do not remove bootstrap components or regenerate scenes merely to tidy historical names.

## Checks and validation status

```powershell
python Tools/ValidateProject.py
dotnet build Tools/Tests/LanDiscoveryTests.csproj
dotnet Builds/Handoff/Tests/net10.0/LanDiscoveryTests.dll
```

Discovery tests require .NET 10. Python source checks cover scene paths, asset GUIDs, asset/meta pairing and manifest/lock consistency. Package GUID checks use the local Unity package cache when available.

**2026-12-19:** 103 runtime scripts compiled against cached Unity Editor and Android IL2CPP reference assemblies with warnings treated as errors; 61 discovery checks passed. Static source checks passed. Fresh Unity import/playtests and an APK build were **blocked by the local Unity license**. No new APK or end-to-end runtime success is claimed.

Read [the handoff](Docs/HANDOFF.md) for preserved dependencies, cleanup decisions, backup information and remaining acceptance checks. Generated caches/builds and historical prototypes are not part of the current source delivery.
