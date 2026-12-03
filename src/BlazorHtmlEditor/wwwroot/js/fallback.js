export const LARGE_VALUE_BYTES = 16 * 1024;

export const encoder = new TextEncoder();
const decoder = new TextDecoder('utf-8', { ignoreBOM: true });

const registry = new Map();
const pendingCreates = new Set();
const pendingDisposals = new Set();

export function analyze(text) {
  const bom = text.length > 0 && text.charCodeAt(0) === 0xfeff;
  const body = bom ? text.slice(1) : text;
  let crlf = 0;
  let lf = 0;
  let cr = 0;
  for (let i = 0; i < body.length; i++) {
    const c = body.charCodeAt(i);
    if (c === 13) {
      if (body.charCodeAt(i + 1) === 10) {
        crlf++;
        i++;
      } else {
        cr++;
      }
    } else if (c === 10) {
      lf++;
    }
  }
  const kinds = (crlf > 0 ? 1 : 0) + (lf > 0 ? 1 : 0) + (cr > 0 ? 1 : 0);
  return { bom, body, eol: crlf > lf ? '\r\n' : '\n', mixed: kinds > 1 || cr > 0 };
}

function stripBom(text) {
  return text.replace(/\uFEFF/g, '');
}

export function toTextarea(body) {
  return body.replace(/\r\n?/g, '\n');
}

export function restoreFromTextarea(value, fmt) {
  const lf = value.replace(/\r\n?/g, '\n');
  return (fmt.bom ? '﻿' : '') + (fmt.eol === '\r\n' ? lf.replace(/\n/g, '\r\n') : lf);
}

export function isLarge(text) {
  if (text.length > LARGE_VALUE_BYTES) {
    return true;
  }
  return encoder.encode(JSON.stringify(text)).length > LARGE_VALUE_BYTES;
}

export async function readStreamText(streamRef) {
  const buffer = await streamRef.arrayBuffer();
  return decoder.decode(buffer);
}

export async function createInstance(id, factory, valueStream, options) {
  if (pendingDisposals.delete(id)) {
    return null;
  }
  pendingCreates.add(id);
  try {
    const opts = { ...options };
    if (valueStream) {
      opts.value = await readStreamText(valueStream);
    }
    if (pendingDisposals.has(id)) {
      return null;
    }
    const instance = factory(opts);
    registry.set(id, instance);
    instance.id = id;
    return instance;
  } finally {
    pendingCreates.delete(id);
    pendingDisposals.delete(id);
  }
}

export function create(id, root, host, textarea, dotnet, options, valueStream) {
  return createInstance(id, (opts) => new TextInstance(root, textarea, dotnet, opts), valueStream, options);
}

export function disposeInstance(id) {
  const instance = registry.get(id);
  if (instance) {
    instance.dispose();
    return;
  }
  pendingDisposals.add(id);
}

export function transportStats() {
  let timers = 0;
  let textareaListeners = 0;
  let snapshots = 0;
  for (const instance of registry.values()) {
    timers += instance.activeTimers();
    textareaListeners += instance.listening ? 1 : 0;
    snapshots += instance.snapshots.size;
  }
  return {
    instances: registry.size,
    pendingCreates: pendingCreates.size,
    pendingDisposals: pendingDisposals.size,
    timers,
    textareaListeners,
    snapshots,
  };
}

export function __bheStats() {
  return transportStats();
}

export function liveInstances() {
  return registry.values();
}

export class TextInstance {
  constructor(root, textarea, dotnet, options) {
    this.id = null;
    this.root = root;
    this.textarea = textarea || null;
    this.dotnet = dotnet;
    this.options = options;
    this.state = 'fallback';
    this.value = options.value ?? '';
    this.fmt = analyze(this.value);
    this.writeSeq = options.writeSeq ?? 0;
    this.rev = 0;
    this.ackRev = 0;
    this.timer = 0;
    this.inflight = false;
    this.lastEditAt = 0;
    this.editSignalled = false;
    this.snapshots = new Map();
    this.listening = false;
    this.onTextareaInput = () => this.changed();
    if (this.textarea) {
      const expected = toTextarea(this.fmt.body);
      const current = this.textarea.value;
      if (current !== expected && stripBom(current) === stripBom(expected)) {
        this.textarea.value = expected;
      }
      this.textarea.addEventListener('input', this.onTextareaInput);
      this.listening = true;
      this.applyFallback(false);
    }
  }

  activeTimers() {
    return this.timer ? 1 : 0;
  }

  detachTextarea() {
    if (this.textarea && this.listening) {
      this.textarea.removeEventListener('input', this.onTextareaInput);
    }
    this.listening = false;
  }

  applyFallback(writeValue) {
    const ta = this.textarea;
    if (!ta) {
      return;
    }
    if (writeValue) {
      ta.value = toTextarea(this.fmt.body);
    }
    ta.readOnly = !!this.options.readOnly || this.fmt.mixed;
  }

  read() {
    if (this.textarea) {
      const current = this.textarea.value;
      if (current === toTextarea(this.fmt.body)) {
        return this.value;
      }
      return restoreFromTextarea(current, this.fmt);
    }
    return this.value;
  }

