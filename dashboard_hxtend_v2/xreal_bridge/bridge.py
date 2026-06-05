#!/usr/bin/env python3
import asyncio
import json
import os
import signal
import socket
import struct
import tempfile
import time
from pathlib import Path

from aiohttp import web
from aiortc import RTCPeerConnection, RTCSessionDescription
from aiortc.contrib.media import MediaBlackhole, MediaPlayer, MediaRelay


DISCOVERY_PORT = int(os.environ.get("XREAL_DISCOVERY_PORT", "6001"))
CONTROL_PORT = int(os.environ.get("XREAL_CONTROL_PORT", "8848"))
RTP_PORT = int(os.environ.get("XREAL_RTP_PORT", "5555"))
HTTP_PORT = int(os.environ.get("XREAL_BRIDGE_PORT", "8010"))
HTTP_HOST = os.environ.get("XREAL_BRIDGE_HOST", "0.0.0.0")

MSG_HEARTBEAT = 3
MSG_ENTER_ROOM = 4
MSG_EXIT_ROOM = 5
MSG_UPDATE_CAMERA = 6
MSG_SYNC = 7

STATE = {
    "started_at": time.time(),
    "last_discovery_at": 0.0,
    "last_control_at": 0.0,
    "last_rtp_hint_at": 0.0,
    "last_client": "",
    "control_clients": 0,
}

PCS = set()
RELAY = MediaRelay()
PLAYER = None
PLAYER_BLACKHOLE = None
SDP_PATH = Path(tempfile.gettempdir()) / "hxtend_xreal_rtp.sdp"


def local_ip_for(remote_ip="8.8.8.8"):
    probe = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
    try:
        probe.connect((remote_ip, 1))
        return probe.getsockname()[0]
    except OSError:
        return socket.gethostbyname(socket.gethostname())
    finally:
        probe.close()


def pack_message(msg_type, payload=b""):
    payload = payload or b""
    return struct.pack("<HH", 4 + len(payload), msg_type) + payload


def json_payload(data):
    return json.dumps(data, separators=(",", ":")).encode("utf-8")


def ensure_sdp_file():
    ip = local_ip_for()
    SDP_PATH.write_text(
        "\n".join(
            [
                "v=0",
                f"o=- 0 0 IN IP4 {ip}",
                "s=Hxtend XREAL POV",
                f"c=IN IP4 {ip}",
                "t=0 0",
                f"m=video {RTP_PORT} RTP/AVP 96",
                "a=rtpmap:96 H264/90000",
                "a=fmtp:96 packetization-mode=1;profile-level-id=42e01f",
                "a=recvonly",
                "",
            ]
        ),
        encoding="utf-8",
    )
    return SDP_PATH


def get_player_track():
    global PLAYER, PLAYER_BLACKHOLE

    if PLAYER is None:
        sdp_path = ensure_sdp_file()
        PLAYER = MediaPlayer(
            str(sdp_path),
            format="sdp",
            options={
                "protocol_whitelist": "file,udp,rtp",
                "fflags": "nobuffer",
                "flags": "low_delay",
                "analyzeduration": "0",
                "probesize": "32",
            },
        )
        if PLAYER.video is None:
            raise RuntimeError("XREAL RTP player did not expose a video track")

        PLAYER_BLACKHOLE = MediaBlackhole()
        PLAYER_BLACKHOLE.addTrack(PLAYER.video)

    return RELAY.subscribe(PLAYER.video, buffered=False)


class DiscoveryProtocol(asyncio.DatagramProtocol):
    def connection_made(self, transport):
        self.transport = transport
        print(f"[xreal-bridge] Discovery listening on UDP {DISCOVERY_PORT}")

    def datagram_received(self, data, addr):
        message = data.decode("utf-8", errors="ignore").strip()
        if message != "FIND-SERVER":
            return

        ip = local_ip_for(addr[0])
        response = f"{ip}:{CONTROL_PORT}".encode("utf-8")
        self.transport.sendto(response, addr)
        STATE["last_discovery_at"] = time.time()
        STATE["last_client"] = addr[0]
        print(f"[xreal-bridge] Discovery from {addr[0]} -> {response.decode()}")


