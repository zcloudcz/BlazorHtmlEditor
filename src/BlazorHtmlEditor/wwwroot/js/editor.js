import { monacoManifest } from './monaco-manifest.js';
import { registerRazorLanguage, razorLanguageId } from './razor-language.js';

const LARGE_VALUE_BYTES = 16 * 1024;
const MARKER_DELAY_MS = 500;
const MARKER_OWNER = 'blazorhtmleditor.placeholders';
const MAX_MARKERS = 1000;
const PREVIEW_CSP = "default-src 'none'; img-src https: data:; style-src 'unsafe-inline'; font-src https: data:";

const encoder = new TextEncoder();
const decoder = new TextDecoder('utf-8', { ignoreBOM: true });
const instances = new Set();
const placeholderModels = new Map();
const completionProviders = new Map();

let monacoInstance = null;
let monacoPromise = null;
let ownAmd = null;
let themeMode = 'vs';
let themeQuery = null;
let themeListener = null;

export function localMonacoBase() {
  return new URL(`../monaco/${monacoManifest.version}/`, import.meta.url).href;
}

export function monacoVersion() {
  return monacoManifest.version;
}

export async function create(root, host, textarea, dotnet, options, valueStream) {
  const opts = { ...options };
  if (valueStream) {
    opts.value = await readStreamText(valueStream);
  }
  return new EditorInstance(root, host, textarea, dotnet, opts);
}

export function setPreview(iframe, html) {
  if (!iframe) {
    return;
  }
  iframe.srcdoc = buildPreviewDocument(html ?? '');
}

export function buildPreviewDocument(html) {
  const doc = new DOMParser().parseFromString(html, 'text/html');
  for (const meta of Array.from(doc.querySelectorAll('meta[http-equiv]'))) {
    const kind = (meta.getAttribute('http-equiv') || '').trim().toLowerCase();
    if (kind === 'refresh') {
      meta.remove();
    }
  }
  const csp = doc.createElement('meta');
  csp.setAttribute('http-equiv', 'Content-Security-Policy');
  csp.setAttribute('content', PREVIEW_CSP);
  const base = doc.createElement('base');
  base.setAttribute('target', '_blank');
  doc.head.prepend(csp, base);
  return serializeDoctype(doc.doctype) + doc.documentElement.outerHTML;
}

function serializeDoctype(doctype) {
  if (!doctype) {
    return '';
  }
  let text = `<!DOCTYPE ${doctype.name}`;
  if (doctype.publicId) {
    text += ` PUBLIC "${doctype.publicId}"`;
    if (doctype.systemId) {
      text += ` "${doctype.systemId}"`;
    }
  } else if (doctype.systemId) {
    text += ` SYSTEM "${doctype.systemId}"`;
  }
  return text + '>';
}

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

function toTextarea(body) {
  return body.replace(/\r\n?/g, '\n');
}

function restoreFromTextarea(value, fmt) {
  const lf = value.replace(/\r\n?/g, '\n');
  return (fmt.bom ? '﻿' : '') + (fmt.eol === '\r\n' ? lf.replace(/\n/g, '\r\n') : lf);
}

function isLarge(text) {
  if (text.length > LARGE_VALUE_BYTES) {
    return true;
  }
  return encoder.encode(JSON.stringify(text)).length > LARGE_VALUE_BYTES;
}

async function readStreamText(streamRef) {
  const buffer = await streamRef.arrayBuffer();
  return decoder.decode(buffer);
}

function escapeRegex(text) {
  return text.replace(/[.*+?^${}()|[\]\\]/g, '\\$&');
}

function errorMessage(error) {
  if (error && typeof error.message === 'string') {
    return error.message;
  }
  return String(error);
}

function languageId(language) {
  switch ((language || 'html').toLowerCase()) {
    case 'razor':
      return razorLanguageId;
    case 'plaintext':
      return 'plaintext';
    default:
      return 'html';
  }
}

function isCompatibleMonaco(m) {
  return !!(
    m &&
    m.editor &&
    typeof m.editor.create === 'function' &&
    typeof m.editor.createModel === 'function' &&
    typeof m.editor.setModelMarkers === 'function' &&
    typeof m.editor.setTheme === 'function' &&
    m.editor.EndOfLinePreference &&
    m.editor.EndOfLineSequence &&
    m.languages &&
    typeof m.languages.registerCompletionItemProvider === 'function' &&
    typeof m.languages.setMonarchTokensProvider === 'function'
  );
}

