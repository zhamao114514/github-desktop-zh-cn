#!/usr/bin/env node
'use strict';

// GitHub Desktop 简体中文补丁 —— 构建期工具
// 用法见 README.md。运行时不需要 Node.js，只需要 patches/<版本>/ 下的 PowerShell 脚本。

const fs = require('fs');
const path = require('path');
const crypto = require('crypto');
const scanner = require('./lib/scanner.cjs');

const ROOT = path.resolve(__dirname, '..');
const DEFAULT_VERSION = '4.0.1';
const BUNDLES = ['renderer', 'main'];

function parseArgs(argv) {
  const opts = { _: [] };
  for (let i = 0; i < argv.length; i++) {
    const a = argv[i];
    if (a.startsWith('--')) {
      const key = a.slice(2);
      const next = argv[i + 1];
      if (next === undefined || next.startsWith('--')) opts[key] = true;
      else {
        opts[key] = next;
        i++;
      }
    } else {
      opts._.push(a);
    }
  }
  return opts;
}

function findAppDir(opts) {
  if (opts['app-dir']) return path.resolve(opts['app-dir']);
  const version = opts.version || DEFAULT_VERSION;
  const candidates = [];
  if (process.env.LOCALAPPDATA) {
    candidates.push(path.join(process.env.LOCALAPPDATA, 'GitHubDesktop', `app-${version}`));
  }
  if (process.env.ProgramFiles) {
    candidates.push(path.join(process.env.ProgramFiles, 'GitHub Desktop', `app-${version}`));
  }
  for (const dir of candidates) {
    if (fs.existsSync(path.join(dir, 'resources', 'app', 'renderer.js'))) return dir;
  }
  throw new Error(
    '找不到 GitHub Desktop app-' + version + '，请用 --app-dir 指定安装目录（应包含 resources/app/renderer.js）。'
  );
}

// scan / check / build 需要读取未修改的英文 bundle。如果默认安装已经打过补丁，
// 自动改用 apply.ps1 保存的英文备份（备份目录本身就是 resources\app 的镜像）。
function findSourceDir(opts) {
  const appDir = findAppDir(opts);
  const version = opts.version || DEFAULT_VERSION;
  const patchFile = path.join(ROOT, 'patches', version, 'patch.json');
  if (!fs.existsSync(patchFile)) return appDir;
  let patch;
  try {
    patch = JSON.parse(fs.readFileSync(patchFile, 'utf8'));
  } catch (e) {
    return appDir;
  }
  const specs = patch.files || {};
  let patched = 0;
  let original = 0;
  for (const bundle of BUNDLES) {
    const spec = specs[`${bundle}.js`];
    const file = bundlePath(appDir, bundle);
    if (!spec || !fs.existsSync(file)) continue;
    const hash = sha256(fs.readFileSync(file, 'utf8'));
    if (hash === spec.patchedSha256) patched++;
    else if (hash === spec.originalSha256) original++;
  }
  if (patched === 0) return appDir;

  const lang = opts.lang || patch.language || 'zh-CN';
  const backup = process.env.LOCALAPPDATA
    ? path.join(process.env.LOCALAPPDATA, 'GitHubDesktop', 'l10n-backup', `${lang}-${version}`)
    : '';
  let usable = backup && fs.existsSync(backup);
  if (usable) {
    for (const bundle of BUNDLES) {
      const spec = specs[`${bundle}.js`];
      const file = bundlePath(backup, bundle);
      if (!spec || !fs.existsSync(file) || sha256(fs.readFileSync(file, 'utf8')) !== spec.originalSha256) {
        usable = false;
        break;
      }
    }
  }
  if (usable) {
    console.error(`[提示] 默认安装已应用 ${version} 补丁，自动改用英文备份作为只读源：${backup}`);
    return backup;
  }
  if (original > 0) return appDir; // 只安装了部分文件，交给后续哈希/语法检查暴露问题
  throw new Error(
    `检测到默认安装已汉化，但找不到可用的英文备份（${backup || '%LOCALAPPDATA% 未设置'}）。` +
    `请用 --app-dir 指向未修改的 app-${version} 目录（或指向手动保留的英文副本）。`
  );
}

