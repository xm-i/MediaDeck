using System.IO;
using Microsoft.UI.Xaml.Data;

namespace MediaDeck.MediaItemTypes.UI.Base.Converters;

/// <summary>
/// ファイルパスから表示用のファイル名（拡張子付き）またはフォルダ名を取得するコンバーター。
/// </summary>
public class FilePathToDisplayNameConverter : IValueConverter {
	/// <inheritdoc />
	public object Convert(object value, Type targetType, object parameter, string language) {
		if (value is string path && !string.IsNullOrEmpty(path)) {
			var trimmed = path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
			var fileName = Path.GetFileName(trimmed);
			return string.IsNullOrEmpty(fileName) ? path : fileName;
		}
		return string.Empty;
	}

	/// <inheritdoc />
	public object ConvertBack(object value, Type targetType, object parameter, string language) {
		throw new NotImplementedException();
	}
}