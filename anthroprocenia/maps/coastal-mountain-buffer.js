export function coastalMountainPlots(width, height, isMountain, isWater) {
  if (!Number.isInteger(width) || width < 1 || !Number.isInteger(height) || height < 1) {
    throw new Error('[ANTHROPROCENIA] Coastal mountain buffering requires valid map dimensions.');
  }
  const plots = [];
  for (let y = 0; y < height; y++) for (let x = 0; x < width; x++) {
    if (!isMountain(x, y)) continue;
    const east = x + (y & 1);
    const neighbors = [[east, y + 1], [x + 1, y], [east, y - 1],
      [east - 1, y - 1], [x - 1, y], [east - 1, y + 1]];
    if (neighbors.some(([col, row]) => row >= 0 && row < height && isWater((col + width) % width, row))) {
      plots.push(y * width + x);
    }
  }
  return plots;
}
