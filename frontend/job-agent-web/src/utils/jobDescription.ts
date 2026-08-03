/**
 * Greenhouse and other ATS sources often store HTML descriptions.
 * Render readable plain text instead of showing raw tags.
 */
export function formatJobDescription(raw: string): string {
  const trimmed = raw.trim();
  if (!trimmed || (!trimmed.includes('<') && !trimmed.includes('&lt;'))) {
    return trimmed;
  }

  try {
    const doc = new DOMParser().parseFromString(trimmed, 'text/html');
    const text = doc.body.textContent ?? '';
    return text
      .replace(/\u00a0/g, ' ')
      .replace(/\r\n/g, '\n')
      .replace(/[ \t]+\n/g, '\n')
      .replace(/\n{3,}/g, '\n\n')
      .replace(/[ \t]{2,}/g, ' ')
      .trim();
  } catch {
    return trimmed.replace(/<[^>]+>/g, ' ').replace(/\s+/g, ' ').trim();
  }
}
