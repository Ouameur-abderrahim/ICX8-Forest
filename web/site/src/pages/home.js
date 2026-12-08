/**
 * Page de sélection des conditions (index.html).
 * Neutre par conception : aucune information susceptible d'influencer un participant.
 */
import { EXPERIMENT } from '../config/experiment.js';
import { GroupSelector } from '../features/conditions/GroupSelector.js';
import { supportsWebGL2 } from '../shared/utils/browserSupport.js';
import { $ } from '../shared/utils/dom.js';

function init() {
  $('#app-version').textContent = `Version de test · v${EXPERIMENT.version}`;
  new GroupSelector($('#group-list')).render();
  if (!supportsWebGL2()) $('#webgl-warning').hidden = false;
}

init();
