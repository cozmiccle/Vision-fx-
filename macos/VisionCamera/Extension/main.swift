// Entry point of the Vision Camera system extension (CoreMediaIO Camera Extension, macOS 12.3+).
import CoreMediaIO
import Foundation

let providerSource = VisionProviderSource(clientQueue: nil)
CMIOExtensionProvider.startService(provider: providerSource.provider)
CFRunLoopRun()
