import * as React from "react";
import Head from "next/head";
import Image from "next/image";
import { useRouter } from "next/router";
import toast, { Toaster } from "react-hot-toast";

import {
  Box,
  Button,
  Card,
  CardContent,
  Checkbox,
  CssBaseline,
  Divider,
  FormControl,
  FormControlLabel,
  Grid,
  IconButton,
  InputAdornment,
  InputLabel,
  Link,
  OutlinedInput,
  Paper,
  Stack,
  TextField,
  ThemeProvider,
  Typography,
  createTheme,
} from "@mui/material";

import Visibility from "@mui/icons-material/Visibility";
import VisibilityOff from "@mui/icons-material/VisibilityOff";
import Carousel from "react-material-ui-carousel";
import { syncHxtendDoctorProfile } from "../../utils/hxtendClientSync";

function Copyright(props) {
  return (
    <Typography
      variant="body2"
      align="center"
      sx={{ color: "rgba(255,255,255,0.65)" }}
      {...props}
    >
      {"Copyright © "}
      <Link
        color="inherit"
        href="https://mdconsgroup.com/"
        underline="hover"
        sx={{ fontWeight: 600 }}
      >
        Mdconsgroup
      </Link>{" "}
      {new Date().getFullYear()}
      {"."}
    </Typography>
  );
}

const items = [
  {
    title: "Control holographic monitors",
    description:
      "Access the platform to manage, organize, and control holographic monitor environments securely.",
    url: "/slider.png",
  },
  {
    title: "Optimized monitor management",
    description:
      "Designed to centralize visualization, access, and operational control of holographic displays.",
    url: "/slider.png",
  },
  {
    title: "Professional holographic workspace",
    description:
      "A focused access point for monitor administration and immersive visual control.",
    url: "/slider.png",
  },
];

function CarouselItem({ item }) {
  return (
    <Stack spacing={2.5} alignItems="center" sx={{ px: 2, py: 1 }}>
      <Box
        sx={{
          width: 220,
          height: 220,
          position: "relative",
          borderRadius: "24px",
          overflow: "hidden",
          boxShadow: "0 20px 40px rgba(0,0,0,0.20)",
          border: "1px solid rgba(255,255,255,0.12)",
          background: "rgba(255,255,255,0.04)",
        }}
      >
        <Image
          src={item.url}
          alt={item.title}
          fill
          style={{ objectFit: "cover" }}
        />
      </Box>

      <Typography
        variant="h5"
        sx={{
          color: "#fff",
          fontWeight: 700,
          textAlign: "center",
          lineHeight: 1.2,
        }}
      >
        {item.title}
      </Typography>

      <Typography
        variant="body1"
        sx={{
          color: "rgba(255,255,255,0.78)",
          textAlign: "center",
          maxWidth: 360,
          lineHeight: 1.7,
        }}
      >
        {item.description}
      </Typography>
    </Stack>
  );
}

const theme = createTheme({
  palette: {
    mode: "light",
    primary: { main: "#2563eb" },
    secondary: { main: "#0f172a" },
    background: { default: "#eef4ff" },
  },
  typography: {
    fontFamily:
      'Inter, -apple-system, BlinkMacSystemFont, "Segoe UI", Roboto, sans-serif',
    h3: { fontWeight: 800, letterSpacing: "-0.02em" },
    h4: { fontWeight: 800, letterSpacing: "-0.02em" },
    h5: { fontWeight: 700 },
    body1: { color: "#475569" },
    body2: { color: "#64748b" },
  },
  shape: { borderRadius: 18 },
  components: {
    MuiOutlinedInput: {
      styleOverrides: {
        root: {
          borderRadius: 16,
          background: "#ffffff",
          transition: "all 0.25s ease",
        },
      },
    },
    MuiTextField: {
      defaultProps: { variant: "outlined" },
    },
    MuiButton: {
      styleOverrides: {
        root: {
          borderRadius: 14,
          textTransform: "none",
          fontWeight: 700,
          height: 52,
          boxShadow: "none",
        },
      },
    },
  },
});

function getUsers() {
  if (typeof window === "undefined") return [];
  const users = localStorage.getItem("users");
  return users ? JSON.parse(users) : [];
}

const CARLOS_USER = {
  id: "carlos-robles",
  name: "Carlos Robles",
  email: "crobles@hxtend.com",
  password: "123456",
  ruc: "123456789",
  role: "admin",
  photo: "/carlos-robles-profile.png",
  createdAt: "2026-08-13T00:00:00.000Z",
};

