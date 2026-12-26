// MediaDeck LAN 内 Web ビューアの、アーカイブなどのページをめくって読む画面
import { setupGestures } from './gestures.js';
import { setupTrack } from './track.js';

/** タップするとページをめくる、左右の端の幅の割合 */
const EDGE_RATIO = 0.3;
/** めくる向きを保存するキー。種別ごとに覚える */
const DIRECTION_STORAGE_KEY = 'mediadeck.webviewer.reader.direction';
/** 読みかけのページを保存するキー */
const PAGES_STORAGE_KEY = 'mediadeck.webviewer.reader.pages';
/** 読みかけのページを覚えておくファイルの数。超えた場合は、読んだのが古いものから忘れる */
const MAX_SAVED_PAGES = 200;

/**
 * 保存してある、読みかけのページを読む。
 * @returns {[number, number][]} 項目の ID とページの位置の組。最後に読んだものを末尾に置く
 */
function readSavedPages() {
  try {
    const saved = JSON.parse(localStorage.getItem(PAGES_STORAGE_KEY) ?? '[]');
    return Array.isArray(saved) ? saved.filter((x) => Array.isArray(x) && x.length === 2 && x.every(Number.isInteger)) : [];
  } catch {
    return [];
  }
}

/**
 * 読みかけのページを保存する。
 * @param {number} id 項目の ID
 * @param {number} page ページの位置。最初から読む場合は 0
 */
function savePage(id, page) {
  const pages = readSavedPages().filter((x) => x[0] !== id);
  if (page > 0) {
    pages.push([id, page]);
  }
  try {
    localStorage.setItem(PAGES_STORAGE_KEY, JSON.stringify(pages.slice(-MAX_SAVED_PAGES)));
  } catch {
    // 保存できない場合は、次に開いたときに最初から表示する
  }
}

/**
 * ページをめくって読む画面を用意する。
 * @param {object} options 画面が使う関数
 * @param {(name: string, ...args: (string|number)[]) => string} options.t 文言を取得する
 * @param {(value: number) => string} options.formatNumber 数値を表示言語の書式にする
 * @param {(text: string) => void} options.showToast 短い通知を表示する
 * @param {() => void} options.onClose 閉じるボタンを押したときに呼び出す
 * @returns {{open: (item: any, count: number) => void, close: () => void, isOpen: () => boolean}} 画面を開閉する関数
 */
