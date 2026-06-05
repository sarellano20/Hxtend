import * as React from "react";
import {
  ArrowBackIos,
  CheckCircleRounded,
  DeleteOutline,
  PhotoCamera,
  Monitor,
  WorkspacePremium,
} from "@mui/icons-material";
import { createTheme, ThemeProvider } from "@mui/material/styles";
import {
  Avatar,
  Backdrop,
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
  Fade,
  Grid,
  Stack,
  Typography,
} from "@mui/material";
import { DashboardContainer } from "../../components/DashboardContainer";
import { useRouter } from "next/router";
import toast, { Toaster } from "react-hot-toast";
import { syncHxtendDoctorProfile } from "../../utils/hxtendClientSync";

const USER_DASHBOARD_CONFIG_URL = "/api/user/dashboard-config";
const HXTEND_PROFILES_URL = "/api/hxtend/profiles";

const PLANS = {
  basic: {
    id: "basic",
    name: "Basic Plan",
    monitors: 2,
    price: "$29",
    description: "Perfect for standard holographic workflows with 2 active monitors.",
    features: [
      "2 active monitors",
      "Standard streaming",
      "Device management",
      "Basic support",
    ],
  },
  pro4: {
    id: "pro4",
    name: "Pro 4 Monitors",
    monitors: 4,
    price: "$79",
    description: "Unlock 4 simultaneous monitors and improve your workspace.",
    features: [
      "4 active monitors",
      "Priority streaming",
      "Remote access",
      "Training included",
    ],
  },
  ultra6: {
    id: "ultra6",
    name: "Ultra 6 Monitors",
    monitors: 6,
    price: "$129",
    description: "Maximum multitasking power for advanced monitor setups.",
    features: [
      "6 active monitors",
      "Premium streaming",
      "Remote access",
      "24/7 support",
    ],
  },
};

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

function FeatureItem({ text }) {
  return (
    <Stack direction="row" spacing={1.2} alignItems="center">
      <CheckCircleRounded sx={{ color: "#2563eb", fontSize: 20 }} />
      <Typography
        variant="body1"
        sx={{
          color: "#334155",
          fontWeight: 500,
          lineHeight: 1.6,
        }}
      >
        {text}
      </Typography>
    </Stack>
  );
}

function getSessionUser() {
  if (typeof window === "undefined") return null;

  try {
    const sessionUser = localStorage.getItem("session.user");
    if (sessionUser) return JSON.parse(sessionUser);

    const id = localStorage.getItem("session.id");
    const name = localStorage.getItem("session.name");
    const email = localStorage.getItem("session.email");
    const ruc = localStorage.getItem("session.ruc");
    const role = localStorage.getItem("session.role");

    if (!id || !name || !email) return null;

    return {
      id,
      name,
      email,
      ruc: ruc || "",
      role: role || "user",
    };
  } catch (error) {
    console.log("getSessionUser error:", error);
    return null;
  }
}

function createMonitorLayoutForPlan(planId) {
  if (planId === "pro4") {
    return [
      { id: "monitor-1", title: "Main Monitor", locked: false },
      { id: "monitor-2", title: "Second Monitor", locked: false },
      { id: "monitor-3", title: "Third Monitor", locked: false },
      { id: "monitor-4", title: "Fourth Monitor", locked: false },
    ];
  }

  if (planId === "ultra6") {
    return [
      { id: "monitor-1", title: "Main Monitor", locked: false },
      { id: "monitor-2", title: "Second Monitor", locked: false },
      { id: "monitor-3", title: "Third Monitor", locked: false },
      { id: "monitor-4", title: "Fourth Monitor", locked: false },
      { id: "monitor-5", title: "Fifth Monitor", locked: false },
      { id: "monitor-6", title: "Sixth Monitor", locked: false },
    ];
  }

  return [
    { id: "monitor-1", title: "Main Monitor", locked: false },
    { id: "monitor-2", title: "Second Monitor", locked: false },
    { id: "monitor-3", title: "Third Monitor", locked: true },
  ];
}

