using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Media;
using Vortice.Direct2D1;
using Vortice.DirectWrite;
using Vortice.Mathematics;
using YukkuriMovieMaker.Commons;
using YukkuriMovieMaker.Player.Video;
using YukkuriMovieMaker.KanjiToYomi;
using YukkuriMovieMaker.Player.Video.Effects;
using TextShape.Text;
using YukkuriMovieMaker.Plugin;
using YukkuriMovieMaker.Project.Items;

namespace TextShape.Text;

internal class TextHelper
{
	internal static readonly string[] lineBreakTexts = new string[3] { "\r\n", "\r", "\n" };

	public static void ApplyZeroTrailingAtLineEnds(IDWriteTextLayout1 layout, string fixedText)
	{
		for (int i = 0; i < fixedText.Length; i++)
		{
			if (fixedText[i] == '\u200b')
			{
				layout.SetCharacterSpacing(0f, 0f, 0f, new TextRange(i, 1));
				if (i > 0)
				{
					layout.SetCharacterSpacing(0f, 0f, 0f, new TextRange(i - 1, 1));
				}
			}
		}
	}

	public static (string, ImmutableList<TextDecoration>) ApplyAsterisk(string text, ImmutableList<TextDecoration> decorations)
	{
		return (text, decorations);
	}

	public static (string, ImmutableList<TextDecoration>) ApplyNormalize(string text, ImmutableList<TextDecoration> decorations, bool isTrimEndSpace)
	{
		if (string.IsNullOrEmpty(text) || decorations.IsEmpty)
		{
			string normalizedText = SafeNormalize(text, NormalizationForm.FormC);
			if (string.IsNullOrEmpty(normalizedText) || !isTrimEndSpace)
			{
				return (normalizedText, decorations);
			}
			IEnumerable<string> lines = from x in normalizedText.Split(lineBreakTexts, StringSplitOptions.None)
				select x.TrimEnd();
			return (string.Join(Environment.NewLine, lines), decorations);
		}
		string resultText = string.Empty;
		List<TextDecoration> resultDecorations = decorations.ToList();
		int textPosition = 0;
		for (int i = 0; i < decorations.Count; i++)
		{
			TextDecoration decoration = decorations[i];
			TextDecoration nextDecoration = ((i + 1 < decorations.Count) ? decorations[i + 1] : null);
			int start = Math.Min(decoration.Start, text.Length);
			int length = Math.Min(decoration.Start + decoration.Length, text.Length) - start;
			if (textPosition < start)
			{
				string text2 = resultText;
				int num = textPosition;
				resultText = text2 + SafeNormalize(text.Substring(num, start - num), NormalizationForm.FormC);
			}
			textPosition += length;
			string currentText = text.Substring(start, length);
			currentText = SafeNormalize(currentText, NormalizationForm.FormC);
			if ((!decoration.IsLineBreak && nextDecoration != null && nextDecoration.IsLineBreak) & isTrimEndSpace)
			{
				currentText = currentText.TrimEnd();
			}
			resultText += currentText;
			if (currentText.Length != resultDecorations[i].Length)
			{
				resultDecorations[i] = resultDecorations[i] with
				{
					Length = currentText.Length
				};
				int delta = currentText.Length - decoration.Length;
				for (int j = i + 1; j < resultDecorations.Count; j++)
				{
					TextDecoration next = resultDecorations[j];
					next = next with
					{
						Start = next.Start + delta
					};
					resultDecorations[j] = next;
				}
			}
		}
		if (textPosition < text.Length)
		{
			resultText += SafeNormalize(text.Substring(textPosition), NormalizationForm.FormC);
		}
		return (resultText, ImmutableList.Create(new ReadOnlySpan<TextDecoration>(resultDecorations.Where((TextDecoration x) => x.Length > 0).ToArray())));
	}

	public static int[] BuildLayoutToCleanMap(string cleanText, string fixedText)
	{
		int[] map = new int[fixedText.Length];
		int cleanIdx = 0;
		for (int fixedIdx = 0; fixedIdx < fixedText.Length; fixedIdx++)
		{
			if (fixedText[fixedIdx] == '\u200b')
			{
				map[fixedIdx] = cleanIdx;
				continue;
			}
			map[fixedIdx] = cleanIdx;
			cleanIdx++;
		}
		return map;
	}

	public static List<int> CollectLineBreakPositions(string text)
	{
		List<int> positions = new List<int>();
		for (int i = 0; i < text.Length - 1; i++)
		{
			if (text[i] == '\r' && text[i + 1] == '\n')
			{
				positions.Add(i);
			}
		}
		return positions;
	}

