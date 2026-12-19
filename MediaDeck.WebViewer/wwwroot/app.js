// MediaDeck LAN 内 Web ビューアのスマートフォン向け画面
'use strict';

(() => {
  /** 1 回に読み込む件数 */
  const PAGE_SIZE = 60;
  /** スワイプとみなす横方向の移動量（px） */
  const SWIPE_THRESHOLD = 60;
  /** 通知を表示する時間（ミリ秒） */
  const TOAST_DURATION = 2500;

  const $ = (id) => document.getElementById(id);

  /** 画面の状態 */
  const state = {
    strings: {},
    keyword: '',
    type: '',
    items: [],
    totalCount: 0,
    maxId: null,
    loading: false,
    completed: false,
    // 検索条件を変えたときに、古い検索の応答を捨てるための世代番号
    generation: 0,
    viewerIndex: -1,
    toastTimer: 0,
  };

  /**
   * 文言を取得する。見つからない場合は名前をそのまま返す。
   * @param {string} name 文言の名前
   * @param {...(string|number)} args {0} などに埋め込む値
   * @returns {string} 文言
   */
  function t(name, ...args) {
    const text = state.strings[name] ?? name;
    return text.replace(/\{(\d+)\}/g, (match, index) => (args[index] !== undefined ? String(args[index]) : match));
  }

  /** ログインが必要な応答を受け取ったことを表すエラー */
  class UnauthorizedError extends Error {}

  /**
   * API を呼び出し、JSON の応答を返す。
   * @param {string} url URL
   * @returns {Promise<any>} 応答
   */
  async function fetchJson(url) {
    const response = await fetch(url, { credentials: 'same-origin', cache: 'no-store' });
    if (response.status === 401) {
      throw new UnauthorizedError();
    }
    if (!response.ok) {
      throw new Error(`HTTP ${response.status}`);
    }
    return response.json();
  }

  /** 文言を画面に反映する。 */
  function applyStrings() {
    document.documentElement.lang = t('LanguageTag');
    $('login-title').textContent = t('LoginTitle');
    $('login-description').textContent = t('LoginDescription');
    $('login-pin').placeholder = t('LoginPinPlaceholder');
    $('login-button').textContent = t('LoginButton');
    $('search-input').placeholder = t('SearchPlaceholder');
    $('search-input').setAttribute('aria-label', t('SearchPlaceholder'));
    $('type-select').setAttribute('aria-label', t('TypeLabel'));
    $('search-button').textContent = t('SearchButton');
    for (const option of document.querySelectorAll('[data-string]')) {
      option.textContent = t(option.dataset.string);
    }
    $('viewer-close').setAttribute('aria-label', t('Close'));
    $('viewer-prev').setAttribute('aria-label', t('Previous'));
    $('viewer-next').setAttribute('aria-label', t('Next'));
  }

  // ---- ログイン ----

  /** PIN の入力画面を表示する。 */
  function showLogin() {
    closeViewer(false);
    $('main').hidden = true;
    $('login').hidden = false;
    $('login-error').hidden = true;
    $('login-pin').value = '';
    $('login-pin').focus();
  }

  /** 一覧画面を表示して検索する。 */
  function showMain() {
    $('login').hidden = true;
    $('main').hidden = false;
    search();
  }

  /**
   * PIN を送信する。
   * @param {SubmitEvent} event 送信イベント
   */
  async function onLoginSubmit(event) {
    event.preventDefault();
    const error = $('login-error');
    error.hidden = true;
    const button = $('login-button');
    button.disabled = true;
    try {
      const response = await fetch('/api/login', {
        method: 'POST',
        credentials: 'same-origin',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ pin: $('login-pin').value.trim() }),
      });
      if (response.ok) {
        showMain();
        return;
      }
      error.textContent = response.status === 429 ? t('LoginLocked') : t('LoginInvalid');
    } catch {
      error.textContent = t('LoadFailed');
    } finally {
      button.disabled = false;
    }
    error.hidden = false;
    $('login-pin').select();
  }

  // ---- 一覧・検索 ----

  /** 検索条件を読み取り、1 ページ目から読み込み直す。 */
  function search() {
    state.keyword = $('search-input').value.trim();
    state.type = $('type-select').value;
    state.items = [];
    state.totalCount = 0;
    state.maxId = null;
    state.completed = false;
    state.loading = false;
    state.generation++;
    $('grid').replaceChildren();
    $('result-count').textContent = '';
    void loadMore();
  }

  /** 次のページを読み込む。 */
  async function loadMore() {
    if (state.loading || state.completed) {
      return;
    }
    state.loading = true;
    const generation = state.generation;
    setListMessage(t('Loading'));

    const params = new URLSearchParams({ skip: String(state.items.length), take: String(PAGE_SIZE) });
    if (state.keyword) {
      params.set('q', state.keyword);
    }
    if (state.type) {
      params.set('type', state.type);
    }
    if (state.maxId !== null) {
      params.set('maxId', String(state.maxId));
    }

    try {
      const result = await fetchJson(`/api/items?${params}`);
      if (generation !== state.generation) {
        return;
      }
      state.totalCount = result.totalCount;
      state.maxId = result.maxId;
      const startIndex = state.items.length;
      state.items.push(...result.items);
      state.completed = result.items.length === 0 || state.items.length >= state.totalCount;
      appendTiles(result.items, startIndex);
      $('result-count').textContent = t('ResultCountFormat', state.totalCount.toLocaleString());
      setListMessage(state.totalCount === 0 ? t('NoResults') : '');
    } catch (e) {
      if (generation !== state.generation) {
        return;
      }
      if (e instanceof UnauthorizedError) {
        showLogin();
        return;
      }
      setListMessage(t('LoadFailed'));
    } finally {
      if (generation === state.generation) {
        state.loading = false;
      }
    }
    // 画面が埋まらない場合は続けて読み込む
    if (generation === state.generation && !state.completed && isSentinelVisible()) {
      void loadMore();
    }
  }

  /**
   * 一覧の下に表示するメッセージを設定する。
   * @param {string} message メッセージ。空の場合は非表示
   */
  function setListMessage(message) {
    const element = $('list-message');
    element.textContent = message;
    element.hidden = !message;
  }

  /** @returns {boolean} 一覧の末尾が画面内に見えているかどうか */
  function isSentinelVisible() {
    return $('sentinel').getBoundingClientRect().top < window.innerHeight * 2;
  }

  /**
   * 一覧にタイルを追加する。
   * @param {any[]} items 追加する項目
   * @param {number} startIndex 先頭の項目の位置
   */
  function appendTiles(items, startIndex) {
    const fragment = document.createDocumentFragment();
    items.forEach((item, offset) => {
      const tile = document.createElement('li');
      tile.className = 'tile';
      const button = document.createElement('button');
      button.type = 'button';
      button.className = 'tile-button';
      button.title = item.name;
      button.setAttribute('aria-label', item.name);
      button.addEventListener('click', () => openViewer(startIndex + offset));

      if (item.hasThumbnail) {
        const image = document.createElement('img');
        image.loading = 'lazy';
        image.decoding = 'async';
        image.alt = '';
        image.src = `/api/items/${item.id}/thumbnail`;
        button.append(image);
      } else {
        const name = document.createElement('span');
        name.className = 'tile-name';
        name.textContent = item.name;
        button.append(name);
      }

      if (item.mediaType === 'video' && typeof item.duration === 'number') {
        button.append(createBadge(formatDuration(item.duration)));
      } else if (item.mediaType === 'pdf' || item.mediaType === 'archive') {
        button.append(createBadge(item.mediaType === 'pdf' ? 'PDF' : t('TypeArchive')));
      }
      tile.append(button);
      fragment.append(tile);
    });
    $('grid').append(fragment);
  }

  /**
   * タイルの隅に表示するバッジを作成する。
   * @param {string} text 表示する文字
   * @returns {HTMLSpanElement} バッジ
   */
  function createBadge(text) {
    const badge = document.createElement('span');
    badge.className = 'tile-badge';
    badge.textContent = text;
    return badge;
  }

  /**
   * 秒数を h:mm:ss / m:ss 形式にする。
   * @param {number} seconds 秒数
   * @returns {string} 表示用の文字列
   */
  function formatDuration(seconds) {
    const total = Math.max(0, Math.round(seconds));
    const h = Math.floor(total / 3600);
    const m = Math.floor((total % 3600) / 60);
    const s = String(total % 60).padStart(2, '0');
    return h > 0 ? `${h}:${String(m).padStart(2, '0')}:${s}` : `${m}:${s}`;
  }

  // ---- 表示画面 ----

  /**
   * 表示画面を開く。
   * @param {number} index 表示する項目の位置
   */
  function openViewer(index) {
    if ($('viewer').hidden) {
      // スマートフォンの「戻る」で表示画面だけを閉じられるよう、履歴を 1 つ積む
      history.pushState({ viewer: true }, '');
    }
    $('viewer').hidden = false;
    document.body.classList.add('viewer-open');
    showItem(index);
  }

  /**
   * 表示画面を閉じる。
   * @param {boolean} fromHistory 「戻る」操作で閉じた場合は true
   */
  function closeViewer(fromHistory) {
    if ($('viewer').hidden) {
      return;
    }
    $('viewer-body').replaceChildren();
    $('viewer').hidden = true;
    document.body.classList.remove('viewer-open');
    state.viewerIndex = -1;
    if (!fromHistory && history.state && history.state.viewer) {
      history.back();
    }
  }

  /**
   * 指定した位置の項目を表示する。
   * @param {number} index 項目の位置
   */
  function showItem(index) {
    const item = state.items[index];
    if (!item) {
      return;
    }
    state.viewerIndex = index;
    $('viewer-title').textContent = item.name;
    $('viewer-prev').disabled = index <= 0;
    $('viewer-next').disabled = index >= state.items.length - 1 && state.completed;

    const body = $('viewer-body');
    body.replaceChildren();
    if (item.openMode === 'image') {
      body.append(createImageContent(item));
    } else if (item.openMode === 'video' || item.openMode === 'stream') {
      body.append(createVideoContent(item));
    } else {
      body.append(createFileContent(item, t('UnsupportedFile')));
    }
    renderActions(item);
  }

  /**
   * 画像を表示する要素を作成する。表示できない場合は大きいサムネイルに切り替える。
   * @param {any} item 項目
   * @returns {HTMLElement} 要素
   */
  function createImageContent(item) {
    const image = document.createElement('img');
    image.className = 'viewer-image';
    image.alt = item.name;
    image.src = `/api/items/${item.id}/image`;
    image.addEventListener('error', () => {
      if (item.hasThumbnail && !image.dataset.fallback) {
        image.dataset.fallback = '1';
        image.src = `/api/items/${item.id}/thumbnail?large=true`;
        return;
      }
      image.replaceWith(createMessage(t('ImageLoadFailed')));
    });
    return image;
  }

  /**
   * 動画を再生する要素を作成する。
   * ブラウザで再生できない形式（MKV など）は PC 側で変換しながら HLS で再生し、それもできない場合は案内に切り替える。
   * @param {any} item 項目
   * @returns {HTMLElement} 要素
   */
  function createVideoContent(item) {
    const video = document.createElement('video');
    video.className = 'viewer-video';
    video.controls = true;
    video.playsInline = true;
    if (item.hasThumbnail) {
      video.poster = `/api/items/${item.id}/thumbnail?large=true`;
    }
    const canStream = Boolean(item.streamUrl) && canPlayHls(video);
    const showUnsupported = () => video.replaceWith(createFileContent(item, t('UnsupportedVideo')));

    if (item.openMode === 'stream') {
      if (!canStream) {
        return createFileContent(item, t('UnsupportedVideo'));
      }
      // 開いただけで変換が始まらないよう、再生されるまで読み込まない
      video.preload = 'none';
      video.src = item.streamUrl;
      video.addEventListener('error', showUnsupported);
      return video;
    }

    let streaming = false;
    // MP4 などでもコーデックによっては再生できないため、変換しながらの再生に切り替える
    const switchToStream = () => {
      if (streaming || !canStream) {
        showUnsupported();
        return;
      }
      streaming = true;
      video.src = item.streamUrl;
      video.load();
    };
    video.preload = 'metadata';
    video.src = `/api/items/${item.id}/file`;
    video.addEventListener('error', switchToStream);
    video.addEventListener('loadedmetadata', () => {
      // 映像のコーデックに対応していないブラウザでは、エラーにならず音声だけ再生されることがある
      if (!streaming && video.videoWidth === 0 && item.width > 0) {
        switchToStream();
      }
    });
    return video;
  }

  /**
   * ブラウザが HLS を再生できるかどうかを判定する（iOS / iPadOS の Safari、Android や最近のデスクトップの Chrome 等）。
   * @param {HTMLVideoElement} video 動画の要素
   * @returns {boolean} 再生できる場合は true
   */
  function canPlayHls(video) {
    return video.canPlayType('application/vnd.apple.mpegurl') !== '';
  }

  /**
   * ブラウザで表示できないファイルの案内を作成する。
   * @param {any} item 項目
   * @param {string} message 案内の文言
   * @returns {HTMLElement} 要素
   */
  function createFileContent(item, message) {
    const container = document.createElement('div');
    container.className = 'viewer-file';
    if (item.hasThumbnail) {
      const image = document.createElement('img');
      image.className = 'viewer-file-thumbnail';
      image.alt = '';
      image.src = `/api/items/${item.id}/thumbnail?large=true`;
      container.append(image);
    }
    container.append(createMessage(message));
    return container;
  }

  /**
   * 表示画面の中央に出すメッセージを作成する。
   * @param {string} text 文言
   * @returns {HTMLParagraphElement} 要素
   */
  function createMessage(text) {
    const message = document.createElement('p');
    message.className = 'viewer-message';
    message.textContent = text;
    return message;
  }

  /**
   * 表示中の項目に対する操作ボタンを表示する。
   * @param {any} item 項目
   */
  function renderActions(item) {
    const actions = $('viewer-actions');
    actions.replaceChildren();
    if (item.openMode === 'file') {
      actions.append(createLinkButton(t('OpenFile'), `/api/items/${item.id}/file`, false));
    }
    actions.append(createLinkButton(t('Download'), `/api/items/${item.id}/file?download=true`, true));
    if (item.mediaType === 'video') {
      const copy = document.createElement('button');
      copy.type = 'button';
      copy.className = 'action-button';
      copy.textContent = t('CopyExternalUrl');
      copy.addEventListener('click', () => copyExternalUrl(item));
      actions.append(copy);
    }
  }

  /**
   * リンクのボタンを作成する。
   * @param {string} text 表示する文字
   * @param {string} href リンク先
   * @param {boolean} download ダウンロードとして開くかどうか
   * @returns {HTMLAnchorElement} 要素
   */
  function createLinkButton(text, href, download) {
    const link = document.createElement('a');
    link.className = 'action-button';
    link.textContent = text;
    link.href = href;
    if (download) {
      link.setAttribute('download', '');
    } else {
      link.target = '_blank';
      link.rel = 'noopener';
    }
    return link;
  }

  /**
   * 外部プレイヤー（VLC 等）で開くための URL をコピーする。
   * LAN 内の http では Clipboard API が使えないことがあるため、使えない場合は選択状態の入力欄を表示して手動でコピーしてもらう。
   * @param {any} item 項目
   */
  async function copyExternalUrl(item) {
    const url = new URL(item.externalUrl, location.origin).href;
    if (navigator.clipboard && window.isSecureContext) {
      try {
        await navigator.clipboard.writeText(url);
        showToast(t('CopyExternalUrlDone'));
        return;
      } catch {
        // 下の方法で続ける
      }
    }
    const input = document.createElement('input');
    input.className = 'copy-input';
    input.readOnly = true;
    input.value = url;
    $('viewer-actions').append(input);
    input.select();
    let copied = false;
    try {
      copied = document.execCommand('copy');
    } catch {
      copied = false;
    }
    if (copied) {
      input.remove();
      showToast(t('CopyExternalUrlDone'));
    } else {
      showToast(t('CopyExternalUrlManual'));
    }
  }

  /**
   * 表示画面の下部に短い通知を表示する。
   * @param {string} text 文言
   */
  function showToast(text) {
    const toast = $('viewer-toast');
    toast.textContent = text;
    toast.hidden = false;
    clearTimeout(state.toastTimer);
    state.toastTimer = setTimeout(() => {
      toast.hidden = true;
    }, TOAST_DURATION);
  }

  /**
   * 前後の項目へ移動する。末尾で次を要求された場合は続きを読み込む。
   * @param {number} delta 移動量（-1 または 1）
   */
  async function move(delta) {
    const next = state.viewerIndex + delta;
    if (next < 0) {
      return;
    }
    if (next >= state.items.length) {
      if (state.completed) {
        return;
      }
      await loadMore();
      if (next >= state.items.length || $('viewer').hidden) {
        return;
      }
    }
    showItem(next);
  }

  /** スワイプで前後の項目へ移動できるようにする。動画の操作とは競合させない。 */
  function setupSwipe() {
    const body = $('viewer-body');
    let startX = 0;
    let startY = 0;
    let tracking = false;
    body.addEventListener('touchstart', (event) => {
      // 2 本指（拡大）や動画の操作中はスワイプとして扱わない
      tracking = event.touches.length === 1 && !(event.target instanceof HTMLVideoElement);
      if (tracking) {
        startX = event.touches[0].clientX;
        startY = event.touches[0].clientY;
      }
    }, { passive: true });
    body.addEventListener('touchend', (event) => {
      if (!tracking || event.changedTouches.length === 0) {
        return;
      }
      tracking = false;
      // 拡大表示中は画像の移動を優先する
      if (window.visualViewport && window.visualViewport.scale > 1.01) {
        return;
      }
      const dx = event.changedTouches[0].clientX - startX;
      const dy = event.changedTouches[0].clientY - startY;
      if (Math.abs(dx) >= SWIPE_THRESHOLD && Math.abs(dx) > Math.abs(dy) * 1.5) {
        void move(dx < 0 ? 1 : -1);
      }
    }, { passive: true });
  }

  // ---- 初期化 ----

  /** 画面を初期化する。 */
  async function initialize() {
    try {
      state.strings = await fetchJson('/api/strings');
    } catch {
      state.strings = {};
    }
    applyStrings();

    $('login-form').addEventListener('submit', onLoginSubmit);
    $('search-form').addEventListener('submit', (event) => {
      event.preventDefault();
      $('search-input').blur();
      search();
    });
    $('type-select').addEventListener('change', search);
    $('viewer-close').addEventListener('click', () => closeViewer(false));
    $('viewer-prev').addEventListener('click', () => move(-1));
    $('viewer-next').addEventListener('click', () => move(1));
    window.addEventListener('popstate', () => closeViewer(true));
    document.addEventListener('keydown', (event) => {
      if ($('viewer').hidden) {
        return;
      }
      if (event.key === 'Escape') {
        closeViewer(false);
      } else if (event.key === 'ArrowLeft') {
        void move(-1);
      } else if (event.key === 'ArrowRight') {
        void move(1);
      }
    });
    setupSwipe();
    new IntersectionObserver((entries) => {
      if (entries.some((entry) => entry.isIntersecting)) {
        void loadMore();
      }
    }, { rootMargin: '600px 0px' }).observe($('sentinel'));

    try {
      const response = await fetch('/api/session', { credentials: 'same-origin', cache: 'no-store' });
      if (response.ok) {
        showMain();
      } else {
        showLogin();
      }
    } catch {
      showLogin();
      $('login-error').textContent = t('LoadFailed');
      $('login-error').hidden = false;
    }
  }

  void initialize();
})();
