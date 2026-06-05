import { Box, Typography } from '@mui/material';
import { useEffect, useState } from 'react';
import io from 'socket.io-client';
import { Parameters } from '../../api/Parameters';

export default function Streaming() {
    const [socketx, setSocketx] = useState(null);
    const [peerClientx, setPeerClientx] = useState(null);
    const [message, setMessage] = useState("Preparing viewer...");

    const addVideoStream = (video, stream) => {
        if (!video || !stream) return;
        video.srcObject = stream;
        video.addEventListener("loadedmetadata", () => {
            video.play();
        });
    }

    useEffect(() => {
        const url = new URL(window.location.href);
        const port = url.searchParams.get('port');
        const peer_port = url.searchParams.get('peer_port');
        if (!port || !peer_port) {
            setMessage('Invalid URL, missing port or peer_port');
            return;
        }

        const host = Parameters.host;
        const socket = io(`http://${host}:${port}`, { transports: ['websocket'] });
        setSocketx(socket);
        setMessage("Waiting for stream...");
        
        const videoPlayer = document.getElementById('localVideo');
        socket.on('connect', () => {
            console.log('Connected as viewer');
        });

        import('peerjs').then(({ default: Peer }) => {
            const peerClient = new Peer({
                host,
                port: Number(peer_port),
                secure: false,
                key: 'peerjs',
            });
            setPeerClientx(peerClient);
            peerClient.on('open', (viewerId) => {
                console.log('Viewer ID:', viewerId);
                socket.emit('join-as-viewer', viewerId);
            });
    
            peerClient.on('call', (call) => {
                console.log('answering call');
                call.answer();
                call.peerConnection.oniceconnectionstatechange = (event) => {
                    console.log('ICE connection state:', call.peerConnection.iceConnectionState);
                }
                console.log(call.peerConnection);
                call.peerConnection.ontrack = (event) => {
                    console.log('ontrack event', event.transceiver.setCodecPreferences);
                    event.transceiver.setCodecPreferences([{clockRate: 90000, mimeType: 'video/VP9', sdpFmtpLine: 'profile-id=0'}]);
                    addVideoStream(videoPlayer, event.streams[0]);
                    setMessage("");
                } 
                /*
                call.on('stream', (stream) => {
                    console.log('streaming', stream);
                    addVideoStream(videoPlayer, stream);
                }); */
            });
    
            peerClient.on("connection", (conn) => {
                conn.on('close', () => {
                    setTimeout(() => window.location.reload(), 1000);
                });
            });
        }).catch((error) => {
            console.error("PeerJS load error:", error);
            setMessage("Could not start viewer connection");
        });

        socket.on('disconnect', () => {
            // we dont really care about emitting this to the streamer tbh
            console.log('disconnected viewer');
        });

        socket.on('streamer-disconnected', (streamerId) => {
            console.log(streamerId, ' Streamer has ended stream');
            setTimeout(() => window.location.reload(), 2000);
        })

        socket.on('streamer-joined', (streamerId) => {
            console.log('A streamer just joined!', streamerId);
            setTimeout(() => window.location.reload(), 2000);
        });

        socket.on('viewer-count', (viewerCount) => {
            //viewerCountDisplay.innerHTML = viewerCount;
        });

        return () => {
            socket.disconnect();
            setSocketx(null);
            setPeerClientx((current) => {
                if (current) current.destroy();
                return null;
            });
        };
    }, []);

    return (
        <Box sx={{
            minHeight: "100vh",
            display: "flex",
            alignItems: "center",
            justifyContent: "center",
            background: "#020617",
            color: "#fff",
        }}>
            <video
                id="localVideo"
                autoPlay
                playsInline
                muted
                controls
                style={{ width: "100%", maxWidth: "100vw", maxHeight: "100vh" }}
            />
            {message ? (
                <Typography sx={{ position: "absolute", color: "#cbd5e1", fontWeight: 700 }}>
                    {message}
                </Typography>
            ) : null}
        </Box>
    )
}
