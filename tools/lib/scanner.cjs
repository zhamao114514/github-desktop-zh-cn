'use strict';

// Static localisation helpers for the webpack bundles shipped inside GitHub Desktop.
//
// The idea: never run our own code inside the app at runtime. Instead find the
// English string literals / template literals / string concatenations in the
// shipped JavaScript and replace only those whose text has a translation.
// Everything else (identifiers, CSS classes, IPC channel names, enum values)
// stays byte-for-byte untouched.

const acorn = require('../vendor/acorn/acorn.js');

const PARSE_OPTIONS = {
  ecmaVersion: 'latest',
  sourceType: 'script',
  allowHashBang: true,
  allowReturnOutsideFunction: true,
  allowAwaitOutsideFunction: true,
};

// React props whose string value is shown to the user (visible text, tooltip
// or accessible name). Deliberately an allow-list: props such as `type`,
// `role`, `className`, `value` or `id` often drive logic and must not be
// translated.
const TEXT_PROPS = new Set([
  'children',
  'label',
  'title',
  'subtitle',
  'text',
  'message',
  'description',
  'placeholder',
  'placeholderText',
  'namePlaceholder',
  'pathPlaceholder',
  'hint',
  'hintText',
  'helpText',
  'helperText',
  'tooltip',
  'tooltipText',
  'caption',
  'heading',
  'contentTitle',
  'actionTitle',
  'leadingText',
  'aria-label',
  'aria-description',
  'aria-valuetext',
  'ariaLabel',
  'ariaDescribedByText',
  'ariaLiveMessage',
  'alt',
  'summaryText',
  'buttonText',
  'okButtonText',
  'cancelButtonText',
  'okButtonTitle',
  'cancelButtonTitle',
  'okButtonAriaLabel',
  'cancelButtonAriaLabel',
  'buttonLabel',
  'buttonTitle',
  'emptyText',
  'dropdownAriaLabel',
  'noResultsText',
  'confirmText',
  'errorText',
  'errorMessage',
  'warningText',
  'noticeText',
  'bannerText',
  'promptText',
  'filterPlaceholder',
  'searchPlaceholder',
]);

function getAcorn() {
  return acorn;
}

function parseBundle(code) {
  return acorn.parse(code, PARSE_OPTIONS);
}

function isStringLiteral(node) {
  return node !== null && node !== undefined && node.type === 'Literal' && typeof node.value === 'string';
}

function propKey(prop) {
  if (!prop || prop.type !== 'Property' || prop.computed) return null;
  if (prop.key.type === 'Identifier') return prop.key.name;
  if (isStringLiteral(prop.key)) return prop.key.value;
  return null;
}

function isCreateElementCall(node) {
  if (!node || node.type !== 'CallExpression') return false;
  const callee = node.callee;
  if (!callee || callee.type !== 'MemberExpression' || callee.computed) return false;
  return callee.property.type === 'Identifier' && callee.property.name === 'createElement';
}

function templatePattern(node) {
  const parts = [];
  for (let i = 0; i < node.quasis.length; i++) {
    const quasi = node.quasis[i];
    const cooked = quasi.value.cooked;
    if (cooked === null || cooked === undefined) return null;
    parts.push(cooked);
    if (i < node.expressions.length) parts.push(`{${i}}`);
  }
  return parts.join('');
}

function flattenPlus(node, out) {
  if (!out) out = [];
  if (node.type === 'BinaryExpression' && node.operator === '+') {
    flattenPlus(node.left, out);
    flattenPlus(node.right, out);
    return out;
  }
  if (isStringLiteral(node)) {
    out.push({ kind: 'text', value: node.value });
    return out;
  }
  if (node.type === 'TemplateLiteral' && node.expressions.length === 0) {
    const cooked = node.quasis[0].value.cooked;
    if (cooked !== null && cooked !== undefined) {
      out.push({ kind: 'text', value: cooked });
      return out;
    }
  }
  out.push({ kind: 'expr', node });
  return out;
}

