export const PREVIEW_CSP = "default-src 'none'; img-src https: data:; style-src 'unsafe-inline'; font-src https: data:";

const REMOVED_ELEMENTS = 'script, iframe, frame, frameset, noframes, object, embed, applet, portal, base, link, meta[http-equiv], template';
const URL_ATTRIBUTES = ['src', 'poster', 'background', 'lowsrc', 'dynsrc', 'data', 'codebase', 'cite', 'longdesc', 'manifest', 'formaction', 'action', 'xlink:href'];
const SRCSET_ATTRIBUTES = ['srcset', 'imagesrcset'];
const FETCHING_HREF = new Set(['image', 'use', 'feimage', 'script', 'pattern', 'filter', 'mpath', 'tref']);

export function allowedUrl(value) {
  const v = String(value || '').trim().toLowerCase();
  return v.startsWith('https:') || v.startsWith('data:');
}

export function parseSrcset(value) {
  const text = String(value || '');
  const candidates = [];
  let pos = 0;
  while (pos < text.length) {
    while (pos < text.length && /[\s,]/.test(text[pos])) {
      pos++;
    }
    if (pos >= text.length) {
      break;
    }
    let start = pos;
    while (pos < text.length && !/\s/.test(text[pos])) {
      pos++;
    }
    let url = text.slice(start, pos);
    let descriptor = '';
    if (/,$/.test(url)) {
      url = url.replace(/,+$/, '');
    } else {
      start = pos;
      let depth = 0;
      while (pos < text.length) {
        const c = text[pos];
        if (c === '(') {
          depth++;
        } else if (c === ')') {
          depth = Math.max(0, depth - 1);
        } else if (c === ',' && depth === 0) {
          break;
        }
        pos++;
      }
      descriptor = text.slice(start, pos).trim();
    }
    if (url.length > 0) {
      candidates.push({ url, descriptor });
    }
  }
  return candidates;
}

export function sanitizeSrcset(value) {
  return parseSrcset(value)
    .filter((candidate) => allowedUrl(candidate.url))
    .map((candidate) => (candidate.descriptor ? `${candidate.url} ${candidate.descriptor}` : candidate.url))
    .join(', ');
}

function decodeCssEscapes(text) {
  return String(text).replace(/\\(?:([0-9a-fA-F]{1,6})[ \t\n\r\f]?|([\s\S]))/g, (_match, hex, ch) => {
    if (hex) {
      const code = parseInt(hex, 16);
      return code === 0 || code > 0x10ffff || (code >= 0xd800 && code <= 0xdfff) ? '�' : String.fromCodePoint(code);
    }
    return ch === '\n' ? '' : ch;
  });
}

function neutralizeUrls(css) {
  return css
    .replace(/url\(\s*("(?:[^"\\]|\\[\s\S])*"|'(?:[^'\\]|\\[\s\S])*'|[^)]*?)\s*\)/gi, (match, raw) => {
      const unquoted = /^["']/.test(raw) ? raw.slice(1, -1) : raw;
      return allowedUrl(decodeCssEscapes(unquoted)) ? match : 'url("data:,")';
    })
    .replace(/(?:-webkit-)?image-set\(/gi, 'image-set-blocked(')
    .replace(/@import[^;]*;?/gi, '')
    .replace(/</g, '\\3c ');
}

function canParseCss() {
  return typeof CSSStyleSheet === 'function' && typeof CSSStyleSheet.prototype.replaceSync === 'function';
}

export function sanitizeStylesheet(css) {
  if (!canParseCss()) {
    return '';
  }
  const sheet = new CSSStyleSheet();
  try {
    sheet.replaceSync(String(css || ''));
  } catch {
    return '';
  }
  return neutralizeUrls(Array.from(sheet.cssRules).map((rule) => rule.cssText).join('\n'));
}

export function sanitizeDeclarations(css) {
  if (!canParseCss()) {
    return '';
  }
  const sheet = new CSSStyleSheet();
  try {
    sheet.replaceSync(`x{${String(css || '')}}`);
  } catch {
    return '';
  }
  const rule = sheet.cssRules[0];
  return rule && rule.style ? neutralizeUrls(rule.style.cssText) : '';
}

function sanitizeElement(element) {
  for (const attribute of Array.from(element.attributes)) {
    const name = attribute.name.toLowerCase();
    if (name.startsWith('on') || name === 'ping') {
      element.removeAttribute(attribute.name);
      continue;
    }
    if (name === 'style') {
      const css = sanitizeDeclarations(attribute.value);
      if (css) {
        element.setAttribute(attribute.name, css);
      } else {
        element.removeAttribute(attribute.name);
      }
      continue;
    }
    if (SRCSET_ATTRIBUTES.includes(name)) {
      const srcset = sanitizeSrcset(attribute.value);
      if (srcset) {
        element.setAttribute(attribute.name, srcset);
      } else {
        element.removeAttribute(attribute.name);
      }
      continue;
    }
    if (name === 'href' && FETCHING_HREF.has(element.localName.toLowerCase())) {
      if (!allowedUrl(attribute.value)) {
        element.removeAttribute(attribute.name);
      }
      continue;
    }
    if (URL_ATTRIBUTES.includes(name) && !allowedUrl(attribute.value)) {
      element.removeAttribute(attribute.name);
    }
  }
}

function sanitizeTree(root) {
  for (const node of Array.from(root.querySelectorAll(REMOVED_ELEMENTS))) {
    node.remove();
  }
  for (const style of Array.from(root.querySelectorAll('style'))) {
    style.textContent = sanitizeStylesheet(style.textContent);
  }
  for (const element of Array.from(root.querySelectorAll('*'))) {
    sanitizeElement(element);
  }
}

export function buildPreviewDocument(html) {
  const doc = new DOMParser().parseFromString(String(html ?? ''), 'text/html');
  sanitizeTree(doc.documentElement);
  sanitizeElement(doc.documentElement);
  const shell = document.implementation.createHTMLDocument('');
  const htmlElement = shell.documentElement;
  for (const attribute of Array.from(doc.documentElement.attributes)) {
    htmlElement.setAttribute(attribute.name, attribute.value);
  }
  const head = shell.head;
  head.textContent = '';
  const csp = shell.createElement('meta');
  csp.setAttribute('http-equiv', 'Content-Security-Policy');
  csp.setAttribute('content', PREVIEW_CSP);
  const base = shell.createElement('base');
  base.setAttribute('target', '_blank');
  head.append(csp, base);
  if (doc.head) {
    for (const node of Array.from(doc.head.childNodes)) {
      head.appendChild(shell.importNode(node, true));
    }
  }
  const sourceBody = doc.body && doc.body.localName === 'body' ? doc.body : null;
  const body = sourceBody ? shell.importNode(sourceBody, true) : shell.createElement('body');
  shell.body.replaceWith(body);
  return '<!DOCTYPE html>\n' + htmlElement.outerHTML;
}
