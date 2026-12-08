using System;
using System.Drawing;
using Vortice.DirectWrite;
using YukkuriMovieMaker.Commons;
using YukkuriMovieMaker.Project.Items;

namespace TextShape.Text;

internal readonly struct TextLayoutDescription
{
	public double LineHeight { get; }

	public double LetterSpacing { get; }

	public string Text { get; }

	public string FixedText { get; }

	public WordWrap WordWrap { get; }

	public double MaxWidth { get; }

	public int Length { get; }

	public TextLayoutDescription(double lineHeight, double letterSpacing, string text, WordWrap wordWrap, double maxWidth)
	{
		LineHeight = lineHeight;
		LetterSpacing = letterSpacing;
		Text = text;
		FixedText = Text ?? string.Empty;
		FixedText = FixedText.Replace("\r\n", "\u200b\r\n") + "\u200b";
		WordWrap = wordWrap;
		MaxWidth = maxWidth;
		Length = TextDisplayUnits.Count(Text);
	}

	public IDWriteTextLayout CreateTextLayout(IDWriteFactory factory, IDWriteTextFormat textFormat)
	{
		IDWriteTextLayout layout = null;
		try
		{
			layout = factory.CreateTextLayout(FixedText, textFormat, 0f, 0f);
			using IDWriteTextLayout3 layout3 = layout.QueryInterface<IDWriteTextLayout3>();
			layout3.WordWrapping = (WordWrapping)WordWrap;
			if (textFormat.ReadingDirection == ReadingDirection.TopToBottom)
			{
				layout3.MaxHeight = (float)MaxWidth;
			}
			else
			{
				layout3.MaxWidth = (float)MaxWidth;
			}
			ApplyLineSpacing(layout3);
			layout3.SetCharacterSpacing(0f, (float)LetterSpacing, 0f, new TextRange
			{
				StartPosition = 0,
				Length = FixedText.Length
			});
			TextHelper.ApplyZeroTrailingAtLineEnds(layout3, FixedText);
			return layout;
		}
		catch (Exception)
		{
			layout?.Dispose();
			throw;
		}
	}

	private void ApplyLineSpacing(IDWriteTextLayout3 layout3)
	{
		float lineSpacingScale = (float)LineHeight / 100f;
		layout3.SetLineSpacing(LineSpacingMethod.Proportional, lineSpacingScale, lineSpacingScale);
	}

	public PointF CalculateDrawingPosition(IDWriteTextLayout layout, IDWriteTextFormat textFormat)
	{
		try
		{
			using IDWriteTextLayout3 layout3 = layout.QueryInterface<IDWriteTextLayout3>();
			LineMetrics[] naturalLines;
			try
			{
				layout3.SetLineSpacing(LineSpacingMethod.Default, 0f, 0f);
				naturalLines = layout3.LineMetrics;
			}
			finally
			{
				ApplyLineSpacing(layout3);
			}
			LineMetrics[] spacedLines = layout3.LineMetrics;
			float topPadding = spacedLines[0].Baseline - naturalLines[0].Baseline;
			float bottomPadding = spacedLines[^1].Height - spacedLines[^1].Baseline - (naturalLines[^1].Height - naturalLines[^1].Baseline);
			float newBaseline;
			if (textFormat.ParagraphAlignment != ParagraphAlignment.Near)
			{
				newBaseline = ((textFormat.ParagraphAlignment != ParagraphAlignment.Center) ? bottomPadding : ((bottomPadding - topPadding) / 2f));
			}
			else
			{
				newBaseline = 0f - topPadding;
			}
			if (textFormat.ReadingDirection == ReadingDirection.LeftToRight)
			{
				float layoutWidth = layout3.Metrics.LayoutWidth;
				return new PointF(textFormat.TextAlignment switch
				{
					TextAlignment.Leading => 0f, 
					TextAlignment.Center => (0f - layoutWidth) / 2f, 
					TextAlignment.Trailing => 0f - layoutWidth, 
					_ => throw new NotImplementedException(), 
				}, newBaseline);
			}
			float layoutHeight = layout3.Metrics.LayoutHeight;
			return new PointF(0f - newBaseline, textFormat.TextAlignment switch
			{
				TextAlignment.Leading => 0f, 
				TextAlignment.Center => (0f - layoutHeight) / 2f, 
				TextAlignment.Trailing => 0f - layoutHeight, 
				_ => throw new NotImplementedException(), 
			});
		}
		catch (Exception)
		{
			throw;
		}
	}
}
