using System;
using System.Collections;
using System.IO;
using System.Linq;
using Unity.XR.XREAL.Samples.NetWork;
using UnityEngine;

namespace Unity.XR.XREAL.Samples
{
#if UNITY_ANDROID && !UNITY_EDITOR
    using GalleryDataProvider = NativeGalleryDataProvider;
#else
    using GalleryDataProvider = MockGalleryDataProvider;
#endif
    /// <summary> A first person streamming cast. </summary>
    public class FirstPersonStreammingCast : MonoBehaviour
    {
        public BlendMode m_BlendMode = BlendMode.Blend;
        public ResolutionLevel m_ResolutionLevel = ResolutionLevel.Middle;
        public LayerMask m_CullingMask = -1;
        public AudioState m_AudioState = AudioState.None;
        public bool useGreenBackGround = false;

        [Header("Automatic Stream")]
        [SerializeField]
        [Min(0f)]
        private float m_AutoStartDelay = 1f;
        [SerializeField]
        [Min(0.5f)]
        private float m_AutoStartRetryDelay = 2f;

        /// <summary> The net worker. </summary>
        private NetWorkBehaviour m_NetWorker;
        /// <summary> The video capture. </summary>
        private XREALVideoCapture m_VideoCapture = null;
        public XREALVideoCapture VideoCapture
        {
            get
            {
                return m_VideoCapture;
            }
        }

        private string m_ServerIP;
        /// <summary> Gets the full pathname of the rtp file. </summary>
        /// <value> The full pathname of the rtp file. </value>
        public string RTPPath
        {
            get
            {
                return string.Format(@"rtp://{0}:5555", m_ServerIP);
            }
        }

        public string VideoSavePath
        {
            get
            {
                string timeStamp = Time.time.ToString().Replace(".", "").Replace(":", "");
                string filename = string.Format("Xreal_Record_{0}.mp4", timeStamp);
                string filepath = Path.Combine(Application.persistentDataPath, filename);
                return filepath;
            }
        }

        private bool m_IsStreamLock = false;
        private bool m_IsStreamStarted = false;
        private bool m_IsStreamStarting = false;
        private Coroutine m_AutoStartCoroutine;
        private int m_StreamAttempt;

        private string m_VideoPath;
        private bool m_SavedLocal;
        private GalleryDataProvider galleryDataTool;
        public enum ResolutionLevel
        {
            High,
            Middle,
            Low,
        }

        private void Start()
        {
            BeginAutomaticStream();
        }

        private void OnEnable()
        {
            if (Application.isPlaying)
                BeginAutomaticStream();
        }

        private void BeginAutomaticStream()
        {
            if (!Application.isPlaying || m_AutoStartCoroutine != null || m_IsStreamStarted)
                return;

            m_AutoStartCoroutine = StartCoroutine(StartStreamAutomatically());
        }

        private IEnumerator StartStreamAutomatically()
        {
            if (m_AutoStartDelay > 0f)
                yield return new WaitForSecondsRealtime(m_AutoStartDelay);

            while (isActiveAndEnabled && !m_IsStreamStarted)
            {
                if (!m_IsStreamLock && !m_IsStreamStarting)
                    BeginStreamAttempt();

                float waitTime = 0f;
                while ((m_IsStreamLock || m_IsStreamStarting) && !m_IsStreamStarted && waitTime < 20f)
                {
                    waitTime += Time.unscaledDeltaTime;
                    yield return null;
                }

                if (!m_IsStreamStarted && (m_IsStreamLock || m_IsStreamStarting))
                    FailStreamAttempt(m_StreamAttempt, "La conexión automática excedió el tiempo de espera.");

                if (!m_IsStreamStarted && m_AutoStartRetryDelay > 0f)
                    yield return new WaitForSecondsRealtime(m_AutoStartRetryDelay);
            }

            m_AutoStartCoroutine = null;
        }

        private void BeginStreamAttempt()
        {
            if (m_IsStreamLock || m_IsStreamStarting || m_IsStreamStarted)
                return;

            int attempt = ++m_StreamAttempt;
            m_IsStreamLock = true;
            m_IsStreamStarting = false;
            CloseNetworkWorker();

            m_NetWorker = new NetWorkBehaviour();
            m_NetWorker.Listen();
            NetWorkBehaviour worker = m_NetWorker;

            LocalServerSearcher.CreateSingleton().Search((result) =>
            {
                if (!IsCurrentAttempt(attempt, worker))
                    return;

                if (!result.isSuccess || result.endPoint == null)
                {
                    FailStreamAttempt(attempt, "No se encontró el receptor XREAL en la red local.");
                    return;
                }

                string ip = result.endPoint.Address.ToString();
                int port = result.endPoint.Port;
                Debug.LogFormat("[FPStreammingCast] Receptor encontrado en {0}:{1}", ip, port);

                worker.CheckServerAvailable(ip, port, (isAvailable) =>
                {
                    if (!IsCurrentAttempt(attempt, worker))
                        return;

                    if (!isAvailable)
                    {
                        FailStreamAttempt(attempt, string.Format("El receptor XREAL no acepta conexiones en {0}:{1}.", ip, port));
                        return;
                    }

                    m_ServerIP = ip;
                    m_IsStreamLock = false;
                    m_IsStreamStarting = true;
                    CreateAndStart(attempt);
                });
            });
        }