function bundlePath(appDir, bundle) {
  return path.join(appDir, 'resources', 'app', `${bundle}.js`);
}

function readBundle(appDir, bundle) {
  return fs.readFileSync(bundlePath(appDir, bundle), 'utf8');
}

function sha256(text) {
  return crypto.createHash('sha256').update(Buffer.from(text, 'utf8')).digest('hex');
}

function loadDict(lang, bundle) {
  const file = path.join(ROOT, 'locales', lang, `${bundle}.json`);
  if (!fs.existsSync(file)) return {};
  const data = JSON.parse(fs.readFileSync(file, 'utf8'));
  const out = {};
  for (const [k, v] of Object.entries(data)) {
    if (k.startsWith('$')) continue; // $schema / $comment 等元数据
    if (typeof v === 'string' && v.length > 0) {
      out[k] = { text: v };
    } else if (v && typeof v === 'object' && typeof v.text === 'string' && v.text.length > 0) {
      // 可选字段：scope:"ui" 只替换界面渲染位置；only:[偏移] / exclude:[偏移] 精确控制
      // 哪些出现位置允许替换（用于同时承担逻辑常量职责的同形词，例如 Commit）。
      out[k] = v;
    }
  }
  return out;
}

function snippet(code, start, end, radius = 70) {
  const a = Math.max(0, start - radius);
  const b = Math.min(code.length, end + radius);
  return code.slice(a, b).replace(/\s+/g, ' ');
}

function short(s, n = 100) {
  const one = JSON.stringify(s);
  return one.length > n ? one.slice(0, n - 1) + '…"' : one;
}

function cmdScan(opts) {
  const appDir = findSourceDir(opts);
  const bundle = opts._[1] || 'renderer';
  if (!BUNDLES.includes(bundle)) throw new Error('bundle 必须是 renderer 或 main');
  const code = readBundle(appDir, bundle);
  const { candidates } = scanner.scanBundle(code);
  const grouped = new Map();
  for (const c of candidates) {
    if (opts['all-values'] ? false : !c.ui) continue;
    let rec = grouped.get(c.key);
    if (!rec) {
      rec = { key: c.key, count: 0, types: new Set(), kinds: new Set(), samples: [] };
      grouped.set(c.key, rec);
    }
    rec.count++;
    rec.types.add(c.type);
    for (const k of c.kinds) rec.kinds.add(k);
    if (rec.samples.length < (Number(opts.samples) || 2)) {
      rec.samples.push(snippet(code, c.start, c.end));
    }
  }
  const items = [...grouped.values()].sort((a, b) => b.count - a.count || a.key.localeCompare(b.key));
  if (opts.format === 'keys') {
    process.stdout.write(JSON.stringify(items.map(i => i.key), null, 2) + '\n');
    return;
  }
  const out = {
    bundle,
    version: opts.version || DEFAULT_VERSION,
    uniqueKeys: items.length,
    occurrences: items.reduce((a, b) => a + b.count, 0),
    items: items.map(i => ({
      key: i.key,
      count: i.count,
      types: [...i.types].sort(),
      kinds: [...i.kinds].sort(),
      samples: i.samples,
    })),
  };
  process.stdout.write(JSON.stringify(out, null, 2) + '\n');
}

