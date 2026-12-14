// Minimal Motion-JPEG (multipart/x-mixed-replace) client for Vision's local stream.
// Keeps only the newest decoded frame; reconnects every second while the app isn't running.
import CoreGraphics
import Foundation
import ImageIO

final class MjpegClient: NSObject, URLSessionDataDelegate {
    private let url: URL
    private var session: URLSession?
    private var task: URLSessionDataTask?
    private var buffer = Data()
    private let lock = NSLock()
    private var image: CGImage?
    private var lastFrameAt = Date.distantPast
    private var running = false

    init(url: URL) { self.url = url }

    /// Newest frame, or nil if none arrived in the last two seconds (app closed).
    var latestImage: CGImage? {
        lock.lock(); defer { lock.unlock() }
        return Date().timeIntervalSince(lastFrameAt) < 2 ? image : nil
    }

    func start() {
        guard !running else { return }
        running = true
        connect()
    }

    func stop() {
        running = false
        task?.cancel()
        session?.invalidateAndCancel()
        session = nil
    }

    private func connect() {
        guard running else { return }
        buffer.removeAll()
        let config = URLSessionConfiguration.ephemeral
        config.timeoutIntervalForRequest = 5
        config.requestCachePolicy = .reloadIgnoringLocalCacheData
        session = URLSession(configuration: config, delegate: self, delegateQueue: nil)
        task = session?.dataTask(with: url)
        task?.resume()
    }

    func urlSession(_ session: URLSession, dataTask: URLSessionDataTask, didReceive data: Data) {
        buffer.append(data)
        // Find complete JPEGs (FFD8 … FFD9) and keep the last one.
        while let start = buffer.range(of: Data([0xFF, 0xD8])),
              let end = buffer.range(of: Data([0xFF, 0xD9]), in: start.upperBound..<buffer.endIndex) {
            let jpeg = buffer.subdata(in: start.lowerBound..<end.upperBound)
            buffer.removeSubrange(buffer.startIndex..<end.upperBound)
            if let source = CGImageSourceCreateWithData(jpeg as CFData, nil),
               let decoded = CGImageSourceCreateImageAtIndex(source, 0, nil) {
                lock.lock()
                image = decoded
                lastFrameAt = Date()
                lock.unlock()
            }
        }
        if buffer.count > 8_000_000 { buffer.removeAll() } // never grow without bound
    }

    func urlSession(_ session: URLSession, task: URLSessionTask, didCompleteWithError error: Error?) {
        guard running else { return }
        DispatchQueue.global().asyncAfter(deadline: .now() + 1) { [weak self] in self?.connect() }
    }
}
