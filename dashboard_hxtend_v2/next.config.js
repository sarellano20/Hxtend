/** @type {import('next').NextConfig} */
const nextConfig = {
  reactStrictMode: false,
  distDir: process.env.NEXT_DIST_DIR || ".next-dev",
  async rewrites() {
    return [
      // The extension helps Unity's Android MediaPlayer select its MP4
      // demuxer while the API handler remains a normal Next API route.
      {
        source: "/api/hxtend/rtsp-relay.mp4",
        destination: "/api/hxtend/rtsp-relay",
      },
    ];
  },
}

module.exports = nextConfig
