import * as React from "react";
import Head from "next/head";
import { useRouter } from "next/router";
import toast, { Toaster } from "react-hot-toast";
import {
  Box,
  Avatar,
  Button,
  Card,
  CardContent,
  CssBaseline,
  FormControl,
  IconButton,
  InputAdornment,
  InputLabel,
  Link,
  OutlinedInput,
  Stack,
  TextField,
  ThemeProvider,
  Typography,
  createTheme,
} from "@mui/material";
import PhotoCamera from "@mui/icons-material/PhotoCamera";
import Visibility from "@mui/icons-material/Visibility";
import VisibilityOff from "@mui/icons-material/VisibilityOff";
import { syncHxtendDoctorProfile } from "../../utils/hxtendClientSync";

const theme = createTheme({
  palette: {
    mode: "light",
    primary: { main: "#2563eb" },
    background: { default: "#eef4ff" },
  },
  typography: {
    fontFamily:
      'Inter, -apple-system, BlinkMacSystemFont, "Segoe UI", Roboto, sans-serif',
  },
  shape: { borderRadius: 18 },
});

function getUsers() {
  if (typeof window === "undefined") return [];
  const users = localStorage.getItem("users");
  return users ? JSON.parse(users) : [];
}

export default function SignUpPage() {
  const router = useRouter();

  const [form, setForm] = React.useState({
    name: "",
    email: "",
    password: "",
    photo: "",
    showPassword: false,
  });

  const handleChange = (prop) => (e) => {
    setForm((prev) => ({
      ...prev,
      [prop]: e.target.value,
    }));
  };

  const handlePhotoChange = (event) => {
    const file = event.target.files?.[0];
    if (!file) return;

    if (!file.type.startsWith("image/")) {
      toast.error("Please select an image file");
      return;
    }

    const maxSizeMb = 2;
    if (file.size > maxSizeMb * 1024 * 1024) {
      toast.error("Image too large. Maximum 2MB");
      return;
    }

    const reader = new FileReader();
    reader.onload = () => {
      setForm((prev) => ({
        ...prev,
        photo: String(reader.result || ""),
      }));
    };
    reader.onerror = () => toast.error("Could not read profile photo");
    reader.readAsDataURL(file);
  };

  const handleSubmit = async (e) => {
    e.preventDefault();
    toast.loading("Registrando usuario...");

    const name = form.name.trim();
    const email = form.email.trim().toLowerCase();
    const password = form.password;

    if (!name || !email || !password) {
      toast.remove();
      toast.error("Complete todos los campos");
      return;
    }

    if (password.length < 6) {
      toast.remove();
      toast.error("La contraseña debe tener al menos 6 caracteres");
      return;
    }

    const users = getUsers();
    const exists = users.some((u) => u.email.toLowerCase() === email);

    if (exists) {
      toast.remove();
      toast.error("Ese correo ya está registrado");
      return;
    }

    const newUser = {
      id: Date.now(),
      name,
      email,
      password,
      photo: form.photo,
      ruc: "",
      role: "doctor",
      createdAt: new Date().toISOString(),
    };

    const updatedUsers = [...users, newUser];
    localStorage.setItem("users", JSON.stringify(updatedUsers));

    localStorage.setItem("session.id", String(newUser.id));
    localStorage.setItem("session.name", newUser.name);
    localStorage.setItem("session.ruc", newUser.ruc || "");
    localStorage.setItem("session.email", newUser.email);
    localStorage.setItem("session.role", newUser.role);
    localStorage.setItem("session.photo", newUser.photo || "");
    localStorage.setItem("session.user", JSON.stringify(newUser));
    await syncHxtendDoctorProfile(newUser, newUser.photo || "");

    toast.remove();
    toast.success("Cuenta creada correctamente");

    setTimeout(() => {
      router.push("/dashboard");
    }, 900);
  };

  return (
    <ThemeProvider theme={theme}>
      <CssBaseline />
      <Toaster position="bottom-center" />

      <Head>
        <title>Hxtend | Sign Up</title>
      </Head>

      <Box
        sx={{
          minHeight: "100vh",
          display: "flex",
          alignItems: "center",
          justifyContent: "center",
          px: 2,
          background:
            "radial-gradient(circle at top left, rgba(37,99,235,0.18), transparent 28%), radial-gradient(circle at bottom right, rgba(14,165,233,0.18), transparent 24%), linear-gradient(135deg, #eef4ff 0%, #f8fbff 45%, #edf3ff 100%)",
        }}
      >
        <Card
          elevation={0}
          sx={{
            width: "100%",
            maxWidth: 520,
            borderRadius: "30px",
            background: "rgba(255,255,255,0.82)",
            backdropFilter: "blur(18px)",
            border: "1px solid rgba(148,163,184,0.18)",
            boxShadow: "0 24px 60px rgba(15,23,42,0.10)",
          }}
        >
          <CardContent sx={{ p: { xs: 3, sm: 5 } }}>
            <Typography
              variant="h4"
              sx={{ fontWeight: 800, color: "#0f172a", mb: 1 }}
            >
              Create account
            </Typography>

            <Typography
              variant="body1"
              sx={{ color: "#64748b", mb: 4, lineHeight: 1.8 }}
            >
              Register a new user to access the holographic monitor platform.
            </Typography>

            <Box component="form" onSubmit={handleSubmit}>
              <Stack spacing={2.2}>
                <Stack direction="row" spacing={2} alignItems="center">
                  <Avatar
                    src={form.photo || undefined}
                    sx={{
                      width: 82,
                      height: 82,
                      border: "3px solid rgba(37,99,235,0.18)",
                      boxShadow: "0 14px 34px rgba(37,99,235,0.16)",
                      bgcolor: "#dbeafe",
                      color: "#1d4ed8",
                      fontWeight: 800,
                    }}
                  >
                    {form.name ? form.name.charAt(0).toUpperCase() : "DR"}
                  </Avatar>

                  <Box sx={{ flex: 1 }}>
                    <Typography sx={{ color: "#0f172a", fontWeight: 800, mb: 0.8 }}>
                      Profile photo
                    </Typography>
                    <Button
                      component="label"
                      variant="outlined"
                      startIcon={<PhotoCamera />}
                      sx={{
                        borderRadius: "14px",
                        textTransform: "none",
                        fontWeight: 700,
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
                  </Box>
                </Stack>

                <TextField
                  label="Full Name"
                  fullWidth
                  required
                  value={form.name}
                  onChange={handleChange("name")}
                  InputProps={{ sx: { height: 56, borderRadius: 4 } }}
                />

                <TextField
                  label="Email Address"
                  fullWidth
                  required
                  type="email"
                  value={form.email}
                  onChange={handleChange("email")}
                  InputProps={{ sx: { height: 56, borderRadius: 4 } }}
                />

                <FormControl fullWidth variant="outlined">
                  <InputLabel htmlFor="password">Password</InputLabel>
                  <OutlinedInput
                    id="password"
                    type={form.showPassword ? "text" : "password"}
                    value={form.password}
                    onChange={handleChange("password")}
                    sx={{ height: 56 }}
                    endAdornment={
                      <InputAdornment position="end">
                        <IconButton
                          onClick={() =>
                            setForm((prev) => ({
                              ...prev,
                              showPassword: !prev.showPassword,
                            }))
                          }
                          edge="end"
                        >
                          {form.showPassword ? <VisibilityOff /> : <Visibility />}
                        </IconButton>
                      </InputAdornment>
                    }
                    label="Password"
                  />
                </FormControl>

                <Button
                  type="submit"
                  fullWidth
                  variant="contained"
                  sx={{
                    mt: 1,
                    height: 54,
                    borderRadius: "14px",
                    textTransform: "none",
                    fontWeight: 700,
                    background:
                      "linear-gradient(135deg, #2563eb 0%, #1d4ed8 55%, #0f172a 100%)",
                    boxShadow: "0 16px 30px rgba(37,99,235,0.28)",
                  }}
                >
                  Sign Up
                </Button>

                <Typography
                  variant="body2"
                  sx={{ textAlign: "center", color: "#64748b" }}
                >
                  Already have an account?{" "}
                  <Link
                    component="button"
                    type="button"
                    underline="hover"
                    onClick={() => router.push("/login")}
                    sx={{ fontWeight: 700, color: "#2563eb", cursor: "pointer" }}
                  >
                    Sign In
                  </Link>
                </Typography>
              </Stack>
            </Box>
          </CardContent>
        </Card>
      </Box>
    </ThemeProvider>
  );
}