  changed() {
    if (this.state === 'disposed') {
      return;
    }
    this.rev++;
    this.lastEditAt = performance.now();
    if (!this.editSignalled) {
      this.editSignalled = true;
      this.call('OnEdited');
    }
    this.schedule();
    this.afterChange();
  }

  afterChange() {
  }

  schedule() {
    clearTimeout(this.timer);
    const delay = Math.max(0, this.options.debounceMs ?? 300);
    this.timer = setTimeout(() => {
      this.timer = 0;
      this.notify();
    }, delay);
  }

  sinceEdit() {
    return this.lastEditAt ? Math.max(0, Math.round(performance.now() - this.lastEditAt)) : 0;
  }

  async notify() {
    if (this.state === 'disposed' || this.inflight || this.rev === this.ackRev) {
      return;
    }
    const rev = this.rev;
    const seq = this.writeSeq;
    const text = this.read();
    const large = isLarge(text);
    this.keepSnapshot(rev, large ? text : undefined);
    this.editSignalled = false;
    this.inflight = true;
    let delivered = false;
    try {
      await this.dotnet.invokeMethodAsync('OnChanged', seq, rev, large ? null : text, this.sinceEdit());
      delivered = true;
    } catch {
    } finally {
      this.inflight = false;
    }
    if (this.state === 'disposed') {
      return;
    }
    if (delivered) {
      this.acknowledge(rev);
    } else {
      this.snapshots.delete(rev);
    }
    if (this.rev !== this.ackRev && this.rev !== rev && !this.timer) {
      this.schedule();
    }
  }

  keepSnapshot(rev, text) {
    for (const [key, entry] of Array.from(this.snapshots.entries())) {
      if (!entry.pinned) {
        this.snapshots.delete(key);
      }
    }
    if (text !== undefined) {
      this.snapshots.set(rev, { text, pinned: true });
    }
  }

  acknowledge(rev) {
    if (rev > this.ackRev) {
      this.ackRev = rev;
    }
    for (const key of Array.from(this.snapshots.keys())) {
      if (key <= this.ackRev) {
        this.snapshots.delete(key);
      }
    }
  }

  call(method, ...args) {
    if (this.state === 'disposed' || !this.dotnet) {
      return;
    }
    try {
      const pending = this.dotnet.invokeMethodAsync(method, ...args);
      if (pending && typeof pending.catch === 'function') {
        pending.catch(() => {});
      }
    } catch {
    }
  }

  getInfo() {
    const text = this.read();
    return isLarge(text) ? { text: null } : { text };
  }

  readStream(rev) {
    const snapshot = this.snapshots.get(rev);
    if (snapshot === undefined) {
      throw new Error(`Revision ${rev} is not available.`);
    }
    snapshot.pinned = false;
    return encoder.encode(snapshot.text);
  }

  readCurrentStream() {
    return encoder.encode(this.read());
  }

  flush(knownRev) {
    clearTimeout(this.timer);
    this.timer = 0;
    const seq = this.writeSeq;
    const rev = this.rev;
    if (rev === knownRev) {
      this.acknowledge(rev);
      return { seq, rev, changed: false, text: null, sinceEditMs: this.sinceEdit() };
    }
    const text = this.read();
    const large = isLarge(text);
    this.keepSnapshot(rev, large ? text : undefined);
    this.editSignalled = false;
    return { seq, rev, changed: true, text: large ? null : text, sinceEditMs: this.sinceEdit() };
  }

  async setValueStream(seq, streamRef) {
    const text = await readStreamText(streamRef);
    this.setValue(seq, text);
  }

  setValue(seq, text) {
    if (this.state === 'disposed' || seq <= this.writeSeq) {
      return;
    }
    this.writeSeq = seq;
    clearTimeout(this.timer);
    this.timer = 0;
    this.snapshots.clear();
    this.ackRev = this.rev;
    const value = text ?? '';
    this.value = value;
    this.applyValue(analyze(value));
  }

  applyValue(fmt) {
    this.fmt = fmt;
    this.applyFallback(true);
  }

  insert(text) {
    if (this.state === 'disposed' || this.options.readOnly) {
      return false;
    }
    const ta = this.textarea;
    if (!ta || ta.readOnly) {
      return false;
    }
    const start = ta.selectionStart ?? ta.value.length;
    const end = ta.selectionEnd ?? start;
    ta.setRangeText(toTextarea(text), start, end, 'end');
    this.changed();
    return true;
  }

  focus() {
    if (this.textarea) {
      this.textarea.focus();
    }
  }

  async format() {
    return false;
  }

  update(options) {
    if (this.state === 'disposed') {
      return;
    }
    this.options = { ...this.options, ...options };
    this.applyFallback(false);
  }

  setPlaceholders() {
  }

  dispose() {
    if (this.state === 'disposed') {
      return;
    }
    this.state = 'disposed';
    clearTimeout(this.timer);
    this.timer = 0;
    this.detachTextarea();
    this.snapshots.clear();
    this.dotnet = null;
    this.textarea = null;
    this.root = null;
    if (this.id !== null && registry.get(this.id) === this) {
      registry.delete(this.id);
    }
  }
}
