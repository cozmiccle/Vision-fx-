# Vision FX

**English** | [Polski](README.pl.md) (describes upstream 2.x)

Webcam effects for **Linux, macOS and Windows**: replace your background with an image or a looping video, and vanish/reappear with one of 13 teleport effects. The result goes to a **virtual camera** (Teams, Zoom, Discord, Meet, browsers) or to **OBS** through a local stream.

> This is a cross-platform fork of [adamosmanski/Vision](https://github.com/adamosmanski/Vision) (Windows + Android).
> 3.0 is a **preview**: the processing core is shared and the UI is rebuilt in Avalonia. The Android phone sender is gone.
> Use a built-in or USB webcam instead.

![Vision on Linux, mid-teleport](docs/screenshots/main-teleport.png)

## What it does

| | |
|---|---|
| ![Background replacement](docs/examples/background-replacement.jpg) | **Background replacement**: a neural matting model (Robust Video Matting, ONNX) cuts you out of every frame. The model runs on the GPU when it can: DirectML on Windows, CoreML on macOS. On Linux, CUDA is used if you build against the `Microsoft.ML.OnnxRuntime.Gpu.Linux` package; the default Linux package is CPU only. Otherwise it falls back to the CPU. |

**Teleport** (press **T**) needs a custom background to be on. It makes you disappear in one of 13 styles, then reappear in the same style:

![All 13 teleport styles](docs/examples/teleport-styles.jpg)

<details>
<summary>Animated examples (GIF, rendered by the real pipeline from one still photo)</summary>

| | | |
|---|---|---|
| Instant Transmission<br>![](docs/examples/teleport-blink.gif) | Karasu Bunshin<br>![](docs/examples/teleport-crows.gif) | Ranger Teleport<br>![](docs/examples/teleport-beam.gif) |
| Kawarimi no Jutsu<br>![](docs/examples/teleport-substitution.gif) | Kamui<br>![](docs/examples/teleport-vortex.gif) | BAMF!<br>![](docs/examples/teleport-bamf.gif) |
| Hiraishin no Jutsu<br>![](docs/examples/teleport-flash.gif) | Sling Ring<br>![](docs/examples/teleport-portal.gif) | Shunshin no Jutsu<br>![](docs/examples/teleport-leaves.gif) |
| Apparition<br>![](docs/examples/teleport-apparition.gif) | Mjölnir<br>![](docs/examples/teleport-lightning.gif) | Speed Force<br>![](docs/examples/teleport-speed.gif) |
| Jack Out<br>![](docs/examples/teleport-rain.gif) | | |

</details>

The examples use a NASA public-domain portrait (scikit-image's `astronaut.png`) because no live camera was available. Regenerate them with `tools/Vision.Render` (see [Examples](#regenerating-the-examples)).

## Getting the video out

| Route | Linux | macOS | Windows |
|---|---|---|---|
| **Virtual camera** in any app | `v4l2loopback` device "Vision Camera" | Camera Extension, **not built yet** ([plan](docs/macos.md#virtual-camera)) | Softcam ("DirectShow Softcam") |
| **OBS stream**: `http://127.0.0.1:8090/` | ✓ | ✓ | ✓ |

### OBS (works everywhere, no drivers)

Vision serves its output on your machine only (loopback, not the network):

| URL | What |
|---|---|
| `http://127.0.0.1:8090/` | full-window page, made for an OBS **Browser** source |
| `http://127.0.0.1:8090/stream.mjpg` | MJPEG stream, for an OBS **Media Source** (untick *Local file*) or ffmpeg/VLC |
| `http://127.0.0.1:8090/snapshot.jpg` | the current frame |

1. In OBS: **Sources → + → Browser**, then set URL `http://127.0.0.1:8090/`, width 1280 and height 720.
2. Click **Start Virtual Camera** in OBS. Pick **OBS Virtual Camera** in Zoom, Teams, etc.

Frames are only encoded while something is watching. The port is in **Settings → Outputs**.

### Linux virtual camera

```bash
sudo apt install v4l2loopback-dkms        # Fedora: akmod-v4l2loopback, Arch: v4l2loopback-dkms
sudo modprobe v4l2loopback devices=1 video_nr=10 card_label="Vision Camera" exclusive_caps=1
```

Restart Vision (or toggle the output in Settings). Then pick **Vision Camera** in your video app. `install.sh` prints how to load the module at boot. `exclusive_caps=1` is what Chrome/WebRTC need to list the device.

## Install (preview builds)

No published releases yet. Build from source (below), or enable **Actions** on this fork. `.github/workflows/build.yml` then builds and tests on Linux and Windows, uploads the packages as artifacts, and makes a pre-release when you push a `v*` tag. The macOS job is off by default to save minutes: run it from **Actions → build → Run workflow** with *macos* ticked, or build the Mac app locally with `build/macos/make-app.sh`.

**Linux (x64):** `tar xzf Vision-linux-x64.tar.gz && Vision/install.sh`. This installs to `~/.local/share/vision`, adds a menu entry and a `vision` command. Needs GTK 3 (preinstalled on GNOME/KDE desktops).

**macOS (Apple Silicon, 12.3+):** unzip `Vision-macos-arm64.zip`. The build is **unsigned**, so on first launch either right-click → **Open**, or run:

```bash
xattr -dr com.apple.quarantine Vision.app
```

macOS will ask for camera access. To sign it with your own Developer ID, see [docs/macos.md](docs/macos.md).

**Windows (x64):** the Inno Setup script in `installer/` still applies. Register the virtual camera once, as administrator, with `regsvr32 softcam.dll`.

## Using it

![Backgrounds panel](docs/screenshots/backgrounds-panel.png)

- **Top bar**: camera picker, refresh, and the output pill. The pill is grey when nothing is available, blue when ready, and green when an app or OBS is reading.
- **Rail**: Backgrounds · Teleport · Help · Settings. The bar under the preview rotates, mirrors and resets the image.
- **Backgrounds**: built-in Studio, Sunset, Night City and Black, plus **Add background…** for images or videos (mp4/mov/webm loop). Added files are copied to the user data folder:

  | OS | Folder |
  |---|---|
  | Linux | `~/.config/Vision` |
  | macOS | `~/Library/Application Support/Vision` |
  | Windows | `%AppData%\Vision` |

- **Teleport**: pick a style; **T** or the button triggers it.
- The **preview** shows exactly what is sent out. When the camera stops, outputs get black frames rather than a frozen image.

| Teleport | Settings | Help |
|---|---|---|
| ![](docs/screenshots/teleport-panel.png) | ![](docs/screenshots/settings-panel.png) | ![](docs/screenshots/help-panel.png) |

OBS reading the stream (pill turns green, "In use"):

![Stream in use](docs/screenshots/obs-stream-in-use.png)

### Command-line options

These are useful for demos and screenshots:

```
vision --demo-image photo.png      feed a still image instead of a camera
       --panel Backgrounds|Teleport|Help|Settings
       --background "Night City"
       --teleport-style portal
       --teleport-after 3000       trigger one teleport after 3 s
```

## Building from source

Requires the **.NET 10 SDK** (any 10.0.1xx feature band).

```bash
git clone https://github.com/cozmiccle/Vision-fx-.git && cd Vision-fx-
dotnet test Vision.slnx                           # core tests (Linux/macOS/Windows)
dotnet run --project src/Vision.App               # run for the current OS

build/linux/package.sh                            # → artifacts/linux/Vision-linux-x64.tar.gz
build/macos/make-app.sh                           # → artifacts/macos/Vision.app + .zip (runs on Linux too, unsigned)
dotnet publish src/Vision.App -c Release -r win-x64   # Windows (cross-compiles from Linux/macOS)
```

On Linux you also need GTK 3 (`libgtk-3-0`) for OpenCV and the usual X11/Wayland libraries for Avalonia.

### Repository layout

```
src/Vision.Core/       platform-neutral engine (net10.0): frame pipeline, RVM matting, backgrounds,
                       13 teleport styles, localisation, settings, outputs (MJPEG stream, v4l2loopback),
                       camera providers (OpenCV/V4L2, AVFoundation enumeration)
src/Vision.App/        Avalonia UI for all three OSes; Platform/Windows holds WinRT camera + Softcam
tests/Vision.Core.Tests
tools/Vision.Render/   vision-render: runs the pipeline offline (smoke test, stills, effect frames)
build/linux, build/macos   packaging scripts (tarball + installer; .app bundle)
macos/VisionCamera/    Swift CoreMediaIO Camera Extension scaffold (untested, needs Xcode + Developer ID)
installer/             Windows Inno Setup script
third_party/softcam/   Windows virtual camera
```

### How it works

```
Camera ──► FramePipeline ──────────────────────────────────────► outputs
(WinRT on Windows,  │                                              ├ Softcam (Windows)
 OpenCV/V4L2 on     ├ FrameComposer: rotate, mirror, fit 1280×720   ├ v4l2loopback (Linux)
 Linux, OpenCV/     └ BackgroundCompositor: RVM mask → background,  ├ MJPEG HTTP :8090 (all)
 AVFoundation on      teleport effect                               └ preview
 macOS)
```

### Regenerating the examples

```bash
dotnet run --project tools/Vision.Render -c Release -- smoke
dotnet run --project tools/Vision.Render -c Release -- still  --input me.png --background src/Vision.Core/Assets/Backgrounds/Sunset.jpg --out still.png
dotnet run --project tools/Vision.Render -c Release -- frames --input me.png --background src/Vision.Core/Assets/Backgrounds/Studio.jpg --out frames/ --fps 15
```

`frames` writes a PNG sequence per style. The GIFs were made from those with ffmpeg (`palettegen`/`paletteuse`, 400 px wide).

## Status of this preview

| | Built | Run here |
|---|---|---|
| Linux app, OBS stream, background replacement, all 13 effects | ✓ | ✓ (Xvfb, CPU, ~13 fps at 720p) |
| Linux v4l2loopback output | ✓ | ✗ (no kernel module in the build container) |
| Linux USB webcam capture | ✓ | ✗ (no camera in the build container) |
| macOS .app (arm64, unsigned) | ✓ | ✗ (never launched on a Mac) |
| macOS Camera Extension | scaffold only | ✗ |
| Windows app (Avalonia + Softcam + WinRT camera) | ✓ (cross-compiled) | ✗ |

Strings added in 3.0 (outputs, Linux/macOS help) are English only for now. The other 10 languages fall back to English for them.

## License

GNU GPL v3.0 (inherited: the Robust Video Matting model is GPL-3.0). See [LICENSE](LICENSE) and [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md). Original project by Adam Osmański.
