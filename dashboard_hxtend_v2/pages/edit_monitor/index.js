import * as React from "react";
import { styled, createTheme, ThemeProvider } from "@mui/material/styles";
import Box from "@mui/material/Box";
import Toolbar from "@mui/material/Toolbar";
import Typography from "@mui/material/Typography";
import Container from "@mui/material/Container";
import Grid from "@mui/material/Grid";
import { Button, Card, CardContent, Slider, Stack } from "@mui/material";
import ArrowBackIos from "@mui/icons-material/ArrowBackIos";
import { useRouter } from "next/router";
import { DashboardContainer } from "../../components/DashboardContainer";
const mdTheme = createTheme();
const iOSBoxShadow = "0 3px 1px rgba(0,0,0,0.1),0 4px 8px rgba(0,0,0,0.13),0 0 0 1px rgba(0,0,0,0.02)";
const IOSSlider = styled(Slider)(({ theme }) => ({
  color: theme.palette.mode === "dark" ? "#3880ff" : "#3880ff",
  height: 2,
  padding: "15px 0",
  "& .MuiSlider-thumb": {
    height: 28,
    width: 28,
    backgroundColor: "#fff",
    boxShadow: iOSBoxShadow,
    "&:focus, &:hover, &.Mui-active": {
      boxShadow: "0 3px 1px rgba(0,0,0,0.1),0 4px 8px rgba(0,0,0,0.3),0 0 0 1px rgba(0,0,0,0.02)",
      // Reset on touch devices, it doesn't add specificity
      "@media (hover: none)": {
        boxShadow: iOSBoxShadow,
      },
    },
  },
  "& .MuiSlider-valueLabel": {
    fontSize: 12,
    fontWeight: "normal",
    top: -6,
    backgroundColor: "unset",
    color: theme.palette.text.primary,
    "&:before": {
      display: "none",
    },
    "& *": {
      background: "transparent",
      color: theme.palette.mode === "dark" ? "#fff" : "#000",
    },
  },
  "& .MuiSlider-track": {
    border: "none",
  },
  "& .MuiSlider-rail": {
    opacity: 0.5,
    backgroundColor: "#bfbfbf",
  },
  "& .MuiSlider-mark": {
    backgroundColor: "#bfbfbf",
    height: 8,
    width: 1,
    "&.MuiSlider-markActive": {
      opacity: 1,
      backgroundColor: "currentColor",
    },
  },
}));
export default function editMonitor() {
  const router = useRouter();
  const [brightness, setBrightness] = React.useState(0);
  const [contrast, setContrast] = React.useState(0);
  const [saturation, setSaturation] = React.useState(0);
  const toggleDrawer = () => {
    setOpen(!open);
  };
  return (
    <ThemeProvider theme={mdTheme}>
      <Box sx={{ display: "flex" }}>
        <DashboardContainer/>
        <Box
          component="main"
          sx={{
            backgroundColor: "#F1F5F8",
            flexGrow: 1,
            height: "100vh",
            overflow: "auto",
          }}
        >
          <Toolbar />
          <Container maxWidth="lg" sx={{ mt: 4, mb: 4 }}>
            <Grid container spacing={1}>
              <Grid item xs={12} md={12}>
                <Typography component="h1" color="#000" variant="h4">
                  {router.query.title}
                </Typography>
              </Grid>
              <Grid item xs={12} md={12} style={{marginBottom:20}}>
                <Button variant="text" onClick={()=>{
                    router.push('/dashboard')
                }}>
                  <ArrowBackIos color="#888888" />
                  Back
                </Button>
              </Grid>
              <Grid item xs={8} md={8} alignItems="center" alignContent="center">
                <video style={{ borderRadius: "10px" }} autoPlay={true} muted src="/preview.mp4"></video>
              </Grid>
              <Grid item xs={4} md={4}>
                <Card sx={{ backgroundColor: "#fff", borderRadius: 2, width: "100%", height: "100%" }}>
                  <CardContent>
                    <Stack spacing={2}>
                      <Typography component="p" color="#000" variant="p">
                        Brightness
                      </Typography>
                      <Typography component="h1" color="#000" variant="h6">
                        {brightness > 0 ? "+" : ""} {brightness}
                      </Typography>
                      <IOSSlider
                        min={-20}
                        max={20}
                        onChange={(data) => {
                          setBrightness(data.target.value);
                        }}
                        defaultValue={brightness}
                        aria-label="Default"
                        valueLabelDisplay="auto"
                      />
                      <Typography component="p" color="#000" variant="p">
                        Contrast
                      </Typography>
                      <Typography component="h1" color="#000" variant="h6">
                        {contrast > 0 ? "+" : ""} {contrast}
                      </Typography>
                      <IOSSlider
                        min={-20}
                        max={20}
                        onChange={(data) => {
                          setContrast(data.target.value);
                        }}
                        defaultValue={contrast}
                        aria-label="Default"
                        valueLabelDisplay="auto"
                      />
                      <Typography component="p" color="#000" variant="p">
                        Saturation
                      </Typography>
                      <Typography component="h1" color="#000" variant="h6">
                        {saturation > 0 ? "+" : ""} {saturation}
                      </Typography>
                      <IOSSlider
                        min={-20}
                        max={20}
                        onChange={(data) => {
                          setSaturation(data.target.value);
                        }}
                        defaultValue={saturation}
                        aria-label="Default"
                        valueLabelDisplay="auto"
                      />
                    </Stack>
                  </CardContent>
                </Card>
              </Grid>
            </Grid>
          </Container>
        </Box>
      </Box>
    </ThemeProvider>
  );
}
