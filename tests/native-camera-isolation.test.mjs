import { test } from 'node:test';
import assert from 'node:assert/strict';
import { readFile } from 'node:fs/promises';
import vm from 'node:vm';

const source = await readFile(new URL('../anthroprocenia/ui/map/anthroprocenia-playback.js', import.meta.url), 'utf8');
function slice(name) {
  const start = source.indexOf(`function ${name}(`);
  assert.ok(start >= 0, name);
  let depth = 0, end = source.indexOf('{', start);
  for (; end < source.length; end++) {
    if (source[end] === '{') depth++;
    else if (source[end] === '}' && --depth === 0) break;
  }
  return source.slice(start, end + 1);
}
function world() {
  let now = 1000, renders = 0;
  const nativeCalls = [], canceled = [], timers = [], warnings = [];
  const state = { focusPoint: { x: 12, y: 34 }, zoomLevel: 0.4 };
  const ctx = vm.createContext({
    Camera: {
      getState: () => state,
      zoom: (...args) => nativeCalls.push(['zoom', ...args]),
      lookAt: (...args) => nativeCalls.push(['lookAt', ...args]),
      lookAtPlot: (...args) => nativeCalls.push(['lookAtPlot', ...args]),
    },
    mapVisible: true, applyingFromGame: false, lastMapInputTs: 0, gameCamTimer: 0,
    hideTownLabels() {},
    camLast: { x: 0, y: 0, z: 1 }, camPollTimer: 0, leaderSceneShown: false,
    LeaderModelManager: { isLeaderShowing: false }, syncOverlayState() {},
    viewZoom: 28, viewAspectY: 1, mapPanX: 0, mapPanY: 0, mapPxW: 2500, mapPxH: 1500, mapX: 0, mapY: 0,
    MIN_VIEW_ZOOM: 0.01, maxViewZoom: () => 400000, popStopCameraTrip() {},
    measureArea: () => ({ x: 0, y: 0, w: 1920, h: 1080 }), applyMapView: () => renders++,
    Date: { now: () => now }, clearTimeout: id => canceled.push(id), setTimeout: fn => { timers.push(fn); return timers.length; },
    requestAnimationFrame: fn => { timers.push(fn); return timers.length; }, viewApplyQueued: false,
    startCaptureWatch() {}, startOverlayWatch() {}, startSelectionIndicator() {},
    stopSelectionIndicator() {}, stopCaptureWatch() {}, stopOverlayWatch() {}, closeGamepadControls() {},
    setInterval: fn => { timers.push(fn); return timers.length; }, clearInterval: id => canceled.push(id),
    console: { warn: message => warnings.push(message) }, TAG: '[test]',
  });
  vm.runInContext(['minViewZoom', 'camSnap', 'scheduleGameCameraSync', 'changeMapZoom', 'panMap', 'requestViewApply',
    'holdGameCamera', 'startCameraFollow', 'stopCameraFollow'].map(slice).join('\n'), ctx);
  return { ctx, state, nativeCalls, canceled, timers, warnings, renders: () => renders, advance: () => { now += 20; } };
}

  test('dotted hover outline uses the exact six screen-projected tile corners at every zoom and aspect', () => {
    const node = () => ({ attrs: {}, style: {}, classList: { add() {} },
      setAttribute(name, value) { this.attrs[name] = value; }, appendChild() {} });
    const ctx = vm.createContext({
      basePos: [{ x: 25, y: 30 }], hexW: 40, hexH: 48,
      mapX: 310, mapY: 240, mapPanX: 0, mapPanY: 0, mapPxW: 150, mapPxH: 120,
      viewZoom: 1, viewAspectY: 1, hoverSvg: null, hoverUnder: null, hoverDots: null,
      window: { innerWidth: 1920, innerHeight: 1080 },
      document: { createElementNS: node, body: { appendChild() {} } },
      hideHoverOutline: () => assert.fail('valid outline must remain visible'),
    });
    vm.runInContext(['hexVert', 'mapToScreen', 'sizeScreenSvg', 'updateHoverOutline'].map(slice).join('\n'), ctx);
    for (const [viewZoom, viewAspectY, mapPanX, mapPanY] of [[0.2, 0.6, -80, 60], [1, 1, 0, 0], [8, 1.5, 120, -40]]) {
      Object.assign(ctx, { viewZoom, viewAspectY, mapPanX, mapPanY });
      ctx.updateHoverOutline(0);
      const actual = ctx.hoverDots.attrs.points.split(' ').map(value => value.split(',').map(Number));
      for (let k = 0; k < 6; k++) {
        const [x, y] = ctx.hexVert(0, k), expected = ctx.mapToScreen(x, y);
        assert.deepEqual(actual[k], [expected.x, expected.y]);
      }
      assert.equal(ctx.hoverSvg.attrs.viewBox, '0 0 1920 1080');
      assert.equal(ctx.hoverSvg.style.transform, 'none');
      assert.equal(ctx.hoverDots.attrs['stroke-width'], '2');
    }
  });

  test('map tile clicks are consumed and translated once through native world selection, never hidden screen picking', () => {
    let now = 1000, hit = null, index = 37;
    const calls = [], body = {};
    const ctx = vm.createContext({
      lastMapPlotDispatch: { index: -1, time: -Infinity }, mapDrag: null, lastMapDragEnd: 0,
      cmdInputActive: () => false, townscapeActive: () => false, personClickActive: () => false,
      Date: { now: () => now }, frames: [], pos: 0,
      InputActionStatuses: { START: 1, FINISH: 2 }, Cursor: { position: { x: 120, y: 80 } },
      document: { body, documentElement: {}, elementFromPoint: () => hit || body },
      pointInRect: () => true, measureArea: () => ({}), overControlPanels: () => false,
      hexAt: () => index, GameplayMap: { getLocationFromIndex: () => ({ x: 7, y: 3 }) }, PlotCursor: {},
      InterfaceMode: { getCurrent: () => 'INTERFACEMODE_DEFAULT' },
      ViewManager: { isPlotSelectionAllowed: true, isWorldInputAllowed: true },
      FocusManager: { get: () => ({ isWorldFocused: () => true }) },
      WorldInput: { selectPlot: loc => calls.push(['select', loc.x, loc.y]),
        actionMouseRightButton: event => calls.push(['right', event.detail.status]) },
      err: error => calls.push(['error', error]),
    });
    vm.runInContext(['expansionWorldTarget', 'setExpansionCursor', 'dispatchMapPlotInput'].map(slice).join('\n'), ctx);
    const event = (name = 'mousebutton-left', status = 2) => ({
      detail: { name, status }, preventDefault() { this.prevented = true; },
      stopImmediatePropagation() { this.stopped = true; },
    });
    const start = event('mousebutton-left', 1);
    assert.equal(ctx.dispatchMapPlotInput(start), true);
    assert.ok(start.prevented && start.stopped);
    assert.deepEqual(calls, []);
    const finish = event();
    ctx.dispatchMapPlotInput(finish);
    assert.deepEqual(calls, [['select', 7, 3]]);
    assert.ok(finish.prevented && finish.stopped);
    const dom = { button: 0, clientX: 120, clientY: 80, preventDefault() {}, stopImmediatePropagation() {} };
    ctx.dispatchMapPlotInput(dom);
    assert.equal(calls.length, 1, 'paired DOM release cannot duplicate native engine click');
    now += 20; ctx.dispatchMapPlotInput(event());
    assert.equal(calls.length, 2, 'a second click is not suppressed with its paired DOM event');
    hit = {}; assert.equal(ctx.dispatchMapPlotInput(event()), false);
    hit = null; ctx.ViewManager.isPlotSelectionAllowed = false; now += 300;
    ctx.dispatchMapPlotInput(event());
    assert.equal(calls.length, 2, 'native modal selection guard is respected');
    ctx.mapDrag = { moved: true };
    ctx.dispatchMapPlotInput(event());
    assert.equal(calls.length, 2, 'drag release cannot select a hidden tile');
    ctx.mapDrag = null;
    ctx.dispatchMapPlotInput(event('mousebutton-right'));
    assert.deepEqual(calls.at(-1), ['right', 2]);
  });
