import { createServer } from 'node:http';
import { createHash, randomBytes, randomUUID } from 'node:crypto';
import { readFile, writeFile, mkdir, rename, rm } from 'node:fs/promises';
import { fileURLToPath, pathToFileURL } from 'node:url';
import { join, resolve } from 'node:path';
import { execFile } from 'node:child_process';
import { promisify } from 'node:util';
import { createProject, validateProject, serializeProject, parseProjectModule, projectGeography } from './project.mjs';
import { loadCatalog } from './catalog.mjs';
import { geographyDefinition } from '../../anthroprocenia/maps/colossal-earth/anthro-colossal-earth-geography-data.js';

const exec = promisify(execFile);
const directory = fileURLToPath(new URL('.', import.meta.url));
const repository = resolve(directory, '..', '..');
const modDirectory = join(repository, 'anthroprocenia');
const mapRelative = join('maps', 'colossal-earth', 'anthro-colossal-earth-editor-map.js');
const hash = text => createHash('sha256').update(text).digest('hex');
const statusError = (message, status = 400) => Object.assign(new Error(message), { status });
const runtimeFiles = ['anthroprocenia.modinfo', join('maps', 'colossal-earth', 'anthro-colossal-earth-map.js'),
  join('ui', 'geography', 'anthroprocenia-geography.js'),
  join('maps', 'colossal-earth', 'anthro-colossal-earth-generation.js'),
  join('maps', 'colossal-earth', 'anthro-colossal-earth-editor.js'),
  join('maps', 'colossal-earth', 'anthro-colossal-earth-geography.js'),
  join('maps', 'colossal-earth', 'anthro-colossal-earth-hierarchy.js'),
  join('maps', 'colossal-earth', 'anthro-colossal-earth-geography-data.js'),
  join('maps', 'colossal-earth', 'anthro-colossal-earth-source.js'),
  join('maps', 'colossal-earth', 'anthro-colossal-earth-data.js')];

export async function gameRunning() {
  if (process.platform !== 'win32') throw new Error('The deployment safety check currently requires Windows.');
  const { stdout } = await exec('powershell.exe', ['-NoProfile', '-NonInteractive', '-Command',
    "$ErrorActionPreference='Stop'; @(Get-Process | Where-Object { $_.ProcessName -like 'Civ7*' }).Count"]);
  const count = Number(stdout.trim());
  if (!Number.isInteger(count)) throw new Error('Could not determine whether Civilization VII is running.');
  return count > 0;
}

async function replace(file, contents) {
  const temporary = `${file}.${randomUUID()}.tmp`;
  try {
    await writeFile(temporary, contents, { flag: 'wx' });
    await rename(temporary, file);
  } finally {
    await rm(temporary, { force: true });
  }
}