	public static List<(int start, int length, double offsetX, double offsetY, bool isAbsoluteX, bool isAbsoluteY, bool isRelToAbsX, bool isRelToAbsY, int positionGroupId)> BuildPositionOffsets(ImmutableList<TextDecoration> decorations)
	{
		List<(int, int, double, double, bool, bool, bool, bool, int)> result = new List<(int, int, double, double, bool, bool, bool, bool, int)>();
		double? absoluteBaseX = null;
		double? absoluteBaseY = null;
		foreach (TextDecoration decoration in decorations)
		{
			if ((object)decoration != null && !decoration.IsLineBreak && (decoration.OffsetX != 0.0 || decoration.OffsetY != 0.0 || decoration.IsAbsolutePosition))
			{
				bool isRelToAbsX = false;
				bool isRelToAbsY = false;
				double entryOffsetX = decoration.OffsetX;
				double entryOffsetY = decoration.OffsetY;
				if (decoration.IsAbsoluteX)
				{
					absoluteBaseX = decoration.OffsetX;
				}
				else if (absoluteBaseX.HasValue)
				{
					isRelToAbsX = true;
					entryOffsetX = decoration.OffsetX - absoluteBaseX.Value;
				}
				if (decoration.IsAbsoluteY)
				{
					absoluteBaseY = decoration.OffsetY;
				}
				else if (absoluteBaseY.HasValue)
				{
					isRelToAbsY = true;
					entryOffsetY = decoration.OffsetY - absoluteBaseY.Value;
				}
				result.Add((decoration.Start, decoration.Length, entryOffsetX, entryOffsetY, decoration.IsAbsoluteX, decoration.IsAbsoluteY, isRelToAbsX, isRelToAbsY, decoration.PositionGroupId));
			}
		}
		return result;
	}

	public static List<(int start, int length, Color4 color)> BuildForegroundColors(ImmutableList<TextDecoration> decorations)
	{
		List<(int, int, Color4)> result = new List<(int, int, Color4)>();
		foreach (TextDecoration decoration in decorations)
		{
			if ((object)decoration != null && !decoration.IsLineBreak && decoration.Foreground.HasValue)
			{
				System.Windows.Media.Color c = decoration.Foreground.Value;
				result.Add(new ValueTuple<int, int, Color4>(item3: new Color4((float)(int)c.R / 255f, (float)(int)c.G / 255f, (float)(int)c.B / 255f, (float)(int)c.A / 255f), item1: decoration.Start, item2: decoration.Length));
			}
		}
		return result;
	}

	public static List<(int start, int length, Color4 color)> BuildDecorationColors(ImmutableList<TextDecoration> decorations)
	{
		List<(int, int, Color4)> result = new List<(int, int, Color4)>();
		foreach (TextDecoration decoration in decorations)
		{
			if ((object)decoration != null && !decoration.IsLineBreak && decoration.DecorationColor.HasValue)
			{
				System.Windows.Media.Color c = decoration.DecorationColor.Value;
				result.Add(new ValueTuple<int, int, Color4>(item3: new Color4((float)(int)c.R / 255f, (float)(int)c.G / 255f, (float)(int)c.B / 255f, (float)(int)c.A / 255f), item1: decoration.Start, item2: decoration.Length));
			}
		}
		return result;
	}

	public static List<(int start, int length, Style style)> BuildDecorationStyles(ImmutableList<TextDecoration> decorations)
	{
		List<(int, int, Style)> result = new List<(int, int, Style)>();
		foreach (TextDecoration decoration in decorations)
		{
			if ((object)decoration == null || decoration.IsLineBreak)
			{
				continue;
			}
			int? styleType = decoration.StyleType;
			if (styleType.HasValue)
			{
				int styleType2 = styleType.GetValueOrDefault();
				if (Enum.IsDefined(typeof(Style), styleType2))
				{
					result.Add((decoration.Start, decoration.Length, (Style)styleType2));
				}
			}
		}
		return result;
	}

	public static List<(int start, int length, double rotationZ)> BuildRotationEntries(ImmutableList<TextDecoration> decorations)
	{
		List<(int, int, double)> result = new List<(int, int, double)>();
		List<int> groupIds = new List<int>();
		foreach (TextDecoration d in decorations)
		{
			if ((object)d != null && !d.IsLineBreak && d.RotationZ != 0.0)
			{
				result.Add((d.Start, d.Length, d.RotationZ));
				groupIds.Add(d.RotationGroupId);
			}
		}
		for (int i = result.Count - 1; i > 0; i--)
		{
			if (result[i - 1].Item1 + result[i - 1].Item2 >= result[i].Item1 && result[i - 1].Item3 == result[i].Item3 && groupIds[i - 1] == groupIds[i])
			{
				int mergedEnd = Math.Max(result[i - 1].Item1 + result[i - 1].Item2, result[i].Item1 + result[i].Item2);
				result[i - 1] = (result[i - 1].Item1, mergedEnd - result[i - 1].Item1, result[i - 1].Item3);
				result.RemoveAt(i);
				groupIds.RemoveAt(i);
			}
		}
		return result;
	}

