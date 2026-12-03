export const PREVIEW_CSP = "default-src 'none'; img-src https: data:; style-src 'unsafe-inline'; font-src https: data:";

const REMOVED_ELEMENTS = 'script, iframe, frame, frameset, object, embed, applet, portal, base, link, meta[http-equiv], template';
const URL_ATTRIBUTES = ['src', 'srcset', 'poster', 'background', 'lowsrc', 'dynsrc', 'data', 'codebase', 'cite', 'longdesc', 'manifest', 'ping', 'formaction', 'action', 'xlink:href'];
const FETCHING_HREF = new Set(['image', 'use', 'feimage', 'script', 'pattern', 'filter', 'mpath', 'tref']);

function allowedUrl(value) {
  const v = String(value || '').trim().toLowerCase();
  return v.startsWith('https:') || v.startsWith('data:');
}

function allowedSrcset(value) {
  return String(value || '')
    .split(',')
    .map((candidate) => candidate.trim().split(/\s+/)[0])
    .filter((url) => url.length > 0)
    .every(allowedUrl);
}

export function sanitizeCss(css) {
  return String(css || '')
    .replace(/@import[^;]*;?/gi, '')
    .replace(/url\(\s*(['"]?)(.*?)\1\s*\)/gi, (match, _quote, url) => (allowedUrl(url) ? match : 'url("data:,")'))
    .replace(/image-set\(/gi, 'image-set-blocked(');
}

function sanitizeElement(element) {
  for (const attribute of Array.from(element.attributes)) {
    const name = attribute.name.toLowerCase();
    if (name.startsWith('on')) {
      element.removeAttribute(attribute.name);
      continue;
    }
    if (name === 'style') {
      element.setAttribute(attribute.name, sanitizeCss(attribute.value));
      continue;
    }
    if (name === 'srcset' || name === 'imagesrcset') {
      if (!allowedSrcset(attribute.value)) {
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
    if (name === 'ping') {
      element.removeAttribute(attribute.name);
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
    style.textContent = sanitizeCss(style.textContent);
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
  for (const node of Array.from(doc.head.childNodes)) {
    head.appendChild(shell.importNode(node, true));
  }
  const body = shell.importNode(doc.body, true);
  shell.body.replaceWith(body);
  return '<!DOCTYPE html>\n' + htmlElement.outerHTML;
}
