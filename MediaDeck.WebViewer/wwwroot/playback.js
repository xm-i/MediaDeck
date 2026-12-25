// 動画の再生をやめた位置を PC 側に伝え、次に開いたときに続きから再生できるようにする処理

/** 再生を続けている間に、位置を伝える間隔（ミリ秒） */
const REPORT_INTERVAL = 10000;

/**
 * 動画の再生位置を PC 側と共有する。
 * @param {HTMLVideoElement} video 動画の要素
 * @param {object} options
 * @param {string} options.url 再生位置を取得・記録する API の URL
 * @param {(url: string) => Promise<any>} options.fetchJson API を呼び出す関数
 * @param {(seconds: number) => void} options.onResume 続きの位置へ移動したときに呼び出す関数
 * @returns {{suspend: () => void, dispose: () => void}} 今の位置をすぐに伝える関数と、伝えてから共有をやめる関数
 */
export function trackPlayback(video, { url, fetchJson, onResume }) {
  // 一度も再生していない動画は、前回の位置を上書きしないよう伝えない
  let hasPlayed = false;
  let isDisposed = false;
  let lastReport = 0;
  // 続きの位置を取得できない場合は、最初から再生する
  const resumePosition = fetchJson(url).then(
    (x) => x.position,
    () => null,
  );

  /**
   * 今の位置を伝える。
   * @param {boolean} isSuspended 一時停止や別の項目への切り替えなど、再生の区切りの場合は true
   */
  function report(isSuspended) {
    if (!hasPlayed || isDisposed || !Number.isFinite(video.duration) || video.readyState === 0) {
      return;
    }
    lastReport = Date.now();
    const body = JSON.stringify({ position: video.currentTime, duration: video.duration, isSuspended });
    // 画面を閉じる途中でも送り終えられるよう keepalive を付ける。失敗しても次の機会に伝える
    fetch(url, { method: 'POST', credentials: 'same-origin', keepalive: true, headers: { 'Content-Type': 'application/json' }, body }).catch(() => {});
  }

  video.addEventListener('loadedmetadata', async () => {
    const position = await resumePosition;
    // 待っている間に、利用者が再生位置を動かした場合はそのままにする
    if (position !== null && !isDisposed && video.currentTime < 1) {
      video.currentTime = position;
      onResume(position);
    }
  });
  video.addEventListener('playing', () => {
    hasPlayed = true;
  });
  video.addEventListener('timeupdate', () => {
    if (!video.paused && Date.now() - lastReport >= REPORT_INTERVAL) {
      report(false);
    }
  });
  video.addEventListener('pause', () => report(true));

  return {
    suspend: () => report(true),
    dispose() {
      report(true);
      isDisposed = true;
    },
  };
}
