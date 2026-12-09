/**
 * Local Zero-Dependency ASP.NET Core SignalR JSON Hub Protocol v1 WebSocket Client.
 * Bebas CDN luar — langsung berbicara protokol JSON SignalR resmi dengan /quiz/hubs/duel.
 */
(function (global) {
  'use strict';

  const RS = '\u001e';

  class SignalRLite {
    constructor(hubPath, tokenProvider) {
      this.hubPath = hubPath;
      this.tokenProvider = tokenProvider;
      this.ws = null;
      this.state = 'disconnected';
      this.handlers = new Map();
      this.stateListeners = [];
      this.pending = new Map();
      this.invSeq = 0;
      this.shouldReconnect = false;
      this.reconnectAttempt = 0;
      this.reconnectTimer = null;
      this.pingTimer = null;
      this.handshakeResolved = false;
    }

    on(eventName, cb) {
      const key = String(eventName).toLowerCase();
      if (!this.handlers.has(key)) this.handlers.set(key, []);
      this.handlers.get(key).push(cb);
      return this;
    }

    onStateChange(cb) {
      this.stateListeners.push(cb);
      return this;
    }

    _setState(next) {
      if (this.state === next) return;
      this.state = next;
      for (const fn of this.stateListeners) {
        try { fn(next); } catch { /* ignore */ }
      }
    }

    start() {
      this.shouldReconnect = true;
      this._clearTimers();
      const token = typeof this.tokenProvider === 'function' ? this.tokenProvider() : '';
      if (!token) {
        this._setState('disconnected');
        return;
      }

      this._setState(this.reconnectAttempt > 0 ? 'reconnecting' : 'connecting');
      const proto = location.protocol === 'https:' ? 'wss:' : 'ws:';
      const sep = this.hubPath.includes('?') ? '&' : '?';
      const url = `${proto}//${location.host}${this.hubPath}${sep}access_token=${encodeURIComponent(token)}`;

      try {
        this.ws = new WebSocket(url);
      } catch {
        this._scheduleReconnect();
        return;
      }

      this.handshakeResolved = false;

      this.ws.onopen = () => {
        this._sendRaw({ protocol: 'json', version: 1 });
      };

      this.ws.onmessage = (ev) => {
        const chunks = String(ev.data || '').split(RS).filter(Boolean);
        for (const chunk of chunks) {
          let msg;
          try { msg = JSON.parse(chunk); } catch { continue; }

          if (!this.handshakeResolved) {
            this.handshakeResolved = true;
            if (msg.error) {
              this.ws.close();
              return;
            }
            this.reconnectAttempt = 0;
            this._setState('connected');
            this._startPing();
            continue;
          }

          if (msg.type === 1 && msg.target) {
            const list = this.handlers.get(String(msg.target).toLowerCase()) || [];
            const args = Array.isArray(msg.arguments) ? msg.arguments : [];
            for (const fn of list) {
              try { fn(...args); } catch { /* ignore */ }
            }
          } else if (msg.type === 3 && msg.invocationId) {
            const entry = this.pending.get(msg.invocationId);
            if (entry) {
              this.pending.delete(msg.invocationId);
              if (msg.error) entry.reject(new Error(msg.error));
              else entry.resolve(msg.result);
            }
          } else if (msg.type === 7) {
            // Server close frame
            this.shouldReconnect = !msg.error;
            if (this.ws) this.ws.close();
          }
        }
      };

      this.ws.onerror = () => {
        /* onclose handles reconnection */
      };

      this.ws.onclose = () => {
        this._clearTimers();
        this._rejectAllPending('Koneksi real-time terputus.');
        this._setState('disconnected');
        if (this.shouldReconnect) this._scheduleReconnect();
      };
    }

    stop() {
      this.shouldReconnect = false;
      this._clearTimers();
      this._rejectAllPending('Koneksi dihentikan.');
      if (this.ws) {
        try { this.ws.close(); } catch { /* ignore */ }
        this.ws = null;
      }
      this._setState('disconnected');
    }

    invoke(target, ...args) {
      if (!this.ws || this.ws.readyState !== WebSocket.OPEN || !this.handshakeResolved) {
        return Promise.reject(new Error('Koneksi real-time sedang tidak terhubung.'));
      }
      const invocationId = `inv_${++this.invSeq}`;
      return new Promise((resolve, reject) => {
        const timer = setTimeout(() => {
          if (this.pending.delete(invocationId)) {
            reject(new Error('Permintaan real-time timeout.'));
          }
        }, 8000);
        this.pending.set(invocationId, {
          resolve: (val) => { clearTimeout(timer); resolve(val); },
          reject: (err) => { clearTimeout(timer); reject(err); }
        });
        this._sendRaw({ type: 1, invocationId, target, arguments: args });
      });
    }

    _sendRaw(obj) {
      if (this.ws && this.ws.readyState === WebSocket.OPEN) {
        this.ws.send(JSON.stringify(obj) + RS);
      }
    }

    _startPing() {
      this._clearPing();
      this.pingTimer = setInterval(() => {
        this._sendRaw({ type: 6 });
      }, 15000);
    }

    _clearPing() {
      if (this.pingTimer) {
        clearInterval(this.pingTimer);
        this.pingTimer = null;
      }
    }

    _scheduleReconnect() {
      if (!this.shouldReconnect) return;
      this.reconnectAttempt++;
      const delay = Math.min(15000, 1200 * Math.pow(1.6, Math.min(this.reconnectAttempt, 6)));
      this._setState('reconnecting');
      this.reconnectTimer = setTimeout(() => {
        if (this.shouldReconnect) this.start();
      }, delay);
    }

    _clearTimers() {
      this._clearPing();
      if (this.reconnectTimer) {
        clearTimeout(this.reconnectTimer);
        this.reconnectTimer = null;
      }
    }

    _rejectAllPending(reason) {
      for (const [, entry] of this.pending) {
        entry.reject(new Error(reason));
      }
      this.pending.clear();
    }
  }

  global.SignalRLite = SignalRLite;
})(window);
