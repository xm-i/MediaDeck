#!/usr/bin/env python3
"""公開済みのリリースから、winget に登録するファイル（マニフェスト）を作る。

使い方:
    gh release view v2.1.0 --json assets,publishedAt > release.json
    python tools/build-winget-manifests.py v2.1.0 release.json manifests

.github/workflows/winget.yml が呼び出し、できたフォルダーを wingetcreate で microsoft/winget-pkgs へ送る。
版ごとに変わる値は、次のところから読み取る。

- インストーラーのハッシュと公開日: リリースの情報（release.json）
- 説明文: 各言語の Resources.resw の AppDescription
- 対応する Windows の版: MediaDeck.csproj の TargetPlatformMinVersion
- 一緒に入れる Windows App Runtime の版: Directory.Build.targets の Microsoft.WindowsAppSDK
  （インストーラーには入っていないため、winget に入れてもらう）
"""

import json
import re
import sys
import xml.etree.ElementTree as ElementTree
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
REPOSITORY_URL = "https://github.com/xm-i/MediaDeck"
SITE_URL = "https://mediadeck.xm-i.net"

# 公開後に変えると、入れてある人の更新が途切れる
PACKAGE_IDENTIFIER = "xmi.MediaDeck"
MANIFEST_VERSION = "1.28.0"

# tools/installer/pack.ps1 の packId。アンインストール情報のキーの名前になる
PRODUCT_CODE = "MediaDeck"

DEFAULT_LOCALE = "en-US"
RESOURCE_FOLDERS = {
    "en-US": "en",
    "ja-JP": "ja",
    "zh-CN": "zh-Hans",
    "zh-TW": "zh-Hant",
    "ko-KR": "ko",
    "de-DE": "de",
    "es-ES": "es",
    "fr-FR": "fr",
    "pt-BR": "pt-BR",
    "ru-RU": "ru",
    "it-IT": "it",
}

TAGS = [
    "gallery",
    "image-viewer",
    "media-library",
    "media-manager",
    "pdf",
    "photo",
    "photo-management",
    "photo-viewer",
    "tagging",
    "video",
]


def find_text(path: str, pattern: str) -> str:
    """ファイルの中から、正規表現の 1 つ目のグループに当たる文字列を取り出す。"""
    match = re.search(pattern, (ROOT / path).read_text(encoding="utf-8-sig"))
    if not match:
        raise SystemExit(f"{path}: not found: {pattern}")
    return match[1]


def read_description(folder: str) -> str:
    """言語のリソースから、アプリの説明文を取り出す。"""
    path = f"MediaDeck/Strings/{folder}/Resources.resw"
    value = ElementTree.parse(ROOT / path).findtext("data[@name='AppDescription']/value")
    if not value:
        raise SystemExit(f"{path}: AppDescription not found")
    return value.strip()


def build_runtime_dependency() -> dict:
    """アプリの実行に必要な Windows App Runtime の、winget での ID と版を作る。ID にはメジャー番号が入る。"""
    version = find_text("Directory.Build.targets", r'Update="Microsoft\.WindowsAppSDK" Version="([^"]+)"')
    if not re.fullmatch(r"[2-9]\d*\.\d+\.\d+", version):
        # 1.x の ID は番号の付け方が違い、プレビュー版は winget の ID が別になる
        raise SystemExit(f"Unsupported Microsoft.WindowsAppSDK version for winget: {version}")
    return {"PackageIdentifier": f"Microsoft.WindowsAppRuntime.{version.split('.')[0]}", "MinimumVersion": version}


def build_installers(tag: str, release: dict) -> list[dict]:
    """リリースの資産から、CPU ごとのインストーラーの URL とハッシュを作る。"""
    digests = {asset["name"]: asset.get("digest") or "" for asset in release["assets"]}
    installers = []
    for architecture in ("x64", "arm64"):
        name = f"MediaDeck-win-{architecture}-Setup.exe"
        match = re.fullmatch(r"sha256:([0-9a-f]{64})", digests.get(name, ""))
        if not match:
            raise SystemExit(f"{tag}: SHA256 of {name} not found in the release")
        installers.append(
            {
                "Architecture": architecture,
                "InstallerUrl": f"{REPOSITORY_URL}/releases/download/{tag}/{name}",
                "InstallerSha256": match[1].upper(),
            }
        )
    return installers


