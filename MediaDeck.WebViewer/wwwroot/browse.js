// フォルダ・タグ・アルバムを階層でたどるか、評価や保存したフィルターから、一覧の絞り込みに使うものを選ぶ画面

/** 評価の上限 */
const MAX_RATE = 5;

/** 画面のタブ。kind は選んだ絞り込みの種別、name は表示名の文言の名前 */
const TABS = [
  { kind: 'folder', name: 'SuggestFolder' },
  { kind: 'tag', name: 'SuggestTag' },
  { kind: 'album', name: 'SuggestAlbum' },
  { kind: 'filter', name: 'SuggestFilter' },
];

/**
 * 一覧に表示する項目
 * kind は、タブの種別と違う絞り込みとして扱う場合だけ指定する
 * @typedef {{kind?: string, value: string, label: string, count: number|null, hasChildren: boolean, isSmart: boolean}} BrowseNode
 */

/**
 * フォルダなどをたどる画面を準備する。
 * @param {object} options
 * @param {(name: string, ...args: (string|number)[]) => string} options.t 文言を取得する関数
 * @param {(value: number) => string} options.formatNumber 件数を文字列にする関数
 * @param {(url: string) => Promise<any>} options.fetchJson API を呼び出す関数
 * @param {(filter: {kind: string, value: string, label: string}) => void} options.onSelect 項目を選んだときに呼び出す関数
 * @param {() => void} options.onClose 閉じる操作をしたときに呼び出す関数
 * @param {(error: Error) => boolean} options.onError 読み込みに失敗したときに呼び出す関数。別の画面で案内する場合は true を返す
 * @returns {{open: () => void, close: () => void, isOpen: () => boolean}} 画面を開閉する関数
 */