function loadMonaco(baseUrl) {
  if (monacoInstance) {
    return Promise.resolve(monacoInstance);
  }
  if (!monacoPromise) {
    monacoPromise = loadMonacoCore(baseUrl).then(
      (m) => {
        monacoInstance = m;
        return m;
      },
      (e) => {
        monacoPromise = null;
        throw e;
      },
    );
  }
  return monacoPromise;
}

async function loadMonacoCore(baseUrl) {
  if (isCompatibleMonaco(globalThis.monaco)) {
    return globalThis.monaco;
  }
  const base = new URL(baseUrl || localMonacoBase(), document.baseURI).href.replace(/\/?$/, '/');
  const vs = base + 'vs';
  const previousRequire = Object.getOwnPropertyDescriptor(globalThis, 'require');
  const previousDefine = Object.getOwnPropertyDescriptor(globalThis, 'define');
  const foreignMonacoLoader = !ownAmd && typeof globalThis.AMDLoader !== 'undefined';
  try {
    if (ownAmd) {
      globalThis.require = ownAmd.require;
      globalThis.define = ownAmd.define;
    } else if (!foreignMonacoLoader) {
      clearGlobal('require');
      clearGlobal('define');
      await injectScript(`${vs}/loader.js`);
      if (typeof globalThis.require === 'function' && typeof globalThis.define === 'function') {
        ownAmd = { require: globalThis.require, define: globalThis.define };
        ownAmd.require.config({ paths: { vs } });
      }
    }
    const amdRequire = globalThis.require;
    if (typeof amdRequire !== 'function' || typeof amdRequire.config !== 'function') {
      throw new Error('The Monaco AMD loader did not initialize.');
    }
    const modules = ['vs/editor/editor.main', ...(foreignMonacoLoader ? [] : monacoManifest.preload)];
    await new Promise((resolve, reject) => amdRequire(modules, resolve, reject));
  } finally {
    restoreGlobal('require', previousRequire);
    restoreGlobal('define', previousDefine);
  }
  const m = globalThis.monaco;
  if (!isCompatibleMonaco(m)) {
    throw new Error('Monaco loaded but the global monaco API is missing or incompatible.');
  }
  if (!foreignMonacoLoader) {
    configureWorkers(vs);
  }
  return m;
}

function clearGlobal(name) {
  try {
    if (delete globalThis[name]) {
      return;
    }
  } catch {
  }
  globalThis[name] = undefined;
}

function restoreGlobal(name, descriptor) {
  if (!descriptor) {
    clearGlobal(name);
    return;
  }
  try {
    Object.defineProperty(globalThis, name, descriptor);
  } catch {
    globalThis[name] = descriptor.get ? descriptor.get.call(globalThis) : descriptor.value;
  }
}

function injectScript(src) {
  return new Promise((resolve, reject) => {
    const script = document.createElement('script');
    script.src = src;
    script.async = true;
    script.dataset.blazorhtmleditor = 'monaco-loader';
    script.onload = () => resolve();
    script.onerror = () => {
      script.remove();
      reject(new Error(`Failed to load ${src}`));
    };
    document.head.appendChild(script);
  });
}

function workerAsset(label) {
  const w = monacoManifest.workers;
  if ((label === 'html' || label === 'handlebars' || label === 'razor') && w.html) {
    return w.html;
  }
  return w.editor;
}

function configureWorkers(vs) {
  const workerUrl = (label) => `${vs}/${workerAsset(label)}`;
  globalThis.MonacoEnvironment = {
    getWorkerUrl: (_moduleId, label) => workerUrl(label),
    getWorker: (_moduleId, label) => {
      const url = workerUrl(label);
      if (new URL(url).origin === globalThis.location.origin) {
        return new Worker(url, { name: label });
      }
      const wrapper = new URL('./worker.js', import.meta.url);
      wrapper.searchParams.set('url', url);
      return new Worker(wrapper.href, { name: label });
    },
  };
}

