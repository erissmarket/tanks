# Current-project handoff — 2026-12-19

## Entry and architecture

Start with `Assets/_Game/Scenes/MainMenu.unity`. The enabled offline and LAN scenes remain `MVPIntegrated.unity` and `LanGameplayTest.unity`. Navigation depends on their existing paths and build order.

`BackendTestBootstrap` and `BackendTestPlayerController` still initialize the current match. Integrated components/assets, some Mock-prefab data and placeholder shapes/materials remain reachable from the current scenes. Removing these by name would break the application. Retained gameplay, art, scene, prefab and existing meta bytes were preserved against the pre-cleanup snapshot.

`GameplayActionController` remains the action authorization boundary. This cleanup does not redesign gameplay, AI, networking, controls, weapon balance or art integration. Previously uncommitted implementation is included in this repository snapshot.

## Cleanup decisions

- Archived unused BackendTest, standalone LanTest and URP template scenes, and the unused BasicShell icon, with their meta files.
- Archived old art/terrain/slope generation Editor scripts. Existing scene/prefab output is retained; generation was not rerun.
- Archived historical phase reports and command-script audit fixtures that required an external Unity command interface. Kept standalone LAN discovery tests and current weapon balance notes.
- Moved old builds, extracted third-party application files, a comparison PDF, a stray root FETCH_HEAD and generated debug output outside the project. Build caches are not part of delivery.
- Retained the empty NGO default prefab list because Editor/package discovery can use it without a direct scene reference.
- Aligned manifest URP with **17.5.0**, the existing lockfile, installed package cache and Unity 6000.5 built-in package. No lockfile editing or package upgrade.
- Removed seven dangling references from obsolete probe-volume debug and falloff serialized fields in Renderer2D.asset. Installed package source marks the probe resources obsolete; the old falloff field is absent. Current renderer/shader/material settings remain intact.
- Preserved retained existing meta bytes. New Editor validation tooling has new metadata.

Further package removal is deferred until a licensed Unity import/build can establish safe importer and transitive dependencies.

## Recovery and delivery

The full pre-cleanup source/settings/docs snapshot, working/staged binary patches, Git bundle of all refs, and archive manifest are outside the repository:

`C:/Users/Amir47704/TankBackups/2026-12-19-handoff/`

This original-machine location also retains old APK/build outputs. The current-source delivery ZIP and checksum are created there after publication. None of those external files is needed to clone and continue the current source project. Do not copy archived prototype assets back into Assets indiscriminately.

## Checks

- `python Tools/ValidateProject.py`: build paths, unique project GUIDs, asset/meta pairing, serialized GUID resolution when the package cache exists, manifest/lock agreement.
- `dotnet build Tools/Tests/LanDiscoveryTests.csproj`, then `dotnet Builds/Handoff/Tests/net10.0/LanDiscoveryTests.dll`: maintained discovery/room tests; requires .NET 10.
- `HandoffValidation.Audit`: Unity batch entry point opening enabled scenes, checking missing scripts/component references and recording resource/scene dependencies under Builds/Handoff.
- `HandoffValidation.BuildAndroid`: scene audit and development APK build with the existing Android player settings. Invocation is in README.

## Current validation results

| Check | Result |
| --- | --- |
| Runtime scripts, Editor references | 103 scripts; compile exit 0; warnings as errors |
| Runtime scripts, Android IL2CPP references | 103 scripts; compile exit 0; warnings as errors |
| Discovery/room tests | 61 passed; build had 0 warnings and 0 errors |
| Static source checks | Passed after cleanup |
| Retained gameplay/art/scene/meta bytes | Preserved against pre-cleanup source ZIP |
| Unity import, scene-object audit and playtests | Blocked: `No valid Unity Editor license found. Please activate your license.`; exit 198 |
| Fresh APK / native IL2CPP build | Not produced: requires licensed Editor |
| Physical-device and two-device LAN acceptance | Not performed |

Direct C# compilation uses existing local Unity reference assemblies/response-file configuration; it is not a clean-cache import or full native IL2CPP build. The new Editor validator is compiled separately against installed Editor references.

## Next acceptance steps

1. Activate the Unity 6000.5.10f1 license in Hub, open the repository and let packages resolve.
2. Run the scene audit; check all three scenes for missing scripts, prefab/component references and Console errors.
3. From MainMenu test mode, terrain and weapon selection; offline movement, aim, fire, collision, damage, AI, results, replay and menu return. Check same-device/live controls.
4. Test independent LAN host/client: discovery, connect, both players, terrain/projectile observations, disconnect, rematch and return-to-menu.
5. Build Android with the committed scene list and ARM64/IL2CPP/API26–36/landscape settings. Test touch, complete match/restart, pause/resume and LAN on physical devices.
6. Only after these pass, reduce further packages or rename historical scene/component names in separate tested changes.

AntiCheat remains independent: inclusion does not activate protection in gameplay. Public internet multiplayer/server deployment remains unfinished.

## Git consolidation

The existing main branch also contains older teammate scenes/scripts and duplicate art implementations. A normal merge would resurrect superseded demo content or conflict with the current gameplay tree. Publication preserves this audited current-project snapshot as the authoritative Unity tree and records main as a merge parent, retaining its full history. Only the independent AntiCheat folder is imported from main. Kenney attribution/license notices are retained under Docs/ThirdParty without restoring unused tank image copies.
