using MediaDeck.Common.Base;
using MediaDeck.Composition.Stores.State.Model;
using MediaDeck.Core.Models.Repositories;

namespace MediaDeck.ViewModels.Panes.RepositoryPanes;

/// <summary>
/// 各リポジトリペインの基底 ViewModel。
/// リポジトリ種別、表示名、アイコン、および対応するモデルへの参照を提供します。
/// </summary>
/// <param name="repositoryType">リポジトリ種別。</param>
/// <param name="name">リポジトリの表示名。</param>
/// <param name="model">リポジトリモデル。</param>
public class RepositoryViewModelBase(RepositoryType repositoryType, string name, RepositoryBase model) : ViewModelBase {
	/// <summary>
	/// リポジトリ種別を取得します。
	/// </summary>
	public RepositoryType RepositoryType {
		get;
	} = repositoryType;

	/// <summary>
	/// リポジトリの表示名を取得します。
	/// </summary>
	public string Name {
		get;
	} = name;

	/// <summary>
	/// リポジトリのアイコン（Segoe Fluent Icons のグリフ文字）を取得します。
	/// </summary>
	public string IconGlyph {
		get;
	} = GetIconGlyph(repositoryType);

	/// <summary>
	/// リポジトリモデルを取得します。
	/// </summary>
	public RepositoryBase Model {
		get;
	} = model;

	/// <summary>
	/// リポジトリ種別に対応するアイコンを取得します。Windows 10 のフォントにもあるものだけを使います。
	/// </summary>
	/// <param name="repositoryType">リポジトリ種別。</param>
	/// <returns>Segoe Fluent Icons のグリフ文字。</returns>
	/// <exception cref="ArgumentOutOfRangeException">アイコンのない種別を渡した場合。</exception>
	private static string GetIconGlyph(RepositoryType repositoryType) {
		return repositoryType switch {
			RepositoryType.Folder => "\uE8B7",
			RepositoryType.Album => "\uE8F1",
			RepositoryType.Tag => "\uE8EC",
			RepositoryType.Address => "\uE707",
			RepositoryType.History => "\uE81C",
			_ => throw new ArgumentOutOfRangeException(nameof(repositoryType), repositoryType, null)
		};
	}
}