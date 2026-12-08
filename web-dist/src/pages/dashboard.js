/** Point d'entrée du tableau de bord : stockage, contrôles et rendu. */
import { ResultsManager } from '../features/results/ResultsManager.js';
import { selectSessions } from '../features/results/selectors.js';
import { calculateMetric } from '../features/results/statistics.js';
import { renderDashboard, renderSessionDetail, formatNumber } from '../features/results/DashboardView.js';
import { toCSV, toJSON } from '../features/results/exportResults.js';
import { downloadFile } from '../shared/utils/downloadFile.js';
import { StorageService } from '../shared/storage/StorageService.js';
import { $, el } from '../shared/utils/dom.js';

const results = new ResultsManager(new StorageService(globalThis.localStorage));
let visible = [];

function render() {
  const sessions = results.list();
  visible = selectSessions(sessions, {
    query: $('#search').value,
    group: $('#group-filter').value,
    status: $('#status-filter').value,
    sort: $('#sort').value,
    includeSimulation: $('#include-simulation').checked
  });
  renderDashboard(visible, sessions.length);
  calculate();
}

function calculate() {
  const metric = $('#metric').value;
  const { value, count } = calculateMetric(visible, metric, $('#operation').value);
  $('#calculation').textContent = `${formatNumber(value)}${metric === 'duration' ? ' s' : ''} · n = ${count}`;
}

for (const id of ['search','group-filter','status-filter','sort','include-simulation']) $(`#${id}`).addEventListener(id === 'search' ? 'input' : 'change', render);
for (const id of ['metric','operation']) $(`#${id}`).addEventListener('change', calculate);
$('#history-actions').replaceChildren(...['CSV','JSON'].map((format) => el('button', { type: 'button', className: 'button button--secondary', text: `Exporter ${format}`, onclick: () => downloadFile(`forest-guide-selection.${format.toLowerCase()}`, format === 'CSV' ? toCSV(visible) : toJSON(visible), format === 'CSV' ? 'text/csv' : 'application/json') })));
const params = new URLSearchParams(location.search);
const current = results.get(params.get('session'));
if (current?.simulation) $('#include-simulation').checked = true;
if (current) renderSessionDetail(current);
$('#saved-message').hidden = !(current?.after && params.get('saved') === '1');
render();
window.addEventListener('storage', () => { render(); const updated = results.get(params.get('session')); if (updated) renderSessionDetail(updated); });
