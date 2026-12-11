import Close from "@mui/icons-material/Close";
import {
  Box,
  Button,
  Chip,
  Divider,
  FormControl,
  Grid,
  InputLabel,
  MenuItem,
  Modal,
  Select,
  Stack,
  Typography
} from "@mui/material";
import { useEffect, useMemo, useRef, useState } from "react";
import toast from "react-hot-toast";
import { ButtonModal } from "./ButtonModal";
import { buildBrowserHttpUrl, getRealtimePort } from "../utils/network";

const STREAM_BASE_PORT = 8001;

const PROCESSOR_OPTIONS = [
  "Colonoscopy",
  "Endoscopy",
  "Fluoroscopy",
  "OFI",
  "Echoendoscopy"
];

const buildFeedUrl = (screenIndex) =>
  buildBrowserHttpUrl(STREAM_BASE_PORT + screenIndex, "/feed");

const withStreamRefreshToken = (url, token) => {
  return url || "";
};

const isScreenConnected = (mapping) =>
  !!mapping &&
  Number(mapping.device) !== -1 &&
  Number(mapping.waiting_reconnection) === 0;

export const ModalStreaming = () => {
  const style = {
    position: "absolute",
    top: "50%",
    left: "50%",
    transform: "translate(-50%, -50%)",
    width: 900,
    maxWidth: "95vw",
    maxHeight: "92vh",
    background: "#fff",
    borderRadius: "18px",
    boxShadow: 24,
    p: 3,
    overflow: "auto"
  };

  const [openModal, setOpenModal] = useState(false);
  const [pendingScreen, setPendingScreen] = useState(null);
  const [processorType, setProcessorType] = useState("");
  const [mappings, setMappings] = useState([]);
  const [activeScreen, setActiveScreen] = useState(null);
  const [activeFeedUrl, setActiveFeedUrl] = useState("");
  const [activeFeedLabel, setActiveFeedLabel] = useState("");
  const [processorsByScreen, setProcessorsByScreen] = useState({});
  const [previewKey, setPreviewKey] = useState(Date.now());
  const [liveKey, setLiveKey] = useState(Date.now());

  const prevConnectedRef = useRef([]);
  const initializedRef = useRef(false);

  const connectedScreens = useMemo(() => {
    return mappings
      .map((mapping, index) => ({
        ...mapping,
        screenIndex: index,
        connected: isScreenConnected(mapping)
      }))
      .filter((item) => item.connected);
  }, [mappings]);

  const pendingFeedUrl = useMemo(() => {
    if (pendingScreen === null || pendingScreen === undefined) return "";
    return buildFeedUrl(pendingScreen);
  }, [pendingScreen]);

  const fetchMappings = async () => {
    try {
      const response = await fetch(buildBrowserHttpUrl(getRealtimePort(), "/mappings"));
      if (!response.ok) {
        throw new Error(`Mappings request failed: ${response.status}`);
      }

      const data = await response.json();
      if (!Array.isArray(data)) {
        console.error("Mappings response is not an array:", data);
        return;
      }

      setMappings(data);

      const currentConnected = data.map((item) => isScreenConnected(item));
      const prevConnected = prevConnectedRef.current;

      if (!initializedRef.current) {
        initializedRef.current = true;
        prevConnectedRef.current = currentConnected;

        const firstUnconfiguredConnected = data.findIndex(
          (item, index) => isScreenConnected(item) && !processorsByScreen[index]
        );

        if (firstUnconfiguredConnected !== -1) {
          setPendingScreen(firstUnconfiguredConnected);
          setProcessorType("");
          setPreviewKey(Date.now());
          setOpenModal(true);

          toast.success(
            `Detected active video input on Monitor ${firstUnconfiguredConnected + 1}`,
            { duration: 4000, position: "top-right" }
          );
        }

        const firstConfiguredConnected = data.findIndex(
          (item, index) => isScreenConnected(item) && processorsByScreen[index]
        );

        if (firstConfiguredConnected !== -1) {
          const type = processorsByScreen[firstConfiguredConnected];
          setActiveScreen(firstConfiguredConnected);
          setActiveFeedUrl(buildFeedUrl(firstConfiguredConnected));
          setActiveFeedLabel(`Monitor ${firstConfiguredConnected + 1} • ${type}`);
          setLiveKey(Date.now());
        }

        return;
      }

      const justConnectedIndex = currentConnected.findIndex(
        (connected, index) => connected && !prevConnected[index]
      );

      const justDisconnectedIndex = currentConnected.findIndex(
        (connected, index) => !connected && prevConnected[index]
      );

      prevConnectedRef.current = currentConnected;

      if (justConnectedIndex !== -1 && !processorsByScreen[justConnectedIndex]) {
        setPendingScreen(justConnectedIndex);
        setProcessorType("");
        setPreviewKey(Date.now());
        setOpenModal(true);

        toast.success(
          `New video input detected on Monitor ${justConnectedIndex + 1}`,
          { duration: 4000, position: "top-right" }
        );
      }

      if (justDisconnectedIndex !== -1 && activeScreen === justDisconnectedIndex) {
        setActiveScreen(null);
        setActiveFeedUrl("");
        setActiveFeedLabel("");

        toast.error(`Monitor ${justDisconnectedIndex + 1} disconnected`, {
          duration: 4000,
          position: "top-right"
        });
      }

      if (activeScreen === null) {
        const nextConfigured = data.findIndex(
          (item, index) => isScreenConnected(item) && processorsByScreen[index]
        );

        if (nextConfigured !== -1) {
          const type = processorsByScreen[nextConfigured];
          setActiveScreen(nextConfigured);
          setActiveFeedUrl(buildFeedUrl(nextConfigured));
          setActiveFeedLabel(`Monitor ${nextConfigured + 1} • ${type}`);
          setLiveKey(Date.now());
        }
      }
    } catch (error) {
      console.error("Error fetching mappings:", error);
    }
  };

  useEffect(() => {
    fetchMappings();
    const interval = setInterval(fetchMappings, 2000);
    return () => clearInterval(interval);
  }, [activeScreen, processorsByScreen]);

  useEffect(() => {
    if (!pendingFeedUrl || !openModal) return undefined;
    const interval = setInterval(() => setPreviewKey(Date.now()), 5000);
    return () => clearInterval(interval);
  }, [openModal, pendingFeedUrl]);

  useEffect(() => {
    if (!activeFeedUrl) return undefined;
    const interval = setInterval(() => setLiveKey(Date.now()), 8000);
    return () => clearInterval(interval);
  }, [activeFeedUrl]);

  const handleCloseModal = () => {
    setOpenModal(false);
    setPendingScreen(null);
    setProcessorType("");
  };

  const handleConfirmProcessor = () => {
    if (pendingScreen === null || pendingScreen === undefined) {
      toast.error("No monitor detected", { duration: 3000, position: "top-right" });
      return;
    }

    if (!processorType) {
      toast.error("Please select a processor type", { duration: 3000, position: "top-right" });
      return;
    }

    const feedUrl = buildFeedUrl(pendingScreen);

    setProcessorsByScreen((prev) => ({
      ...prev,
      [pendingScreen]: processorType
    }));

    setActiveScreen(pendingScreen);
    setActiveFeedUrl(feedUrl);
    setActiveFeedLabel(`Monitor ${pendingScreen + 1} • ${processorType}`);
    setLiveKey(Date.now());

    toast.success(`${processorType} assigned to Monitor ${pendingScreen + 1}`, {
      duration: 3500,
      position: "top-right"
    });

    setOpenModal(false);
    setPendingScreen(null);
    setProcessorType("");
  };

  const handleShowScreen = (screenIndex) => {
    const processor = processorsByScreen[screenIndex] || "Live Feed";
    setActiveScreen(screenIndex);
    setActiveFeedUrl(buildFeedUrl(screenIndex));
    setActiveFeedLabel(`Monitor ${screenIndex + 1} • ${processor}`);
    setLiveKey(Date.now());
  };

  return (
    <>
      <Modal open={openModal} onClose={handleCloseModal} keepMounted>
        <Box sx={style}>
          <Grid container spacing={2}>
            <Grid item xs={3}></Grid>
            <Grid item xs={6} style={{ textAlign: "center" }}>
              <Typography component="h1" color="#000" variant="h5" fontWeight={700}>
                Video Input Detected
              </Typography>
            </Grid>
            <Grid item xs={3} style={{ textAlign: "right" }}>
              <ButtonModal onClick={handleCloseModal} icon={() => <Close fontSize="small" />} />
            </Grid>

            <Grid item xs={12}>
              <Stack spacing={2}>
                <Box
                  sx={{
                    border: "1px solid #E5E7EB",
                    borderRadius: "14px",
                    p: 2,
                    background: "#FAFAFA"
                  }}
                >
                  <Stack direction="row" justifyContent="space-between" alignItems="center">
                    <Typography variant="h6" color="#111">
                      Incoming source detected
                    </Typography>
                    {pendingScreen !== null && (
                      <Chip label={`Monitor ${pendingScreen + 1}`} color="primary" />
                    )}
                  </Stack>

                  <Typography variant="body2" color="text.secondary" sx={{ mt: 1 }}>
                    Select the processor type for this live input.
                  </Typography>

                  <Divider sx={{ my: 2 }} />

                  <Stack spacing={2}>
                    <FormControl fullWidth>
                      <InputLabel id="processor-type-label">Processor Type</InputLabel>
                      <Select
                        labelId="processor-type-label"
                        value={processorType}
                        label="Processor Type"
                        onChange={(e) => setProcessorType(e.target.value)}
                      >
                        {PROCESSOR_OPTIONS.map((option) => (
                          <MenuItem key={option} value={option}>
                            {option}
                          </MenuItem>
                        ))}
                      </Select>
                    </FormControl>

                    <Box>
                      <Typography variant="subtitle2" color="text.secondary" sx={{ mb: 1 }}>
                        Feed URL
                      </Typography>
                      <Box
                        sx={{
                          p: 1.5,
                          borderRadius: "10px",
                          border: "1px solid #E5E7EB",
                          background: "#fff",
                          wordBreak: "break-all",
                          fontSize: "0.92rem"
                        }}
                      >
                        {pendingFeedUrl || "No feed detected"}
                      </Box>
                    </Box>

                    <Box
                      sx={{
                        width: "100%",
                        height: 360,
                        borderRadius: "14px",
                        overflow: "hidden",
                        background: "#000",
                        display: "flex",
                        alignItems: "center",
                        justifyContent: "center",
                        border: "1px solid #DDD"
                      }}
                    >
                      {pendingFeedUrl ? (
                        <img
                          key={previewKey}
                          src={withStreamRefreshToken(pendingFeedUrl, previewKey)}
                          alt="Incoming live preview"
                          style={{
                            width: "100%",
                            height: "100%",
                            objectFit: "contain",
                            display: "block"
                          }}
                        />
                      ) : (
                        <Typography color="#fff">Waiting for video source...</Typography>
                      )}
                    </Box>

                    <Button variant="contained" size="large" onClick={handleConfirmProcessor}>
                      Confirm and Show Live Video
                    </Button>
                  </Stack>
                </Box>
              </Stack>
            </Grid>
          </Grid>
        </Box>
      </Modal>

      <Box
        sx={{
          width: "100%",
          mt: 2,
          borderRadius: "16px",
          overflow: "hidden",
          border: "1px solid #E5E7EB",
          background: "#0B0B0B",
          minHeight: 420
        }}
      >
        <Box
          sx={{
            px: 2,
            py: 1.5,
            borderBottom: "1px solid rgba(255,255,255,0.08)",
            background: "#111",
            display: "flex",
            alignItems: "center",
            justifyContent: "space-between",
            gap: 2,
            flexWrap: "wrap"
          }}
        >
          <Typography variant="h6" color="#fff" fontWeight={700}>
            Live Video
          </Typography>

          <Typography variant="body2" color="#D1D5DB">
            {activeFeedLabel || "No active feed selected"}
          </Typography>
        </Box>

        {connectedScreens.length > 0 && (
          <Stack direction="row" spacing={1} sx={{ p: 2, flexWrap: "wrap", background: "#111" }}>
            {connectedScreens.map((item) => (
              <Button
                key={item.screenIndex}
                variant={activeScreen === item.screenIndex ? "contained" : "outlined"}
                onClick={() => handleShowScreen(item.screenIndex)}
              >
                {`Monitor ${item.screenIndex + 1}`}
              </Button>
            ))}
          </Stack>
        )}

        <Box
          sx={{
            width: "100%",
            height: 520,
            display: "flex",
            alignItems: "center",
            justifyContent: "center",
            background: "#000"
          }}
        >
          {activeFeedUrl ? (
            <img
              key={liveKey}
              src={withStreamRefreshToken(activeFeedUrl, liveKey)}
              alt="Live video feed"
              style={{
                width: "100%",
                height: "100%",
                objectFit: "contain",
                display: "block"
              }}
            />
          ) : (
            <Stack spacing={1} alignItems="center">
              <Typography color="#fff" variant="h6">
                Waiting for live video...
              </Typography>
              <Typography color="#9CA3AF" variant="body2">
                The feed will appear here automatically when a source is detected.
              </Typography>
            </Stack>
          )}
        </Box>
      </Box>
    </>
  );
};