export function setupReader({ t, formatNumber, showToast, onClose }) {
  const $ = (id) => document.getElementById(id);
  const reader = $('reader');
  const slider = $('reader-slider');

  /** 読んでいるファイルと、ページの数 */
  let item = null;
  let count = 0;
  /** 表示中のページの位置（0 始まり）と、直前にめくった向き（進む場合は 1、戻る場合は -1） */
  let index = 0;
  let lastDelta = 1;
  /** 右から左へめくるかどうか */
  let isRtl = false;
  /** 表示中のページと、先に読み込んでおく前後のページ。キーはページの位置 */
  let slides = new Map();

  const track = setupTrack($('reader-track'), (target) => {
    if (isOpen()) {
      showPage(target);
    }
  });
  const gestures = setupGestures($('reader-body'), {
    getImage: () => slides.get(index)?.image ?? null,
    canSwipe: (direction) => hasPage(index + toDelta(direction)),
    onStart: track.finish,
    onDrag: track.drag,
    onSwipe: (direction) => {
      if (direction !== 0) {
        setBarsHidden(true);
      }
      track.animate(direction, direction !== 0 ? index + toDelta(direction) : null);
    },
    isInstantTap: (point) => getTapDirection(point) !== 0,
    onTap: (point) => {
      const direction = getTapDirection(point);
      if (direction !== 0) {
        setBarsHidden(true);
        turn(toDelta(direction));
      } else {
        setBarsHidden(!reader.classList.contains('bars-hidden'));
      }
    },
  });

  /** @returns {boolean} 開いているかどうか */
  function isOpen() {
    return !reader.hidden;
  }

  /**
   * 画面上の向きを、ページの進む・戻るに直す。
   * @param {number} direction 左の場合は -1、右の場合は 1
   * @returns {number} 進む場合は 1、戻る場合は -1
   */
  function toDelta(direction) {
    return isRtl ? -direction : direction;
  }

  /**
   * タップした位置から、めくる向きを求める。
   * @param {{x: number}} point 画面上の位置
   * @returns {number} 左の端の場合は -1、右の端の場合は 1、それ以外の場合は 0
   */
  function getTapDirection(point) {
    const rect = $('reader-body').getBoundingClientRect();
    const ratio = (point.x - rect.left) / rect.width;
    return ratio < EDGE_RATIO ? -1 : ratio > 1 - EDGE_RATIO ? 1 : 0;
  }

  /**
   * @param {number} page ページの位置
   * @returns {boolean} その位置にページがあるかどうか
   */
  function hasPage(page) {
    return page >= 0 && page < count;
  }

  /**
   * ファイルを開く。
   * @param {any} target 項目
   * @param {number} pageCount ページ数
   */
  function open(target, pageCount) {
    item = target;
    count = pageCount;
    lastDelta = 1;
    reader.hidden = false;
    $('reader-title').textContent = item.name;
    slider.max = String(count);
    slider.disabled = count <= 1;
    applyDirection(readDirection());
    setBarsHidden(false);
    const saved = readSavedPages().find((x) => x[0] === item.id)?.[1] ?? 0;
    const start = hasPage(saved) ? saved : 0;
    if (start > 0) {
      showToast(t('ReadResumedFormat', formatNumber(start + 1)));
    }
    index = start;
    showPage(start);
    reader.focus({ preventScroll: true });
  }

  /** 閉じる。 */
  function close() {
    if (!isOpen()) {
      return;
    }
    track.cancel();
    gestures.reset();
    clearSlides();
    reader.hidden = true;
    item = null;
  }

  /**
   * ページをめくる。端のページでは何もしない。
   * @param {number} delta 進む場合は 1、戻る場合は -1
   */
  function turn(delta) {
    if (hasPage(index + delta)) {
      showPage(index + delta);
    }
  }

  /**
   * 指定した位置のページを表示する。
   * @param {number} page ページの位置
   */
  function showPage(page) {
    lastDelta = page < index ? -1 : 1;
    index = page;
    gestures.reset();
    // 最後まで読んだファイルは、次に開いたときに最初から表示する
    savePage(item.id, index === count - 1 ? 0 : index);
    renderPosition(index + 1);
    renderSlides();
  }

  /**
   * ページの番号を表示する。
   * @param {number} number ページの番号（1 始まり）
   */
  function renderPosition(number) {
    const text = `${formatNumber(number)} / ${formatNumber(count)}`;
    slider.value = String(number);
    slider.setAttribute('aria-valuetext', text);
    $('reader-position').textContent = text;
  }

  /** 表示中のページと前後のページを並べる。 */
  function renderSlides() {
    const next = new Map();
    // めくっている向きのページを先に読み込む
    for (const page of [index, index + lastDelta, index - lastDelta]) {
      if (!hasPage(page)) {
        continue;
      }
      // 読み込みに失敗したページは、通信が戻ったあとに表示できるよう作り直す
      const existing = slides.get(page);
      const slide = existing?.image ? existing : createSlide(page);
      slide.element.style.left = `${(isRtl ? index - page : page - index) * 100}%`;
      slide.element.toggleAttribute('inert', page !== index);
      next.set(page, slide);
    }
    for (const [page, slide] of slides) {
      if (next.get(page) !== slide) {
        removeSlide(slide);
      }
    }
    slides = next;
    for (const { element } of slides.values()) {
      if (!element.isConnected) {
        $('reader-track').append(element);
      }
    }
    void loadSlides();
  }

  /** 表示中のページから順に読み込む。前のページを読み終えるまで、次のページは読み込まない。 */
  async function loadSlides() {
    const current = slides;
    for (const slide of current.values()) {
      await slide.load();
      if (current !== slides) {
        return;
      }
    }
  }

  /**
   * ページを表示する枠を作成する。
   * @param {number} page ページの位置
   * @returns {{element: HTMLElement, image: HTMLImageElement|null, load: () => Promise<void>}} 枠と、画像を読み込む関数（読み終えるか失敗すると完了する）
   */
  function createSlide(page) {
    const element = document.createElement('div');
    element.className = 'viewer-slide';
    const status = document.createElement('p');
    status.className = 'viewer-message reader-loading';
    status.textContent = t('Loading');
    const image = document.createElement('img');
    image.className = 'viewer-image';
    image.alt = '';
    image.draggable = false;
    element.append(status, image);
    const url = `/api/items/${item.id}/pages/${page + 1}`;
    let loading = null;
    const slide = {
      element,
      image,
      load: () => {
        loading ??= new Promise((resolve) => {
          image.addEventListener('load', () => {
            status.remove();
            image.alt = formatNumber(page + 1);
            resolve();
          });
          image.addEventListener('error', () => {
            slide.image = null;
            image.remove();
            status.classList.remove('reader-loading');
            status.textContent = t('ImageLoadFailed');
            resolve();
          });
          image.src = url;
        });
        return loading;
      },
    };
    return slide;
  }

  /**
   * 枠を取り除く。読み込み中の場合は取りやめる。
   * @param {{element: HTMLElement, image: HTMLImageElement|null}} slide 枠
   */
  function removeSlide(slide) {
    slide.image?.removeAttribute('src');
    slide.element.remove();
  }

  /** 枠をすべて取り除く。 */
  function clearSlides() {
    slides.forEach(removeSlide);
    slides = new Map();
  }

  /**
   * 上下のバーを隠すかどうかを設定する。
   * @param {boolean} hidden 隠す場合は true
   */
  function setBarsHidden(hidden) {
    reader.classList.toggle('bars-hidden', hidden);
  }

  /**
   * めくる向きを反映する。
   * @param {boolean} rtl 右から左へめくる場合は true
   */
  function applyDirection(rtl) {
    isRtl = rtl;
    slider.dir = rtl ? 'rtl' : 'ltr';
    const button = $('reader-direction');
    const label = t(rtl ? 'ReadRightToLeft' : 'ReadLeftToRight');
    button.textContent = rtl ? '\u2190' : '\u2192';
    button.setAttribute('aria-label', label);
    button.title = label;
  }

  /** @returns {boolean} 保存した向きが、右から左かどうか */
  function readDirection() {
    try {
      return localStorage.getItem(`${DIRECTION_STORAGE_KEY}.${item.mediaType}`) === 'rtl';
    } catch {
      return false;
    }
  }

  /** めくる向きを切り替えて保存する。 */
  function toggleDirection() {
    applyDirection(!isRtl);
    try {
      localStorage.setItem(`${DIRECTION_STORAGE_KEY}.${item.mediaType}`, isRtl ? 'rtl' : 'ltr');
    } catch {
      // 保存できない場合は、この画面を開いている間だけ使う
    }
    renderSlides();
    showToast(t(isRtl ? 'ReadRightToLeft' : 'ReadLeftToRight'));
  }

  /**
   * キー操作を処理する。
   * @param {KeyboardEvent} event キーイベント
   */
  function onKeyDown(event) {
    if (event.key === 'Tab') {
      // 選んでいるボタンが見えるようにバーを出す
      setBarsHidden(false);
    } else if (event.key === 'Escape') {
      onClose();
    } else if (event.key === 'PageDown') {
      turn(1);
    } else if (event.key === 'PageUp') {
      turn(-1);
    } else if (event.target !== slider && (event.key === 'ArrowLeft' || event.key === 'ArrowRight')) {
      turn(toDelta(event.key === 'ArrowLeft' ? -1 : 1));
    } else {
      return;
    }
    // 後ろの表示画面でも処理しないようにする
    event.stopPropagation();
  }

  $('reader-close').setAttribute('aria-label', t('Close'));
  $('reader-close').addEventListener('click', onClose);
  $('reader-direction').addEventListener('click', toggleDirection);
  slider.setAttribute('aria-label', t('Page'));
  // 動かしている間は番号だけを変え、離したときにページを読み込む
  slider.addEventListener('input', () => renderPosition(Number(slider.value)));
  slider.addEventListener('change', () => showPage(Number(slider.value) - 1));
  reader.addEventListener('keydown', onKeyDown);

  return { open, close, isOpen };
}