function sanitizeProcessorsByPlan(processors = {}, planId) {
  const allowedByPlan = {
    basic: ["monitor-1", "monitor-2"],
    pro4: ["monitor-1", "monitor-2", "monitor-3", "monitor-4"],
    ultra6: [
      "monitor-1",
      "monitor-2",
      "monitor-3",
      "monitor-4",
      "monitor-5",
      "monitor-6",
    ],
  };

  const allowed = new Set(allowedByPlan[planId] || allowedByPlan.basic);
  return Object.fromEntries(
    Object.entries(processors).filter(([key]) => allowed.has(key))
  );
}

async function fetchUserDashboardConfig(userId) {
  const response = await fetch(
    `${USER_DASHBOARD_CONFIG_URL}?userId=${encodeURIComponent(userId)}`,
    {
      cache: "no-store",
      headers: {
        "Cache-Control": "no-cache",
      },
    }
  );

  if (!response.ok) {
    throw new Error(`dashboard-config request failed: ${response.status}`);
  }

  const data = await response.json();

  if (!data?.ok) {
    throw new Error(data?.message || "Invalid dashboard config response");
  }

  return data.config || {};
}

async function saveUserDashboardConfig(userId, config) {
  const response = await fetch(USER_DASHBOARD_CONFIG_URL, {
    method: "POST",
    headers: {
      "Content-Type": "application/json",
      "Cache-Control": "no-cache",
    },
    body: JSON.stringify({
      userId,
      config,
    }),
  });

  const result = await response.json();

  if (!response.ok || !result?.ok) {
    throw new Error(result?.message || "Could not save dashboard config");
  }

  return result.config;
}

