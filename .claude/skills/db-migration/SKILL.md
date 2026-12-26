---
name: db-migration
description: >-
  データベーススキーマ変更（テーブル・カラム・インデックス・制約の追加/変更/削除）、
  MediaDeckDbContext や Tables の更新、および DbVersions を用いたマイグレーション追加を行う際に使用する。
---

手順書の本体は `.agents/skills/db-migration/SKILL.md` にある。作業を始める前に全体を読み、その内容に従うこと。

<!-- Claude Code は .agents/skills/ を読み込まないため、ほかの AI アシスタントと共有する手順書への入り口として置いている。手順は書き足さず、本体を直すこと。冒頭の name と description は本体と同じ内容にする（RepositoryConsistencyTests で検証している）。 -->
