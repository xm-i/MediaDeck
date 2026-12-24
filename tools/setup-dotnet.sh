#!/usr/bin/env bash
# クラウドのコンテナー（Claude Code の Web 版など）で、dotnet test と dotnet format を実行できるようにする。
#
# 使い方: bash tools/setup-dotnet.sh（root で実行する。2 回目以降は、足りないものだけを入れる）
#
# .NET の通常の配布元（dot.net / builds.dotnet.microsoft.com）に接続できない環境があるため、
# Microsoft のパッケージ配布元（packages.microsoft.com）にある Debian 用のパッケージから取り出す。
# Ubuntu 用の配布元には .NET 11 がなく、依存パッケージの名前も違うため、apt は使わずファイルだけを置く。
set -euo pipefail

readonly CHANNEL=11.0
readonly FEED=https://packages.microsoft.com/debian/12/prod
readonly DOTNET_DIR=/usr/share/dotnet # 環境変数がなくても、ビルドした実行ファイルがランタイムを見つけられる既定の場所
readonly PACKAGES=(
  "dotnet-sdk-$CHANNEL"
  dotnet-host
  "dotnet-hostfxr-$CHANNEL"
  "dotnet-runtime-$CHANNEL"
  "aspnetcore-runtime-$CHANNEL"
  "dotnet-targeting-pack-$CHANNEL"
  "aspnetcore-targeting-pack-$CHANNEL"
  "dotnet-apphost-pack-$CHANNEL"
  netstandard-targeting-pack-2.1
)

fail() {
  echo "エラー: $*" >&2
  exit 1
}

has_sdk() {
  command -v dotnet > /dev/null && dotnet --list-sdks | grep -q "^${CHANNEL//./\\.}\."
}

# パッケージ一覧（標準入力）から、指定したパッケージの最も新しい版の「ファイルの場所 SHA256」を出力する
find_latest() {
  awk -v name="$1" '
    $1 == "Package:" { package = $2 }
    $1 == "Version:" { version = $2 }
    $1 == "Filename:" { file = $2 }
    $1 == "SHA256:" { hash = $2 }
    $1 == "" { if (package == name) print version, file, hash; package = "" }
    END { if (package == name) print version, file, hash }
  ' | sort -V | tail -n 1 | cut -d ' ' -f 2-
}

install_sdk() {
  [ "$(id -u)" -eq 0 ] || fail "$DOTNET_DIR に置くため、root で実行してください。"
  command -v dpkg-deb > /dev/null || fail "dpkg-deb がありません（Debian / Ubuntu 用のスクリプトです）。"

  local work arch name file hash
  work=$(mktemp -d)
  # shellcheck disable=SC2064 # work は関数を抜けると参照できないため、ここで展開する
  trap "rm -rf '$work'" EXIT
  arch=$(dpkg --print-architecture)

  curl -fsSL --retry 3 "$FEED/dists/bookworm/main/binary-$arch/Packages.gz" | gzip -d > "$work/Packages"
  for name in "${PACKAGES[@]}"; do
    read -r file hash < <(find_latest "$name" < "$work/Packages") || fail "$name が $FEED（$arch）に見つかりません。"
    echo "取得: $(basename "$file")"
    curl -fsSL --retry 3 -o "$work/package.deb" "$FEED/$file"
    echo "$hash  $work/package.deb" | sha256sum --check --quiet || fail "$name のハッシュ値が一致しません。"
    dpkg-deb -x "$work/package.deb" "$work/root"
  done

  mkdir -p "$DOTNET_DIR"
  cp -a "$work/root$DOTNET_DIR/." "$DOTNET_DIR/"
  ln -sf "$DOTNET_DIR/dotnet" /usr/local/bin/dotnet
  hash -r
  has_sdk || fail ".NET $CHANNEL の SDK を配置しましたが、dotnet から見えません。"
}

cd "$(dirname "${BASH_SOURCE[0]}")/.."
export DOTNET_NOLOGO=1 DOTNET_CLI_TELEMETRY_OPTOUT=1

has_sdk || install_sdk
echo ".NET SDK $(dotnet --version)"

git submodule update --init --recursive
# ライセンスの一覧に漏れがないかを調べるテストが、アプリ本体の復元結果を読むため、test.yml と同じ構成で復元する
dotnet restore MediaDeck.slnx -p:Configuration=Release-Unpackaged -p:Platform=x64
