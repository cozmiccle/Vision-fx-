// Vision Camera — publishes the video that the Vision app serves on http://127.0.0.1:8090/stream.mjpg
// as a system-wide webcam that Zoom, Teams, FaceTime, Meet in Safari/Chrome... can select.
//
// Design: the Vision app (.NET) already encodes every finished frame as JPEG for its OBS/browser stream.
// This extension is just another client of that stream, so the app needs no CoreMediaIO code at all.
// When the app isn't running, the camera shows a dark "Vision is not running" frame.
//
// UNTESTED SCAFFOLD: written without a Mac; build it in Xcode with your team (see README.md).
import AppKit
import CoreMediaIO
import CoreVideo
import Foundation
import IOKit.audio
import os.log

let kWidth: Int32 = 1280
let kHeight: Int32 = 720
let kFrameRate = 30
let kStreamURL = URL(string: "http://127.0.0.1:8090/stream.mjpg")!
let log = Logger(subsystem: "io.github.visionfx.Vision.Camera", category: "extension")

// MARK: - Device

final class VisionDeviceSource: NSObject, CMIOExtensionDeviceSource {
    private(set) var device: CMIOExtensionDevice!
    private var streamSource: VisionStreamSource!
    private var streamingCounter = 0
    private var timer: DispatchSourceTimer?
    private let timerQueue = DispatchQueue(label: "vision.camera.timer", qos: .userInteractive)
    private var videoDescription: CMFormatDescription!
    private var bufferPool: CVPixelBufferPool!
    private var bufferAuxAttributes: NSDictionary!
    private let client = MjpegClient(url: kStreamURL)
    private var placeholder: CGImage?

    init(localizedName: String) {
        super.init()
        let deviceID = UUID(uuidString: "6A2B3C4D-5E6F-4A1B-9C8D-7E6F5A4B3C2D")!
        device = CMIOExtensionDevice(localizedName: localizedName, deviceID: deviceID, legacyDeviceID: nil, source: self)

        let dims = CMVideoDimensions(width: kWidth, height: kHeight)
        CMVideoFormatDescriptionCreate(allocator: kCFAllocatorDefault, codecType: kCVPixelFormatType_32BGRA,
                                       width: dims.width, height: dims.height, extensions: nil,
                                       formatDescriptionOut: &videoDescription)

        let attributes: NSDictionary = [
            kCVPixelBufferWidthKey: dims.width,
            kCVPixelBufferHeightKey: dims.height,
            kCVPixelBufferPixelFormatTypeKey: kCVPixelFormatType_32BGRA,
            kCVPixelBufferIOSurfacePropertiesKey: [:] as NSDictionary,
        ]
        CVPixelBufferPoolCreate(kCFAllocatorDefault, nil, attributes, &bufferPool)
        bufferAuxAttributes = [kCVPixelBufferPoolAllocationThresholdKey: 5]

        let format = CMIOExtensionStreamFormat(formatDescription: videoDescription,
                                               maxFrameDuration: CMTime(value: 1, timescale: Int32(kFrameRate)),
                                               minFrameDuration: CMTime(value: 1, timescale: Int32(kFrameRate)),
                                               validFrameDurations: nil)
        let streamID = UUID(uuidString: "7B3C4D5E-6F7A-4B2C-8D9E-0F1A2B3C4D5E")!
        streamSource = VisionStreamSource(localizedName: "Vision Camera.Video", streamID: streamID,
                                          streamFormat: format, device: device)
        do {
            try device.addStream(streamSource.stream)
        } catch {
            fatalError("Failed to add stream: \(error.localizedDescription)")
        }
        placeholder = Self.makePlaceholder()
    }

    var availableProperties: Set<CMIOExtensionProperty> { [.deviceTransportType, .deviceModel] }

    func deviceProperties(forProperties properties: Set<CMIOExtensionProperty>) throws -> CMIOExtensionDeviceProperties {
        let deviceProperties = CMIOExtensionDeviceProperties(dictionary: [:])
        if properties.contains(.deviceTransportType) { deviceProperties.transportType = kIOAudioDeviceTransportTypeVirtual }
        if properties.contains(.deviceModel) { deviceProperties.model = "Vision Camera" }
        return deviceProperties
    }

    func setDeviceProperties(_ deviceProperties: CMIOExtensionDeviceProperties) throws {}

    func startStreaming() {
        streamingCounter += 1
        guard timer == nil else { return }
        client.start()

        let timer = DispatchSource.makeTimerSource(flags: .strict, queue: timerQueue)
        timer.schedule(deadline: .now(), repeating: 1.0 / Double(kFrameRate), leeway: .milliseconds(2))
        timer.setEventHandler { [weak self] in self?.emitFrame() }
        timer.resume()
        self.timer = timer
    }

    func stopStreaming() {
        streamingCounter = max(0, streamingCounter - 1)
        guard streamingCounter == 0 else { return }
        timer?.cancel()
        timer = nil
        client.stop()
    }

    private func emitFrame() {
        var pixelBuffer: CVPixelBuffer?
        let err = CVPixelBufferPoolCreatePixelBufferWithAuxAttributes(kCFAllocatorDefault, bufferPool,
                                                                      bufferAuxAttributes, &pixelBuffer)
        guard err == kCVReturnSuccess, let buffer = pixelBuffer else { return }

        let image = client.latestImage ?? placeholder
        draw(image, into: buffer)

        var sampleBuffer: CMSampleBuffer?
        var timing = CMSampleTimingInfo()
        timing.presentationTimeStamp = CMClockGetTime(CMClockGetHostTimeClock())
        let status = CMSampleBufferCreateForImageBuffer(allocator: kCFAllocatorDefault, imageBuffer: buffer,
                                                        dataReady: true, makeDataReadyCallback: nil, refcon: nil,
                                                        formatDescription: videoDescription, sampleTiming: &timing,
                                                        sampleBufferOut: &sampleBuffer)
        guard status == noErr, let sample = sampleBuffer else { return }
        streamSource.stream.send(sample, discontinuity: [],
                                 hostTimeInNanoseconds: UInt64(timing.presentationTimeStamp.seconds * Double(NSEC_PER_SEC)))
    }

