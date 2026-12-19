var TakkyuuLibrary = {
  $TK: {
    PEER_PREFIX: 'takkyuu-swing-v1-',
    motionTarget: null,
    netTarget: null,
    hooked: false,
    permissionArmed: false,
    permissionBusy: false,
    motionListening: false,
    lastMotionTime: 0,
    gravity: null,
    copyText: null,
    copyRect: null,
    lastCopyTime: 0,
    wakeLock: null,
    peer: null,
    conn: null,
    joinTimer: 0,
    textCanvas: null,

    emit: function (target, method, value) {
      if (target) SendMessage(target, method, String(value));
    },

    // iOS Safari はユーザー操作のイベントハンドラ内でしか権限要求やコピーを許可しない。
    // Unity の uGUI イベントは次フレームで処理されて対象外になるため、document のイベントを直接受ける。
    hookGestures: function () {
      if (TK.hooked) return;
      TK.hooked = true;
      var handler = function (e) { TK.onGesture(e); };
      document.addEventListener('touchend', handler, { capture: true, passive: true });
      document.addEventListener('click', handler, { capture: true, passive: true });
      document.addEventListener('visibilitychange', function () {
        if (document.visibilityState === 'visible' && TK.motionListening) TK.keepAwake();
      });
      window.addEventListener('pagehide', function () { TK.closePeer(); });
    },

    onGesture: function (e) {
      TK.resumeAudio();
      if (TK.permissionArmed && !TK.permissionBusy) TK.requestMotion();
      if (TK.copyText && Date.now() - TK.lastCopyTime > 600) {
        var p = e.changedTouches && e.changedTouches.length ? e.changedTouches[0] : e;
        var canvas = document.querySelector('#unity-canvas') || document.querySelector('canvas');
        var r = canvas.getBoundingClientRect();
        var x = (p.clientX - r.left) / r.width;
        var y = 1 - (p.clientY - r.top) / r.height;
        var c = TK.copyRect;
        if (x >= c[0] && x <= c[2] && y >= c[1] && y <= c[3]) {
          TK.lastCopyTime = Date.now();
          TK.copy(TK.copyText);
        }
      }
    },

    resumeAudio: function () {
      try {
        // iOS のマナーモードでも効果音を鳴らす（対応する Safari のみ）
        if (navigator.audioSession) navigator.audioSession.type = 'playback';
        if (typeof WEBAudio !== 'undefined' && WEBAudio.audioContext && WEBAudio.audioContext.state !== 'running') {
          WEBAudio.audioContext.resume();
        }
      } catch (err) { console.warn(err); }
    },

    keepAwake: function () {
      if (!navigator.wakeLock) return;
      navigator.wakeLock.request('screen').then(function (lock) { TK.wakeLock = lock; }, function () {});
    },

    requestMotion: function () {
      TK.permissionBusy = true;
      TK.keepAwake();
      var finish = function (result) {
        TK.permissionBusy = false;
        if (result === 'granted') {
          TK.permissionArmed = false;
          TK.listenMotion();
        }
        TK.emit(TK.motionTarget, 'OnMotionPermission', result);
      };
      if (typeof DeviceMotionEvent === 'undefined') {
        finish(window.isSecureContext ? 'unsupported' : 'insecure');
      } else if (typeof DeviceMotionEvent.requestPermission === 'function') {
        DeviceMotionEvent.requestPermission().then(finish, function (err) {
          console.warn(err);
          finish('denied');
        });
      } else {
        finish('granted');
      }
    },

    listenMotion: function () {
      if (TK.motionListening) return;
      TK.motionListening = true;
      window.addEventListener('devicemotion', function (e) { TK.onMotion(e); });
    },

    onMotion: function (e) {
      var now = performance.now();
      var dt = TK.lastMotionTime ? Math.min((now - TK.lastMotionTime) / 1000, 0.1) : 0;
      var a = e.acceleration;
      var x, y, z;
      if (a && typeof a.x === 'number' && typeof a.y === 'number' && typeof a.z === 'number') {
        x = a.x; y = a.y; z = a.z;
      } else {
        // 重力除外値がない端末: ローパスで推定した重力を差し引く簡易ハイパスフィルタ
        var g = e.accelerationIncludingGravity;
        if (!g || typeof g.x !== 'number') return;
        if (!TK.gravity) TK.gravity = [g.x, g.y, g.z];
        var k = 0.3 / (0.3 + dt);
        TK.gravity[0] = k * TK.gravity[0] + (1 - k) * g.x;
        TK.gravity[1] = k * TK.gravity[1] + (1 - k) * g.y;
        TK.gravity[2] = k * TK.gravity[2] + (1 - k) * g.z;
        x = g.x - TK.gravity[0];
        y = g.y - TK.gravity[1];
        z = g.z - TK.gravity[2];
      }
      TK.lastMotionTime = now;
      TK.emit(TK.motionTarget, 'OnMotionSample',
        x.toFixed(3) + ',' + y.toFixed(3) + ',' + z.toFixed(3) + ',' + dt.toFixed(4));
    },

    copy: function (text) {
      var done = function (ok) { TK.emit(TK.netTarget, 'OnUrlCopied', ok ? '1' : '0'); };
      var fallback = function () {
        var area = document.createElement('textarea');
        area.value = text;
        area.style.cssText = 'position:fixed;top:0;left:0;opacity:0;font-size:16px';
        document.body.appendChild(area);
        area.focus();
        area.setSelectionRange(0, text.length);
        var ok = false;
        try { ok = document.execCommand('copy'); } catch (err) { console.warn(err); }
        document.body.removeChild(area);
        done(ok);
      };
      if (navigator.clipboard && navigator.clipboard.writeText) {
        navigator.clipboard.writeText(text).then(function () { done(true); }, fallback);
      } else {
        fallback();
      }
    },

    closePeer: function () {
      clearTimeout(TK.joinTimer);
      var peer = TK.peer;
      TK.peer = null;
      TK.conn = null;
      if (peer) peer.destroy();
    },

    createPeer: function (id) {
      TK.closePeer();
      if (typeof Peer === 'undefined') {
        TK.emit(TK.netTarget, 'OnNetError', 'peerjs-not-loaded');
        return null;
      }
      var peer = id ? new Peer(id, { debug: 1 }) : new Peer({ debug: 1 });
      TK.peer = peer;
      peer.on('error', function (err) {
        if (TK.peer !== peer) return;
        TK.emit(TK.netTarget, 'OnNetError', err.type || 'unknown');
      });
      // シグナリングサーバーから切れても P2P 接続は生きているため、再入室用に再接続だけ試みる
      peer.on('disconnected', function () {
        setTimeout(function () {
          if (TK.peer === peer && !peer.destroyed && peer.disconnected) peer.reconnect();
        }, 1500);
      });
      return peer;
    },

    bindConnection: function (peer, conn) {
      conn.on('open', function () {
        if (TK.peer !== peer) return;
        if (TK.conn && TK.conn !== conn && TK.conn.open) {
          conn.send('{"type":"full"}');
          setTimeout(function () { conn.close(); }, 500);
          return;
        }
        clearTimeout(TK.joinTimer);
        TK.conn = conn;
        TK.emit(TK.netTarget, 'OnNetConnected', '');
      });
      conn.on('data', function (data) {
        if (TK.conn === conn) TK.emit(TK.netTarget, 'OnNetMessage', data);
      });
      conn.on('close', function () {
        if (TK.conn !== conn) return;
        TK.conn = null;
        TK.emit(TK.netTarget, 'OnNetClosed', '');
      });
      conn.on('error', function (err) { console.warn(err); });
    }
  },

  TK_MotionInit: function (targetPtr) {
    TK.motionTarget = UTF8ToString(targetPtr);
    TK.hookGestures();
  },

  TK_MotionArm: function (armed) {
    TK.permissionArmed = !!armed;
  },

  TK_Vibrate: function (ms) {
    if (navigator.vibrate) navigator.vibrate(ms);
  },

  TK_NetInit: function (targetPtr) {
    TK.netTarget = UTF8ToString(targetPtr);
    TK.hookGestures();
  },

  TK_NetHost: function (roomPtr) {
    var room = UTF8ToString(roomPtr);
    var peer = TK.createPeer(TK.PEER_PREFIX + room);
    if (!peer) return;
    var announced = false;
    peer.on('open', function () {
      if (TK.peer !== peer || announced) return;
      announced = true;
      TK.emit(TK.netTarget, 'OnRoomReady', room);
    });
    peer.on('connection', function (conn) { TK.bindConnection(peer, conn); });
  },

  TK_NetJoin: function (roomPtr) {
    var room = UTF8ToString(roomPtr);
    var peer = TK.createPeer(null);
    if (!peer) return;
    var started = false;
    TK.joinTimer = setTimeout(function () {
      if (TK.peer === peer && !TK.conn) TK.emit(TK.netTarget, 'OnNetError', 'timeout');
    }, 20000);
    peer.on('open', function () {
      if (TK.peer !== peer || started) return;
      started = true;
      TK.bindConnection(peer, peer.connect(TK.PEER_PREFIX + room, { reliable: true, serialization: 'json' }));
    });
  },

  TK_NetSend: function (jsonPtr) {
    if (TK.conn && TK.conn.open) TK.conn.send(UTF8ToString(jsonPtr));
  },

  TK_NetDropConnection: function () {
    var conn = TK.conn;
    TK.conn = null;
    if (conn) conn.close();
  },

  TK_NetClose: function () {
    TK.closePeer();
  },

  TK_SetCopyArea: function (textPtr, xMin, yMin, xMax, yMax) {
    var text = UTF8ToString(textPtr);
    TK.copyText = text || null;
    TK.copyRect = [xMin, yMin, xMax, yMax];
  },

  TK_GetRoomParam: function () {
    var room = new URLSearchParams(window.location.search).get('room') || '';
    return TK_AllocString(/^[0-9]{4}$/.test(room) ? room : '');
  },

  TK_GetPageUrl: function () {
    return TK_AllocString(window.location.origin + window.location.pathname);
  },

  $TK_AllocString: function (text) {
    var size = lengthBytesUTF8(text) + 1;
    var buffer = _malloc(size);
    stringToUTF8(text, buffer, size);
    return buffer;
  },

  // WebGL には OS フォントのフォールバックがなく日本語が表示できないため、ブラウザの 2D Canvas で描画した画素を渡す
  TK_RenderText: function (textPtr, width, height, fontPx, minFontPx, bold, alignX, alignY, lineSpacing, outPtr) {
    var text = UTF8ToString(textPtr);
    var canvas = TK.textCanvas || (TK.textCanvas = document.createElement('canvas'));
    canvas.width = width;
    canvas.height = height;
    var ctx = canvas.getContext('2d', { willReadFrequently: true });
    var lines, lineHeight;
    for (var size = fontPx; ; size = Math.max(minFontPx, size * 0.92)) {
      ctx.font = (bold ? '700 ' : '400 ') + size + 'px "Hiragino Sans","Noto Sans CJK JP","Noto Sans JP","Yu Gothic",sans-serif';
      lineHeight = size * 1.2 * lineSpacing;
      lines = [];
      var paragraphs = text.split('\n');
      for (var i = 0; i < paragraphs.length; i++) {
        var line = '';
        var chars = Array.from(paragraphs[i]);
        for (var j = 0; j < chars.length; j++) {
          if (line && ctx.measureText(line + chars[j]).width > width) {
            lines.push(line);
            line = '';
          }
          line += chars[j];
        }
        lines.push(line);
      }
      var wrapped = lines.length > paragraphs.length;
      var fits = lines.length * lineHeight <= height + 1 && !(wrapped && minFontPx < fontPx);
      if (fits || size <= minFontPx) break;
    }
    ctx.fillStyle = '#fff';
    ctx.textBaseline = 'middle';
    ctx.textAlign = alignX === 0 ? 'left' : alignX === 1 ? 'center' : 'right';
    var px = alignX === 0 ? 0 : alignX === 1 ? width / 2 : width;
    var top = (height - lines.length * lineHeight) * alignY / 2;
    for (var n = 0; n < lines.length; n++) ctx.fillText(lines[n], px, top + lineHeight * (n + 0.5));

    var src = ctx.getImageData(0, 0, width, height).data;
    var row = width * 4;
    for (var y = 0; y < height; y++) {
      var from = (height - 1 - y) * row;
      var to = outPtr + y * row;
      for (var k = 0; k < row; k += 4) {
        HEAPU8[to + k] = 255;
        HEAPU8[to + k + 1] = 255;
        HEAPU8[to + k + 2] = 255;
        HEAPU8[to + k + 3] = src[from + k + 3];
      }
    }
  },
  TK_GetRoomParam__deps: ['$TK_AllocString'],
  TK_GetPageUrl__deps: ['$TK_AllocString']
};

autoAddDeps(TakkyuuLibrary, '$TK');
mergeInto(LibraryManager.library, TakkyuuLibrary);
