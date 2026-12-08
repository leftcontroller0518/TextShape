using System;
using System.Collections.Generic;
using Vortice.Direct2D1;
using Vortice.DirectWrite;
using Vortice.Mathematics;

namespace TextShape.Text;

internal record RubyDrawTask(int OutputIndex, float LocalX, float LocalY, IDWriteTextLayout RubyLayout, double RotationZ, float RotCenterX, float RotCenterY, bool IsVertical = false)
{
	public Color4? ForegroundColorOverride { get; init; }

	public Color4? DecorationColorOverride { get; init; }

	public IReadOnlyList<(int start, int length, Color4 color)>? PerCharDecorations { get; init; }

	public IReadOnlyList<ID2D1SolidColorBrush>? ForegroundBrushes { get; init; }

	public float WorldX { get; init; }

	public float WorldY { get; init; }

	public bool IsSeparateOutput { get; init; }

	public TimeSpan TimeOffset { get; init; }

	public TimeSpan DurationOffset { get; init; }

	public float ScreenOffsetX { get; init; }

	public float ScreenOffsetY { get; init; }
}