    private func draw(_ image: CGImage?, into buffer: CVPixelBuffer) {
        CVPixelBufferLockBaseAddress(buffer, [])
        defer { CVPixelBufferUnlockBaseAddress(buffer, []) }
        guard let context = CGContext(data: CVPixelBufferGetBaseAddress(buffer),
                                      width: Int(kWidth), height: Int(kHeight), bitsPerComponent: 8,
                                      bytesPerRow: CVPixelBufferGetBytesPerRow(buffer),
                                      space: CGColorSpaceCreateDeviceRGB(),
                                      bitmapInfo: CGImageAlphaInfo.noneSkipFirst.rawValue | CGBitmapInfo.byteOrder32Little.rawValue)
        else { return }
        context.setFillColor(CGColor(red: 0, green: 0, blue: 0, alpha: 1))
        context.fill(CGRect(x: 0, y: 0, width: Int(kWidth), height: Int(kHeight)))
        if let image { context.draw(image, in: CGRect(x: 0, y: 0, width: Int(kWidth), height: Int(kHeight))) }
    }

    private static func makePlaceholder() -> CGImage? {
        let size = NSSize(width: Int(kWidth), height: Int(kHeight))
        let image = NSImage(size: size)
        image.lockFocus()
        NSColor(calibratedRed: 0.07, green: 0.06, blue: 0.12, alpha: 1).setFill()
        NSRect(origin: .zero, size: size).fill()
        let text = "Vision is not running" as NSString
        let attributes: [NSAttributedString.Key: Any] = [
            .font: NSFont.systemFont(ofSize: 40, weight: .semibold),
            .foregroundColor: NSColor(calibratedWhite: 0.85, alpha: 1),
        ]
        let textSize = text.size(withAttributes: attributes)
        text.draw(at: NSPoint(x: (size.width - textSize.width) / 2, y: (size.height - textSize.height) / 2),
                  withAttributes: attributes)
        image.unlockFocus()
        return image.cgImage(forProposedRect: nil, context: nil, hints: nil)
    }
}

// MARK: - Stream

final class VisionStreamSource: NSObject, CMIOExtensionStreamSource {
    private(set) var stream: CMIOExtensionStream!
    let device: CMIOExtensionDevice
    private let streamFormat: CMIOExtensionStreamFormat

    init(localizedName: String, streamID: UUID, streamFormat: CMIOExtensionStreamFormat, device: CMIOExtensionDevice) {
        self.device = device
        self.streamFormat = streamFormat
        super.init()
        stream = CMIOExtensionStream(localizedName: localizedName, streamID: streamID, direction: .source,
                                     clockType: .hostTime, source: self)
    }

    var formats: [CMIOExtensionStreamFormat] { [streamFormat] }

    var activeFormatIndex: Int = 0

    var availableProperties: Set<CMIOExtensionProperty> { [.streamActiveFormatIndex, .streamFrameDuration] }

    func streamProperties(forProperties properties: Set<CMIOExtensionProperty>) throws -> CMIOExtensionStreamProperties {
        let streamProperties = CMIOExtensionStreamProperties(dictionary: [:])
        if properties.contains(.streamActiveFormatIndex) { streamProperties.activeFormatIndex = 0 }
        if properties.contains(.streamFrameDuration) {
            streamProperties.frameDuration = CMTime(value: 1, timescale: Int32(kFrameRate))
        }
        return streamProperties
    }

    func setStreamProperties(_ streamProperties: CMIOExtensionStreamProperties) throws {
        if let index = streamProperties.activeFormatIndex { activeFormatIndex = index }
    }

    func authorizedToStartStream(for client: CMIOExtensionClient) -> Bool { true }

    func startStream() throws {
        (device.source as? VisionDeviceSource)?.startStreaming()
    }

    func stopStream() throws {
        (device.source as? VisionDeviceSource)?.stopStreaming()
    }
}

// MARK: - Provider

final class VisionProviderSource: NSObject, CMIOExtensionProviderSource {
    private(set) var provider: CMIOExtensionProvider!
    private var deviceSource: VisionDeviceSource!

    init(clientQueue: DispatchQueue?) {
        super.init()
        provider = CMIOExtensionProvider(source: self, clientQueue: clientQueue)
        deviceSource = VisionDeviceSource(localizedName: "Vision Camera")
        do {
            try provider.addDevice(deviceSource.device)
        } catch {
            fatalError("Failed to add device: \(error.localizedDescription)")
        }
    }

    func connect(to client: CMIOExtensionClient) throws {}

    func disconnect(from client: CMIOExtensionClient) {}

    var availableProperties: Set<CMIOExtensionProperty> { [.providerManufacturer] }

    func providerProperties(forProperties properties: Set<CMIOExtensionProperty>) throws -> CMIOExtensionProviderProperties {
        let providerProperties = CMIOExtensionProviderProperties(dictionary: [:])
        if properties.contains(.providerManufacturer) { providerProperties.manufacturer = "Vision" }
        return providerProperties
    }

    func setProviderProperties(_ providerProperties: CMIOExtensionProviderProperties) throws {}
}
