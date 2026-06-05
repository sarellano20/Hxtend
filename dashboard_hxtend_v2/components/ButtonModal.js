import { Button, IconButton } from "@mui/material";

export const ButtonModal = (data) => {
  return (
    <IconButton
      onClick={data.onClick}
      color="default"
      style={{
        borderRadius: 500,
        backgroundColor: "#F1F5F8",
        height: 30,
        width: 30,
        top: -4,
      }}
    >
      {data.icon()}
    </IconButton>
  );
};
export const ButtonStepp = (data) => {
    return (
      <IconButton
        onClick={data.onClick}
        color="default"
        style={{
          borderRadius: 500,
          backgroundColor: "#F1F5F8",
          height: 40,
          width: 40,
          padding:10,
          marginRight:20
        }}
      >
        {data.icon()}
      </IconButton>
    );
  };
