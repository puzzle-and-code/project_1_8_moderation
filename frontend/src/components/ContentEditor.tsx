import Box from "@mui/material/Box";
import FormControl from "@mui/material/FormControl";
import FormLabel from "@mui/material/FormLabel";
import Editor, { type ContentEditableEvent } from "react-simple-wysiwyg";
import { hasVisibleText, toEditorHtml } from "@/components/contentHtml";

interface ContentEditorProps {
  value: string;
  onChange: (value: string) => void;
  disabled?: boolean;
}

export function ContentEditor({
  value,
  onChange,
  disabled = false,
}: ContentEditorProps) {
  const handleChange = (event: ContentEditableEvent) => {
    const next = event.target.value;
    onChange(hasVisibleText(next) ? next : "");
  };

  return (
    <FormControl fullWidth margin="normal" disabled={disabled}>
      <FormLabel htmlFor="article-content" sx={{ mb: 0.75 }}>
        Содержание
      </FormLabel>
      <Box
        sx={{
          "& .rsw-editor": {
            borderColor: "rgba(0, 0, 0, 0.23)",
            borderRadius: 1,
            backgroundColor: disabled ? "rgba(0, 0, 0, 0.06)" : "#fff",
            color: "#1c1b1f",
          },
          "& .rsw-editor:focus-within": {
            borderColor: "primary.main",
            boxShadow: (theme) => `0 0 0 1px ${theme.palette.primary.main}`,
          },
          "& .rsw-ce": {
            minHeight: 192,
            padding: "12px 14px",
            textAlign: "left",
          },
          "& .rsw-ce:focus": {
            outline: "none",
          },
          "& .rsw-ce ul": {
            listStyle: "disc",
            paddingLeft: "2em",
          },
          "& .rsw-ce ol": {
            listStyle: "decimal",
            paddingLeft: "2em",
          },
          "& .rsw-toolbar": {
            display: disabled ? "none" : "flex",
          },
        }}
      >
        <Editor
          id="article-content"
          aria-label="Содержание"
          placeholder="Введите содержание"
          value={toEditorHtml(value)}
          disabled={disabled}
          onChange={handleChange}
        />
      </Box>
    </FormControl>
  );
}