test('tile picking and both arrow update paths agree with retained SVG projection after pan, zoom and aspect changes', () => {
  const points = Array.from({ length: 35 }, (_, i) => {
    const r = Math.floor(i / 7), c = i % 7;
    return { x: c * 20 + (r & 1) * 10, y: (4 - r) * 18 };
  });
  let placed;
  const context = vm.createContext({
    mapVisible: true, basePos: points, idxByCR: points.map((_, i) => i), layoutW: 7, layoutCols: 7,
    maxRow: 4, hexW: 20, hexH: 24, rowStep: 18, colShift: 0,
    mapPxW: 150, mapPxH: 96, mapX: 310, mapY: 240, mapPanX: 0, mapPanY: 0,
    viewZoom: 1, viewAspectY: 1,
    bgLayer: { el: { getBoundingClientRect() { assert.fail('SVG viewport bounds are not world bounds'); } } },
    measureArea: () => ({ x: 0, y: 0, w: 1920, h: 1080 }),
    arrowControlRects: () => [], indicatorPointAvailable: () => true,
    placeArrowAbove: (_arrow, x, y, height) => { placed = { x, y, height }; },
    hideTileArrow: () => assert.fail('visible tile arrow must not disappear'),
    err: error => assert.fail(error),
  });
  vm.runInContext(['mapToScreen', 'screenToMap', 'hexAt', 'updateTileArrow', 'followArrowAbove'].map(slice).join('\n'), context);
  for (const [zoom, aspect, panX, panY] of [[1, 1, 0, 0], [2.25, 0.65, 123, -70], [0.2, 1.8, -90, 110]]) {
    Object.assign(context, { viewZoom: zoom, viewAspectY: aspect, mapPanX: panX, mapPanY: panY });
    for (const [index, p] of points.entries()) {
      const x = 310 + panX + 75 + (p.x + 10 - 75) * zoom;
      const y = 240 + panY + 48 + (p.y + 12 - 48) * zoom * aspect;
      assert.equal(context.hexAt(x, y), index, `zoom ${zoom}, tile ${index}`);
      const arrow = {};
      context.updateTileArrow(arrow, index);
      assert.ok(Math.abs(placed.x - x) < 1e-8 && Math.abs(placed.y - y) < 1e-8);
      assert.ok(Math.abs(placed.height - 12 * zoom * aspect) < 1e-8);
      context.followArrowAbove(arrow);
      assert.ok(Math.abs(placed.x - x) < 1e-8 && Math.abs(placed.y - y) < 1e-8, 'no jump on the slower full update');
    }
    const outside = context.mapToScreen(-30, -30);
    assert.equal(context.hexAt(outside.x, outside.y), -1);
  }
});

