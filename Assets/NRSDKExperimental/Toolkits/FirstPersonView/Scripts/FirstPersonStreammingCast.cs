using NRKernal.NRExamples;

namespace NRKernal.Experimental.StreammingCast
{
    using NRKernal.Record;
    using System.Linq;
    using UnityEngine;
    using System;
    using NRKernal.Experimental.NetWork;
    using System.IO;
    using System.Collections;

#if UNITY_ANDROID && !UNITY_EDITOR
    using GalleryDataProvider = NativeGalleryDataProvider;
#else
    using GalleryDataProvider = MockGalleryDataProvider;
    using System.Text;
#endif

    /// <summary> A first person streamming cast. </summary>
    public class FirstPersonStreammingCast : MonoBehaviour
    {
        public delegate void OnResponse(bool result);

        /// <summary> The FPS configuration view. </summary>
        [SerializeField]
        private FPSConfigView m_FPSConfigView;

        public BlendMode m_BlendMode = BlendMode.Blend;
        public ResolutionLevel m_ResolutionLevel = ResolutionLevel.Middle;
        public LayerMask m_CullingMask = -1;
        public NRVideoCapture.AudioState m_AudioState = NRVideoCapture.AudioState.None;
        public bool useGreenBackGround = false;

        /// <summary> The net worker. </summary>
        private NetWorkBehaviour m_NetWorker;

        /// <summary> The video capture. </summary>
        private NRVideoCapture m_VideoCapture = null;
        public NRVideoCapture VideoCapture
        {
            get { return m_VideoCapture; }
        }

        private string m_ServerIP;

