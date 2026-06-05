import { useEffect, useRef, useState } from "react";

export default function WebRTCMonitor({
  offerUrl = "/api/xreal-web/offer",
  className = "",
  style = {},
}) {
  const videoRef = useRef(null);
  const pcRef = useRef(null);
  const retryTimeoutRef = useRef(null);
  const mountedRef = useRef(true);

  const [status, setStatus] = useState("Connecting...");

  useEffect(() => {
    mountedRef.current = true;

    const clearRetry = () => {
      if (retryTimeoutRef.current) {
        clearTimeout(retryTimeoutRef.current);
        retryTimeoutRef.current = null;
      }
    };

    const cleanupPeer = () => {
      if (pcRef.current) {
        try {
          pcRef.current.ontrack = null;
          pcRef.current.onconnectionstatechange = null;
          pcRef.current.oniceconnectionstatechange = null;
          pcRef.current.close();
        } catch {}
        pcRef.current = null;
      }
    };

    const scheduleReconnect = () => {
      if (!mountedRef.current) return;
      clearRetry();
      retryTimeoutRef.current = setTimeout(() => {
        start();
      }, 1500);
    };

    const start = async () => {
      clearRetry();
      cleanupPeer();

      try {
        setStatus("Connecting...");

        const pc = new RTCPeerConnection({
          iceServers: [{ urls: ["stun:stun.l.google.com:19302"] }],
        });

        pcRef.current = pc;

        pc.ontrack = (event) => {
          if (!mountedRef.current) return;
          const stream = event.streams?.[0];
          if (videoRef.current && stream) {
            videoRef.current.srcObject = stream;
            setStatus("Streaming");
          }
        };

        pc.onconnectionstatechange = () => {
          if (!mountedRef.current || !pcRef.current) return;

          const state = pc.connectionState;
          setStatus(`State: ${state}`);

          if (
            state === "failed" ||
            state === "disconnected" ||
            state === "closed"
          ) {
            scheduleReconnect();
          }
        };

        pc.oniceconnectionstatechange = () => {
          if (!mountedRef.current || !pcRef.current) return;

          const state = pc.iceConnectionState;
          if (
            state === "failed" ||
            state === "disconnected" ||
            state === "closed"
          ) {
            scheduleReconnect();
          }
        };

        const offer = await pc.createOffer({
          offerToReceiveVideo: true,
          offerToReceiveAudio: false,
        });

        await pc.setLocalDescription(offer);

        const response = await fetch(offerUrl, {
          method: "POST",
          headers: {
            "Content-Type": "application/json",
          },
          body: JSON.stringify({
            sdp: pc.localDescription.sdp,
            type: pc.localDescription.type,
          }),
        });

        const answer = await response.json();

        if (!response.ok) {
          throw new Error(answer?.error || "WebRTC signaling failed");
        }

        await pc.setRemoteDescription(answer);
      } catch (error) {
        console.error("WebRTC monitor error:", error);
        if (mountedRef.current) {
          setStatus(`Error: ${error.message}`);
          scheduleReconnect();
        }
      }
    };

    start();

    return () => {
      mountedRef.current = false;
      clearRetry();
      cleanupPeer();
    };
  }, [offerUrl]);

  return (
    <div
      className={className}
      style={{
        position: "relative",
        width: "100%",
        height: "100%",
        background: "#000",
        overflow: "hidden",
        borderRadius: 12,
        ...style,
      }}
    >
      <video
        ref={videoRef}
        autoPlay
        playsInline
        muted
        style={{
          width: "100%",
          height: "100%",
          objectFit: "contain",
          background: "#000",
          display: "block",
        }}
      />

      <div
        style={{
          position: "absolute",
          top: 10,
          left: 10,
          padding: "6px 10px",
          fontSize: 12,
          color: "#fff",
          background: "rgba(0,0,0,0.45)",
          borderRadius: 8,
          zIndex: 2,
        }}
      >
        {status}
      </div>
    </div>
  );
}