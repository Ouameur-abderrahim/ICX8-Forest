import { GROUP_IDS, getGroup } from '../config/groups.js';
import { createGroupCard } from '../components/GroupCard.js';
import { confirmDialog } from '../components/Modal.js';
import { experienceUrl, navigate } from '../core/Router.js';
import { el } from '../utils/dom.js';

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
   * Demande confirmation puis ouvre `experience.html?group=<id>`.
   * @param {string} groupId
   */
  async launch(groupId) {
    const group = getGroup(groupId);
    const confirmed = await confirmDialog({
      title: `${group.label} — ${group.title}`,
      message: `Vous allez lancer la condition ${group.id}. Confirmer ?`,
      confirmLabel: `Lancer ${group.id}`
    });
    if (confirmed) this.#navigate(experienceUrl(group.id));
  }
}
