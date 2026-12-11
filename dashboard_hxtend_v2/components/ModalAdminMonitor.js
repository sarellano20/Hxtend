import React, { useEffect, useState } from "react";
import Close from "@mui/icons-material/Close";
import {
  Box,
  Button,
  Grid,
  Modal,
  TextField,
  Typography,
  useMediaQuery,
} from "@mui/material";
import { Stack } from "@mui/system";
import { ButtonModal } from "./ButtonModal";
import toast, { Toaster } from "react-hot-toast";
import { Parameters } from "../api/Parameters";

export const ModalAdminMonitor = (data) => {
  const isMobile = useMediaQuery("(max-width:600px)");
  const isTablet = useMediaQuery("(max-width:900px)");

  const modalStyle = {
    position: "absolute",
    top: "50%",
    left: "50%",
    transform: "translate(-50%, -50%)",
    width: {
      xs: "calc(100vw - 20px)",
      sm: "calc(100vw - 40px)",
      md: 560,
    },
    maxWidth: "560px",
    maxHeight: {
      xs: "90vh",
      sm: "88vh",
      md: "80vh",
    },
    overflowY: "auto",
    background: "white",
    borderRadius: {
      xs: "18px",
      sm: "20px",
    },
    boxShadow: 24,
    p: {
      xs: 2,
      sm: 3,
      md: 4,
    },
    outline: "none",
  };

  const errorStyle = {
    ...modalStyle,
    maxWidth: "520px",
  };

  const [nameMonitor, setNameMonitor] = useState("");
  const [id, setId] = useState("");
  const [error, setError] = useState(false);

  const notifySuccess = (message) => toast.success(message);
  const notifyError = (message) => toast.error(message);

  const getMonitor = async () => {
    try {
      setError(false);
      const response = await fetch(
        `http://${Parameters.global}:3001/api/get-monitor?id=${data.id}`
      );
      const datafetch = await response.json();
      setNameMonitor(datafetch.name || "");
      setId(datafetch.id || "");
    } catch (err) {
      console.log(err);
      setError(true);
    }
  };

  const sendData = async () => {
    if (error) {
      notifyError(
        "You can't update monitor data, because u have a basic plan. Please upgrade to premium plan to use this feature."
      );
      return;
    }

    try {
      const response = await fetch(
        `http://${Parameters.global}:3001/api/update-monitor?id=${id}&name=${encodeURIComponent(
          nameMonitor
        )}`
      );
      const datafetch = await response.json();
      console.log(datafetch);
      notifySuccess("Add Success");
    } catch (err) {
      console.log(err);
      notifyError("Error updating monitor");
    }
  };

  useEffect(() => {
    if (data.openModal) {
      getMonitor();
    }
  }, [data.openModal]);

  return (
    <>
      <Toaster position="bottom-center" />

      <Modal
        open={data.openModal}
        onClose={data.handleCloseModal}
        aria-labelledby="modal-modal-title"
        aria-describedby="modal-modal-description"
        keepMounted
      >
        <Box sx={error ? errorStyle : modalStyle}>
          <Grid container spacing={2}>
            <Grid item xs={12}>
              <Stack
                direction="row"
                alignItems="center"
                justifyContent="space-between"
              >
                <Box sx={{ width: 40 }} />

                <Typography
                  component="h1"
                  color="#000"
                  variant="h6"
                  sx={{
                    textAlign: "center",
                    fontWeight: 700,
                    fontSize: { xs: "1.05rem", sm: "1.2rem" },
                    px: 1,
                    lineHeight: 1.3,
                  }}
                >
                  {error
                    ? "It looks like you've reached the screen limit for your plan."
                    : data.title}
                </Typography>

                <ButtonModal
                  onClick={data.handleCloseModal}
                  icon={() => <Close fontSize="small" />}
                />
              </Stack>
            </Grid>

            {error ? (
              <Grid item xs={12}>
                <Stack spacing={2} alignItems="center" sx={{ pt: 1 }}>
                  <Typography
                    sx={{
                      textAlign: "center",
                      color: "#555",
                      fontSize: { xs: "0.92rem", sm: "1rem" },
                      lineHeight: 1.7,
                    }}
                  >
                    Consider upgrading to a premium plan to add more screens.
                  </Typography>

                  <Button
                    variant="contained"
                    onClick={() => {
                      window.open("https://mdconsgroup.com/", "_blank");
                    }}
                    sx={{
                      minWidth: { xs: "100%", sm: 180 },
                      minHeight: 46,
                      borderRadius: "14px",
                      textTransform: "none",
                      fontWeight: 700,
                    }}
                  >
                    Upgrade
                  </Button>
                </Stack>
              </Grid>
            ) : (
              <Grid item xs={12}>
                <Stack spacing={3}>
                  <Stack spacing={2} sx={{ pt: 1 }}>
                    <TextField
                      id="outlined-basic"
                      label="Monitor Name"
                      value={nameMonitor}
                      variant="outlined"
                      fullWidth
                      size={isMobile ? "small" : "medium"}
                      onChange={(event) => {
                        setNameMonitor(event.target.value);
                      }}
                    />
                  </Stack>

                  <Button
                    variant="contained"
                    onClick={() => {
                      sendData();
                      data.handleCloseModal();
                    }}
                    sx={{
                      mt: { xs: 1, sm: 2 },
                      minHeight: { xs: 46, sm: 52 },
                      borderRadius: "14px",
                      textTransform: "none",
                      fontWeight: 700,
                      fontSize: { xs: "0.95rem", sm: "1rem" },
                    }}
                  >
                    Add
                  </Button>
                </Stack>
              </Grid>
            )}
          </Grid>
        </Box>
      </Modal>
    </>
  );
};