const LEGACY_LOGIN_EMAILS = new Set([
  "jm@jm.com",
  "sarellano@mdconsgroup.com",
]);

const LEGACY_LOGIN_NAMES = new Set([
  "juan manuel alcivar",
  "santiago arellano",
]);

function normalizeLocalUsers(users = []) {
  const filtered = users.filter((user) => {
    const email = String(user?.email || "").trim().toLowerCase();
    const name = String(user?.name || "").trim().toLowerCase();
    return !LEGACY_LOGIN_EMAILS.has(email) && !LEGACY_LOGIN_NAMES.has(name);
  });

  const carlosIndex = filtered.findIndex(
    (user) =>
      String(user?.email || "").trim().toLowerCase() === CARLOS_USER.email ||
      String(user?.id || "") === CARLOS_USER.id
  );

  if (carlosIndex >= 0) {
    filtered[carlosIndex] = {
      ...CARLOS_USER,
      ...filtered[carlosIndex],
      id: CARLOS_USER.id,
      name: CARLOS_USER.name,
      email: CARLOS_USER.email,
      password: CARLOS_USER.password,
      role: CARLOS_USER.role,
      photo: filtered[carlosIndex].photo || CARLOS_USER.photo,
    };
    return filtered;
  }

  return [CARLOS_USER, ...filtered];
}

