import { execFileSync } from 'node:child_process';
import { mkdtempSync, rmSync, cpSync, readdirSync, readFileSync, writeFileSync, existsSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join, resolve, dirname } from 'node:path';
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

  const monacoRoot = join(wwwroot, 'monaco');
  rmSync(monacoRoot, { recursive: true, force: true });
  cpSync(vs, join(monacoRoot, version, 'vs'), { recursive: true });
  cpSync(join(work, 'package', 'LICENSE'), join(monacoRoot, version, 'LICENSE'));
  cpSync(join(work, 'package', 'ThirdPartyNotices.txt'), join(monacoRoot, version, 'ThirdPartyNotices.txt'));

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

  const manifest = {
    version,
    preload: [chunk('html'), chunk('htmlMode'), chunk('css'), chunk('javascript')],
    workers: {
      editor: editorWorker[1],
      html: workerAsset('html.worker'),
      css: workerAsset('css.worker'),
      json: workerAsset('json.worker'),
      ts: workerAsset('ts.worker'),
    },
  };

  const source = `export const monacoManifest = Object.freeze(${JSON.stringify(manifest, null, 2)});\n`;
  writeFileSync(join(wwwroot, 'js', 'monaco-manifest.js'), source);
  process.stdout.write(source);
} finally {
  rmSync(work, { recursive: true, force: true });
}
