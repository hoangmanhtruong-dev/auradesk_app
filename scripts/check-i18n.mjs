// Kiểm tra độ phủ bản dịch tiếng Anh.
//   node scripts/check-i18n.mjs                 → báo khóa thiếu/thừa, exit 1 nếu thiếu
//   node scripts/check-i18n.mjs --missing f.json → ghi các khóa còn thiếu ra file (để dịch)
// Quy ước: chữ giao diện dùng t('câu tiếng Việt', ...args) từ '@/i18n'; khóa phải là chuỗi literal.
import fs from 'node:fs';
import path from 'node:path';
import { createRequire } from 'node:module';

const root = path.resolve(path.dirname(new URL(import.meta.url).pathname.replace(/^\/(\w:)/, '$1')), '..');
const require = createRequire(path.join(root, 'package.json'));
const ts = require('typescript');

function walk(dir, out = []) {
  for (const e of fs.readdirSync(dir, { withFileTypes: true })) {
    const p = path.join(dir, e.name);
    if (e.isDirectory()) walk(p, out);
    else if (/\.(ts|tsx)$/.test(e.name)) out.push(p);
  }
  return out;
}

function loadDictionary(file, exportName) {
  const text = fs.readFileSync(path.join(root, file), 'utf8');
  const sf = ts.createSourceFile(file, text, ts.ScriptTarget.Latest, true);
  const dict = new Map();
  sf.forEachChild(function visit(n) {
    if (ts.isVariableDeclaration(n) && n.name.getText() === exportName && n.initializer && ts.isObjectLiteralExpression(n.initializer)) {
      for (const p of n.initializer.properties) {
        if (ts.isPropertyAssignment(p) && (ts.isStringLiteral(p.name) || ts.isIdentifier(p.name)) && ts.isStringLiteralLike(p.initializer)) {
          dict.set(p.name.text, p.initializer.text);
        }
      }
    }
    n.forEachChild(visit);
  });
  return dict;
}

const used = new Map(); // key → first location
const dynamic = [];
for (const file of walk(path.join(root, 'src'))) {
  if (/[\\/]i18n[\\/]/.test(file)) continue;
  const text = fs.readFileSync(file, 'utf8');
  const kind = file.endsWith('.tsx') ? ts.ScriptKind.TSX : ts.ScriptKind.TS;
  const sf = ts.createSourceFile(file, text, ts.ScriptTarget.Latest, true, kind);
  sf.forEachChild(function visit(n) {
    if (ts.isCallExpression(n) && ts.isIdentifier(n.expression) && n.expression.text === 't' && n.arguments.length > 0) {
      const arg = n.arguments[0];
      const where = `${path.relative(root, file)}:${sf.getLineAndCharacterOfPosition(n.getStart()).line + 1}`;
      if (ts.isStringLiteralLike(arg)) {
        if (!used.has(arg.text)) used.set(arg.text, where);
      } else {
        dynamic.push(where);
      }
    }
    n.forEachChild(visit);
  });
}

const en = loadDictionary('src/i18n/en.ts', 'en');
const placeholders = (s) => (s.match(/\{\d+\}/g) ?? []).sort().join(',');
const missing = [...used.keys()].filter((k) => !en.has(k));
const unused = [...en.keys()].filter((k) => !used.has(k) && !k.startsWith('data:'));
const badPlaceholders = [...used.keys()].filter((k) => en.has(k) && placeholders(k) !== placeholders(en.get(k)));

// Từ điển backend: số chỗ trống Rust ({}, {e}, {:?}) phải bằng số {n} trong bản tiếng Anh.
const enBackend = loadDictionary('src/i18n/en-backend.ts', 'enBackend');
const rustHoles = (s) => (s.match(/\{[^{}]*\}/g) ?? []).length;
const badBackend = [...enBackend].filter(([vi, english]) => rustHoles(vi) !== (english.match(/\{\d+\}/g) ?? []).length);
for (const [vi, english] of badBackend) console.log(`Sai số chỗ trống (backend): "${vi}" → "${english}"`);

console.log(`Khóa đang dùng: ${used.size} · đã dịch: ${used.size - missing.length} · thiếu: ${missing.length} · thừa: ${unused.length} · backend: ${enBackend.size} mẫu`);
if (dynamic.length) console.log(`Lưu ý: ${dynamic.length} lời gọi t() với khóa động (không kiểm tra được), VD ${dynamic[0]}`);
for (const k of badPlaceholders) console.log(`Sai tham số {n}: "${k}" → "${en.get(k)}"`);

const outIndex = process.argv.indexOf('--missing');
if (outIndex > 0) {
  const out = Object.fromEntries(missing.map((k) => [k, used.get(k)]));
  fs.writeFileSync(process.argv[outIndex + 1], JSON.stringify(out, null, 1));
} else {
  for (const k of missing.slice(0, 20)) console.log(`  thiếu: ${JSON.stringify(k)} (${used.get(k)})`);
}
if (unused.length && process.argv.includes('--verbose')) unused.forEach((k) => console.log(`  thừa: ${JSON.stringify(k)}`));
process.exit(missing.length || badPlaceholders.length || badBackend.length ? 1 : 0);