export async function saveProject({ project, revision }, options) {
  const { sourceDirectory, installedDirectory, backupDirectory, catalog, baseProject, isGameRunning } = options;
  validateProject(project, catalog);
  if (await isGameRunning()) throw statusError('Close Civilization VII before using Save Changes. Export Project remains available.', 409);
  const sourceFile = join(sourceDirectory, mapRelative), installedFile = join(installedDirectory, mapRelative);
  const previous = await readFile(sourceFile, 'utf8');
  if (hash(previous) !== revision) throw statusError('The map changed on disk. Export your work, reload, and merge before saving.', 409);
  parseProjectModule(previous);
  for (const relative of runtimeFiles) {
    let installed;
    try { installed = await readFile(join(installedDirectory, relative)); }
    catch (error) {
      if (error.code !== 'ENOENT') throw error;
      throw statusError('Install current Anthroprocenia source before saving: the installed editor integration is missing.', 409);
    }
    if (hash(installed) !== hash(await readFile(join(sourceDirectory, relative)))) {
      throw statusError('Installed mod differs from source. Install current source, restart the editor, then save again.', 409);
    }
  }
  const installedPrevious = await readFile(installedFile, 'utf8');
  if (installedPrevious !== previous) throw statusError('Installed map edits differ from source. Resolve the versions before saving.', 409);
  const backup = join(backupDirectory, `${new Date().toISOString().replace(/[:.]/g, '-')}-${randomUUID().slice(0, 8)}`);
  await mkdir(backup, { recursive: true });
  await writeFile(join(backup, 'source-editor-map.js'), previous, { flag: 'wx' });
  await writeFile(join(backup, 'installed-editor-map.js'), installedPrevious, { flag: 'wx' });
  await writeFile(join(backup, 'project.json'), JSON.stringify(parseProjectModule(previous) || baseProject), { flag: 'wx' });
  if (await readFile(join(backup, 'source-editor-map.js'), 'utf8') !== previous ||
      await readFile(join(backup, 'installed-editor-map.js'), 'utf8') !== installedPrevious) {
    throw new Error('Map backup verification failed; nothing was applied.');
  }
  const contents = serializeProject(project);
  try {
    await replace(sourceFile, contents);
    await replace(installedFile, contents);
    if (await readFile(sourceFile, 'utf8') !== contents || await readFile(installedFile, 'utf8') !== contents) {
      throw new Error('Saved map verification failed.');
    }
  } catch (error) {
    try {
      await replace(sourceFile, previous);
      await replace(installedFile, installedPrevious);
    } catch (rollbackError) {
      throw new Error(`Save and rollback failed. Restore both map modules from ${backup}. ${error.message}; ${rollbackError.message}`);
    }
    throw new Error(`Save failed and the previous map was restored. ${error.message}`);
  }
  return { revision: hash(contents), backup,
    message: 'Changes saved, backed up and SHA256-verified in source and the installed mod. Start a new Colossal Earth game.' };
}

export function createEditorServer(options) {
  const token = randomBytes(32).toString('hex');
  let saving = false;
  const staticFiles = new Map([
    ['/', [join(directory, 'index.html'), 'text/html']],
    ['/editor.css', [join(directory, 'editor.css'), 'text/css']],
    ['/editor.mjs', [join(directory, 'editor.mjs'), 'text/javascript']],
    ['/geography.mjs', [join(options.sourceDirectory, 'maps', 'colossal-earth', 'anthro-colossal-earth-geography.js'), 'text/javascript']],
    ['/hierarchy.mjs', [join(options.sourceDirectory, 'maps', 'colossal-earth', 'anthro-colossal-earth-hierarchy.js'), 'text/javascript']],
    ['/anthro-colossal-earth-geography-data.js', [join(options.sourceDirectory, 'maps', 'colossal-earth', 'anthro-colossal-earth-geography-data.js'), 'text/javascript']],
    ['/shared/anthroprocenia-ui.js', [join(options.sourceDirectory, 'ui', 'map', 'anthroprocenia-ui.js'), 'text/javascript']],
  ]);
  return createServer(async (request, response) => {
    const send = (status, data, type = 'application/json') => {
      response.writeHead(status, { 'Content-Type': `${type}; charset=utf-8`, 'Cache-Control': 'no-store',
        'X-Content-Type-Options': 'nosniff', 'X-Frame-Options': 'DENY',
        'Content-Security-Policy': "default-src 'self'; script-src 'self'; style-src 'self' 'unsafe-inline'; img-src 'self' blob: data:; connect-src 'self'; frame-ancestors 'none'" });
      response.end(type === 'application/json' ? JSON.stringify(data) : data);
    };
    try {
      const expected = `127.0.0.1:${serverPort(response)}`;
      if (request.headers.host !== expected || (request.headers.origin && request.headers.origin !== `http://${expected}`)) {
        throw statusError('Only the local editor may access this server.', 403);
      }
      if (options.hierarchyRevision && ['/api/project', '/api/save'].includes(request.url) &&
          (hash(await readFile(join(options.sourceDirectory, 'data', 'geography-hierarchy.xml'))) !== options.hierarchyRevision ||
           hash(await readFile(join(options.sourceDirectory, 'maps', 'colossal-earth', 'anthro-colossal-earth-geography-data.js'))) !== options.hierarchyModuleRevision)) {
        throw statusError('The geographic hierarchy changed. Export unsaved work, rebuild the geography, then restart the editor.', 409);
      }
      if (request.method === 'GET' && request.url === '/api/session') return send(200, { token });
      if (request.method === 'GET' && request.url === '/api/catalog') return send(200, options.catalog);
      if (request.method === 'GET' && request.url === '/api/project') {
        const text = await readFile(join(options.sourceDirectory, mapRelative), 'utf8');
        const project = parseProjectModule(text) || options.baseProject;
        validateProject(project, options.catalog);
        return send(200, { project, revision: hash(text), geography: projectGeography(project) });
      }
      if (request.method === 'POST' && request.url === '/api/save') {
        if (request.headers['x-editor-token'] !== token) throw statusError('Reload the editor to authorize saving.', 403);
        if (!request.headers['content-type']?.startsWith('application/json')) throw statusError('Expected JSON project.', 415);
        if (saving) throw statusError('Another save is in progress.', 409);
        saving = true;
        try {
          let size = 0;
          const parts = [];
          for await (const chunk of request) {
            size += chunk.length;
            if (size > 16 * 1024 * 1024) throw statusError('Project exceeds the 16 MB limit.', 413);
            parts.push(chunk);
          }
          let body;
          try { body = JSON.parse(Buffer.concat(parts).toString('utf8')); }
          catch { throw statusError('Invalid project JSON.'); }
          return send(200, await saveProject(body, options));
        } finally { saving = false; }
      }
      const file = staticFiles.get(request.url);
      if (request.method === 'GET' && file) return send(200, await readFile(file[0]), file[1]);
      send(404, { error: 'Not found.' });
    } catch (error) {
      console.error(`[Map editor] ${error.message}`);
      if (!response.headersSent) send(error.status || 400, { error: error.message });
      else response.destroy(error);
    }
  });
}

