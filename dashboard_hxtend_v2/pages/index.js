import * as React from "react";
import Head from "next/head";
import Image from "next/image";
import { useRouter } from "next/router";

import {
  Box,
  Card,
  CardContent,
  CssBaseline,
  Grid,
  Stack,
  ThemeProvider,
  Typography,
  createTheme,
} from "@mui/material";

const theme = createTheme({
  palette: {
    mode: "light",
    primary: {
      main: "#2563eb",
    },
    background: {
      default: "#eef4ff",
    },
  },
  typography: {
    fontFamily:
      'Inter, -apple-system, BlinkMacSystemFont, "Segoe UI", Roboto, sans-serif',
    h3: {
      fontWeight: 800,
      letterSpacing: "-0.02em",
    },
    h5: {
      fontWeight: 700,
      letterSpacing: "-0.01em",
    },
    body1: {
      color: "#64748b",
      lineHeight: 1.8,
    },
  },
  shape: {
    borderRadius: 24,
  },
});

export default function Index() {
  const route = useRouter();

  React.useEffect(() => {
    const timer = setTimeout(() => {
      const sessionId = localStorage.getItem("session.id");

      if (sessionId) {
        route.push("/dashboard");
      } else {
        route.push("/login");
      }
    }, 1600);

    return () => clearTimeout(timer);
  }, [route]);

  return (
    <ThemeProvider theme={theme}>
      <CssBaseline />

      <Head>
        <title>Hxtend</title>
        <link rel="icon" href="/favicon.ico" />
      </Head>

      <Box
        sx={{
          minHeight: "100vh",
          background:
            "radial-gradient(circle at top left, rgba(37,99,235,0.18), transparent 28%), radial-gradient(circle at bottom right, rgba(14,165,233,0.18), transparent 24%), linear-gradient(135deg, #eef4ff 0%, #f8fbff 45%, #edf3ff 100%)",
          display: "flex",
          alignItems: "center",
          justifyContent: "center",
          px: 2,
        }}
      >
        <Grid container justifyContent="center" alignItems="center">
          <Grid item xs={12} md={8} lg={6}>
            <Card
              elevation={0}
              sx={{
                position: "relative",
                overflow: "hidden",
                borderRadius: "32px",
                background: "rgba(255,255,255,0.78)",
                backdropFilter: "blur(18px)",
                border: "1px solid rgba(148,163,184,0.16)",
                boxShadow: "0 30px 70px rgba(15,23,42,0.12)",
              }}
            >
              <Box
                sx={{
                  position: "absolute",
                  inset: 0,
                  background:
                    "radial-gradient(circle at 20% 20%, rgba(37,99,235,0.10), transparent 20%), radial-gradient(circle at 80% 30%, rgba(14,165,233,0.10), transparent 18%), radial-gradient(circle at 50% 100%, rgba(37,99,235,0.08), transparent 25%)",
                  pointerEvents: "none",
                }}
              />

              <CardContent
                sx={{
                  position: "relative",
                  zIndex: 1,
                  px: { xs: 3, sm: 6 },
                  py: { xs: 6, sm: 8 },
                }}
              >
                <Stack spacing={4} alignItems="center" textAlign="center">
                  <Box
                    sx={{
                      width: 110,
                      height: 110,
                      borderRadius: "28px",
                      background:
                        "linear-gradient(135deg, rgba(37,99,235,0.16) 0%, rgba(15,23,42,0.10) 100%)",
                      display: "flex",
                      alignItems: "center",
                      justifyContent: "center",
                      border: "1px solid rgba(37,99,235,0.14)",
                      boxShadow: "0 16px 40px rgba(37,99,235,0.12)",
                    }}
                  >
                    <Image
                      src="/logo.svg"
                      alt="Hxtend Logo"
                      width={180}
                      height={50}
                      style={{ width: "78%", height: "auto" }}
                      priority
                    />
                  </Box>

                  <Stack spacing={1.5} alignItems="center">
                    <Typography
                      variant="h3"
                      sx={{
                        fontSize: { xs: "2rem", sm: "2.6rem" },
                        color: "#0f172a",
                        lineHeight: 1.1,
                      }}
                    >
                      HXTEND
                    </Typography>

                    <Typography
                      variant="h5"
                      sx={{
                        color: "#1e3a8a",
                        fontWeight: 700,
                        fontSize: { xs: "1.05rem", sm: "1.2rem" },
                      }}
                    >
                      Holographic Monitor Control System
                    </Typography>
                  </Stack>

                  <Typography
                    variant="body1"
                    sx={{
                      maxWidth: 640,
                      fontSize: { xs: "0.98rem", sm: "1.05rem" },
                    }}
                  >
                    Centralized platform designed for the management, supervision,
                    and control of holographic monitors in advanced visualization
                    environments.
                  </Typography>

                  <Stack
                    direction="row"
                    spacing={1.2}
                    alignItems="center"
                    justifyContent="center"
                    sx={{ pt: 1 }}
                  >
                    <Box
                      sx={{
                        width: 12,
                        height: 12,
                        borderRadius: "50%",
                        backgroundColor: "#2563eb",
                        animation: "pulse 1.2s infinite ease-in-out",
                      }}
                    />
                    <Typography
                      sx={{
                        fontSize: "0.98rem",
                        color: "#475569",
                        fontWeight: 600,
                      }}
                    >
                      Initializing access...
                    </Typography>
                  </Stack>
                </Stack>
              </CardContent>
            </Card>
          </Grid>
        </Grid>
      </Box>

      <style jsx global>{`
        @keyframes pulse {
          0% {
            transform: scale(0.9);
            opacity: 0.6;
          }
          50% {
            transform: scale(1.15);
            opacity: 1;
          }
          100% {
            transform: scale(0.9);
            opacity: 0.6;
          }
        }
      `}</style>
    </ThemeProvider>
  );
}