function inputWorld() {
  let hovered, draws = 0, selections = 0, boxes = 0;
  const body = {};
  const context = vm.createContext({
    document: { body, documentElement: {}, elementFromPoint: () => hovered || body },
    pointInRect: (x, y, a) => x >= a.x && x <= a.x + a.w && y >= a.y && y <= a.y + a.h,
    measureArea: () => ({ x: 0, y: 0, w: 500, h: 500 }), overControlPanels: () => false,
    camInput: { keys: new Set(['ArrowLeft']), mx: 100, my: 100, mouseIn: true, wheel: 1,
      stick: { x: 1, y: -1 }, trigger: 1, pinchDelta: 0.2, running: true },
    touchState: { mode: 2 }, mapVisible: true, mapDrag: null, mapPanX: 0, mapPanY: 0,
    LeaderModelManager: { isLeaderShowing: false }, settlementExpansionActive: () => false,
    lastMapDragEnd: 0, cmdHideBox() {}, stopHeldView() {}, requestViewApply: () => draws++,
    cmdInputActive: () => false, cmdSelectBox: () => boxes++, cmdConsumeInput() {},
    mapPlotSelectionActive: () => false, selectMapCity: () => selections++,
    readGamepadCamera: () => assert.fail('blocked UI must not poll or apply camera input'),
    kickCamLoop() {}, err: error => assert.fail(error),
  });
  vm.runInContext(['expansionWorldTarget', 'mapCameraPointerBlocked', 'cancelMapDrag', 'cancelMapCameraInput',
    'onCamMouseMove', 'onCamMouseLeave', 'onMapDragMove', 'onMapDragEnd', 'onCamWheel', 'camLoopStep',
    'touchBlocked', 'onTouchMove'].map(slice).join('\n'), context);
  return { context, hover: target => { hovered = target; }, draws: () => draws, selections: () => selections, boxes: () => boxes };
}