export default function SignInSide() {
  const route = useRouter();

  const [values, setValues] = React.useState({
    password: "",
    showPassword: false,
  });

  const [width, setWidth] = React.useState(0);

  const getWidth = () => {
    if (typeof window !== "undefined") return window.innerWidth;
    return 0;
  };

  React.useEffect(() => {
    setWidth(getWidth());
    const handleResize = () => setWidth(getWidth());
    window.addEventListener("resize", handleResize);
    return () => window.removeEventListener("resize", handleResize);
  }, []);

  React.useEffect(() => {
    if (typeof window === "undefined") return;

    localStorage.setItem("users", JSON.stringify(normalizeLocalUsers(getUsers())));
  }, []);

  const handleChange = (prop) => (event) => {
    setValues((prev) => ({ ...prev, [prop]: event.target.value }));
  };

  const handleClickShowPassword = () => {
    setValues((prev) => ({
      ...prev,
      showPassword: !prev.showPassword,
    }));
  };

  const handleMouseDownPassword = (event) => {
    event.preventDefault();
  };

  const handleSubmit = async (event) => {
    event.preventDefault();
    toast.loading("Cargando...");

    const email = event.currentTarget.email.value?.trim().toLowerCase();

    if (!email) {
      toast.remove();
      toast.error("Ingrese su correo");
      return;
    }

    if (!values.password) {
      toast.remove();
      toast.error("Ingrese su contraseña");
      return;
    }

    if (values.password.length < 6) {
      toast.remove();
      toast.error("La contraseña debe tener al menos 6 caracteres");
      return;
    }

    try {
      const users = getUsers();
      const userFound = users.find(
        (u) => u.email.toLowerCase() === email && u.password === values.password
      );

      toast.remove();

      if (!userFound) {
        toast.error("Correo o contraseña incorrectos");
        return;
      }

      localStorage.setItem("session.id", String(userFound.id));
      localStorage.setItem("session.name", userFound.name);
      localStorage.setItem("session.ruc", userFound.ruc || "");
      localStorage.setItem("session.email", userFound.email);
      localStorage.setItem("session.role", userFound.role || "user");
      localStorage.setItem("session.photo", userFound.photo || "");

      localStorage.setItem("session.user", JSON.stringify(userFound));
      await syncHxtendDoctorProfile(userFound, userFound.photo || "");

      toast.success("Bienvenido " + userFound.name);

      setTimeout(() => {
        route.push("/dashboard");
      }, 900);
    } catch (error) {
      toast.remove();
      toast.error("Error de conexión");
      console.log(error);
    }
  };

  const isMobile = width < 900;

  return (
    <ThemeProvider theme={theme}>
      <CssBaseline />
      <Toaster position="bottom-center" />

      <Head>
        <title>Hxtend | Sign In</title>
        <link rel="icon" href="/favicon.ico" />
      </Head>

      <Box
        sx={{
          minHeight: "100vh",
          background:
            "radial-gradient(circle at top left, rgba(37,99,235,0.18), transparent 28%), radial-gradient(circle at bottom right, rgba(14,165,233,0.18), transparent 24%), linear-gradient(135deg, #eef4ff 0%, #f8fbff 45%, #edf3ff 100%)",
        }}
      >
        <Grid container sx={{ minHeight: "100vh" }}>
          {!isMobile && (
            <Grid
              item
              md={6}
              sx={{
                position: "relative",
                display: "flex",
                alignItems: "center",
                justifyContent: "center",
                p: 4,
              }}
            >
              <Card
                elevation={0}
                sx={{
                  width: "100%",
                  maxWidth: 620,
                  minHeight: 720,
                  borderRadius: "32px",
                  overflow: "hidden",
                  position: "relative",
                  color: "#fff",
                  border: "1px solid rgba(255,255,255,0.14)",
                  background:
                    "linear-gradient(155deg, rgba(37,99,235,0.95) 0%, rgba(29,78,216,0.92) 45%, rgba(15,23,42,0.96) 100%)",
                  boxShadow: "0 30px 70px rgba(15,23,42,0.25)",
                }}
              >
                <Box
                  sx={{
                    position: "absolute",
                    inset: 0,
                    background:
                      "radial-gradient(circle at 20% 20%, rgba(255,255,255,0.18), transparent 25%), radial-gradient(circle at 80% 30%, rgba(255,255,255,0.10), transparent 22%), radial-gradient(circle at 50% 100%, rgba(14,165,233,0.18), transparent 28%)",
                    pointerEvents: "none",
                  }}
                />

                <CardContent
                  sx={{
                    p: 5,
                    height: "100%",
                    position: "relative",
                    zIndex: 1,
                  }}
                >
                  <Stack
                    sx={{ height: "100%" }}
                    justifyContent="space-between"
                    spacing={4}
                  >
                    <Box>
                      <Stack
                        direction="row"
                        alignItems="center"
                        spacing={1.5}
                        sx={{ mb: 5 }}
                      >
                        <Box
                          sx={{
                            width: 46,
                            height: 46,
                            borderRadius: "14px",
                            background: "rgba(255,255,255,0.14)",
                            display: "flex",
                            alignItems: "center",
                            justifyContent: "center",
                            backdropFilter: "blur(10px)",
                            border: "1px solid rgba(255,255,255,0.15)",
                          }}
                        >
                          <Image
                            src="/white.svg"
                            width={26}
                            height={26}
                            alt="logo"
                          />
                        </Box>

                        <Box>
                          <Typography
                            variant="h6"
                            sx={{ fontWeight: 800, letterSpacing: "0.02em" }}
                          >
                            HXTEND
                          </Typography>
                        </Box>
                      </Stack>

                      <Typography
                        variant="h3"
                        sx={{
                          fontWeight: 800,
                          lineHeight: 1.1,
                          maxWidth: 500,
                          mb: 2,
                        }}
                      >
                        Holographic monitor control login
                      </Typography>

                      <Typography
                        variant="body1"
                        sx={{
                          color: "rgba(255,255,255,0.78)",
                          maxWidth: 480,
                          lineHeight: 1.8,
                          mb: 3,
                        }}
                      >
                        Access the system to manage, supervise, and control holographic monitors from a centralized environment.
                      </Typography>
                    </Box>

                    <Box
                      sx={{
                        borderRadius: "28px",
                        p: 3,
                        background: "rgba(255,255,255,0.08)",
                        backdropFilter: "blur(16px)",
                        border: "1px solid rgba(255,255,255,0.12)",
                      }}
                    >
                      <Carousel
                        navButtonsAlwaysInvisible
                        indicators
                        autoPlay
                        interval={4500}
                        animation="fade"
                        fullHeightHover={false}
                        sx={{
                          "& .MuiButtonBase-root": {
                            color: "#fff",
                          },
                        }}
                      >
                        {items.map((item, index) => (
                          <CarouselItem key={index} item={item} />
                        ))}
                      </Carousel>
                    </Box>

                    <Copyright />
                  </Stack>
                </CardContent>
              </Card>
            </Grid>
          )}

          <Grid
            item
            xs={12}
            md={6}
            component={Paper}
            elevation={0}
            square
            sx={{
              background: "transparent",
              display: "flex",
              alignItems: "center",
              justifyContent: "center",
              px: { xs: 2, sm: 4, md: 6 },
              py: { xs: 4, sm: 6 },
            }}
          >
            <Box
              sx={{
                width: "100%",
                maxWidth: 520,
              }}
            >
              <Card
                elevation={0}
                sx={{
                  borderRadius: "30px",
                  background: "rgba(255,255,255,0.78)",
                  backdropFilter: "blur(18px)",
                  border: "1px solid rgba(148,163,184,0.18)",
                  boxShadow: "0 24px 60px rgba(15,23,42,0.10)",
                }}
              >
                <CardContent sx={{ p: { xs: 3, sm: 5 } }}>
                  {isMobile && (
                    <Stack
                      direction="row"
                      spacing={1.5}
                      alignItems="center"
                      sx={{ mb: 4 }}
                    >
                      <Box
                        sx={{
                          width: 48,
                          height: 48,
                          borderRadius: "16px",
                          background:
                            "linear-gradient(135deg, #2563eb 0%, #0f172a 100%)",
                          display: "flex",
                          alignItems: "center",
                          justifyContent: "center",
                          boxShadow: "0 12px 30px rgba(37,99,235,0.28)",
                        }}
                      >
                        <Image
                          src="/white.svg"
                          width={26}
                          height={26}
                          alt="logo"
                        />
                      </Box>

                      <Box>
                        <Typography variant="h6" sx={{ fontWeight: 800 }}>
                          HXTEND
                        </Typography>
                      </Box>
                    </Stack>
                  )}

                  <Typography
                    component="h1"
                    variant="h4"
                    sx={{
                      color: "#0f172a",
                      mb: 1,
                    }}
                  >
                    Welcome back
                  </Typography>

                  <Typography
                    variant="body1"
                    sx={{
                      mb: 4,
                      color: "#64748b",
                      lineHeight: 1.8,
                    }}
                  >
                    Sign in to access the holographic monitor management and control panel.
                  </Typography>

                  <Box component="form" noValidate onSubmit={handleSubmit}>
                    <Stack spacing={2.2}>
                      <TextField
                        required
                        fullWidth
                        id="email"
                        label="Email Address"
                        name="email"
                        autoComplete="email"
                        autoFocus
                        InputProps={{
                          sx: {
                            height: 56,
                          },
                        }}
                      />

                      <FormControl fullWidth variant="outlined">
                        <InputLabel htmlFor="password">Password</InputLabel>
                        <OutlinedInput
                          id="password"
                          type={values.showPassword ? "text" : "password"}
                          value={values.password}
                          autoComplete="current-password"
                          onChange={handleChange("password")}
                          sx={{ height: 56 }}
                          endAdornment={
                            <InputAdornment position="end">
                              <IconButton
                                aria-label="toggle password visibility"
                                onClick={handleClickShowPassword}
                                onMouseDown={handleMouseDownPassword}
                                edge="end"
                              >
                                {values.showPassword ? <VisibilityOff /> : <Visibility />}
                              </IconButton>
                            </InputAdornment>
                          }
                          label="Password"
                        />
                      </FormControl>

                      <Stack
                        direction="row"
                        justifyContent="space-between"
                        alignItems="center"
                        sx={{ mt: 0.5 }}
                      >
                        <FormControlLabel
                          control={<Checkbox value="remember" color="primary" />}
                          label="Remember me"
                          sx={{
                            "& .MuiFormControlLabel-label": {
                              fontSize: "0.95rem",
                              color: "#475569",
                            },
                          }}
                        />

                        <Link
                          href="#"
                          underline="hover"
                          sx={{
                            fontWeight: 600,
                            color: "#2563eb",
                            fontSize: "0.95rem",
                          }}
                        >
                          Forgot password?
                        </Link>
                      </Stack>

                      <Button
                        type="submit"
                        fullWidth
                        variant="contained"
                        sx={{
                          mt: 1,
                          background:
                            "linear-gradient(135deg, #2563eb 0%, #1d4ed8 55%, #0f172a 100%)",
                          boxShadow: "0 16px 30px rgba(37,99,235,0.28)",
                          "&:hover": {
                            boxShadow: "0 18px 36px rgba(37,99,235,0.34)",
                            background:
                              "linear-gradient(135deg, #1d4ed8 0%, #1e40af 55%, #0f172a 100%)",
                          },
                        }}
                      >
                        Sign In
                      </Button>

                      <Divider sx={{ my: 1.5, color: "#94a3b8" }}>or</Divider>

                      <Box sx={{ textAlign: "center" }}>
                        <Typography variant="body2" sx={{ color: "#64748b" }}>
                          Don&apos;t have an account?{" "}
                          <Link
                            component="button"
                            type="button"
                            underline="hover"
                            onClick={() => route.push("/auth/signup")}
                            sx={{ fontWeight: 700, color: "#2563eb", cursor: "pointer" }}
                          >
                            Sign Up
                          </Link>
                        </Typography>
                      </Box>
                    </Stack>
                  </Box>
                </CardContent>
              </Card>
            </Box>
          </Grid>
        </Grid>
      </Box>
    </ThemeProvider>
  );
}
