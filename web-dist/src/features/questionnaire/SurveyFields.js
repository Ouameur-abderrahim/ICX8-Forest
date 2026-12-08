import { el } from '../../shared/utils/dom.js';

export function rating([id, text, low = 'Pas du tout d’accord', high = 'Tout à fait d’accord']) {
  return el('fieldset', { className: 'question' }, [
    el('legend', {}, [el('span', { className: 'question-code', text: id.toUpperCase() }), text]),
    el('div', { className: 'rating' }, [1,2,3,4,5].map((value) => el('label', {}, [
      el('input', { type: 'radio', name: id, value, required: true }), el('span', { text: String(value) })
    ]))),
    el('div', { className: 'scale-labels' }, [el('span', { text: `1 · ${low}` }), el('span', { text: `5 · ${high}` })])
  ]);
}
export function textField(name, label, required = false) {
  return el('label', { className: 'survey-field' }, [el('span', { text: label }), el('textarea', { name, rows: 3, maxlength: 3000, required })]);
}
