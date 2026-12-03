import { execFileSync } from 'node:child_process';
import { mkdtempSync, rmSync, cpSync, readdirSync, readFileSync, writeFileSync, existsSync, mkdirSync, statSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join, resolve, dirname, posix } from 'node:path';
import { fileURLToPath } from 'node:url';

const version = process.argv[2];
if (!version) {
  process.stderr.write('usage: node eng/update-monaco.mjs <monaco-editor version>\n');
  process.exit(1);
}

const root = resolve(dirname(fileURLToPath(import.meta.url)), '..');
const wwwroot = join(root, 'src', 'BlazorHtmlEditor', 'wwwroot');
const work = mkdtempSync(join(tmpdir(), 'bhe-monaco-'));

try {
  execFileSync('npm', ['pack', `monaco-editor@${version}`, '--silent'], { cwd: work, stdio: ['ignore', 'pipe', 'inherit'] });
  execFileSync('tar', ['xzf', `monaco-editor-${version}.tgz`], { cwd: work });
  const vs = join(work, 'package', 'min', 'vs');
  if (!existsSync(join(vs, 'loader.js')) || !existsSync(join(vs, 'editor', 'editor.main.js'))) {
    throw new Error(`monaco-editor@${version} has no AMD min/vs build`);
  }

  const files = readdirSync(vs);
  const chunk = (prefix) => {
    const hit = files.find((f) => f.startsWith(prefix + '-') && f.endsWith('.js'));
    if (!hit) throw new Error(`chunk ${prefix} not found`);
    return 'vs/' + hit.slice(0, -3);
  };
  const workerAsset = (stubPrefix) => {
    const stub = readFileSync(join(vs, chunk(stubPrefix).slice(3) + '.js'), 'utf8');
    const m = /\.\/assets\/([^"']+\.js)/.exec(stub);
    if (!m) throw new Error(`worker asset for ${stubPrefix} not found`);
    return 'assets/' + m[1];
  };
  const main = readFileSync(join(vs, 'editor', 'editor.main.js'), 'utf8');
  const editorWorker = /\.\.\/(assets\/editor\.worker-[^"']+\.js)/.exec(main);
  if (!editorWorker) throw new Error('editor worker asset not found');

  const preload = [chunk('html'), chunk('htmlMode'), chunk('css'), chunk('javascript')];
  const keep = new Set(['loader.js', 'editor/editor.main.css']);
  const pending = ['vs/editor/editor.main', ...preload];
  const seen = new Set();
  while (pending.length > 0) {
    const id = pending.pop();
    if (seen.has(id)) continue;
    seen.add(id);
    const rel = id.slice(3) + '.js';
    const source = readFileSync(join(vs, rel), 'utf8');
    keep.add(rel);
    const header = /define\("[^"]+",\[([^\]]*)\]/.exec(source);
    if (!header) continue;
    for (const raw of header[1].split(',').map((d) => d.trim().replace(/^"|"$/g, ''))) {
      if (!raw || raw === 'exports' || raw === 'require' || raw === 'module') continue;
      const dep = raw.replace(/!$/, '');
      const resolved = dep.startsWith('.') ? posix.normalize(posix.join(posix.dirname(id), dep)) : dep;
      pending.push(resolved);
    }
  }

  const workers = {
    editor: editorWorker[1],
    html: workerAsset('html.worker'),
  };
  for (const asset of Object.values(workers)) keep.add(asset);

  const monacoRoot = join(wwwroot, 'monaco');
  rmSync(monacoRoot, { recursive: true, force: true });
  const target = join(monacoRoot, version, 'vs');
  let bytes = 0;
  for (const rel of [...keep].sort()) {
    mkdirSync(dirname(join(target, rel)), { recursive: true });
    cpSync(join(vs, rel), join(target, rel));
    bytes += statSync(join(vs, rel)).size;
  }
  cpSync(join(work, 'package', 'LICENSE'), join(monacoRoot, version, 'LICENSE'));
  cpSync(join(work, 'package', 'ThirdPartyNotices.txt'), join(monacoRoot, version, 'ThirdPartyNotices.txt'));
  process.stderr.write(`kept ${keep.size} files, ${(bytes / 1024 / 1024).toFixed(2)} MB\n`);

  const manifest = { version, preload, workers };

  const source = `export const monacoManifest = Object.freeze(${JSON.stringify(manifest, null, 2)});\n`;
  writeFileSync(join(wwwroot, 'js', 'monaco-manifest.js'), source);
  process.stdout.write(source);
} finally {
  rmSync(work, { recursive: true, force: true });
}
