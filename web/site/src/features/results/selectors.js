import { trustScore } from './statistics.js';

/** L'étape est déduite des données enregistrées, sans second état à synchroniser. */
export function sessionStatus(session) {
  if (!session.before) return 'legacy';
  if (session.after) return 'done';
  return session.endedAt ? 'after' : 'before';
}

/** Filtre et trie une copie des sessions ; la collection d'origine reste intacte. */
export function selectSessions(sessions, { query = '', group = '', status = '', sort = 'recent', includeSimulation = false } = {}) {
  const search = query.trim().toLocaleLowerCase('fr');
  const selected = sessions.filter((session) => {
    const identity = `${session.visitorName ?? ''} ${session.sessionCode ?? ''} ${session.sessionId}`.toLocaleLowerCase('fr');
    return (!session.simulation || includeSimulation)
      && (!group || session.group === group)
      && (!status || sessionStatus(session) === status)
      && identity.includes(search);
  });

  return selected.sort((a, b) => {
    if (sort === 'name') return (a.visitorName ?? '').localeCompare(b.visitorName ?? '', 'fr');
    if (sort === 'score') return (trustScore(b) ?? -1) - (trustScore(a) ?? -1);
    return String(b.before?.submittedAt ?? b.startedAt).localeCompare(String(a.before?.submittedAt ?? a.startedAt));
  });
}
