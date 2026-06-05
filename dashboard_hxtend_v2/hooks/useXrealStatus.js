import { useEffect, useRef, useState } from "react";
import { io } from "socket.io-client";
import { Parameters } from "../api/Parameters";

export function useXrealStatus() {
  const socketRef = useRef(null);

  const [xrealStatus, setXrealStatus] = useState({
    connected: false,
    deviceName: "",
    battery: 0,
    connectedSeconds: 0,
    lastSeen: null,
  });

  const loadInitialStatus = async () => {
    try {
      const res = await fetch(`${Parameters.socketUrl || Parameters.url}/xreal/status`);
      const respjson = await res.json();

      if (respjson?.status === "ok" && respjson?.data) {
        const status = Array.isArray(respjson.data)
          ? respjson.data.find((device) => Number(device.status) === 1) || respjson.data[0] || null
          : respjson.data;

        if (!status) {
          setXrealStatus((current) => ({ ...current, connected: false }));
          return;
        }

        setXrealStatus({
          connected: !!status.connected || Number(status.status) === 1,
          deviceName: status.deviceName || status.name || "HXTEND Glasses",
          battery: status.battery ?? 0,
          connectedSeconds: status.connectedSeconds ?? 0,
          lastSeen: status.lastSeen || null,
        });
      }
    } catch (error) {
      console.log("Initial XREAL status error:", error);
    }
  };

  useEffect(() => {
    loadInitialStatus();

    socketRef.current = io(Parameters.socketUrl || Parameters.url, {
      transports: ["websocket"],
    });

    socketRef.current.on("connect", () => {
      console.log("Dashboard socket connected:", socketRef.current.id);
    });

    socketRef.current.on("xreal_status_changed", (payload) => {
      console.log("Realtime xreal update:", payload);

      if (payload?.status === "ok" && payload?.data) {
        const status = Array.isArray(payload.data)
          ? payload.data.find((device) => Number(device.status) === 1) || payload.data[0] || null
          : payload.data;

        if (!status) {
          setXrealStatus((current) => ({ ...current, connected: false }));
          return;
        }

        setXrealStatus({
          connected: !!status.connected || Number(status.status) === 1,
          deviceName: status.deviceName || status.name || "HXTEND Glasses",
          battery: status.battery ?? 0,
          connectedSeconds: status.connectedSeconds ?? 0,
          lastSeen: status.lastSeen || null,
        });
      }
    });

    socketRef.current.on("disconnect", () => {
      console.log("Dashboard socket disconnected");
    });

    return () => {
      if (socketRef.current) {
        socketRef.current.disconnect();
        socketRef.current = null;
      }
    };
  }, []);

  return { xrealStatus, setXrealStatus, reloadXrealStatus: loadInitialStatus };
}
