import * as React from "react";
import ArrowBackIos from "@mui/icons-material/ArrowBackIos";
import DeleteOutline from "@mui/icons-material/DeleteOutline";
import Groups from "@mui/icons-material/Groups";
import PersonAddAltRounded from "@mui/icons-material/PersonAddAltRounded";
import RefreshRounded from "@mui/icons-material/RefreshRounded";
import { createTheme, ThemeProvider } from "@mui/material/styles";
import {
  Avatar,
  Box,
  Button,
  Card,
  CardContent,
  Chip,
  Container,
  CssBaseline,
  Dialog,
  DialogActions,
  DialogContent,
  DialogTitle,
  Divider,
  Grid,
  Stack,
  Typography,
} from "@mui/material";
import { useRouter } from "next/router";
import toast, { Toaster } from "react-hot-toast";
import { DashboardContainer } from "../../components/DashboardContainer";
import { syncHxtendDoctorProfile } from "../../utils/hxtendClientSync";

const HXTEND_PROFILES_URL = "/api/hxtend/profiles";
const USER_DASHBOARD_CONFIG_URL = "/api/user/dashboard-config";
const hxtendBlue = "#1f7ed6";

const mdTheme = createTheme({
  palette: {
    mode: "light",
    primary: {
      main: "#2563eb",
    },
    background: {
      default: "#f6f8fb",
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

const LAYOUT_LABELS = {
  "side-by-side": "Horizontal",
  stacked: "Vertical",
  "primary-left": "Principal izquierda",
  "primary-right": "Principal derecha",
  compact: "Compacto",
};

const LEGACY_PROFILE_EMAILS = new Set([
  "jm@jm.com",
  "sarellano@mdconsgroup.com",
]);

const LEGACY_PROFILE_NAMES = new Set([
  "juan manuel alcivar",
  "santiago arellano",
]);

function readLocalUsers() {
  if (typeof window === "undefined") return [];

  try {
    const users = JSON.parse(localStorage.getItem("users") || "[]");
    return Array.isArray(users) ? users : [];
  } catch (error) {
    console.log("readLocalUsers error:", error);
    return [];
  }
}

function getSessionUserId() {
  if (typeof window === "undefined") return "";
  return String(localStorage.getItem("session.id") || "");
}

function toLocalProfile(user) {
  const email = String(user.email || "").trim().toLowerCase();
  const name = String(user.name || user.full_name || "").replace(/^dr\.?\s+/i, "").trim();
  if (LEGACY_PROFILE_EMAILS.has(email) || LEGACY_PROFILE_NAMES.has(name.toLowerCase())) {
    return null;
  }

  return {
    id: String(user.id || user.email || "").trim(),
    name,
    email,
    role: user.role || "doctor",
    photo: user.photo || "",
    image_url: "",
    source: "local",
  };
}

function mergeProfiles(apiProfiles, localProfiles) {
  const byKey = new Map();

  [...localProfiles, ...apiProfiles].forEach((profile) => {
    const id = String(profile.id || "").trim();
    const email = String(profile.email || "").trim().toLowerCase();
    const name = String(profile.name || "").trim().toLowerCase();
    if (LEGACY_PROFILE_EMAILS.has(email) || LEGACY_PROFILE_NAMES.has(name)) return;

    const key = id || email;
    if (!key || !profile.name) return;

    const existing = byKey.get(key) || {};
    byKey.set(key, {
      ...existing,
      ...profile,
      id: id || existing.id || email,
      email: email || existing.email || "",
      photo: profile.photo || existing.photo || "",
      image_url: profile.image_url || existing.image_url || "",
    });
  });

  return Array.from(byKey.values()).sort((a, b) =>
    String(a.name || "").localeCompare(String(b.name || ""))
  );
}

async function fetchDashboardConfig(profileId) {
  if (!profileId) return null;

  try {
    const response = await fetch(
      `${USER_DASHBOARD_CONFIG_URL}?userId=${encodeURIComponent(profileId)}`,
      {
        cache: "no-store",
        headers: {
          "Cache-Control": "no-cache",
        },
      }
    );
    const data = await response.json();
    if (!response.ok || !data?.ok) return null;
    return data.config || null;
  } catch (error) {
    console.log("fetchDashboardConfig error:", error);
    return null;
  }
}

function getLayoutName(config) {
  const preset = config?.xrLayout?.preset || "side-by-side";
  return LAYOUT_LABELS[preset] || preset;
}

function getMonitorSizes(config) {
  const monitors = Array.isArray(config?.xrLayout?.monitors)
    ? config.xrLayout.monitors
    : [];

  if (!monitors.length) return "M1 43 in • M2 43 in";

  return monitors
    .map((monitor, index) => `M${index + 1} ${monitor.inches || 43} in`)
    .join(" • ");
}

export default function ProfilesPage() {
  const router = useRouter();

  const [profiles, setProfiles] = React.useState([]);
  const [configsByProfileId, setConfigsByProfileId] = React.useState({});
  const [loading, setLoading] = React.useState(true);
  const [profileToDelete, setProfileToDelete] = React.useState(null);
  const [currentProfileId, setCurrentProfileId] = React.useState("");

  const loadProfiles = React.useCallback(async () => {
    setLoading(true);

    try {
      const localProfiles = readLocalUsers().map(toLocalProfile).filter((item) => item && item.id && item.name);

      await Promise.all(
        localProfiles.map((profile) =>
          syncHxtendDoctorProfile(
            {
              id: profile.id,
              name: profile.name,
              email: profile.email,
              role: profile.role || "doctor",
              photo: profile.photo || "",
            },
            profile.photo || ""
          )
        )
      );

      const response = await fetch(HXTEND_PROFILES_URL, {
        cache: "no-store",
        headers: { "Cache-Control": "no-cache" },
      });
      const data = await response.json();

      if (!response.ok || !data?.ok) {
        throw new Error(data?.message || "Could not load profiles");
      }

      const apiProfiles = Array.isArray(data.profiles) ? data.profiles : [];
      const nextProfiles = mergeProfiles(apiProfiles, localProfiles);
      setProfiles(nextProfiles);

      const configPairs = await Promise.all(
        nextProfiles.map(async (profile) => [
          String(profile.id),
          await fetchDashboardConfig(profile.id),
        ])
      );

      setConfigsByProfileId(Object.fromEntries(configPairs));
    } catch (error) {
      console.log("loadProfiles error:", error);
      toast.error("Could not load profiles");
    } finally {
      setLoading(false);
    }
  }, []);

  React.useEffect(() => {
    setCurrentProfileId(getSessionUserId());
    loadProfiles();
  }, [loadProfiles]);

  const deleteProfile = async () => {
    if (!profileToDelete?.id) return;

    try {
      const response = await fetch(
        `${HXTEND_PROFILES_URL}?id=${encodeURIComponent(profileToDelete.id)}`,
        {
          method: "DELETE",
          headers: { "Cache-Control": "no-cache" },
        }
      );
      const data = await response.json();

      if (!response.ok || !data?.ok) {
        throw new Error(data?.message || "Could not delete profile");
      }

      const users = readLocalUsers();
      const filteredUsers = users.filter(
        (item) =>
          String(item.id) !== String(profileToDelete.id) &&
          String(item.email || "").toLowerCase() !==
            String(profileToDelete.email || "").toLowerCase()
      );
      localStorage.setItem("users", JSON.stringify(filteredUsers));

      toast.success("Profile deleted");
      setProfileToDelete(null);
      await loadProfiles();
    } catch (error) {
      console.log("deleteProfile error:", error);
      toast.error("Could not delete profile");
    }
  };

  return (
    <ThemeProvider theme={mdTheme}>
      <CssBaseline />
      <Toaster position="bottom-center" />

      <Box sx={{ display: "flex" }}>
        <DashboardContainer />

        <Box
          component="main"
          sx={{
            flexGrow: 1,
            minHeight: "100vh",
            overflow: "auto",
            pt: { xs: "88px", sm: "100px", md: "108px" },
            px: { xs: 1.25, sm: 2, md: 2.5 },
            pb: { xs: 2, md: 3 },
            background: "#f6f8fb",
          }}
        >
          <Container maxWidth={false} sx={{ px: 0 }}>
            <Stack spacing={{ xs: 2.5, md: 3 }}>
              <Card
                elevation={0}
                sx={{
                  borderRadius: { xs: "22px", md: "28px" },
                  background: hxtendBlue,
                  color: "#fff",
                  border: "1px solid rgba(255,255,255,0.12)",
                  boxShadow: "0 30px 70px rgba(15,23,42,0.16)",
                  overflow: "hidden",
                }}
              >
                <CardContent sx={{ p: { xs: 2.2, sm: 3, md: 4 } }}>
                  <Stack spacing={2}>
                    <Button
                      variant="text"
                      onClick={() => router.push("/dashboard")}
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
                            fontSize: { xs: "1.6rem", sm: "2rem", md: "2.4rem" },
                          }}
                        >
                          Profiles
                        </Typography>
                        <Typography
                          variant="body1"
                          sx={{
                            color: "rgba(255,255,255,0.84)",
                            maxWidth: 820,
                            fontSize: { xs: "0.92rem", sm: "1rem" },
                          }}
                        >
                          Registered doctors available for the HxtendXR profile selector.
                        </Typography>
                      </Stack>

                      <Stack direction={{ xs: "column", sm: "row" }} spacing={1.2}>
                        <Button
                          variant="contained"
                          startIcon={<PersonAddAltRounded />}
                          onClick={() => router.push("/auth/signup")}
                          sx={{
                            borderRadius: "14px",
                            textTransform: "none",
                            fontWeight: 800,
                            background: "#ffffff",
                            color: hxtendBlue,
                            boxShadow: "none",
                            "&:hover": {
                              background: "#f8fafc",
                              boxShadow: "none",
                            },
                          }}
                        >
                          Add doctor
                        </Button>

                        <Button
                          variant="outlined"
                          startIcon={<RefreshRounded />}
                          onClick={loadProfiles}
                          disabled={loading}
                          sx={{
                            borderRadius: "14px",
                            textTransform: "none",
                            fontWeight: 800,
                            color: "#ffffff",
                            borderColor: "rgba(255,255,255,0.44)",
                            "&:hover": {
                              borderColor: "#ffffff",
                              background: "rgba(255,255,255,0.08)",
                            },
                          }}
                        >
                          Refresh
                        </Button>
                      </Stack>
                    </Stack>
                  </Stack>
                </CardContent>
              </Card>

              <Grid container spacing={2.4}>
                {loading ? (
                  <Grid item xs={12}>
                    <Card
                      elevation={0}
                      sx={{
                        borderRadius: { xs: "20px", md: "24px" },
                        background: "#ffffff",
                        border: "1px solid rgba(148,163,184,0.14)",
                        boxShadow: "0 20px 50px rgba(15,23,42,0.06)",
                      }}
                    >
                      <CardContent sx={{ p: { xs: 2.2, sm: 3 } }}>
                        <Typography sx={{ color: "#64748b", fontWeight: 800 }}>
                          Loading profiles...
                        </Typography>
                      </CardContent>
                    </Card>
                  </Grid>
                ) : profiles.length === 0 ? (
                  <Grid item xs={12}>
                    <Card
                      elevation={0}
                      sx={{
                        borderRadius: { xs: "20px", md: "24px" },
                        background: "#ffffff",
                        border: "1px dashed rgba(100,116,139,0.28)",
                        boxShadow: "0 20px 50px rgba(15,23,42,0.06)",
                      }}
                    >
                      <CardContent sx={{ p: { xs: 2.2, sm: 3 } }}>
                        <Typography sx={{ color: "#64748b", fontWeight: 800 }}>
                          No doctor profiles registered yet.
                        </Typography>
                      </CardContent>
                    </Card>
                  </Grid>
                ) : (
                  profiles.map((profile) => {
                    const config = configsByProfileId[String(profile.id)] || null;
                    const isCurrent = String(profile.id) === currentProfileId;

                    return (
                      <Grid item xs={12} md={6} xl={4} key={profile.id}>
                        <Card
                          elevation={0}
                          sx={{
                            height: "100%",
                            borderRadius: { xs: "20px", md: "24px" },
                            background: "#ffffff",
                            border: isCurrent
                              ? "2px solid rgba(37,99,235,0.40)"
                              : "1px solid rgba(148,163,184,0.14)",
                            boxShadow: isCurrent
                              ? "0 20px 50px rgba(37,99,235,0.10)"
                              : "0 20px 50px rgba(15,23,42,0.06)",
                          }}
                        >
                          <CardContent sx={{ p: { xs: 2, sm: 2.4 } }}>
                            <Stack spacing={2.2}>
                              <Stack direction="row" spacing={1.6} alignItems="center">
                                <Avatar
                                  src={profile.photo || profile.image_url || undefined}
                                  sx={{
                                    width: 68,
                                    height: 68,
                                    bgcolor: "#dbeafe",
                                    color: "#1d4ed8",
                                    fontWeight: 900,
                                    fontSize: "1.4rem",
                                  }}
                                  imgProps={{
                                    style: {
                                      objectFit: "cover",
                                    },
                                  }}
                                >
                                  {profile.name ? profile.name.charAt(0).toUpperCase() : "DR"}
                                </Avatar>

                                <Box sx={{ flex: 1, minWidth: 0 }}>
                                  <Stack direction="row" spacing={1} alignItems="center">
                                    <Typography
                                      sx={{
                                        color: "#0f172a",
                                        fontWeight: 900,
                                        overflow: "hidden",
                                        textOverflow: "ellipsis",
                                        whiteSpace: "nowrap",
                                      }}
                                    >
                                      Dr. {profile.name}
                                    </Typography>
                                    {isCurrent ? (
                                      <Chip
                                        size="small"
                                        label="Current"
                                        sx={{
                                          height: 22,
                                          color: "#2563eb",
                                          background: "rgba(37,99,235,0.10)",
                                          fontWeight: 800,
                                        }}
                                      />
                                    ) : null}
                                  </Stack>

                                  <Typography
                                    sx={{
                                      color: "#64748b",
                                      fontSize: 13,
                                      overflow: "hidden",
                                      textOverflow: "ellipsis",
                                      whiteSpace: "nowrap",
                                    }}
                                  >
                                    {profile.email || "No email"}
                                  </Typography>
                                </Box>

                                <Button
                                  color="error"
                                  variant="outlined"
                                  onClick={() => setProfileToDelete(profile)}
                                  sx={{
                                    minWidth: 44,
                                    width: 44,
                                    height: 44,
                                    borderRadius: "14px",
                                    p: 0,
                                  }}
                                >
                                  <DeleteOutline />
                                </Button>
                              </Stack>

                              <Divider />

                              <Grid container spacing={1.2}>
                                <Grid item xs={12} sm={6}>
                                  <Box
                                    sx={{
                                      p: 1.4,
                                      borderRadius: "14px",
                                      background: "#f8fafc",
                                      border: "1px solid rgba(148,163,184,0.14)",
                                    }}
                                  >
                                    <Typography
                                      sx={{
                                        color: "#64748b",
                                        fontSize: 12,
                                        fontWeight: 800,
                                        textTransform: "uppercase",
                                      }}
                                    >
                                      Layout
                                    </Typography>
                                    <Typography sx={{ color: "#0f172a", fontWeight: 900 }}>
                                      {getLayoutName(config)}
                                    </Typography>
                                  </Box>
                                </Grid>

                                <Grid item xs={12} sm={6}>
                                  <Box
                                    sx={{
                                      p: 1.4,
                                      borderRadius: "14px",
                                      background: "#f8fafc",
                                      border: "1px solid rgba(148,163,184,0.14)",
                                    }}
                                  >
                                    <Typography
                                      sx={{
                                        color: "#64748b",
                                        fontSize: 12,
                                        fontWeight: 800,
                                        textTransform: "uppercase",
                                      }}
                                    >
                                      Plan
                                    </Typography>
                                    <Typography sx={{ color: "#0f172a", fontWeight: 900 }}>
                                      {config?.plan?.name || "Basic Plan"}
                                    </Typography>
                                  </Box>
                                </Grid>

                                <Grid item xs={12}>
                                  <Box
                                    sx={{
                                      p: 1.4,
                                      borderRadius: "14px",
                                      background: "#eff6ff",
                                      border: "1px solid rgba(37,99,235,0.14)",
                                      display: "flex",
                                      alignItems: "center",
                                      gap: 1,
                                    }}
                                  >
                                    <Groups sx={{ color: "#2563eb", fontSize: 20 }} />
                                    <Typography sx={{ color: "#1e3a8a", fontWeight: 900 }}>
                                      {getMonitorSizes(config)}
                                    </Typography>
                                  </Box>
                                </Grid>
                              </Grid>
                            </Stack>
                          </CardContent>
                        </Card>
                      </Grid>
                    );
                  })
                )}
              </Grid>
            </Stack>
          </Container>
        </Box>
      </Box>

      <Dialog
        open={!!profileToDelete}
        onClose={() => setProfileToDelete(null)}
        maxWidth="xs"
        fullWidth
        PaperProps={{
          sx: {
            borderRadius: "24px",
            border: "1px solid rgba(239,68,68,0.16)",
          },
        }}
      >
        <DialogTitle sx={{ color: "#0f172a", fontWeight: 900 }}>
          Delete profile
        </DialogTitle>
        <DialogContent>
          <Typography sx={{ color: "#64748b", lineHeight: 1.7 }}>
            This will remove Dr. {profileToDelete?.name || "this profile"} from
            the HxtendXR profile selector.
          </Typography>
        </DialogContent>
        <DialogActions sx={{ px: 3, pb: 3 }}>
          <Button
            onClick={() => setProfileToDelete(null)}
            sx={{ borderRadius: "14px", textTransform: "none", fontWeight: 700 }}
          >
            Cancel
          </Button>
          <Button
            color="error"
            variant="contained"
            onClick={deleteProfile}
            sx={{ borderRadius: "14px", textTransform: "none", fontWeight: 800 }}
          >
            Delete
          </Button>
        </DialogActions>
      </Dialog>
    </ThemeProvider>
  );
}
