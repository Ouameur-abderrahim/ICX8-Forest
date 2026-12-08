import { GROUP_IDS, getGroup } from '../../config/groups.js';
import { createGroupCard } from './GroupCard.js';
import { confirmDialog } from '../../shared/ui/Modal.js';
import { navigate } from '../../shared/core/Router.js';
import { el } from '../../shared/utils/dom.js';

/**
 * Affiche une carte par condition (depuis la configuration centralisée)
 * et demande confirmation avant de lancer l'expérience.
 */
export class GroupSelector {
  #container;
  #navigate;

  /**
   * @param {HTMLElement} container
   * @param {{ navigateTo?: (url: string) => void }} [options]
   */
  constructor(container, { navigateTo = navigate } = {}) {
    this.#container = container;
    this.#navigate = navigateTo;
  }

  render() {
    const items = GROUP_IDS.map((id) => el('li', {}, [
      createGroupCard({ group: getGroup(id), onLaunch: (groupId) => this.launch(groupId) })
    ]));
    this.#container.replaceChildren(el('ul', { className: 'group-grid', role: 'list' }, items));
  }

  /**
   * Demande confirmation puis ouvre le questionnaire avant la visite.
   * @param {string} groupId
   */
  async launch(groupId) {
    const group = getGroup(groupId);
    const confirmed = await confirmDialog({
      title: `${group.label} — ${group.title}`,
      message: `Vous allez préparer le questionnaire avant la visite pour la condition ${group.id}. Confirmer ?`,
      confirmLabel: `Questionnaire avant la visite`
    });
    if (confirmed) this.#navigate(`questionnaire.html?group=${group.id}${new URLSearchParams(location.search).get('simulate') === '1' ? '&simulate=1' : ''}`);
  }
}
