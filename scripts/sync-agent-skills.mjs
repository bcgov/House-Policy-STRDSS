#!/usr/bin/env node
/**
 * Synchronize canonical Agent Skills from `.agents/skills/` into `.claude/skills/`
 * for Claude Code compatibility.
 *
 * Guarantees:
 * - `.agents/skills/` is the single source of truth.
 * - Tracks managed skills in `.claude/skills/.sync-manifest.json`.
 * - Preserves existing Claude-specific skills and any unrelated files in `.claude/skills/`.
 * - Refuses to overwrite unmanaged skill directories with conflicting names unless `--force` is passed.
 * - Idempotent: skips writes when destination files are already identical.
 *
 * Usage:
 *   node scripts/sync-agent-skills.mjs [--check] [--dry-run] [--force]
 */

import crypto from 'node:crypto';
import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const SCRIPT_DIR = path.dirname(fileURLToPath(import.meta.url));
const DEFAULT_ROOT = path.resolve(SCRIPT_DIR, '..');
const MANIFEST_NAME = '.sync-manifest.json';
const MAX_CLAUDE_DESCRIPTION_LENGTH = 1536;

function parseArgs(argv) {
  const opts = {
    check: false,
    dryRun: false,
    force: false,
    root: DEFAULT_ROOT,
  };

  for (let i = 0; i < argv.length; i += 1) {
    const arg = argv[i];
    if (arg === '--check') {
      opts.check = true;
    } else if (arg === '--dry-run') {
      opts.dryRun = true;
    } else if (arg === '--force') {
      opts.force = true;
    } else if (arg === '--root' && argv[i + 1]) {
      opts.root = path.resolve(argv[i + 1]);
      i += 1;
    } else if (arg === '-h' || arg === '--help') {
      console.log(
        'Usage: node scripts/sync-agent-skills.mjs [--check] [--dry-run] [--force] [--root <dir>]',
      );
      process.exit(0);
    } else {
      console.error(`Unknown argument: ${arg}`);
      process.exit(2);
    }
  }

  return opts;
}

function sha256Buffer(buf) {
  return crypto.createHash('sha256').update(buf).digest('hex');
}

function listFilesRecursive(dir, baseDir = dir) {
  const results = new Map();
  if (!fs.existsSync(dir)) {
    return results;
  }

  const entries = fs.readdirSync(dir, { withFileTypes: true });
  entries.sort((a, b) => a.name.localeCompare(b.name));

  for (const entry of entries) {
    const fullPath = path.join(dir, entry.name);
    if (entry.isDirectory()) {
      for (const [rel, hash] of listFilesRecursive(fullPath, baseDir)) {
        results.set(rel, hash);
      }
    } else if (entry.isFile()) {
      const rel = path.relative(baseDir, fullPath).split(path.sep).join('/');
      results.set(rel, sha256Buffer(fs.readFileSync(fullPath)));
    }
  }

  return results;
}

function mapsEqual(a, b) {
  if (a.size !== b.size) return false;
  for (const [k, v] of a) {
    if (b.get(k) !== v) return false;
  }
  return true;
}

function parseFrontmatter(content) {
  const normalized = content.replace(/\r\n/g, '\n');
  if (!normalized.startsWith('---\n')) {
    return null;
  }
  const endIdx = normalized.indexOf('\n---\n', 4);
  if (endIdx === -1) {
    return null;
  }

  const block = normalized.slice(4, endIdx);
  const fields = {};
  let currentKey = null;

  for (const line of block.split('\n')) {
    const match = /^([A-Za-z0-9_-]+):\s*(.*)$/.exec(line);
    if (match) {
      currentKey = match[1];
      let value = match[2].trim();
      if (
        (value.startsWith('"') && value.endsWith('"')) ||
        (value.startsWith("'") && value.endsWith("'"))
      ) {
        value = value.slice(1, -1);
      }
      fields[currentKey] = value;
    } else if (currentKey && /^\s+/.test(line)) {
      fields[currentKey] = `${fields[currentKey]} ${line.trim()}`.trim();
    }
  }

  return fields;
}

