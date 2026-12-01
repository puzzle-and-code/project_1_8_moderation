function looksLikeHtml(value: string): boolean {
  return /<[a-z][\s\S]*>/i.test(value);
}

function escapeText(value: string): string {
  return value
    .replace(/&/g, "&amp;")
    .replace(/</g, "&lt;")
    .replace(/>/g, "&gt;");
}

export function hasVisibleText(html: string): boolean {
  const text = new DOMParser()
    .parseFromString(html, "text/html")
    .body.textContent?.replace(/\u00a0/g, " ")
    .trim();

  return Boolean(text);
}

/** Plaintext с переводами строк показываем в редакторе как HTML. Уже готовый HTML не меняем. */
export function toEditorHtml(content: string): string {
  if (!content.trim()) {
    return "";
  }

  if (looksLikeHtml(content) || !content.includes("\n")) {
    return content;
  }

  return escapeText(content)
    .split("\n")
    .map((line) => `<div>${line || "<br>"}</div>`)
    .join("");
}

/** Пустой редактор сохраняем как пустую строку. Текст остаётся HTML либо исходным plaintext. */
export function normalizeContent(content: string): string {
  const html = toEditorHtml(content);
  if (!hasVisibleText(html)) {
    return "";
  }

  return content.trim();
}
