using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using UnityEngine;
using UnityEngine.UI;

namespace Hxtend.SpectatorView
{
    [DisallowMultipleComponent]
    public sealed class HxtendJpegCameraServer : MonoBehaviour
    {
        [SerializeField] private int port = 8090;
        [SerializeField] private string deviceNameContains = "Azure";
        [SerializeField] private int requestedWidth = 1280;
        [SerializeField] private int requestedHeight = 720;
        [SerializeField] private int requestedFps = 30;
        [SerializeField, Range(35, 95)] private int jpegQuality = 75;
        [SerializeField] private RawImage preview;

        private readonly object frameLock = new object();
        private WebCamTexture cameraTexture;
        private Texture2D readbackTexture;
        private byte[] latestFrame;
        private TcpListener server;
        private Thread serverThread;
        private volatile bool running;
        private float nextCaptureTime;

        private void OnEnable()
        {
            StartCamera();
            StartServer();
        }

        private void OnDisable()
        {
            StopServer();
            StopCamera();
        }

        private void Update()
        {
            if (cameraTexture == null || !cameraTexture.isPlaying || Time.unscaledTime < nextCaptureTime)
                return;

            nextCaptureTime = Time.unscaledTime + 1f / Mathf.Max(1, requestedFps);
            CaptureFrame();
        }

        private void StartCamera()
        {
            string deviceName = null;
            WebCamDevice[] devices = WebCamTexture.devices;

            for (int i = 0; i < devices.Length; i++)
            {
                if (devices[i].name.IndexOf(deviceNameContains, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    deviceName = devices[i].name;
                    break;
                }
            }

            if (string.IsNullOrEmpty(deviceName) && devices.Length > 0)
                deviceName = devices[0].name;

            cameraTexture = string.IsNullOrEmpty(deviceName)
                ? new WebCamTexture(requestedWidth, requestedHeight, requestedFps)
                : new WebCamTexture(deviceName, requestedWidth, requestedHeight, requestedFps);

            cameraTexture.Play();

            if (preview != null)
                preview.texture = cameraTexture;
        }

        private void StopCamera()
        {
            if (cameraTexture != null)
            {
                if (cameraTexture.isPlaying)
                    cameraTexture.Stop();

                Destroy(cameraTexture);
                cameraTexture = null;
            }

            if (readbackTexture != null)
            {
                Destroy(readbackTexture);
                readbackTexture = null;
            }
        }

        private void CaptureFrame()
        {
            if (cameraTexture.width <= 16 || cameraTexture.height <= 16)
                return;

            if (readbackTexture == null || readbackTexture.width != cameraTexture.width || readbackTexture.height != cameraTexture.height)
                readbackTexture = new Texture2D(cameraTexture.width, cameraTexture.height, TextureFormat.RGB24, false);

            readbackTexture.SetPixels32(cameraTexture.GetPixels32());
            readbackTexture.Apply(false);
            byte[] encoded = readbackTexture.EncodeToJPG(jpegQuality);

            lock (frameLock)
            {
                latestFrame = encoded;
            }
        }

        private void StartServer()
        {
            running = true;
            server = new TcpListener(IPAddress.Any, port);
            server.Start();
            serverThread = new Thread(ServerLoop);
            serverThread.IsBackground = true;
            serverThread.Start();
        }

        private void StopServer()
        {
            running = false;

            if (server != null)
            {
                server.Stop();
                server = null;
            }

            if (serverThread != null)
            {
                serverThread.Join(100);
                serverThread = null;
            }
        }

        private void ServerLoop()
        {
            while (running)
            {
                try
                {
                    TcpClient client = server.AcceptTcpClient();
                    ThreadPool.QueueUserWorkItem(ServeClient, client);
                }
                catch (SocketException)
                {
                    if (running)
                        Thread.Sleep(20);
                }
                catch (ObjectDisposedException)
                {
                    return;
                }
            }
        }

        private void ServeClient(object state)
        {
            using (TcpClient client = (TcpClient)state)
            using (NetworkStream stream = client.GetStream())
            using (StreamReader reader = new StreamReader(stream))
            {
                string request = reader.ReadLine();
                if (string.IsNullOrEmpty(request))
                    return;

                byte[] frame;
                lock (frameLock)
                {
                    frame = latestFrame;
                }

                if (frame == null || frame.Length == 0)
                {
                    WriteText(stream, "HTTP/1.1 503 Service Unavailable\r\nContent-Type: text/plain\r\nConnection: close\r\n\r\nNo camera frame yet.");
                    return;
                }

                string header =
                    "HTTP/1.1 200 OK\r\n" +
                    "Content-Type: image/jpeg\r\n" +
                    "Cache-Control: no-store\r\n" +
                    "Access-Control-Allow-Origin: *\r\n" +
                    "Content-Length: " + frame.Length + "\r\n" +
                    "Connection: close\r\n\r\n";

                WriteText(stream, header);
                stream.Write(frame, 0, frame.Length);
            }
        }

        private static void WriteText(Stream stream, string text)
        {
            byte[] bytes = System.Text.Encoding.ASCII.GetBytes(text);
            stream.Write(bytes, 0, bytes.Length);
        }
    }
}
