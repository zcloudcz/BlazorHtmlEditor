import { monacoManifest } from './monaco-manifest.js';
import { registerRazorLanguage, razorLanguageId } from './razor-language.js';
import {
  TextInstance,
  analyze,
  createInstance,
  disposeInstance as disposeTextInstance,
  liveInstances,
  transportStats,
} from './fallback.js';
import { buildPreviewDocument } from './preview.js';

const MARKER_DELAY_MS = 500;
const MARKER_OWNER = 'blazorhtmleditor.placeholders';
const MAX_MARKERS = 1000;
const FORMAT_PROVIDERS_GATED = Symbol.for('blazorhtmleditor.formatProvidersGated');
const LIBRARY_EDITOR_CONTEXT = 'blazorHtmlEditorInstance';

const placeholderModels = new Map();
const completionProviders = new Map();
const formatGate = new Set();
const ownedModels = new Set();

let monacoInstance = null;
let monacoPromise = null;
let ownAmd = null;
let themeMode = 'vs';
let themeQuery = null;
let themeListener = null;

export { analyze, buildPreviewDocument };

export function localMonacoBase() {
  return new URL(`../monaco/${monacoManifest.version}/`, import.meta.url).href;
}

export function monacoVersion() {
  return monacoManifest.version;
}

export function create(id, root, host, textarea, dotnet, options, valueStream) {
  return createInstance(id, (opts) => new EditorInstance(root, host, textarea, dotnet, opts), valueStream, options);
}

export function disposeInstance(id) {
  disposeTextInstance(id);
}

export function setPreview(iframe, html) {
  if (!iframe) {
    return;
  }
  iframe.srcdoc = buildPreviewDocument(html ?? '');
}

export function __bheStats() {
  const stats = transportStats();
  let editors = 0;
  let models = 0;
  for (const instance of liveInstances()) {
    editors += instance.editor ? 1 : 0;
    models += instance.model ? 1 : 0;
  }
  return {
    ...stats,
    editors,
    models,
    placeholderModels: placeholderModels.size,
    ownedModels: ownedModels.size,
    completionProviders: completionProviders.size,
    themeListeners: themeListener ? 1 : 0,
  };
}

function errorMessage(error) {
  if (error && typeof error.message === 'string') {
    return error.message;
  }
  return String(error);
}

