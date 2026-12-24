import AppKit
import os

/// Downloads album artwork and keeps the most recently used images in memory.
@MainActor
final class ArtworkLoader {
    /// A URL that just failed isn't tried again for this long, so being offline
    /// doesn't turn every revisit of a track into another request.
    static let retryDelay: TimeInterval = 60

    /// Gives up on a slow request after 10 s rather than the default minute.
    static let defaultSession: URLSession = {
        let configuration = URLSessionConfiguration.default
        configuration.timeoutIntervalForRequest = 10
        return URLSession(configuration: configuration)
    }()

    private let session: URLSession
    private let capacity: Int
    private var cache: [URL: NSImage] = [:]
    /// Cached URLs, least recently used first.
    private var recentURLs: [URL] = []
    private var recentFailures: [URL: Date] = [:]

    init(session: URLSession = ArtworkLoader.defaultSession, capacity: Int = 16) {
        self.session = session
        self.capacity = capacity
    }

    /// The image at `url`, or nil if it couldn't be downloaded or decoded.
    func image(for url: URL) async -> NSImage? {
        if let cached = cache[url] {
            markRecentlyUsed(url)
            return cached
        }
        if let failedAt = recentFailures[url], Date.now.timeIntervalSince(failedAt) < Self.retryDelay {
            return nil
        }
        do {
            let (data, response) = try await session.data(from: url)
            guard (response as? HTTPURLResponse)?.statusCode == 200, let image = NSImage(data: data) else {
                Logger.spotify.error("Artwork download failed: bad response for \(url.absoluteString, privacy: .public)")
                recordFailure(for: url)
                return nil
            }
            recentFailures[url] = nil
            insert(image, for: url)
            return image
        } catch {
            // A cancellation means a newer track took over, not that the URL is bad.
            if (error as? URLError)?.code != .cancelled {
                Logger.spotify.error("Artwork download failed: \(error.localizedDescription, privacy: .public)")
                recordFailure(for: url)
            }
            return nil
        }
    }

    private func recordFailure(for url: URL) {
        let now = Date.now
        recentFailures = recentFailures.filter { now.timeIntervalSince($0.value) < Self.retryDelay }
        recentFailures[url] = now
    }

    private func insert(_ image: NSImage, for url: URL) {
        cache[url] = image
        markRecentlyUsed(url)
        while recentURLs.count > capacity {
            cache[recentURLs.removeFirst()] = nil
        }
    }

    private func markRecentlyUsed(_ url: URL) {
        recentURLs.removeAll { $0 == url }
        recentURLs.append(url)
    }
}