        private bool IsCurrentAttempt(int attempt, NetWorkBehaviour worker)
        {
            return attempt == m_StreamAttempt && worker != null && ReferenceEquals(worker, m_NetWorker);
        }

        private void FailStreamAttempt(int attempt, string reason)
        {
            if (attempt != m_StreamAttempt)
                return;

            m_IsStreamLock = false;
            m_IsStreamStarting = false;
            m_IsStreamStarted = false;
            CloseNetworkWorker();
            Debug.LogWarning("[FPStreammingCast] " + reason);
        }

        private void CloseNetworkWorker()
        {
            if (m_NetWorker == null)
                return;

            try
            {
                m_NetWorker.Close();
            }
            catch (Exception exception)
            {
                Debug.LogWarning("[FPStreammingCast] Error cerrando la conexión: " + exception.Message);
            }

            m_NetWorker = null;
        }

        /// <summary> Converts this object to a server. </summary>
        private void CreateAndStart(int attempt)
        {
            CreateVideoCapture(delegate ()
            {
                if (attempt != m_StreamAttempt || !m_IsStreamStarting)
                    return;

                Debug.LogFormat("[FPStreammingCast] Start video capture.");
                StartCoroutine(StartVideoCapture(attempt));
            });
        }

        private Resolution GetResolutionByLevel(ResolutionLevel level)
        {
            var resolutions = XREALVideoCapture.SupportedResolutions.OrderByDescending((res) => res.width * res.height);
            Resolution resolution = new Resolution();
            switch (level)
            {
                case ResolutionLevel.High:
                    resolution = resolutions.ElementAt(0);
                    break;
                case ResolutionLevel.Middle:
                    resolution = resolutions.ElementAt(1);
                    break;
                case ResolutionLevel.Low:
                    resolution = resolutions.ElementAt(2);
                    break;
                default:
                    break;
            }
            return resolution;
        }

        #region video capture
        /// <summary> Creates video capture. </summary>
        /// <param name="callback"> The callback.</param>
        private void CreateVideoCapture(Action callback)
        {
            Debug.LogFormat("[FPStreammingCast] Created VideoCapture Instance!");
            if (m_VideoCapture != null)
            {
                callback?.Invoke();
                return;
            }

            XREALVideoCapture.CreateAsync(false, delegate (XREALVideoCapture videoCapture)
            {
                if (videoCapture != null)
                {
                    m_VideoCapture = videoCapture;

                    callback?.Invoke();
                }
                else
                {
                    FailStreamAttempt(m_StreamAttempt, "No se pudo crear la captura de vídeo XREAL.");
                }
            });
        }

        /// <summary> Starts video capture. </summary>
        private IEnumerator StartVideoCapture(int attempt)
        {
            if (attempt != m_StreamAttempt || !m_IsStreamStarting)
                yield break;

            Resolution cameraResolution = GetResolutionByLevel(m_ResolutionLevel);
            Debug.LogFormat("[FPStreammingCast] cameraResolution:" + cameraResolution);

            if (m_VideoCapture != null)
            {
                CameraParameters cameraParameters = new CameraParameters();
                cameraParameters.hologramOpacity = 1f;
                cameraParameters.frameRate = NativeConstants.RECORD_FPS_DEFAULT;
                cameraParameters.cameraResolutionWidth = cameraResolution.width;
                cameraParameters.cameraResolutionHeight = cameraResolution.height;
                cameraParameters.pixelFormat = CapturePixelFormat.BGRA32;
                cameraParameters.blendMode = m_BlendMode;
                cameraParameters.audioState = m_AudioState;

                // Send the audioState to server.
                if (m_NetWorker != null)
                {
                    NetWorkBehaviour worker = m_NetWorker;
                    LitJson.JsonData json = new LitJson.JsonData();
                    json["useAudio"] = (cameraParameters.audioState != AudioState.None);
                    worker.SendMsg(json, (response) =>
                    {
                        if (!IsCurrentAttempt(attempt, worker))
                            return;

                        bool result = false;
                        if (response != null && response.ContainsKey("success"))
                            bool.TryParse(response["success"].ToString(), out result);

                        if (result)
                        {
                            m_VideoCapture.StartVideoModeAsync(cameraParameters, OnStartedVideoCaptureMode, true);
                        }
                        else
                        {
                            FailStreamAttempt(attempt, "El receptor XREAL rechazó la configuración del stream.");
                        }
                    });
                }
                else
                {
                    m_VideoCapture.StartVideoModeAsync(cameraParameters, OnStartedVideoCaptureMode, true);
                }
            }
            else
            {
                FailStreamAttempt(attempt, "La captura de vídeo XREAL quedó vacía.");
            }
            yield return new WaitForEndOfFrame();
        }

