export const COLOSSAL_EARTH_WIDTH = 128;
export const COLOSSAL_EARTH_HEIGHT = 128;
export const EARTH_RADIUS_KM = 6371.0088;
export const COLOSSAL_EARTH_PROJECTION = 'lambert-cylindrical-equal-area';

const radians = Math.PI / 180;
const clamp = (value, low, high) => Math.max(low, Math.min(high, value));
const wrap = (value, size) => ((value % size) + size) % size;

function dimensions(width, height) {
  if (!Number.isInteger(width) || !Number.isInteger(height) || width < 4 || height < 4) {
    throw new Error('Earth projection requires integer grid dimensions of at least four tiles.');
  }
}

export function earthCellAreaKm2(width = COLOSSAL_EARTH_WIDTH, height = COLOSSAL_EARTH_HEIGHT) {
  dimensions(width, height);
  return 4 * Math.PI * EARTH_RADIUS_KM ** 2 / (width * height);
}

export function earthStandardParallel(width = COLOSSAL_EARTH_WIDTH, height = COLOSSAL_EARTH_HEIGHT) {
  dimensions(width, height);
  const aspect = width / (height * Math.sqrt(3) / 2);
  if (aspect > Math.PI) throw new Error('Earth grid is too wide for the equal-area cylindrical projection.');
  return Math.acos(Math.sqrt(aspect / Math.PI)) / radians;
}

export function geographicToEarthPlot(longitude, latitude, width = COLOSSAL_EARTH_WIDTH, height = COLOSSAL_EARTH_HEIGHT) {
  dimensions(width, height);
  if (!Number.isFinite(longitude) || !Number.isFinite(latitude) || latitude < -90 || latitude > 90) {
    throw new Error('Earth coordinates require a finite longitude and latitude between -90 and 90.');
  }
  const y = clamp(Math.round((Math.sin(latitude * radians) + 1) * height / 2 - 0.5), 0, height - 1);
  const column = wrap(longitude + 180, 360) * width / 360 - 0.5 - (y & 1) / 2;
  return { x: wrap(Math.round(column), width), y };
}

export function earthPlotToGeographic(x, y, width = COLOSSAL_EARTH_WIDTH, height = COLOSSAL_EARTH_HEIGHT) {
  dimensions(width, height);
  if (!Number.isFinite(x) || !Number.isFinite(y) || y < -0.5 || y > height - 0.5) {
    throw new Error('Earth plot coordinates must be finite and inside the projected latitude extent.');
  }
  const row = clamp(Math.round(y), 0, height - 1);
  return {
    longitude: wrap((x + 0.5 + (row & 1) / 2) * 360 / width, 360) - 180,
    latitude: Math.asin(clamp(2 * (y + 0.5) / height - 1, -1, 1)) / radians,
  };
}

export function geographicDistanceKm(a, b) {
  for (const point of [a, b]) {
    if (!point || !Number.isFinite(point.longitude) || !Number.isFinite(point.latitude) ||
        Math.abs(point.latitude) > 90) throw new Error('Distance requires valid geographic coordinates.');
  }
  const dLat = (b.latitude - a.latitude) * radians, dLon = (b.longitude - a.longitude) * radians;
  const h = Math.sin(dLat / 2) ** 2 +
    Math.cos(a.latitude * radians) * Math.cos(b.latitude * radians) * Math.sin(dLon / 2) ** 2;
  return 2 * EARTH_RADIUS_KM * Math.asin(Math.sqrt(clamp(h, 0, 1)));
}

export function projectedContinentField(data) {
  const width = data.length, height = data[0]?.length;
  dimensions(width, height);
  if (data.some(column => column.length !== height)) throw new Error('Projected continents require a complete rectangular raster.');
  const field = Array(width * height).fill(null), queue = [];
  for (let y = 0; y < height; y++) {
    for (let x = 0; x < width; x++) {
      const type = data[x][y][2];
      if (type === -1) continue;
      if (typeof type !== 'string' || !type.startsWith('CONTINENT_')) throw new Error(`Invalid projected continent at ${x},${y}.`);
      field[y * width + x] = type; queue.push(y * width + x);
    }
  }
  if (!queue.length) throw new Error('Projected continent raster contains no authored land.');
  for (let cursor = 0; cursor < queue.length; cursor++) {
    const id = queue[cursor], x = id % width, y = Math.floor(id / width), east = x + (y & 1);
    for (const [col, row] of [[east, y + 1], [x + 1, y], [east, y - 1], [east - 1, y - 1], [x - 1, y], [east - 1, y + 1]]) {
      if (row < 0 || row >= height) continue;
      const next = row * width + wrap(col, width);
      if (field[next] !== null) continue;
      field[next] = field[id]; queue.push(next);
    }
  }
  return field;
}
