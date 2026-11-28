# WGPSharp — WebGPUSharp instancing demo (C# / NativeAOT)

A C# port of [`wgpudemo.py`](wgpudemo.py): up to **200,000** alpha-blended
quads, simulated on the CPU and drawn in a **single instanced draw call** with
[WebGPUSharp](https://github.com/EmilSV/WebGPUSharp) (native [Dawn](https://dawn.googlesource.com/dawn))
and [SDL3](https://github.com/ppy/SDL3-CS) for the window.

![screenshot](docs/screenshot.png)

```
A   = add 1000 quads
D   = remove 1000 quads
ESC = quit
```

FPS, quad count and the controls are rendered **in the window** with a small
bitmap-font overlay (no ImGui/texture dependencies), not in the title bar.

## Versions

| Component | Version | Why |
| --- | --- | --- |
| .NET | **10.0 (LTS)** | WebGPUSharp 0.5.8 targets `net10.0` and requires .NET 10+. .NET 11 (Nov 2026) is newer but is a brand-new STS release; 10 is the stable AOT baseline. |
| WebGPUSharp | **0.5.8** (latest) | Bundles Dawn (`webgpu_dawn`) for win/linux/osx on x64 + arm64. |
| SDL3-CS | **2026.1002.1** (latest) | Bundles SDL3 natives for win/linux/osx on x64 + arm64. |

Want .NET 11 instead? Change `TargetFramework` in
`src/InstancedQuads/InstancedQuads.csproj` to `net11.0`; nothing else is
version-specific.

## Layout

```
src/InstancedQuads/
  Program.cs        entry point, SDL window, event loop (A/D/ESC, resize)
  GpuApp.cs         instance/adapter/device/surface + frame orchestration
  SurfaceFactory.cs platform surface: Win32, Metal, Wayland, X11
  QuadRenderer.cs   storage buffer + instanced pipeline + alpha blending
  QuadSimulation.cs CPU physics (identical to the Python demo)
  TextOverlay.cs    on-screen FPS/help text (instanced 8x8 bitmap font)
  Font8x8.cs        public-domain 8x8 ASCII font
  Shaders/          quads.wgsl, text.wgsl (embedded resources)
.github/workflows/ci.yml
```

## Requirements

- .NET **10 SDK**
- A GPU backend supported by Dawn:
  - Windows: D3D12
  - macOS: Metal
  - Linux: Vulkan (plus X11 or Wayland for the surface)

Both Dawn and SDL3 native libraries are copied from NuGet, so no manual
native setup is required.

## Run

```bash
dotnet run --project src/InstancedQuads
```

## Publish a NativeAOT binary

`PublishAot` is enabled in the project, so publishing with a RID produces a
self-contained native executable (no .NET runtime required):

```bash
dotnet publish src/InstancedQuads -c Release -r win-x64
```

Verified on Windows x64: **1.7 MB** `InstancedQuads.exe` + `SDL3.dll` +
`webgpu_dawn.dll`, starting in milliseconds.

Supported RIDs (matching Dawn/SDL3 binaries):

| OS | x64 | arm64 |
| --- | --- | --- |
| Windows | `win-x64` | `win-arm64` |
| Linux | `linux-x64` | `linux-arm64` |
| macOS | `osx-x64` | `osx-arm64` |

## GitHub Actions

[`.github/workflows/ci.yml`](.github/workflows/ci.yml) has two jobs:

1. **build** — restores and builds the solution on `ubuntu-latest`,
   `windows-latest` and `macos-latest` (fast cross-platform compile check).
2. **aot** — publishes a real NativeAOT binary for all six RIDs above on
   matching-architecture runners (`windows-11-arm`, `ubuntu-24.04-arm`,
   `macos-15-intel`, `macos-latest`, …), verifies that `webgpu_dawn` and `SDL3`
   natives are present, and uploads each as a workflow artifact.

The workflow uses `actions/setup-dotnet@v4` with `10.0.x`; `global.json` pins the
SDK to the 10.0 feature band (`rollForward: latestFeature`).

## Platform notes

- **Windows** — surface from `SDL_PROP_WINDOW_WIN32_HWND_POINTER`.
- **macOS** — `SDL_Metal_CreateView` → `SDL_Metal_GetLayer` → `CAMetalLayer`
  passed to `SurfaceSourceMetalLayerFFI`; the window is created with
  `SDL_WINDOW_METAL`.
- **Linux** — Wayland (`wl_display` / `wl_surface`) is preferred, X11 is used as
  a fallback.
- Resizing reconfigures the swapchain on `SDL_EVENT_WINDOW_PIXEL_SIZE_CHANGED`.
- WebGPU error/device-lost callbacks write to stderr.

## Credits

- [WebGPUSharp](https://github.com/EmilSV/WebGPUSharp) (MIT) and Dawn (BSD-3-Clause)
- [ppy/SDL3-CS](https://github.com/ppy/SDL3-CS) (MIT) and SDL3 (zlib)
- `font8x8` by Daniel Hepper, based on the public-domain IBM VGA font by
  Marcel Sondaar (public domain)
