import { el } from '../utils/dom.js';
import { createButton } from './Button.js';

/**
 * Modale de confirmation basée sur <dialog> : piège du focus, touche Échap et
 * restitution du focus sont gérés nativement par le navigateur.
 * @param {object} options
 * @param {string} options.title
 * @param {string} options.message
 * @param {string} [options.confirmLabel]
 * @param {string} [options.cancelLabel]
 * @returns {Promise<boolean>} `true` si l'utilisateur confirme.
 */
export function confirmDialog({ title, message, confirmLabel = 'Confirmer', cancelLabel = 'Annuler' }) {
  return new Promise((resolve) => {
    const titleId = `dialog-title-${Date.now()}`;
    const descriptionId = `${titleId}-desc`;
    const dialog = el('dialog', { className: 'modal', 'aria-labelledby': titleId, 'aria-describedby': descriptionId });
    const close = (value) => () => dialog.close(value);
    const confirm = createButton({ label: confirmLabel, variant: 'primary', iconName: 'play', onClick: close('confirm') });
    const cancel = createButton({ label: cancelLabel, variant: 'secondary', onClick: close('cancel') });

    dialog.append(
      el('h2', { id: titleId, className: 'modal__title', text: title }),
      el('p', { id: descriptionId, className: 'modal__message', text: message }),
      el('div', { className: 'modal__actions' }, [cancel, confirm])
    );
    dialog.addEventListener('click', (event) => {
      if (event.target === dialog) dialog.close('cancel'); // clic sur le fond
    });
    dialog.addEventListener('close', () => {
      resolve(dialog.returnValue === 'confirm');
      dialog.remove();
    }, { once: true });

    document.body.append(dialog);
    dialog.showModal();
    confirm.focus();
  });
}
