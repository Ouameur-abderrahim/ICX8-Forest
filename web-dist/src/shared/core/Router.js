/**
 * Navigation entre les pages statiques du site et lecture des paramètres d'URL.
 */
export const PAGES = Object.freeze({
  home: 'index.html',
  experience: 'experience.html',
  results: 'results.html',
  project: 'project.html'
});

/**
 * @param {string} name
 * @param {string} [search] Par défaut, la query string de la page courante.
 * @returns {string | null}
 */
export function getParam(name, search = globalThis.location?.search ?? '') {
  return new URLSearchParams(search).get(name);
}

/**
 * URL de lancement d'une condition : `experience.html?group=G2`.
 * @param {string} groupId
 * @returns {string}
 */
export function experienceUrl(groupId) {
  return `${PAGES.experience}?${new URLSearchParams({ group: groupId })}`;
}

/**
 * URL de l'écran de résultats d'une session.
 * @param {string} [sessionId]
 * @returns {string}
 */
export function resultsUrl(sessionId) {
  return sessionId ? `${PAGES.results}?${new URLSearchParams({ session: sessionId })}` : PAGES.results;
}

/**
 * @param {string} url
 * @param {{ replace?: boolean }} [options] `replace` évite de revenir à l'expérience avec « Précédent ».
 */
export function navigate(url, { replace = false } = {}) {
  if (replace) window.location.replace(url);
  else window.location.assign(url);
}

export function visitUrl(session) {
  return `experience.html?${new URLSearchParams({ group: session.group, participant: session.sessionId, ...(session.simulation ? { simulate: '1' } : {}) })}`;
}
export function afterUrl(id) {
  return `questionnaire.html?${new URLSearchParams({ phase: 'after', session: id })}`;
}
