// THE BROWSER'S PHYSICAL LAYER. What the desktop RCA does with WASAPI, a webcam
// library and WebView2, the browser does: the microphone, the camera and the sound go through the
// Units of the browser (js/mpai-units.js, one file for every page of an App; never a device
// opened here), and the avatar is shown in its own page.
window.rca = (() => {
  const U = MpaiUnits, params = new URLSearchParams(location.search);

  // THE TIMES OF A TURN, in the console (the author, 2026/09/30: the MAS App answers
  // late - where do the seconds go?): the local clock, as the Service's trace has it.
  function stamp(what) {
    const d = new Date(), p = (n, w) => String(n).padStart(w, '0');
    console.log(`${p(d.getHours(), 2)}:${p(d.getMinutes(), 2)}:${p(d.getSeconds(), 2)}.${p(d.getMilliseconds(), 3)}  ${what}`);
  }

  // THE DEVICES THE USER CHOSE IN THALIA (APP-7): named by their label in the address of the App (?mic=..., ?cam=...); the Units find them. The default device when none is named or the one named is not there now.
  const listener = U.microphone.speechListener({ deviceLabel: params.get('mic'), log: stamp });

  // THE CLICK THAT OPENS THE WAY: the microphone may open only after the person has done something.
  const unlock = () => listener.unlock();

  // ONE SPOKEN TURN (Microphone Unit): begins with the second just heard, waits for speech if none has started, ends after a pause. 16 kHz, 16-bit mono PCM, base64 - what Speech Object
  // Acquisition produces; '!blocked' if the browser refuses the microphone, null if nobody spoke.
  const captureSpeech = () => listener.captureSpeech();
  const abandonCapture = () => listener.abandon();
  const microphoneState = () => listener.state();
  // brings an element right under the bar that stays at the top while its panel scrolls (the what-if of Company Performance Prediction)
  const showUnder = (id, bar) => { const e = document.getElementById(id), b = document.querySelector(bar); if (!e) return; e.style.scrollMarginTop = ((b?.offsetHeight || 0) + 8) + 'px'; e.scrollIntoView({ block: 'start', behavior: 'smooth' }); };

  // A FACE, FROM THE CAMERA (Camera Unit): one frame, as JPEG, base64; null when there is none; a request nobody answers does not hold the conversation (after waitMs, or on Stop, the turn goes on
  // without the face); '!blocked' if the browser refuses the camera.
  const captureFrame = waitMs => U.camera.captureFrame({ waitMs, deviceLabel: params.get('cam'), log: stamp });
  const abandonFrame = () => U.camera.abandon();

  // THE AVATAR: the same message the desktop sends it through WebView2.
  function present(faceDescriptorsJson, speechWavBase64, bodyDescriptorsJson) {
    if (speechWavBase64) {   // while she speaks, what the microphone hears is her: its length from the WAV's byte rate, and a moment for it to start and its echo to end
      const h = atob(speechWavBase64.slice(0, 64)), rate = [31, 30, 29, 28].reduce((n, i) => n * 256 + h.charCodeAt(i), 0);
      if (rate > 0) listener.ignoreUntil(performance.now() + speechWavBase64.length * 750 / rate + 300);
    }
    if (toThalia({ Kind: 'render', FaceDescriptors: faceDescriptorsJson || null, SpeechWavBase64: speechWavBase64 || '', BodyDescriptors: bodyDescriptorsJson || null })) return;
    const frame = document.getElementById('avatar');
    if (!frame || !frame.contentWindow) return;
    stamp(`present: to the avatar${speechWavBase64 ? ', with speech' : ''}`);
    frame.contentWindow.postMessage(
      { Kind: 'render', FaceDescriptors: faceDescriptorsJson || null, SpeechWavBase64: speechWavBase64 || '', BodyDescriptors: bodyDescriptorsJson || null },
      window.location.origin);
  }

  // STOP MUST STOP HER: the avatar's page plays her voice through the Units; it is told to be silent.
  function silence() {
    listener.ignoreUntil(performance.now() + 150);      // cut short: what follows is the person
    if (toThalia({ Kind: 'silence' })) return;
    const frame = document.getElementById('avatar');
    if (!frame || !frame.contentWindow) return;
    frame.contentWindow.postMessage({ Kind: 'silence' }, window.location.origin);      // the avatar's page cuts her voice and lets her mouth and body return to rest
    stamp('silence: the avatar stopped speaking');
  }

  // SPEECH TO HEAR, by itself (not the avatar's): a WAV played to its end (Loudspeaker Unit); the promise is kept when it has ended.
  function playWav(wavBase64) { stamp('playWav: speech to hear'); return U.loudspeaker.playWav(wavBase64); }

  // THE SCENE RENDERED AT THE HOST stays in the browser: it can be many minutes of sound, and passed through the page's own memory it ran out of it and stopped the App (2026-12-22).
  // renderScene asks for it ('' when there is something to play or it was stopped, else why not); playScene plays it; stopScene ends either.
  let rendering = null, sceneUrl = null;
  async function renderScene(url, scene) {
    stopScene();
    const mine = rendering = new AbortController();
    try {
      const r = await fetch(url, { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: scene, signal: mine.signal });
      if (!r.ok) return await r.text() || ('the host answered ' + r.status);
      const sound = await r.blob();
      if (!mine.signal.aborted) sceneUrl = URL.createObjectURL(sound);
      return '';
    } catch (e) { return mine.signal.aborted ? '' : e.message; }
  }
  function playScene() { stamp('playScene: the scene to hear'); return sceneUrl ? U.loudspeaker.playSound(sceneUrl) : null; }
  function stopScene() {
    if (rendering) { rendering.abort(); rendering = null; }
    U.loudspeaker.stopWav();
    if (sceneUrl) { URL.revokeObjectURL(sceneUrl); sceneUrl = null; }
  }

  function focus(id, all) { const e = document.getElementById(id); if (e) { e.focus(); if (all && e.select) e.select(); } }

  // THE PIXEL OF A PICTURE UNDER A CLICK: the picture's own pixels (X to the right, Y down), whatever size it is shown at; null outside it.
  function imagePoint(id, clientX, clientY) {
    const img = document.getElementById(id);
    if (!img || !img.naturalWidth) return null;
    const r = img.getBoundingClientRect();
    if (clientX < r.left || clientX > r.right || clientY < r.top || clientY > r.bottom) return null;
    return [(clientX - r.left) * img.naturalWidth / r.width, (clientY - r.top) * img.naturalHeight / r.height];
  }

  // PRESENT WHILE OPEN, GONE WHEN CLOSED. The Service counts this client while it
  // hears from it: a request every 30 seconds keeps it counted, and closing or
  // reloading the page says goodbye - with keepalive, so the request outlives the page.
  // THE CONTROLLER INSTANCES THIS PAGE HAS MADE and not yet deleted (MPAI-MAS V1.1, API 4.2). A page that is closed, or blanked by Thalia's Stop, runs no code of
  // its App's: they are deleted here, with keepalive, so that the requests outlive the page.
  const sessions = new Set();
  function session(path, open) { if (open) sessions.add(path); else sessions.delete(path); }
  window.addEventListener('pagehide', () => {
    for (const path of sessions) try { fetch(path, { method: 'DELETE', keepalive: true }); } catch (e) {}
    sessions.clear();
  });

  let presenceTimer = null;
  function presence(clientId) {
    const headers = { 'MPAI-Client': clientId };
    if (presenceTimer) clearInterval(presenceTimer);
    presenceTimer = setInterval(() => fetch('MPAI/AIFU/Status', { headers }).catch(() => {}), 30000);
    window.addEventListener('pagehide', () => {
      try { fetch('MPAI/AIFU/Leave', { method: 'POST', headers, keepalive: true }); } catch (e) {}
    });
  }

  // THE VIDEO ON THE STAGE tells how it ended through its frame's postMessage (stage-video.html); passed on to the client.
  let videoListener = null;
  function watchVideo(dotnet) {
    if (videoListener) window.removeEventListener('message', videoListener);
    videoListener = e => {
      if (e.origin === window.location.origin && e.data && e.data.Kind === 'stage-video') dotnet.invokeMethodAsync('VideoMessage', String(e.data.State));
    };
    window.addEventListener('message', videoListener);
  }

  // THE ELEMENT FILLS THE SCREEN (Esc leaves it).
  function fullScreen(id) {
    const e = document.getElementById(id);
    if (e && e.requestFullscreen) e.requestFullscreen().catch(err => console.error(err));
  }

  // AUDIO SCENE MANAGEMENT: the sound being played stops; and where a mouse or a finger is on the picture of the scene, in the picture's own units (a pointer pressed stays the picture's).
  const stopWav = () => U.loudspeaker.stopWav();
  function svgPoint(id, clientX, clientY, pointerId, type) {
    const svg = document.getElementById(id), m = svg && svg.getScreenCTM();
    if (!m) return null;
    if (type === 'pointerdown') { try { svg.setPointerCapture(pointerId); } catch (e) { } }
    const p = new DOMPoint(clientX, clientY).matrixTransform(m.inverse());
    return [p.x, p.y];
  }

  // IN THALIA, THE LADY IS IN THALIA'S PANE (2026-12-04): shown in Thalia, this page asks for her; where Thalia answers, what she is to say goes to her there, and this page draws no
  // avatar of its own. Thalia is this web application itself, or Thalia on this machine; nothing else may show this page (Content-Security-Policy).
  let thalia = null, paneVoice = null, words = null;
  const trusted = origin => origin === window.location.origin || /^https?:\/\/(localhost|127\.0\.0\.1)(:\d+)?$/.test(origin);
  function toThalia(message) { if (thalia) window.parent.postMessage({ Kind: 'thalia-lady', Message: message }, thalia); return !!thalia; }
  const sendWords = () => { if (thalia && words) window.parent.postMessage(words, thalia); };
  function paneWords(heard, answered, voice, canVoice, chosen, ask) { words = { Kind: 'thalia-words', Heard: heard, Answered: answered, Voice: voice, CanVoice: canVoice, Chosen: chosen !== false, Ask: !!ask }; sendWords(); }
  function paneListen(page) { paneVoice = page; }
  // TYPED LETTERS ARE FOR THALIA: one typed here, outside a box of this page, goes to her My Command
  if (window.parent !== window) window.addEventListener('keydown', e => {
    const t = e.target;
    if (e.key.length !== 1 || e.key === ' ' || e.metaKey || ((e.ctrlKey || e.altKey) && !e.getModifierState('AltGraph')) || /^(INPUT|TEXTAREA|SELECT)$/.test(t.tagName) || t.isContentEditable || !thalia) return;
    e.preventDefault(); e.stopImmediatePropagation();
    window.parent.postMessage({ type: 'thalia-key', key: e.key }, thalia);
  }, true);
  window.addEventListener('message', e => {
    if (e.source !== window.parent || window.parent === window || !trusted(e.origin) || !e.data) return;
    if (e.data.Kind === 'thalia-lady-here') { thalia = e.origin; document.body.classList.add('lady-in-pane'); sendWords(); }
    if (e.data.Kind === 'thalia-command' && paneVoice) paneVoice.invokeMethodAsync('PaneCommand', String(e.data.Text || ''));
    if (e.data.Kind === 'thalia-voice' && paneVoice) paneVoice.invokeMethodAsync('PaneVoice', !!e.data.On);
  });
  if (window.parent !== window) window.parent.postMessage({ Kind: 'thalia-lady-ask' }, '*');      // the question says nothing about the person

  // THE METAVERSE APPS' FIRST PAGE (2026-12-19): Start tells Thalia, which enters the MMM and shows the world in its place
  function mmmStart(app) { if (window.parent !== window) window.parent.postMessage({ type: 'mmm-intro-start', app }, '*'); }

  // THE SERVICE IS LOADING ITS MODELS (2027-01-02): said at the top of any page of an App while a request waits for it (Trouble.cs, WhileLoading)
  function loading(on) {
    let bar = document.getElementById('loadingbar');
    if (!on) { if (bar) bar.remove(); return; }
    if (bar) return;
    bar = document.createElement('div'); bar.id = 'loadingbar'; bar.setAttribute('role', 'status');
    bar.textContent = 'Model being loaded: Thalia has just been started. What you asked is done as soon as it is ready; you need not ask again.';
    document.body.appendChild(bar);
  }

  // a time as the person's own clock shows it (Health Back End, 2026-12-18)
  function localTime(iso) { return new Date(iso).toLocaleString([], { dateStyle: 'full', timeStyle: 'short' }); }
  function localInput(iso) { const d = new Date(iso), p = n => String(n).padStart(2, '0'); return d.getFullYear() + '-' + p(d.getMonth() + 1) + '-' + p(d.getDate()) + 'T' + p(d.getHours()) + ':' + p(d.getMinutes()); }
  function toUtc(local) { const t = Date.parse(local); return isNaN(t) ? '' : new Date(t).toISOString(); }
  return { session, loading, mmmStart, localTime, localInput, toUtc, paneWords, paneListen, stopWav, renderScene, playScene, stopScene, svgPoint, unlock, captureSpeech, abandonCapture, microphoneState, showUnder, captureFrame, abandonFrame, present, playWav, silence, focus, imagePoint, watchVideo, fullScreen, presence, stamp };
})();
