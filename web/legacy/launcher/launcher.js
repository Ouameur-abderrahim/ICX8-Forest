// Start screen: check WebGL 2 support before sending players to the Unity player page.
(function () {
  var button = document.getElementById('start');
  var status = document.getElementById('status');
  var hasWebGL2 = (function () {
    try { return !!document.createElement('canvas').getContext('webgl2'); }
    catch (e) { return false; }
  })();

  if (!hasWebGL2) {
    button.disabled = true;
    status.textContent = 'Ce navigateur ne prend pas en charge WebGL 2. Ouvrez la page dans Chrome, Edge, Firefox ou Safari récent.';
    status.classList.add('error');
    return;
  }
  if (/Android|iPhone|iPad|iPod/i.test(navigator.userAgent)) {
    status.textContent = 'Sur mobile, le chargement (≈ 240 Mo) peut être long : privilégiez le Wi-Fi.';
  }
  button.addEventListener('click', function () {
    button.disabled = true;
    button.textContent = 'Chargement…';
    window.location.href = 'play.html';
  });
})();
