// MediaDeck LAN 内 Web ビューアの表示画面での指の操作（スワイプ・拡大・タップ）

/** 操作を始めたとみなす移動量（px）。これより小さい動きはタップとして扱う */
const DRAG_THRESHOLD = 8;
/** 前後の項目へ移る横方向の移動量の、画面の幅に対する割合 */
const SWIPE_RATIO = 0.25;
/** 速く払った場合に、移動量が少なくても前後の項目へ移る速さ（px / ミリ秒） */
const SWIPE_VELOCITY = 0.4;
/** ダブルタップとみなす間隔（ミリ秒） */
const DOUBLE_TAP_DELAY = 280;
/** ダブルタップとみなす 2 回のタップの距離（px） */
const DOUBLE_TAP_DISTANCE = 40;
/** ダブルタップで拡大する倍率 */
const DOUBLE_TAP_SCALE = 2.5;
/** 拡大できる倍率の上限 */
const MAX_SCALE = 8;
/** 端の項目でそれ以上動かないことを示すため、指の動きを弱める割合 */
const EDGE_RESISTANCE = 0.3;

/**
 * 値を範囲内に収める。
 * @param {number} value 値
 * @param {number} min 下限
 * @param {number} max 上限
 * @returns {number} 範囲内に収めた値
 */
function clamp(value, min, max) {
  return Math.min(Math.max(value, min), max);
}

/**
 * 表示画面でのスワイプ・ピンチ・ダブルタップ・タップを扱う。
 * @param {HTMLElement} surface 操作を受け付ける要素
 * @param {object} options 操作に応じて呼び出す関数
 * @param {() => HTMLImageElement|null} options.getImage 拡大できる画像を返す。拡大できない項目の場合は null
 * @param {(delta: number) => boolean} options.canSwipe 前（-1）または次（1）の項目があるかどうかを返す
 * @param {() => void} options.onStart 指を置いたときに呼び出す
 * @param {(offset: number) => void} options.onDrag 横に動かしている間、動かした量（px）を渡す
 * @param {(delta: number) => void} options.onSwipe 前後の項目へ移る操作で指を離したときに呼び出す。移らない場合は 0 を渡す
 * @param {(point: {x: number, y: number}) => void} options.onTap 1 回だけタップしたときに、画面上の位置を渡して呼び出す
 * @param {(point: {x: number, y: number}) => boolean} [options.isInstantTap] ダブルタップを待たずに、すぐ 1 回のタップとして扱う位置かどうかを返す
 * @returns {{reset: () => void, isActive: () => boolean}} 拡大を解除する関数と、指で触れているか拡大している間は true を返す関数
 */
