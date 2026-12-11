import React from "react";
import { styled } from "@mui/material/styles";
import {
  Avatar,
  Box,
  CssBaseline,
  Divider,
  Drawer as MuiDrawerBase,
  IconButton,
  List,
  Menu,
  MenuItem,
  Toolbar,
  Tooltip,
  Typography,
  useMediaQuery,
} from "@mui/material";
import MuiAppBar from "@mui/material/AppBar";
import Image from "next/image";
import MenuIcon from "@mui/icons-material/Menu";
import Call from "@mui/icons-material/Call";
import Fullscreen from "@mui/icons-material/Fullscreen";
import Groups from "@mui/icons-material/Groups";
import Logout from "@mui/icons-material/Logout";
import PersonOutline from "@mui/icons-material/PersonOutline";
import { useRouter } from "next/router";
import Head from "next/head";
import { renderMainListItems } from "./listItems";
import { HXTEND_LANGUAGES } from "../utils/hxtendClientSync";

const drawerWidth = 260;
const collapsedWidth = 78;
const topBarOuterHeight = 92;
const topBarInnerHeight = 68;
const pageGap = 16;
const hxtendBlue = "#1f7ed6";

function getBrowserLocalStorage() {
  if (typeof window === "undefined" || !window.localStorage) return null;

  try {
    return window.localStorage;
  } catch {
    return null;
  }
}

function getLocalStorageItem(key) {
  const storage = getBrowserLocalStorage();
  if (!storage) return "";

  try {
    return storage.getItem(key) || "";
  } catch {
    return "";
  }
}

function setLocalStorageItem(key, value) {
  const storage = getBrowserLocalStorage();
  if (!storage) return;

  try {
    storage.setItem(key, value);
  } catch {
    // Storage can be disabled in embedded browsers.
  }
}

function removeLocalStorageItem(key) {
  const storage = getBrowserLocalStorage();
  if (!storage) return;

  try {
    storage.removeItem(key);
  } catch {
    // Storage can be disabled in embedded browsers.
  }
}

const AppBar = styled(MuiAppBar, {
  shouldForwardProp: (prop) =>
    prop !== "open" && prop !== "ismobile" && prop !== "istablet",
})(({ theme, open, ismobile }) => ({
  zIndex: theme.zIndex.drawer + 2,
  background: "transparent",
  boxShadow: "none",
  left: ismobile ? 0 : open ? drawerWidth : collapsedWidth,
  width: ismobile
    ? "100%"
    : open
    ? `calc(100% - ${drawerWidth}px)`
    : `calc(100% - ${collapsedWidth}px)`,
  transition: theme.transitions.create(["width", "left"], {
    easing: theme.transitions.easing.sharp,
    duration: theme.transitions.duration.enteringScreen,
  }),
}));

const DesktopDrawer = styled(MuiDrawerBase, {
  shouldForwardProp: (prop) => prop !== "open",
})(({ theme, open }) => ({
  width: open ? drawerWidth : collapsedWidth,
  flexShrink: 0,
  "& .MuiDrawer-paper": {
    width: open ? drawerWidth : collapsedWidth,
    overflowX: "hidden",
    whiteSpace: "nowrap",
    boxSizing: "border-box",
    border: "none",
    background: hxtendBlue,
    color: "#ffffff",
    boxShadow: "0 18px 45px rgba(15,23,42,0.20)",
    transition: theme.transitions.create("width", {
      easing: theme.transitions.easing.sharp,
      duration: theme.transitions.duration.enteringScreen,
    }),
  },
}));

function getSessionUser() {
  if (typeof window === "undefined") return null;

  try {
    const sessionUser = getLocalStorageItem("session.user");
    const photo = getLocalStorageItem("session.photo");

    if (sessionUser) {
      const parsed = JSON.parse(sessionUser);
      return {
        ...parsed,
        photo: photo || parsed.photo || parsed.image_url || "",
      };
    }

    const id = getLocalStorageItem("session.id");
    const name = getLocalStorageItem("session.name");
    const email = getLocalStorageItem("session.email");
    const ruc = getLocalStorageItem("session.ruc");
    const role = getLocalStorageItem("session.role");

    if (!id || !name || !email) return null;

    return {
      id,
      name,
      email,
      ruc: ruc || "",
      role: role || "user",
      photo: photo || "",
    };
  } catch (error) {
    console.log("getSessionUser error:", error);
    return null;
  }
}