function applyTheme(monaco, mode) {
  themeMode = mode || 'vs';
  if (themeMode === 'auto') {
    if (!themeQuery && typeof globalThis.matchMedia === 'function') {
      themeQuery = globalThis.matchMedia('(prefers-color-scheme: dark)');
      themeListener = () => {
        if (themeMode === 'auto' && monacoInstance) {
          monacoInstance.editor.setTheme(themeQuery.matches ? 'vs-dark' : 'vs');
        }
      };
      themeQuery.addEventListener('change', themeListener);
    }
    monaco.editor.setTheme(themeQuery && themeQuery.matches ? 'vs-dark' : 'vs');
  } else {
    monaco.editor.setTheme(themeMode === 'vs-dark' ? 'vs-dark' : 'vs');
  }
}

function ensureCompletionProvider(monaco, language, trigger) {
  let entry = completionProviders.get(language);
  if (entry && (!trigger || entry.triggers.has(trigger))) {
    return;
  }
  const triggers = new Set(entry ? entry.triggers : []);
  if (trigger) {
    triggers.add(trigger);
  }
  if (entry) {
    entry.registration.dispose();
  }
  const registration = monaco.languages.registerCompletionItemProvider(language, {
    triggerCharacters: Array.from(triggers),
    provideCompletionItems(model, position) {
      const owner = placeholderModels.get(model.uri.toString());
      return owner ? owner.completions(model, position) : { suggestions: [] };
    },
  });
  completionProviders.set(language, { registration, triggers });
}

function releaseShared() {
  for (const entry of completionProviders.values()) {
    entry.registration.dispose();
  }
  completionProviders.clear();
  if (themeQuery && themeListener) {
    themeQuery.removeEventListener('change', themeListener);
  }
  themeQuery = null;
  themeListener = null;
}

function editorOptions(o) {
  return {
    readOnly: !!o.readOnly,
    minimap: { enabled: !!o.minimap },
    wordWrap: o.wordWrap ? 'on' : 'off',
    lineNumbers: o.lineNumbers ? 'on' : 'off',
    fontSize: o.fontSize || 14,
    ariaLabel: o.ariaLabel || '',
    automaticLayout: true,
    scrollBeyondLastLine: false,
    fixedOverflowWidgets: true,
    formatOnPaste: false,
    formatOnType: false,
    autoIndent: 'keep',
    trimAutoWhitespace: false,
    autoClosingBrackets: 'never',
    autoClosingQuotes: 'never',
    autoClosingComments: 'never',
    autoClosingDelete: 'never',
    autoClosingOvertype: 'never',
    autoSurround: 'never',
    linkedEditing: false,
    quickSuggestions: false,
    wordBasedSuggestions: 'off',
    suggestOnTriggerCharacters: true,
    acceptSuggestionOnCommitCharacter: false,
    tabCompletion: 'off',
    unusualLineTerminators: 'off',
    tabFocusMode: false,
  };
}

class EditorInstance {
  constructor(root, host, textarea, dotnet, options) {
    this.root = root;
    this.host = host;
    this.textarea = textarea || null;
    this.dotnet = dotnet;
    this.options = options;
    this.state = 'loading';
    this.value = options.value ?? '';
    this.fmt = analyze(this.value);
    this.writeSeq = options.writeSeq ?? 0;
    this.rev = 0;
    this.reportedRev = 0;
    this.timer = 0;
    this.inflight = false;
    this.suppress = 0;
    this.monaco = null;
    this.editor = null;
    this.model = null;
    this.disposables = [];
    this.placeholders = null;
    this.markerTimer = 0;
    this.onTextareaInput = () => this.changed();
    if (this.textarea) {
      this.textarea.addEventListener('input', this.onTextareaInput);
      this.applyFallback(false);
    }
    instances.add(this);
    this.init();
  }

  async init() {
    let monaco;
    try {
      monaco = await loadMonaco(this.options.monacoBaseUrl);
    } catch (e) {
      this.fail(e);
      return;
    }
    if (this.state === 'disposed') {
      return;
    }
    try {
      this.createEditor(monaco);
    } catch (e) {
      this.destroyEditor();
      this.fail(e);
      return;
    }
    this.call('OnReady');
  }

  fail(error) {
    if (this.state === 'disposed') {
      return;
    }
    this.state = 'failed';
    this.root?.setAttribute('data-bhe-state', 'failed');
    this.call('OnLoadFailed', errorMessage(error));
  }

