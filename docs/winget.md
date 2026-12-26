# winget での配布

`winget install xmi.MediaDeck` で入れられるように、winget の公式リポジトリ（[microsoft/winget-pkgs](https://github.com/microsoft/winget-pkgs)）へ登録する。Microsoft Store 版は、これとは別に `msstore` ソースの `9P4G7D3P2XM4` として自動で載っている。

## 仕組み

1. `release.yml` が、ポータブル版の zip と一緒に、インストーラー（`MediaDeck-win-x64-Setup.exe` / `MediaDeck-win-arm64-Setup.exe`）をリリースに付ける。梱包の設定は `tools/installer/pack.ps1` にある。
2. リリースを公開すると、`winget.yml` が `tools/build-winget-manifests.py` で登録ファイルを作り、winget-pkgs へ PR を出す。
3. PR が Microsoft 側の自動検査と審査を通ると、新しい版が入るようになる。

インストーラーの作り方やデータの保存先を変える PR では、`installer.yml` がインストール・上書き・アンインストールを実際に行い、ライブラリーが残ることを確かめる。

## 決めごと

- **ID は `xmi.MediaDeck` から変えない**: 変えると、すでに入れた人の更新が途切れる。
- **案内には ID を書く**: 名前だけの `winget install MediaDeck` は、同じ名前のパッケージが 2 つ以上あると止まる。
- **`winget upgrade --all` で更新できるようにする**: マニフェストに `RequireExplicitUpgrade` を付けない。この印は入れた時点で利用者の PC に記録されるため、一度付けて公開すると、あとで外しても、次に winget で入れ直すまで一括更新の対象にならない。
- **起動中でも更新される**: インストーラーは起動中のアプリを確認なしで終了させ、更新が終わっても起動し直さない。設定と画面の状態は 5 秒ごとに保存しているため、失われるのは直前の数秒分に収まる。一括更新から外したい人には `winget pin add --id xmi.MediaDeck` を案内する。
- **Windows App Runtime は依存関係で入れる**: インストーラーには入っていない。`Microsoft.WindowsAppSDK` を更新するときは、同じ版の `Microsoft.WindowsAppRuntime.<メジャー番号>` が winget にあることを確かめる。ないと登録の PR が検査で落ちる。
- **インストール先にデータを置かない**: 上書きインストールとアンインストールで、`%LocalAppData%\MediaDeck` の中身はすべて消える。`--base data` のような指定は、`VelopackInstallLocation` が既定の保存先（`%AppData%\MediaDeck`）の下に置き換える。

## 最初に 1 回だけ行う準備

トークンの作成と登録は、リポジトリの持ち主が行う。

1. GitHub の Settings → Developer settings → Personal access tokens → **Tokens (classic)** で、`public_repo` だけを付けたトークンを作る。有効期限を付ける。`wingetcreate` は fine-grained のトークンに対応していない。
2. MediaDeck リポジトリの Settings → Environments で `winget` を作り、**Deployment branches and tags** を「Selected branches and tags」にして、タグの規則 `v*` だけを追加する。
3. その環境の **Environment secrets** に `WINGET_CREATE_GITHUB_TOKEN` という名前でトークンを登録する。リポジトリのシークレットには置かない。
4. 最初の PR で CLA（貢献者の同意書）への同意を求められたら、PR のコメントの案内に従う。

このトークンは、持ち主の公開リポジトリすべてに書き込める。漏れたときや使わなくなったときは、すぐに GitHub で無効にする。

## うまくいかないとき

- **トークンの期限切れなどで送信に失敗した**: トークンを登録し直し、Actions の Winget → Run workflow で「Use workflow from」にリリースのタグを選んで実行する。
- **手元から送る**: 失敗した実行の Artifacts から `winget-manifests` をダウンロードして展開し、`wingetcreate submit <展開したフォルダー>` を実行する。
- **PR の検査で落ちた**: PR のコメントとラベルで理由を確かめる。インストーラーを直す必要があれば、新しい版をリリースする。