export const DashboardContainer = () => {
  const router = useRouter();
  const isMobile = useMediaQuery("(max-width:900px)");
  const isSmallPhone = useMediaQuery("(max-width:480px)");

  const [anchorEl, setAnchorEl] = React.useState(null);
  const [open, setOpen] = React.useState(false);
  const [mobileDrawerOpen, setMobileDrawerOpen] = React.useState(false);

  const [userName, setUserName] = React.useState("Monitor User");
  const [userEmail, setUserEmail] = React.useState("");
  const [userInitial, setUserInitial] = React.useState("M");
  const [userPhoto, setUserPhoto] = React.useState("");
  const [language, setLanguage] = React.useState("en-US");
  const [mounted, setMounted] = React.useState(false);

  React.useEffect(() => {
    if (typeof window === "undefined") return;

    setMounted(true);

    const syncSession = () => {
      const session = getSessionUser();

      if (!session) {
        setUserName("Monitor User");
        setUserEmail("");
        setUserInitial("M");
        setUserPhoto("");
        return;
      }

      const safeName = session.name || "Monitor User";
      setUserName(safeName);
      setUserEmail(session.email || "");
      setUserInitial(safeName.charAt(0).toUpperCase());
      setUserPhoto(session.photo || "");
    };

    syncSession();
    setLanguage(getLocalStorageItem("hxtend.language") || "en-US");

    const handleHxtendLanguageChanged = (event) => {
      if (event?.detail) setLanguage(event.detail);
    };

    window.addEventListener("storage", syncSession);
    window.addEventListener("hxtend-language-changed", handleHxtendLanguageChanged);
    const interval = setInterval(syncSession, 10000);

    return () => {
      window.removeEventListener("storage", syncSession);
      window.removeEventListener("hxtend-language-changed", handleHxtendLanguageChanged);
      clearInterval(interval);
    };
  }, []);

  const handleLanguageChange = async (event) => {
    const nextLanguage = event.target.value;
    setLanguage(nextLanguage);
    setLocalStorageItem("hxtend.language", nextLanguage);

    if (typeof window !== "undefined" && window.__HXTEND_SET_LANGUAGE__) {
      await window.__HXTEND_SET_LANGUAGE__(nextLanguage);
    }
  };

  React.useEffect(() => {
    if (isMobile) {
      setOpen(false);
    }
  }, [isMobile]);

  const openManagement = Boolean(anchorEl);

  const toggleDrawer = () => {
    if (isMobile) {
      setMobileDrawerOpen((prev) => !prev);
      return;
    }

    setOpen((prev) => !prev);
  };

  const handleClickManagement = (event) => {
    setAnchorEl(event.currentTarget);
  };

  const handleClose = () => {
    setAnchorEl(null);
  };

  const openFullScreen = () => {
    if (typeof window === "undefined") return;

    if (document.fullscreenElement) {
      document.exitFullscreen();
    } else {
      document.documentElement.requestFullscreen();
    }
  };

  const goToProfile = () => {
    handleClose();
    router.push("/profile");
  };

  const goToProfiles = () => {
    handleClose();
    router.push("/profiles");
  };

  const goToContactUs = () => {
    handleClose();
    router.push("/contact-us");
  };

  const handleLogout = async () => {
    handleClose();

    removeLocalStorageItem("session.id");
    removeLocalStorageItem("session.name");
    removeLocalStorageItem("session.ruc");
    removeLocalStorageItem("session.email");
    removeLocalStorageItem("session.role");
    removeLocalStorageItem("session.user");
    removeLocalStorageItem("session.photo");

    window.dispatchEvent(new Event("storage"));
    await router.replace("/login");
  };

  const drawerContent = (
    <>
      <Toolbar
        sx={{
          minHeight: `${topBarOuterHeight}px !important`,
          display: "flex",
          alignItems: "center",
          justifyContent: "center",
          px: 1,
        }}
      >
        {isMobile || open ? (
          <Box
            sx={{
              width: "100%",
              display: "flex",
              alignItems: "center",
              justifyContent: "space-between",
              gap: 1,
            }}
          >
            <Box sx={{ display: "flex", alignItems: "center", gap: 1.2 }}>
              <Box
                sx={{
                  width: 38,
                  height: 38,
                  borderRadius: "14px",
                  background: "rgba(255,255,255,0.12)",
                  display: "flex",
                  alignItems: "center",
                  justifyContent: "center",
                  border: "1px solid rgba(255,255,255,0.18)",
                  flexShrink: 0,
                }}
              >
                <Image
                  src="/white.svg"
                  alt="Hxtend"
                  width={22}
                  height={22}
                  style={{ objectFit: "contain" }}
                />
              </Box>

              <Box sx={{ minWidth: 0 }}>
                <Typography
                  variant="body1"
                  sx={{
                    color: "#ffffff",
                    fontWeight: 800,
                    lineHeight: 1.1,
                  }}
                >
                  HXTEND
                </Typography>
                <Typography
                  variant="caption"
                  sx={{
                    color: "rgba(255,255,255,0.82)",
                    letterSpacing: "0.02em",
                  }}
                >
                  Control Panel
                </Typography>
              </Box>
            </Box>

            <IconButton
              onClick={toggleDrawer}
              sx={{
                color: "#ffffff",
                width: 40,
                height: 40,
                borderRadius: "14px",
                background: "rgba(255,255,255,0.10)",
                "&:hover": {
                  background: "rgba(255,255,255,0.16)",
                },
              }}
            >
              <MenuIcon />
            </IconButton>
          </Box>
        ) : (
          <IconButton
            onClick={toggleDrawer}
            sx={{
              color: "#ffffff",
              width: 42,
              height: 42,
              borderRadius: "14px",
              background: "rgba(255,255,255,0.10)",
              "&:hover": {
                background: "rgba(255,255,255,0.16)",
              },
            }}
          >
            <MenuIcon />
          </IconButton>
        )}
      </Toolbar>

      <Divider sx={{ borderColor: "rgba(255,255,255,0.14)" }} />

      <Box sx={{ px: isMobile || open ? 1.2 : 0.7, py: 1.2 }}>
        <List
          component="nav"
          onClick={() => {
            if (isMobile) setMobileDrawerOpen(false);
          }}
          sx={{
            "& .MuiListItemButton-root": {
              minHeight: 48,
              borderRadius: "14px",
              mb: 0.8,
              px: isMobile || open ? 1.5 : 1,
              justifyContent: isMobile || open ? "initial" : "center",
              color: "rgba(255,255,255,0.96)",
            },
            "& .MuiListItemButton-root:hover": {
              background: "rgba(255,255,255,0.10)",
            },
            "& .MuiListItemButton-root.Mui-selected": {
              background: "rgba(255,255,255,0.16)",
            },
            "& .MuiListItemButton-root.Mui-selected:hover": {
              background: "rgba(255,255,255,0.22)",
            },
            "& .MuiListItemIcon-root": {
              minWidth: 0,
              mr: isMobile || open ? 1.8 : 0,
              justifyContent: "center",
              color: "#ffffff",
            },
            "& .MuiListItemText-root": {
              opacity: isMobile || open ? 1 : 0,
              width: isMobile || open ? "auto" : 0,
              overflow: "hidden",
              transition: "all 0.2s ease",
            },
            "& .MuiListItemText-primary": {
              color: "#ffffff",
              fontWeight: 600,
              whiteSpace: "nowrap",
            },
          }}
        >
          {renderMainListItems(router)}
        </List>
      </Box>
    </>
  );

  return (
    <>
      <CssBaseline />

      <Head>
        <title>Hxtend</title>
        <link rel="icon" href="/favicon.ico" />
        <meta
          name="viewport"
          content="width=device-width, initial-scale=1, viewport-fit=cover"
        />
      </Head>

      <AppBar position="fixed" open={open} ismobile={isMobile ? 1 : 0}>
        <Box
          sx={{
            px: { xs: 1, sm: `${pageGap}px` },
            pt: { xs: 1, sm: `${pageGap}px` },
          }}
        >
          <Box
            sx={{
              height: { xs: 60, sm: `${topBarInnerHeight}px` },
              borderRadius: { xs: "18px", sm: "22px" },
              background: "#ffffff",
              backdropFilter: "none",
              border: "1px solid rgba(148,163,184,0.14)",
              boxShadow: "0 14px 35px rgba(15,23,42,0.08)",
              display: "flex",
              alignItems: "center",
            }}
          >
            <Toolbar
              sx={{
                minHeight: "unset !important",
                height: "100%",
                width: "100%",
                px: { xs: 1.2, sm: 2 },
              }}
            >
              <Box
                sx={{
                  display: "flex",
                  alignItems: "center",
                  flexGrow: 1,
                  minWidth: 0,
                  gap: 1,
                }}
              >
                <IconButton
                  onClick={toggleDrawer}
                  sx={{
                    width: { xs: 40, sm: 44 },
                    height: { xs: 40, sm: 44 },
                    borderRadius: "14px",
                    color: "#0f172a",
                    background: "rgba(15,23,42,0.05)",
                    mr: 0.5,
                    "&:hover": {
                      background: "rgba(15,23,42,0.10)",
                    },
                  }}
                >
                  <MenuIcon />
                </IconButton>

                <Image
                  src="/white.svg"
                  alt="Hxtend Logo"
                  width={isSmallPhone ? 98 : 120}
                  height={38}
                  style={{
                    objectFit: "contain",
                    filter:
                      "brightness(0) saturate(100%) invert(10%) sepia(22%) saturate(1715%) hue-rotate(194deg) brightness(94%) contrast(101%)",
                  }}
                />

                <Box sx={{ ml: 1, display: { xs: "none", md: "block" } }}>
                  <Typography
                    variant="body2"
                    sx={{
                      color: "#64748b",
                      fontWeight: 600,
                      lineHeight: 1.2,
                    }}
                  >
                    Holographic Monitor Control
                  </Typography>
                </Box>
              </Box>

              {!isSmallPhone && (
                <Tooltip title="Toggle fullscreen">
                  <IconButton
                    onClick={openFullScreen}
                    sx={{
                      width: 44,
                      height: 44,
                      borderRadius: "14px",
                      color: "#0f172a",
                      background: "rgba(15,23,42,0.05)",
                      "&:hover": {
                        background: "rgba(15,23,42,0.10)",
                      },
                    }}
                  >
                    <Fullscreen />
                  </IconButton>
                </Tooltip>
              )}

              <Box
                component="select"
                value={language}
                onChange={handleLanguageChange}
                aria-label="Language"
                sx={{
                  ml: 1,
                  height: 42,
                  minWidth: { xs: 108, sm: 132 },
                  px: 1.2,
                  borderRadius: "14px",
                  border: "1px solid rgba(15,23,42,0.10)",
                  background: "rgba(15,23,42,0.04)",
                  color: "#0f172a",
                  fontWeight: 700,
                  outline: "none",
                }}
              >
                {HXTEND_LANGUAGES.map((item) => (
                  <option key={item.code} value={item.code}>
                    {item.label}
                  </option>
                ))}
              </Box>

              <Tooltip title="Account settings">
                <IconButton
                  onClick={handleClickManagement}
                  size="small"
                  sx={{ ml: 1.2 }}
                  aria-controls={openManagement ? "account-menu" : undefined}
                  aria-haspopup="true"
                  aria-expanded={openManagement ? "true" : undefined}
                >
                  <Avatar
                    src={userPhoto ? userPhoto : undefined}
                    alt={userName || "Profile photo"}
                    sx={{
                      width: { xs: 38, sm: 42 },
                      height: { xs: 38, sm: 42 },
                      fontWeight: 700,
                      background: "#2563eb",
                      boxShadow: "0 10px 20px rgba(37,99,235,0.22)",
                      fontSize: { xs: "0.95rem", sm: "1rem" },
                    }}
                    imgProps={{
                      style: {
                        objectFit: "cover",
                      },
                    }}
                  >
                    {mounted ? userInitial : "M"}
                  </Avatar>
                </IconButton>
              </Tooltip>

              <Menu
                anchorEl={anchorEl}
                id="account-menu"
                open={openManagement}
                onClose={handleClose}
                PaperProps={{
                  elevation: 0,
                  sx: {
                    mt: 1.5,
                    minWidth: { xs: 210, sm: 230 },
                    maxWidth: "92vw",
                    borderRadius: "18px",
                    overflow: "visible",
                    background: "rgba(255,255,255,0.95)",
                    backdropFilter: "blur(18px)",
                    border: "1px solid rgba(148,163,184,0.14)",
                    boxShadow: "0 18px 40px rgba(15,23,42,0.14)",
                    "&:before": {
                      content: '""',
                      display: "block",
                      position: "absolute",
                      top: 0,
                      right: 18,
                      width: 12,
                      height: 12,
                      bgcolor: "rgba(255,255,255,0.95)",
                      transform: "translateY(-50%) rotate(45deg)",
                      zIndex: 0,
                      borderLeft: "1px solid rgba(148,163,184,0.14)",
                      borderTop: "1px solid rgba(148,163,184,0.14)",
                    },
                  },
                }}
                transformOrigin={{ horizontal: "right", vertical: "top" }}
                anchorOrigin={{ horizontal: "right", vertical: "bottom" }}
              >
                <Box sx={{ px: 2, pt: 1.8, pb: 1.4 }}>
                  <Typography
                    variant="body1"
                    sx={{
                      color: "#0f172a",
                      fontWeight: 700,
                      lineHeight: 1.2,
                      wordBreak: "break-word",
                    }}
                  >
                    {mounted ? userName : "Monitor User"}
                  </Typography>
                  <Typography
                    variant="body2"
                    sx={{
                      color: "#64748b",
                      mt: 0.4,
                      wordBreak: "break-word",
                    }}
                  >
                    {mounted ? userEmail || "Account options" : "Account options"}
                  </Typography>
                </Box>

                <Divider sx={{ borderColor: "rgba(148,163,184,0.16)" }} />

                <MenuItem onClick={goToProfile} sx={{ py: 1.4, gap: 1.5 }}>
                  <Avatar
                    src={userPhoto ? userPhoto : undefined}
                    sx={{
                      width: 34,
                      height: 34,
                      bgcolor: "rgba(37,99,235,0.10)",
                      color: "#2563eb",
                    }}
                  >
                    {!userPhoto ? <PersonOutline fontSize="small" /> : null}
                  </Avatar>
                  My account
                </MenuItem>

                <MenuItem onClick={goToProfiles} sx={{ py: 1.4, gap: 1.5 }}>
                  <Avatar
                    sx={{
                      width: 34,
                      height: 34,
                      bgcolor: "rgba(37,99,235,0.10)",
                      color: "#2563eb",
                    }}
                  >
                    <Groups fontSize="small" />
                  </Avatar>
                  Profiles
                </MenuItem>

                <MenuItem onClick={goToContactUs} sx={{ py: 1.4, gap: 1.5 }}>
                  <Avatar
                    sx={{
                      width: 34,
                      height: 34,
                      bgcolor: "rgba(15,23,42,0.08)",
                      color: "#0f172a",
                    }}
                  >
                    <Call fontSize="small" />
                  </Avatar>
                  Contact Us
                </MenuItem>

                <Divider sx={{ borderColor: "rgba(148,163,184,0.16)" }} />

                <MenuItem
                  onClick={handleLogout}
                  sx={{
                    py: 1.4,
                    gap: 1.5,
                    color: "#b91c1c",
                  }}
                >
                  <Avatar
                    sx={{
                      width: 34,
                      height: 34,
                      bgcolor: "rgba(239,68,68,0.12)",
                      color: "#dc2626",
                    }}
                  >
                    <Logout fontSize="small" />
                  </Avatar>
                  Sign out
                </MenuItem>
              </Menu>
            </Toolbar>
          </Box>
        </Box>
      </AppBar>

      {!isMobile && (
        <DesktopDrawer variant="permanent" open={open}>
          {drawerContent}
        </DesktopDrawer>
      )}

      {isMobile && (
        <MuiDrawerBase
          variant="temporary"
          open={mobileDrawerOpen}
          onClose={() => setMobileDrawerOpen(false)}
          ModalProps={{ keepMounted: true }}
          sx={{
            "& .MuiDrawer-paper": {
              width: drawerWidth,
              maxWidth: "85vw",
              boxSizing: "border-box",
              border: "none",
              background: hxtendBlue,
              color: "#ffffff",
              boxShadow: "0 18px 45px rgba(15,23,42,0.20)",
            },
          }}
        >
          {drawerContent}
        </MuiDrawerBase>
      )}
    </>
  );
};
