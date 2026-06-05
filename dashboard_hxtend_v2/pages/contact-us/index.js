import * as React from "react";
import { ArrowBackIos, Call, EmailOutlined, LocationOnOutlined, PublicOutlined } from "@mui/icons-material";
import { createTheme, ThemeProvider } from "@mui/material/styles";
import {
  Box,
  Button,
  Card,
  CardContent,
  Chip,
  Container,
  CssBaseline,
  Divider,
  Grid,
  Link,
  Stack,
  Typography,
} from "@mui/material";
import { DashboardContainer } from "../../components/DashboardContainer";
import { useRouter } from "next/router";

const mdTheme = createTheme({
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
    h4: {
      fontWeight: 800,
      letterSpacing: "-0.02em",
    },
    h5: {
      fontWeight: 700,
      letterSpacing: "-0.01em",
    },
    h6: {
      fontWeight: 700,
    },
    body1: {
      color: "#64748b",
      lineHeight: 1.8,
    },
    body2: {
      color: "#64748b",
    },
  },
  shape: {
    borderRadius: 22,
  },
});

function InfoCard({ icon, title, children }) {
  return (
    <Card
      elevation={0}
      sx={{
        height: "100%",
        borderRadius: "28px",
        background: "rgba(255,255,255,0.78)",
        backdropFilter: "blur(18px)",
        border: "1px solid rgba(148,163,184,0.14)",
        boxShadow: "0 20px 50px rgba(15,23,42,0.06)",
      }}
    >
      <CardContent sx={{ p: 4 }}>
        <Stack spacing={2.2}>
          <Stack direction="row" spacing={1.4} alignItems="center">
            <Box
              sx={{
                width: 46,
                height: 46,
                borderRadius: "14px",
                background: "rgba(37,99,235,0.10)",
                color: "#2563eb",
                display: "flex",
                alignItems: "center",
                justifyContent: "center",
              }}
            >
              {icon}
            </Box>

            <Typography
              variant="h6"
              sx={{
                color: "#0f172a",
                fontWeight: 800,
              }}
            >
              {title}
            </Typography>
          </Stack>

          <Box>{children}</Box>
        </Stack>
      </CardContent>
    </Card>
  );
}