        /// <summary> Gets the full pathname of the rtp file. </summary>
        public string RTPPath
        {
            get { return string.Format(@"rtp://{0}:5555", m_ServerIP); }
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

        // IMPORTANTE: esto debe arrancar en false, si no Init() nunca corre
        private bool m_IsInitialized = false;

        private bool m_IsStreamLock = false;
        private bool m_IsStreamStarted = false;
        private bool m_IsRecordStarted = false;

        public enum ResolutionLevel
        {
            High,
            Middle,
            Low,
        }

        void Start()
        {
            Init();
            // ❌ YA NO HAY AUTO-START STREAM
            // StartCoroutine(AutoStartStream());
        }

        // =================== ONCLICK ===================

        // Asigna al botón "Stream" (OnClick)
        public void StartStreamOnClick()
        {
            OnStream((result) =>
            {
                if (result)
                    NRDebugger.Info("[FPStreammingCast] Stream toggled from OnClick (ok).");
                else
                    NRDebugger.Error("[FPStreammingCast] Stream toggle failed from OnClick.");
            });
        }

        // Asigna al botón "Record" (OnClick)
        public void StartRecordOnClick()
        {
            // Esto graba local si NO hay stream activo.
            // Si hay stream activo, grabará hacia RTP (stream) porque StartRecordingAsync usa m_IsStreamStarted.
            OnRecord((result) =>
            {
                if (result)
                    NRDebugger.Info("[FPStreammingCast] Record toggled from OnClick (ok).");
                else
                    NRDebugger.Error("[FPStreammingCast] Record toggle failed from OnClick.");
            });
        }

        /// <summary> Initializes this object. </summary>
        private void Init()
        {
            if (m_IsInitialized)
                return;

            if (m_FPSConfigView != null)
            {
                m_FPSConfigView.OnStreamBtnClicked += OnStream;
                m_FPSConfigView.OnRecordBtnClicked += OnRecord;
            }
            else
            {
                NRDebugger.Warning("[FPStreammingCast] FPSConfigView is not assigned (OnClick buttons will still work).");
            }

            m_IsInitialized = true;
        }

        // (Se deja por si luego quieres volver a usarlo, pero NO se llama)
        private IEnumerator AutoStartStream()
        {
            yield return new WaitForSeconds(1);
            OnStream((result) =>
            {
                if (result)
                    NRDebugger.Info("[FPStreammingCast] Stream started automatically.");
                else
                    NRDebugger.Error("[FPStreammingCast] Failed to start stream automatically.");
            });
        }

        private void OnRecord(OnResponse response)
        {
            if (!m_IsRecordStarted)
            {
                // Si NO hay stream, esto grabará a VideoSavePath (local).
                // Si hay stream, grabará a RTPPath (porque m_IsStreamStarted=true).
                CreateAndStart();
            }
            else
            {
                StopVideoCapture();
            }

            response?.Invoke(true);
            m_IsRecordStarted = !m_IsRecordStarted;
        }

        private void OnStream(OnResponse response)
        {
            if (m_IsStreamLock)
                return;

            m_IsStreamLock = true;

            if (m_NetWorker == null)
            {
                m_NetWorker = new NetWorkBehaviour();
                m_NetWorker.Listen();
            }

            if (!m_IsStreamStarted)
            {
                LocalServerSearcher.Instance.Search((result) =>
                {
                    NRDebugger.Info("[FPStreammingCast] Get the server result:{0} ip:{1}", result.isSuccess, result.endPoint?.Address);
                    if (result.isSuccess)
                    {
                        string ip = result.endPoint.Address.ToString();
                        m_NetWorker.CheckServerAvailable(ip, (isavailable) =>
                        {
                            NRDebugger.Info("[FPStreammingCast] Is the server {0} ok? {1}", ip, isavailable);
                            if (isavailable)
                            {
                                m_ServerIP = ip;
                                m_IsStreamStarted = true;

                                // Si ya estabas grabando local y ahora prendes stream,
                                // este CreateAndStart() empezará a capturar hacia RTP.
                                CreateAndStart();
                            }

                            response?.Invoke(isavailable);
                            m_IsStreamLock = false;
                        });
                    }
                    else
                    {
                        m_IsStreamLock = false;
                        response?.Invoke(false);
                        NRDebugger.Error("[FPStreammingCast] Can not find the server...");
                    }
                });
            }
            else
            {
                // Toggle OFF stream: detiene captura
                StopVideoCapture();
                m_IsStreamStarted = false;
                m_IsStreamLock = false;
                response?.Invoke(true);
            }
        }

        /// <summary> Converts this object to a server. </summary>
        private void CreateAndStart()
        {
            CreateVideoCapture(delegate ()
            {
                NRDebugger.Info("[FPStreammingCast] Start video capture.");
                StartCoroutine(StartVideoCapture());
            });
        }

        private Resolution GetResolutionByLevel(ResolutionLevel level)
        {
            var resolutions = NRVideoCapture.SupportedResolutions
                .OrderByDescending((res) => res.width * res.height);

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
            }
            return resolution;
        }

        #region video capture
        private void CreateVideoCapture(Action callback)
        {
            NRDebugger.Info("[FPStreammingCast] Created VideoCapture Instance!");
            if (m_VideoCapture != null)
            {
                callback?.Invoke();
                return;
            }

            NRVideoCapture.CreateAsync(false, delegate (NRVideoCapture videoCapture)
            {
                if (videoCapture != null)
                {
                    m_VideoCapture = videoCapture;
                    callback?.Invoke();
                }
                else
                {
                    NRDebugger.Error("[FPStreammingCast] Failed to create VideoCapture Instance!");
                }
            });
        }