function serverPort(response) {
  return response.socket.localPort;
}

async function main() {
  const gameDirectory = process.env.ANTHRO_CIV7_PATH ||
    "C:\\Program Files (x86)\\Steam\\steamapps\\common\\Sid Meier's Civilization VII";
  if (!process.env.LOCALAPPDATA) throw new Error('LOCALAPPDATA is required to locate the installed mod.');
  const hierarchyRevision = hash(await readFile(join(modDirectory, 'data', 'geography-hierarchy.xml')));
  if (hierarchyRevision !== geographyDefinition.sourceHash) {
    throw new Error('Geography XML changed. Run python .\\tools\\build-geography.py before starting the editor.');
  }
  const hierarchyModuleRevision = hash(await readFile(join(modDirectory, 'maps', 'colossal-earth', 'anthro-colossal-earth-geography-data.js')));
  const baseProject = createProject(await readFile(join(modDirectory, 'maps', 'colossal-earth', 'anthro-colossal-earth-coordinates.sql'), 'utf8'));
  const catalog = await loadCatalog(gameDirectory, modDirectory, baseProject);
  validateProject(baseProject, catalog);
  const options = { sourceDirectory: modDirectory, hierarchyRevision, hierarchyModuleRevision,
    installedDirectory: join(process.env.LOCALAPPDATA, 'Firaxis Games', "Sid Meier's Civilization VII", 'Mods', 'anthroprocenia'),
    backupDirectory: join(directory, 'backups'), baseProject, catalog, isGameRunning: gameRunning };
  const server = createEditorServer(options);
  await new Promise((resolveListen, reject) => {
    server.once('error', reject);
    server.listen(0, '127.0.0.1', resolveListen);
  });
  const url = `http://127.0.0.1:${server.address().port}`;
  console.log(`Colossal Earth editor ready: ${url}\nKeep this window open. Ctrl+C stops the editor.`);
  console.log(`Catalogue: ${catalog.feature.length} features, ${catalog.wonder.length} wonders, ${catalog.resource.length} resources.`);
  if (!process.argv.includes('--no-browser')) {
    try { await exec('powershell.exe', ['-NoProfile', '-NonInteractive', '-Command', `Start-Process '${url}'`]); }
    catch (error) { console.error(`Browser could not be opened. Open ${url} manually. ${error.message}`); }
  }
}

if (process.argv[1] && import.meta.url === pathToFileURL(resolve(process.argv[1])).href) {
  main().catch(error => { console.error(error.message); process.exitCode = 1; });
}
