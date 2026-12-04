// Gameface never releases canvas fill/stroke resources. Reuse bounded SVG paths instead.
export class RetainedMapPaint {
  constructor(document, root) {
    this.document = document;
    this.root = root;
    this.retained = true;
    this.slots = [];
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
  }
  beginPath() { this.parts = []; this.part = ''; }
  moveTo(x, y) {
    if (this.part) this.parts.push(this.part);
    this.part = `M${x},${y}`;
  }
  lineTo(x, y) { this.part += `L${x},${y}`; }
  closePath() { this.part += 'Z'; }
  fillRect(x, y, width, height) {
    this.beginPath();
    this.moveTo(x, y); this.lineTo(x + width, y);
    this.lineTo(x + width, y + height); this.lineTo(x, y + height);
    this.closePath(); this.fill();
  }
  fill() { this.paint(false); }
  stroke() { this.paint(true); }
  paint(stroke) {
    const parts = this.part ? [...this.parts, this.part] : this.parts;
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
      const attributes = { d: batch, fill: stroke ? 'none' : this.fillStyle,
        stroke: stroke ? this.strokeStyle : 'none', 'stroke-width': String(this.lineWidth),
        'stroke-linecap': this.lineCap, 'fill-rule': 'evenodd' };
      for (const [name, value] of Object.entries(attributes)) if (slot.attributes[name] !== value) {
        slot.path.setAttribute(name, value); slot.attributes[name] = value;
      }
      slot.path.style.display = '';
      batch = ''; commands = 0;
    };
    for (const part of parts) {
      const count = (part.match(/[MLZ]/g) || []).length;
      if (batch && (commands + count > 2048 || batch.length + part.length > 65536)) publish();
      batch += part; commands += count;
    }
    publish();
  }
  commit() {
    for (let i = this.cursor; i < this.slots.length; i++) this.slots[i].path.style.display = 'none';
  }
}