	public static List<(int start, int length)> BuildStrikethroughEntries(ImmutableList<TextDecoration> decorations)
	{
		List<(int, int)> result = new List<(int, int)>();
		foreach (TextDecoration d in decorations)
		{
			if ((object)d != null && !d.IsLineBreak && d.IsStrikethrough)
			{
				result.Add((d.Start, d.Length));
			}
		}
		return result;
	}

	public static List<(int start, int length)> BuildUnderlineEntries(ImmutableList<TextDecoration> decorations)
	{
		List<(int, int)> result = new List<(int, int)>();
		foreach (TextDecoration d in decorations)
		{
			if ((object)d != null && !d.IsLineBreak && d.IsUnderline)
			{
				result.Add((d.Start, d.Length));
			}
		}
		return result;
	}

	private static string SafeNormalize(string text, NormalizationForm form)
	{
		if (string.IsNullOrEmpty(text))
		{
			return text;
		}
		if (text.All((char x) => !char.IsControl(x) && !char.IsSurrogate(x) && x != '\ufffe' && x == '\uffff'))
		{
			try
			{
				return text.Normalize(form);
			}
			catch
			{
				return SafeNormalizeCore(text, form);
			}
		}
		return SafeNormalizeCore(text, form);
		static string SafeNormalizeCore(string s, NormalizationForm normalizationForm)
		{
			UnicodeEncoding unicodeEncoding = new UnicodeEncoding(bigEndian: false, byteOrderMark: false, throwOnInvalidBytes: false);
			return unicodeEncoding.GetString(unicodeEncoding.GetBytes(s)).Normalize(normalizationForm).Replace(new string((ReadOnlySpan<char>)new char[1] { '\ufffd' }), "");
		}
	}

	public static void ComposeOutputs(ID2D1DeviceContext deviceContext, IGraphicsDevicesAndContext devices, CustomTextRendererBase bgRenderer, CustomTextRendererBase fgRenderer, List<RubyDrawTask> rubyDrawTasks, RubyTextRenderer rubyRenderer, List<ISourceOutput> outputs, DisposeCollector disposer, double currentTimeMs, double durationMs, bool isVertical = false)
	{
		int outputCount = fgRenderer.Outputs.Count;
		for (int i = 0; i < outputCount; i++)
		{
			Vector2 visualCenter = Vector2.Zero;
			if (isVertical && fgRenderer.IsDevided && i < fgRenderer.DividedVisualCenters.Count)
			{
				visualCenter = fgRenderer.DividedVisualCenters[i];
			}
			ID2D1CommandList commandList = (ID2D1CommandList)(deviceContext.Target = deviceContext.CreateCommandList());
			deviceContext.BeginDraw();
			deviceContext.Clear(null);
			if (visualCenter != Vector2.Zero)
			{
				deviceContext.Transform = Matrix3x2.CreateTranslation(0f - visualCenter.X, 0f - visualCenter.Y);
			}
			ISourceOutput background = bgRenderer.Outputs[i];
			deviceContext.DrawImage(background.Output);
			ISourceOutput foreground = fgRenderer.Outputs[i];
			deviceContext.DrawImage(foreground.Output);
			if (visualCenter != Vector2.Zero)
			{
				deviceContext.Transform = Matrix3x2.Identity;
			}
			if (rubyDrawTasks != null && rubyRenderer != null)
			{
				RubyHelper.DrawRubyInCompositing(rubyDrawTasks, rubyRenderer, i, deviceContext, currentTimeMs, durationMs);
			}
			deviceContext.EndDraw();
			deviceContext.Target = null;
			commandList.Close();
			DrawingEffect drawingEffect = new DrawingEffect(devices);
			Vector2 drawingOffset = foreground.DrawingOffset + visualCenter;
			TimeSpan timeOffset = foreground.TimeOffset;
			TimeSpan durationOffset = foreground.DurationOffset;
			SourceOutput output = new SourceOutput(commandList, drawingEffect, drawingOffset, default, timeOffset, durationOffset);
			outputs.Add(output);
			disposer.Collect(output);
		}
	}

	public static IEnumerable<ISourceOutput> FilterDisplayOutputs(IReadOnlyList<ISourceOutput> outputs, bool isDevided, double displayInterval, double hideInterval, bool hasCharacterTiming, TimeSpan itemTime, TimeSpan itemDuration)
	{
		for (int i = 0; i < outputs.Count; i++)
		{
			if (outputs[i] is SourceOutput sourceOutput)
			{
				sourceOutput.SourceIndex = i;
				sourceOutput.SourceCount = outputs.Count;
			}
		}
		return from x in outputs
			where !isDevided || (displayInterval == 0.0 && !hasCharacterTiming) || TimeSpan.Zero <= itemTime + x.TimeOffset
			where !isDevided || (hideInterval == 0.0 && !hasCharacterTiming) || itemTime + x.TimeOffset < itemDuration + x.DurationOffset + x.TimeOffset
			select x;
	}
}