export function setupGestures(surface, options) {
  /** 触れている指。キーはポインターの ID */
  const pointers = new Map();
  /** 拡大の状態。x / y は画像の中心のずれ（px） */
  const zoom = { image: null, scale: 1, x: 0, y: 0 };
  /** 操作の種類（なし / 'swipe' / 'pan' / 'pinch' / 'ignore'） */
  let mode = null;
  let start = null;
  let last = null;
  let velocity = 0;
  let pinch = null;
  let lastTap = null;
  let tapTimer = 0;

  /** 拡大の状態を画像に反映する。画像の端が画面の内側へ入らないように位置を直す。 */
  function applyZoom() {
    const { image } = zoom;
    if (!image) {
      return;
    }
    const width = surface.clientWidth;
    const height = surface.clientHeight;
    // 画像が画面に収まる倍率。画面より小さい画像は拡大せずに表示している
    const fit = Math.min(width / (image.naturalWidth || width), height / (image.naturalHeight || height), 1);
    const maxX = Math.max(0, ((image.naturalWidth || width) * fit * zoom.scale - width) / 2);
    const maxY = Math.max(0, ((image.naturalHeight || height) * fit * zoom.scale - height) / 2);
    zoom.x = clamp(zoom.x, -maxX, maxX);
    zoom.y = clamp(zoom.y, -maxY, maxY);
    image.style.transform = zoom.scale > 1 ? `translate(${zoom.x}px, ${zoom.y}px) scale(${zoom.scale})` : '';
  }

  /** 拡大を解除する。 */
  function reset() {
    if (zoom.image) {
      zoom.image.style.transform = '';
      zoom.image.classList.remove('zooming');
    }
    Object.assign(zoom, { image: null, scale: 1, x: 0, y: 0 });
    clearTimeout(tapTimer);
    lastTap = null;
  }

  /**
   * 画面上の位置を動かさずに倍率を変える。
   * @param {number} scale 倍率
   * @param {{x: number, y: number}} point 動かさない位置（画面の座標）
   */
  function zoomAt(scale, point) {
    const rect = surface.getBoundingClientRect();
    const px = point.x - rect.left - rect.width / 2;
    const py = point.y - rect.top - rect.height / 2;
    const next = clamp(scale, 1, MAX_SCALE);
    const ratio = next / zoom.scale;
    zoom.x = px - (px - zoom.x) * ratio;
    zoom.y = py - (py - zoom.y) * ratio;
    zoom.scale = next;
    applyZoom();
  }

  /** 表示中の画像を拡大の対象にする。 */
  function selectImage() {
    const image = options.getImage();
    if (image !== zoom.image) {
      reset();
      zoom.image = image;
    }
  }

  /** @returns {{x: number, y: number, distance: number}} 2 本の指の中心と間隔 */
  function measurePinch() {
    const [a, b] = [...pointers.values()];
    return { x: (a.x + b.x) / 2, y: (a.y + b.y) / 2, distance: Math.max(1, Math.hypot(a.x - b.x, a.y - b.y)) };
  }

  /**
   * タップを処理する。画像の上では、ダブルタップでないことを確かめてから 1 回のタップとして扱う。
   * @param {{x: number, y: number}} point 位置
   * @param {number} time 時刻（ミリ秒）
   */
  function onTap(point, time) {
    if (!zoom.image || (zoom.scale === 1 && options.isInstantTap?.(point))) {
      options.onTap(point);
      return;
    }
    if (lastTap && time - lastTap.time < DOUBLE_TAP_DELAY && Math.hypot(point.x - lastTap.x, point.y - lastTap.y) < DOUBLE_TAP_DISTANCE) {
      clearTimeout(tapTimer);
      lastTap = null;
      zoom.image.classList.remove('zooming');
      zoomAt(zoom.scale > 1 ? 1 : DOUBLE_TAP_SCALE, point);
      return;
    }
    lastTap = { ...point, time };
    tapTimer = setTimeout(() => {
      lastTap = null;
      options.onTap(point);
    }, DOUBLE_TAP_DELAY);
  }

  surface.addEventListener('pointerdown', (event) => {
    // 動画の操作や、リンク・ボタンのタップは妨げない
    if (event.button !== 0 || event.target.closest('video, a, button, input, select')) {
      return;
    }
    if (pointers.size === 0) {
      options.onStart();
      selectImage();
      mode = null;
      velocity = 0;
      start = { x: event.clientX, y: event.clientY };
      last = { ...start, time: event.timeStamp };
    }
    pointers.set(event.pointerId, { x: event.clientX, y: event.clientY });
    if (pointers.size === 2) {
      if (mode === 'swipe') {
        options.onSwipe(0);
      }
      mode = zoom.image ? 'pinch' : 'ignore';
      zoom.image?.classList.add('zooming');
      pinch = measurePinch();
    } else if (pointers.size > 2) {
      mode = 'ignore';
    }
  });

  surface.addEventListener('pointermove', (event) => {
    const pointer = pointers.get(event.pointerId);
    if (!pointer) {
      return;
    }
    pointer.x = event.clientX;
    pointer.y = event.clientY;

    if (mode === 'pinch') {
      const next = measurePinch();
      zoom.x += next.x - pinch.x;
      zoom.y += next.y - pinch.y;
      zoomAt((zoom.scale * next.distance) / pinch.distance, next);
      pinch = next;
      return;
    }

    const dx = event.clientX - start.x;
    const dy = event.clientY - start.y;
    if (mode === null && Math.hypot(dx, dy) >= DRAG_THRESHOLD) {
      surface.setPointerCapture(event.pointerId);
      if (zoom.scale > 1) {
        mode = 'pan';
        zoom.image.classList.add('zooming');
      } else {
        mode = Math.abs(dx) > Math.abs(dy) ? 'swipe' : 'ignore';
      }
    }
    if (mode === 'pan') {
      zoom.x += event.clientX - last.x;
      zoom.y += event.clientY - last.y;
      applyZoom();
    } else if (mode === 'swipe') {
      options.onDrag(options.canSwipe(dx < 0 ? 1 : -1) ? dx : dx * EDGE_RESISTANCE);
    }
    const elapsed = event.timeStamp - last.time;
    if (elapsed > 0) {
      velocity = (event.clientX - last.x) / elapsed;
    }
    last = { x: event.clientX, y: event.clientY, time: event.timeStamp };
  });

  /**
   * 指を離したとき、または操作がブラウザーに取り消されたときの処理。
   * @param {PointerEvent} event イベント
   * @param {boolean} cancelled 取り消された場合は true
   */
  function onEnd(event, cancelled) {
    if (!pointers.delete(event.pointerId)) {
      return;
    }
    if (pointers.size > 0) {
      // ピンチの後に 1 本だけ残った指は、離すまで画像の移動に使う
      const [rest] = pointers.values();
      last = { ...rest, time: event.timeStamp };
      mode = mode === 'pinch' && zoom.scale > 1 ? 'pan' : 'ignore';
      return;
    }
    zoom.image?.classList.remove('zooming');
    if (mode === 'swipe') {
      const dx = event.clientX - start.x;
      const delta = dx < 0 ? 1 : -1;
      const isFast = Math.abs(velocity) >= SWIPE_VELOCITY && Math.sign(velocity) === Math.sign(dx);
      const isFar = Math.abs(dx) >= surface.clientWidth * SWIPE_RATIO;
      options.onSwipe(!cancelled && (isFast || isFar) && options.canSwipe(delta) ? delta : 0);
    } else if (mode === null && !cancelled) {
      onTap({ x: event.clientX, y: event.clientY }, event.timeStamp);
    }
    mode = null;
  }

  surface.addEventListener('pointerup', (event) => onEnd(event, false));
  surface.addEventListener('pointercancel', (event) => onEnd(event, true));
  // 画面の回転などで大きさが変わった場合に、位置を直す
  window.addEventListener('resize', applyZoom);

  return { reset, isActive: () => pointers.size > 0 || zoom.scale > 1 };
}
