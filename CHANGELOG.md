# Changelog

## 3.0.0-preview.1 (cross-platform fork)

- **Linux and macOS** alongside Windows. The UI is rebuilt in **Avalonia** (one UI for all three; WPF removed).
- **Vision.Core**: the engine (pipeline, matting, backgrounds, 13 teleport styles, localisation, settings) no longer depends on Windows.
- **Outputs**
  - New **OBS / stream output** on every OS: `http://127.0.0.1:8090/` (page for a Browser source), `/stream.mjpg` and `/snapshot.jpg`. Loopback only.
  - **Linux virtual camera** through v4l2loopback ("Vision Camera").
  - **Windows** keeps Softcam.
  - **macOS virtual camera** for now goes through OBS; a Camera Extension scaffold is in `macos/VisionCamera`.
- **Cameras**
  - Linux: V4L2 through OpenCV (MJPG at 720p30).
  - macOS: AVFoundation (device names via the Objective-C runtime).
  - Windows: WinRT, as before.
- **GPU matting**: DirectML (Windows), CoreML (macOS), CUDA on Linux with the GPU ONNX Runtime package (the default Linux build is CPU), CPU fallback on all.
- **Backgrounds**: built-in Studio, Sunset and Night City.
- **Settings**: start at login on all three OSes; output toggles and stream port.
- **Packaging**
  - `build/linux/package.sh`: tarball with a per-user `install.sh`.
  - `build/macos/make-app.sh`: Vision.app (arm64, unsigned or Developer ID).
  - `installer/vision.iss` updated for Windows.
- **tools/Vision.Render**: runs the pipeline offline (smoke test, stills, effect frames). Used for the README examples.
- **Removed**
  - The Android phone sender, the Wi-Fi protocol and its firewall rules. Use a built-in or USB webcam.
  - The test sender.
- Strings added in this version are English only for now.

## 2.1.0

- **Support link** - "Buy me a coffee" button (buycoffee.to) in the desktop Settings, plus a Support section in the README.
- **Installer** - language selection on start; updating no longer stops when Teams, Zoom or a browser is using the virtual camera (the file is replaced after a restart instead).

## 2.0.0

### Computer (Windows)

- **Computer cameras as a source** - built-in laptop cameras and USB webcams can be used alongside the phone.
- **13 teleport effects** named after their inspirations: Instant Transmission, Karasu Bunshin, Ranger Teleport (6 beam colors), Kawarimi no Jutsu, Kamui, BAMF!, Hiraishin no Jutsu, Sling Ring, Shunshin no Jutsu, Apparition, Mjölnir, Speed Force and Jack Out.
- **New interface** - custom window frame, side rail with Background, Teleport, Help and Settings panels, floating image bar (rotate left/right, mirror, reset).
- **Settings** - default mirroring per source, start with Windows, start minimized, remember last background and source, GPU/CPU for background removal.
- **11 languages** with instant switching: Polish, English, French, German, Spanish, Portuguese, Italian, Czech, Turkish, Japanese, Simplified Chinese.
- **Connection feedback** - green/red source dot in the status bar; the virtual camera pill shows *Ready* or *In use* when Teams, Zoom or another app is using it.
- When a source disconnects, the preview and the virtual camera show a black image instead of a frozen frame.
- Installer available in 10 languages.

### Phone (Android)

- **Redesigned app** - full-height preview with a floating Connect/Disconnect button.
- **Settings panel** - resolution, quality, language, quick help; close it by swiping down.
- **11 languages**, same as on the computer, with instant switching.
- **Haptic feedback** for connecting, disconnecting and other actions.
- The camera is released after disconnecting.
- Language, resolution and quality are remembered.

> Updating from 0.1: install the new versions over the old ones; settings are kept.