function validateSkill(skillDirName, skillPath) {
  const skillMdPath = path.join(skillPath, 'SKILL.md');
  const errors = [];

  if (!fs.existsSync(skillMdPath)) {
    errors.push(`Missing SKILL.md in .agents/skills/${skillDirName}`);
    return errors;
  }

  const content = fs.readFileSync(skillMdPath, 'utf8');
  const fm = parseFrontmatter(content);

  if (!fm) {
    errors.push(`Invalid or missing YAML frontmatter in .agents/skills/${skillDirName}/SKILL.md`);
    return errors;
  }

  if (!fm.name) {
    errors.push(`Missing 'name' frontmatter in .agents/skills/${skillDirName}/SKILL.md`);
  } else {
    if (!/^[a-z0-9]+(?:-[a-z0-9]+)*$/.test(fm.name)) {
      errors.push(
        `Invalid skill name '${fm.name}' in .agents/skills/${skillDirName}/SKILL.md (expected lowercase kebab-case)`,
      );
    }
    if (fm.name !== skillDirName) {
      errors.push(
        `Frontmatter name '${fm.name}' does not match directory '${skillDirName}'`,
      );
    }
  }

  if (!fm.description) {
    errors.push(`Missing 'description' frontmatter in .agents/skills/${skillDirName}/SKILL.md`);
  } else if (fm.description.length > MAX_CLAUDE_DESCRIPTION_LENGTH) {
    errors.push(
      `Description for '${skillDirName}' is ${fm.description.length} chars (exceeds Claude Code ${MAX_CLAUDE_DESCRIPTION_LENGTH}-char listing limit)`,
    );
  }

  return errors;
}

function loadManifest(manifestPath) {
  if (!fs.existsSync(manifestPath)) {
    return { version: 1, source: '.agents/skills', managedSkills: {} };
  }
  try {
    const parsed = JSON.parse(fs.readFileSync(manifestPath, 'utf8'));
    if (!parsed || typeof parsed !== 'object' || typeof parsed.managedSkills !== 'object') {
      throw new Error('Invalid manifest shape');
    }
    return parsed;
  } catch (err) {
    console.error(`Failed to read ${manifestPath}: ${err.message}`);
    process.exit(2);
  }
}

function syncSkillDirectory(srcDir, dstDir, srcFiles, dstFiles) {
  fs.mkdirSync(dstDir, { recursive: true });

  // Copy added or modified files
  for (const [rel, srcHash] of srcFiles) {
    if (dstFiles.get(rel) !== srcHash) {
      const srcFile = path.join(srcDir, rel);
      const dstFile = path.join(dstDir, rel);
      fs.mkdirSync(path.dirname(dstFile), { recursive: true });
      fs.copyFileSync(srcFile, dstFile);
    }
  }

  // Remove files deleted from canonical skill directory
  for (const rel of dstFiles.keys()) {
    if (!srcFiles.has(rel)) {
      fs.rmSync(path.join(dstDir, rel), { force: true });
    }
  }
}

