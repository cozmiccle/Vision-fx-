# Vision Camera (macOS Camera Extension): scaffold

**Untested.** Written without a Mac or a Developer ID. Treat it as a starting point, not a working target.

A CoreMediaIO Camera Extension that appears in every app as **Vision Camera**. It reads Vision's output from `http://127.0.0.1:8090/stream.mjpg` and republishes it at 1280×720, 30 fps. When Vision isn't running it shows a "Vision is not running" card.

```
Extension/   main.swift, VisionCameraProvider.swift (device/stream/provider sources),
             MjpegClient.swift (URLSession multipart parser), Info.plist, Extension.entitlements
Host/        VisionCameraInstallerApp.swift: tiny SwiftUI app with Install / Uninstall buttons
             (OSSystemExtensionRequest), Host.entitlements
```

## Xcode setup (≈15 minutes)

1. **New project → macOS → App** (SwiftUI). Name it `VisionCameraInstaller` and set the bundle id to `io.github.visionfx.Vision.Installer`. Replace the generated App file with `Host/VisionCameraInstallerApp.swift`.
2. **File → New → Target → macOS → Camera Extension.** Name it `VisionCamera` with bundle id **`io.github.visionfx.Vision.Camera`**, which must match `extensionIdentifier` in the host. Embed it in the host app. Replace the generated sources with the files in `Extension/`, then merge `Info.plist` and the entitlements.
3. On both targets, under **Signing & Capabilities**: use your team; add **App Groups** with `$(TeamIdentifierPrefix)io.github.visionfx.Vision`; and on the extension add **App Sandbox → Outgoing Connections (Client)** so it can reach `127.0.0.1:8090`. Also add **System Extension** to the host.
4. Build and archive with **Developer ID**, then notarise (see [docs/macos.md](../../docs/macos.md)).
5. Copy the host app to **/Applications**, run it, and click **Install**. Approve the extension in **System Settings → General → Login Items & Extensions → Camera Extensions**.
6. Start Vision. "Vision Camera" should appear in FaceTime, Zoom, etc., and Vision's output pill should show it.

During development, `systemextensionsctl developer on` (with SIP relaxed) lets you skip notarisation. `log stream --predicate 'subsystem == "io.github.visionfx.Vision.Camera"'` shows the extension's logs.

## Known gaps

- Frames are decoded with ImageIO (`CGImageSource`) and drawn into a BGRA `CVPixelBuffer`. That's fine at 720p30 but not free. A later version could pass IOSurfaces through the app group instead of using HTTP.
- No sink stream (apps can't push frames back), no format negotiation beyond 1280×720 BGRA.
- Could be folded into `Vision.app` itself later (the app would be the host), once the .NET app is signed by the same team.