test('hovered native UI stops queued wheel, keyboard, controller and touch camera input, but passthrough map surfaces do not block', () => {
  const { context: ctx, hover, draws } = inputWorld();
  assert.equal(ctx.mapCameraPointerBlocked(100, 100), false);
  hover({ hasAttribute: name => name === 'data-pointer-passthrough' });
  assert.equal(ctx.mapCameraPointerBlocked(100, 100), false);
  hover({ tagName: 'FXS-BUTTON' });
  ctx.mapDrag = { x: 10, y: 10 };
  ctx.camLoopStep();
  assert.equal(ctx.camInput.running, false);
  assert.equal(ctx.camInput.keys.size, 0);
  assert.equal(ctx.camInput.wheel, 0);
  assert.equal(ctx.camInput.stick.x, 0);
  assert.equal(ctx.camInput.trigger, 0);
  assert.equal(ctx.mapDrag, null);
  assert.equal(ctx.touchState.mode, 0);
  ctx.onCamWheel({ clientX: 100, clientY: 100, deltaY: 30, preventDefault: () => assert.fail('UI keeps its own wheel') });
  ctx.touchState.mode = 1;
  ctx.onTouchMove({ touches: [{ clientX: 100, clientY: 100 }], preventDefault: () => assert.fail('UI keeps its own touch') });
  assert.equal(ctx.touchState.mode, 0);
  assert.equal(ctx.touchState.blocked, true);
  assert.equal(draws(), 0);
});

test('lost releases, UI crossings and leaving the window cancel drags without moving or selecting behind controls', () => {
  const { context: ctx, hover, draws, selections } = inputWorld();
  const drag = middle => ({ x: 10, y: 10, startX: 10, startY: 10, middle });
  for (const middle of [false, true]) {
    ctx.mapDrag = drag(middle);
    ctx.onMapDragMove({ clientX: 12, clientY: 13, buttons: middle ? 4 : 1 });
    assert.equal(ctx.mapPanX, middle ? 4 : 2);
    ctx.onMapDragMove({ clientX: 300, clientY: 300, buttons: 0 });
    assert.equal(ctx.mapDrag, null);
    ctx.onMapDragMove({ clientX: 400, clientY: 400, buttons: 0 });
  }
  assert.equal(draws(), 2);
  hover({});
  ctx.mapDrag = drag(false);
  ctx.onCamMouseMove({ clientX: 200, clientY: 200, buttons: 1 });
  assert.equal(ctx.mapDrag, null);
  hover(null);
  ctx.mapDrag = drag(false);
  ctx.onCamMouseLeave();
  ctx.onMapDragEnd({ button: 0, clientX: 10, clientY: 10 });
  assert.equal(ctx.mapDrag, null);
  assert.equal(ctx.camInput.mouseIn, false);
  assert.equal(selections(), 0);
});

test('selection-box completion clears drag state before consuming the release, and unrelated mouse releases do not end a middle drag', () => {
  const { context: ctx, boxes } = inputWorld();
  ctx.mapDrag = { box: true, moved: true, startX: 10, startY: 10 };
  ctx.onMapDragEnd({ button: 0, clientX: 30, clientY: 30 });
  assert.equal(boxes(), 1);
  assert.equal(ctx.mapDrag, null);
  ctx.mapDrag = { middle: true, moved: true };
  ctx.onMapDragEnd({ button: 0 });
  assert.ok(ctx.mapDrag);
  ctx.onMapDragEnd({ button: 1 });
  assert.equal(ctx.mapDrag, null);
});