function main() {
  const opts = parseArgs(process.argv.slice(2));
  const sourceRoot = path.join(opts.root, '.agents', 'skills');
  const targetRoot = path.join(opts.root, '.claude', 'skills');
  const manifestPath = path.join(targetRoot, MANIFEST_NAME);

  if (!fs.existsSync(sourceRoot)) {
    console.error(`Canonical skills directory not found: ${sourceRoot}`);
    process.exit(1);
  }

  const canonicalNames = fs
    .readdirSync(sourceRoot, { withFileTypes: true })
    .filter((entry) => entry.isDirectory() && !entry.name.startsWith('.'))
    .map((entry) => entry.name)
    .sort((a, b) => a.localeCompare(b));

  const validationErrors = [];
  for (const name of canonicalNames) {
    validationErrors.push(...validateSkill(name, path.join(sourceRoot, name)));
  }

  if (validationErrors.length > 0) {
    console.error('Canonical skill validation failed:');
    for (const err of validationErrors) {
      console.error(`  - ${err}`);
    }
    process.exit(1);
  }

  const manifest = loadManifest(manifestPath);
  const previousManaged = new Set(Object.keys(manifest.managedSkills || {}));
  const canonicalSet = new Set(canonicalNames);

  const summary = {
    added: [],
    updated: [],
    unchanged: [],
    removed: [],
    preserved: [],
    conflicts: [],
  };

  // Detect preserved Claude-specific (unmanaged) skill directories
  if (fs.existsSync(targetRoot)) {
    for (const entry of fs.readdirSync(targetRoot, { withFileTypes: true })) {
      if (entry.isDirectory() && !entry.name.startsWith('.')) {
        if (!previousManaged.has(entry.name) && !canonicalSet.has(entry.name)) {
          summary.preserved.push(entry.name);
        }
      }
    }
    summary.preserved.sort((a, b) => a.localeCompare(b));
  }

  const nextManagedSkills = {};

  // Sync canonical skills -> .claude/skills/
  for (const name of canonicalNames) {
    const srcDir = path.join(sourceRoot, name);
    const dstDir = path.join(targetRoot, name);
    const srcFiles = listFilesRecursive(srcDir);
    const dstExists = fs.existsSync(dstDir);
    const dstFiles = dstExists ? listFilesRecursive(dstDir) : new Map();
    const isManaged = previousManaged.has(name);

    if (dstExists && !isManaged) {
      if (mapsEqual(srcFiles, dstFiles)) {
        summary.unchanged.push(name);
        nextManagedSkills[name] = Object.fromEntries(srcFiles);
        continue;
      }

      if (!opts.force) {
        summary.conflicts.push(name);
        continue;
      }
    }

    if (!dstExists) {
      summary.added.push(name);
      if (!opts.check && !opts.dryRun) {
        syncSkillDirectory(srcDir, dstDir, srcFiles, dstFiles);
      }
    } else if (!mapsEqual(srcFiles, dstFiles)) {
      summary.updated.push(name);
      if (!opts.check && !opts.dryRun) {
        syncSkillDirectory(srcDir, dstDir, srcFiles, dstFiles);
      }
    } else {
      summary.unchanged.push(name);
    }

    nextManagedSkills[name] = Object.fromEntries(srcFiles);
  }

  // Remove managed skills that were deleted from .agents/skills/
  for (const oldName of [...previousManaged].sort((a, b) => a.localeCompare(b))) {
    if (!canonicalSet.has(oldName)) {
      const dstDir = path.join(targetRoot, oldName);
      if (fs.existsSync(dstDir)) {
        summary.removed.push(oldName);
        if (!opts.check && !opts.dryRun) {
          fs.rmSync(dstDir, { recursive: true, force: true });
        }
      }
    }
  }

  const nextManifest = {
    version: 1,
    source: '.agents/skills',
    managedSkills: nextManagedSkills,
  };
  const nextManifestJson = `${JSON.stringify(nextManifest, null, 2)}\n`;
  const manifestChanged =
    !fs.existsSync(manifestPath) || fs.readFileSync(manifestPath, 'utf8') !== nextManifestJson;

  if (!opts.check && !opts.dryRun && summary.conflicts.length === 0 && manifestChanged) {
    fs.mkdirSync(targetRoot, { recursive: true });
    fs.writeFileSync(manifestPath, nextManifestJson, 'utf8');
  }

  // Output report
  const modeLabel = opts.check ? 'CHECK' : opts.dryRun ? 'DRY-RUN' : 'SYNC';
  console.log(`[${modeLabel}] Canonical skills: ${canonicalNames.length}`);
  if (summary.added.length) console.log(`  Added:     ${summary.added.join(', ')}`);
  if (summary.updated.length) console.log(`  Updated:   ${summary.updated.join(', ')}`);
  if (summary.removed.length) console.log(`  Removed:   ${summary.removed.join(', ')}`);
  if (summary.unchanged.length) console.log(`  Unchanged: ${summary.unchanged.length}`);
  if (summary.preserved.length) {
    console.log(`  Preserved Claude-specific skills: ${summary.preserved.join(', ')}`);
  }

  if (summary.conflicts.length > 0) {
    console.error(
      `  CONFLICT (unmanaged skill exists in .claude/skills/ and differs from .agents/skills/): ${summary.conflicts.join(', ')}`,
    );
    console.error(
      '  Rename the Claude-specific skill to avoid a name collision, or re-run with --force to overwrite it.',
    );
    process.exit(1);
  }

  const outOfSync =
    summary.added.length > 0 ||
    summary.updated.length > 0 ||
    summary.removed.length > 0 ||
    manifestChanged;

  if (opts.check && outOfSync) {
    console.error(
      'Skills in .claude/skills/ are out of sync with .agents/skills/. Run: node scripts/sync-agent-skills.mjs',
    );
    process.exit(1);
  }

  if (opts.check) {
    console.log('All skills in .claude/skills/ are in sync with .agents/skills/.');
  }
}

main();
