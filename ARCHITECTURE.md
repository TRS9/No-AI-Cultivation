# Cultivation Game

## Runtime

Boot stays loaded at build index zero. Its Services root owns SceneLoader, PoolService and audio. TitleScreen starts a session in Universe. Universe supplies the authored player, camera and UI rigs. SceneLoader adopts them into Boot/Services/Session on first load, unloads departing content and activates the next scene additively. Opening a scene directly in the editor uses the same service registry with single-scene loading. Grotto and MinorRealm reuse persistent session objects. Universe, Grotto and MinorRealm#<seed> are save keys. A new game must reset runtime progress and release old session objects. Return to title must restore cursor, time scale and audio. The tests in SessionLifecycleTests exercise these boundaries with a separate save path.

## Dependency direction

The target layout keeps Unity scene dependencies out of the simulation. During the transition the old namespaces remain stable to preserve script references.

| Assembly | Responsibility |
| --- | --- |
| Game.Core | Shared contracts, events, input state and service registration |
| Game.Data | Authored item, machine, realm and recipe definitions |
| Game.Simulation | Inventory, production history, journey state and simulation rules |
| Game.Gameplay | Player, combat, construction, interactions and world components |
| Game.Persistence | Save coordination, atomic file writes and slot checks |
| Game.Presentation | UI Toolkit views and feedback |
| Game.Dev and Game.Editor | Diagnostics and editor tools |
| Game.Tests.EditMode and Game.Tests.PlayMode | Logic, content and integration checks |

## Events and services

Use typed value payloads for notifications. Keep state in its owning system. Listeners register for the duration of their lifetime and rebind after player replacement. Session-local component IDs must never enter a save file. Session startup clears subscriptions and service references even when domain reload is disabled.

## Data

Terrain, baked navigation and lighting are binary Unity assets. Store them with Git LFS. Scenes and the other first-party serialized assets are text. The Universe bake uses an external NavMesh_Universe asset. Save identities are independent of display names. Historic machine identities resolve to canonical machine assets through MachineData.MatchesSaveId.

Changes to source asset locations are listed in ASSET_MOVES.md.