function cmdCheck(opts) {
  const appDir = findSourceDir(opts);
  const lang = opts.lang || 'zh-CN';
  let totalOk = true;
  for (const bundle of BUNDLES) {
    const code = readBundle(appDir, bundle);
    const dict = loadDict(lang, bundle);
    const { candidates, replacements, warnings } = scanner.scanBundle(code, dict);
    const keys = Object.keys(dict);
    const hit = new Set(replacements.map(r => r.key));
    const uiHit = new Set(replacements.filter(r => r.ui).map(r => r.key));
    const matchedCandidates = new Map();
    for (const c of candidates) {
      if (!Object.prototype.hasOwnProperty.call(dict, c.key)) continue;
      if (!matchedCandidates.has(c.key)) matchedCandidates.set(c.key, []);
      matchedCandidates.get(c.key).push(c);
    }
    console.log(`\n=== ${bundle} ===`);
    console.log(`词条 ${keys.length}，命中 ${hit.size} 个 key，生成 ${replacements.length} 处替换（其中 JSX/UI 位置 ${replacements.filter(r => r.ui).length} 处）`);
    for (const w of warnings) console.log(`  ! ${w.key}: ${w.reason}`);
    if (warnings.length) totalOk = false;

    // 列出词典里配置的 only/exclude，并检查是否指向了不存在的候选位置。
    for (const [key, entry] of Object.entries(dict)) {
      if (!Array.isArray(entry.only) && !Array.isArray(entry.exclude)) continue;
      const list = matchedCandidates.get(key) || [];
      const starts = new Set(list.map(c => c.start));
      for (const field of ['only', 'exclude']) {
        for (const off of entry[field] || []) {
          if (!starts.has(off)) {
            console.log(`  ! ${short(key, 60)} 的 ${field} 偏移 ${off} 在当前 bundle 中不存在（升级版本后需重新扫描）`);
          }
        }
      }
      if (Array.isArray(entry.only)) {
        for (const off of entry.only) {
          const c = list.find(x => x.start === off);
          if (c) console.log(`  · ${short(key, 40)} only@${off}: ${snippet(code, c.start, c.end, 60)}`);
        }
      }
    }

    const unused = keys.filter(k => !hit.has(k));
    if (unused.length) {
      console.log(`  - 未命中词条（${unused.length}）: ${unused.map(k => short(k, 60)).join(', ')}`);
    }

    const collisions = [...matchedCandidates.entries()]
      .map(([key, list]) => ({ key, list }))
      .filter(x => x.list.some(c => !c.ui))
      .sort((a, b) => a.key.localeCompare(b.key));
    if (collisions.length) {
      console.log(`  - 含非 JSX/UI 位置命中的词条（${collisions.length}），请确认不会改到逻辑常量:`);
      const limit = opts.verbose ? 9999 : 12;
      for (const { key, list } of collisions.slice(0, limit)) {
        const ui = list.filter(c => c.ui).length;
        console.log(`    ${short(key, 70)}  总计 ${list.length}，UI ${ui}，非 UI ${list.length - ui}`);
        for (const c of list.filter(x => !x.ui).slice(0, opts.verbose ? 30 : 1)) {
          console.log(`        @${c.start} [${c.type}] ${snippet(code, c.start, c.end, 55)}`);
        }
      }
      if (collisions.length > limit) console.log(`    … 其余 ${collisions.length - limit} 个用 --verbose 查看`);
    }
  }
  if (!totalOk) process.exitCode = 1;
}

function buildPatch(opts) {
  const appDir = findSourceDir(opts);
  const lang = opts.lang || 'zh-CN';
  const version = opts.version || DEFAULT_VERSION;
  const files = {};
  let totalReplacements = 0;
  let totalEntries = 0;

  for (const bundle of BUNDLES) {
    const fileName = `${bundle}.js`;
    const code = readBundle(appDir, bundle);
    const dict = loadDict(lang, bundle);
    const { replacements, warnings } = scanner.scanBundle(code, dict);
    if (warnings.length > 0) {
      throw new Error(`${fileName} 有 ${warnings.length} 条无法应用的翻译: ${warnings.map(w => `${w.key} (${w.reason})`).join('; ')}`);
    }
    const patched = scanner.applyReplacements(code, replacements);
    // 语法自检：修补后的 bundle 必须仍然能被 acorn 完整解析。
    scanner.parseBundle(patched);
    const out = {
      path: `resources/app/${fileName}`,
      originalSha256: sha256(code),
      patchedSha256: sha256(patched),
      originalBytes: Buffer.byteLength(code, 'utf8'),
      patchedBytes: Buffer.byteLength(patched, 'utf8'),
      replacementCount: replacements.length,
      replacements: replacements.map(r => ({ start: r.start, end: r.end, from: r.from, to: r.to })),
    };
    files[fileName] = out;
    totalReplacements += replacements.length;
    totalEntries += Object.keys(dict).length;
  }

  return {
    schema: 1,
    name: 'GitHub Desktop 简体中文补丁',
    language: lang,
    appVersion: version,
    generatedAt: new Date().toISOString(),
    stats: {
      dictionaryEntries: totalEntries,
      replacements: totalReplacements,
    },
    files,
  };
}

