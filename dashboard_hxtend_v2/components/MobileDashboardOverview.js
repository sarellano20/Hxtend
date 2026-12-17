import React from "react";
import ArrowForwardRounded from "@mui/icons-material/ArrowForwardRounded";
import MonitorOutlined from "@mui/icons-material/MonitorOutlined";
import Tune from "@mui/icons-material/Tune";
import DevicesOutlined from "@mui/icons-material/DevicesOutlined";
import MemoryOutlined from "@mui/icons-material/MemoryOutlined";
import ViewQuiltOutlined from "@mui/icons-material/ViewQuiltOutlined";
import VisibilityOutlined from "@mui/icons-material/VisibilityOutlined";
import styles from "./MobileDashboardOverview.module.css";

const quickActions = [
  { section: "monitors", title: "Monitors", description: "View feeds and configure screens", icon: MonitorOutlined },
  { section: "controls", title: "Controls", description: "Manage layouts, patients and files", icon: Tune },
  { section: "devices", title: "Devices", description: "Manage connected equipment", icon: DevicesOutlined },
];

export function MobileDashboardOverview({
  user,
  plan,
  configuredMonitors,
  monitorSlots,
  connectedGlasses,
  processorName,
  processorOnline,
  onNavigate,
}) {
  return (
    <section className={styles.overview} aria-labelledby="mobile-overview-title">
      <div className={styles.pageHeading}>
        <p className={styles.eyebrow}>Dashboard</p>
        <h1 id="mobile-overview-title">Overview</h1>
        <p>Your workspace at a glance.</p>
      </div>

      <div className={styles.welcome}>
        <div className={styles.welcomeContent}>
          <span key={plan?.name} className={styles.plan}>{plan?.name || "Current plan"}</span>
          <h2 key={user?.name}>Welcome, {user?.name || "User"}</h2>
          <p>Monitor and manage your HXTEND workspace.</p>
        </div>
      </div>

      <section className={styles.statusSection} aria-labelledby="mobile-status-title">
        <div className={styles.sectionHeading}>
          <h2 id="mobile-status-title">System status</h2>
        </div>
        <div className={styles.metrics}>
          <div className={styles.metric}>
            <span className={styles.metricIcon}><ViewQuiltOutlined fontSize="small" /></span>
            <strong key={`${configuredMonitors}/${monitorSlots}`}>{configuredMonitors}<span> / {monitorSlots}</span></strong>
            <span>Configured monitors</span>
          </div>
          <div className={styles.metric}>
            <span className={styles.metricIcon}><VisibilityOutlined fontSize="small" /></span>
            <strong key={connectedGlasses}>{connectedGlasses}</strong>
            <span>Connected glasses</span>
          </div>
        </div>
        <div className={styles.processor}>
          <span className={styles.metricIcon}><MemoryOutlined fontSize="small" /></span>
          <span key={processorName} className={styles.processorName}>{processorName}</span>
          <span key={String(processorOnline)} className={`${styles.status} ${processorOnline ? styles.online : styles.offline}`}>
            <span className={styles.statusDot} />
            {processorOnline ? "Online" : "Offline"}
          </span>
        </div>
      </section>

      <section aria-labelledby="mobile-quick-title">
        <div className={styles.sectionHeading}>
          <h2 id="mobile-quick-title">Quick access</h2>
        </div>
        <div className={styles.actions}>
          {quickActions.map(({ section, title, description, icon: Icon }) => (
            <button key={section} type="button" className={styles.action} onClick={() => onNavigate(section)}>
              <span className={styles.actionIcon}><Icon fontSize="small" /></span>
              <span className={styles.actionText}>
                <strong>{title}</strong>
                <span>{description}</span>
              </span>
              <ArrowForwardRounded className={styles.arrow} fontSize="small" />
            </button>
          ))}
        </div>
      </section>
    </section>
  );
}