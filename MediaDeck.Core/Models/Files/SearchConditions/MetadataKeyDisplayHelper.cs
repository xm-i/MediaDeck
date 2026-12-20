using System.Globalization;
using System.Text.RegularExpressions;
using MediaDeck.Composition.Interfaces;

namespace MediaDeck.Core.Models.Files.SearchConditions;

/// <summary>
/// メタデータのキーを、画面に出す表示言語の名前にするヘルパー。
/// </summary>
/// <remarks>
/// データベースにはアプリが付けた英語のキー（<c>Format</c>、<c>BitRate</c> など）で保存し、検索条件もそのキーで探すため、
/// キーそのものは変えず、表示するときだけ名前を置き換える。カメラなどが付けたキー（Exif など）はそのまま表示する。
/// </remarks>
public static partial class MetadataKeyDisplayHelper {
	/// <summary>表示名のリソースキーの接頭辞。</summary>
	private const string ResourceKeyPrefix = "Metadata_Key_";

	/// <summary>アプリが付ける、表示名のあるキー。</summary>
	private static readonly HashSet<string> KnownKeys = new(StringComparer.Ordinal) {
		"Format",
		"Duration",
		"BitRate",
		"VideoCodec",
		"Resolution",
		"FrameRate",
		"AudioCodec",
		"Channels",
		"SubtitleCount",
		"PageCount",
	};

	/// <summary>字幕ごとのキー（<c>Subtitle 1</c>、<c>Subtitle 1 title</c>）。</summary>
	[GeneratedRegex(@"^Subtitle (?<number>\d+)(?: (?<tag>.+))?$", RegexOptions.CultureInvariant)]
	private static partial Regex SubtitleKeyRegex();

	/// <summary>
	/// メタデータのキーの表示名を取得します。表示名がないキーはそのまま返します。
	/// </summary>
	/// <param name="key">メタデータのキー。</param>
	/// <param name="stringProvider">多言語リソースプロバイダー。</param>
	/// <returns>表示名。</returns>
	public static string GetDisplayName(string? key, IStringProvider stringProvider) {
		ArgumentNullException.ThrowIfNull(stringProvider);
		if (string.IsNullOrEmpty(key)) {
			return string.Empty;
		}
		if (KnownKeys.Contains(key)) {
			return GetStringOrDefault(stringProvider, ResourceKeyPrefix + key, key);
		}
		var match = SubtitleKeyRegex().Match(key);
		if (match.Success && int.TryParse(match.Groups["number"].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var number)) {
			var tag = match.Groups["tag"];
			var resourceKey = tag.Success ? ResourceKeyPrefix + "SubtitleTagFormat" : ResourceKeyPrefix + "SubtitleFormat";
			var format = stringProvider.GetString(resourceKey);
			if (!string.IsNullOrEmpty(format) && format != resourceKey) {
				return tag.Success
					? stringProvider.GetString(resourceKey, number, tag.Value)
					: stringProvider.GetString(resourceKey, number);
			}
		}
		return key;
	}

	/// <summary>
	/// リソースの値を取得します。見つからない場合は既定値を返します。
	/// </summary>
	/// <param name="stringProvider">多言語リソースプロバイダー。</param>
	/// <param name="resourceKey">リソースキー。</param>
	/// <param name="defaultValue">既定値。</param>
	/// <returns>リソースの値または既定値。</returns>
	private static string GetStringOrDefault(IStringProvider stringProvider, string resourceKey, string defaultValue) {
		var value = stringProvider.GetString(resourceKey);
		return string.IsNullOrEmpty(value) || value == resourceKey ? defaultValue : value;
	}
}