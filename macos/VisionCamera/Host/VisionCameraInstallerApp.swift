// Tiny host app whose only job is to install/uninstall the Vision Camera system extension.
// (macOS only activates system extensions from an app in /Applications that embeds them.)
//
// UNTESTED SCAFFOLD: see ../README.md.
import SwiftUI
import SystemExtensions

let extensionIdentifier = "io.github.visionfx.Vision.Camera"

@main
struct VisionCameraInstallerApp: App {
    @StateObject private var installer = Installer()

    var body: some Scene {
        WindowGroup {
            VStack(spacing: 14) {
                Text("Vision Camera").font(.title2).bold()
                Text("Adds “Vision Camera” to Zoom, Teams, FaceTime and browsers. Start Vision with "
                     + "“Stream for OBS / browser” on — the camera shows its video.")
                    .multilineTextAlignment(.center).frame(maxWidth: 360)
                HStack {
                    Button("Install") { installer.submit(activate: true) }.keyboardShortcut(.defaultAction)
                    Button("Uninstall") { installer.submit(activate: false) }
                }
                Text(installer.status).font(.footnote).foregroundStyle(.secondary)
            }
            .padding(24)
        }
    }
}

final class Installer: NSObject, ObservableObject, OSSystemExtensionRequestDelegate {
    @Published var status = ""

    func submit(activate: Bool) {
        let request = activate
            ? OSSystemExtensionRequest.activationRequest(forExtensionWithIdentifier: extensionIdentifier, queue: .main)
            : OSSystemExtensionRequest.deactivationRequest(forExtensionWithIdentifier: extensionIdentifier, queue: .main)
        request.delegate = self
        OSSystemExtensionManager.shared.submitRequest(request)
        status = activate ? "Installing…" : "Uninstalling…"
    }

    func request(_ request: OSSystemExtensionRequest,
                 actionForReplacingExtension existing: OSSystemExtensionProperties,
                 withExtension ext: OSSystemExtensionProperties) -> OSSystemExtensionRequest.ReplacementAction { .replace }

    func requestNeedsUserApproval(_ request: OSSystemExtensionRequest) {
        status = "Approve it in System Settings → General → Login Items & Extensions → Camera Extensions."
    }

    func request(_ request: OSSystemExtensionRequest, didFinishWithResult result: OSSystemExtensionRequest.Result) {
        status = result == .completed ? "Done." : "Done after a restart."
    }

    func request(_ request: OSSystemExtensionRequest, didFailWithError error: Error) {
        status = "Failed: \(error.localizedDescription)"
    }
}