  createEditor(monaco) {
    this.monaco = monaco;
    registerRazorLanguage(monaco);
    applyTheme(monaco, this.options.theme);
    const text = this.takeOver();
    const fmt = analyze(text);
    this.fmt = fmt;
    const model = monaco.editor.createModel(fmt.body, languageId(this.options.language));
    this.model = model;
    model.setEOL(fmt.eol === '\r\n' ? monaco.editor.EndOfLineSequence.CRLF : monaco.editor.EndOfLineSequence.LF);
    this.root?.setAttribute('data-bhe-state', 'ready');
    this.editor = monaco.editor.create(this.host, { model, ...editorOptions(this.options) });
    this.disposables.push(
      model.onDidChangeContent(() => {
        if (this.suppress === 0) {
          this.changed();
        }
      }),
    );
    this.state = 'ready';
    if (this.textarea) {
      this.textarea.removeEventListener('input', this.onTextareaInput);
    }
    this.attachPlaceholders();
    if (text !== this.value) {
      this.changed();
    }
  }

  destroyEditor() {
    for (const d of this.disposables) {
      try {
        d.dispose();
      } catch {
      }
    }
    this.disposables = [];
    if (this.model) {
      placeholderModels.delete(this.model.uri.toString());
    }
    if (this.editor) {
      this.editor.dispose();
    }
    if (this.model) {
      this.model.dispose();
    }
    this.editor = null;
    this.model = null;
  }

  takeOver() {
    if (!this.textarea) {
      return this.value;
    }
    const current = this.textarea.value;
    if (current === toTextarea(this.fmt.body)) {
      return this.value;
    }
    return restoreFromTextarea(current, this.fmt);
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
    if (this.model) {
      const eolPreference = this.monaco.editor.EndOfLinePreference.TextDefined;
      return (this.fmt.bom ? '﻿' : '') + this.model.getValue(eolPreference, false);
    }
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
    this.schedule();
    this.scheduleMarkers();
  }

  schedule() {
    clearTimeout(this.timer);
    const delay = Math.max(0, this.options.debounceMs ?? 300);
    this.timer = setTimeout(() => {
      this.timer = 0;
      this.notify();
    }, delay);
  }

