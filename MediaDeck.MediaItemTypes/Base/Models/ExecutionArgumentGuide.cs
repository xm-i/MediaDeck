using System.Collections.Generic;
using System.IO;

using MediaDeck.Common.Utilities;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces;

namespace MediaDeck.MediaItemTypes.Base.Models;

/// <summary>
/// 起動引数を入力するときの手がかり（使えるプレースホルダー、代表的なアプリの引数、プレビューに使う見本）を、メディア種別ごとに返すクラス。
/// </summary>
public static class ExecutionArgumentGuide {
	private static readonly (string Text, string Key)[] _filePlaceholders = [
		(ArgumentPlaceholderResolver.PathPlaceholder, "ExecutionProgramDialog_PlaceholderPath"),
		("{dir}", "ExecutionProgramDialog_PlaceholderDir"),
		("{name}", "ExecutionProgramDialog_PlaceholderName"),
		("{namenoext}", "ExecutionProgramDialog_PlaceholderNameNoExt"),
		("{ext}", "ExecutionProgramDialog_PlaceholderExt"),
	];

	private static readonly (string Text, string Key)[] _timePlaceholders = [
		("{seconds}", "ExecutionProgramDialog_PlaceholderSeconds"),
		("{ms}", "ExecutionProgramDialog_PlaceholderMs"),
		("{time}", "ExecutionProgramDialog_PlaceholderTime"),
	];

	private static readonly (string Text, string Key)[] _pagePlaceholders = [
		("{page}", "ExecutionProgramDialog_PlaceholderPage"),
	];

	/// <summary>
	/// 位置を指定して開くときの引数を設定できるメディア種別かどうかを判定します。
	/// 動画（再生位置）と、PDF・アーカイブ（ページ）が対象です。
	/// </summary>
	/// <param name="mediaType">メディア種別。</param>
	/// <returns>設定できる場合は <c>true</c>。</returns>
	public static bool SupportsPositionArgs(MediaType mediaType) {
		return GetSamplePosition(mediaType) is not null;
	}

	/// <summary>
	/// 位置を指定して開く、右クリックメニューの項目の名前を返します。
	/// </summary>
	/// <param name="mediaType">メディア種別。</param>
	/// <param name="stringProvider">文字列プロバイダー。</param>
	/// <returns>項目の名前。</returns>
	public static string GetPositionMenuName(MediaType mediaType, IStringProvider stringProvider) {
		return stringProvider.GetString(mediaType == MediaType.Video ? "Viewer_ContextPlayFromThumbnail" : "Viewer_ContextShowFromThumbnailPage");
	}

	/// <summary>
	/// 通常の起動引数で使えるプレースホルダーを返します。
	/// </summary>
	/// <param name="stringProvider">説明の文字列プロバイダー。</param>
	/// <returns>プレースホルダーの一覧。</returns>
	public static IReadOnlyList<ArgumentPlaceholder> GetPlaceholders(IStringProvider stringProvider) {
		return Localize(_filePlaceholders, stringProvider);
	}

	/// <summary>
	/// 位置指定の引数で案内するプレースホルダーを返します。位置を表すものと、欠かせない <c>{path}</c> に絞ります（ほかのファイルのプレースホルダーも、入力すれば使えます）。
	/// </summary>
	/// <param name="mediaType">メディア種別。</param>
	/// <param name="stringProvider">説明の文字列プロバイダー。</param>
	/// <returns>プレースホルダーの一覧。位置を指定できない種別では空。</returns>
	public static IReadOnlyList<ArgumentPlaceholder> GetPositionPlaceholders(MediaType mediaType, IStringProvider stringProvider) {
		return mediaType switch {
			MediaType.Video => Localize([.. _timePlaceholders, _filePlaceholders[0]], stringProvider),
			MediaType.Pdf or MediaType.Archive => Localize([.. _pagePlaceholders, _filePlaceholders[0]], stringProvider),
			_ => [],
		};
	}

