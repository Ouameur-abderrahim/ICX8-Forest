/**
 * Crée un élément DOM. Le texte passe par `textContent` : aucune donnée n'est interprétée comme HTML.
 * @param {string} tag
 * @param {Record<string, any>} [props] Attributs ; `className`, `text`, `dataset` et `on*` sont gérés à part.
 * @param {Array<Node | string | null | false>} [children]
 * @returns {HTMLElement}
 */
export function el(tag, props = {}, children = []) {
  const node = document.createElement(tag);
  for (const [key, value] of Object.entries(props)) {
    if (value === undefined || value === null || value === false) continue;
    if (key === 'className') node.className = value;
    else if (key === 'text') node.textContent = value;
    else if (key === 'dataset') Object.assign(node.dataset, value);
    else if (key.startsWith('on') && typeof value === 'function') node.addEventListener(key.slice(2).toLowerCase(), value);
    else node.setAttribute(key, value === true ? '' : String(value));
  }
  node.append(...children.filter((child) => child !== null && child !== false));
  return node;
}

/**
 * Raccourci `document.querySelector` qui échoue explicitement si l'élément manque.
 * @template {Element} T
 * @param {string} selector
 * @param {ParentNode} [root]
 * @returns {T}
 */
export function $(selector, root = document) {
  const node = root.querySelector(selector);
  if (!node) throw new Error(`Élément introuvable : ${selector}`);
  return /** @type {T} */ (node);
}
