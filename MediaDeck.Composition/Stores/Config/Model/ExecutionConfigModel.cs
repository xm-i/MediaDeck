using GenJsonConfig.Attributes;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.MediaItemTypes;
using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;
using Microsoft.Extensions.DependencyInjection;

namespace MediaDeck.Composition.Stores.Config.Model;

[Inject(InjectServiceLifetime.Singleton)]
[GenerateJsonConfigDto]
public class ExecutionConfigModel {
	private readonly IServiceProvider _serviceProvider;
	private IMediaItemTypeService _mediaItemTypeService {
		get {
			return field ??= this._serviceProvider.GetRequiredService<IMediaItemTypeService>();
		}
	}

	public ExecutionConfigModel(IServiceProvider serviceProvider) {
		this._serviceProvider = serviceProvider;
	}

	/// <summary>
	/// 実行プログラム
	/// </summary>
	public ObservableList<IExecutionProgramObjectModel> ExecutionPrograms {
		get;
	} = [];

	/// <summary>
	/// 外部プログラムを登録します。登録しただけでは、既定の開き方は変わりません。
	/// </summary>
	/// <param name="program">登録する外部プログラム。</param>
	public void AddProgram(IExecutionProgramObjectModel program) {
		// 何も登録していないときは MediaDeck の中で開く。登録したものが既定になってしまわないよう、そのことを設定に残してから加える
		if (this.GetDefaultProgram(program.MediaType) is null) {
			this.SetDefaultToMediaDeck(program.MediaType);
		}
		this.ExecutionPrograms.Add(program);
	}

	/// <summary>
	/// 外部プログラムの登録を削除します。既定の開き方だった場合は、残りの外部プログラムではなく、MediaDeck の中で開くように戻します。
	/// </summary>
	/// <param name="program">削除する外部プログラム。</param>
	public void RemoveProgram(IExecutionProgramObjectModel program) {
		var wasDefault = ReferenceEquals(this.GetDefaultProgram(program.MediaType), program);
		this.ExecutionPrograms.Remove(program);
		// 何も残らなければ MediaDeck の中で開くため、設定に残すものはない
		if (wasDefault && this.GetDefaultProgram(program.MediaType) is not null) {
			this.SetDefaultToMediaDeck(program.MediaType);
		}
	}

	/// <summary>
	/// 指定メディアタイプのデフォルト実行プログラムを取得
	/// </summary>
	public IExecutionProgramObjectModel? GetDefaultProgram(MediaType mediaType) {
		return this.ExecutionPrograms
			.Where(x => x.MediaType == mediaType)
			.FirstOrDefault(x => x.IsDefault.Value)
			?? this.ExecutionPrograms.FirstOrDefault(x => x.MediaType == mediaType);
	}

	/// <summary>
	/// 指定メディアタイプに紐付く全プログラムを取得
	/// </summary>
	public IReadOnlyList<IExecutionProgramObjectModel> GetPrograms(MediaType mediaType) {
		return this.ExecutionPrograms
			.Where(x => x.MediaType == mediaType)
			.ToList();
	}

	/// <summary>
	/// 既定の開き方を変えます。
	/// </summary>
	/// <param name="mediaType">対象のメディアタイプ。</param>
	/// <param name="program">既定にする外部プログラム。MediaDeck の中で開く場合は <c>null</c>。</param>
	public void SetDefaultProgram(MediaType mediaType, IExecutionProgramObjectModel? program) {
		if (program is null) {
			this.SetDefaultToMediaDeck(mediaType);
		} else {
			this.MarkAsDefault(program);
		}
	}

	/// <summary>
	/// 既定の開き方を、MediaDeck の中で開くようにします。
	/// 既定の印がないと、先頭の外部プログラムが既定になるため（<see cref="GetDefaultProgram"/>）、「MediaDeck 内で開く」の項目に印を付けて残します。項目がなければ作ります。
	/// </summary>
	/// <param name="mediaType">対象のメディアタイプ。</param>
	private void SetDefaultToMediaDeck(MediaType mediaType) {
		var program = this.ExecutionPrograms.FirstOrDefault(x => x.MediaType == mediaType && x.ExecutionType.Value == ExecutionType.Internal);
		if (program is null) {
			program = this._mediaItemTypeService.CreateExecutionProgramObjectModel(mediaType);
			program.ExecutionType.Value = ExecutionType.Internal;
			this.ExecutionPrograms.Add(program);
		}
		this.MarkAsDefault(program);
	}

	/// <summary>
	/// 指定されたプログラムに既定の印を付け、同じメディアタイプの他のプログラムの印を外します。
	/// </summary>
	/// <param name="defaultProgram">既定にするプログラム。</param>
	private void MarkAsDefault(IExecutionProgramObjectModel defaultProgram) {
		foreach (var program in this.GetPrograms(defaultProgram.MediaType)) {
			program.IsDefault.Value = ReferenceEquals(program, defaultProgram);
		}
	}
}