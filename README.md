# VRCNDMenuManager (v2.0.0)

**Non-destructive VRChat Expressions Menu & Parameters Manager powered by NDMF and UI Toolkit.**

[![Unity](https://img.shields.io/badge/Unity-2022.3+-black.svg?style=flat&logo=unity)](https://unity.com/)
[![VRChat](https://img.shields.io/badge/VRChat-Avatar%203.0-blue.svg?style=flat&logo=vrchat)](https://vrchat.com)
[![NDMF](https://img.shields.io/badge/NDMF-1.4.0+-green.svg?style=flat)](https://github.com/bdunderscore/ndmf)
[![License: GPL v3](https://img.shields.io/badge/License-GPLv3-blue.svg)](LICENSE)

## What's New in v2.0.0

- **True non-destructive deep cloning**: Nested `VRCExpressionsMenu` assets, `VRCExpressionParameters`, and FX `AnimatorController`s are deep-cloned via `MenuCloner` and registered with NDMF `1.4+–1.14+` `ObjectRegistry` and `IAssetSaver`.
- **NDMF `ErrorReport` diagnostics**: Build warnings/errors report clickable source object references inside NDMF's Error Report window (`BuildPhase.Generating` + `BuildPhase.Optimizing`).
- **Write Defaults auto-detection**: `WriteDefaultsDetector` mirrors Modular Avatar rules (exempts Additive layers and single-state Direct BlendTree layers, votes across remaining states, warns on mixed WD, and supports `Auto / ForceOn / ForceOff` on `NDMenuRoot`).
- **Accurate 256-bit budget & Int-packing**: `BitBudgetCalculator` excludes predefined VRChat SDK & PhysBone suffix parameters, distinguishes synced vs local-only (`0b`), promotes conflicting parameter types to `Float`, and accurately reports Int-packing bit savings (`N - 8` when `N > 8`).
- **Hardened auto-paging & folder merging**: Multi-segment normalized path merging (`Outfits/Hair` == `outfits\\<b>HAIR</b>/`), cycle-safe traversal, iterative `7 + "Next Page"` chaining for `9..64` controls, and shallow bucketed paging (`Page 1`, `Page 2`, ...) for `>64` controls.
- **Zero GPU / TagManager leaks**: `ThumbnailGenerator` uses `PreviewRenderUtility` (no `TagManager.asset` edits) and destroys temporary textures cleanly; `NDItemPreviewWindow` disposes textures and cancels blink timers on close/disable/playmode/domain reload.
- **Modular architecture**: The monolithic window is decomposed into `Editor/Core/` (shared `MenuBuildCore`, `AssetBaker`, `WriteDefaultsDetector`, `AvatarParameterPolicy`, `MenuCloner`, `NDMenuErrorReporter`, `MenuPersistence`) and `Editor/UI/Panels/` (Wizard, Tree, DragDrop, Inspector, BudgetDiagnostics).
- **Automated EditMode test suite**: `Tests/Editor/` includes unit and real NDMF `AvatarProcessor.ProcessAvatar` integration tests.

## Installation

### VCC / ALCOM (Recommended)
Add the VPM listing `https://pseny.github.io/vpm-repository/index.json` and install **psenY7 ND Menu Manager**.

### Dependencies
- Unity `2022.3`
- `nadena.dev.ndmf` `>=1.4.0`
- `com.vrchat.avatars` `>=3.5.0`

## Usage

Open **Tools → psenY7 ND Menu Manager** (or **Tools → psenY7 ND Menu Manager Wizard**).

1. Select your avatar (`VRCAvatarDescriptor`).
2. Use the **Wizard** tab to drag outfits/hair/props into an exclusive Int-packed switcher or independent props folder, or build hierarchies manually via **GameObject → ND Menu**.
3. Inspect the **Hierarchy Manager** (with full Undo/Dirty/Prefab safety) and **Parameter Budget & Diagnostics** dashboard (with Markdown export).
4. Enter Play Mode or upload with the VRChat SDK — NDMF generates everything non-destructively. Optionally click **Bake Assets** to export standalone assets without touching your original descriptor references.

## License

[GNU General Public License v3.0 (GPL-3.0)](LICENSE) — authored by **psenY7**.