test('retained map layers restore their full viewBox before minimap scaling after a fullscreen zoom', () => {
  const attributes = {};
  const host = { getBoundingClientRect: () => ({ width: 256, height: 128 }), appendChild() {} };
  const el = { parentNode: host, style: {}, setAttribute: (name, value) => { attributes[name] = value; } };
  const context = vm.createContext({
    miniMapHost: host, mapPxW: 1280, mapPxH: 1280, miniMapScale: 0,
    mapVisible: false, mapX: 70, mapY: 40, miniMapVisible: false, curFrame: null,
    LAYERS: [{ el, ctx: { retained: true } }], miniMapLayers: () => [el],
    naturalDetailActive: () => false, naturalDecorActive: () => false,
    syncNaturalVisibility: () => true, updateMiniMapViewport() {},
  });
  vm.runInContext(['syncMapSvgViewport', 'applyMiniMapView'].map(slice).join('\n'), context);
  attributes.viewBox = '400 300 10 5';
  context.applyMiniMapView();
  assert.equal(attributes.viewBox, '0 0 1280 1280');
  assert.equal(el.style.width, '1280px');
  assert.equal(el.style.transform, 'scale(0.2)');
  assert.equal(el.style.top, '-64px');
});

test('diplomacy skips expensive map synchronization until the leader closing transition has settled', () => {
  let now = 1000, updates = 0, refreshes = 0;
  const classes = new Set();
  const context = vm.createContext({
    document: { body: { classList: {
      contains: key => classes.has(key),
      toggle(key, on) { if (on) classes.add(key); else classes.delete(key); },
    } } },
    mapVisible: true, leaderSceneShown: false, overlayShown: false,
    diplomacyTransition: {}, LeaderModelManager: { isLeaderShowing: true },
    Date: { now: () => now }, mapDrag: {}, touchState: { mode: 1 }, gameCamTimer: 0,
    camInput: { keys: new Set(), wheel: 0, stick: { x: 0, y: 0 }, trigger: 0 },
    routeDom: { el: {} }, popState: {}, els: {},
    syncNativePlotTooltip() {}, syncMapEvents() {}, showDiplomacyLoading() {}, stopHeldView() {}, clearHover() {},
    kickCamLoop() {}, closeGamepadControls() {}, syncHistoryFocus() {}, hideRegionHover() {},
    gameOverlayActive: () => false, scheduleTownRefresh: () => refreshes++,
    syncExpansionOverlay: () => updates++, syncRouteWidths: () => updates++,
    syncPopulationUi: () => updates++, syncRegionsUi: () => updates++,
    syncMapScale: () => updates++, syncUnitHighlights: () => updates++,
    syncMapLoadingStatus: () => updates++, syncWorldTimeline: () => updates++,
    err: error => assert.fail(error),
  });
  vm.runInContext(slice('syncOverlayState'), context);
  context.syncOverlayState();
  assert.equal(updates, 0);
  context.LeaderModelManager.isLeaderShowing = false;
  context.LeaderModelManager.isClosing = true;
  context.syncOverlayState();
  assert.equal(updates, 0);
  context.LeaderModelManager.isClosing = false;
  now = 1249; context.syncOverlayState();
  assert.equal(updates, 0);
  now = 1250; context.syncOverlayState();
  assert.equal(updates, 8);
  assert.equal(refreshes, 1);
  assert.equal(context.diplomacyTransition.resumeAt, 0);
});

