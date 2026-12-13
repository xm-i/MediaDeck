## v1.2.0

### English
#### New Features
- Added grouping view for media items with a collapsible table-of-contents panel and floating jump button, including finer grouping by resolution and file size
- Added in-app self-update support for both Portable and Microsoft Store versions, including periodic update checks, skipping a version, and notifications for update results
- Added keyboard shortcuts for common actions (`Enter` to open, `Delete` to remove from database, `Ctrl+F` to focus search, `Ctrl+T` to open a new tab, `Ctrl+W` to close a tab)
- Added support for choosing the app accent color in Settings
- Added support for high-resolution (original-size) thumbnail generation and bulk thumbnail generation across multiple media types
- Added support for reordering filter, sort, and grouping presets
- Added an option to disable the tab close button
- Added volume and mute state persistence for video playback
- Added saving and restoring of folder and album tree expanded states per tab

#### Improvements
- Redesigned the main window and UI for a cleaner, more consistent Fluent experience: integrated tabs into the title bar, consolidated the menu into a single button, unified toolbar placement for sort/group/filter controls, and refined the detail pane, list view, grid cards, status bar, folder tree, tags, and settings screens
- Unified saving behavior across settings, detail pane, and filter/sort/group management to apply and save changes automatically
- Added empty-state displays when search returns no results and unified missing-file displays across viewers
- Improved keyboard navigation, screen-reader accessibility, and high-contrast theme visibility
- Added English labels alongside Japanese along the path to Language settings so it is easy to find regardless of the display language
- Improved performance, memory usage, and responsiveness during startup, shutdown, image registration, map pin clustering, and folder tree updates
- Prioritized file registration, metadata updates, and user-initiated file sync actions over background scans and duplicate-check hash calculations
- Improved reliability and data protection: added automatic database backup before upgrades, safer saving and recovery of settings/state files, automatic cleanup of unused thumbnail files, and visible error notifications when operations fail
- Disabled log attachment by default in feedback submission and masked usernames in attached log paths
- Added a minimum window size

#### Bug Fixes
- Fixed an issue where changing the display language required restarting more than once for some text to update
- Fixed an issue where folder tree items collapsed when the file list refreshed
- Fixed issues with video and image metadata parsing, PDF thumbnail aspect ratios and unreadable PDFs, and unresponsive video processing stalling registration
- Fixed issues where newly created tags were not applied to selected files, detail pane tags became stale, or pressing Enter in tag input triggered duplicate additions
- Fixed issues with grouping order and items remaining in outdated groups after edits, as well as duplicate or missing items when loading more results
- Fixed issues with duplicate file detection accuracy, album rename/delete not updating search conditions, and duplicate sort keys or tag names
- Fixed issues with folder monitoring recovery after drive disconnects or errors, nested folder scan indicators, and folder scan failures interrupting remaining folders
- Fixed issues with map pins across the international date line, crashes when opening inaccessible files or closing settings while editing, empty windows on relaunch or closing the last tab, and various other stability and localization issues

### 日本語
#### 新機能
- メディアをグループ分けして表示できるグルーピング機能を追加しました（折りたためる目次型グループ一覧パネル・ジャンプボタン、解像度やファイルサイズの細かい分類に対応）
- アプリ内からの自己更新機能を追加しました（Portable 版・Microsoft Store 版の両方に対応し、定期的な更新確認、バージョンのスキップ、更新結果の通知に対応）
- 主要な操作のキーボードショートカットを追加しました（`Enter` で開く、`Delete` でデータベースから削除、`Ctrl+F` で検索欄へ移動、`Ctrl+T` で新しいタブ、`Ctrl+W` でタブを閉じる）
- 設定画面からアプリのアクセントカラーを選べるようになりました
- オリジナルサイズ（高解像度）のサムネイル生成と、複数のメディア種別をまとめた一括サムネイル生成に対応しました
- フィルター・ソート・グループの選択肢の表示順を並べ替えられるようになりました
- タブの閉じるボタンを無効化できるオプションを追加しました
- 動画再生時の音量・ミュート状態を保持するようになりました
- フォルダ・アルバムツリーの開閉状態をタブごとに保存・復元するようになりました

