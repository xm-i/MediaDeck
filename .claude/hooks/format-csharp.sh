#!/usr/bin/env bash
# Claude Code が .cs ファイルを編集した直後に、そのファイルの空白・インデント・改行を .editorconfig に合わせる。
# .claude/settings.json の PostToolUse から呼ばれ、ツールの入力が JSON で標準入力に渡される。
# 命名や不要な using などは直さないため、作業を終える前の dotnet format は別に必要。
set -uo pipefail

# Claude への連絡を出力する（文面に " と \ を入れないこと）
notify() {
  printf '{"hookSpecificOutput":{"hookEventName":"PostToolUse","additionalContext":"%s"}}\n' "$1"
}

# jq は Windows の Git Bash に入っていないため、使わずに取り出す
file=$(grep -oE '"file_path"[[:space:]]*:[[:space:]]*"([^"\\]|\\.)*"' | head -n 1 | sed -E 's/^"file_path"[[:space:]]*:[[:space:]]*"//; s/"$//; s/\\\\/\\/g')
[[ $file == *.cs ]] || exit 0
if command -v cygpath > /dev/null; then
  file=$(cygpath -u "$file")
fi

root=$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)
relative=${file#"$root"/}
# リポジトリの外と、別のリポジトリで管理しているサブモジュールは対象にしない
case $relative in
  /* | lib/AutoDiAttributes/* | lib/GenJsonConfig/*) exit 0 ;;
esac
cd "$root" && [ -f "$relative" ] || exit 0

if ! command -v dotnet > /dev/null; then
  notify '.NET SDK がないため、編集した .cs の書式を自動で直せませんでした。クラウドのコンテナーでは bash tools/setup-dotnet.sh を実行してください。'
  exit 0
fi

before=$(cksum < "$relative")
if ! output=$(DOTNET_NOLOGO=1 DOTNET_CLI_TELEMETRY_OPTOUT=1 dotnet format whitespace . --folder --include "$relative" 2>&1); then
  echo "dotnet format whitespace に失敗しました: $relative" >&2
  echo "$output" >&2
  exit 1
fi
if [ "$before" != "$(cksum < "$relative")" ]; then
  notify "編集した .cs の空白・改行を .editorconfig に合わせて直しました。続けて編集するときは、読み直してください。"
fi