test('rapid camera input defers turn capture and pending detail drawing, then catches up once without moving historical playback', () => {
  const { ctx, canceled } = world();
  let now = 1000, pending, captures = 0, details = 0, available = 6;
  const drawn = [];
  Object.assign(ctx, {
    Date: { now: () => now }, building: false, manifest: {}, cellByIndex: [0], frames: [0, 1, 2, 3, 4], pos: 4,
    builtFrameCount: 5, recordedFrameCount: () => available, curFrame: new Map(), scatterJob: null,
    viewDetailTimer: 0, decorRefreshTimer: 2, scatterContinueTimer: 0, townRender: { timer: 0 }, townInterturn: { timer: 0 },
    refresh() { captures++; ctx.frames = Array.from({ length: available }, (_, i) => i); },
    frameFor: pos => pos, drawMap(frame) { ctx.cancelPendingMapDraws(); drawn.push(frame); },
    updateControls() {}, redraw: () => details++,
    setTimeout: fn => { pending = fn; return 1; }, err: message => { throw new Error(message); },
  });
  vm.runInContext(['syncToLatestCapture', 'scheduleViewDetailRedraw', 'cancelPendingMapDraws'].map(slice).join('\n'), ctx);
  ctx.scheduleGameCameraSync(); ctx.scheduleViewDetailRedraw();
  for (now = 1020; now < 1500; now += 20) {
    ctx.scheduleGameCameraSync(); ctx.syncToLatestCapture(); pending();
  }
  assert.equal(captures, 0); assert.equal(details, 0);
  ctx.scatterJob = { frame: 'old-turn' };
  now = 1730; ctx.syncToLatestCapture();
  assert.equal(captures, 1); assert.equal(details, 0); assert.deepEqual(drawn, [5]);
  assert.equal(ctx.viewDetailTimer, 0); assert.equal(ctx.decorRefreshTimer, 0); assert.equal(ctx.scatterJob, null);
  assert.ok(canceled.includes(1) && canceled.includes(2), 'superseded renderer jobs are actually canceled');
  ctx.scheduleViewDetailRedraw(); pending(); assert.equal(details, 1, 'a standalone detail redraw resumes once navigation is quiet');
  ctx.syncToLatestCapture(); assert.equal(captures, 1, 'one catch-up, not a replay of every deferred redraw');
  ctx.pos = 1; available = 7; now = 1800; ctx.scheduleGameCameraSync(); ctx.syncToLatestCapture();
  now = 2050; ctx.syncToLatestCapture();
  assert.equal(ctx.pos, 1); assert.deepEqual(drawn, [5, 1], 'historical viewing stays on its selected turn');
});

