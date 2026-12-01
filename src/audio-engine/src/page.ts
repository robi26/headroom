// Page-level browser facts for .NET: the browser's languages and the document language (ADR-0014).
// Built as its own module (js/page.js).

/** The user's preferred languages, best first, e.g. ["de-CH", "de", "en"]. */
export function browserLanguages(): string[] {
  return [...(navigator.languages ?? []), navigator.language].filter((l): l is string => !!l);
}

/** The ?lang= of the address, used when the browser refused to store the choice; null without one. */
export function languageParameter(): string | null {
  return new URLSearchParams(location.search).get('lang');
}

/** Sets <html lang>, so screen readers pronounce the text right and CSS :lang() rules apply. */
export function setDocumentLanguage(lang: string): void {
  document.documentElement.lang = lang;
}
