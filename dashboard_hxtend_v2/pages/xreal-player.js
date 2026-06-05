import WebRTCMonitor from "../components/WebRTCMonitor";

export default function XrealPlayerPage() {
  return (
    <div
      style={{
        width: "100vw",
        height: "100vh",
        margin: 0,
        background: "#000",
      }}
    >
      <WebRTCMonitor offerUrl="/api/xreal-web/offer" />
    </div>
  );
}