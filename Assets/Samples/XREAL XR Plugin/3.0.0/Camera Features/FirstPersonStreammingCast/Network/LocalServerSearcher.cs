using System;
using System.Collections;
using System.Collections.Generic;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using UnityEngine;

namespace Unity.XR.XREAL.Samples.NetWork
{
    public class LocalServerSearcher : SingletonMonoBehaviour<LocalServerSearcher>
    {
        public struct ServerInfoResult
        {
            public bool isSuccess;
            public IPEndPoint endPoint;
        }

        public delegate void OnGetSearchResult(ServerInfoResult result);

        private const string SEARCHSERVERIP = "FIND-SERVER";
        private const int BroadCastPort = 6001;
        private const float TimeoutWaittingTime = 3f;

        private UdpClient client;
        private Thread m_ReceiveThread;
        private readonly Queue<OnGetSearchResult> m_Tasks = new Queue<OnGetSearchResult>();
        private Coroutine m_TimeOutCoroutine;
        private volatile bool m_StopRequested;

        public LocalServerSearcher()
        {
            client = new UdpClient(new IPEndPoint(IPAddress.Any, 0));
            client.EnableBroadcast = true;
        }

        public void Search(OnGetSearchResult callback)
        {
            if (callback == null || m_StopRequested)
                return;

            lock (m_Tasks)
            {
                m_Tasks.Enqueue(callback);
            }

            if (m_ReceiveThread == null || !m_ReceiveThread.IsAlive)
            {
                m_StopRequested = false;
                m_ReceiveThread = new Thread(RecvThread)
                {
                    IsBackground = true,
                    Name = "XREAL Local Server Search"
                };
                m_ReceiveThread.Start();
            }

            RequestForServerIP();
            TryStopTimeOutCoroutine();
            m_TimeOutCoroutine = StartCoroutine(TimeOut());
        }

        private void TryStopTimeOutCoroutine()
        {
            if (m_TimeOutCoroutine == null)
                return;

            StopCoroutine(m_TimeOutCoroutine);
            m_TimeOutCoroutine = null;
        }

        private void RequestForServerIP()
        {
            if (client == null)
                return;

            byte[] buffer = Encoding.UTF8.GetBytes(SEARCHSERVERIP);
            foreach (IPEndPoint broadcastEndpoint in GetBroadcastEndpoints())
            {
                try
                {
                    client.Send(buffer, buffer.Length, broadcastEndpoint);
                    Debug.Log("[LocalServerSearcher] Buscando receptor XREAL en " + broadcastEndpoint.Address);
                }
                catch (Exception exception)
                {
                    Debug.LogWarning("[LocalServerSearcher] No se pudo enviar la búsqueda a " + broadcastEndpoint.Address + ": " + exception.Message);
                }
            }
        }

        private List<IPEndPoint> GetBroadcastEndpoints()
        {
            List<IPEndPoint> endpoints = new List<IPEndPoint>();
            HashSet<string> addresses = new HashSet<string>();
            addresses.Add(IPAddress.Broadcast.ToString());
            endpoints.Add(new IPEndPoint(IPAddress.Broadcast, BroadCastPort));

            NetworkInterface[] interfaces;
            try
            {
                interfaces = NetworkInterface.GetAllNetworkInterfaces();
            }
            catch (Exception exception)
            {
                Debug.LogWarning("[LocalServerSearcher] No se pudieron enumerar las interfaces de red: " + exception.Message);
                return endpoints;
            }

            foreach (NetworkInterface networkInterface in interfaces)
            {
                if (networkInterface == null || networkInterface.OperationalStatus != OperationalStatus.Up)
                    continue;

                IPInterfaceProperties properties;
                try
                {
                    properties = networkInterface.GetIPProperties();
                }
                catch
                {
                    continue;
                }

                foreach (UnicastIPAddressInformation unicast in properties.UnicastAddresses)
                {
                    if (unicast == null || unicast.Address.AddressFamily != AddressFamily.InterNetwork ||
                        IPAddress.IsLoopback(unicast.Address) || unicast.IPv4Mask == null)
                        continue;

                    byte[] ip = unicast.Address.GetAddressBytes();
                    byte[] mask = unicast.IPv4Mask.GetAddressBytes();
                    byte[] broadcast = new byte[4];
                    for (int i = 0; i < broadcast.Length; i++)
                        broadcast[i] = (byte)(ip[i] | (byte)~mask[i]);

                    string address = new IPAddress(broadcast).ToString();
                    if (addresses.Add(address))
                        endpoints.Add(new IPEndPoint(IPAddress.Parse(address), BroadCastPort));
                }
            }

            return endpoints;
        }

