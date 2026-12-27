using MediaDeck.Core.Models.NotificationDispatcher;

namespace MediaDeck.Core.Tests;

/// <summary>
/// アプリ全体で 1 つの <see cref="FileNotifications"/> に通知を送るテストと、通知を受け取るテストをまとめるコレクション。
/// 同時に動かすと、ほかのテストの通知で同じ ID のファイルの内容が書き換わるため、1 つずつ順に動かします。
/// </summary>
[CollectionDefinition(Name)]
public sealed class FileNotificationsCollection {
	/// <summary>
	/// コレクションの名前。
	/// </summary>
	public const string Name = nameof(FileNotificationsCollection);
}