  async notify() {
    if (this.state === 'disposed' || this.inflight || this.rev === this.reportedRev) {
      return;
    }
    const rev = this.rev;
    const seq = this.writeSeq;
    const text = this.read();
    this.reportedRev = rev;
    this.inflight = true;
    try {
      await this.dotnet.invokeMethodAsync('OnChanged', seq, rev, isLarge(text) ? null : text);
    } catch {
    } finally {
      this.inflight = false;
    }
    if (this.state !== 'disposed' && this.rev !== this.reportedRev && !this.timer) {
      this.notify();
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

  readStream() {
    return encoder.encode(this.read());
  }

  flush(knownRev) {
    clearTimeout(this.timer);
    this.timer = 0;
    const seq = this.writeSeq;
    const rev = this.rev;
    this.reportedRev = rev;
    if (rev === knownRev) {
      return { seq, rev, changed: false, text: null };
    }
    const text = this.read();
    return { seq, rev, changed: true, text: isLarge(text) ? null : text };
  }

  async setValueStream(seq, streamRef) {
    const text = await readStreamText(streamRef);
    this.setValue(seq, text);
  }

  setValue(seq, text) {
    if (this.state === 'disposed' || seq < this.writeSeq) {
      return;
    }
    this.writeSeq = seq;
    clearTimeout(this.timer);
    this.timer = 0;
    this.reportedRev = this.rev;
    const value = text ?? '';
    const fmt = analyze(value);
    this.value = value;
    if (!this.model) {
      this.fmt = fmt;
      this.applyFallback(true);
      return;
    }
    this.applyToModel(fmt);
    this.scheduleMarkers();
  }

  applyToModel(fmt) {
    const monaco = this.monaco;
    const model = this.model;
    const editor = this.editor;
    const scrollTop = editor.getScrollTop();
    const scrollLeft = editor.getScrollLeft();
    this.fmt = fmt;
    this.suppress++;
    try {
      const wantCrlf = fmt.eol === '\r\n';
      if ((model.getEOL() === '\r\n') !== wantCrlf) {
        model.pushEOL(wantCrlf ? monaco.editor.EndOfLineSequence.CRLF : monaco.editor.EndOfLineSequence.LF);
      }
      const eolPreference = monaco.editor.EndOfLinePreference.TextDefined;
      const now = model.getValue(eolPreference, false);
      const target = fmt.body.replace(/\r\n|\r|\n/g, fmt.eol);
      if (now !== target) {
        const edit = minimalEdit(now, target);
        const range = monaco.Range.fromPositions(model.getPositionAt(edit.start), model.getPositionAt(edit.endOld));
        model.pushStackElement();
        model.pushEditOperations(editor.getSelections() || [], [{ range, text: target.slice(edit.start, edit.endNew) }], () => null);
        model.pushStackElement();
      }
    } finally {
      this.suppress--;
    }
    editor.setScrollPosition({ scrollTop, scrollLeft }, 1);
  }

  insert(text) {
    if (this.state === 'disposed' || this.options.readOnly) {
      return false;
    }
    if (this.editor) {
      const selections = this.editor.getSelections() || [];
      this.editor.pushUndoStop();
      this.editor.executeEdits(
        'blazorhtmleditor',
        selections.map((range) => ({ range, text, forceMoveMarkers: true })),
      );
      this.editor.pushUndoStop();
      return true;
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
    if (this.editor) {
      this.editor.focus();
    } else if (this.textarea) {
      this.textarea.focus();
    }
  }

  async format() {
    if (!this.editor || this.options.readOnly) {
      return false;
    }
    const action = this.editor.getAction('editor.action.formatDocument');
    if (!action || (typeof action.isSupported === 'function' && !action.isSupported())) {
      return false;
    }
    await action.run();
    return true;
  }

  update(options) {
    if (this.state === 'disposed') {
      return;
    }
    const previous = this.options;
    this.options = { ...previous, ...options };
    if (!this.editor) {
      this.applyFallback(false);
      return;
    }
    this.editor.updateOptions(editorOptions(this.options));
    if (languageId(previous.language) !== languageId(this.options.language)) {
      this.monaco.editor.setModelLanguage(this.model, languageId(this.options.language));
      this.attachPlaceholders();
    }
    if (previous.theme !== this.options.theme) {
      applyTheme(this.monaco, this.options.theme);
    }
  }

  setPlaceholders(config) {
    if (this.state === 'disposed') {
      return;
    }
    this.placeholders = config ? compilePlaceholders(config) : null;
    this.attachPlaceholders();
  }

  attachPlaceholders() {
    if (!this.model) {
      return;
    }
    const uri = this.model.uri.toString();
    clearTimeout(this.markerTimer);
    this.markerTimer = 0;
    if (!this.placeholders) {
      placeholderModels.delete(uri);
      this.monaco.editor.setModelMarkers(this.model, MARKER_OWNER, []);
      return;
    }
    placeholderModels.set(uri, this);
    const open = this.placeholders.syntax.open;
    ensureCompletionProvider(this.monaco, languageId(this.options.language), open ? open[open.length - 1] : '');
    this.updateMarkers();
  }

  scheduleMarkers() {
    if (!this.model || !this.placeholders) {
      return;
    }
    clearTimeout(this.markerTimer);
    this.markerTimer = setTimeout(() => {
      this.markerTimer = 0;
      this.updateMarkers();
    }, MARKER_DELAY_MS);
  }

  updateMarkers() {
    if (!this.model || !this.placeholders || this.state === 'disposed') {
      return;
    }
    const p = this.placeholders;
    const text = this.model.getValue();
    const markers = [];
    p.token.lastIndex = 0;
    let match;
    while ((match = p.token.exec(text)) !== null) {
      if (match[0].length === 0) {
        p.token.lastIndex++;
        continue;
      }
      const key = match[1];
      if (p.ignored.some((prefix) => key.startsWith(prefix)) || p.keys.has(key)) {
        continue;
      }
      const start = this.model.getPositionAt(match.index);
      const end = this.model.getPositionAt(match.index + match[0].length);
      markers.push({
        severity: this.monaco.MarkerSeverity.Warning,
        message: p.message.replace('{0}', key),
        source: 'BlazorHtmlEditor',
        startLineNumber: start.lineNumber,
        startColumn: start.column,
        endLineNumber: end.lineNumber,
        endColumn: end.column,
      });
      if (markers.length >= MAX_MARKERS) {
        break;
      }
    }
    this.monaco.editor.setModelMarkers(this.model, MARKER_OWNER, markers);
  }

  completions(model, position) {
    const p = this.placeholders;
    if (!p) {
      return { suggestions: [] };
    }
    const line = model.getLineContent(position.lineNumber);
    const before = line.slice(0, position.column - 1);
    const match = p.prefix.exec(before);
    if (!match) {
      return { suggestions: [] };
    }
    const typed = match[1] || '';
    const after = line.slice(position.column - 1);
    const close = p.syntax.close;
    const suffix = close && !after.startsWith(close) ? close : '';
    const range = new this.monaco.Range(position.lineNumber, position.column - typed.length, position.lineNumber, position.column);
    const kind = this.monaco.languages.CompletionItemKind.Variable;
    const suggestions = p.items.map((item, index) => ({
      label: { label: item.key, description: item.group || undefined },
      kind,
      detail: item.description || undefined,
      documentation: item.example ? `${item.description ? item.description + '\n\n' : ''}${item.example}` : item.description || undefined,
      insertText: item.key + suffix,
      filterText: item.key,
      sortText: String(index).padStart(6, '0'),
      range,
    }));
    return { suggestions };
  }

  dispose() {
    if (this.state === 'disposed') {
      return;
    }
    this.state = 'disposed';
    clearTimeout(this.timer);
    clearTimeout(this.markerTimer);
    this.timer = 0;
    this.markerTimer = 0;
    if (this.textarea) {
      this.textarea.removeEventListener('input', this.onTextareaInput);
    }
    if (this.model && this.monaco) {
      this.monaco.editor.setModelMarkers(this.model, MARKER_OWNER, []);
    }
    this.destroyEditor();
    this.root?.removeAttribute('data-bhe-state');
    this.dotnet = null;
    this.textarea = null;
    this.host = null;
    this.root = null;
    instances.delete(this);
    if (instances.size === 0) {
      releaseShared();
    }
  }
}

function minimalEdit(oldText, newText) {
  const max = Math.min(oldText.length, newText.length);
  let start = 0;
  while (start < max && oldText.charCodeAt(start) === newText.charCodeAt(start)) {
    start++;
  }
  let endOld = oldText.length;
  let endNew = newText.length;
  while (endOld > start && endNew > start && oldText.charCodeAt(endOld - 1) === newText.charCodeAt(endNew - 1)) {
    endOld--;
    endNew--;
  }
  while (start > 0 && (isLowSurrogateOrLf(oldText, start) || isHighSurrogate(oldText.charCodeAt(start - 1)))) {
    start--;
  }
  while (endOld < oldText.length && (isLowSurrogate(oldText.charCodeAt(endOld)) || (oldText.charCodeAt(endOld) === 10 && oldText.charCodeAt(endOld - 1) === 13))) {
    endOld++;
    endNew++;
  }
  return { start, endOld, endNew };
}

function isHighSurrogate(c) {
  return c >= 0xd800 && c <= 0xdbff;
}

function isLowSurrogate(c) {
  return c >= 0xdc00 && c <= 0xdfff;
}

function isLowSurrogateOrLf(text, index) {
  const c = text.charCodeAt(index);
  return isLowSurrogate(c) || (c === 10 && text.charCodeAt(index - 1) === 13);
}

function compilePlaceholders(config) {
  const syntax = config.syntax;
  const open = syntax.open || '';
  const close = syntax.close || '';
  const keyPattern = syntax.keyPattern || '[A-Za-z_][A-Za-z0-9_.]*';
  const items = (config.items || []).map((i) => ({
    key: i.key,
    description: i.description || null,
    group: i.group || null,
    example: i.example || null,
  }));
  return {
    syntax: { open, close, keyPattern },
    items,
    keys: new Set(items.map((i) => i.key)),
    ignored: (syntax.ignoredPrefixes || []).filter((p) => p),
    message: config.message || 'Unknown placeholder: {0}',
    token: new RegExp(`${escapeRegex(open)}(${keyPattern})${escapeRegex(close)}`, 'g'),
    prefix: new RegExp(`${escapeRegex(open)}((?:${keyPattern})?)$`),
  };
}
