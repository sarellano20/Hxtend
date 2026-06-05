import {
    Card,
    CardActionArea,
    CardContent,
    Stack,
} from "@mui/material";
import { Add, DesktopWindowsOutlined, HelpOutline } from "@mui/icons-material";
export const AddAddom = (data) => {
    return (
        <Card
            key={-99}
            sx={{ backgroundColor: "#DFDFDF", borderRadius: 2, width: 200, height: 150, marginBottom:3 }}
            onClick={data.onClick}
        >
            <CardActionArea sx={{ height: 150 }}>
                <CardContent>
                    <Stack alignContent="center" alignItems="center" spacing={1}>
                        <Add fontSize="large"></Add>
                        <b sx={{ fontSize: 16}}>
                            Add 
                        </b>
                    </Stack>
                </CardContent>
            </CardActionArea>
        </Card>
    )
}