namespace MediaDeck.MediaItemTypes.Base.Models;

/// <summary>
/// 代表的なアプリに合わせた起動引数の組み合わせ。
/// </summary>
/// <param name="Label">ボタンに出す名前（アプリの名前）。</param>
/// <param name="Description">入れると何ができるかの説明。</param>
/// <param name="Args">通常の起動引数。この種別で入れるものがない場合は <c>null</c>（入力欄を変えない）。</param>
/// <param name="PositionArgs">位置指定の引数。この種別で入れるものがない場合は <c>null</c>（入力欄を変えない）。</param>
public sealed record ArgumentPreset(string Label, string Description, string? Args, string? PositionArgs) {
	/// <summary>
	/// 押す前に内容を確かめられるように、説明と、入る引数を並べた文字列。
	/// </summary>
	public string ToolTip {
		get {
			return string.Join(Environment.NewLine, new[] { this.Description, this.Args, this.PositionArgs }.Where(x => x is not null));
		}
	}
}