#### 改善
- アプリ全体のデザインを刷新しました（タブをタイトルバーに統合、メニューを 1 つのボタンに集約、並べ替え・グループ・フィルターを検索欄と同じツールバーに配置可能にし、詳細ペイン・リスト表示・グリッドカード・ステータスバー・フォルダツリー・タグ表示・設定画面の見た目と使いやすさを改善）
- 設定、詳細ペイン、フィルター・ソート・グループ管理画面などの変更が即時反映・自動保存されるように統一しました
- 検索結果が 0 件のときの空状態表示を追加し、見つからないファイルの表示をビューア間で統一しました
- キーボード操作性、スクリーンリーダー等のアクセシビリティ、ハイコントラストテーマでの視認性を改善しました
- 日本語表示時でも言語設定を見つけやすいよう、設定メニューから言語設定までの項目に英語を併記しました
- 起動・終了速度、画像登録時のメモリ使用量、地図ピンの集約、スキャン中のフォルダツリー更新のパフォーマンスを改善しました
- バックグラウンド処理に優先度を導入し、フォルダスキャンや重複チェック用の処理が動いている間も、ファイル登録・メタデータ更新や変更同期からの反映操作が優先して処理されるように改善しました
- 安定性とデータ保護を強化しました（更新前のデータベース自動バックアップ、設定・状態ファイルの安全な保存と破損時の自動退避、不要になったサムネイルファイルの自動削除、操作失敗時のエラー通知を追加）
- フィードバック送信時のログ同梱を既定でオフにし、ログに含まれるユーザー名パスを伏せるようにしました
- ウィンドウに最小サイズを設定しました

#### 不具合修正
- 言語設定を変更した際、1 回の再起動では一部の文字列に反映されない問題を修正しました
- ファイル一覧の更新時にフォルダツリーの展開が閉じてしまう問題を修正しました
- 動画や画像のメタデータ解析、PDF サムネイルの縦横比や読み込めない PDF の扱い、動画処理の無応答で登録が止まる問題を修正しました
- 詳細ペインで新規作成したタグが選択ファイルに付かない問題、タグ表示が古いままになる問題、タグ入力で Enter を押した際に二重追加される問題を修正しました
- グループの並び順や編集後に元のグループへ残る問題、追加読み込み時にアイテムが重複・欠落することがある問題を修正しました
- 重複ファイル検出の判定精度、アルバムの名前変更・削除後に検索条件が古いまま残る問題、ソート条件やタグ名の重複登録に関する問題を修正しました
- ドライブ未接続やエラー後にフォルダ監視が再開しない問題、入れ子フォルダのスキャン中表示、一部フォルダの失敗で残りのスキャンが止まる問題を修正しました
- 日付変更線をまたぐ範囲で地図のピンが表示されない問題、開けないファイルや入力中に設定画面を閉じた際の強制終了、空のウィンドウが開く問題など、多数の安定性・翻訳漏れの不具合を修正しました

## v1.1.1

### English
#### New Features
- Added update notifications when a new version is available
- Added support for renaming and deleting albums

#### Improvements
- Improved performance during startup, search, tag management, and video player initialization for smoother operation
- Improved the UI and usability of sort selection, sort/filter management, context menus, and file change detection
- Made tag names copyable
- Added guidance to open Folder Manager when no media is registered, and the album creation window when no albums exist

#### Bug Fixes
- Fixed an issue where folder changes were falsely detected on startup, causing unnecessary updates

### 日本語
#### 新機能
- 新しいバージョンが公開された際に更新通知を表示する機能を追加しました
- アルバムの名前変更および削除機能を追加しました

#### 改善
- 起動時の読み込みや検索処理、タグ管理画面、動画再生機能の初期化などのパフォーマンスを改善し、より軽快に動作するようになりました
- ソート選択、ソート・フィルター管理画面、コンテキストメニュー、ファイル変更検知のUI・操作性を改善しました
- タグ名をコピーできるようになりました
- メディアが登録されていない場合にフォルダ管理画面へ、アルバムが1件もない場合にアルバム作成画面へ誘導するように改善しました

