using System.ComponentModel;
using MediaDeck.Composition.Interfaces.Tags;

namespace MediaDeck.ViewModels.Panes.RepositoryPanes;

/// <summary>
/// サイドバーの「タグ」タブに並べるタグ 1 件。
/// </summary>
public sealed class TagRepositoryItem : INotifyPropertyChanged {
	private int _usageCount;

	/// <summary>
	/// <see cref="TagRepositoryItem"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="model">タグ。</param>
	/// <param name="tagName">表示するタグ名。</param>
	/// <param name="usageCount">このタグが付いているアイテム数。</param>
	public TagRepositoryItem(ITagModel model, string tagName, int usageCount) {
		this.Model = model;
		this.TagName = tagName;
		this._usageCount = usageCount;
	}

	/// <inheritdoc />
	public event PropertyChangedEventHandler? PropertyChanged;

	/// <summary>
	/// タグモデルを取得します。
	/// </summary>
	public ITagModel Model {
		get;
	}

	/// <summary>
	/// 表示するタグ名を取得します。
	/// </summary>
	public string TagName {
		get;
	}

	/// <summary>
	/// このタグが付いているアイテム数を取得または設定します。
	/// </summary>
	public int UsageCount {
		get {
			return this._usageCount;
		}
		set {
			if (this._usageCount == value) {
				return;
			}
			this._usageCount = value;
			this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(this.UsageCount)));
		}
	}

	/// <summary>
	/// スクリーンリーダー等の項目名としてタグ名を返します。
	/// </summary>
	/// <returns>タグ名。</returns>
	public override string ToString() {
		return this.TagName;
	}
}