for (const first of ['turn', 'detail', 'capture']) test(`zooming out across turn activation coalesces ${first}-first rendering and cancels superseded jobs`, () => {
  let now = 1000, sequence = 0, available = 5, captures = 0;
  const timers = new Map(), drawn = [];
  const ctx = vm.createContext({
    Date: { now: () => now },
    setTimeout(fn, delay) { const id = ++sequence; timers.set(id, { fn, at: now + delay }); return id; },
    clearTimeout(id) { timers.delete(id); },
    mapVisible: true, miniMapVisible: false, lastMapInputTs: now, viewZoom: 100,
    townInterturn: { active: true, timer: 0 }, townRender: { timer: 0 },
    viewDetailTimer: 0, decorRefreshTimer: 0, scatterContinueTimer: 0, scatterJob: null,
    building: false, manifest: {}, cellByIndex: [0], basePos: [{}],
    frames: [0, 1, 2, 3, 4], pos: 4, builtFrameCount: 5, recordedFrameCount: () => available,
    refresh() { captures++; ctx.frames = Array.from({ length: available }, (_, i) => i); },
    frameFor: pos => pos, curFrame: 4, updateControls() {},
    bgLayer: { ctx: {} }, stateLayer: { ctx: {} }, unitDom: { el: {} }, HB: { draws: 0 },
    fogMode: false, showWonders: false, columnShiftCanvasStale: false,
    ensureBackground() {}, drawFogLayer() {}, drawStateLayer(frame) { drawn.push(frame); },
    syncLayerDisplays() {}, drawDotLayer() {}, drawRiverLayer() {}, drawMapDetails() {},
    drawUnitLayer() {}, drawTradeRouteLayer() {}, drawRouteLayer() {}, drawGeographyLayers() {},
    drawCountryLabelLayer() {}, drawSettlementLabelLayer() {}, err: message => assert.fail(message),
    columnShiftOverlayStale: new Set(), riverDom: {}, tradeRouteDom: {}, routeDom: {}, regionBorderDom: {},
    regionLabelDom: {}, geographicLabelDom: {}, countryDom: {}, civIconDom: {}, settlementDom: {},
  });
  vm.runInContext(['setTownInterturn', 'scheduleViewDetailRedraw', 'syncToLatestCapture', 'cancelPendingMapDraws',
    'commitColumnShiftOverlays', 'drawMap', 'redraw']
    .map(slice).join('\n'), ctx);
  const advance = ms => {
    now += ms;
    for (const [id, task] of [...timers]) {
      if (timers.has(id) && task.at <= now) { timers.delete(id); task.fn(); }
    }
  };
  ctx.setTownInterturn(false);
  for (let i = 0; i < 10; i++) {
    ctx.viewZoom *= 0.6; ctx.lastMapInputTs = now;
    available++;
    ctx.scheduleViewDetailRedraw(); ctx.syncToLatestCapture();
    advance(20);
    assert.equal(ctx.HB.draws, 0, 'turn activation must not bypass the navigation delay');
  }
  for (const key of ['decorRefreshTimer', 'scatterContinueTimer']) {
    ctx[key] = ctx.setTimeout(() => assert.fail('superseded marker job ran'), 500);
  }
  ctx.townRender.timer = ctx.setTimeout(() => assert.fail('superseded town job ran'), 500);
  ctx.scatterJob = { frame: 'old turn' };
  advance(229);
  assert.equal(ctx.HB.draws, 0, 'wait the full 250 ms since the last zoom input');
  now++;
  if (first === 'capture') ctx.syncToLatestCapture();
  else {
    const timer = first === 'turn' ? ctx.townInterturn.timer : ctx.viewDetailTimer;
    const task = timers.get(timer);
    timers.delete(timer); task.fn();
  }
  advance(150);
  assert.deepEqual(drawn, [available - 1], 'turn resume and detail refresh share one current-frame render');
  assert.equal(captures, 1);
  assert.equal(ctx.pos, available - 1);
  assert.equal(ctx.scatterJob, null);
  assert.equal(timers.size, 0, 'no stale full-map, marker or town callbacks survive the commit');
  advance(1000);
  assert.equal(ctx.HB.draws, 1);

  ctx.setTownInterturn(true);
  ctx.lastMapInputTs = now;
  ctx.setTownInterturn(false);
  ctx.setTownInterturn(true);
  advance(1000);
  assert.equal(ctx.HB.draws, 1, 'a superseded turn-resume callback cannot draw during the next interturn');
  ctx.mapVisible = false; ctx.setTownInterturn(false); advance(1000);
  assert.equal(ctx.HB.draws, 1, 'closing the map does not restart rendering');
});

test('a failed capture refresh is reported without redrawing an obsolete frame', () => {
  const { ctx } = world(), errors = [];
  let pending;
  Object.assign(ctx, {
    building: false, manifest: {}, cellByIndex: [0], builtFrameCount: 1, recordedFrameCount: () => 2,
    frames: [0], pos: 0, curFrame: new Map(), viewDetailTimer: 0, scatterJob: null,
    refresh() { throw new Error('capture unavailable'); },
    setTimeout: fn => { pending = fn; return 1; }, err: message => errors.push(message),
    redraw: () => assert.fail('must not paint the old frame after a failed capture refresh'),
  });
  vm.runInContext(['syncToLatestCapture', 'scheduleViewDetailRedraw'].map(slice).join('\n'), ctx);
  ctx.scheduleViewDetailRedraw(); pending();
  assert.deepEqual(errors, ['capture watch: Error: capture unavailable']);
  assert.equal(ctx.builtFrameCount, 1, 'the capture watcher can retry the failed refresh');
});