        public IEnumerator StartVideoCapture()
        {
            Resolution cameraResolution = GetResolutionByLevel(m_ResolutionLevel);
            NRDebugger.Info("[FPStreammingCast] cameraResolution:" + cameraResolution);

            if (m_VideoCapture != null)
            {
                CameraParameters cameraParameters = new CameraParameters();
                cameraParameters.hologramOpacity = 1f;
                cameraParameters.frameRate = cameraResolution.refreshRate;
                cameraParameters.cameraResolutionWidth = cameraResolution.width;
                cameraParameters.cameraResolutionHeight = cameraResolution.height;
                cameraParameters.pixelFormat = CapturePixelFormat.BGRA32;
                cameraParameters.blendMode = m_BlendMode;
                cameraParameters.audioState = m_AudioState;

                // Send the audioState to server.
                if (m_NetWorker != null)
                {
                    LitJson.JsonData json = new LitJson.JsonData();
                    json["useAudio"] = (cameraParameters.audioState != NRVideoCapture.AudioState.None);
                    m_NetWorker.SendMsg(json, (response) =>
                    {
                        bool result;
                        if (bool.TryParse(response["success"].ToString(), out result) && result)
                        {
                            m_VideoCapture.StartVideoModeAsync(cameraParameters, OnStartedVideoCaptureMode, true);
                        }
                        else
                        {
                            NRDebugger.Error("[FPStreammingCast] Can not received response from server.");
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
                NRDebugger.Info("[FPStreammingCast]  VideoCapture object is null...");
            }

            yield return new WaitForEndOfFrame();
        }

        public void StopVideoCapture()
        {
            NRDebugger.Info("[FPStreammingCast] Stop Video Capture!");
            if (m_VideoCapture != null)
            {
                m_VideoCapture.StopRecordingAsync(OnStoppedRecordingVideo);
            }
        }

        void OnStartedVideoCaptureMode(NRVideoCapture.VideoCaptureResult result)
        {
            if (!result.success)
            {
                NRDebugger.Info("[FPStreammingCast] Started Video Capture Mode Faild!");
                return;
            }

            NRDebugger.Info("[FPStreammingCast] Started Video Capture Mode!");

            // Si m_IsStreamStarted => RTP; si no => archivo local
            string outputPath = m_IsStreamStarted ? RTPPath : VideoSavePath;

            m_VideoCapture.StartRecordingAsync(outputPath, OnStartedRecordingVideo);
            m_VideoCapture.GetContext().GetBehaviour().CaptureCamera.cullingMask = m_CullingMask.value;
            m_VideoCapture.GetContext().GetBehaviour().CaptureCamera.backgroundColor =
                useGreenBackGround ? Color.green : Color.black;
        }

        void OnStoppedVideoCaptureMode(NRVideoCapture.VideoCaptureResult result)
        {
            NRDebugger.Info("[FPStreammingCast] Stopped Video Capture Mode!");
            var encoder = m_VideoCapture.GetContext().GetEncoder() as VideoEncoder;
            string path = encoder.EncodeConfig.outPutPath;
            string filename = string.Format("Xreal_Shot_Video_{0}.mp4", NRTools.GetTimeStamp().ToString());
            StartCoroutine(DelayInsertVideoToGallery(path, filename, "Record"));
            m_VideoCapture = null;
        }

        void OnStartedRecordingVideo(NRVideoCapture.VideoCaptureResult result)
        {
            NRDebugger.Info("[FPStreammingCast] Started Recording Video!");
        }

        void OnStoppedRecordingVideo(NRVideoCapture.VideoCaptureResult result)
        {
            NRDebugger.Info("[FPStreammingCast] Stopped Recording Video!");
            m_VideoCapture.StopVideoModeAsync(OnStoppedVideoCaptureMode);

            if (m_NetWorker != null)
            {
                m_NetWorker.Close();
                m_NetWorker = null;
            }

            // Si paramos captura, también paramos “record” por consistencia
            m_IsRecordStarted = false;
        }

        private GalleryDataProvider galleryDataTool;

        IEnumerator DelayInsertVideoToGallery(string originFilePath, string displayName, string folderName)
        {
            yield return new WaitForSeconds(0.1f);
            InsertVideoToGallery(originFilePath, displayName, folderName);
        }

        public void InsertVideoToGallery(string originFilePath, string displayName, string folderName)
        {
            NRDebugger.Info("InsertVideoToGallery: {0}, {1} => {2}", displayName, originFilePath, folderName);
            if (galleryDataTool == null)
            {
                galleryDataTool = new GalleryDataProvider();
            }

            galleryDataTool.InsertVideo(originFilePath, displayName, folderName);
        }
        #endregion
    }
}
