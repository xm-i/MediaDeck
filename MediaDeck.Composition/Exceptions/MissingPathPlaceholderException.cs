namespace MediaDeck.Composition.Exceptions;

/// <summary>
/// 外部プログラムの起動引数が設定されているのに、ファイルのパスを表す <c>{path}</c> が含まれていない場合にスローされる例外です。
/// <c>{path}</c> がないとファイルが外部プログラムに渡らず、何も開かないまま起動してしまうため、起動前に検出して利用者に知らせます。
/// </summary>
public sealed class MissingPathPlaceholderException : Exception {
	/// <summary>
	/// 起動しようとした外部プログラムの表示名を取得します。名前が設定されていない場合はプログラムのファイル名です。
	/// </summary>
	public string ProgramName {
		get;
	}

	/// <summary>
	/// <see cref="MissingPathPlaceholderException"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="programName">起動しようとした外部プログラムの表示名。</param>
	public MissingPathPlaceholderException(string programName)
		: base($"The arguments of the external program '{programName}' do not contain {{path}}.") {
		this.ProgramName = programName;
	}
}