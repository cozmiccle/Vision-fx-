# macOS notes

## The preview build (unsigned)

`build/macos/make-app.sh` produces `Vision.app` for Apple Silicon (`osx-arm64`). It runs on a Mac or, for an unsigned build, on Linux.

```
Vision.app/Contents/
  MacOS/       Vision (apphost), managed assemblies, libonnxruntime.dylib, libOpenCvSharpExtern.dylib, libAvaloniaNative…
  libs/        OpenCV's helper dylibs (the OpenCV build links them as @executable_path/../libs/…)
  Resources/   Assets/ (RVM model, backgrounds), Vision.icns
  Info.plist   io.github.visionfx.Vision, NSCameraUsageDescription, macOS 12.3+
```

Built on Linux, every Mach-O only has its existing ad-hoc signature. Gatekeeper will refuse the downloaded app until you clear the quarantine flag:

```bash
xattr -dr com.apple.quarantine Vision.app
# if macOS still says it is damaged, re-sign ad hoc on the Mac:
codesign --force --deep --sign - --entitlements build/macos/Vision.entitlements Vision.app
```

**Not yet tested on a Mac.** Things to check first:

1. `Vision.app/Contents/MacOS/Vision` started from Terminal prints no `DllNotFoundException`. Run `otool -L Contents/MacOS/libOpenCvSharpExtern.dylib` to check that the `@executable_path/../libs` paths resolve.
2. The camera prompt appears and the camera list shows real names. The names come from AVFoundation through the Objective-C runtime (`MacCameraProvider`).
3. Settings → GPU shows "GPU · CoreML". If CoreML fails on the RVM model, Vision drops to the CPU and says so.

## The OpenCV caveat

There is no official OpenCvSharp native runtime for macOS. The app uses the community package `OpenCvSharp4.runtime.osx_arm64` 4.8.1 with the 4.14 managed wrapper. I compared its exports with every P/Invoke in the wrapper. The only missing exports are 132 contrib functions (aruco, saliency, shape, barcode, …), which Vision never calls. Everything in core, imgproc, imgcodecs and videoio is present.

If this causes trouble, or you want an x64 build, build `OpenCvSharpExtern` from the OpenCvSharp repo against Homebrew OpenCV 4.x. Then drop the dylib into `Contents/MacOS/`.

## Signing and notarising with your Developer ID

On your Mac, with a **Developer ID Application** certificate in the keychain:

```bash
SIGN_IDENTITY="Developer ID Application: Your Name (TEAMID)" build/macos/make-app.sh
```

`make-app.sh` signs inside-out (every dylib, then the bundle) with hardened runtime (`--options runtime`) and `build/macos/Vision.entitlements`:

| Entitlement | Why |
|---|---|
| `cs.allow-jit`, `cs.allow-unsigned-executable-memory` | .NET JIT |
| `cs.disable-library-validation` | loads the third-party native dylibs (OpenCV, ONNX Runtime) |
| `device.camera` | camera access under hardened runtime |

Then notarise and staple:

```bash
xcrun notarytool store-credentials vision --apple-id you@example.com --team-id TEAMID   # once
ditto -c -k --keepParent artifacts/macos/Vision.app Vision.zip
xcrun notarytool submit Vision.zip --keychain-profile vision --wait
xcrun stapler staple artifacts/macos/Vision.app
```

## Virtual camera

macOS 13+ only accepts virtual cameras as **CoreMediaIO Camera Extensions**: system extensions that must be signed with a Developer ID, have an app group, and be installed by a host app in `/Applications`. That can't be built or tested without your account, so it isn't in this preview. Meanwhile:

- **Works now:** OBS → Browser source `http://127.0.0.1:8090/` → **Start Virtual Camera**. OBS ships its own signed camera extension.
- **Next step:** `macos/VisionCamera/` holds a Swift scaffold for a "Vision Camera" extension that plays Vision's MJPEG stream. It shows a placeholder card when Vision isn't running. See [its README](../macos/VisionCamera/README.md) for the Xcode setup. The Vision app already detects a device named "Vision Camera" and shows it in the output pill.

An alternative, once that works, is to replace the HTTP hop with a shared-memory IOSurface handed over through the app group. MJPEG over loopback was chosen first because it is one moving part and already exists for OBS.
