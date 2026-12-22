using System.Runtime.InteropServices;

namespace MediaDeck.Common.Utilities;

/// <summary>
/// Windows がプロセスごとに持つ UI 言語（MUI の優先言語）を設定するユーティリティ。
/// </summary>
/// <remarks>
/// WinUI に内蔵された文言（<c>ToggleSwitch</c> の「オン」「オフ」など）は、アプリの <c>.resw</c> ではなく
/// <c>Microsoft.ui.xaml.dll</c> の言語別ファイル（<c>.mui</c>）から、プロセスの UI 言語に従って読み込まれる。
/// Packaged 版では WinUI がアプリの言語設定をプロセスの UI 言語へ反映するが、Unpackaged 版では反映しないため、アプリ側で設定する。
/// </remarks>
public static partial class ProcessUILanguageUtility {
	/// <summary>
	/// 言語を <c>en-US</c> のような言語名で指定することを示すフラグ（<c>MUI_LANGUAGE_NAME</c>）
	/// </summary>
	private const uint MuiLanguageName = 0x8;

	/// <summary>
	/// 現在のプロセスの UI 言語を設定します。Windows 以外では何もしません。
	/// </summary>
	/// <remarks>
	/// 一度読み込まれた内蔵の文言は後から切り替わらないため、画面の初期化より前に呼び出すこと。
	/// </remarks>
	/// <param name="languageTag">
	/// 地域まで含む言語タグ（<c>en-US</c>、<c>zh-CN</c> など）。
	/// 内蔵の文言は地域付きの名前のフォルダにあり、<c>en</c> のような言語だけのタグでは見つからない。
	/// </param>
	/// <returns>設定できた場合は <see langword="true"/>。</returns>
	public static bool TrySet(string? languageTag) {
		if (string.IsNullOrWhiteSpace(languageTag) || !OperatingSystem.IsWindows()) {
			return false;
		}

		// 言語のリストは、要素ごとの NUL に加えて全体の終わりにも NUL が必要
		return SetProcessPreferredUILanguages(MuiLanguageName, $"{languageTag.Trim()}\0\0", out var languageCount) && languageCount > 0;
	}

	/// <summary>
	/// プロセスの優先 UI 言語を設定します。
	/// </summary>
	/// <param name="flags">言語の指定形式。</param>
	/// <param name="languages">NUL で区切り、末尾を二重の NUL で終える言語のリスト。</param>
	/// <param name="languageCount">設定された言語の数。</param>
	/// <returns>成功した場合は <c>true</c>。</returns>
	[LibraryImport("kernel32.dll", StringMarshalling = StringMarshalling.Utf16)]
	[return: MarshalAs(UnmanagedType.Bool)]
	private static partial bool SetProcessPreferredUILanguages(uint flags, string languages, out uint languageCount);
}