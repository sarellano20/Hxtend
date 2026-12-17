import React from "react";
import Image from "next/image";
import { useRouter } from "next/router";
import { Menu, MenuItem } from "@mui/material";
import SpaceDashboardOutlined from "@mui/icons-material/SpaceDashboardOutlined";
import MonitorOutlined from "@mui/icons-material/MonitorOutlined";
import Tune from "@mui/icons-material/Tune";
import DevicesOutlined from "@mui/icons-material/DevicesOutlined";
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
  const initial = String(user?.name || "U").trim().charAt(0).toUpperCase();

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
            <Image src="/white.svg" alt="" width={24} height={24} />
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
          onClick={(event) => setMenuAnchor(event.currentTarget)}
        >
          {initial}
        </button>
        <Menu
          anchorEl={menuAnchor}
          open={Boolean(menuAnchor)}
          onClose={() => setMenuAnchor(null)}
          MenuListProps={{ "aria-label": "Account menu" }}
        >
          <MenuItem onClick={() => goTo("/profile")}>My account</MenuItem>
          <MenuItem onClick={() => goTo("/profiles")}>Profiles</MenuItem>
          <MenuItem onClick={() => goTo("/contact-us")}>Contact us</MenuItem>
          <MenuItem onClick={signOut}>Sign out</MenuItem>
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