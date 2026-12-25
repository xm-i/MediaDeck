// MediaDeck LAN 内 Web ビューアの、スワイプで左右に動かす帯（前後の項目やページを並べたもの）

/** スワイプの動きを終わらせるまでの時間の上限（ミリ秒）。app.css の動きの時間より長くする */
const ANIMATION_TIMEOUT = 300;

/**
 * 指に合わせて帯を動かし、離したときに前後の項目または元の位置まで動かす。
 * @param {HTMLElement} track 帯の要素
 * @param {(target: number) => void} onMoved 動き終えたときに、移動先の項目の位置を渡して呼び出す
 * @returns {{drag: (offset: number) => void, animate: (direction: number, target: number|null) => void, finish: () => void, cancel: () => void}} 帯を動かす関数
 */
export function setupTrack(track, onMoved) {
  let pending = null;
  let timer = 0;

  /**
   * 指の動きに合わせて動かす。
   * @param {number} offset 動かす量（px）
   */
  function drag(offset) {
    track.style.transform = `translateX(${offset}px)`;
  }

  /**
   * 指を離した位置から動かす。
   * @param {number} direction 左隣の枠を出す場合は -1、右隣の枠を出す場合は 1
   * @param {number|null} target 移動先の項目の位置。元の位置へ戻す場合は null
   */
  function animate(direction, target) {
    pending = target;
    track.classList.add('animating');
    track.style.transform = target === null ? 'translateX(0)' : `translateX(${-direction * 100}%)`;
    // 動きを減らす設定などで transitionend が届かない場合も、必ず終わらせる
    clearTimeout(timer);
    timer = setTimeout(finish, ANIMATION_TIMEOUT);
  }

  /** 動きを終え、移動先があれば知らせる。 */
  function finish() {
    clearTimeout(timer);
    track.classList.remove('animating');
    track.style.transform = '';
    const target = pending;
    pending = null;
    if (target !== null) {
      onMoved(target);
    }
  }

  /** 移動を取りやめて、元の位置へ戻す。 */
  function cancel() {
    pending = null;
    finish();
  }

  track.addEventListener('transitionend', (event) => {
    if (event.target === track) {
      finish();
    }
  });

  return { drag, animate, finish, cancel };
}
