// Gameface never releases canvas fill/stroke resources. Reuse bounded SVG paths instead.
export class RetainedMapPaint {
  constructor(document, root) {
    this.document = document;
    this.root = root;
    root.anthroMapPaint = this;
    this.retained = true;
    this.slots = [];
    this.records = [];
    this.viewport = null;
    this.cursor = 0;
    this.fillStyle = '#000';
    this.strokeStyle = '#000';
    this.lineWidth = 1;
    this.lineCap = 'butt';
    this.beginPath();
  }
  resize(width, height) {
    this.width = width; this.height = height;
    this.root.setAttribute('viewBox', `0 0 ${width} ${height}`);
    this.root.setAttribute('preserveAspectRatio', 'none');
    this.clearRect(0, 0, width, height);
  }
  clearRect(x, y, width, height) {
    if (x !== 0 || y !== 0 || width !== this.width || height !== this.height) {
      throw new Error('Retained map paint requires a complete layer replacement');
    }
    this.cursor = 0;
    this.records = [];
  }
  setViewport(x, y, width, height) {
    if (![x, y, width, height].every(Number.isFinite) || width <= 0 || height <= 0) {
      throw new Error('Retained map paint requires a finite, positive viewport');
    }
    const previous = this.viewport;
    if (previous && previous.x === x && previous.y === y && previous.width === width && previous.height === height) return;
    this.viewport = { x, y, width, height };
    this.cursor = 0;
    for (const record of this.records) this.publish(record);
    this.commit();
  }
  beginPath() { this.parts = []; this.part = ''; this.bounds = null; this.commands = 0; }
  moveTo(x, y) {
    if (this.part) this.parts.push({ d: this.part, bounds: this.bounds, commands: this.commands });
    this.part = `M${x},${y}`;
    this.bounds = { x0: x, y0: y, x1: x, y1: y };
    this.commands = 1;
  }
  lineTo(x, y) {
    this.part += `L${x},${y}`; this.commands++;
    this.bounds.x0 = Math.min(this.bounds.x0, x); this.bounds.y0 = Math.min(this.bounds.y0, y);
    this.bounds.x1 = Math.max(this.bounds.x1, x); this.bounds.y1 = Math.max(this.bounds.y1, y);
  }
  closePath() { this.part += 'Z'; this.commands++; }
  fillRect(x, y, width, height) {
    this.beginPath();
    this.moveTo(x, y); this.lineTo(x + width, y);
    this.lineTo(x + width, y + height); this.lineTo(x, y + height);
    this.closePath(); this.fill();
  }
  fill() { this.paint(false); }
  stroke() { this.paint(true); }
  paint(stroke) {
    const parts = this.part ? [...this.parts, { d: this.part, bounds: this.bounds, commands: this.commands }] : this.parts;
    const record = { parts, attributes: { fill: stroke ? 'none' : this.fillStyle,
      stroke: stroke ? this.strokeStyle : 'none', 'stroke-width': String(this.lineWidth),
      'stroke-linecap': this.lineCap, 'fill-rule': 'evenodd' } };
    this.records.push(record);
    this.publish(record);
  }
  publish(record) {
    const { parts, attributes } = record, viewport = this.viewport;
    const padding = attributes.stroke === 'none' ? 0 : Number(attributes['stroke-width']) * 2;
    let batch = '', commands = 0;
    const publish = () => {
      if (!batch) return;
      let slot = this.slots[this.cursor++];
      if (!slot) {
        const path = this.document.createElementNS('http://www.w3.org/2000/svg', 'path');
        this.root.appendChild(path);
        slot = { path, attributes: {} };
        this.slots.push(slot);
      }
      for (const [name, value] of Object.entries({ ...attributes, d: batch })) if (slot.attributes[name] !== value) {
        slot.path.setAttribute(name, value); slot.attributes[name] = value;
      }
      slot.path.style.display = '';
      batch = ''; commands = 0;
    };
    for (const part of parts) {
      const { bounds, d, commands: count } = part;
      if (viewport && (bounds.x1 + padding < viewport.x || bounds.x0 - padding > viewport.x + viewport.width ||
          bounds.y1 + padding < viewport.y || bounds.y0 - padding > viewport.y + viewport.height)) continue;
      if (batch && (commands + count > 2048 || batch.length + d.length > 65536)) publish();
      batch += d; commands += count;
    }
    publish();
  }
  commit() {
    for (let i = this.cursor; i < this.slots.length; i++) this.slots[i].path.style.display = 'none';
  }
}
