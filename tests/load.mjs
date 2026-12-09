import { readFile } from 'node:fs/promises';

// Loads a mod module for a test. The mod has no package config, so modules are imported from data: URLs, and any relative
// relative imports inside them are first replaced by the recursively loaded data URL of that module.
const cache = new Map();
export async function loadModule(file) {
  if (cache.has(file)) return cache.get(file);
  const url = await moduleUrl(new URL(`../anthroprocenia/ui/map/${file}`, import.meta.url));
  cache.set(file, import(url));
  return cache.get(file);
}
const urls = new Map();
async function moduleUrl(fileUrl) {
  if (urls.has(fileUrl.href)) return urls.get(fileUrl.href);
  let source = await readFile(fileUrl, 'utf8');
  for (const dependency of new Set([...source.matchAll(/from '(\.[^']+)'/g)].map(match => match[1]))) {
    source = source.split(`'${dependency}'`).join(`'${await moduleUrl(new URL(dependency, fileUrl))}'`);
  }
  const url = `data:text/javascript;base64,${Buffer.from(source).toString('base64')}`;
  urls.set(fileUrl.href, url);
  return url;
}