function concatPattern(node) {
  const parts = flattenPlus(node);
  let idx = 0;
  let pattern = '';
  for (const part of parts) {
    if (part.kind === 'text') pattern += part.value;
    else pattern += `{${idx++}}`;
  }
  return { pattern, parts, placeholders: idx };
}

function isNonValueLiteral(node, parent, propName) {
  if (!parent) return false;
  switch (parent.type) {
    case 'Property':
      if (propName === 'key' && !parent.computed) return true;
      if (parent.method && propName === 'key') return true;
      break;
    case 'MethodDefinition':
    case 'PropertyDefinition':
      if (propName === 'key' && !parent.computed) return true;
      break;
    case 'MemberExpression':
      if (propName === 'property' && !parent.computed) return true;
      break;
    case 'ExpressionStatement':
      if (parent.expression === node && typeof parent.directive === 'string') return true;
      break;
    case 'ImportDeclaration':
    case 'ExportNamedDeclaration':
    case 'ExportAllDeclaration':
      if (propName === 'source') return true;
      break;
    case 'LabeledStatement':
    case 'BreakStatement':
    case 'ContinueStatement':
      if (propName === 'label') return true;
      break;
    case 'SwitchCase':
      if (propName === 'test') return true;
      break;
    default:
      break;
  }
  return false;
}

/**
 * Scan a bundle.
 *
 * Returns every candidate expression (UI text or value-position string) and,
 * when translations are supplied, the list of non-overlapping replacements.
 */
function scanBundle(code, translations) {
  const ast = parseBundle(code);
  const candidates = new Map();

  function addCandidate(node, type, info, kind) {
    const id = `${node.start}:${node.end}`;
    let c = candidates.get(id);
    if (!c) {
      c = { type, start: node.start, end: node.end, node, key: info.key, ui: false, kinds: new Set() };
      candidates.set(id, c);
    }
    c.kinds.add(kind);
    if (kind !== 'value') c.ui = true;
    if (info.pattern) c.pattern = info.pattern;
    if (info.placeholders !== undefined) c.placeholders = info.placeholders;
  }

  // Walk an expression in a "this is rendered to the user" position.
  function collectUi(node, kind) {
    if (!node) return;
    switch (node.type) {
      case 'Literal':
        if (typeof node.value === 'string') addCandidate(node, 'literal', { key: node.value }, kind);
        return;
      case 'TemplateLiteral': {
        const pattern = templatePattern(node);
        if (pattern !== null) {
          addCandidate(node, 'template', { key: pattern, pattern, placeholders: node.expressions.length }, kind);
        }
        return;
      }
      case 'BinaryExpression': {
        if (node.operator !== '+') return;
        const info = concatPattern(node);
        if (info.pattern.length > 0) {
          addCandidate(node, 'concat', { key: info.pattern, pattern: info.pattern, placeholders: info.placeholders }, kind);
        }
        return;
      }
      case 'ConditionalExpression':
        collectUi(node.consequent, kind);
        collectUi(node.alternate, kind);
        return;
      case 'LogicalExpression':
        collectUi(node.left, kind);
        collectUi(node.right, kind);
        return;
      case 'ArrayExpression':
        for (const el of node.elements) collectUi(el, kind);
        return;
      case 'SequenceExpression':
        if (node.expressions.length > 0) collectUi(node.expressions[node.expressions.length - 1], kind);
        return;
      case 'ChainExpression':
        collectUi(node.expression, kind);
        return;
      case 'ParenthesizedExpression':
        collectUi(node.expression, kind);
        return;
      default:
        // Identifiers, calls, member expressions, functions, objects … are
        // runtime values or logic, not translatable literals.
        return;
    }
  }

  function processCreateElement(call) {
    const propsNode = call.arguments[1];
    if (propsNode && propsNode.type === 'ObjectExpression') {
      for (const prop of propsNode.properties) {
        const key = propKey(prop);
        if (key === null || !TEXT_PROPS.has(key)) continue;
        collectUi(prop.value, `prop:${key}`);
      }
    }
    for (let i = 2; i < call.arguments.length; i++) {
      const arg = call.arguments[i];
      // Spread arguments are runtime arrays; nothing to do for them here.
      if (arg && arg.type !== 'SpreadElement') collectUi(arg, 'text');
    }
  }

  function walk(node, parent, propName) {
    if (!node || typeof node.type !== 'string') return;

    if (isCreateElementCall(node)) processCreateElement(node);

    if (node.type === 'Literal' && typeof node.value === 'string') {
      if (!isNonValueLiteral(node, parent, propName)) {
        addCandidate(node, 'literal', { key: node.value }, 'value');
      }
    } else if (node.type === 'TemplateLiteral') {
      const tagged = parent && parent.type === 'TaggedTemplateExpression';
      if (!tagged) {
        const pattern = templatePattern(node);
        if (pattern !== null) {
          addCandidate(node, 'template', { key: pattern, pattern, placeholders: node.expressions.length }, 'value');
        }
      }
    } else if (node.type === 'BinaryExpression' && node.operator === '+') {
      const insidePlus = parent && parent.type === 'BinaryExpression' && parent.operator === '+';
      if (!insidePlus) {
        const info = concatPattern(node);
        if (info.pattern.length > 0) {
          addCandidate(node, 'concat', { key: info.pattern, pattern: info.pattern, placeholders: info.placeholders }, 'value');
        }
      }
    }

    for (const key of Object.keys(node)) {
      if (key === 'start' || key === 'end' || key === 'loc' || key === 'range') continue;
      const value = node[key];
      if (Array.isArray(value)) {
        for (const child of value) {
          if (child && typeof child.type === 'string') walk(child, node, key);
        }
      } else if (value && typeof value.type === 'string') {
        walk(value, node, key);
      }
    }
  }

  walk(ast, null, null);

  const result = {
    candidates: [...candidates.values()].map(c => ({
      type: c.type,
      start: c.start,
      end: c.end,
      key: c.key,
      ui: c.ui,
      kinds: [...c.kinds].sort(),
      placeholderCount: c.placeholders,
    })),
  };

  if (translations) {
    const computed = computeReplacements(code, candidates, translations);
    result.replacements = computed.replacements;
    result.warnings = computed.warnings;
  }

  return result;
}

