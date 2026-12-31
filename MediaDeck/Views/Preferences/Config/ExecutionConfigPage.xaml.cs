using System.IO;
using CommunityToolkit.Mvvm.DependencyInjection;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces;
using MediaDeck.ViewModels.Preferences.Config;

namespace MediaDeck.Views.Preferences.Config;

/// <summary>
/// 外部プログラム設定ページ。
/// </summary>
public sealed partial class ExecutionConfigPage : ExecutionConfigPageBase {
	/// <summary>
	/// <see cref="ExecutionConfigPage"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public ExecutionConfigPage() {
		this.InitializeComponent();
	}

	/// <summary>
	/// プログラムカードの見出し文字列を生成します。
	/// </summary>
	/// <param name="isInternal">MediaDeck の中で開く設定かどうか。</param>
	/// <param name="name">ツール名。</param>
	/// <param name="path">実行ファイルパス。</param>
	/// <param name="mediaType">メディアタイプ。</param>
	/// <returns>見出しに表示する文字列。</returns>
	public static string FormatProgramTitle(bool isInternal, string? name, string? path, MediaType mediaType) {
		if (isInternal) {
			return Ioc.Default.GetRequiredService<IStringProvider>().GetString($"Execution_ExecutionType_{nameof(ExecutionType.Internal)}");
		}
		if (!string.IsNullOrWhiteSpace(name)) {
			return name;
		}
		if (!string.IsNullOrWhiteSpace(path)) {
			var fileName = Path.GetFileNameWithoutExtension(path);
			if (!string.IsNullOrWhiteSpace(fileName)) {
				return fileName;
			}
			var fileNameWithExt = Path.GetFileName(path);
			if (!string.IsNullOrWhiteSpace(fileNameWithExt)) {
				return fileNameWithExt;
			}
		}
		return GetMediaTypeDisplayName(mediaType);
	}

	/// <summary>
	/// プログラムカードの補足文字列を生成します。
	/// </summary>
	/// <param name="isInternal">MediaDeck の中で開く設定かどうか。</param>
	/// <param name="path">実行ファイルパス。</param>
	/// <param name="mediaType">メディアタイプ。</param>
	/// <returns>補足に表示する文字列。</returns>
	public static string FormatProgramSubtitle(bool isInternal, string? path, MediaType mediaType) {
		if (!isInternal && !string.IsNullOrWhiteSpace(path)) {
			return path;
		}
		return GetMediaTypeDisplayName(mediaType);
	}

	private static string GetMediaTypeDisplayName(MediaType mediaType) {
		return Ioc.Default.GetRequiredService<IStringProvider>().GetString($"Group_MediaType_{mediaType}");
	}
}

/// <summary>
/// ExecutionConfigPage の基底クラス。PageBase を介して ViewModel プロパティを提供します。
/// </summary>
public abstract class ExecutionConfigPageBase : PageBase<ExecutionConfigPageViewModel>;