def build_installer_manifest(tag: str, release: dict) -> dict:
    """インストーラーの動かし方を書いたマニフェストを作る。"""
    return {
        "Platform": ["Windows.Desktop"],
        "MinimumOSVersion": find_text("MediaDeck/MediaDeck.csproj", r"<TargetPlatformMinVersion>([^<]+)<"),
        "InstallerType": "exe",
        "Scope": "user",
        "InstallModes": ["interactive", "silent", "silentWithProgress"],
        "InstallerSwitches": {
            "Silent": "--silent",
            "SilentWithProgress": "--silent",
            "InstallLocation": '--installto "<INSTALLPATH>"',
            "Log": '--log "<LOGPATH>"',
        },
        "UpgradeBehavior": "install",
        "ProductCode": PRODUCT_CODE,
        "ReleaseDate": release["publishedAt"][:10],
        # アプリが自分で更新するため、winget upgrade --all の対象から外す。インストーラーは起動中のアプリを強制終了する
        "RequireExplicitUpgrade": True,
        "Dependencies": {"PackageDependencies": [build_runtime_dependency()]},
        "Installers": build_installers(tag, release),
    }


def build_locale_manifest(locale: str, tag: str) -> dict:
    """1 言語分の説明のマニフェストを作る。言語で変わらない項目は、既定の言語にだけ書く。"""
    description = read_description(RESOURCE_FOLDERS[locale])
    if locale != DEFAULT_LOCALE:
        return {"PackageLocale": locale, "ShortDescription": description}
    return {
        "PackageLocale": locale,
        "Publisher": "xmi",
        "PublisherUrl": "https://github.com/xm-i",
        "PublisherSupportUrl": f"{REPOSITORY_URL}/issues",
        "PrivacyUrl": f"{SITE_URL}/privacy",
        "PackageName": "MediaDeck",
        "PackageUrl": SITE_URL,
        "License": "GPL-3.0-only",
        "LicenseUrl": f"{REPOSITORY_URL}/blob/{tag}/LICENSE",
        "ShortDescription": description,
        "Moniker": "mediadeck",
        "Tags": TAGS,
        "ReleaseNotesUrl": f"{REPOSITORY_URL}/releases/tag/{tag}",
    }


def to_yaml(value: dict | list, indent: str = "") -> str:
    """辞書とリストを YAML にする。文字列は、そのまま YAML としても読める JSON の書き方で引用符を付ける。"""
    lines = []
    if isinstance(value, dict):
        for key, item in value.items():
            if isinstance(item, dict):
                lines.append(f"{indent}{key}:\n{to_yaml(item, indent + '  ')}")
            elif isinstance(item, list):
                lines.append(f"{indent}{key}:\n{to_yaml(item, indent)}")
            else:
                lines.append(f"{indent}{key}: {json.dumps(item, ensure_ascii=False)}")
    else:
        for item in value:
            if isinstance(item, dict):
                # 先頭の項目だけ「- 」を付け、残りの項目は字下げを揃える
                lines.append(f"{indent}- {to_yaml(item, indent + '  ')[len(indent) + 2 :]}")
            else:
                lines.append(f"{indent}- {json.dumps(item, ensure_ascii=False)}")
    return "\n".join(lines)


def write_manifest(output: Path, version: str, suffix: str, manifest_type: str, body: dict) -> None:
    """共通の項目を付けて、1 つのマニフェストを書き出す。"""
    manifest = {
        "PackageIdentifier": PACKAGE_IDENTIFIER,
        "PackageVersion": version,
        **body,
        "ManifestType": manifest_type,
        "ManifestVersion": MANIFEST_VERSION,
    }
    schema = f"https://aka.ms/winget-manifest.{manifest_type}.{MANIFEST_VERSION}.schema.json"
    text = f"# yaml-language-server: $schema={schema}\n\n{to_yaml(manifest)}\n"
    (output / f"{PACKAGE_IDENTIFIER}{suffix}.yaml").write_text(text, encoding="utf-8", newline="\n")


def main() -> None:
    if len(sys.argv) != 4:
        raise SystemExit("Usage: python tools/build-winget-manifests.py <tag> <release.json> <output directory>")
    tag, release_path, output_path = sys.argv[1:]
    if not re.fullmatch(r"v\d+\.\d+\.\d+", tag):
        raise SystemExit(f"Release tags must be vX.Y.Z: {tag}")

    version = tag[1:]
    release = json.loads(Path(release_path).read_text(encoding="utf-8-sig"))
    output = Path(output_path)
    output.mkdir(parents=True, exist_ok=True)

    write_manifest(output, version, "", "version", {"DefaultLocale": DEFAULT_LOCALE})
    write_manifest(output, version, ".installer", "installer", build_installer_manifest(tag, release))
    for locale in RESOURCE_FOLDERS:
        manifest_type = "defaultLocale" if locale == DEFAULT_LOCALE else "locale"
        write_manifest(output, version, f".locale.{locale}", manifest_type, build_locale_manifest(locale, tag))


if __name__ == "__main__":
    main()