	/// <summary>
	/// 代表的なアプリに合わせた引数の一覧を返します。
	/// </summary>
	/// <remarks>
	/// 引数は、各アプリの説明に合わせています。確かめた場所は docs/media-item-types.md の 3.3 節にあります。
	/// </remarks>
	/// <param name="mediaType">メディア種別。</param>
	/// <param name="stringProvider">説明の文字列プロバイダー。</param>
	/// <returns>引数の一覧。載せるものがない種別では空。</returns>
	public static IReadOnlyList<ArgumentPreset> GetPresets(MediaType mediaType, IStringProvider stringProvider) {
		return mediaType switch {
			MediaType.Image => [
				CreateFullScreenPreset("IrfanView", "{path} /fs"),
				CreateFullScreenPreset("BandiView", "-fullscreen {path}"),
			],
			MediaType.Video => [
				CreatePositionPreset("VLC", "--start-time={seconds} {path}"),
				CreatePositionPreset("mpv", "--start={seconds} {path}"),
				CreatePositionPreset("MPC-HC", "{path} /start {ms}"),
			],
			MediaType.Pdf => [
				CreatePositionPreset("SumatraPDF", "-page {page} {path}"),
				CreatePositionPreset("Adobe Acrobat", "/A \"page={page}\" {path}"),
				CreatePositionPreset("PDF-XChange Editor", "/A \"page={page}\" {path}"),
			],
			MediaType.Archive => [
				CreatePositionPreset("SumatraPDF", "-page {page} {path}"),
			],
			_ => [],
		};

		// 画像には開始位置がないため、全画面で開く引数を載せる。アプリの名前だけでは分からないので、ボタンにも書く
		ArgumentPreset CreateFullScreenPreset(string appName, string args) {
			return new(
				stringProvider.GetString("ExecutionProgramDialog_PresetFullScreenFormat", appName),
				stringProvider.GetString("ExecutionProgramDialog_PresetFullScreenDescription"),
				args,
				null);
		}

		ArgumentPreset CreatePositionPreset(string appName, string positionArgs) {
			return new(
				appName,
				stringProvider.GetString("ExecutionProgramDialog_PresetPositionDescriptionFormat", GetPositionMenuName(mediaType, stringProvider)),
				null,
				positionArgs);
		}
	}

	/// <summary>
	/// プレビューに使う見本のパスを返します。引用符の付き方も分かるように、名前に空白を入れます。
	/// </summary>
	/// <param name="mediaType">メディア種別。</param>
	/// <returns>見本のパス。</returns>
	public static string GetSamplePath(MediaType mediaType) {
		string[] parts = mediaType switch {
			MediaType.Video => ["C:", "Videos", "sample video.mp4"],
			MediaType.Pdf => ["C:", "Documents", "sample document.pdf"],
			MediaType.Archive => ["C:", "Books", "sample book.zip"],
			MediaType.FolderGroup => ["C:", "Pictures", "sample folder"],
			_ => ["C:", "Pictures", "sample photo.jpg"],
		};
		return string.Join(Path.DirectorySeparatorChar, parts);
	}

	/// <summary>
	/// プレビューに使う見本の開始位置を返します。
	/// </summary>
	/// <param name="mediaType">メディア種別。</param>
	/// <returns>見本の開始位置。位置を指定できない種別では <c>null</c>。</returns>
	public static StartPosition? GetSamplePosition(MediaType mediaType) {
		return mediaType switch {
			MediaType.Video => StartPosition.FromTime(TimeSpan.FromSeconds(83.5)),
			MediaType.Pdf or MediaType.Archive => StartPosition.FromPage(12),
			_ => null,
		};
	}

	/// <summary>
	/// プレースホルダーに、表示言語の説明を付けます。
	/// </summary>
	/// <param name="placeholders">プレースホルダーと、説明のリソースキー。</param>
	/// <param name="stringProvider">文字列プロバイダー。</param>
	/// <returns>説明を付けたプレースホルダーの一覧。</returns>
	private static ArgumentPlaceholder[] Localize((string Text, string Key)[] placeholders, IStringProvider stringProvider) {
		return [.. placeholders.Select(x => new ArgumentPlaceholder(x.Text, stringProvider.GetString(x.Key)))];
	}
}