#### 不具合修正
- 起動時にフォルダ構成の変更が誤判定され、不要な更新処理が行われる問題を修正しました

## v1.1.0
### 新機能
- アプリ内からフィードバックを送信できる画面を追加しました
- ファイルの並び順に「ランダム」を追加しました
- 複数のウィンドウを開いている状態でウィンドウを閉じるとき、開いていたタブを別のウィンドウへ移動するか確認するダイアログを追加しました
- メニューに「終了」項目を追加し、アプリ終了時に状態をまとめて保存するようにしました

### 改善
- 詳細ビューで選択中のアイテムを中央に表示し、スクロール操作で前後のアイテムへ切り替えられるようになりました
- タグ管理画面でカテゴリーの追加・編集を専用ダイアログから行えるように操作性を改善しました
- 動画のシークバーを操作した際、サムネイルを隠して動画の映像をすぐ確認できるように改善しました
- 設定や管理画面などのサブウィンドウがメインウィンドウの前面に表示され、同じ画面が二重に開かないよう改善しました
- ライトテーマでの表示色を見やすく調整しました
- 詳細ペインでアイテムが選択されていないときの表示を分かりやすくしました
- ステータスバーのオーバーレイ／情報表示ボタンを、グリッド表示時のみ表示するように整理しました
- 日本語・英語の表示テキストの対応範囲を拡充しました
- サムネイル生成やファイル読み込み時に画面の操作が固まりにくくなるよう改善しました

### 不具合修正
- 設定画面を開いた後に設定内容がずれたり正しく反映されない問題を修正しました
- 詳細ビューでプレビューが正しく表示されない問題を修正しました
- フォルダ管理画面でスキャン件数や進捗表示が更新されないことがある問題を修正しました
- ビューアやダイアログで複数アイテムを選択した際の動作不具合を修正しました
- タグの保存時にカテゴリー変更や一覧表示が正しく同期されない問題を修正しました
- ツリー表示の展開状態や表示名の変更が反映されない問題を修正しました
- アクセス権限のないフォルダのスキャンや、ファイル移動時のフォルダ情報更新に関する不具合を修正しました
- 動画の位置情報やメタデータ更新時、およびソート条件が未設定の状態で発生する不具合を修正しました
- 絞り込みや画面を閉じた際にメモリが正しく解放されない問題など、複数の安定性の問題を修正しました

## v1.0.3
### 新機能
- 起動パラメータでデータ保存先ディレクトリを指定できるようになりました

### 不具合修正
- 一部のファイルで再生時間が正常に取得できない問題を修正しました
- フォルダグループ配下の判定が正しく行われない場合がある問題を修正しました
- メタデータが取得できないファイル形式でも安定して動作するよう修正しました

## v1.0.2
### 新機能
- ファイルをソートするとき、動画の再生時間でも並べられるようになりました
- ヘルプメニューから公式サイトを開けるようになりました

### 改善
- 外部アプリの設定画面を見やすく改善しました
- 設定画面でパネルの幅を調整すると、隣のパネルも合わせて広がるようになりました
- フォルダをまだ一つも登録していない場合、起動時にフォルダ管理画面が自動で開くようになりました
- フォルダの自動スキャン設定がない場合、設定を追加するよう案内するようになりました
- タブが一つもない状態で起動した場合、自動でタブを1つ追加するようになりました

### 不具合修正
- フォルダを開くメニューが正しく動作しない場合がある問題を修正しました
- 動画や音楽を閉じたときにアプリのメモリが正しく解放されない問題を修正しました
- タスクバーやウィンドウ上部にアイコンが表示されないことがある問題を修正しました

## v1.0.1
- **安定性の向上**: 連続で検索を行った際にアプリが稀に異常終了する不具合の解消。

## v1.0.0
- 初回リリース