function cmdBuild(opts) {
  const patch = buildPatch(opts);
  const text = JSON.stringify(patch, null, 2) + '\n';
  if (opts['stdout-artifacts']) {
    process.stdout.write(text);
    console.error(`已生成补丁描述: ${patch.stats.dictionaryEntries} 个词条，${patch.stats.replacements} 处替换，` +
      BUNDLES.map(b => `${b}.js ${patch.files[b + '.js'].replacementCount} 处`).join('，'));
    return;
  }
  const outDir = path.join(ROOT, 'patches', patch.appVersion);
  fs.mkdirSync(outDir, { recursive: true });
  const outFile = path.join(outDir, 'patch.json');
  fs.writeFileSync(outFile, text, 'utf8');
  console.log(`已写入 ${outFile}`);
  console.log(`版本 ${patch.appVersion}：${patch.stats.dictionaryEntries} 个词条，${patch.stats.replacements} 处替换`);
  for (const b of BUNDLES) {
    const f = patch.files[b + '.js'];
    console.log(`  ${b}.js: ${f.replacementCount} 处, ${f.originalSha256.slice(0, 12)}… -> ${f.patchedSha256.slice(0, 12)}…`);
  }
}

function cmdVerify(opts) {
  const appDir = findAppDir(opts);
  const version = opts.version || DEFAULT_VERSION;
  const patchFile = opts.patch || path.join(ROOT, 'patches', version, 'patch.json');
  const patch = JSON.parse(fs.readFileSync(patchFile, 'utf8'));
  let ok = true;
  for (const bundle of BUNDLES) {
    const fileName = `${bundle}.js`;
    const spec = patch.files[fileName];
    const file = bundlePath(appDir, bundle);
    const current = fs.readFileSync(file, 'utf8');
    const hash = sha256(current);
    let state;
    if (hash === spec.patchedSha256) state = '已汉化（哈希匹配补丁后文件）';
    else if (hash === spec.originalSha256) state = '未汉化（哈希匹配原始文件）';
    else {
      state = '未知内容（哈希既不匹配原始文件也不匹配补丁后文件）';
      ok = false;
    }
    console.log(`${fileName}: ${state}`);
    if (state.startsWith('已汉化')) {
      try {
        scanner.parseBundle(current);
        console.log(`  语法检查通过，文件大小 ${Buffer.byteLength(current, 'utf8')} 字节`);
      } catch (e) {
        console.log(`  语法检查失败: ${e.message}`);
        ok = false;
      }
    }
  }
  if (!ok) process.exitCode = 1;
}

const commands = {
  scan: cmdScan,
  check: cmdCheck,
  build: cmdBuild,
  verify: cmdVerify,
};

function main() {
  const opts = parseArgs(process.argv.slice(2));
  const cmd = opts._[0];
  if (!cmd || !commands[cmd]) {
    console.error('用法: node tools/ghd-l10n.cjs <scan|check|build|verify> [--app-dir 目录] [--version 版本] [--lang zh-CN] [--verbose]');
    console.error('  build --stdout-artifacts  将 patch.json 输出到 stdout，由调用方负责写文件');
    process.exit(2);
  }
  try {
    commands[cmd](opts);
  } catch (e) {
    console.error(e && e.stack ? e.stack : String(e));
    process.exit(1);
  }
}

if (require.main === module) main();

module.exports = { ROOT, DEFAULT_VERSION, BUNDLES, parseArgs, findAppDir, findSourceDir, bundlePath, readBundle, sha256, loadDict };
