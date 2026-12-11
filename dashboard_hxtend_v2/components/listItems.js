import * as React from "react";
import ListItemButton from "@mui/material/ListItemButton";
import ListItemIcon from "@mui/material/ListItemIcon";
import ListItemText from "@mui/material/ListItemText";
import ListSubheader from "@mui/material/ListSubheader";
import DashboardIcon from "@mui/icons-material/Dashboard";
import PersonOutlineIcon from "@mui/icons-material/PersonOutline";
import GroupsIcon from "@mui/icons-material/Groups";
import AssignmentIcon from "@mui/icons-material/Assignment";

export function renderMainListItems(router) {
  const items = [
    {
      label: "Dashboard",
      href: "/dashboard",
      icon: <DashboardIcon />,
    },
    {
      label: "My Account",
      href: "/profile",
      icon: <PersonOutlineIcon />,
    },
    {
      label: "Profiles",
      href: "/profiles",
      icon: <GroupsIcon />,
    },
  ];

  return (
    <React.Fragment>
      {items.map((item) => {
        const isActive =
          router.pathname === item.href ||
          router.asPath === item.href ||
          (item.href !== "/dashboard" &&
            router.pathname.startsWith(`${item.href}/`));

        return (
          <ListItemButton
            key={item.href}
            onClick={() => {
              if (router.asPath !== item.href) {
                router.push(item.href);
              }
            }}
            selected={isActive}
            sx={{
              "&.Mui-selected": {
                background: "rgba(255,255,255,0.16)",
              },
              "&.Mui-selected:hover": {
                background: "rgba(255,255,255,0.22)",
              },
            }}
          >
            <ListItemIcon>{item.icon}</ListItemIcon>
            <ListItemText primary={item.label} />
          </ListItemButton>
        );
      })}
    </React.Fragment>
  );
}

export const secondaryListItems = (
  <React.Fragment>
    <ListSubheader component="div" inset>
      Saved reports
    </ListSubheader>

    <ListItemButton>
      <ListItemIcon>
        <AssignmentIcon />
      </ListItemIcon>
      <ListItemText primary="Current month" />
    </ListItemButton>

    <ListItemButton>
      <ListItemIcon>
        <AssignmentIcon />
      </ListItemIcon>
      <ListItemText primary="Last quarter" />
    </ListItemButton>

    <ListItemButton>
      <ListItemIcon>
        <AssignmentIcon />
      </ListItemIcon>
      <ListItemText primary="Year-end sale" />
    </ListItemButton>
  </React.Fragment>
);