async def handle_control_client(reader, writer):
    peer = writer.get_extra_info("peername")
    STATE["control_clients"] += 1
    STATE["last_control_at"] = time.time()
    if peer:
        STATE["last_client"] = peer[0]
    print(f"[xreal-bridge] Control connected: {peer}")

    try:
        while True:
            header = await reader.readexactly(4)
            length, msg_type = struct.unpack("<HH", header)
            payload = await reader.readexactly(max(0, length - 4)) if length > 4 else b""
            STATE["last_control_at"] = time.time()

            if msg_type == MSG_HEARTBEAT:
                writer.write(pack_message(MSG_HEARTBEAT))
            elif msg_type == MSG_ENTER_ROOM:
                writer.write(pack_message(MSG_ENTER_ROOM, json_payload({"result": True})))
            elif msg_type == MSG_EXIT_ROOM:
                writer.write(pack_message(MSG_EXIT_ROOM, json_payload({"Suc": True})))
            elif msg_type == MSG_UPDATE_CAMERA:
                writer.write(
                    pack_message(
                        MSG_UPDATE_CAMERA,
                        json_payload({"fov": {"left": 0, "right": 0, "top": 0, "bottom": 0}}),
                    )
                )
            elif msg_type == MSG_SYNC:
                msg_id = payload[:8] if len(payload) >= 8 else b"\x00" * 8
                writer.write(pack_message(MSG_SYNC, msg_id + json_payload({"success": True})))
            else:
                print(f"[xreal-bridge] Ignoring message type {msg_type}")

            await writer.drain()
    except asyncio.IncompleteReadError:
        pass
    except ConnectionResetError:
        pass
    finally:
        STATE["control_clients"] = max(0, STATE["control_clients"] - 1)
        writer.close()
        await writer.wait_closed()
        print(f"[xreal-bridge] Control disconnected: {peer}")


async def health(_request):
    now = time.time()
    return web.json_response(
        {
            "ok": True,
            "bridge": "hxtend-xreal",
            "local_ip": local_ip_for(),
            "discovery_port": DISCOVERY_PORT,
            "control_port": CONTROL_PORT,
            "rtp_port": RTP_PORT,
            "peer_connections": len(PCS),
            "control_clients": STATE["control_clients"],
            "last_client": STATE["last_client"],
            "seconds_since_discovery": None if not STATE["last_discovery_at"] else round(now - STATE["last_discovery_at"], 2),
            "seconds_since_control": None if not STATE["last_control_at"] else round(now - STATE["last_control_at"], 2),
            "uptime": round(now - STATE["started_at"], 2),
        },
        headers={"Cache-Control": "no-store"},
    )


async def offer(request):
    params = await request.json()
    if not params.get("sdp") or not params.get("type"):
        return web.json_response({"ok": False, "error": "Missing SDP offer"}, status=400)

    pc = RTCPeerConnection()
    PCS.add(pc)

    @pc.on("connectionstatechange")
    async def on_connectionstatechange():
        if pc.connectionState in ("failed", "closed", "disconnected"):
            await pc.close()
            PCS.discard(pc)

    try:
        pc.addTrack(get_player_track())
        await pc.setRemoteDescription(RTCSessionDescription(sdp=params["sdp"], type=params["type"]))
        answer = await pc.createAnswer()
        await pc.setLocalDescription(answer)
    except Exception as exc:
        await pc.close()
        PCS.discard(pc)
        return web.json_response({"ok": False, "error": str(exc)}, status=500)

    return web.json_response(
        {
            "type": pc.localDescription.type,
            "sdp": pc.localDescription.sdp,
        },
        headers={"Cache-Control": "no-store"},
    )


async def mjpeg(_request):
    return web.Response(
        status=503,
        text="MJPEG is not enabled. Use the WebRTC preview endpoint.",
        headers={"Cache-Control": "no-store"},
    )


async def start_bridge():
    loop = asyncio.get_running_loop()

    discovery_sock = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
    discovery_sock.setsockopt(socket.SOL_SOCKET, socket.SO_REUSEADDR, 1)
    discovery_sock.setsockopt(socket.SOL_SOCKET, socket.SO_BROADCAST, 1)
    discovery_sock.bind(("0.0.0.0", DISCOVERY_PORT))
    await loop.create_datagram_endpoint(DiscoveryProtocol, sock=discovery_sock)

    control_server = await asyncio.start_server(handle_control_client, "0.0.0.0", CONTROL_PORT)
    print(f"[xreal-bridge] Control listening on TCP {CONTROL_PORT}")

    app = web.Application()
    app.router.add_get("/health", health)
    app.router.add_post("/webrtc/offer", offer)
    app.router.add_get("/mjpeg", mjpeg)
    runner = web.AppRunner(app)
    await runner.setup()
    site = web.TCPSite(runner, HTTP_HOST, HTTP_PORT)
    await site.start()
    print(f"[xreal-bridge] HTTP listening on http://{HTTP_HOST}:{HTTP_PORT}")
    print(f"[xreal-bridge] RTP receiver ready on udp://0.0.0.0:{RTP_PORT}")

    stop_event = asyncio.Event()

    def request_stop():
        stop_event.set()

    for sig in (signal.SIGINT, signal.SIGTERM):
        try:
            loop.add_signal_handler(sig, request_stop)
        except NotImplementedError:
            pass

    async with control_server:
        await stop_event.wait()

    await runner.cleanup()
    control_server.close()
    await control_server.wait_closed()
    for pc in list(PCS):
        await pc.close()
    PCS.clear()


if __name__ == "__main__":
    try:
        asyncio.run(start_bridge())
    except KeyboardInterrupt:
        pass
