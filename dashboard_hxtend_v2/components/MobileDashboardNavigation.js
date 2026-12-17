import React from "react";
import ViewInArOutlined from "@mui/icons-material/ViewInArOutlined";
import { useRouter } from "next/router";
import { Menu, MenuItem } from "@mui/material";
import SpaceDashboardOutlined from "@mui/icons-material/SpaceDashboardOutlined";
import MonitorOutlined from "@mui/icons-material/MonitorOutlined";
import Tune from "@mui/icons-material/Tune";
import DevicesOutlined from "@mui/icons-material/DevicesOutlined";
import { HXTEND_LANGUAGES } from "../utils/hxtendClientSync";
import styles from "./MobileDashboard.module.css";

const sections = [
  { id: "overview", label: "Overview", icon: SpaceDashboardOutlined },
  { id: "monitors", label: "Monitors", icon: MonitorOutlined },
  { id: "controls", label: "Controls", icon: Tune },
  { id: "devices", label: "Devices", icon: DevicesOutlined },
];

const sessionKeys = [
  "session.id", "session.name", "session.ruc", "session.email",
  "session.role", "session.user", "session.photo",
];

export function MobileDashboardNavigation({ section, onSectionChange, user }) {
  const router = useRouter();
  const [menuAnchor, setMenuAnchor] = React.useState(null);
  const [menuView, setMenuView] = React.useState("account");
  const [language, setLanguage] = React.useState("en-US");
  const initial = String(user?.name || "U").trim().charAt(0).toUpperCase();

  const openAccount = (event) => {
    try {
      setLanguage(window.localStorage.getItem("hxtend.language") || "en-US");
    } catch {
      setLanguage("en-US");
    }
    setMenuView("account");
    setMenuAnchor(event.currentTarget);
  };

  const changeLanguage = async (code) => {
    if (typeof window.__HXTEND_SET_LANGUAGE__ === "function") {
      await window.__HXTEND_SET_LANGUAGE__(code);
    } else {
      try { window.localStorage.setItem("hxtend.language", code); } catch { /* Storage may be unavailable. */ }
      window.dispatchEvent(new CustomEvent("hxtend-language-changed", { detail: code }));
    }
    setLanguage(code);
    setMenuAnchor(null);
  };

  const goTo = (path) => {
    setMenuAnchor(null);
    router.push(path);
  };

  const signOut = async () => {
    setMenuAnchor(null);
    try {
      sessionKeys.forEach((key) => window.localStorage.removeItem(key));
    } catch {
      // Storage may be unavailable in an embedded browser.
    }
    window.dispatchEvent(new Event("storage"));
    await router.replace("/login");
  };

  return (
    <>
      <header className={styles.mobileHeader}>
        <div className={styles.brand}>
          <span className={styles.brandMark}>
            <ViewInArOutlined aria-hidden="true" sx={{ fontSize: 26 }} />
          </span>
          <span className={styles.brandText}>
            <strong>HXTEND</strong>
            <span>Control console</span>
          </span>
        </div>
        <button
          type="button"
          className={styles.accountButton}
          aria-label="Open account menu"
          aria-haspopup="menu"
          aria-expanded={Boolean(menuAnchor)}
          onClick={openAccount}
        >
          <span key={initial}>{initial}</span>
        </button>
        <Menu
          anchorEl={menuAnchor}
          open={Boolean(menuAnchor)}
          onClose={() => setMenuAnchor(null)}
          MenuListProps={{ "aria-label": "Account menu" }}
        >
          {menuView === "account" ? [
            <MenuItem key="account" onClick={() => goTo("/profile")}>My account</MenuItem>,
            <MenuItem key="profiles" onClick={() => goTo("/profiles")}>Profiles</MenuItem>,
            <MenuItem key="language" onClick={() => setMenuView("language")}>Language</MenuItem>,
            <MenuItem key="contact" onClick={() => goTo("/contact-us")}>Contact us</MenuItem>,
            <MenuItem key="signout" onClick={signOut}>Sign out</MenuItem>,
          ] : [
            <MenuItem key="back" onClick={() => setMenuView("account")}>Back to account</MenuItem>,
            ...HXTEND_LANGUAGES.map(({ code, label }) => (
              <MenuItem key={code} selected={language === code} onClick={() => changeLanguage(code)}>{label}</MenuItem>
            )),
          ]}
        </Menu>
      </header>

      <nav className={styles.mobileNav} aria-label="Dashboard sections">
        {sections.map(({ id, label, icon: Icon }) => (
          <button
            type="button"
            key={id}
            className={`${styles.navItem} ${section === id ? styles.navActive : ""}`}
            aria-current={section === id ? "page" : undefined}
            onClick={() => onSectionChange(id)}
          >
            <span className={styles.navIcon}><Icon fontSize="small" /></span>
            <span>{label}</span>
          </button>
        ))}
      </nav>
    </>
  );
}