export default function Profile() {
  const router = useRouter();

  const [name, setName] = React.useState("");
  const [email, setEmail] = React.useState("");
  const [ruc, setRuc] = React.useState("");
  const [photo, setPhoto] = React.useState("");
  const [mounted, setMounted] = React.useState(false);
  const [currentUser, setCurrentUser] = React.useState(null);
  const [doctorProfiles, setDoctorProfiles] = React.useState([]);
  const [profileToDelete, setProfileToDelete] = React.useState(null);

  const [planId, setPlanId] = React.useState("basic");
  const [planModalOpen, setPlanModalOpen] = React.useState(false);
  const [successOpen, setSuccessOpen] = React.useState(false);
  const [loadingPlan, setLoadingPlan] = React.useState(false);

  React.useEffect(() => {
    if (typeof window === "undefined") return;

    const session = getSessionUser();
    setCurrentUser(session);

    setMounted(true);
    setEmail(localStorage.getItem("session.email") || "");
    setRuc(localStorage.getItem("session.ruc") || "");
    setName(localStorage.getItem("session.name") || "Monitor User");
    setPhoto(localStorage.getItem("session.photo") || "");
  }, []);

  React.useEffect(() => {
    if (!currentUser?.id) return;

    const loadPlan = async () => {
      try {
        const config = await fetchUserDashboardConfig(currentUser.id);
        const nextPlan = config?.plan?.id || localStorage.getItem("session.planId") || "basic";
        setPlanId(nextPlan);
        localStorage.setItem("session.planId", nextPlan);
      } catch (error) {
        console.log("load plan error:", error);
        const fallbackPlan = localStorage.getItem("session.planId") || "basic";
        setPlanId(fallbackPlan);
      }
    };

    loadPlan();
  }, [currentUser]);

  const loadDoctorProfiles = React.useCallback(async () => {
    try {
      const response = await fetch(HXTEND_PROFILES_URL, {
        cache: "no-store",
        headers: { "Cache-Control": "no-cache" },
      });
      const data = await response.json();

      if (!response.ok || !data?.ok) {
        throw new Error(data?.message || "Could not load profiles");
      }

      setDoctorProfiles(Array.isArray(data.profiles) ? data.profiles : []);
    } catch (error) {
      console.log("loadDoctorProfiles error:", error);
    }
  }, []);

  React.useEffect(() => {
    if (!mounted) return;
    loadDoctorProfiles();
  }, [mounted, loadDoctorProfiles]);

  const deleteDoctorProfile = async () => {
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

      setDoctorProfiles(Array.isArray(data.profiles) ? data.profiles : []);

      const users = JSON.parse(localStorage.getItem("users") || "[]");
      const filteredUsers = users.filter(
        (item) =>
          String(item.id) !== String(profileToDelete.id) &&
          String(item.email || "") !== String(profileToDelete.email || "")
      );
      localStorage.setItem("users", JSON.stringify(filteredUsers));

      toast.success("Profile deleted");
      setProfileToDelete(null);
    } catch (error) {
      console.log("deleteDoctorProfile error:", error);
      toast.error("Could not delete profile");
    }
  };

  const handlePhotoChange = (event) => {
    const file = event.target.files?.[0];
    if (!file) return;

    if (!file.type.startsWith("image/")) {
      toast.error("Please select a valid image");
      return;
    }

    const maxSizeMb = 2;
    if (file.size > maxSizeMb * 1024 * 1024) {
      toast.error("Image too large. Maximum 2MB");
      return;
    }

    const reader = new FileReader();
    reader.onload = () => {
      const result = reader.result;

      try {
        localStorage.setItem("session.photo", result);
        localStorage.setItem(
          "session.user",
          JSON.stringify({
            ...(currentUser || {}),
            photo: result,
          })
        );
        setPhoto(result);
        syncHxtendDoctorProfile(currentUser, result);
        window.dispatchEvent(new Event("storage"));
        toast.success("Profile photo updated");
      } catch (error) {
        console.log("photo save error:", error);
        toast.error("Could not save the image");
      }
    };

    reader.readAsDataURL(file);
  };

  const handleRemovePhoto = () => {
    localStorage.removeItem("session.photo");
    localStorage.setItem(
      "session.user",
      JSON.stringify({
        ...(currentUser || {}),
        photo: "",
      })
    );
    setPhoto("");
    syncHxtendDoctorProfile(currentUser, "");
    window.dispatchEvent(new Event("storage"));
    toast.success("Profile photo removed");
  };

  const handlePlanPurchase = async (nextPlanId) => {
    if (!currentUser?.id) {
      toast.error("User session not found");
      return;
    }

    setLoadingPlan(true);

    try {
      let currentConfig = {};
      try {
        currentConfig = await fetchUserDashboardConfig(currentUser.id);
      } catch (error) {
        console.log("fetch before save error:", error);
      }

      const nextMonitorLayout = createMonitorLayoutForPlan(nextPlanId);
      const nextProcessors = sanitizeProcessorsByPlan(
        currentConfig?.processorsByMonitorId || {},
        nextPlanId
      );

      const nextConfig = {
        ...currentConfig,
        plan: {
          id: nextPlanId,
          name: PLANS[nextPlanId].name,
          monitors: PLANS[nextPlanId].monitors,
          price: PLANS[nextPlanId].price,
        },
        monitorLayout: nextMonitorLayout,
        processorsByMonitorId: nextProcessors,
        updatedAt: new Date().toISOString(),
      };

      const saved = await saveUserDashboardConfig(currentUser.id, nextConfig);

      const finalPlanId = saved?.plan?.id || nextPlanId;

      localStorage.setItem("session.planId", finalPlanId);
      localStorage.setItem("session.planName", PLANS[finalPlanId].name);
      localStorage.setItem(
        "session.planMonitors",
        String(PLANS[finalPlanId].monitors)
      );
      localStorage.setItem(
        `dashboard.user.config.${currentUser.id}`,
        JSON.stringify(saved || nextConfig)
      );

      setPlanId(finalPlanId);
      setPlanModalOpen(false);
      setSuccessOpen(true);
      window.dispatchEvent(new Event("storage"));
    } catch (error) {
      console.log("plan update error:", error);
      toast.error("Could not update the plan");
    } finally {
      setLoadingPlan(false);
    }
  };

  const initial = mounted && name ? name.charAt(0).toUpperCase() : "M";
  const activePlan = PLANS[planId] || PLANS.basic;

  const planFeatures =
    planId === "basic"
      ? [
          "Up to 2 monitors simultaneously",
          "Guarantee",
          "Connect other devices (phone / tablet / computer)",
          "API access",
          "Standard support",
          "1 year of updates",
        ]
      : planId === "pro4"
      ? [
          "Up to 4 monitors simultaneously",
          "Guarantee",
          "Connect other devices (phone / tablet / computer)",
          "API access",
          "Priority support",
          "1 year of updates",
          "Remote access",
          "Training",
        ]
      : [
          "Up to 6 monitors simultaneously",
          "Guarantee",
          "Connect other devices (phone / tablet / computer)",
          "API access",
          "24/7 support",
          "1 year of updates",
          "Remote access",
          "Training",
        ];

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
            background:
              "radial-gradient(circle at top left, rgba(37,99,235,0.10), transparent 24%), radial-gradient(circle at bottom right, rgba(14,165,233,0.10), transparent 20%), linear-gradient(135deg, #eef4ff 0%, #f8fbff 45%, #edf3ff 100%)",
          }}
        >
          <Container maxWidth={false} sx={{ px: 0 }}>
            <Stack spacing={{ xs: 2.5, md: 3 }}>
              <Card
                elevation={0}
                sx={{
                  borderRadius: { xs: "22px", md: "28px" },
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

                <CardContent
                  sx={{ p: { xs: 2.2, sm: 3, md: 4 }, position: "relative", zIndex: 1 }}
                >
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
                            fontSize: { xs: "1.6rem", sm: "2rem", md: "2.4rem" },
                          }}
                        >
                          Account Profile
                        </Typography>
                        <Typography
                          variant="body1"
                          sx={{
                            color: "rgba(255,255,255,0.82)",
                            maxWidth: 760,
                            fontSize: { xs: "0.92rem", sm: "1rem" },
                          }}
                        >
                          View your account information and current HXTEND plan for holographic monitor management.
                        </Typography>
                      </Stack>

                      <Chip
                        label={`${activePlan.name} • ${activePlan.monitors} monitors`}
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
                <Grid item xs={12} lg={4}>
                  <Card
                    elevation={0}
                    sx={{
                      height: "100%",
                      borderRadius: { xs: "22px", md: "28px" },
                      background: "rgba(255,255,255,0.78)",
                      backdropFilter: "blur(18px)",
                      border: "1px solid rgba(148,163,184,0.14)",
                      boxShadow: "0 20px 50px rgba(15,23,42,0.06)",
                    }}
                  >
                    <CardContent sx={{ p: { xs: 2.2, sm: 3, md: 4 } }}>
                      <Stack spacing={3} alignItems="center" textAlign="center">
                        <Avatar
                          src={photo ? photo : undefined}
                          sx={{
                            width: { xs: 96, md: 110 },
                            height: { xs: 96, md: 110 },
                            fontSize: "2.2rem",
                            fontWeight: 800,
                            background:
                              "linear-gradient(135deg, #2563eb 0%, #0f172a 100%)",
                            boxShadow: "0 16px 32px rgba(37,99,235,0.22)",
                          }}
                          imgProps={{
                            style: {
                              objectFit: "cover",
                            },
                          }}
                        >
                          {initial}
                        </Avatar>

                        <Stack spacing={1.2} alignItems="center" sx={{ width: "100%" }}>
                          <Typography
                            variant="h5"
                            sx={{
                              color: "#0f172a",
                              fontWeight: 800,
                              fontSize: { xs: "1.2rem", md: "1.5rem" },
                            }}
                          >
                            {name || "Monitor User"}
                          </Typography>

                          <Typography variant="body1" sx={{ color: "#64748b" }}>
                            HXTEND Account
                          </Typography>

                          <Chip
                            label={`${activePlan.name} • ${activePlan.monitors} monitors`}
                            size="small"
                            sx={{
                              mt: 1,
                              color: "#2563eb",
                              fontWeight: 700,
                              background: "rgba(37,99,235,0.10)",
                            }}
                          />
                        </Stack>

                        <Stack
                          direction={{ xs: "column", sm: "row" }}
                          spacing={1.2}
                          sx={{ width: "100%" }}
                        >
                          <Button
                            variant="contained"
                            component="label"
                            startIcon={<PhotoCamera />}
                            sx={{
                              flex: 1,
                              borderRadius: "14px",
                              textTransform: "none",
                              fontWeight: 700,
                              minHeight: 46,
                            }}
                          >
                            Upload photo
                            <input
                              hidden
                              accept="image/*"
                              type="file"
                              onChange={handlePhotoChange}
                            />
                          </Button>

                          <Button
                            variant="outlined"
                            onClick={handleRemovePhoto}
                            sx={{
                              flex: 1,
                              borderRadius: "14px",
                              textTransform: "none",
                              fontWeight: 700,
                              minHeight: 46,
                              borderColor: "rgba(37,99,235,0.35)",
                              color: "#2563eb",
                            }}
                          >
                            Remove photo
                          </Button>
                        </Stack>
                      </Stack>
                    </CardContent>
                  </Card>
                </Grid>

                <Grid item xs={12} lg={8}>
                  <Card
                    elevation={0}
                    sx={{
                      height: "100%",
                      borderRadius: { xs: "22px", md: "28px" },
                      background: "rgba(255,255,255,0.78)",
                      backdropFilter: "blur(18px)",
                      border: "1px solid rgba(148,163,184,0.14)",
                      boxShadow: "0 20px 50px rgba(15,23,42,0.06)",
                    }}
                  >
                    <CardContent sx={{ p: { xs: 2.2, sm: 3, md: 4 } }}>
                      <Stack spacing={3}>
                        <Box>
                          <Typography
                            variant="h5"
                            sx={{
                              color: "#0f172a",
                              fontWeight: 800,
                              mb: 0.8,
                              fontSize: { xs: "1.2rem", md: "1.5rem" },
                            }}
                          >
                            Account Information
                          </Typography>
                          <Typography variant="body1">
                            Personal and organizational details associated with your platform access.
                          </Typography>
                        </Box>

                        <Divider />

                        <Grid container spacing={3}>
                          <Grid item xs={12} md={6}>
                            <Stack spacing={0.8}>
                              <Typography
                                variant="body2"
                                sx={{
                                  color: "#64748b",
                                  fontWeight: 700,
                                  textTransform: "uppercase",
                                  letterSpacing: "0.06em",
                                }}
                              >
                                Full Name
                              </Typography>
                              <Typography
                                variant="h6"
                                sx={{ color: "#0f172a", fontWeight: 700 }}
                              >
                                {name || "-"}
                              </Typography>
                            </Stack>
                          </Grid>

                          <Grid item xs={12} md={6}>
                            <Stack spacing={0.8}>
                              <Typography
                                variant="body2"
                                sx={{
                                  color: "#64748b",
                                  fontWeight: 700,
                                  textTransform: "uppercase",
                                  letterSpacing: "0.06em",
                                }}
                              >
                                Organization
                              </Typography>
                              <Typography
                                variant="h6"
                                sx={{ color: "#0f172a", fontWeight: 700 }}
                              >
                                GASTROCLINICA
                              </Typography>
                            </Stack>
                          </Grid>

                          <Grid item xs={12} md={6}>
                            <Stack spacing={0.8}>
                              <Typography
                                variant="body2"
                                sx={{
                                  color: "#64748b",
                                  fontWeight: 700,
                                  textTransform: "uppercase",
                                  letterSpacing: "0.06em",
                                }}
                              >
                                RUC
                              </Typography>
                              <Typography
                                variant="h6"
                                sx={{ color: "#0f172a", fontWeight: 700 }}
                              >
                                {ruc || "-"}
                              </Typography>
                            </Stack>
                          </Grid>

                          <Grid item xs={12} md={6}>
                            <Stack spacing={0.8}>
                              <Typography
                                variant="body2"
                                sx={{
                                  color: "#64748b",
                                  fontWeight: 700,
                                  textTransform: "uppercase",
                                  letterSpacing: "0.06em",
                                }}
                              >
                                Email Address
                              </Typography>
                              <Typography
                                variant="h6"
                                sx={{
                                  color: "#0f172a",
                                  fontWeight: 700,
                                  wordBreak: "break-word",
                                }}
                              >
                                {email || "-"}
                              </Typography>
                            </Stack>
                          </Grid>
                        </Grid>
                      </Stack>
                    </CardContent>
                  </Card>
                </Grid>

                <Grid item xs={12}>
                  <Card
                    elevation={0}
                    sx={{
                      borderRadius: { xs: "22px", md: "28px" },
                      background: "rgba(255,255,255,0.78)",
                      backdropFilter: "blur(18px)",
                      border: "1px solid rgba(148,163,184,0.14)",
                      boxShadow: "0 20px 50px rgba(15,23,42,0.06)",
                    }}
                  >
                    <CardContent sx={{ p: { xs: 2.2, sm: 3, md: 4 } }}>
                      <Stack
                        direction={{ xs: "column", md: "row" }}
                        justifyContent="space-between"
                        alignItems={{ xs: "flex-start", md: "center" }}
                        spacing={2}
                        sx={{ mb: 3 }}
                      >
                        <Box>
                          <Typography
                            variant="h5"
                            sx={{
                              color: "#0f172a",
                              fontWeight: 800,
                              mb: 0.8,
                              fontSize: { xs: "1.2rem", md: "1.5rem" },
                            }}
                          >
                            Profile Manager
                          </Typography>
                          <Typography variant="body1">
                            Manage the doctor profiles shown inside HxtendXR.
                          </Typography>
                        </Box>

                        <Button
                          variant="outlined"
                          onClick={loadDoctorProfiles}
                          sx={{
                            borderRadius: "14px",
                            textTransform: "none",
                            fontWeight: 700,
                            borderColor: "rgba(37,99,235,0.35)",
                            color: "#2563eb",
                          }}
                        >
                          Refresh profiles
                        </Button>
                      </Stack>

                      <Divider sx={{ mb: 3 }} />

                      {doctorProfiles.length === 0 ? (
                        <Box
                          sx={{
                            p: 3,
                            borderRadius: "20px",
                            background: "rgba(15,23,42,0.04)",
                            border: "1px dashed rgba(100,116,139,0.28)",
                          }}
                        >
                          <Typography sx={{ color: "#64748b", fontWeight: 700 }}>
                            No doctor profiles registered yet.
                          </Typography>
                        </Box>
                      ) : (
                        <Grid container spacing={2}>
                          {doctorProfiles.map((profile) => (
                            <Grid item xs={12} md={6} xl={4} key={profile.id}>
                              <Card
                                elevation={0}
                                sx={{
                                  borderRadius: "22px",
                                  border: "1px solid rgba(148,163,184,0.16)",
                                  background: "rgba(248,250,252,0.86)",
                                }}
                              >
                                <CardContent sx={{ p: 2.2 }}>
                                  <Stack direction="row" spacing={1.6} alignItems="center">
                                    <Avatar
                                      src={profile.image_url || undefined}
                                      sx={{
                                        width: 62,
                                        height: 62,
                                        bgcolor: "#dbeafe",
                                        color: "#1d4ed8",
                                        fontWeight: 900,
                                      }}
                                    >
                                      {profile.name ? profile.name.charAt(0).toUpperCase() : "DR"}
                                    </Avatar>

                                    <Box sx={{ flex: 1, minWidth: 0 }}>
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
                                </CardContent>
                              </Card>
                            </Grid>
                          ))}
                        </Grid>
                      )}
                    </CardContent>
                  </Card>
                </Grid>

                <Grid item xs={12}>
                  <Card
                    elevation={0}
                    sx={{
                      borderRadius: { xs: "22px", md: "28px" },
                      background: "rgba(255,255,255,0.78)",
                      backdropFilter: "blur(18px)",
                      border: "1px solid rgba(148,163,184,0.14)",
                      boxShadow: "0 20px 50px rgba(15,23,42,0.06)",
                    }}
                  >
                    <CardContent sx={{ p: { xs: 2.2, sm: 3, md: 4 } }}>
                      <Stack
                        direction={{ xs: "column", md: "row" }}
                        justifyContent="space-between"
                        alignItems={{ xs: "flex-start", md: "center" }}
                        spacing={2}
                        sx={{ mb: 3 }}
                      >
                        <Box>
                          <Typography
                            variant="h5"
                            sx={{
                              color: "#0f172a",
                              fontWeight: 800,
                              mb: 0.8,
                              fontSize: { xs: "1.2rem", md: "1.5rem" },
                            }}
                          >
                            HXTEND Plan
                          </Typography>
                          <Typography variant="body1">
                            Features currently included in your account plan.
                          </Typography>
                        </Box>

                        <Stack direction="row" spacing={1.2} alignItems="center">
                          <Chip
                            icon={<Monitor sx={{ fontSize: 18 }} />}
                            label={`${activePlan.monitors} monitors`}
                            sx={{
                              color: "#2563eb",
                              fontWeight: 700,
                              background: "rgba(37,99,235,0.08)",
                            }}
                          />
                          <Button
                            variant="outlined"
                            onClick={() => setPlanModalOpen(true)}
                            sx={{
                              borderRadius: "14px",
                              textTransform: "none",
                              fontWeight: 700,
                              px: 2.2,
                              py: 1.1,
                              borderColor: "rgba(37,99,235,0.35)",
                              color: "#2563eb",
                              "&:hover": {
                                borderColor: "#2563eb",
                                background: "rgba(37,99,235,0.04)",
                              },
                            }}
                          >
                            Upgrade Plan
                          </Button>
                        </Stack>
                      </Stack>

                      <Divider sx={{ mb: 3 }} />

                      <Grid container spacing={2.2}>
                        {planFeatures.map((feature, index) => (
                          <Grid item xs={12} md={6} key={index}>
                            <FeatureItem text={feature} />
                          </Grid>
                        ))}
                      </Grid>
                    </CardContent>
                  </Card>
                </Grid>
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
            onClick={deleteDoctorProfile}
            sx={{ borderRadius: "14px", textTransform: "none", fontWeight: 800 }}
          >
            Delete
          </Button>
        </DialogActions>
      </Dialog>

      <Dialog
        open={planModalOpen}
        onClose={() => !loadingPlan && setPlanModalOpen(false)}
        maxWidth="md"
        fullWidth
        PaperProps={{
          sx: {
            borderRadius: "28px",
            background:
              "linear-gradient(180deg, rgba(255,255,255,0.98) 0%, rgba(248,250,252,0.98) 100%)",
            border: "1px solid rgba(148,163,184,0.12)",
            boxShadow: "0 30px 80px rgba(15,23,42,0.18)",
            overflow: "hidden",
          },
        }}
      >
        <DialogContent sx={{ p: { xs: 2, sm: 3, md: 4 } }}>
          <Stack spacing={3}>
            <Stack spacing={1}>
              <Typography
                variant="h5"
                sx={{ color: "#0f172a", fontWeight: 800 }}
              >
                Choose your HXTEND plan
              </Typography>
              <Typography variant="body1">
                Select a plan and for this demo the purchase will be applied instantly.
              </Typography>
            </Stack>

            <Grid container spacing={2.2}>
              {Object.values(PLANS).map((plan) => {
                const isCurrent = plan.id === planId;

                return (
                  <Grid item xs={12} md={4} key={plan.id}>
                    <Card
                      elevation={0}
                      sx={{
                        height: "100%",
                        borderRadius: "24px",
                        background: isCurrent
                          ? "linear-gradient(180deg, rgba(37,99,235,0.08) 0%, rgba(255,255,255,0.96) 100%)"
                          : "rgba(255,255,255,0.95)",
                        border: isCurrent
                          ? "2px solid rgba(37,99,235,0.45)"
                          : "1px solid rgba(148,163,184,0.14)",
                        boxShadow: isCurrent
                          ? "0 20px 40px rgba(37,99,235,0.10)"
                          : "0 18px 36px rgba(15,23,42,0.06)",
                      }}
                    >
                      <CardContent sx={{ p: 2.2 }}>
                        <Stack spacing={2}>
                          <Stack
                            direction="row"
                            justifyContent="space-between"
                            alignItems="center"
                          >
                            <Chip
                              icon={<WorkspacePremium sx={{ fontSize: 18 }} />}
                              label={isCurrent ? "Current plan" : "Available"}
                              size="small"
                              sx={{
                                fontWeight: 700,
                                color: isCurrent ? "#2563eb" : "#64748b",
                                background: isCurrent
                                  ? "rgba(37,99,235,0.10)"
                                  : "rgba(148,163,184,0.10)",
                              }}
                            />
                            <Typography
                              sx={{
                                fontSize: "1.5rem",
                                fontWeight: 800,
                                color: "#0f172a",
                              }}
                            >
                              {plan.price}
                            </Typography>
                          </Stack>

                          <Box>
                            <Typography
                              variant="h6"
                              sx={{ color: "#0f172a", fontWeight: 800 }}
                            >
                              {plan.name}
                            </Typography>
                            <Typography variant="body2" sx={{ mt: 0.7 }}>
                              {plan.description}
                            </Typography>
                          </Box>

                          <Chip
                            icon={<Monitor sx={{ fontSize: 18 }} />}
                            label={`${plan.monitors} monitors`}
                            sx={{
                              alignSelf: "flex-start",
                              color: "#2563eb",
                              fontWeight: 700,
                              background: "rgba(37,99,235,0.08)",
                            }}
                          />

                          <Stack spacing={1}>
                            {plan.features.map((feature) => (
                              <FeatureItem key={feature} text={feature} />
                            ))}
                          </Stack>

                          <Button
                            variant={isCurrent ? "outlined" : "contained"}
                            disabled={loadingPlan}
                            onClick={() => handlePlanPurchase(plan.id)}
                            sx={{
                              mt: 1,
                              borderRadius: "14px",
                              minHeight: 46,
                              textTransform: "none",
                              fontWeight: 800,
                            }}
                          >
                            {isCurrent ? "Switch to this plan" : "Buy now"}
                          </Button>
                        </Stack>
                      </CardContent>
                    </Card>
                  </Grid>
                );
              })}
            </Grid>
          </Stack>
        </DialogContent>
      </Dialog>

      <Backdrop
        open={successOpen}
        sx={{
          zIndex: (theme) => theme.zIndex.modal + 2,
          background: "rgba(15,23,42,0.50)",
          backdropFilter: "blur(6px)",
        }}
      >
        <Fade in={successOpen}>
          <Card
            elevation={0}
            sx={{
              width: "min(92vw, 620px)",
              borderRadius: "28px",
              background:
                "linear-gradient(180deg, rgba(255,255,255,0.98) 0%, rgba(248,250,252,0.98) 100%)",
              border: "1px solid rgba(148,163,184,0.16)",
              boxShadow: "0 30px 90px rgba(15,23,42,0.22)",
            }}
          >
            <CardContent sx={{ p: { xs: 3, md: 4 } }}>
              <Stack spacing={2.2} alignItems="center" textAlign="center">
                <Box
                  sx={{
                    width: 76,
                    height: 76,
                    borderRadius: "50%",
                    background:
                      "linear-gradient(135deg, rgba(37,99,235,0.14) 0%, rgba(14,165,233,0.12) 100%)",
                    display: "flex",
                    alignItems: "center",
                    justifyContent: "center",
                  }}
                >
                  <CheckCircleRounded sx={{ color: "#2563eb", fontSize: 42 }} />
                </Box>

                <Typography
                  variant="h5"
                  sx={{ color: "#0f172a", fontWeight: 800 }}
                >
                  Thanks for upgrading your HXTEND plan
                </Typography>

                <Typography
                  variant="body1"
                  sx={{ color: "#64748b", maxWidth: 500 }}
                >
                  Enjoy the new features, improvements, and expanded monitor access now available in your account.
                </Typography>

                <Button
                  variant="contained"
                  onClick={() => setSuccessOpen(false)}
                  sx={{
                    mt: 1,
                    borderRadius: "14px",
                    minHeight: 46,
                    px: 3,
                    textTransform: "none",
                    fontWeight: 800,
                  }}
                >
                  Continue
                </Button>
              </Stack>
            </CardContent>
          </Card>
        </Fade>
      </Backdrop>
    </ThemeProvider>
  );
}