        /// <summary> Stops video capture. </summary>
        private void StopVideoCapture()
        {
            Debug.LogFormat("[FPStreammingCast] Stop Video Capture!");
            if (m_VideoCapture != null)
                m_VideoCapture.StopRecordingAsync(OnStoppedRecordingVideo);
        }

        /// <summary> Executes the 'started video capture mode' action. </summary>
        /// <param name="result"> The result.</param>
        void OnStartedVideoCaptureMode(XREALVideoCapture.VideoCaptureResult result)
        {
            if (!result.success)
            {
                Debug.LogFormat("[FPStreammingCast] Started Video Capture Mode Faild!");
                FailStreamAttempt(m_StreamAttempt, "XREAL no pudo iniciar el modo de vídeo.");
                return;
            }

            Debug.LogFormat("[FPStreammingCast] Started Video Capture Mode!");
            m_VideoPath = RTPPath;
            m_SavedLocal = false;
            m_VideoCapture.StartRecordingAsync(m_VideoPath, OnStartedRecordingVideo);
            m_VideoCapture.GetContext().GetBehaviour().CaptureCamera.cullingMask = m_CullingMask.value;
            m_VideoCapture.GetContext().GetBehaviour().CaptureCamera.backgroundColor = useGreenBackGround ? Color.green : Color.black;
        }

        /// <summary> Executes the 'stopped video capture mode' action. </summary>
        /// <param name="result"> The result.</param>
        void OnStoppedVideoCaptureMode(XREALVideoCapture.VideoCaptureResult result)
        {
            Debug.LogFormat("[FPStreammingCast] Stopped Video Capture Mode!");
            m_VideoCapture = null;

            if (m_SavedLocal)
            {
                string filename = string.Format("Xreal_Shot_Video_{0}.mp4", DateTimeOffset.UtcNow.ToUnixTimeMilliseconds().ToString());
                StartCoroutine(DelayInsertVideoToGallery(m_VideoPath, filename, "Record"));
                m_SavedLocal = false;
            }
        }
        IEnumerator DelayInsertVideoToGallery(string originFilePath, string displayName, string folderName)
        {
            yield return new WaitForSeconds(0.1f);
            Debug.LogFormat("[FPStreammingCast] InsertVideoToGallery: {0}, {1} => {2}", displayName, originFilePath, folderName);
            if (galleryDataTool == null)
            {
                galleryDataTool = new GalleryDataProvider();
            }

            galleryDataTool.InsertVideo(originFilePath, displayName, folderName);
        }

        /// <summary> Executes the 'started recording video' action. </summary>
        /// <param name="result"> The result.</param>
        void OnStartedRecordingVideo(XREALVideoCapture.VideoCaptureResult result)
        {
            if (!result.success)
            {
                FailStreamAttempt(m_StreamAttempt, "XREAL no pudo iniciar el envío RTP.");
                return;
            }

            m_IsStreamStarting = false;
            m_IsStreamStarted = true;
            m_IsStreamLock = false;
            Debug.LogFormat("[FPStreammingCast] Stream automático iniciado: {0}", RTPPath);
        }

        /// <summary> Executes the 'stopped recording video' action. </summary>
        /// <param name="result"> The result.</param>
        void OnStoppedRecordingVideo(XREALVideoCapture.VideoCaptureResult result)
        {
            Debug.LogFormat("[FPStreammingCast] Stopped Recording Video!");
            if (m_VideoCapture != null)
                m_VideoCapture.StopVideoModeAsync(OnStoppedVideoCaptureMode);
            else
            {
                CloseNetworkWorker();
            }
        }

        private void OnDestroy()
        {
            ++m_StreamAttempt;
            m_AutoStartCoroutine = null;
            CloseNetworkWorker();

            if (m_VideoCapture != null)
            {
                try
                {
                    m_VideoCapture.StopRecordingAsync(OnStoppedRecordingVideo);
                }
                catch (Exception exception)
                {
                    Debug.LogWarning("[FPStreammingCast] Error deteniendo la captura: " + exception.Message);
                }
            }
        }
        #endregion
    }
}