test('repeated whole-map zoom-out, zoom-in and pan never send native zoom or camera movement requests', () => {
  const { ctx, nativeCalls, timers, renders, advance } = world();
  const initial = ctx.viewZoom;
  for (let i = 0; i < 80; i++) { ctx.changeMapZoom(0.8); advance(); }
  assert.equal(ctx.viewZoom, 1080 / 1500);
  for (let i = 0; i < 80; i++) { ctx.changeMapZoom(1.25); ctx.panMap(20, -10); advance(); }
  assert.ok(ctx.viewZoom > initial, '2D zoom range remains independent of the native camera');
  assert.ok(ctx.mapPanX !== 0 && ctx.mapPanY !== 0);
  assert.equal(renders(), 240);
  assert.ok(ctx.lastMapInputTs > 1000, 'deferred natural drawing still receives navigation timestamps');
  assert.deepEqual(nativeCalls, []);
  assert.equal(timers.length, 0, 'there is no delayed native camera sync to run after input settles');
});

test('maximum zoom-out fits map height exactly after aspect and viewport changes without limiting close-up zoom', () => {
  const { ctx } = world();
  Object.assign(ctx, { layoutCols: 0, basePos: null });
  vm.runInContext(['clampMapPan', 'mapToScreen'].map(slice).join('\n'), ctx);
  for (const [height, aspect, top] of [[1080, 1, 0], [640, 0.6, 48], [1440, 1.4, 25]]) {
    ctx.measureArea = () => ({ x: 10, y: top, w: 1600, h: height });
    Object.assign(ctx, { viewAspectY: aspect, viewZoom: 0.001, mapPanY: -100000 });
    ctx.clampMapPan();
    assert.equal(ctx.viewZoom, height / (ctx.mapPxH * aspect));
    assert.ok(Math.abs(ctx.mapToScreen(0, 0).y - top) < 1e-8);
    assert.ok(Math.abs(ctx.mapToScreen(0, ctx.mapPxH).y - top - height) < 1e-8);
    const close = ctx.viewZoom * 50;
    ctx.viewZoom = close; ctx.mapPanY = 100000; ctx.clampMapPan();
    assert.equal(ctx.viewZoom, close);
    assert.ok(ctx.mapToScreen(0, 0).y <= top + 1e-8);
    assert.ok(ctx.mapToScreen(0, ctx.mapPxH).y >= top + height - 1e-8);
  }
});

test('coalesced map navigation cancels pending legacy sync and does not recreate a hidden native request', () => {
  const { ctx, nativeCalls, timers, canceled, renders } = world();
  ctx.gameCamTimer = 73;
  for (let i = 0; i < 100; i++) ctx.requestViewApply();
  assert.deepEqual(canceled, [73]);
  assert.equal(ctx.gameCamTimer, 0);
  assert.equal(timers.length, 1, 'only a 2D redraw remains queued');
  timers.shift()();
  assert.equal(renders(), 1);
  assert.deepEqual(nativeCalls, []);
  ctx.applyingFromGame = true;
  const stamp = ctx.lastMapInputTs;
  ctx.scheduleGameCameraSync();
  assert.equal(ctx.lastMapInputTs, stamp, 'opening alignment does not masquerade as player navigation');
});

test('camera watch observes native placement/selection changes without snapping back or imposing map zoom', () => {
  const { ctx, state, nativeCalls } = world();
  for (let i = 0; i < 100; i++) {
    state.focusPoint.x += 1; state.focusPoint.y -= 2; state.zoomLevel = i / 100;
    ctx.holdGameCamera();
    assert.equal(ctx.camLast.x, state.focusPoint.x);
    assert.equal(ctx.camLast.y, state.focusPoint.y);
    assert.equal(ctx.camLast.z, state.zoomLevel);
  }
  assert.deepEqual(nativeCalls, [], 'native placement camera remains under native control');
});

test('open/close watch lifecycle remains bounded and reports the isolated native-camera behavior', () => {
  const { ctx, nativeCalls, warnings, timers } = world();
  ctx.startCameraFollow(); ctx.startCameraFollow();
  assert.equal(warnings.length, 1);
  assert.match(warnings[0], /v45.*isolated from native 3D camera/);
  assert.equal(timers.length, 1);
  ctx.stopCameraFollow();
  assert.equal(ctx.camPollTimer, 0);
  assert.equal(ctx.camLast, null);
  assert.deepEqual(nativeCalls, [], 'closing does not teleport the native camera to the 2D view');
});