function escapeTemplateText(value) {
  return value
    .replace(/\\/g, '\\\\')
    .replace(/`/g, '\\`')
    .replace(/\$\{/g, '\\${')
    .replace(/\r/g, '\\r')
    .replace(/\u2028/g, '\\u2028')
    .replace(/\u2029/g, '\\u2029');
}

/**
 * Parse a translation containing {0}, {1} … placeholders.
 *
 * Placeholders that are used must appear in strictly ascending original order,
 * at most once each. Placeholders may be omitted entirely: some templates use
 * an extra expression only for English pluralisation ("file" + "s") or a
 * platform name, which Chinese does not need. Omitted expressions are simply
 * not emitted, so no logic/state is introduced by the translation layer.
 */
function parsePlaceholders(text, count) {
  const re = /\{(\d+)\}/g;
  const texts = [];
  const indices = [];
  let last = 0;
  let m;
  while ((m = re.exec(text)) !== null) {
    texts.push(text.slice(last, m.index));
    indices.push(Number(m[1]));
    last = m.index + m[0].length;
  }
  texts.push(text.slice(last));
  let previous = -1;
  for (const index of indices) {
    if (!Number.isInteger(index) || index < 0 || index >= count || index <= previous) return null;
    previous = index;
  }
  return { texts, indices };
}

function buildReplacement(code, candidate, translation) {
  const source = code.slice(candidate.start, candidate.end);
  if (candidate.type === 'literal') {
    return JSON.stringify(translation)
      .replace(/\u2028/g, '\\u2028')
      .replace(/\u2029/g, '\\u2029');
  }

  const node = candidate.node;
  if (candidate.type === 'template') {
    const count = node.expressions.length;
    if (count === 0) return JSON.stringify(translation);
    const parsed = parsePlaceholders(translation, count);
    if (parsed === null) return null;
    const { texts, indices } = parsed;
    let out = '`';
    for (let i = 0; i < indices.length; i++) {
      out += escapeTemplateText(texts[i]);
      const expr = node.expressions[indices[i]];
      out += '${' + code.slice(expr.start, expr.end) + '}';
    }
    out += escapeTemplateText(texts[indices.length]) + '`';
    return out;
  }

  if (candidate.type === 'concat') {
    const parts = flattenPlus(node);
    const exprs = parts.filter(p => p.kind === 'expr').map(p => p.node);
    const parsed = parsePlaceholders(translation, exprs.length);
    if (parsed === null) return null;
    const { texts, indices } = parsed;
    const pieces = [];
    if (texts[0] !== '') pieces.push(JSON.stringify(texts[0]));
    for (let i = 0; i < indices.length; i++) {
      if (pieces.length === 0) pieces.push('""');
      const expr = exprs[indices[i]];
      pieces.push('(' + code.slice(expr.start, expr.end) + ')');
      if (texts[i + 1] !== '') pieces.push(JSON.stringify(texts[i + 1]));
    }
    if (pieces.length === 0) pieces.push('""');
    return '(' + pieces.join('+') + ')';
  }

  throw new Error('Unknown candidate type ' + candidate.type);
}

function computeReplacements(code, candidates, translations) {
  const list = [...candidates.values()].sort((a, b) => a.start - b.start || b.end - a.end);
  const replacements = [];
  const warnings = [];
  let coveredUntil = -1;

  for (const c of list) {
    if (c.start < coveredUntil) continue; // nested in an already replaced expression
    if (!Object.prototype.hasOwnProperty.call(translations, c.key)) continue;
    const rawEntry = translations[c.key];
    const entry = typeof rawEntry === 'string' ? { text: rawEntry } : rawEntry;
    if (!entry || typeof entry.text !== 'string') continue;
    // Optional per-entry filters (used for words that also appear as key names,
    // credential attributes, CSS class lookup keys, enum values, etc.):
    //   scope: "ui"  -> only replace occurrences in rendered text props/children
    //   only: [start] -> replace only at these generated-code offsets
    //   exclude: [start] -> never replace at these offsets
    if (entry.scope === 'ui' && !c.ui) continue;
    if (Array.isArray(entry.only) && !entry.only.includes(c.start)) continue;
    if (Array.isArray(entry.exclude) && entry.exclude.includes(c.start)) continue;
    const translation = entry.text;
    if (translation.length === 0) continue;
    if (translation === c.key) continue;

    let to;
    try {
      to = buildReplacement(code, c, translation);
    } catch (e) {
      warnings.push({ key: c.key, start: c.start, reason: 'build failed: ' + e.message });
      continue;
    }
    if (to === null) {
      warnings.push({
        key: c.key,
        start: c.start,
        reason: 'placeholder mismatch: used placeholders must be in strictly ascending original order, without repetition or out-of-range indexes',
      });
      continue;
    }
    replacements.push({
      start: c.start,
      end: c.end,
      from: code.slice(c.start, c.end),
      to,
      type: c.type,
      key: c.key,
      ui: c.ui,
    });
    coveredUntil = c.end;
  }
  return { replacements, warnings };
}

function applyReplacements(code, replacements) {
  const sorted = [...replacements].sort((a, b) => b.start - a.start);
  let out = code;
  let expectedEnd = code.length;
  for (const r of sorted) {
    if (r.end > expectedEnd) throw new Error(`Overlapping replacement at ${r.start}..${r.end}`);
    const actual = out.slice(r.start, r.end);
    if (actual !== r.from) {
      throw new Error(`Original text mismatch at ${r.start}..${r.end}: expected ${JSON.stringify(r.from.slice(0, 60))}, got ${JSON.stringify(actual.slice(0, 60))}`);
    }
    out = out.slice(0, r.start) + r.to + out.slice(r.end);
    expectedEnd = r.start;
  }
  return out;
}

module.exports = {
  TEXT_PROPS,
  getAcorn,
  parseBundle,
  scanBundle,
  computeReplacements,
  buildReplacement,
  applyReplacements,
  templatePattern,
  concatPattern,
  flattenPlus,
  escapeTemplateText,
  parsePlaceholders,
};