export default function ContactUs() {
  const router = useRouter();

  return (
    <ThemeProvider theme={mdTheme}>
      <CssBaseline />

      <Box sx={{ display: "flex" }}>
        <DashboardContainer />

        <Box
          component="main"
          sx={{
            flexGrow: 1,
            minHeight: "100vh",
            overflow: "auto",
            pt: "92px",
            px: "16px",
            pb: "16px",
            background:
              "radial-gradient(circle at top left, rgba(37,99,235,0.10), transparent 24%), radial-gradient(circle at bottom right, rgba(14,165,233,0.10), transparent 20%), linear-gradient(135deg, #eef4ff 0%, #f8fbff 45%, #edf3ff 100%)",
          }}
        >
          <Container maxWidth={false} sx={{ px: 0 }}>
            <Stack spacing={3}>
              <Card
                elevation={0}
                sx={{
                  borderRadius: "28px",
                  background:
                    "linear-gradient(135deg, rgba(37,99,235,0.96) 0%, rgba(29,78,216,0.92) 50%, rgba(15,23,42,0.96) 100%)",
                  color: "#fff",
                  border: "1px solid rgba(255,255,255,0.12)",
                  boxShadow: "0 30px 70px rgba(15,23,42,0.16)",
                  overflow: "hidden",
                  position: "relative",
                }}
              >
                <Box
                  sx={{
                    position: "absolute",
                    inset: 0,
                    background:
                      "radial-gradient(circle at 15% 25%, rgba(255,255,255,0.18), transparent 20%), radial-gradient(circle at 85% 30%, rgba(255,255,255,0.10), transparent 18%), radial-gradient(circle at 50% 100%, rgba(14,165,233,0.18), transparent 24%)",
                    pointerEvents: "none",
                  }}
                />

                <CardContent sx={{ p: { xs: 3, md: 4 }, position: "relative", zIndex: 1 }}>
                  <Stack spacing={2}>
                    <Button
                      variant="text"
                      onClick={() => {
                        router.push("/dashboard");
                      }}
                      startIcon={<ArrowBackIos />}
                      sx={{
                        alignSelf: "flex-start",
                        color: "#ffffff",
                        fontWeight: 700,
                        textTransform: "none",
                        px: 0,
                        "&:hover": {
                          background: "transparent",
                          opacity: 0.9,
                        },
                      }}
                    >
                      Back to dashboard
                    </Button>

                    <Stack
                      direction={{ xs: "column", md: "row" }}
                      spacing={3}
                      alignItems={{ xs: "flex-start", md: "center" }}
                      justifyContent="space-between"
                    >
                      <Stack spacing={1}>
                        <Typography
                          variant="h4"
                          sx={{
                            color: "#fff",
                            fontSize: { xs: "2rem", md: "2.4rem" },
                          }}
                        >
                          Contact Us
                        </Typography>

                        <Typography
                          variant="body1"
                          sx={{
                            color: "rgba(255,255,255,0.82)",
                            maxWidth: 760,
                          }}
                        >
                          Reach our team for technical support, developer assistance, media inquiries, and corporate contact information.
                        </Typography>
                      </Stack>

                      <Chip
                        label="Support Center"
                        sx={{
                          color: "#fff",
                          fontWeight: 700,
                          background: "rgba(255,255,255,0.12)",
                          border: "1px solid rgba(255,255,255,0.12)",
                          backdropFilter: "blur(10px)",
                        }}
                      />
                    </Stack>
                  </Stack>
                </CardContent>
              </Card>

              <Grid container spacing={3}>
                <Grid item xs={12}>
                  <Card
                    elevation={0}
                    sx={{
                      borderRadius: "28px",
                      background: "rgba(255,255,255,0.78)",
                      backdropFilter: "blur(18px)",
                      border: "1px solid rgba(148,163,184,0.14)",
                      boxShadow: "0 20px 50px rgba(15,23,42,0.06)",
                    }}
                  >
                    <CardContent sx={{ p: 4 }}>
                      <Stack spacing={2}>
                        <Typography
                          variant="h5"
                          sx={{
                            color: "#0f172a",
                            fontWeight: 800,
                          }}
                        >
                          Support Information
                        </Typography>

                        <Typography variant="body1">
                          If you need help, please visit our Help Center. There you’ll find answers to common questions related to platform access, device connections, monitor streaming, and system usage. If you cannot find the information you need, please contact the appropriate team below.
                        </Typography>
                      </Stack>
                    </CardContent>
                  </Card>
                </Grid>

                <Grid item xs={12} md={6}>
                  <InfoCard
                    icon={<EmailOutlined />}
                    title="Developer Support"
                  >
                    <Typography variant="body1" sx={{ mb: 1.4 }}>
                      If you are a developer or need assistance with our APIs and integrations, contact our technical support team.
                    </Typography>

                    <Link
                      href="mailto:support@mdconsgroup.com"
                      underline="hover"
                      sx={{
                        color: "#2563eb",
                        fontWeight: 700,
                        fontSize: "1rem",
                      }}
                    >
                      support@mdconsgroup.com
                    </Link>
                  </InfoCard>
                </Grid>

                <Grid item xs={12} md={6}>
                  <InfoCard
                    icon={<PublicOutlined />}
                    title="Media Relations"
                  >
                    <Typography variant="body1" sx={{ mb: 1.4 }}>
                      For press materials, media information, and communication-related requests, please contact our media relations team.
                    </Typography>

                    <Link
                      href="mailto:media@mdconsgroup.com"
                      underline="hover"
                      sx={{
                        color: "#2563eb",
                        fontWeight: 700,
                        fontSize: "1rem",
                      }}
                    >
                      media@mdconsgroup.com
                    </Link>
                  </InfoCard>
                </Grid>

                <Grid item xs={12} md={6}>
                  <InfoCard
                    icon={<LocationOnOutlined />}
                    title="Our Address"
                  >
                    <Typography variant="body1">
                      Mdconsgroup S.A.
                    </Typography>
                    <Typography variant="body1">
                      100 Business Center
                    </Typography>
                    <Typography variant="body1">
                      Piso 2, Oficina 201
                    </Typography>
                    <Typography variant="body1">
                      Guayaquil, 090505, Ecuador
                    </Typography>
                  </InfoCard>
                </Grid>

                <Grid item xs={12} md={6}>
                  <InfoCard
                    icon={<Call />}
                    title="Phone Contact"
                  >
                    <Typography variant="body1" sx={{ mb: 1.4 }}>
                      Contact our office directly for corporate support and general inquiries.
                    </Typography>

                    <Link
                      href="tel:+59342109270"
                      underline="hover"
                      sx={{
                        color: "#2563eb",
                        fontWeight: 700,
                        fontSize: "1rem",
                      }}
                    >
                      +593 4 2109270
                    </Link>
                  </InfoCard>
                </Grid>

                <Grid item xs={12}>
                  <Card
                    elevation={0}
                    sx={{
                      borderRadius: "28px",
                      background: "rgba(255,255,255,0.78)",
                      backdropFilter: "blur(18px)",
                      border: "1px solid rgba(148,163,184,0.14)",
                      boxShadow: "0 20px 50px rgba(15,23,42,0.06)",
                    }}
                  >
                    <CardContent sx={{ p: 4 }}>
                      <Stack spacing={2.2}>
                        <Typography
                          variant="h5"
                          sx={{
                            color: "#0f172a",
                            fontWeight: 800,
                          }}
                        >
                          Additional Guidance
                        </Typography>

                        <Divider />

                        <Typography variant="body1">
                          For faster assistance, please include clear details about your issue, the device involved, and any relevant system behavior when contacting support.
                        </Typography>

                        <Typography variant="body1">
                          Our team can assist with holographic monitor management, device connectivity, API-related questions, and organizational contact requests.
                        </Typography>
                      </Stack>
                    </CardContent>
                  </Card>
                </Grid>
              </Grid>
            </Stack>
          </Container>
        </Box>
      </Box>
    </ThemeProvider>
  );
}