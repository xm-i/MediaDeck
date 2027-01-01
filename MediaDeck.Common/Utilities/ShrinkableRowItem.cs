namespace MediaDeck.Common.Utilities;

/// <summary>
/// <see cref="ShrinkableRowLayout"/> で横 1 行に並べる要素。
/// </summary>
/// <param name="Width">縮めないときの幅 (px)</param>
/// <param name="CanShrink">幅が足りないときに縮めてよいかどうか</param>
public readonly record struct ShrinkableRowItem(double Width, bool CanShrink);