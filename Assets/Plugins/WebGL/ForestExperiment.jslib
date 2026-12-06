// Unity → web page calls for the Forest Guide XR experiment (see Assets/Scripts/Experience/ExperimentBridge.cs).
// The page defines window.ForestExperiment (web/site/src/experiment/UnityBridge.js); on any other page
// (e.g. play.html) these functions do nothing.
mergeInto(LibraryManager.library, {
  ForestExperiment_Call: function (namePtr, argumentPtr) {
    var name = UTF8ToString(namePtr);
    var argument = UTF8ToString(argumentPtr);
    var api = typeof window !== 'undefined' ? window.ForestExperiment : null;
    if (!api || typeof api[name] !== 'function') return;
    try { api[name](argument); }
    catch (error) { console.error('[ForestExperiment] ' + name + ' failed', error); }
  },

  ForestExperiment_GetGroup: function () {
    var api = typeof window !== 'undefined' ? window.ForestExperiment : null;
    var group = api && typeof api.getExperimentalGroup === 'function' ? String(api.getExperimentalGroup() || '') : '';
    var size = lengthBytesUTF8(group) + 1;
    var buffer = _malloc(size);
    stringToUTF8(group, buffer, size);
    return buffer;
  }
});
