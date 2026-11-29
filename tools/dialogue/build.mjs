// build.mjs - builds the dialogue tables that poe-dialog-trans reads.
//
// Usage: node build.mjs [all | <code>]... [--install]
//
// The script asks the patch server of the game for the current patch version.
// Then pathofexile-dat exports the NPC text tables for that patch in English and in each target language.
// The script writes one file data/dialogue.en-<code>.json for each target language.
// With --install, it also copies the files to the folder poe-dialog-trans in the user profile.
//
// Exit status: 0 for success, 1 for a failure, 2 for an unknown language.
import { spawnSync } from 'node:child_process';
import * as fs from 'node:fs';
import * as net from 'node:net';
import * as path from 'node:path';
import { fileURLToPath } from 'node:url';

// Maps the language code in the filename to the name of the language in the game data.
// English is the source of each table, so it is not a target.
const TARGETS = {
  'fr': 'French',
  'de': 'German',
  'ja': 'Japanese',
  'ko': 'Korean',
  'pt': 'Portuguese',
  'ru': 'Russian',
  'es': 'Spanish',
  'th': 'Thai',
  'zh-tw': 'Traditional Chinese',
};
// The tables of the game data that contain NPC text.
// The lore dialogs that the player reads page by page are in NPCTalkDialogueTextAudio.
const TABLES = ['NPCTextAudio', 'NPCTalkDialogueTextAudio'];
// The patch server of Path of Exile 2. The app asks the same server at its start.
const PATCH_HOST = 'patch.pathofexile2.com';
const PATCH_PORT = 13060;
const APP_FOLDER = 'poe-dialog-trans';

const toolDir = path.dirname(fileURLToPath(import.meta.url));
const dataDir = path.resolve(toolDir, '..', '..', 'data');
const exportDir = path.join(dataDir, 'export');

const args = process.argv.slice(2);
const install = args.includes('--install');
let targets = args.filter(arg => arg !== '--install').map(arg => arg.toLowerCase());
if (targets.length === 0 || targets.includes('all')) {
  targets = Object.keys(TARGETS);
}

const unknown = targets.filter(target => !TARGETS[target]);
if (unknown.length > 0) {
  console.error(`Unknown language: ${unknown.join(', ')}`);
  console.error(`Usage: node build.mjs [all | ${Object.keys(TARGETS).join(' | ')}]... [--install]`);
  process.exit(2);
}

let installDir = null;
if (install) {
  if (!process.env.USERPROFILE) {
    console.error('USERPROFILE is not set; cannot install.');
    process.exit(1);
  }
  installDir = path.join(process.env.USERPROFILE, APP_FOLDER);
}

const patch = await latestPatch();
console.log(`Game patch ${patch}`);

fs.mkdirSync(exportDir, { recursive: true });
// pathofexile-dat reads config.json from its work folder and writes the export to that folder.
fs.writeFileSync(path.join(exportDir, 'config.json'), JSON.stringify({
  patch,
  translations: ['English', ...targets.map(target => TARGETS[target])],
  tables: TABLES.map(name => ({ name, columns: ['Id', 'Text'] })),
}, null, 2));

const cli = path.join(toolDir, 'node_modules', 'pathofexile-dat', 'dist', 'cli', 'run.js');
const run = spawnSync(process.execPath, [cli], { cwd: exportDir, stdio: 'inherit' });
if (run.status !== 0) {
  console.error('Export failed.');
  process.exit(1);
}

for (const target of targets) {
  const { entries, pageMismatches } = buildEntries(target);
  const fileName = `dialogue.en-${target}.json`;
  const outFile = path.join(dataDir, fileName);
  fs.writeFileSync(outFile, JSON.stringify({ patch, source: 'en', target, entries }));
  console.log(`${TARGETS[target]}: ${entries.length} entries (${pageMismatches} paged differently) -> ${outFile}`);

  if (installDir) {
    fs.mkdirSync(installDir, { recursive: true });
    fs.copyFileSync(outFile, path.join(installDir, fileName));
  }
}

if (installDir) {
  console.log(`Installed to ${installDir}`);
}

// Returns the entries for one target language, and the number of texts with a different page count in the two languages.
function buildEntries(target) {
  const targetName = TARGETS[target];
  const entries = [];
  const seen = new Set();
  let pageMismatches = 0;

  for (const table of TABLES) {
    const source = readTable('English', table);
    const translated = readTable(targetName, table);

    for (let i = 0; i < source.length; i++) {
      const row = source[i];
      const other = translated[i];
      // Row i of the translated table must be the translation of row i of the English table.
      if (!other || other.Id !== row.Id) {
        console.error(`Table ${table} is not aligned between English and ${targetName} at row ${i}.`);
        process.exit(1);
      }

      // Skip empty rows, rows with the mark [DNT (do not translate), and rows that have no translation.
      if (!row.Text.trim() || row.Text.includes('[DNT') || row.Text === other.Text) {
        continue;
      }

      const en = pages(row.Text);
      let translatedPages = pages(other.Text);
      if (en.length === 0 || translatedPages.length === 0) {
        continue;
      }

      // Page N in English maps to page N of the translation.
      // When the page counts differ, the full translation becomes one page.
      if (translatedPages.length !== en.length) {
        pageMismatches++;
        translatedPages = [translatedPages.join(' ')];
      }

      // Skip a row that has the same English pages and the same translated pages as a row before it.
      const key = en.join('\u0001') + '\u0002' + translatedPages.join('\u0001');
      if (seen.has(key)) {
        continue;
      }

      seen.add(key);
      entries.push({ id: row.Id, en, [target]: translatedPages });
    }
  }

  return { entries, pageMismatches };
}

function readTable(language, table) {
  return JSON.parse(fs.readFileSync(path.join(exportDir, 'tables', language, `${table}.json`), 'utf8'));
}

// Splits a text into pages. <continue> is the page break in the game text, in each language.
function pages(text) {
  return text.split('<continue>').map(clean).filter(page => page.length > 0);
}

// Deletes the markup of the game text. A <br> tag becomes a space.
function clean(text) {
  return text
    .replace(/<br\s*\/?>/g, ' ')
    .replace(/<[^>]*>/g, '')
    .replace(/[{}]/g, '')
    .replace(/\s+/g, ' ')
    .trim();
}

// Asks the patch server for the current patch version, with a time limit of 10 s.
// The request is the two bytes 1 and 7. The answer contains a URL of the form poecdn.com/<version>/.
function latestPatch() {
  return new Promise((resolve, reject) => {
    const socket = net.connect(PATCH_PORT, PATCH_HOST);
    const timer = setTimeout(() => {
      socket.destroy();
      reject(new Error('The patch server did not answer.'));
    }, 10000);

    socket.on('connect', () => socket.write(Buffer.from([1, 7])));
    socket.on('error', error => {
      clearTimeout(timer);
      reject(error);
    });
    socket.on('data', data => {
      clearTimeout(timer);
      socket.destroy();
      const match = data.toString('latin1').replaceAll('\0', '').match(/poecdn\.com\/([0-9.]+)\//);
      if (match) {
        resolve(match[1]);
      } else {
        reject(new Error('The patch server answer did not contain a version.'));
      }
    });
  });
}
