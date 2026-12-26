#!/usr/bin/env bash
# まれに失敗するテストを見つけるため、ビルド済みの MediaDeck.Core.Tests を繰り返し実行し、失敗したテストと回数をまとめる。
#
# 使い方: bash tools/repeat-tests.sh <回数> [使う CPU の番号。例: 0 / 0-3] [dotnet test の --filter に渡す条件]
#   先に dotnet build MediaDeck.Core.Tests/MediaDeck.Core.Tests.csproj --configuration Release を実行しておくこと。
#   OS の言語による違いを調べるときは、LC_ALL=ja_JP.UTF-8 のように環境変数を付けて実行する。
#
# 1 回でも失敗したら終了コード 1 を返す。GitHub Actions では、結果を Summary にも書き出す。
set -uo pipefail

repeat=${1:?繰り返す回数を指定してください}
cpus=${2:-0-$(($(nproc) - 1))}
filter=${3:-}
[[ $repeat =~ ^[1-9][0-9]*$ ]] || { echo "回数は 1 以上の整数で指定してください: $repeat" >&2; exit 2; }

cd "$(dirname "${BASH_SOURCE[0]}")/.."
work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT

failed_runs=0
for ((i = 1; i <= repeat; i++)); do
  echo "=== $i / $repeat 回目"
  if taskset -c "$cpus" dotnet test MediaDeck.Core.Tests/MediaDeck.Core.Tests.csproj \
    --configuration Release --no-build --logger "trx;LogFileName=$work/$i.trx" ${filter:+--filter "$filter"} > "$work/$i.log" 2>&1; then
    # 条件に合うテストが 1 件もなくても成功になるため、件数を表示して気付けるようにする
    grep -oE '<Counters [^>]*passed="[0-9]+"' "$work/$i.trx" | sed -E 's/.*passed="([0-9]+)"/成功: \1 件/' || echo "実行したテストがありません。"
  else
    failed_runs=$((failed_runs + 1))
    cat "$work/$i.log"
  fi
done

{
  echo "### $repeat 回のうち $failed_runs 回で失敗（CPU: $cpus、言語: ${LC_ALL:-${LANG:-未設定}}）"
  if [ "$failed_runs" -gt 0 ]; then
    echo
    echo '| 失敗した回数 | テスト |'
    echo '| --- | --- |'
    # dotnet test の画面の出力は OS の言語で変わるため、結果のファイルから取り出す。1 回の実行で同じ名前が 2 度出ても 1 回と数える
    for trx in "$work"/*.trx; do
      grep -oE '<UnitTestResult [^>]*>' "$trx" | grep 'outcome="Failed"' | sed -E 's/.* testName="([^"]*)".*/\1/; s/&quot;/"/g; s/&lt;/</g; s/&gt;/>/g; s/&amp;/\&/g' | sort -u
    done | sort | uniq -c | sort -rn | sed -E 's/^ *([0-9]+) (.*)$/| \1 | `\2` |/'
  fi
} | tee -a "${GITHUB_STEP_SUMMARY:-/dev/null}"

[ "$failed_runs" -eq 0 ]
