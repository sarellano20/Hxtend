import { useEffect, useState } from "react";
import ArrowBackIos from "@mui/icons-material/ArrowBackIos";
import { createTheme, ThemeProvider } from "@mui/material/styles";
import { Box, Button, Card, CardActionArea, Container, Grid, Stack, Toolbar, Typography } from "@mui/material";
import { DashboardContainer } from "../../components/DashboardContainer";
import { Parameters } from "../../api/Parameters";

const mdTheme = createTheme();
export default function contactus() {
    const [monitors, setMonitors] = useState([]);
    const getMonitors = async () => {
        try {
            const response = await fetch(`${Parameters.url}/monitors`);
            const data = await response.json();
            setMonitors(data);
        } catch (error) {
            console.log(error);
        }
    };
    useEffect(() => {
        getMonitors();
    })
    return (
        <ThemeProvider theme={mdTheme}>
            <Box sx={{ display: "flex" }}>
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
                    <Container maxWidth="lg" sx={{ mt: 1, mb: 1 }}>
                        <Stack container spacing={4}>
                            <Typography component="h1" variant="h5" color="black" fontWeight="500">
                                Monitors
                            </Typography>
                            <Stack direction="row" style={{overflowX:'auto', marginTop:100}}>
                                {monitors.map((item, i) => (
                                    <div key={i} style={{marginRight:10}}>
                                        <Card
                                            key={i}
                                            sx={{ backgroundColor: "#DFDFDF", borderRadius: 2, width: 300, height: 300, alignContent: 'center', alignItems: 'center' }}
                                        >
                                            <CardActionArea sx={{ height: 290, alignContent: 'center', alignItems: 'center' }} onClick={() => {

                                            }} >
                                                <Stack alignContent="center" alignItems="center" spacing={1}>
                                                    {item.url ? (<iframe loading="lazy" width={290} allow="camera; microphone" height={290} allowFullScreen style={{ border: 'none', borderRadius: 10 }} src={item.url}></iframe>) : (<DesktopWindowsOutlined sx={{ fontSize: "60px" }} />)}
                                                </Stack>
                                            </CardActionArea>
                                        </Card>
                                        <div style={{ textAlign: "center", color: "black" }}>

                                            <Button onClick={() => {
                                                var strWindowFeatures = "location=yes,height=570,width=520,scrollbars=yes,status=yes";
                                                window.open(item.url, '_blank', strWindowFeatures)
                                            }} sx={{ padding: 3 }} type="text"> Watch {item.name}</Button>
                                        </div>
                                    </div>
                                ))}
                            </Stack>
                        </Stack >
                    </Container>
                </Box>
            </Box>
        </ThemeProvider>
    );
}
