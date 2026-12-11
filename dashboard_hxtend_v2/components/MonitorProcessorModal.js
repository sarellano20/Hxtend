import React from "react";
import Close from "@mui/icons-material/Close";
import {
  Box,
  Button,
  Chip,
  FormControl,
  InputLabel,
  MenuItem,
  Modal,
  Select,
  Stack,
  Typography,
  useMediaQuery,
} from "@mui/material";
import { ButtonModal } from "./ButtonModal";

const PROCESSOR_OPTIONS = [
  "Colonoscopy",
  "Endoscopy",
  "Fluoroscopy",
  "OFI",
  "Echoendoscopy",
];

export const MonitorProcessorModal = ({
  open,
  screenIndex,
  processorType,
  setProcessorType,
  feedUrl,
  onClose,
  onConfirm,
}) => {
  const isMobile = useMediaQuery("(max-width:600px)");
  const isTablet = useMediaQuery("(max-width:900px)");

  const style = {
    position: "absolute",
    top: "50%",
    left: "50%",
    transform: "translate(-50%, -50%)",
    width: {
      xs: "calc(100vw - 20px)",
      sm: "calc(100vw - 40px)",
      md: 820,
    },
    maxWidth: "820px",
    maxHeight: {
      xs: "90vh",
      sm: "88vh",
      md: "85vh",
    },
    overflowY: "auto",
    background: "#fff",
    borderRadius: {
      xs: "18px",
      sm: "20px",
    },
    boxShadow: 24,
    p: {
      xs: 2,
      sm: 3,
    },
    outline: "none",
  };

  return (
    <Modal open={open} onClose={onClose} keepMounted>
      <Box sx={style}>
        <Stack spacing={2}>
          <Stack
            direction="row"
            alignItems="center"
            justifyContent="space-between"
            sx={{ mb: 0.5 }}
          >
            <Box sx={{ width: 40 }} />

            <Typography
              component="h1"
              color="#000"
              variant="h5"
              fontWeight={700}
              sx={{
                textAlign: "center",
                fontSize: { xs: "1.1rem", sm: "1.35rem", md: "1.5rem" },
                px: 1,
              }}
            >
              Video Input Detected
            </Typography>

            <ButtonModal
              onClick={onClose}
              icon={() => <Close fontSize="small" />}
            />
          </Stack>

          <Stack spacing={2}>
            <Stack
              direction={{ xs: "column", sm: "row" }}
              justifyContent="space-between"
              alignItems={{ xs: "flex-start", sm: "center" }}
              spacing={1}
            >
              <Typography
                variant="h6"
                color="#111"
                sx={{
                  fontSize: { xs: "1rem", sm: "1.15rem", md: "1.25rem" },
                  fontWeight: 700,
                }}
              >
                New source detected
              </Typography>

              {screenIndex !== null && screenIndex !== undefined && (
                <Chip
                  label={`Monitor ${screenIndex + 1}`}
                  color="primary"
                  sx={{
                    fontWeight: 700,
                    alignSelf: { xs: "flex-start", sm: "center" },
                  }}
                />
              )}
            </Stack>

            <Typography
              variant="body2"
              color="text.secondary"
              sx={{
                fontSize: { xs: "0.92rem", sm: "0.95rem" },
                lineHeight: 1.7,
              }}
            >
              Select the processor type for this incoming live video.
            </Typography>

            <FormControl fullWidth size={isMobile ? "small" : "medium"}>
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

            <Box
              sx={{
                width: "100%",
                height: {
                  xs: 190,
                  sm: 260,
                  md: 320,
                },
                borderRadius: "14px",
                overflow: "hidden",
                background: "#000",
                display: "flex",
                alignItems: "center",
                justifyContent: "center",
                border: "1px solid #DDD",
              }}
            >
              {feedUrl ? (
                <img
                  src={feedUrl}
                  alt="Incoming live preview"
                  style={{
                    width: "100%",
                    height: "100%",
                    objectFit: "contain",
                    display: "block",
                  }}
                />
              ) : (
                <Typography
                  color="#fff"
                  sx={{
                    px: 2,
                    textAlign: "center",
                    fontSize: { xs: "0.92rem", sm: "1rem" },
                  }}
                >
                  Waiting for video source...
                </Typography>
              )}
            </Box>

            <Button
              variant="contained"
              size={isMobile ? "medium" : "large"}
              onClick={onConfirm}
              disabled={!processorType}
              sx={{
                minHeight: { xs: 46, sm: 52 },
                borderRadius: "14px",
                fontWeight: 700,
                textTransform: "none",
                fontSize: { xs: "0.95rem", sm: "1rem" },
              }}
            >
              Confirm
            </Button>
          </Stack>
        </Stack>
      </Box>
    </Modal>
  );
};