export function setupBrowse({ t, formatNumber, fetchJson, onSelect, onClose, onError }) {
  const root = document.getElementById('browse');
  const tabList = document.getElementById('browse-tabs');
  const list = document.getElementById('browse-list');
  let current = TABS[0];
  // タブごとに、たどってきた項目（いちばん上から順）を覚えておき、開き直したときに続きからたどれるようにする
  const paths = new Map(TABS.map((x) => [x.kind, []]));
  // 階層をまとめて返す API（タグ・アルバム）の応答。画面を開くたびに読み直す
  let cache = new Map();
  // タブや階層を続けて切り替えたときに、古い応答を捨てるための番号
  let request = 0;

  tabList.replaceChildren(...TABS.map(createTab));
  document.getElementById('browse-close').addEventListener('click', onClose);
  root.addEventListener('click', (event) => {
    if (event.target === root) {
      onClose();
    }
  });
  root.addEventListener('keydown', (event) => {
    if (event.key === 'Escape') {
      onClose();
    }
  });

  /**
   * @param {{kind: string, name: string}} tab タブ
   * @returns {HTMLButtonElement} タブのボタン
   */
  function createTab(tab) {
    const button = document.createElement('button');
    button.type = 'button';
    button.id = `browse-tab-${tab.kind}`;
    button.className = 'browse-tab';
    button.textContent = t(tab.name);
    button.setAttribute('role', 'tab');
    button.setAttribute('aria-controls', 'browse-list');
    button.addEventListener('click', () => selectTab(tab));
    button.addEventListener('keydown', (event) => {
      const delta = event.key === 'ArrowRight' ? 1 : event.key === 'ArrowLeft' ? -1 : 0;
      if (delta !== 0) {
        const next = TABS[(TABS.indexOf(tab) + delta + TABS.length) % TABS.length];
        selectTab(next);
        document.getElementById(`browse-tab-${next.kind}`).focus();
      }
    });
    return button;
  }

  /** @param {{kind: string, name: string}} tab 表示するタブ */
  function selectTab(tab) {
    current = tab;
    for (const x of TABS) {
      const button = document.getElementById(`browse-tab-${x.kind}`);
      button.setAttribute('aria-selected', String(x === tab));
      button.tabIndex = x === tab ? 0 : -1;
    }
    list.setAttribute('aria-labelledby', `browse-tab-${tab.kind}`);
    void show();
  }

  /** 選んでいるタブの、今の階層の項目を読み込んで表示する。 */
  async function show() {
    const id = ++request;
    const { kind } = current;
    const path = paths.get(kind);
    const parent = path.at(-1) ?? null;
    if (list.contains(document.activeElement)) {
      // 押した行は作り直して消えるため、キーボードの操作（Esc で閉じるなど）を続けられるよう、読み込む間はこの画面を選んでおく
      root.focus({ preventScroll: true });
    }
    list.replaceChildren(...createHeaderRows(path), createMessage(t('Loading')));
    list.scrollTop = 0;
    try {
      const nodes = await loadNodes(kind, parent);
      if (id !== request) {
        return;
      }
      list.replaceChildren(...createHeaderRows(path), ...nodes.map((x) => createNodeRow(x)));
      if (nodes.length === 0) {
        list.append(createMessage(t('BrowseEmpty')));
      }
      focusFirstRow();
    } catch (e) {
      if (id !== request || onError(e)) {
        return;
      }
      list.replaceChildren(...createHeaderRows(path), createMessage(t('LoadFailed')), createRow(t('Retry'), () => void show()));
      focusFirstRow();
    }
  }

  /** 行を押して一覧を作り直した場合に、作り直した一覧の行（あれば「表示」の行）を選ぶ。 */
  function focusFirstRow() {
    if (document.activeElement === root) {
      (list.querySelector('.browse-show button') ?? list.querySelector('button'))?.focus({ preventScroll: true });
    }
  }

  /**
   * 指定した項目のすぐ下にある項目を読み込む。
   * @param {string} kind タブの種別
   * @param {BrowseNode|null} parent 親の項目。いちばん上の階層の場合は null
   * @returns {Promise<BrowseNode[]>} 項目
   */
  async function loadNodes(kind, parent) {
    if (kind === 'folder') {
      const folders = await fetchJson(`/api/folders?${new URLSearchParams({ path: parent?.value ?? '' })}`);
      return folders.map((x) => ({ ...x, isSmart: false }));
    }
    const url = { tag: '/api/tags', album: '/api/albums', filter: '/api/filters' }[kind];
    const items = cache.get(url) ?? (await fetchJson(url));
    cache.set(url, items);
    if (kind === 'filter') {
      return [...createRateNodes(), ...items.map((x) => createFlatNode('filter', x.id, x.name))];
    }
    return kind === 'tag' ? selectTags(items, parent) : selectAlbums(items, parent);
  }

  /** @returns {BrowseNode[]} 評価の下限を選ぶ項目 */
  function createRateNodes() {
    return Array.from({ length: MAX_RATE }, (_, i) => MAX_RATE - i).map((rate) => createFlatNode('rate', String(rate), t('RateAtLeast', rate)));
  }

  /**
   * 下の階層も件数もない項目を作成する。
   * @param {string} kind 絞り込みの種別
   * @param {string} value 絞り込みに使う値
   * @param {string} label 表示名
   * @returns {BrowseNode} 項目
   */
  function createFlatNode(kind, value, label) {
    return { kind, value, label, count: null, hasChildren: false, isSmart: false };
  }

  /**
   * タグの一覧から、指定したタグの子タグを選ぶ。
   * @param {any[]} tags すべてのタグ
   * @param {BrowseNode|null} parent 親のタグ
   * @returns {BrowseNode[]} 項目
   */
  function selectTags(tags, parent) {
    const parentId = parent ? Number(parent.value) : null;
    const parentIds = new Set(tags.map((x) => x.parentId));
    return tags
      .filter((x) => (x.parentId ?? null) === parentId)
      .map((x) => ({ value: String(x.id), label: x.name, count: x.count, hasChildren: parentIds.has(x.id), isSmart: false }));
  }

  /**
   * アルバムの一覧から、指定したアルバムのすぐ下にあるものを選ぶ。
   * @param {{path: string, count: number, isSmart: boolean}[]} albums すべてのアルバム
   * @param {BrowseNode|null} parent 親のアルバム
   * @returns {BrowseNode[]} 項目
   */
  function selectAlbums(albums, parent) {
    const prefix = parent ? `${parent.value}/` : '';
    const nodes = new Map();
    for (const album of albums) {
      if (!album.path.startsWith(prefix)) {
        continue;
      }
      const label = album.path.slice(prefix.length).split('/')[0];
      const value = prefix + label;
      const node = nodes.get(value) ?? { value, label, count: null, hasChildren: false, isSmart: false };
      if (album.path === value) {
        node.isSmart = album.isSmart;
        node.count = album.isSmart ? null : album.count;
      } else {
        node.hasChildren = true;
      }
      nodes.set(value, node);
    }
    // サブアルバムも含めて絞り込むため、直接入れたファイルだけの数は出さない
    return [...nodes.values()].map((x) => (x.hasChildren ? { ...x, count: null } : x));
  }

  /**
   * 上の階層へ戻る行と、今の階層の項目そのもので絞り込む行を作成する。
   * @param {BrowseNode[]} path たどってきた項目
   * @returns {HTMLElement[]} 行。いちばん上の階層の場合は空
   */
  function createHeaderRows(path) {
    const parent = path.at(-1);
    if (!parent) {
      return [];
    }
    const back = createRow(`\u2039 ${path.at(-2)?.label ?? t(current.name)}`, () => {
      path.pop();
      void show();
    });
    back.classList.add('browse-back');
    back.firstElementChild.setAttribute('aria-label', t('BrowseUp'));
    const showAll = createRow(t('BrowseShow', parent.label), () => select(parent), parent.count);
    showAll.classList.add('browse-show');
    return [back, showAll];
  }

  /**
   * 項目の行を作成する。下の階層がある項目は押すとたどり、ない項目は押すと絞り込む。
   * @param {BrowseNode} node 項目
   * @returns {HTMLElement} 行
   */
  function createNodeRow(node) {
    const row = createRow(
      node.label,
      () => {
        if (!node.hasChildren) {
          select(node);
          return;
        }
        paths.get(current.kind).push(node);
        void show();
      },
      node.count,
    );
    const icon = node.hasChildren ? '\u203A' : node.isSmart ? '\u2699\uFE0E' : '';
    if (icon) {
      const mark = document.createElement('span');
      mark.className = 'browse-mark';
      mark.textContent = icon;
      mark.setAttribute('aria-hidden', 'true');
      row.firstElementChild.append(mark);
    }
    return row;
  }

  /**
   * 行を作成する。
   * @param {string} text 表示する文字
   * @param {() => void} onClick 押したときの処理
   * @param {number|null} [count] 件数
   * @returns {HTMLLIElement} 行
   */
  function createRow(text, onClick, count = null) {
    const row = document.createElement('li');
    const button = document.createElement('button');
    button.type = 'button';
    button.className = 'browse-row';
    const label = document.createElement('span');
    label.className = 'browse-label';
    label.textContent = text;
    button.append(label);
    if (count !== null) {
      const number = document.createElement('span');
      number.className = 'suggest-count';
      number.textContent = formatNumber(count);
      button.append(number);
    }
    button.addEventListener('click', onClick);
    row.append(button);
    return row;
  }

  /**
   * @param {string} text メッセージ
   * @returns {HTMLLIElement} メッセージの行
   */
  function createMessage(text) {
    const row = document.createElement('li');
    row.className = 'browse-message';
    row.textContent = text;
    return row;
  }

  /** @param {BrowseNode} node 絞り込みに使う項目 */
  function select(node) {
    onSelect({ kind: node.kind ?? current.kind, value: node.value, label: node.label });
  }

  return {
    open() {
      cache = new Map();
      root.hidden = false;
      selectTab(current);
      document.getElementById(`browse-tab-${current.kind}`).focus({ preventScroll: true });
    },
    close() {
      request++;
      root.hidden = true;
      list.replaceChildren();
    },
    isOpen: () => !root.hidden,
  };
}
