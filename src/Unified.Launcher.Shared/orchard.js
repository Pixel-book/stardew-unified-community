// One offline loop for the launcher's lifetime. The game owns its own mixer.
// Discard the decoded buffer when hidden or muted, including during async startup.
window.createOrchardMusic = function(report) {
  const source = document.getElementById('orchard-track');
  let active = null, volume = 0, inGame = false, disposed = false;

  function status(player) {
    if (active !== player || !player.ready) return;
    report(player.context.state === 'running' ? 'playing' : 'waiting');
  }
  function fade(player, value, seconds) {
    const now = player.context.currentTime;
    const param = player.gain.gain;
    param.cancelScheduledValues(now);
    param.setValueAtTime(param.value, now);
    param.linearRampToValueAtTime(value, now + seconds);
  }
  function stop(immediate) {
    const old = active;
    active = null;
    if (!old) return;
    old.context.onstatechange = null;
    function close() {
      try { old.node?.stop(); } catch {}
      old.context.close().catch(() => {});
    }
    if (!immediate && old.ready && old.context.state === 'running') {
      fade(old, 0, 0.055);
      old.node.stop(old.context.currentTime + 0.065);
      setTimeout(close, 85);
    } else close();
  }
  function unlock() {
    const p = active;
    // A host may require a real click/keypress before it can output sound.
    if (p && p.context.state !== 'running') p.context.resume().catch(() => {});
  }
  async function sync() {
    if (disposed) return;
    if (!volume || inGame || document.hidden) {
      stop(document.hidden || inGame);
      report(volume ? 'paused' : 'muted');
      return;
    }
    if (active) {
      if (active.ready) fade(active, volume / 100, .09);
      unlock();
      return;
    }
    let player;
    try {
      report('loading');
      const Audio = window.AudioContext || window.webkitAudioContext;
      const context = new Audio({latencyHint:'playback'});
      active = player = {context};
      context.onstatechange = () => status(player);
      unlock();
      const binary = atob(source.textContent);
      const data = new Uint8Array(binary.length);
      for (let i=0; i<binary.length; i++) data[i] = binary.charCodeAt(i);
      const buffer = await context.decodeAudioData(data.buffer);
      if (player !== active) return;
      const gain = player.gain = context.createGain();
      gain.gain.value = 0;
      gain.connect(context.destination);
      const node = player.node = context.createBufferSource();
      node.buffer = buffer;
      node.loop = true;
      node.connect(gain);
      node.start();
      player.ready = true;
      fade(player, volume / 100, .36);
      status(player);
    } catch {
      if (player && player !== active) return;
      stop(true);
      report('unavailable');
    }
  }
  document.addEventListener('visibilitychange', sync);
  document.addEventListener('pointerdown', unlock, true);
  document.addEventListener('keydown', unlock, true);
  return {
    update(value, playing) { volume = value; inGame = playing; sync(); },
    dispose() {
      disposed = true;
      document.removeEventListener('visibilitychange', sync);
      document.removeEventListener('pointerdown', unlock, true);
      document.removeEventListener('keydown', unlock, true);
      stop(true);
    }
  };
};
