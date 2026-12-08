using System;
using System.Numerics;
using Vortice.Direct2D1;
using YukkuriMovieMaker.Commons;
using YukkuriMovieMaker.Player.Video;

namespace TextShape.Text;

internal class SourceOutput : ISourceOutput, IDrawable, IDisposable
{
	private readonly DisposeCollector disposer = new DisposeCollector();

	private readonly bool dontDispose;

	private bool disposedValue;

	public ID2D1Image Output { get; private set; }

	public Vector2 Center { get; }

	public Vector2 DrawingOffset { get; }

	public TimeSpan TimeOffset { get; }

	public TimeSpan DurationOffset { get; }

	public int SourceIndex { get; set; } = -1;

	public int SourceCount { get; set; } = -1;

	public IVideoEffectProcessor DrawingEffect { get; private set; }

	public SourceOutput(ID2D1Image image, IVideoEffectProcessor drawingEffect, Vector2 drawingOffset = default(Vector2), Vector2 center = default(Vector2), TimeSpan timeOffset = default(TimeSpan), TimeSpan durationOffset = default(TimeSpan), bool dontDispose = false)
	{
		Output = image;
		DrawingEffect = drawingEffect;
		DrawingOffset = drawingOffset;
		Center = center;
		TimeOffset = timeOffset;
		DurationOffset = durationOffset;
		this.dontDispose = dontDispose;
		if (!dontDispose)
		{
			if (drawingEffect != null)
			{
				disposer.Collect(drawingEffect);
			}
			if ((object)image != null)
			{
				disposer.Collect(image);
			}
		}
	}

	protected virtual void Dispose(bool disposing)
	{
		if (!disposedValue)
		{
			if (!dontDispose)
			{
				DrawingEffect?.ClearInput();
			}
			disposer?.Dispose();
			disposedValue = true;
		}
	}

	public void Dispose()
	{
		Dispose(disposing: true);
		GC.SuppressFinalize(this);
	}
}