        private void RecvThread()
        {
            IPEndPoint remoteEndpoint = new IPEndPoint(IPAddress.Any, 0);
            while (!m_StopRequested && client != null)
            {
                try
                {
                    byte[] buffer = client.Receive(ref remoteEndpoint);
                    string data = Encoding.UTF8.GetString(buffer).Trim();
                    if (TryParseServerEndpoint(data, remoteEndpoint, out IPEndPoint serverEndpoint))
                    {
                        Debug.Log("[LocalServerSearcher] Receptor XREAL encontrado: " + serverEndpoint);
                        Response(serverEndpoint);
                    }
                }
                catch (SocketException)
                {
                    if (m_StopRequested)
                        break;
                }
                catch (ObjectDisposedException)
                {
                    break;
                }
                catch (Exception exception)
                {
                    if (!m_StopRequested)
                        Debug.LogWarning("[LocalServerSearcher] Error recibiendo la búsqueda: " + exception.Message);
                }
            }
        }

        private static bool TryParseServerEndpoint(string data, IPEndPoint remoteEndpoint, out IPEndPoint serverEndpoint)
        {
            serverEndpoint = null;
            if (string.IsNullOrWhiteSpace(data))
                return false;

            string[] parameters = data.Split(':');
            if (parameters.Length != 2 || !IPAddress.TryParse(parameters[0].Trim(), out IPAddress address) ||
                !int.TryParse(parameters[1].Trim(), out int port) || port <= 0 || port > 65535)
                return false;

            // The receiver normally advertises its address. If it advertises
            // loopback, the UDP sender is the reliable address to use.
            if (IPAddress.IsLoopback(address) && remoteEndpoint != null)
                address = remoteEndpoint.Address;

            serverEndpoint = new IPEndPoint(address, port);
            return true;
        }

        private IEnumerator TimeOut()
        {
            yield return new WaitForSecondsRealtime(TimeoutWaittingTime);

            bool hasPendingSearch;
            lock (m_Tasks)
            {
                hasPendingSearch = m_Tasks.Count > 0;
            }

            if (!hasPendingSearch)
                yield break;

            Debug.Log("[LocalServerSearcher] Tiempo de búsqueda agotado.");
            Response(null);
            m_TimeOutCoroutine = null;
        }

        private void Response(IPEndPoint endpoint)
        {
            XREALMainThreadDispather.Singleton.QueueOnMainThread(() =>
            {
                TryStopTimeOutCoroutine();

                OnGetSearchResult callback = null;
                lock (m_Tasks)
                {
                    if (m_Tasks.Count > 0)
                        callback = m_Tasks.Dequeue();
                }

                if (callback == null)
                    return;

                ServerInfoResult result = new ServerInfoResult
                {
                    endPoint = endpoint,
                    isSuccess = endpoint != null
                };

                try
                {
                    callback.Invoke(result);
                }
                catch (Exception exception)
                {
                    Debug.LogException(exception);
                }
            });
        }

        protected override void OnDestroy()
        {
            m_StopRequested = true;
            TryStopTimeOutCoroutine();

            if (client != null)
            {
                try
                {
                    client.Close();
                }
                catch
                {
                    // The socket may already be closed while Unity is unloading.
                }
                client = null;
            }

            lock (m_Tasks)
            {
                m_Tasks.Clear();
            }

            base.OnDestroy();
        }
    }
}
