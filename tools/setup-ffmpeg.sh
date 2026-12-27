#!/usr/bin/env bash
# 動画を変換するテスト（MediaDeck.Core.Tests の HlsTranscoderTests など）が使う ffmpeg と ffprobe を用意する（Linux の x64 用）。
#
# 使い方: bash tools/setup-ffmpeg.sh <置くフォルダー>
#   GitHub Actions では、次のステップから使えるように PATH にも加える。ほかの環境では、置いたフォルダーを自分で PATH に加えること。
#
# 配布版と同じ版で確かめるため、版は release.yml の ffmpeg_url から読み取り、同じビルドの Linux 版を取得する。
set -euo pipefail

# 取得するファイルの SHA256。release.yml の FFmpeg の版を変えたら、配布元の checksums.sha256 にある linux64-gpl の値に書き換える
readonly SHA256=73e29a56974ae5a651133a04584c7483b21afe941e17dc91d79814a758b608d3

mkdir -p "${1:?置くフォルダーを指定してください}"
dir=$(cd "$1" && pwd)
cd "$(dirname "${BASH_SOURCE[0]}")/.."

url=$(sed -nE 's/^ *ffmpeg_url: (\S+)-win64-gpl-shared-(\S+)\.zip$/\1-linux64-gpl-\2.tar.xz/p' .github/workflows/release.yml)
[ -n "$url" ] || { echo "release.yml に win64-gpl-shared の ffmpeg_url が見つかりません。" >&2; exit 1; }

archive=$(mktemp)
trap 'rm -f "$archive"' EXIT
echo "取得: $url"
curl -fsSL --retry 3 -o "$archive" "$url"
if ! echo "$SHA256  $archive" | sha256sum --check --status; then
  echo "SHA256 が一致しません（取得したファイル: $(sha256sum "$archive" | cut -d ' ' -f 1)）。FFmpeg の版を変えたときは、このスクリプトの SHA256 も書き換えてください。" >&2
  exit 1
fi
tar -xJf "$archive" -C "$dir" --strip-components=2 --wildcards '*/bin/ffmpeg' '*/bin/ffprobe'

"$dir/ffmpeg" -version | sed -n 1p
"$dir/ffprobe" -version | sed -n 1p
if [ -n "${GITHUB_PATH:-}" ]; then
  echo "$dir" >> "$GITHUB_PATH"
fi