function escapeRegex(text) {
  return text.replace(/[.*+?^${}()|[\]\\]/g, '\\$&');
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

function majorMinor(version) {
  const match = /^(\d+)\.(\d+)/.exec(String(version || ''));
  return match ? `${match[1]}.${match[2]}` : null;
}

function monacoVersionOf(m) {
  return m && (m.version || (globalThis.MonacoEnvironment && globalThis.MonacoEnvironment.monacoVersion));
}

function hasMonacoApi(m) {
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

export function isCompatibleMonaco(m) {
  if (!hasMonacoApi(m)) {
    return false;
  }
  const version = majorMinor(monacoVersionOf(m));
  return version === null || version === majorMinor(monacoManifest.version);
}

function isMonacoAmdRequire(fn) {
  return (
    typeof fn === 'function' &&
    typeof fn.config === 'function' &&
    typeof fn.getConfig === 'function' &&
    typeof fn.getBuildInfo === 'function' &&
    typeof fn.getStats === 'function'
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
    gateFormatting(globalThis.monaco);
    return globalThis.monaco;
  }
  const base = new URL(baseUrl || localMonacoBase(), document.baseURI).href.replace(/\/?$/, '/');
  const vs = base + 'vs';
  const previousRequire = Object.getOwnPropertyDescriptor(globalThis, 'require');
  const previousDefine = Object.getOwnPropertyDescriptor(globalThis, 'define');
  const loaderPresent = typeof globalThis.AMDLoader !== 'undefined';
  const foreignMonacoLoader = !ownAmd && loaderPresent && isMonacoAmdRequire(globalThis.require);
  if (!ownAmd && loaderPresent && !foreignMonacoLoader) {
    throw new Error('A Monaco AMD loader was loaded on this page earlier but its require() was replaced; Monaco cannot be loaded again.');
  }
  try {
    if (ownAmd) {
      globalThis.require = ownAmd.require;
      globalThis.define = ownAmd.define;
      if (typeof ownAmd.require.reset === 'function') {
        ownAmd.require.reset();
      }
      ownAmd.require.config({ paths: { vs } });
    } else if (!foreignMonacoLoader) {
      clearGlobal('require');
      clearGlobal('define');
      await injectScript(`${vs}/loader.js`);
      if (isMonacoAmdRequire(globalThis.require) && typeof globalThis.define === 'function') {
        ownAmd = { require: globalThis.require, define: globalThis.define };
        ownAmd.require.config({ paths: { vs } });
      }
    }
    const amdRequire = globalThis.require;
    if (!isMonacoAmdRequire(amdRequire)) {
      throw new Error('The Monaco AMD loader did not initialize.');
    }
    const modules = ['vs/editor/editor.main', ...(foreignMonacoLoader ? [] : monacoManifest.preload)];
    await new Promise((resolve, reject) => amdRequire(modules, resolve, reject));
  } finally {
    restoreGlobal('require', previousRequire);
    restoreGlobal('define', previousDefine);
  }
  const m = globalThis.monaco;
  if (!hasMonacoApi(m)) {
    throw new Error('Monaco loaded but the global monaco API is missing or incompatible.');
  }
  if (!foreignMonacoLoader) {
    configureWorkers(vs);
  }
  gateFormatting(m);
  return m;
}

function gateFormatting(m) {
  const languages = m.languages;
  if (languages[FORMAT_PROVIDERS_GATED]) {
    return;
  }
  for (const name of ['registerDocumentFormattingEditProvider', 'registerDocumentRangeFormattingEditProvider']) {
    const original = languages[name];
    if (typeof original !== 'function') {
      continue;
    }
    const method = name === 'registerDocumentFormattingEditProvider' ? 'provideDocumentFormattingEdits' : 'provideDocumentRangeFormattingEdits';
    languages[name] = function (selector, provider) {
      const gated = Object.create(provider);
      gated[method] = function (model, ...args) {
        const key = model.uri.toString();
        if (ownedModels.has(key) && !formatGate.has(key)) {
          return [];
        }
        return provider[method](model, ...args);
      };
      return original.call(this, selector, gated);
    };
  }
  languages[FORMAT_PROVIDERS_GATED] = true;
}

function blockFormatShortcuts(monaco, editor) {
  const { KeyMod, KeyCode } = monaco;
  if (!KeyMod || !KeyCode || typeof editor.addCommand !== 'function') {
    return;
  }
  const noop = () => {};
  editor.createContextKey(LIBRARY_EDITOR_CONTEXT, true);
  editor.addCommand(KeyMod.Shift | KeyMod.Alt | KeyCode.KeyF, noop, LIBRARY_EDITOR_CONTEXT);
  editor.addCommand(KeyMod.CtrlCmd | KeyMod.Shift | KeyCode.KeyI, noop, LIBRARY_EDITOR_CONTEXT);
  editor.addCommand(KeyMod.chord(KeyMod.CtrlCmd | KeyCode.KeyK, KeyMod.CtrlCmd | KeyCode.KeyF), noop, LIBRARY_EDITOR_CONTEXT);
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
    monacoVersion: monacoManifest.version,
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
  const entry = completionProviders.get(language);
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

function anyMonacoInstanceAlive() {
  for (const instance of liveInstances()) {
    if (instance instanceof EditorInstance) {
      return true;
    }
  }
  return false;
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

class EditorInstance extends TextInstance {
  constructor(root, host, textarea, dotnet, options) {
    super(root, textarea, dotnet, options);
    this.state = 'loading';
    this.host = host;
    this.suppress = 0;
    this.monaco = null;
    this.editor = null;
    this.model = null;
    this.disposables = [];
    this.placeholders = null;
    this.markerTimer = 0;
    this.init();
  }

  activeTimers() {
    return super.activeTimers() + (this.markerTimer ? 1 : 0);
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
    const text = this.read();
    const fmt = analyze(text);
    this.fmt = fmt;
    const eol = fmt.eol === '\r\n' ? monaco.editor.EndOfLineSequence.CRLF : monaco.editor.EndOfLineSequence.LF;
    let model;
    if (fmt.body.charCodeAt(0) === 0xfeff) {
      model = monaco.editor.createModel('', languageId(this.options.language));
      model.setEOL(eol);
      model.applyEdits([{ range: model.getFullModelRange(), text: fmt.body }]);
    } else {
      model = monaco.editor.createModel(fmt.body, languageId(this.options.language));
      model.setEOL(eol);
    }
    model.updateOptions({ trimAutoWhitespace: false });
    ownedModels.add(model.uri.toString());
    this.model = model;
    this.root?.setAttribute('data-bhe-state', 'ready');
    this.editor = monaco.editor.create(this.host, { model, ...editorOptions(this.options) });
    blockFormatShortcuts(monaco, this.editor);
    this.disposables.push(
      model.onDidChangeContent(() => {
        if (this.suppress === 0) {
          this.changed();
        }
      }),
    );
    this.state = 'ready';
    this.detachTextarea();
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
      formatGate.delete(this.model.uri.toString());
      ownedModels.delete(this.model.uri.toString());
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

  read() {
    if (this.model) {
      const eolPreference = this.monaco.editor.EndOfLinePreference.TextDefined;
      return (this.fmt.bom ? '﻿' : '') + this.model.getValue(eolPreference, false);
    }
    return super.read();
  }

  afterChange() {
    this.scheduleMarkers();
  }

  applyValue(fmt) {
    if (!this.model) {
      super.applyValue(fmt);
      return;
    }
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
    this.scheduleMarkers();
  }

  insert(text) {
    if (!this.editor) {
      return super.insert(text);
    }
    if (this.state === 'disposed' || this.options.readOnly) {
      return false;
    }
    const selections = this.editor.getSelections() || [];
    this.editor.pushUndoStop();
    this.editor.executeEdits(
      'blazorhtmleditor',
      selections.map((range) => ({ range, text, forceMoveMarkers: true })),
    );
    this.editor.pushUndoStop();
    return true;
  }

  focus() {
    if (this.editor) {
      this.editor.focus();
    } else {
      super.focus();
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
    const key = this.model.uri.toString();
    formatGate.add(key);
    try {
      await action.run();
    } finally {
      formatGate.delete(key);
    }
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
    clearTimeout(this.markerTimer);
    this.markerTimer = 0;
    if (this.model && this.monaco) {
      this.monaco.editor.setModelMarkers(this.model, MARKER_OWNER, []);
    }
    this.destroyEditor();
    this.root?.removeAttribute('data-bhe-state');
    this.host = null;
    super.dispose();
    if (!anyMonacoInstanceAlive()) {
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
