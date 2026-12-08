/**
 * Icônes SVG inline (constantes statiques, couleur héritée via currentColor).
 * Toujours décoratives (`aria-hidden`) : le sens est porté par le texte voisin.
 */
const svg = (body, viewBox = '0 0 24 24') => {
  const template = document.createElement('template');
  template.innerHTML = `<svg class="icon" viewBox="${viewBox}" width="20" height="20" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true" focusable="false">${body}</svg>`;
  return template.content.firstElementChild;
};

const PATHS = {
  lightOff: '<path d="M9 18h6M10 21h4"/><path d="M8.5 14.5A6 6 0 0 1 12 3a6 6 0 0 1 4.6 9.8"/><path d="M3 3l18 18"/>',
  lightOn: '<path d="M9 18h6M10 21h4"/><path d="M12 3a6 6 0 0 0-3.5 10.9c.6.5 1 1.2 1 2.1h5c0-.9.4-1.6 1-2.1A6 6 0 0 0 12 3z"/>',
  palette: '<circle cx="7" cy="12" r="3"/><circle cx="12" cy="7" r="3"/><circle cx="17" cy="12" r="3"/>',
  play: '<path d="M7 5l12 7-12 7z"/>',
  arrowLeft: '<path d="M19 12H5M11 6l-6 6 6 6"/>',
  check: '<path d="M5 12l5 5 9-10"/>',
  alert: '<path d="M12 3l9.5 17h-19z"/><path d="M12 10v4M12 17.5v.01"/>',
  clock: '<circle cx="12" cy="12" r="9"/><path d="M12 7v5l3 2"/>',
  ruler: '<path d="M3 17l14-14 4 4L7 21z"/><path d="M7 13l2 2M10 10l2 2M13 7l2 2"/>',
  exit: '<path d="M14 4h5v16h-5"/><path d="M10 8l-4 4 4 4M6 12h9"/>',
  copy: '<rect x="9" y="9" width="11" height="11" rx="2"/><path d="M5 15V5a2 2 0 0 1 2-2h8"/>',
  download: '<path d="M12 4v11M7 10l5 5 5-5M5 20h14"/>',
  expand: '<path d="M4 9V4h5M20 9V4h-5M4 15v5h5M20 15v5h-5"/>',
  info: '<circle cx="12" cy="12" r="9"/><path d="M12 11v5M12 8v.01"/>',
  loader: '<path d="M12 3a9 9 0 1 0 9 9"/>'
};

/**
 * @param {keyof typeof PATHS} name
 * @returns {SVGElement}
 */
export function icon(name) {
  return svg(PATHS[name] ?? PATHS.info);
}

/** Icône associée au mode lumineux d'un groupe. */
export const LIGHT_MODE_ICON = Object.freeze({ none: 'lightOff', white: 'lightOn', colored: 'palette' });
