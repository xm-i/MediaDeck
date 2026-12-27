// MediaDeck LAN 内 Web ビューアのスマートフォン向け画面
import { setupBrowse } from './browse.js';
import { setupGestures } from './gestures.js';
import { trackPlayback } from './playback.js';
import { setupReader } from './reader.js';
import { setupTrack } from './track.js';

(() => {
  /** 1 回に読み込む件数 */
  const PAGE_SIZE = 60;
  /** 表示画面で、読み込み済みの項目の残りがこの数を下回ったら続きを読み込む */
  const PREFETCH_DISTANCE = 10;
  /** 通知を表示する時間（ミリ秒） */
  const TOAST_DURATION = 2500;
  /** 入力が止まってから候補を探すまでの時間（ミリ秒） */
  const SUGGEST_DELAY = 200;
  /** 一覧の読み込みに失敗したとき、最初に自動で再試行するまでの時間（ミリ秒）。失敗するたびに 2 倍にする */
  const RETRY_BASE_DELAY = 2000;
  /** 自動で再試行するまでの時間の上限（ミリ秒） */
  const RETRY_MAX_DELAY = 60000;
  /** 絞り込みに使えるタグの数の上限（サーバー側の上限と揃える） */
  const MAX_TAG_FILTERS = 10;
  /** スライドショーで選べる、次の写真へ進むまでの秒数 */
  const SLIDESHOW_INTERVALS = [3, 5, 10, 30];
  /** スライドショーの秒数の既定値 */
  const DEFAULT_SLIDESHOW_INTERVAL = 5;
  /** スライドショーの秒数を保存するキー */
  const SLIDESHOW_STORAGE_KEY = 'mediadeck.webviewer.slideshow';
  /** 動画の「戻す」「進める」のボタンで移動する秒数 */
  const SKIP_SECONDS = 10;
  /** 動画の再生速度の選択肢 */
  const PLAYBACK_RATES = [0.5, 0.75, 1, 1.25, 1.5, 2];
  /** 再生中の動画に触れてバーを出したとき、もう一度隠すまでの時間（ミリ秒） */
  const VIDEO_BARS_DURATION = 4000;
  /** 前後の項目へ移って表示したファイルを、開いたものとして履歴に記録するまでの表示時間（ミリ秒）。通り過ぎただけのファイルを記録しないようにする */
  const VIEW_REPORT_DELAY = 3000;
  /** 高さが足りず、再生中は上下のバーを隠す画面（横向きのスマートフォン） */
  const SHORT_SCREEN = window.matchMedia('(max-height: 480px)');
  /** 並べ替えの選択を保存するキー */
  const SORT_STORAGE_KEY = 'mediadeck.webviewer.sort';

  const $ = (id) => document.getElementById(id);

  /** 画面の状態 */
  const state = {
    strings: {},
    pluralRules: null,
    keyword: '',
    type: '',
    // 選んだ絞り込み（タグは AND、フォルダーとアルバムは 1 つだけ）
    tags: [],
    folder: null,
    album: null,
    // 評価の下限（1 つだけ）と、アプリ本体で保存したフィルター（AND）
    rate: null,
    filters: [],
    // フォルダなどをたどる画面（setupBrowse の戻り値）
    browse: null,
    // 並べ替え（sort が空の場合は登録日時の新しい順）
    sort: '',
    reverse: false,
    // ランダムの並べ替えで、ページをまたいで並びが変わらないよう検索ごとに決めるシード値
    seed: 1,
    sortsLoaded: false,
    items: [],
    totalCount: 0,
    maxId: null,
    // 次のページの読み込みを表す Promise。読み込んでいない場合は null
    loadPromise: null,
    completed: false,
    // 読み込みに失敗してから、自動で再試行するのを待っている間のタイマー（待っていない場合は 0）と、続けて失敗した回数
    retryTimer: 0,
    failureCount: 0,
    // 検索条件を変えたときに、古い検索の応答を捨てるための世代番号
    generation: 0,
    viewerIndex: -1,
    // 表示画面に置いている項目（表示中の項目と、先に読み込んでおく前後の項目）。キーは項目の位置
    slides: new Map(),
    // 指の操作の状態（setupGestures の戻り値）と、スワイプで動かす帯（setupTrack の戻り値）
    gestures: null,
    track: null,
    // ページをめくって読む画面（setupReader の戻り値）
    reader: null,
    // スライドショーを再生しているかどうかと、次の写真へ進むまでのタイマー
    isSlideshow: false,
    slideshowTimer: 0,
    wakeLock: null,
    // 動画の要素ごとの、再生位置の共有（trackPlayback の戻り値）
    playbacks: new Map(),
    // 動画の再生速度（画面を開いている間は、ほかの動画にも使う）と、再生中にバーを隠すまでのタイマー
    playbackRate: 1,
    videoBarsTimer: 0,
    toastTimer: 0,
    // 表示中の項目を、開いたものとして知らせるまでのタイマー
    viewReportTimer: 0,
    // 検索欄の候補
    suggestions: [],
    suggestIndex: -1,
    suggestTimer: 0,
    // 入力を続けたときに、古い候補の応答を捨てるための番号
    suggestRequest: 0,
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

  /**
   * 件数に応じた複数形の文言を取得する。
   * 現在の表示言語の CLDR 規則でサフィックス（_One / _Few / _Many / _Other）を選び、見つからない場合は _Other へフォールバックする。
   * @param {string} baseName サフィックスを除いた文言の名前
   * @param {number} count 複数形の判定に使う整数件数
   * @param {...(string|number)} args {0} などに埋め込む値（省略時は書式化した count）
   * @returns {string} 文言
   */
  function tPlural(baseName, count, ...args) {
    const absCount = Math.abs(count);
    let category = 'other';
    if (state.pluralRules) {
      try {
        category = state.pluralRules.select(absCount);
      } catch {
        category = 'other';
      }
    }
    const suffix = `_${category.charAt(0).toUpperCase()}${category.slice(1)}`;
    const key =
      state.strings[`${baseName}${suffix}`] !== undefined
        ? `${baseName}${suffix}`
        : state.strings[`${baseName}_Other`] !== undefined
          ? `${baseName}_Other`
          : baseName;
    const effectiveArgs = args.length > 0 ? args : [formatNumber(count)];
    return t(key, ...effectiveArgs);
  }

  /**
   * 数値を、ブラウザーではなくアプリの表示言語の書式で文字列にする。
   * 文言はアプリの言語で表示されるため、桁区切りもそれに合わせる。
   * @param {number} value 数値
   * @returns {string} 書式化した数値
   */
  function formatNumber(value) {
    const tag = state.strings.LanguageTag;
    try {
      return value.toLocaleString(tag || undefined);
    } catch {
      return value.toLocaleString();
    }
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

  /**
   * サーバーが HTML に埋め込んだ文言を読む。
   * @returns {Object<string, string>|null} 文言。埋め込まれていない場合は null
   */
  function readEmbeddedStrings() {
    try {
      const strings = JSON.parse($('app-strings')?.textContent ?? '');
      return strings && typeof strings === 'object' && typeof strings.LanguageTag === 'string' ? strings : null;
    } catch {
      return null;
    }
  }

  /** 文言を画面に反映する。 */
  function applyStrings() {
    document.documentElement.lang = t('LanguageTag');
    try {
      state.pluralRules =
        typeof Intl !== 'undefined' && typeof Intl.PluralRules === 'function'
          ? new Intl.PluralRules(state.strings.LanguageTag || undefined)
          : null;
    } catch {
      state.pluralRules = null;
    }
    $('login-title').textContent = t('LoginTitle');
    $('login-description').textContent = t('LoginDescription');
    $('login-pin').placeholder = t('LoginPinPlaceholder');
    $('login-button').textContent = t('LoginButton');
    $('search-input').placeholder = t('SearchPlaceholder');
    $('search-input').setAttribute('aria-label', t('SearchPlaceholder'));
    $('type-select').setAttribute('aria-label', t('TypeLabel'));
    $('list-retry').textContent = t('Retry');
    $('browse-open').setAttribute('aria-label', t('Browse'));
    $('browse-open').title = t('Browse');
    $('browse').setAttribute('aria-label', t('Browse'));
    $('browse-close').setAttribute('aria-label', t('Close'));
    $('search-button').textContent = t('SearchButton');
    $('suggest-list').setAttribute('aria-label', t('SuggestionsLabel'));
    $('sort-select').setAttribute('aria-label', t('SortLabel'));
    $('sort-reverse').setAttribute('aria-label', t('SortReverse'));
    $('sort-reverse').title = t('SortReverse');
    for (const option of document.querySelectorAll('[data-string]')) {
      option.textContent = t(option.dataset.string);
    }
    $('viewer-close').setAttribute('aria-label', t('Close'));
    $('viewer-info').setAttribute('aria-label', t('Info'));
    $('viewer-info-title').textContent = t('Info');
    $('viewer-info-close').setAttribute('aria-label', t('Close'));
    $('viewer-more').setAttribute('aria-label', t('More'));
    $('viewer-prev').setAttribute('aria-label', t('Previous'));
    $('viewer-next').setAttribute('aria-label', t('Next'));
  }

  // ---- ログイン ----

  /** PIN の入力画面を表示する。 */
  function showLogin() {
    closeViewer(false);
    closeBrowse(false);
    $('main').hidden = true;
    $('login').hidden = false;
    $('login-error').hidden = true;
    $('login-pin').value = '';
    $('login-pin').focus();
  }

  /** 一覧画面を表示して検索する。並べ替えの条件を先に読み込み、前回選んだ並べ替えと URL の絞り込みで検索する。 */
  async function showMain() {
    $('login').hidden = true;
    $('main').hidden = false;
    await Promise.all([loadSorts(), restoreConditions()]);
    search(true);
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
        void showMain();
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

  // ---- 検索条件と URL ----

  /**
   * 現在の検索条件をクエリ文字列にする。一覧 API と画面の URL で共通に使う。
   * @returns {URLSearchParams} クエリ文字列
   */
  function buildConditionQuery() {
    const params = new URLSearchParams();
    if (state.keyword) {
      params.set('q', state.keyword);
    }
    if (state.type) {
      params.set('type', state.type);
    }
    for (const tag of state.tags) {
      params.append('tag', tag.value);
    }
    if (state.folder) {
      params.set('folder', state.folder.value);
    }
    if (state.album) {
      params.set('album', state.album.value);
    }
    if (state.rate) {
      params.set('rate', state.rate.value);
    }
    for (const filter of state.filters) {
      params.append('filter', filter.value);
    }
    return params;
  }

  /**
   * 再読み込みやブックマークで同じ絞り込みに戻れるよう、検索条件を URL に反映する。
   * @param {boolean} replace 履歴を増やさずに置き換える場合は true
   */
  function updateUrl(replace) {
    const query = buildConditionQuery().toString();
    if (query === new URLSearchParams(location.search).toString()) {
      return;
    }
    const url = query ? `/?${query}` : '/';
    if (replace) {
      history.replaceState(null, '', url);
    } else {
      history.pushState(null, '', url);
    }
  }

  /** URL から検索条件を読み取り、検索欄と絞り込みに反映する。 */
  async function restoreConditions() {
    const params = new URLSearchParams(location.search);
    $('search-input').value = params.get('q') ?? '';
    $('type-select').value = params.get('type') ?? '';
    if ($('type-select').selectedIndex < 0) {
      $('type-select').value = '';
    }
    const folder = params.get('folder');
    state.folder = folder ? { kind: 'folder', value: folder, label: getFolderName(folder) } : null;
    const album = params.get('album');
    state.album = album ? { kind: 'album', value: album, label: album.split('/').pop() || album } : null;
    const rate = params.get('rate') ?? '';
    state.rate = /^[1-5]$/.test(rate) ? { kind: 'rate', value: rate, label: t('RateAtLeast', rate) } : null;
    [state.tags, state.filters] = await Promise.all([
      restoreNamedFilters('tag', '/api/tags', params.getAll('tag').slice(0, MAX_TAG_FILTERS)),
      restoreNamedFilters('filter', '/api/filters', params.getAll('filter')),
    ]);
    renderFilterChips();
  }

  /**
   * URL のタグやフィルターの ID を絞り込みに戻す。削除されたものは除く。
   * @param {string} kind 絞り込みの種別（tag / filter）
   * @param {string} url 一覧を返す API の URL
   * @param {string[]} ids ID
   * @returns {Promise<any[]>} 絞り込み
   */
  async function restoreNamedFilters(kind, url, ids) {
    const uniqueIds = [...new Set(ids)];
    if (uniqueIds.length === 0) {
      return [];
    }
    try {
      const names = new Map((await fetchJson(url)).map((x) => [String(x.id), x.name]));
      return uniqueIds.filter((id) => names.has(id)).map((id) => ({ kind, value: id, label: names.get(id) }));
    } catch {
      // 名前が分からなくても絞り込みは続ける（ログインが必要な場合は検索で案内する）
      return uniqueIds.map((id) => ({ kind, value: id, label: kind === 'tag' ? `#${id}` : getKindLabel(kind) }));
    }
  }

  /**
   * フォルダーのパスから表示名を求める。
   * @param {string} path フォルダーのパス
   * @returns {string} 最後のフォルダー名。ない場合（ドライブなど）はパス
   */
  function getFolderName(path) {
    return path.split(/[\\/]/).filter(Boolean).pop() ?? path;
  }

  /** ブラウザーの「戻る」「進む」に合わせて、表示画面を閉じるか、検索条件を戻す。 */
  async function onPopState() {
    if (state.reader.isOpen()) {
      closeReader();
      return;
    }
    if (!$('viewer').hidden) {
      closeViewer(true);
      return;
    }
    closeBrowse(true);
    if ($('main').hidden || buildConditionQuery().toString() === new URLSearchParams(location.search).toString()) {
      return;
    }
    const query = location.search;
    await restoreConditions();
    // 復元を待つ間にさらに戻った場合は、そちらの検索に任せる
    if (query === location.search) {
      search(true);
    }
  }

  // ---- 一覧・検索 ----

  /**
   * 検索条件を読み取り、1 ページ目から読み込み直す。
   * @param {boolean} replaceUrl URL を、履歴を増やさずに置き換える場合は true
   */
  function search(replaceUrl = false) {
    hideSuggestions();
    state.keyword = $('search-input').value.trim();
    state.type = $('type-select').value;
    state.sort = $('sort-select').value;
    updateUrl(replaceUrl);
    state.seed = Math.floor(Math.random() * 2147483646) + 1;
    state.items = [];
    state.totalCount = 0;
    state.maxId = null;
    state.completed = false;
    state.loadPromise = null;
    clearRetry();
    state.generation++;
    $('grid').replaceChildren();
    $('result-count').textContent = '';
    void loadMore();
  }

  /**
   * 次のページを読み込む。すでに読み込んでいる場合はそれを待つ。失敗した後は、自動の再試行か「再試行」を待つ。
   * @returns {Promise<void>} 読み込みが終わると完了する Promise
   */
  function loadMore() {
    if (state.loadPromise) {
      return state.loadPromise;
    }
    if (state.completed || state.retryTimer) {
      return Promise.resolve();
    }
    const promise = loadPage().finally(() => {
      if (state.loadPromise !== promise) {
        return;
      }
      state.loadPromise = null;
      // 画面が埋まらない場合は続けて読み込む
      if (!state.completed && !state.retryTimer && $('login').hidden && isSentinelVisible()) {
        void loadMore();
      }
    });
    state.loadPromise = promise;
    return promise;
  }

  /** 次のページを 1 回だけ読み込み、一覧に加える。 */
  async function loadPage() {
    const generation = state.generation;
    setListMessage(t('Loading'));
    $('list-retry').hidden = true;

    try {
      const result = await fetchJson(`/api/items?${buildItemsQuery()}`);
      if (generation !== state.generation) {
        return;
      }
      state.failureCount = 0;
      state.totalCount = result.totalCount;
      state.maxId = result.maxId;
      const startIndex = state.items.length;
      state.items.push(...result.items);
      state.completed = result.items.length === 0 || state.items.length >= state.totalCount;
      appendTiles(result.items, startIndex);
      $('result-count').textContent = tPlural('ResultCountFormat', state.totalCount, formatNumber(state.totalCount));
      setListMessage(state.totalCount === 0 ? t('NoResults') : '');
      if (!$('viewer').hidden) {
        // 表示中の項目の次の項目が読み込まれた場合に、先に読み込んでおく
        renderSlides();
      }
    } catch (e) {
      if (generation !== state.generation) {
        return;
      }
      if (e instanceof UnauthorizedError) {
        showLogin();
        return;
      }
      setListMessage(t('LoadFailed'));
      scheduleRetry();
    }
  }

  /** 続けて失敗するほど間隔を空けて、一覧の読み込みを自動で再試行する。PC のスリープなどで端末の電池を使い続けないようにする。 */
  function scheduleRetry() {
    const delay = Math.min(RETRY_BASE_DELAY * 2 ** state.failureCount, RETRY_MAX_DELAY);
    state.failureCount++;
    state.retryTimer = setTimeout(() => {
      state.retryTimer = 0;
      // 画面を見ていない間は再試行せず、画面に戻ったときに再試行する
      if (document.visibilityState === 'visible') {
        void loadMore();
      }
    }, delay);
    $('list-retry').hidden = false;
  }

  /** 自動の再試行を取り消し、失敗の記録を消す。 */
  function clearRetry() {
    clearTimeout(state.retryTimer);
    state.retryTimer = 0;
    state.failureCount = 0;
    $('list-retry').hidden = true;
  }

  /** 一覧の読み込みに失敗している場合だけ、待たずに再試行する。 */
  function retryNow() {
    if ($('list-retry').hidden || state.loadPromise) {
      return;
    }
    clearRetry();
    void loadMore();
  }

  /**
   * 現在の検索条件から、次のページを読み込む一覧 API のクエリを作る。
   * @returns {URLSearchParams} 一覧 API のクエリ
   */
  function buildItemsQuery() {
    const params = buildConditionQuery();
    params.set('skip', String(state.items.length));
    params.set('take', String(PAGE_SIZE));
    if (state.sort) {
      params.set('sort', state.sort);
      params.set('seed', String(state.seed));
    }
    if (state.reverse) {
      params.set('reverse', 'true');
    }
    if (state.maxId !== null) {
      params.set('maxId', String(state.maxId));
    }
    return params;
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
        image.classList.toggle('transparent', item.isTransparent);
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

  // ---- 並べ替え ----

  /** アプリ本体で定義した並べ替えの条件を読み込み、前回選んだものを選び直す。 */
  async function loadSorts() {
    const saved = readSavedSort();
    state.reverse = saved.reverse;
    updateReverseButton();
    if (state.sortsLoaded) {
      return;
    }
    try {
      const sorts = await fetchJson('/api/sorts');
      const select = $('sort-select');
      for (const sort of sorts) {
        const option = document.createElement('option');
        option.value = sort.id;
        option.textContent = sort.name;
        select.append(option);
      }
      state.sortsLoaded = true;
      // アプリ本体で削除された条件は選べないため、既定の並び順にする
      select.value = sorts.some((x) => x.id === saved.sort) ? saved.sort : '';
    } catch {
      // 読み込めない場合は既定の並び順だけで続ける（ログインが必要な場合は検索で案内する）
    }
  }

  /** @returns {{sort: string, reverse: boolean}} 保存した並べ替えの選択 */
  function readSavedSort() {
    try {
      const saved = JSON.parse(localStorage.getItem(SORT_STORAGE_KEY) ?? '{}');
      return { sort: typeof saved.sort === 'string' ? saved.sort : '', reverse: saved.reverse === true };
    } catch {
      return { sort: '', reverse: false };
    }
  }

  /** 並べ替えの選択を保存する。 */
  function saveSort() {
    try {
      localStorage.setItem(SORT_STORAGE_KEY, JSON.stringify({ sort: $('sort-select').value, reverse: state.reverse }));
    } catch {
      // プライベートブラウズなどで保存できない場合は、この画面の間だけ使う
    }
  }

  /** 逆順のボタンの表示を状態に合わせる。 */
  function updateReverseButton() {
    $('sort-reverse').setAttribute('aria-pressed', String(state.reverse));
  }

  // ---- 絞り込み（タグ・フォルダー・アルバム） ----

  /**
   * 選んだもので絞り込む。フォルダー・アルバム・評価は 1 つだけで、選び直すと置き換える。
   * @param {{kind: string, value: string, label: string}} source 候補や、たどって選んだ項目
   */
  function addFilter(source) {
    const filter = { kind: source.kind, value: source.value, label: source.label };
    if (['folder', 'album', 'rate'].includes(filter.kind)) {
      state[filter.kind] = filter;
    } else if (filter.kind === 'filter') {
      if (!state.filters.some((x) => x.value === filter.value)) {
        state.filters.push(filter);
      }
    } else if (!state.tags.some((x) => x.value === filter.value) && state.tags.length < MAX_TAG_FILTERS) {
      state.tags.push(filter);
    }
    renderFilterChips();
  }

  /**
   * 絞り込みを外して検索し直す。
   * @param {{kind: string, value: string}} filter 外す絞り込み
   */
  function removeFilter(filter) {
    if (['folder', 'album', 'rate'].includes(filter.kind)) {
      state[filter.kind] = null;
    } else if (filter.kind === 'filter') {
      state.filters = state.filters.filter((x) => x.value !== filter.value);
    } else {
      state.tags = state.tags.filter((x) => x.value !== filter.value);
    }
    renderFilterChips();
    search();
  }

  /** 絞り込みのチップを表示する。 */
  function renderFilterChips() {
    const list = $('filter-chips');
    const filters = [state.folder, state.album, state.rate, ...state.filters, ...state.tags].filter(Boolean);
    list.replaceChildren(...filters.map(createFilterChip));
    list.hidden = filters.length === 0;
  }

  /**
   * 絞り込みのチップを作成する。
   * @param {{kind: string, value: string, label: string}} filter 絞り込み
   * @returns {HTMLLIElement} 要素
   */
  function createFilterChip(filter) {
    const chip = document.createElement('li');
    chip.className = 'filter-chip';
    if (filter.kind === 'folder' || filter.kind === 'album') {
      chip.title = filter.value;
    }
    const kind = document.createElement('span');
    kind.className = 'filter-chip-kind';
    // 評価は、文言だけで何の絞り込みか分かる
    kind.textContent = filter.kind === 'rate' ? '' : getKindLabel(filter.kind);
    kind.hidden = !kind.textContent;
    const label = document.createElement('span');
    label.className = 'filter-chip-label';
    label.textContent = filter.label;
    const remove = document.createElement('button');
    remove.type = 'button';
    remove.className = 'filter-chip-remove';
    remove.textContent = '\u2715';
    remove.setAttribute('aria-label', t('RemoveFilter', filter.label));
    remove.addEventListener('click', () => removeFilter(filter));
    chip.append(kind, label, remove);
    return chip;
  }

  /**
   * @param {string} kind 絞り込みの種別（tag / folder / album / filter）
   * @returns {string} 種別の表示名
   */
  function getKindLabel(kind) {
    return t({ folder: 'SuggestFolder', album: 'SuggestAlbum', filter: 'SuggestFilter' }[kind] ?? 'SuggestTag');
  }

  /** フォルダなどをたどる画面を開く。 */
  function openBrowse() {
    // スマートフォンの「戻る」でこの画面だけを閉じられるよう、履歴を 1 つ積む
    history.pushState({ browse: true }, '');
    $('main').inert = true;
    document.body.classList.add('browse-open');
    state.browse.open();
  }

  /**
   * フォルダなどをたどる画面を閉じる。
   * @param {boolean} fromHistory 「戻る」操作で閉じた場合や、開くときに積んだ履歴を置き換える場合は true
   */
  function closeBrowse(fromHistory) {
    if (!state.browse.isOpen()) {
      return;
    }
    state.browse.close();
    $('main').inert = false;
    document.body.classList.remove('browse-open');
    $('browse-open').focus({ preventScroll: true });
    if (!fromHistory && history.state?.browse) {
      history.back();
    }
  }

  /**
   * たどって選んだ項目で絞り込む。
   * @param {{kind: string, value: string, label: string}} filter 絞り込み
   */
  function selectBrowseFilter(filter) {
    const query = buildConditionQuery().toString();
    addFilter(filter);
    if (buildConditionQuery().toString() === query) {
      closeBrowse(false);
      return;
    }
    // 画面を開くときに積んだ履歴を、絞り込んだ後の URL で置き換える
    closeBrowse(true);
    search(true);
  }

  // ---- 検索欄の候補 ----

  /**
   * 入力中の語（最後の空白より後ろ）を取得する。末尾が空白の場合は語を入力していないものとする。
   * @returns {string} 入力中の語
   */
  function getCurrentToken() {
    const value = $('search-input').value;
    if (/\s$/.test(value)) {
      return '';
    }
    const tokens = value.split(/\s+/);
    return tokens[tokens.length - 1];
  }

  /** 入力が止まるのを待って、入力中の語に一致する候補を探す。 */
  function scheduleSuggest() {
    clearTimeout(state.suggestTimer);
    const token = getCurrentToken();
    if (!token) {
      hideSuggestions();
      return;
    }
    state.suggestTimer = setTimeout(() => void loadSuggestions(token), SUGGEST_DELAY);
  }

  /**
   * 候補を読み込んで表示する。
   * @param {string} token 入力中の語
   */
  async function loadSuggestions(token) {
    const request = ++state.suggestRequest;
    try {
      const suggestions = await fetchJson(`/api/suggest?${new URLSearchParams({ q: token })}`);
      // 入力が変わった、または検索を始めた場合は古い応答を捨てる
      if (request !== state.suggestRequest || getCurrentToken() !== token) {
        return;
      }
      showSuggestions(suggestions);
    } catch (e) {
      if (e instanceof UnauthorizedError) {
        showLogin();
      }
      // 候補は補助なので、取得できなくても検索はそのまま使える
    }
  }

  /**
   * 候補を表示する。
   * @param {any[]} suggestions 候補
   */
  function showSuggestions(suggestions) {
    state.suggestions = suggestions;
    state.suggestIndex = -1;
    const list = $('suggest-list');
    list.replaceChildren(...suggestions.map((suggestion, index) => createSuggestionItem(suggestion, index)));
    const visible = suggestions.length > 0 && document.activeElement === $('search-input');
    list.hidden = !visible;
    $('search-input').setAttribute('aria-expanded', String(visible));
    $('search-input').removeAttribute('aria-activedescendant');
  }

  /**
   * 候補の項目を作成する。
   * @param {any} suggestion 候補
   * @param {number} index 候補の位置
   * @returns {HTMLLIElement} 要素
   */
  function createSuggestionItem(suggestion, index) {
    const item = document.createElement('li');
    item.id = `suggest-${index}`;
    item.className = 'suggest-item';
    item.setAttribute('role', 'option');
    item.setAttribute('aria-selected', 'false');
    const kind = document.createElement('span');
    kind.className = 'suggest-kind';
    kind.textContent = getKindLabel(suggestion.kind);
    const text = document.createElement('span');
    text.className = 'suggest-text';
    const label = document.createElement('span');
    label.className = 'suggest-label';
    label.textContent = suggestion.label;
    text.append(label);
    if (suggestion.detail) {
      const detail = document.createElement('span');
      detail.className = 'suggest-detail';
      detail.textContent = suggestion.detail;
      text.append(detail);
    }
    const count = document.createElement('span');
    count.className = 'suggest-count';
    count.textContent = formatNumber(suggestion.count);
    item.append(kind, text, count);
    // 押したときに検索欄からフォーカスが外れて候補が閉じないようにする
    item.addEventListener('mousedown', (event) => event.preventDefault());
    item.addEventListener('click', () => selectSuggestion(index));
    return item;
  }

  /** 候補を閉じる。表示待ちの候補も取り消す。 */
  function hideSuggestions() {
    clearTimeout(state.suggestTimer);
    state.suggestRequest++;
    state.suggestions = [];
    state.suggestIndex = -1;
    const list = $('suggest-list');
    list.hidden = true;
    list.replaceChildren();
    $('search-input').setAttribute('aria-expanded', 'false');
    $('search-input').removeAttribute('aria-activedescendant');
  }

  /**
   * 候補を選び、入力中の語の代わりに絞り込みとして加えて検索する。
   * @param {number} index 候補の位置
   */
  function selectSuggestion(index) {
    const suggestion = state.suggestions[index];
    if (!suggestion) {
      return;
    }
    const input = $('search-input');
    const token = getCurrentToken();
    if (token) {
      input.value = input.value.slice(0, input.value.length - token.length).trimEnd();
    }
    addFilter(suggestion);
    search();
  }

  /**
   * 矢印キーで選んでいる候補を移動する。
   * @param {number} delta 移動量（-1 または 1）
   */
  function moveSuggestion(delta) {
    const count = state.suggestions.length;
    if (count === 0) {
      return;
    }
    // -1（どれも選んでいない状態）を含めて循環させる
    state.suggestIndex = (state.suggestIndex + delta + count + 2) % (count + 1) - 1;
    const items = $('suggest-list').children;
    for (let i = 0; i < items.length; i++) {
      items[i].setAttribute('aria-selected', String(i === state.suggestIndex));
    }
    const input = $('search-input');
    if (state.suggestIndex >= 0) {
      input.setAttribute('aria-activedescendant', `suggest-${state.suggestIndex}`);
      items[state.suggestIndex].scrollIntoView({ block: 'nearest' });
    } else {
      input.removeAttribute('aria-activedescendant');
    }
  }

  /**
   * 検索欄でのキー操作（候補の選択）を処理する。
   * @param {KeyboardEvent} event キーイベント
   */
  function onSearchKeyDown(event) {
    // 変換中の確定などは候補の操作として扱わない
    if (event.isComposing || $('suggest-list').hidden) {
      return;
    }
    if (event.key === 'ArrowDown' || event.key === 'ArrowUp') {
      event.preventDefault();
      moveSuggestion(event.key === 'ArrowDown' ? 1 : -1);
    } else if (event.key === 'Enter' && state.suggestIndex >= 0) {
      event.preventDefault();
      selectSuggestion(state.suggestIndex);
    } else if (event.key === 'Escape') {
      hideSuggestions();
    }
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
    // 後ろの一覧にフォーカスが移らないようにする
    $('main').inert = true;
    document.body.classList.add('viewer-open');
    setBarsHidden(false);
    showItem(index);
    // 一覧から選んで開いた項目は、すぐに知らせる
    scheduleViewReport(state.items[index], 0);
    $('viewer').focus({ preventScroll: true });
  }

  /**
   * 表示画面を閉じる。
   * @param {boolean} fromHistory 「戻る」操作で閉じた場合は true
   */
  function closeViewer(fromHistory) {
    if ($('viewer').hidden) {
      return;
    }
    const lastIndex = state.viewerIndex;
    clearTimeout(state.viewReportTimer);
    closeReader();
    state.track.cancel();
    state.gestures.reset();
    closeInfo();
    stopSlideshow();
    clearSlides();
    $('viewer').hidden = true;
    $('main').inert = false;
    document.body.classList.remove('viewer-open');
    state.viewerIndex = -1;
    revealTile(lastIndex);
    if (!fromHistory && history.state && history.state.viewer) {
      history.go(history.state.reader ? -2 : -1);
    }
  }

  /**
   * 最後に見た項目が一覧のどこにあるか分かるよう、画面の外にある場合は見える位置までスクロールし、フォーカスを移す。
   * @param {number} index 項目の位置
   */
  function revealTile(index) {
    const button = $('grid').children[index]?.firstElementChild;
    if (!button) {
      return;
    }
    const rect = button.getBoundingClientRect();
    if (rect.top < document.querySelector('.toolbar').getBoundingClientRect().bottom || rect.bottom > window.innerHeight) {
      button.scrollIntoView({ block: 'center' });
    }
    button.focus({ preventScroll: true });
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
    scheduleViewReport(item, VIEW_REPORT_DELAY);
    state.gestures.reset();
    $('viewer-title').textContent = item.name;
    if (item.openMode !== 'image') {
      stopSlideshow();
      setBarsHidden(false);
    }
    closeMenu();
    renderSlides();
    if (state.isSlideshow) {
      void scheduleNextSlide();
    }
    renderControls();
    if (!$('viewer-info-panel').hidden) {
      void loadInfo();
    }
    if (index >= state.items.length - PREFETCH_DISTANCE) {
      void loadMore();
    }
  }

  /**
   * 項目を開いたことを、少し待ってから履歴に記録してもらう。待っている間に別の項目へ移った場合は記録しない。
   * @param {any} item 項目
   * @param {number} delay 待つ時間（ミリ秒）
   */
  function scheduleViewReport(item, delay) {
    clearTimeout(state.viewReportTimer);
    if (!item) {
      return;
    }
    state.viewReportTimer = setTimeout(() => {
      // 記録できなくても表示には影響しないため、失敗は無視する
      fetch(`/api/items/${item.id}/view`, { method: 'POST', credentials: 'same-origin', keepalive: true, headers: { 'Content-Type': 'application/json' }, body: '{}' }).catch(() => {});
    }, delay);
  }

  /** 表示中の項目と前後の項目を表示画面に並べる。前後の画像は、表示中の画像を読み終えてから先に読み込む。 */
  function renderSlides() {
    const index = state.viewerIndex;
    $('viewer-prev').disabled = index <= 0;
    $('viewer-next').disabled = index >= state.items.length - 1 && state.completed;

    const slides = new Map();
    for (const i of [index, index - 1, index + 1]) {
      const item = state.items[i];
      if (!item) {
        continue;
      }
      const isCurrent = i === index;
      const existing = state.slides.get(i);
      // 画像は前後の項目として読み込んだものをそのまま使う。動画などは、表示中かどうかで中身が違うため作り直す。
      // 読み込みに失敗した画像も、通信が戻ったあとに表示できるよう作り直す
      const isReusable = existing && !existing.hasFailed() && (item.openMode === 'image' || existing.isCurrent === isCurrent);
      const slide = isReusable ? existing : createSlide(item, isCurrent);
      slide.isCurrent = isCurrent;
      slide.element.style.left = `${(i - index) * 100}%`;
      slide.element.toggleAttribute('inert', !isCurrent);
      slides.set(i, slide);
    }
    for (const [i, slide] of state.slides) {
      if (slides.get(i) !== slide) {
        removeSlide(slide);
      }
    }
    state.slides = slides;
    for (const slide of slides.values()) {
      if (!slide.element.isConnected) {
        $('viewer-track').append(slide.element);
      }
    }
    void loadSlides();
  }

  /** 表示中の画像を読み込み、終わったら前後の画像を読み込む。 */
  async function loadSlides() {
    const slides = state.slides;
    await slides.get(state.viewerIndex)?.load();
    if (slides !== state.slides) {
      return;
    }
    for (const slide of slides.values()) {
      if (!slide.isCurrent) {
        void slide.load();
      }
    }
  }

  /**
   * 項目を表示する枠を作成する。
   * @param {any} item 項目
   * @param {boolean} isCurrent 表示中の項目の場合は true。前後の項目の場合は false（動画などは静止画だけを出す）
   * @returns {{element: HTMLElement, isCurrent: boolean, load: () => Promise<void>, hasFailed: () => boolean}} 枠と、中身を読み込む関数、読み込みに失敗したかどうかを返す関数
   */
  function createSlide(item, isCurrent) {
    const element = document.createElement('div');
    element.className = 'viewer-slide';
    if (item.openMode === 'image') {
      const { image, load, hasFailed } = createImageContent(item);
      element.append(image);
      return { element, isCurrent, load, hasFailed };
    }
    element.classList.add('inset');
    if (!isCurrent) {
      element.append(createFileContent(item, ''));
    } else if (item.openMode === 'video' || item.openMode === 'stream') {
      element.append(createVideoContent(item));
    } else if (item.openMode === 'pages') {
      element.append(createPagesContent(item));
    } else {
      element.append(createFileContent(item, t('UnsupportedFile')));
    }
    return { element, isCurrent, load: () => Promise.resolve(), hasFailed: () => false };
  }

  /**
   * 枠を取り除く。動画は、画面から消えた後も再生や読み込みを続けないよう止める。
   * @param {{element: HTMLElement}} slide 枠
   */
  function removeSlide(slide) {
    const video = slide.element.querySelector('video');
    if (video) {
      state.playbacks.get(video)?.dispose();
      state.playbacks.delete(video);
      video.pause();
      video.removeAttribute('src');
      video.load();
    }
    // 続けてめくったときに、通り過ぎた画像の読み込みで表示中の画像を待たせない
    slide.element.querySelector('.viewer-image')?.removeAttribute('src');
    slide.element.remove();
  }

  /** 表示画面に置いている枠をすべて取り除く。 */
  function clearSlides() {
    state.slides.forEach(removeSlide);
    state.slides = new Map();
  }

  /**
   * 画像を表示する要素を作成する。読み込みを終えるまではサムネイルを出し、表示できない場合は大きいサムネイルに切り替える。
   * @param {any} item 項目
   * @returns {{image: HTMLImageElement, load: () => Promise<void>, hasFailed: () => boolean}} 要素と、画像を読み込む関数（読み終えるか失敗すると完了する）、読み込みに失敗したかどうかを返す関数
   */
  function createImageContent(item) {
    const image = document.createElement('img');
    image.className = 'viewer-image';
    image.alt = '';
    image.draggable = false;
    if (item.hasThumbnail) {
      image.style.backgroundImage = `url("/api/items/${item.id}/thumbnail")`;
    }
    let hasFailed = false;
    let loading = null;
    const load = () => {
      loading ??= new Promise((resolve) => {
        image.addEventListener('load', () => {
          // 透過画像の後ろにサムネイルが見えないようにする
          image.style.backgroundImage = '';
          image.classList.toggle('transparent', item.isTransparent);
          image.alt = item.name;
          resolve();
        });
        image.addEventListener('viewererror', resolve, { once: true });
        image.src = `/api/items/${item.id}/image`;
      });
      return loading;
    };
    image.addEventListener('error', () => {
      hasFailed = true;
      if (item.hasThumbnail && !image.dataset.fallback) {
        image.dataset.fallback = '1';
        image.src = `/api/items/${item.id}/thumbnail?large=true`;
        return;
      }
      image.replaceWith(createMessage(t('ImageLoadFailed')));
      image.dispatchEvent(new Event('viewererror'));
    });
    return { image, load, hasFailed: () => hasFailed };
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
    applyPlaybackRate(video);
    video.addEventListener('playing', () => updateVideoBars());
    video.addEventListener('pause', () => updateVideoBars());
    video.addEventListener('pointerup', () => {
      if (!video.paused) {
        updateVideoBars(true);
      }
    });
    if (item.hasThumbnail) {
      video.poster = `/api/items/${item.id}/thumbnail?large=true`;
    }
    const canStream = Boolean(item.streamUrl) && canPlayHls(video);
    if (item.openMode === 'stream' && !canStream) {
      return createFileContent(item, t('UnsupportedVideo'));
    }
    const playback = trackPlayback(video, {
      url: `/api/items/${item.id}/playback`,
      fetchJson,
      onResume: (seconds) => showToast(t('ResumedFormat', formatDuration(seconds))),
    });
    state.playbacks.set(video, playback);
    const showUnsupported = () => {
      // 枠を取り除くときに src を外したことによるエラーは無視する
      if (video.isConnected && video.hasAttribute('src')) {
        state.playbacks.delete(video);
        video.replaceWith(createFileContent(item, t('UnsupportedVideo')));
        renderControls();
      }
    };

    if (item.openMode === 'stream') {
      // 開いただけで変換が始まらないよう、再生されるまで読み込まない
      video.preload = 'none';
      video.src = item.streamUrl;
      video.addEventListener('error', showUnsupported);
      return video;
    }

    let streaming = false;
    // MP4 などでもコーデックによっては再生できないため、変換しながらの再生に切り替える
    const switchToStream = () => {
      if (!video.hasAttribute('src')) {
        return;
      }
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
      image.classList.toggle('transparent', item.isTransparent);
      image.alt = '';
      image.src = `/api/items/${item.id}/thumbnail?large=true`;
      container.append(image);
    }
    if (message) {
      container.append(createMessage(message), createFileActions(item));
    }
    return container;
  }

  /**
   * ページをめくって読むファイルの、表紙と読み始めるボタンを作成する。
   * @param {any} item 項目
   * @returns {HTMLElement} 要素
   */
  function createPagesContent(item) {
    const container = createFileContent(item, '');
    const button = document.createElement('button');
    button.type = 'button';
    button.className = 'primary-button viewer-read';
    button.textContent = t('Read');
    button.addEventListener('click', () => void openReader(item, container, button));
    container.append(button);
    return container;
  }

  /**
   * ページをめくって読む画面を開く。読めないファイルの場合は、ダウンロードなどの案内に切り替える。
   * @param {any} item 項目
   * @param {HTMLElement} container 表紙の要素
   * @param {HTMLButtonElement} button 読み始めるボタン
   */
  async function openReader(item, container, button) {
    button.disabled = true;
    button.textContent = t('Loading');
    let count = 0;
    try {
      ({ count } = await fetchJson(`/api/items/${item.id}/pages`));
    } catch (e) {
      if (e instanceof UnauthorizedError) {
        showLogin();
        return;
      }
      if (e instanceof TypeError) {
        // 接続できない場合は、もう一度押せるように戻す
        showToast(t('LoadFailed'));
        count = -1;
      }
    }
    button.disabled = false;
    button.textContent = t('Read');
    // 待っている間に閉じたり、別の項目へ移ったりした場合は何もしない
    if (count < 0 || !container.isConnected || state.items[state.viewerIndex] !== item) {
      return;
    }
    if (count === 0) {
      container.replaceWith(createFileContent(item, t('UnsupportedFile')));
      return;
    }
    closeMenu();
    closeInfo();
    // スマートフォンの「戻る」で表紙に戻れるよう、履歴を 1 つ積む
    history.pushState({ viewer: true, reader: true }, '');
    setViewerInert(true);
    state.reader.open(item, count);
  }

  /** ページをめくって読む画面を閉じ、表紙に戻る。 */
  function closeReader() {
    if (!state.reader.isOpen()) {
      return;
    }
    state.reader.close();
    setViewerInert(false);
    $('viewer').focus({ preventScroll: true });
  }

  /**
   * ページをめくって読む画面の後ろにフォーカスが移らないようにする。
   * @param {boolean} inert 移らないようにする場合は true
   */
  function setViewerInert(inert) {
    for (const element of document.querySelectorAll('#viewer > header, #viewer > footer, #viewer-body')) {
      element.inert = inert;
    }
  }

  /**
   * ブラウザで表示できないファイルに対する操作のボタンを作成する。
   * @param {any} item 項目
   * @returns {HTMLElement} 要素
   */
  function createFileActions(item) {
    const actions = document.createElement('div');
    actions.className = 'viewer-actions';
    if (canOpenFile(item)) {
      actions.append(createOpenLink(item));
    }
    actions.append(createDownloadLink(item));
    if (item.mediaType === 'video') {
      actions.append(createCopyButton(item));
    }
    return actions;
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
   * ブラウザーの別のタブで開ける項目かどうかを判定する。アーカイブは開いてもダウンロードになるため除く。
   * @param {any} item 項目
   * @returns {boolean} 開ける場合は true
   */
  function canOpenFile(item) {
    return item.mediaType === 'pdf' || (item.openMode === 'file' && item.mediaType !== 'archive');
  }

  /** 下のバーに、一覧の中での位置を表示する。スライドショーと動画では、代わりにそれぞれの操作を表示する。 */
  function renderControls() {
    if (state.isSlideshow) {
      $('viewer-controls').replaceChildren(createSlideshowStopButton(), createSlideshowIntervalSelect());
      return;
    }
    if (getCurrentVideo()) {
      $('viewer-controls').replaceChildren(createSkipButton(-1), createSpeedSelect(), createSkipButton(1));
      return;
    }
    const position = document.createElement('p');
    position.className = 'viewer-position';
    position.textContent = `${formatNumber(state.viewerIndex + 1)} / ${formatNumber(state.totalCount)}`;
    $('viewer-controls').replaceChildren(position);
  }

  /** @returns {HTMLVideoElement|null} 表示中の動画。動画を表示していない場合は null */
  function getCurrentVideo() {
    return state.slides.get(state.viewerIndex)?.element.querySelector('video') ?? null;
  }

  /**
   * 動画を少し戻す、または進めるボタンを作成する。
   * @param {number} direction 戻す場合は -1、進める場合は 1
   * @returns {HTMLButtonElement} ボタン
   */
  function createSkipButton(direction) {
    const label = t(direction < 0 ? 'SkipBack' : 'SkipForward');
    const button = document.createElement('button');
    button.type = 'button';
    button.className = 'action-button';
    button.textContent = `${direction < 0 ? '\u2212' : '+'}${SKIP_SECONDS}`;
    button.setAttribute('aria-label', label);
    button.title = label;
    button.addEventListener('click', () => {
      const video = getCurrentVideo();
      // 再生を始める前で動画の長さが分からない間は、移動できない
      if (video && Number.isFinite(video.duration)) {
        video.currentTime = Math.min(Math.max(video.currentTime + direction * SKIP_SECONDS, 0), video.duration);
      }
      updateVideoBars(true);
    });
    return button;
  }

  /** @returns {HTMLSelectElement} 動画の再生速度の選択 */
  function createSpeedSelect() {
    const select = document.createElement('select');
    select.className = 'viewer-select';
    select.setAttribute('aria-label', t('PlaybackSpeed'));
    for (const rate of PLAYBACK_RATES) {
      select.append(new Option(`${formatNumber(rate)}\u00D7`, String(rate)));
    }
    select.value = String(state.playbackRate);
    select.addEventListener('change', () => {
      state.playbackRate = Number(select.value);
      const video = getCurrentVideo();
      if (video) {
        applyPlaybackRate(video);
      }
      updateVideoBars(true);
    });
    return select;
  }

  /**
   * 選んでいる再生速度を動画に反映する。
   * @param {HTMLVideoElement} video 動画の要素
   */
  function applyPlaybackRate(video) {
    // 読み込み直すと既定の速度に戻るため、既定の速度も合わせる
    video.defaultPlaybackRate = state.playbackRate;
    video.playbackRate = state.playbackRate;
  }

  /**
   * 高さの足りない画面では、動画の再生中だけ上下のバーを隠して映像を広く見せる。
   * @param {boolean} [showBriefly] バーをいったん出し、しばらくしてから隠す場合は true
   */
  function updateVideoBars(showBriefly = false) {
    clearTimeout(state.videoBarsTimer);
    const video = getCurrentVideo();
    if (!video) {
      return;
    }
    const shouldHide = !video.paused && SHORT_SCREEN.matches;
    setBarsHidden(shouldHide && !showBriefly);
    if (shouldHide && showBriefly) {
      state.videoBarsTimer = setTimeout(() => updateVideoBars(), VIDEO_BARS_DURATION);
    }
  }

  /** 「その他の操作」のメニューを開閉する。 */
  function toggleMenu() {
    if (!$('viewer-menu').hidden) {
      closeMenu();
      return;
    }
    $('viewer-menu').replaceChildren(...createMenuItems(state.items[state.viewerIndex]));
    $('viewer-menu').hidden = false;
    $('viewer-more').setAttribute('aria-expanded', 'true');
  }

  /** 「その他の操作」のメニューを閉じる。 */
  function closeMenu() {
    $('viewer-menu').hidden = true;
    $('viewer-more').setAttribute('aria-expanded', 'false');
  }

  /**
   * 「その他の操作」のメニューの項目を作成する。
   * @param {any} item 表示中の項目
   * @returns {HTMLElement[]} メニューの項目
   */
  function createMenuItems(item) {
    const items = [];
    if (item.openMode === 'image' && !state.isSlideshow) {
      items.push(createSlideshowButton());
    }
    if (canOpenFile(item)) {
      items.push(createOpenLink(item));
    }
    items.push(createDownloadLink(item));
    if (item.mediaType === 'video') {
      items.push(createCopyButton(item));
    }
    for (const element of items) {
      element.className = 'viewer-menu-item';
    }
    return items;
  }

  /**
   * ファイルを別のタブで開くリンクを作成する。
   * @param {any} item 項目
   * @returns {HTMLAnchorElement} 要素
   */
  function createOpenLink(item) {
    const link = document.createElement('a');
    link.className = 'action-button';
    link.textContent = t('OpenFile');
    link.href = `/api/items/${item.id}/file`;
    link.target = '_blank';
    link.rel = 'noopener';
    return link;
  }

  /**
   * ファイルをダウンロードするリンクを作成する。
   * @param {any} item 項目
   * @returns {HTMLAnchorElement} 要素
   */
  function createDownloadLink(item) {
    const link = document.createElement('a');
    link.className = 'action-button';
    link.textContent = t('Download');
    link.href = `/api/items/${item.id}/file?download=true`;
    link.setAttribute('download', '');
    return link;
  }

  /**
   * 外部プレイヤー用の URL をコピーするボタンを作成する。
   * @param {any} item 項目
   * @returns {HTMLButtonElement} 要素
   */
  function createCopyButton(item) {
    const button = document.createElement('button');
    button.type = 'button';
    button.className = 'action-button';
    button.textContent = t('CopyExternalUrl');
    button.addEventListener('click', () => copyExternalUrl(item, button));
    return button;
  }

  // ---- スライドショー ----

  /** 表示中の写真からスライドショーを始める。 */
  function startSlideshow() {
    state.isSlideshow = true;
    closeMenu();
    closeInfo();
    renderControls();
    setBarsHidden(true);
    void requestWakeLock();
    void scheduleNextSlide();
  }

  /** スライドショーを終了する。 */
  function stopSlideshow() {
    if (!state.isSlideshow) {
      return;
    }
    state.isSlideshow = false;
    clearTimeout(state.slideshowTimer);
    releaseWakeLock();
    renderControls();
  }

  /** 表示中の写真を読み終えてから、選んだ間隔の後に次の写真へ進める。 */
  async function scheduleNextSlide() {
    clearTimeout(state.slideshowTimer);
    const index = state.viewerIndex;
    await state.slides.get(index)?.load();
    if (!state.isSlideshow || state.viewerIndex !== index) {
      return;
    }
    clearTimeout(state.slideshowTimer);
    state.slideshowTimer = setTimeout(() => void showNextSlide(), readSlideshowInterval() * 1000);
  }

  /** 次の写真へ進む。触れている間、拡大している間、画面を見ていない間は進めない。 */
  async function showNextSlide() {
    const index = state.viewerIndex;
    const canAdvance = !state.gestures.isActive() && document.visibilityState === 'visible' && $('viewer-menu').hidden;
    const next = canAdvance ? await findNextImage(index) : index;
    if (!state.isSlideshow || state.viewerIndex !== index) {
      return;
    }
    if (next === index) {
      void scheduleNextSlide();
    } else {
      showItem(next);
    }
  }

  /**
   * 次の写真を探す。動画などは飛ばし、最後まで進んだら先頭に戻る。
   * @param {number} index 今の位置
   * @returns {Promise<number>} 次の写真の位置。ほかに写真がない場合や、続きを読み込めない場合は今の位置
   */
  async function findNextImage(index) {
    for (let i = index + 1; ; i++) {
      if (i >= state.items.length && !state.completed) {
        await loadMore();
        if (i >= state.items.length && !state.completed) {
          return index;
        }
      }
      if (i >= state.items.length) {
        const first = state.items.findIndex((x) => x.openMode === 'image');
        return first < 0 ? index : first;
      }
      if (state.items[i].openMode === 'image') {
        return i;
      }
    }
  }

  /** @returns {number} 次の写真へ進むまでの秒数 */
  function readSlideshowInterval() {
    let saved = Number.NaN;
    try {
      saved = Number(localStorage.getItem(SLIDESHOW_STORAGE_KEY));
    } catch {
      // 保存した値を読めない場合は既定値を使う
    }
    return SLIDESHOW_INTERVALS.includes(saved) ? saved : DEFAULT_SLIDESHOW_INTERVAL;
  }

  /** @returns {HTMLButtonElement} スライドショーを始めるボタン */
  function createSlideshowButton() {
    const button = document.createElement('button');
    button.type = 'button';
    button.textContent = t('Slideshow');
    button.addEventListener('click', startSlideshow);
    return button;
  }

  /** @returns {HTMLButtonElement} スライドショーを終了するボタン */
  function createSlideshowStopButton() {
    const button = document.createElement('button');
    button.type = 'button';
    button.className = 'action-button';
    // 狭い画面では文言が収まらない言語があるため、記号で表す
    button.textContent = '\u25A0';
    button.setAttribute('aria-label', t('SlideshowStop'));
    button.title = t('SlideshowStop');
    button.addEventListener('click', stopSlideshow);
    return button;
  }

  /** @returns {HTMLSelectElement} スライドショーの間隔の選択 */
  function createSlideshowIntervalSelect() {
    const format = new Intl.NumberFormat(state.strings.LanguageTag || undefined, { style: 'unit', unit: 'second', unitDisplay: 'short' });
    const select = document.createElement('select');
    select.className = 'viewer-select';
    select.setAttribute('aria-label', t('SlideshowInterval'));
    for (const seconds of SLIDESHOW_INTERVALS) {
      select.append(new Option(format.format(seconds), String(seconds)));
    }
    select.value = String(readSlideshowInterval());
    select.addEventListener('change', () => {
      try {
        localStorage.setItem(SLIDESHOW_STORAGE_KEY, select.value);
      } catch {
        // 保存できない場合は既定値のまま続ける
      }
      void scheduleNextSlide();
    });
    return select;
  }

  /** スライドショーの間、端末の画面が消えないようにする。HTTPS で開いている場合だけ使える。 */
  async function requestWakeLock() {
    try {
      const wakeLock = await navigator.wakeLock?.request('screen');
      if (state.isSlideshow) {
        state.wakeLock = wakeLock ?? null;
      } else {
        await wakeLock?.release();
      }
    } catch {
      // 使えない場合や電池が少ない場合は、端末の設定どおりに画面が消える
    }
  }

  /** 画面が消えないようにするのをやめる。 */
  function releaseWakeLock() {
    void state.wakeLock?.release().catch(() => {});
    state.wakeLock = null;
  }

  // ---- 情報 ----

  /** 「情報」を開閉する。開いたまま前後の項目へ移ると、その項目の情報に変わる。 */
  function toggleInfo() {
    const isOpen = $('viewer-info-panel').hidden;
    closeMenu();
    if (isOpen) {
      $('viewer-info-panel').hidden = false;
      $('viewer-info').setAttribute('aria-expanded', 'true');
      void loadInfo();
    } else {
      closeInfo();
    }
  }

  /** 「情報」を閉じる。 */
  function closeInfo() {
    $('viewer-info-panel').hidden = true;
    $('viewer-info').setAttribute('aria-expanded', 'false');
  }

  /** 表示中の項目の情報を読み込んで表示する。 */
  async function loadInfo() {
    const item = state.items[state.viewerIndex];
    $('viewer-info-panel').scrollTop = 0;
    renderInfo(item, null);
    try {
      const info = await fetchJson(`/api/items/${item.id}/info`);
      if (state.items[state.viewerIndex] === item) {
        renderInfo(item, info);
      }
    } catch (e) {
      if (e instanceof UnauthorizedError) {
        showLogin();
      }
      // 一覧で読み込み済みの情報だけを表示したままにする
    }
  }

  /**
   * 情報を表示する。分からない項目は行ごと省く。
   * @param {any} item 項目
   * @param {any} info 詳しい情報。読み込み中の場合は null
   */
  function renderInfo(item, info) {
    const rows = [
      ['InfoTakenTime', formatDateTime(info?.takenTime)],
      ['InfoRating', info?.rate > 0 ? '\u2605'.repeat(info.rate) : ''],
      ['InfoTags', info?.tags.length > 0 ? createInfoTags(info.tags) : ''],
      ['InfoCamera', info?.camera],
      ['InfoLens', info?.lens],
      ['InfoResolution', item.width > 0 && item.height > 0 ? `${item.width} \u00d7 ${item.height}` : ''],
      ['InfoDuration', typeof item.duration === 'number' ? formatDuration(item.duration) : ''],
      ['InfoFileSize', formatFileSize(item.fileSize)],
      ['InfoModifiedTime', formatDateTime(info?.modifiedTime)],
      ['InfoFolder', info?.folderPath],
    ];
    $('viewer-info-list').replaceChildren(...rows.filter(([, value]) => value).flatMap(([name, value]) => {
      const term = document.createElement('dt');
      term.textContent = getInfoLabel(name);
      const description = document.createElement('dd');
      description.append(value);
      return [term, description];
    }));
  }

  /**
   * @param {string} name 情報の項目の名前
   * @returns {string} 表示名
   */
  function getInfoLabel(name) {
    // タグとフォルダーは、検索欄の候補と同じ文言を使う
    return name === 'InfoTags' ? t('SuggestTag') : name === 'InfoFolder' ? t('SuggestFolder') : t(name);
  }

  /**
   * タグ名の並びを作成する。
   * @param {string[]} tags タグ名
   * @returns {HTMLElement} 要素
   */
  function createInfoTags(tags) {
    const container = document.createElement('div');
    container.className = 'viewer-info-tags';
    container.append(...tags.map((name) => {
      const tag = document.createElement('span');
      tag.className = 'viewer-info-tag';
      tag.textContent = name;
      return tag;
    }));
    return container;
  }

  /**
   * 日時を表示言語の書式で文字列にする。
   * @param {string|null|undefined} value 日時（PC の時刻で、時差を含まない）
   * @returns {string} 書式化した日時。値がない場合は空文字
   */
  function formatDateTime(value) {
    if (!value) {
      return '';
    }
    // 時差が付いていても、PC に保存されている時刻のまま表示する
    const date = new Date(value.replace(/(Z|[+-]\d{2}:\d{2})$/, ''));
    if (Number.isNaN(date.getTime())) {
      return '';
    }
    try {
      return date.toLocaleString(state.strings.LanguageTag || undefined, { dateStyle: 'medium', timeStyle: 'short' });
    } catch {
      return date.toLocaleString();
    }
  }

  /**
   * ファイルサイズを表示言語の書式で文字列にする。
   * @param {number} bytes バイト数
   * @returns {string} 書式化したファイルサイズ
   */
  function formatFileSize(bytes) {
    const units = ['byte', 'kilobyte', 'megabyte', 'gigabyte', 'terabyte'];
    let value = bytes;
    let index = 0;
    while (value >= 1024 && index < units.length - 1) {
      value /= 1024;
      index++;
    }
    const options = { style: 'unit', unit: units[index], unitDisplay: 'short', maximumFractionDigits: index > 1 ? 1 : 0 };
    try {
      return new Intl.NumberFormat(state.strings.LanguageTag || undefined, options).format(value);
    } catch {
      return new Intl.NumberFormat(undefined, options).format(value);
    }
  }

  /** 表示画面のタップを処理する。写真では上下のバーを表示するか隠し、ページをめくって読むファイルでは読み始める。 */
  function onViewerTap() {
    if (!$('viewer-menu').hidden) {
      closeMenu();
      return;
    }
    if (!$('viewer-info-panel').hidden) {
      closeInfo();
      return;
    }
    if (state.items[state.viewerIndex]?.openMode === 'pages') {
      // 小さいボタンを狙わなくても読み始められるようにする
      state.slides.get(state.viewerIndex)?.element.querySelector('.viewer-read')?.click();
      return;
    }
    const isImage = state.items[state.viewerIndex]?.openMode === 'image';
    setBarsHidden(isImage && !$('viewer').classList.contains('bars-hidden'));
  }

  /**
   * 上下のバーを隠すかどうかを設定する。
   * @param {boolean} hidden 隠す場合は true
   */
  function setBarsHidden(hidden) {
    $('viewer').classList.toggle('bars-hidden', hidden);
  }

  /**
   * 外部プレイヤー（VLC 等）で開くための URL をコピーする。
   * LAN 内の http では Clipboard API が使えないことがあるため、使えない場合は選択状態の入力欄を表示して手動でコピーしてもらう。
   * @param {any} item 項目
   * @param {HTMLElement} button 押したボタン。手動でコピーする入力欄をこの後ろに表示する
   */
  async function copyExternalUrl(item, button) {
    const url = new URL(item.externalUrl, location.origin).href;
    if (navigator.clipboard && window.isSecureContext) {
      try {
        await navigator.clipboard.writeText(url);
        closeMenu();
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
    button.after(input);
    input.select();
    let copied = false;
    try {
      copied = document.execCommand('copy');
    } catch {
      copied = false;
    }
    if (copied) {
      input.remove();
      closeMenu();
      showToast(t('CopyExternalUrlDone'));
    } else {
      showToast(t('CopyExternalUrlManual'));
    }
  }

  /**
   * 表示画面の上部に短い通知を表示する。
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
    const from = state.viewerIndex;
    const next = from + delta;
    if (next < 0) {
      return;
    }
    if (next >= state.items.length) {
      if (state.completed) {
        return;
      }
      retryNow();
      await loadMore();
      // 待っている間に閉じたり、別の項目へ移ったりした場合は何もしない
      if ($('viewer').hidden || state.viewerIndex !== from) {
        return;
      }
      if (next >= state.items.length) {
        if (state.retryTimer) {
          showToast(t('LoadFailed'));
        }
        return;
      }
    }
    showItem(next);
  }

  /** 指の操作で、前後の項目への移動と画像の拡大ができるようにする。 */
  function setupViewerGestures() {
    state.track = setupTrack($('viewer-track'), (target) => {
      if (!$('viewer').hidden) {
        showItem(target);
      }
    });
    state.gestures = setupGestures($('viewer-body'), {
      getImage: () => state.slides.get(state.viewerIndex)?.element.querySelector('.viewer-image') ?? null,
      canSwipe: (delta) => !(delta < 0 ? $('viewer-prev') : $('viewer-next')).disabled,
      onStart: state.track.finish,
      onDrag: state.track.drag,
      onSwipe: animateSwipe,
      onTap: onViewerTap,
    });
  }

  /**
   * 指を離した位置から、前後の項目または元の位置まで動かす。
   * @param {number} delta 移動量（-1 または 1）。元の位置へ戻す場合は 0
   */
  function animateSwipe(delta) {
    const isLoaded = delta !== 0 && Boolean(state.items[state.viewerIndex + delta]);
    // 次の項目をまだ読み込んでいない場合は、元の位置へ戻してから読み込みを待つ
    state.track.animate(delta, isLoaded ? state.viewerIndex + delta : null);
    if (delta !== 0 && !isLoaded) {
      void move(delta);
    }
  }

  // ---- 初期化 ----

  /** 画面を初期化する。 */
  async function initialize() {
    // 表示画面を閉じたときのスクロール位置は revealTile で決めるため、「戻る」でブラウザーが元の位置へ戻さないようにする
    history.scrollRestoration = 'manual';
    state.strings = readEmbeddedStrings();
    if (!state.strings) {
      try {
        state.strings = await fetchJson('/api/strings');
      } catch {
        state.strings = {};
      }
    }
    applyStrings();

    $('login-form').addEventListener('submit', onLoginSubmit);
    $('search-form').addEventListener('submit', (event) => {
      event.preventDefault();
      $('search-input').blur();
      search();
    });
    state.browse = setupBrowse({
      t,
      formatNumber,
      fetchJson,
      onSelect: selectBrowseFilter,
      onClose: () => closeBrowse(false),
      onError: (error) => {
        if (!(error instanceof UnauthorizedError)) {
          return false;
        }
        showLogin();
        return true;
      },
    });
    $('browse-open').addEventListener('click', openBrowse);
    // 閉じるボタンでも「戻る」と同じ順に閉じ、開くときに積んだ履歴を残さないようにする
    state.reader = setupReader({ t, formatNumber, showToast, onClose: () => history.back() });
    $('type-select').addEventListener('change', () => search());
    $('search-input').addEventListener('input', scheduleSuggest);
    $('search-input').addEventListener('keydown', onSearchKeyDown);
    $('search-input').addEventListener('blur', hideSuggestions);
    $('sort-select').addEventListener('change', () => {
      saveSort();
      search();
    });
    $('sort-reverse').addEventListener('click', () => {
      state.reverse = !state.reverse;
      updateReverseButton();
      saveSort();
      search();
    });
    $('list-retry').addEventListener('click', retryNow);
    window.addEventListener('online', retryNow);
    document.addEventListener('visibilitychange', () => {
      if (document.visibilityState === 'hidden') {
        // 画面を閉じるときも、スマートフォンでは最後にこのイベントだけが届く
        state.playbacks.forEach((x) => x.suspend());
      } else {
        retryNow();
        if (state.isSlideshow) {
          // 別のアプリへ切り替えると、画面が消えないようにする指定が外れるため
          void requestWakeLock();
        }
      }
    });
    SHORT_SCREEN.addEventListener('change', () => updateVideoBars());
    $('viewer-close').addEventListener('click', () => closeViewer(false));
    $('viewer-info').addEventListener('click', toggleInfo);
    $('viewer-info-close').addEventListener('click', closeInfo);
    $('viewer-more').addEventListener('click', toggleMenu);
    $('viewer-prev').addEventListener('click', () => move(-1));
    $('viewer-next').addEventListener('click', () => move(1));
    window.addEventListener('popstate', () => void onPopState());
    document.addEventListener('keydown', (event) => {
      if ($('viewer').hidden || state.reader.isOpen()) {
        return;
      }
      // キーボードで操作するときは、選んでいるボタンが見えるようにバーを出す
      if (event.key === 'Tab') {
        setBarsHidden(false);
      }
      if (event.key === 'Escape') {
        if (!$('viewer-menu').hidden) {
          closeMenu();
          $('viewer-more').focus();
        } else if (!$('viewer-info-panel').hidden) {
          closeInfo();
          $('viewer-info').focus();
        } else {
          closeViewer(false);
        }
      } else if (event.key === 'ArrowLeft') {
        void move(-1);
      } else if (event.key === 'ArrowRight') {
        void move(1);
      }
    });
    setupViewerGestures();
    new IntersectionObserver((entries) => {
      if (entries.some((entry) => entry.isIntersecting)) {
        void loadMore();
      }
    }, { rootMargin: '600px 0px' }).observe($('sentinel'));

    try {
      const response = await fetch('/api/session', { credentials: 'same-origin', cache: 'no-store' });
      if (response.ok) {
        void showMain();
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
