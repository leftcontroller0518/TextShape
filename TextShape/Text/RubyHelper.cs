using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Windows.Media;
using Vortice.Direct2D1;
using Vortice.DirectWrite;
using Vortice.Mathematics;
using YukkuriMovieMaker.Commons;
using YukkuriMovieMaker.Player.Video;
using YukkuriMovieMaker.Player.Video.Effects;
using YukkuriMovieMaker.Project.Items;

namespace TextShape.Text;

internal static class RubyHelper
{
	public static List<RubyDrawTask> PrepareRubyDrawTasks(ImmutableList<RubyInfo> rubyInfos, IDWriteTextFormat textFormat, IDWriteTextLayout textLayout, IDWriteFactory factory, string? cleanText, bool isVertical, double fontSize, double letterSpacing, bool isDevided, int mainOutputCount, IReadOnlyDictionary<int, (float x, float y, float advance, float strOff)> rubyParentPositions, IReadOnlyDictionary<int, (float x, float y)> rubyParentScreenOffsets, IReadOnlyList<ISourceOutput> foregroundOutputs, IReadOnlyList<(int start, int length, double rotationZ)> rotationEntries, IReadOnlyDictionary<int, (float startAdvance, float totalAdvance)> rotationRangeDimensions, IReadOnlyDictionary<int, float> positionStartAdvances, float textOriginXValue, float textOriginYValue, double displayInterval = 0.0, double hideInterval = 0.0, int textLength = 0, CharacterTimingInfo? characterTiming = null, TypewriterAnimationDirection displayDirection = TypewriterAnimationDirection.FromFirst, TypewriterAnimationDirection hideDirection = TypewriterAnimationDirection.FromFirst, IReadOnlyList<(int start, int length, Color4 color)>? foregroundColors = null, IReadOnlyList<(int start, int length, Color4 color)>? decorationColors = null, IGraphicsDevicesAndContext? devices = null, IReadOnlyDictionary<int, int>? dividedOutputIndexByCleanPosition = null)
	{
		List<RubyDrawTask> tasks = new List<RubyDrawTask>();
		int[] cleanToDisplayIndexMap = TextDisplayUnits.BuildCleanToDisplayIndexMap(cleanText ?? string.Empty);
		int[] displayIndexToCleanMap = TextDisplayUnits.BuildDisplayIndexToCleanMap(cleanText ?? string.Empty);
		textLayout.GetLineMetrics(null, out var lineCount);
		LineMetrics[] lineMetricsArr = new LineMetrics[lineCount];
		int actualLineCount;
		if (lineCount > 0)
		{
			textLayout.GetLineMetrics(lineMetricsArr, out actualLineCount);
		}
		float baseAscent = ((lineCount > 0) ? lineMetricsArr[0].Baseline : (textFormat.FontSize * 0.8f));
		List<int> lineBreakPositions = TextHelper.CollectLineBreakPositions(cleanText ?? string.Empty);
		foreach (RubyInfo ruby in rubyInfos)
		{
			System.Windows.Media.Color? foreground = ruby.Foreground;
			Color4? color;
			if (foreground.HasValue)
			{
				System.Windows.Media.Color rubyForeground = foreground.GetValueOrDefault();
				color = new Color4((float)(int)rubyForeground.R / 255f, (float)(int)rubyForeground.G / 255f, (float)(int)rubyForeground.B / 255f, (float)(int)rubyForeground.A / 255f);
			}
			else
			{
				color = null;
			}
			Color4? rubyFgOverride = color;
			foreground = ruby.DecorationColor;
			Color4? color2;
			if (foreground.HasValue)
			{
				System.Windows.Media.Color rubyDecorationColor = foreground.GetValueOrDefault();
				color2 = new Color4((float)(int)rubyDecorationColor.R / 255f, (float)(int)rubyDecorationColor.G / 255f, (float)(int)rubyDecorationColor.B / 255f, (float)(int)rubyDecorationColor.A / 255f);
			}
			else
			{
				color2 = null;
			}
			Color4? rubyDecorOverride = color2;
			if (foregroundColors != null)
			{
				foreach (var (start, length, color3) in foregroundColors)
				{
					if (ruby.Start >= start && ruby.Start < start + length)
					{
						Color4 valueOrDefault = rubyFgOverride.GetValueOrDefault();
						if (!rubyFgOverride.HasValue)
						{
							valueOrDefault = color3;
							rubyFgOverride = valueOrDefault;
						}
						break;
					}
				}
			}
			if (decorationColors != null)
			{
				foreach (var (start2, length2, color4) in decorationColors)
				{
					if (ruby.Start >= start2 && ruby.Start < start2 + length2)
					{
						Color4 valueOrDefault = rubyDecorOverride.GetValueOrDefault();
						if (!rubyDecorOverride.HasValue)
						{
							valueOrDefault = color4;
							rubyDecorOverride = valueOrDefault;
						}
						break;
					}
				}
			}
			float parentFontSize = (float)fontSize;
			string parentFontFamily = ruby.Font ?? textFormat.FontFamilyName;
			FontWeight parentFontWeight = ((ruby.Bold ?? false) ? FontWeight.Bold : textFormat.FontWeight);
			FontStyle parentFontStyle = ((ruby.Italic ?? false) ? FontStyle.Italic : textFormat.FontStyle);
			int parentLayoutStart = ruby.Start + Enumerable.Count(lineBreakPositions, (int p) => p < ruby.Start);
			TextRange textRange;
			try
			{
				textLayout.GetFontSize(parentLayoutStart, out var actualSize, out textRange);
				if (actualSize > 0f)
				{
					parentFontSize = actualSize;
				}
				if (!ruby.Bold.HasValue)
				{
					textLayout.GetFontWeight(parentLayoutStart, out parentFontWeight, out textRange);
				}
				if (!ruby.Italic.HasValue)
				{
					textLayout.GetFontStyle(parentLayoutStart, out parentFontStyle, out textRange);
				}
				textLayout.GetFontFamilyNameLength(parentLayoutStart, out var nameLen, out textRange);
				if (nameLen > 0)
				{
					nint namePtr = Marshal.AllocHGlobal((nameLen + 1) * 2);
					try
					{
						textLayout.GetFontFamilyName(parentLayoutStart, namePtr, nameLen + 1);
						string name = Marshal.PtrToStringUni(namePtr);
						if (string.IsNullOrEmpty(ruby.Font) && !string.IsNullOrEmpty(name))
						{
							parentFontFamily = name;
						}
					}
					finally
					{
						Marshal.FreeHGlobal(namePtr);
					}
				}
			}
			catch
			{
			}
			float parentAscent = baseAscent;
			try
			{
				using IDWriteTextFormat parentFormat = factory.CreateTextFormat(parentFontFamily, null, parentFontWeight, parentFontStyle, textFormat.FontStretch, parentFontSize);
				if (isVertical)
				{
					parentFormat.ReadingDirection = ReadingDirection.TopToBottom;
					parentFormat.FlowDirection = FlowDirection.RightToLeft;
				}
				using IDWriteTextLayout parentLayout = factory.CreateTextLayout("A", parentFormat, isVertical ? 0f : float.MaxValue, isVertical ? float.MaxValue : 0f);
				parentLayout.GetLineMetrics(null, out var pLineCount);
				if (pLineCount > 0)
				{
					LineMetrics[] pLineMetrics = new LineMetrics[pLineCount];
					parentLayout.GetLineMetrics(pLineMetrics, out actualLineCount);
					parentAscent = pLineMetrics[0].Baseline;
				}
			}
			catch
			{
			}
			float rubyFontSize = parentFontSize * (float)(ruby.FontSizePercent / 100.0);
			rubyFontSize = Math.Max(1f, rubyFontSize);
			using IDWriteTextFormat rubyFormat = factory.CreateTextFormat(parentFontFamily, null, parentFontWeight, parentFontStyle, textFormat.FontStretch, rubyFontSize);
			rubyFormat.TextAlignment = TextAlignment.Leading;
			if (isVertical)
			{
				rubyFormat.ReadingDirection = ReadingDirection.TopToBottom;
				rubyFormat.FlowDirection = FlowDirection.RightToLeft;
			}
			IDWriteTextLayout rubyLayout = null;
			List<ID2D1SolidColorBrush> rubyForegroundBrushes = null;
			try
			{
				rubyLayout = factory.CreateTextLayout(ruby.RubyText, rubyFormat, isVertical ? 0f : float.MaxValue, isVertical ? float.MaxValue : 0f);
				if (letterSpacing != 0.0)
				{
					using IDWriteTextLayout3 rubyLayout3 = rubyLayout.QueryInterface<IDWriteTextLayout3>();
					float trailingSpacing = (float)letterSpacing;
					textRange = new TextRange
					{
						StartPosition = 0,
						Length = ruby.RubyText.Length
					};
					rubyLayout3.SetCharacterSpacing(0f, trailingSpacing, 0f, textRange);
					if (ruby.RubyText.Length > 0)
					{
						textRange = new TextRange
						{
							StartPosition = ruby.RubyText.Length - 1,
							Length = 1
						};
						rubyLayout3.SetCharacterSpacing(0f, 0f, 0f, textRange);
					}
				}
				rubyForegroundBrushes = new List<ID2D1SolidColorBrush>();
				List<(int, int, Color4)> rubyPerCharDecorations = new List<(int, int, Color4)>();
				if (ruby.RubyDecorations != null && ruby.RubyDecorations.Count > 0)
				{
					foreach (TextDecoration dec in ruby.RubyDecorations)
					{
						if (dec.IsLineBreak)
						{
							continue;
						}
						int decStart = Math.Max(0, dec.Start);
						int decEnd = Math.Min(ruby.RubyText.Length, dec.Start + dec.Length);
						if (decStart >= decEnd)
						{
							continue;
						}
						textRange = new TextRange
						{
							StartPosition = decStart,
							Length = decEnd - decStart
						};
						TextRange range = textRange;
						if (dec.IsBold)
						{
							rubyLayout.SetFontWeight(FontWeight.Bold, range);
						}
						if (dec.IsItalic)
						{
							rubyLayout.SetFontStyle(FontStyle.Italic, range);
						}
						if (!string.IsNullOrEmpty(dec.Font))
						{
							rubyLayout.SetFontFamilyName(dec.Font, range);
						}
						if (dec.Scale != 1.0 && dec.Scale > 0.0)
						{
							rubyLayout.SetFontSize(Math.Max(1f, rubyFontSize * (float)dec.Scale), range);
						}
						foreground = dec.Foreground;
						if (foreground.HasValue)
						{
							System.Windows.Media.Color fg = foreground.GetValueOrDefault();
							if (devices != null)
							{
								Color4 fgColor4 = new Color4((float)(int)fg.R / 255f, (float)(int)fg.G / 255f, (float)(int)fg.B / 255f, (float)(int)fg.A / 255f);
								ID2D1SolidColorBrush brush = devices.DeviceContext.CreateSolidColorBrush(fgColor4);
								rubyForegroundBrushes.Add(brush);
								rubyLayout.SetDrawingEffect(brush, range);
							}
						}
						foreground = dec.DecorationColor;
						if (foreground.HasValue)
						{
							System.Windows.Media.Color dc = foreground.GetValueOrDefault();
							rubyPerCharDecorations.Add((decStart, decEnd - decStart, new Color4((float)(int)dc.R / 255f, (float)(int)dc.G / 255f, (float)(int)dc.B / 255f, (float)(int)dc.A / 255f)));
						}
					}
				}
				TextMetrics rubyMetrics = rubyLayout.Metrics;
				bool hasAnimation = displayInterval > 0.0 || hideInterval > 0.0 || (object)characterTiming != null;
				bool needsPerCharRuby = isDevided || (!isDevided & hasAnimation);
				if (needsPerCharRuby)
				{
					rubyLayout.GetClusterMetrics(null, out var rubyClusterCount);
					ClusterMetrics[] rubyClusters = new ClusterMetrics[rubyClusterCount];
					if (rubyClusterCount > 0)
					{
						rubyLayout.GetClusterMetrics(rubyClusters, out actualLineCount);
					}
					float totalRubyAdvance = 0f;
					ClusterMetrics[] array = rubyClusters;
					for (actualLineCount = 0; actualLineCount < array.Length; actualLineCount++)
					{
						ClusterMetrics c = array[actualLineCount];
						totalRubyAdvance += c.Width;
					}
					float parentStart = float.MaxValue;
					float parentEnd = float.MinValue;
					float basePerp = 0f;
					double rubyRotationZ = 0.0;
					float worldPivotX = 0f;
					float worldPivotY = 0f;
					foreach (var (rStart, rLen, rotZ) in rotationEntries)
					{
						if (ruby.Start < rStart || ruby.Start >= rStart + rLen)
						{
							continue;
						}
						rubyRotationZ = rotZ;
						if (!rotationRangeDimensions.TryGetValue(rStart, out (float, float) rdim))
						{
							break;
						}
						float rangeCenterAdv = rdim.Item1 + rdim.Item2 / 2f;
						(float, float, float, float) rpPos2;
						float startAdv2;
						if (isVertical)
						{
							if (rubyParentPositions.TryGetValue(ruby.Start, out (float, float, float, float) rpPos) && positionStartAdvances.TryGetValue(ruby.Start, out var startAdv))
							{
								worldPivotY = rpPos.Item2 - startAdv + rangeCenterAdv;
								(worldPivotX, _, _, _) = rpPos;
								break;
							}
							worldPivotY = textOriginYValue + rangeCenterAdv;
							if (rubyParentPositions.TryGetValue(ruby.Start, out (float, float, float, float) fallbackPos))
							{
								(worldPivotX, _, _, _) = fallbackPos;
							}
						}
						else if (rubyParentPositions.TryGetValue(ruby.Start, out rpPos2) && positionStartAdvances.TryGetValue(ruby.Start, out startAdv2))
						{
							worldPivotX = rpPos2.Item1 - startAdv2 + rangeCenterAdv;
							worldPivotY = rpPos2.Item2 - rpPos2.Item4;
						}
						else
						{
							worldPivotX = textOriginXValue + rangeCenterAdv;
							if (rubyParentPositions.TryGetValue(ruby.Start, out (float, float, float, float) fallbackPos2))
							{
								worldPivotY = fallbackPos2.Item2 - fallbackPos2.Item4;
							}
						}
						break;
					}
					List<(float, TimeSpan, TimeSpan)> parentTimeOffsets = new List<(float, TimeSpan, TimeSpan)>();
					for (int i = ruby.Start; i < ruby.Start + ruby.Length; i++)
					{
						if (rubyParentPositions.TryGetValue(i, out (float, float, float, float) pPos))
						{
							float charStart;
							float charEnd;
							if (isVertical)
							{
								charStart = pPos.Item2;
								charEnd = pPos.Item2 + pPos.Item3;
								(basePerp, _, _, _) = pPos;
							}
							else
							{
								charStart = pPos.Item1;
								charEnd = pPos.Item1 + pPos.Item3;
								basePerp = pPos.Item2;
							}
							if (charStart < parentStart)
							{
								parentStart = charStart;
							}
							if (charEnd > parentEnd)
							{
								parentEnd = charEnd;
							}
							float charCenter = (charStart + charEnd) / 2f;
							if (i < foregroundOutputs.Count)
							{
								parentTimeOffsets.Add((charCenter, foregroundOutputs[i].TimeOffset, foregroundOutputs[i].DurationOffset));
							}
							else
							{
								parentTimeOffsets.Add((charCenter, TimeSpan.Zero, TimeSpan.Zero));
							}
						}
					}
					if (parentStart >= parentEnd)
					{
						rubyLayout.Dispose();
						rubyLayout = null;
						DisposeBrushes(ref rubyForegroundBrushes);
						continue;
					}
					float num = (parentStart + parentEnd) / 2f;
					float totalRubyLayoutSize = (isVertical ? rubyMetrics.Height : rubyMetrics.Width);
					float rubyStartAlongText = num - totalRubyLayoutSize / 2f;
					float rubyCharPerpSize;
					if (isVertical)
					{
						rubyCharPerpSize = rubyMetrics.Width;
					}
					else
					{
						rubyLayout.GetLineMetrics(null, out var rlc);
						LineMetrics[] rlm = new LineMetrics[rlc];
						if (rlc > 0)
						{
							rubyLayout.GetLineMetrics(rlm, out actualLineCount);
						}
						rubyCharPerpSize = ((rlc > 0) ? rlm[0].Height : rubyMetrics.Height);
					}
					float rubyAdvAccum = 0f;
					int rubyCharIdx = 0;
					for (int ci = 0; ci < rubyClusterCount; ci++)
					{
						float clusterWidth = rubyClusters[ci].Width;
						int clusterLen = rubyClusters[ci].Length;
						_ = clusterWidth / 2f;
						TimeSpan charTimeOffset = TimeSpan.Zero;
						TimeSpan charDurationOffset = TimeSpan.Zero;
						if (needsPerCharRuby && ruby.Length > 0)
						{
							int parentDisplayStart = ToDisplayIndex(ruby.Start);
							int parentDisplayCount = Math.Max(1, ToDisplayIndex(ruby.Start + ruby.Length) - parentDisplayStart);
							int parentLocalIdx = ((rubyClusterCount > 0) ? ((int)Math.Floor((double)ci * (double)parentDisplayCount / (double)rubyClusterCount)) : 0);
							parentLocalIdx = Math.Clamp(parentLocalIdx, 0, parentDisplayCount - 1);
							int parentGlyphPosition = ToCleanPosition(parentDisplayStart + parentLocalIdx);
							int effectiveTextLen = textLength;
							int effectivePos = ToDisplayIndex(parentGlyphPosition);
							CharacterTimingSection sec = null;
							if ((object)characterTiming != null)
							{
								foreach (CharacterTimingSection s in characterTiming.Sections)
								{
									if (parentGlyphPosition >= s.Start && parentGlyphPosition < s.Start + s.Length)
									{
										sec = s;
										break;
									}
								}
								if ((object)sec != null)
								{
									int secStartDisplay = ToDisplayIndex(sec.Start);
									effectiveTextLen = ToDisplayIndex(sec.Start + sec.Length) - secStartDisplay;
									effectivePos = ToDisplayIndex(parentGlyphPosition) - secStartDisplay;
								}
							}
							actualLineCount = displayDirection switch
							{
								TypewriterAnimationDirection.FromFirst => effectivePos, 
								TypewriterAnimationDirection.FromLast => effectiveTextLen - 1 - effectivePos, 
								_ => effectivePos, 
							};
							int dIdx = actualLineCount;
							actualLineCount = hideDirection switch
							{
								TypewriterAnimationDirection.FromFirst => effectivePos, 
								TypewriterAnimationDirection.FromLast => effectiveTextLen - 1 - effectivePos, 
								_ => effectivePos, 
							};
							int hIdx = actualLineCount;
							if ((object)characterTiming != null && parentGlyphPosition < characterTiming.DisplayTimesMs.Length)
							{
								double value = 0.0 - characterTiming.DisplayTimesMs[parentGlyphPosition];
								double hideTimeMs = ((parentGlyphPosition < characterTiming.HideTimesMs.Length) ? characterTiming.HideTimesMs[parentGlyphPosition] : double.MaxValue);
								_ = double.MaxValue;
								charTimeOffset = TimeSpan.FromMilliseconds(value);
								int parentOutputIdx = ToOutputIndex(parentGlyphPosition);
								if (parentOutputIdx >= 0 && parentOutputIdx < foregroundOutputs.Count)
								{
									charDurationOffset = foregroundOutputs[parentOutputIdx].DurationOffset;
								}
							}
							else
							{
								double rawTimeOffset = Math.Min(0.0, (0.0 - displayInterval) * (double)dIdx);
								double value2 = Math.Min(0.0, (0.0 - hideInterval) * (double)(effectiveTextLen - 1 - hIdx));
								charTimeOffset = TimeSpan.FromMilliseconds(rawTimeOffset);
								charDurationOffset = TimeSpan.FromMilliseconds(value2);
							}
						}
						float rubyCharWorldX;
						float rubyCharWorldY;
						if (isVertical)
						{
							rubyCharWorldX = basePerp + parentAscent + rubyCharPerpSize + (float)ruby.OffsetX;
							rubyCharWorldY = rubyStartAlongText + rubyAdvAccum + (float)ruby.OffsetY;
						}
						else
						{
							rubyCharWorldX = rubyStartAlongText + rubyAdvAccum + (float)ruby.OffsetX;
							rubyCharWorldY = basePerp - parentAscent - rubyCharPerpSize + (float)ruby.OffsetY;
						}
						float scrOffX = 0f;
						float scrOffY = 0f;
						if (rubyParentScreenOffsets.TryGetValue(ruby.Start, out (float, float) scrOff))
						{
							if (rubyRotationZ != 0.0)
							{
								(scrOffX, scrOffY) = scrOff;
							}
							else
							{
								rubyCharWorldX += scrOff.Item1;
								rubyCharWorldY += scrOff.Item2;
							}
						}
						string rubyCharText = ruby.RubyText.Substring(rubyCharIdx, clusterLen);
						using IDWriteTextFormat charFormat = factory.CreateTextFormat(parentFontFamily, null, parentFontWeight, parentFontStyle, textFormat.FontStretch, rubyFontSize);
						if (isVertical)
						{
							charFormat.ReadingDirection = ReadingDirection.TopToBottom;
							charFormat.FlowDirection = FlowDirection.RightToLeft;
						}
						IDWriteTextLayout charLayout = factory.CreateTextLayout(rubyCharText, charFormat, 0f, 0f);
						Color4? charFgOverride = rubyFgOverride;
						Color4? charDecOverride = rubyDecorOverride;
						if (ruby.RubyDecorations != null)
						{
							foreach (TextDecoration dec2 in ruby.RubyDecorations)
							{
								if (!dec2.IsLineBreak && rubyCharIdx >= dec2.Start && rubyCharIdx < dec2.Start + dec2.Length)
								{
									foreground = dec2.Foreground;
									if (foreground.HasValue)
									{
										System.Windows.Media.Color fg2 = foreground.GetValueOrDefault();
										charFgOverride = new Color4((float)(int)fg2.R / 255f, (float)(int)fg2.G / 255f, (float)(int)fg2.B / 255f, (float)(int)fg2.A / 255f);
									}
									foreground = dec2.DecorationColor;
									if (foreground.HasValue)
									{
										System.Windows.Media.Color dc2 = foreground.GetValueOrDefault();
										charDecOverride = new Color4((float)(int)dc2.R / 255f, (float)(int)dc2.G / 255f, (float)(int)dc2.B / 255f, (float)(int)dc2.A / 255f);
									}
								}
							}
						}
						foreach (TextDecoration dec3 in ruby.RubyDecorations ?? ImmutableList<TextDecoration>.Empty)
						{
							if (!dec3.IsLineBreak && dec3.Start + dec3.Length > rubyCharIdx && dec3.Start < rubyCharIdx + clusterLen)
							{
								textRange = new TextRange
								{
									StartPosition = 0,
									Length = clusterLen
								};
								TextRange charRange = textRange;
								if (dec3.IsBold)
								{
									charLayout.SetFontWeight(FontWeight.Bold, charRange);
								}
								if (dec3.IsItalic)
								{
									charLayout.SetFontStyle(FontStyle.Italic, charRange);
								}
								if (!string.IsNullOrEmpty(dec3.Font))
								{
									charLayout.SetFontFamilyName(dec3.Font, charRange);
								}
								if (dec3.Scale != 1.0 && dec3.Scale > 0.0)
								{
									charLayout.SetFontSize(Math.Max(1f, rubyFontSize * (float)dec3.Scale), charRange);
								}
							}
						}
						if (isDevided)
						{
							tasks.Add(new RubyDrawTask(0, 0f, 0f, charLayout, rubyRotationZ, worldPivotX, worldPivotY, isVertical)
							{
								IsSeparateOutput = true,
								WorldX = rubyCharWorldX,
								WorldY = rubyCharWorldY,
								TimeOffset = charTimeOffset,
								DurationOffset = charDurationOffset,
								ScreenOffsetX = scrOffX,
								ScreenOffsetY = scrOffY,
								ForegroundColorOverride = charFgOverride,
								DecorationColorOverride = charDecOverride
							});
						}
						else
						{
							tasks.Add(new RubyDrawTask(0, rubyCharWorldX, rubyCharWorldY, charLayout, rubyRotationZ, worldPivotX, worldPivotY, isVertical)
							{
								IsSeparateOutput = false,
								TimeOffset = charTimeOffset,
								DurationOffset = charDurationOffset,
								ScreenOffsetX = scrOffX,
								ScreenOffsetY = scrOffY,
								ForegroundColorOverride = charFgOverride,
								DecorationColorOverride = charDecOverride
							});
						}
						rubyAdvAccum += clusterWidth;
						rubyCharIdx += clusterLen;
					}
					rubyLayout.Dispose();
					rubyLayout = null;
					DisposeBrushes(ref rubyForegroundBrushes);
					continue;
				}
				float minX = float.MaxValue;
				float maxXAdv = float.MinValue;
				float baseY = 0f;
				float minY = float.MaxValue;
				float maxYAdv = float.MinValue;
				float baseX = 0f;
				bool found = false;
				for (int i2 = ruby.Start; i2 < ruby.Start + ruby.Length; i2++)
				{
					if (!rubyParentPositions.TryGetValue(i2, out (float, float, float, float) pos))
					{
						continue;
					}
					if (isVertical)
					{
						if (pos.Item2 < minY)
						{
							minY = pos.Item2;
						}
						if (pos.Item2 + pos.Item3 > maxYAdv)
						{
							maxYAdv = pos.Item2 + pos.Item3;
						}
						(baseX, _, _, _) = pos;
					}
					else
					{
						if (pos.Item1 < minX)
						{
							(minX, _, _, _) = pos;
						}
						if (pos.Item1 + pos.Item3 > maxXAdv)
						{
							maxXAdv = pos.Item1 + pos.Item3;
						}
						baseY = pos.Item2;
					}
					found = true;
				}
				if (!found)
				{
					rubyLayout.Dispose();
					rubyLayout = null;
					DisposeBrushes(ref rubyForegroundBrushes);
					continue;
				}
				double rubyRotationZ2 = 0.0;
				float localX;
				float localY;
				float rotPivotX;
				float rotPivotY;
				if (isVertical)
				{
					float num2 = (minY + maxYAdv) / 2f;
					localX = baseX + parentAscent + rubyMetrics.Width + (float)ruby.OffsetX;
					localY = num2 - rubyMetrics.Height / 2f + (float)ruby.OffsetY;
					rotPivotX = baseX;
					rotPivotY = num2;
				}
				else
				{
					float baseCenterX = (minX + maxXAdv) / 2f;
					localX = baseCenterX - rubyMetrics.Width / 2f + (float)ruby.OffsetX;
					localY = baseY - parentAscent - rubyMetrics.Height + (float)ruby.OffsetY;
					rotPivotX = baseCenterX;
					rotPivotY = baseY;
				}
				float fullScrOffX = 0f;
				float fullScrOffY = 0f;
				if (rubyParentScreenOffsets.TryGetValue(ruby.Start, out (float, float) scrOff2))
				{
					(fullScrOffX, fullScrOffY) = scrOff2;
				}
				foreach (var (rStart2, rLen2, rotZ2) in rotationEntries)
				{
					if (ruby.Start < rStart2 || ruby.Start >= rStart2 + rLen2)
					{
						continue;
					}
					rubyRotationZ2 = rotZ2;
					if (!rotationRangeDimensions.TryGetValue(rStart2, out (float, float) dim))
					{
						break;
					}
					float rangeCenterAdv2 = dim.Item1 + dim.Item2 / 2f;
					(float, float, float, float) rpPos4;
					float startAdv4;
					if (isVertical)
					{
						if (rubyParentPositions.TryGetValue(ruby.Start, out (float, float, float, float) rpPos3) && positionStartAdvances.TryGetValue(ruby.Start, out var startAdv3))
						{
							rotPivotY = rpPos3.Item2 - startAdv3 + rangeCenterAdv2;
							(rotPivotX, _, _, _) = rpPos3;
						}
						else
						{
							rotPivotY = textOriginYValue + rangeCenterAdv2;
							rotPivotX = baseX;
						}
					}
					else if (rubyParentPositions.TryGetValue(ruby.Start, out rpPos4) && positionStartAdvances.TryGetValue(ruby.Start, out startAdv4))
					{
						rotPivotX = rpPos4.Item1 - startAdv4 + rangeCenterAdv2;
						rotPivotY = baseY - rpPos4.Item4;
					}
					else
					{
						rotPivotX = textOriginXValue + rangeCenterAdv2;
						if (rubyParentPositions.TryGetValue(ruby.Start, out (float, float, float, float) fallbackPos3))
						{
							rotPivotY = baseY - fallbackPos3.Item4;
						}
					}
					break;
				}
				tasks.Add(new RubyDrawTask(0, localX, localY, rubyLayout, rubyRotationZ2, rotPivotX, rotPivotY)
				{
					ScreenOffsetX = fullScrOffX,
					ScreenOffsetY = fullScrOffY,
					ForegroundColorOverride = rubyFgOverride,
					DecorationColorOverride = rubyDecorOverride,
					PerCharDecorations = ((rubyPerCharDecorations.Count > 0) ? rubyPerCharDecorations : null),
					ForegroundBrushes = ((rubyForegroundBrushes.Count > 0) ? rubyForegroundBrushes : null)
				});
				rubyLayout = null;
				rubyForegroundBrushes = null;
			}
			catch
			{
				rubyLayout?.Dispose();
				DisposeBrushes(ref rubyForegroundBrushes);
				CleanupRubyTasks(tasks, null);
				throw;
			}
		}
		return tasks;
		int ToCleanPosition(int displayIndex)
		{
			return displayIndexToCleanMap[Math.Clamp(displayIndex, 0, displayIndexToCleanMap.Length - 1)];
		}
		int ToDisplayIndex(int cleanPosition)
		{
			return cleanToDisplayIndexMap[Math.Clamp(cleanPosition, 0, cleanToDisplayIndexMap.Length - 1)];
		}
		int ToOutputIndex(int cleanPosition)
		{
			if (dividedOutputIndexByCleanPosition == null || !dividedOutputIndexByCleanPosition.TryGetValue(cleanPosition, out var outputIndex))
			{
				return -1;
			}
			return outputIndex;
		}
	}

	public static void DrawRubyInCompositing(IReadOnlyList<RubyDrawTask> rubyDrawTasks, RubyTextRenderer rubyRenderer, int outputIndex, ID2D1DeviceContext deviceContext, double currentTimeMs = 0.0, double durationMs = double.MaxValue)
	{
		foreach (RubyDrawTask task in rubyDrawTasks)
		{
			if (task.IsSeparateOutput || task.OutputIndex != outputIndex)
			{
				continue;
			}
			if (task.TimeOffset != TimeSpan.Zero || task.DurationOffset != TimeSpan.Zero)
			{
				double timeOffsetMs = task.TimeOffset.TotalMilliseconds;
				double durationOffsetMs = task.DurationOffset.TotalMilliseconds;
				if (currentTimeMs + timeOffsetMs < 0.0 || (durationMs < double.MaxValue && currentTimeMs >= durationMs + durationOffsetMs))
				{
					continue;
				}
			}
			int num;
			if (task.RotationZ == 0.0 && task.ScreenOffsetX == 0f)
			{
				num = ((task.ScreenOffsetY != 0f) ? 1 : 0);
				if (num == 0)
				{
					goto IL_015a;
				}
			}
			else
			{
				num = 1;
			}
			Matrix3x2 transform = Matrix3x2.Identity;
			if (task.RotationZ != 0.0)
			{
				transform = Matrix3x2.CreateRotation((float)(task.RotationZ * Math.PI / 180.0), new Vector2(task.RotCenterX, task.RotCenterY));
			}
			if (task.ScreenOffsetX != 0f || task.ScreenOffsetY != 0f)
			{
				transform *= Matrix3x2.CreateTranslation(task.ScreenOffsetX, task.ScreenOffsetY);
			}
			deviceContext.Transform = transform;
			goto IL_015a;
			IL_015a:
			Color4 savedFg = rubyRenderer.ForegroundColor;
			Color4 savedStyle = rubyRenderer.StyleColor;
			IReadOnlyList<(int, int, Color4)> savedPerCharDec = rubyRenderer.PerCharDecorations;
			if (task.ForegroundColorOverride.HasValue)
			{
				rubyRenderer.ForegroundColor = task.ForegroundColorOverride.Value;
			}
			if (task.DecorationColorOverride.HasValue)
			{
				rubyRenderer.StyleColor = task.DecorationColorOverride.Value;
			}
			rubyRenderer.PerCharDecorations = task.PerCharDecorations;
			task.RubyLayout.Draw(IntPtr.Zero, rubyRenderer, task.LocalX, task.LocalY);
			rubyRenderer.ForegroundColor = savedFg;
			rubyRenderer.StyleColor = savedStyle;
			rubyRenderer.PerCharDecorations = savedPerCharDec;
			if (num != 0)
			{
				deviceContext.Transform = Matrix3x2.Identity;
			}
		}
	}

	public static void CreateSeparateRubyOutputs(IReadOnlyList<RubyDrawTask> rubyDrawTasks, RubyTextRenderer rubyRenderer, ID2D1DeviceContext deviceContext, IGraphicsDevicesAndContext devices, List<ISourceOutput> outputs, DisposeCollector disposer)
	{
		foreach (RubyDrawTask task in rubyDrawTasks)
		{
			if (!task.IsSeparateOutput)
			{
				continue;
			}
			Color4 savedFg = rubyRenderer.ForegroundColor;
			Color4 savedStyle = rubyRenderer.StyleColor;
			IReadOnlyList<(int, int, Color4)> savedPerCharDec = rubyRenderer.PerCharDecorations;
			if (task.ForegroundColorOverride.HasValue)
			{
				rubyRenderer.ForegroundColor = task.ForegroundColorOverride.Value;
			}
			if (task.DecorationColorOverride.HasValue)
			{
				rubyRenderer.StyleColor = task.DecorationColorOverride.Value;
			}
			rubyRenderer.PerCharDecorations = task.PerCharDecorations;
			float vcX;
			float vcY;
			ID2D1CommandList rubyCommandList;
			if (task.IsVertical)
			{
				using ID2D1CommandList tempList = deviceContext.CreateCommandList();
				deviceContext.Target = tempList;
				deviceContext.BeginDraw();
				deviceContext.Clear(null);
				task.RubyLayout.Draw(IntPtr.Zero, rubyRenderer, 0f, 0f);
				deviceContext.EndDraw();
				deviceContext.Target = null;
				tempList.Close();
				float ha = rubyRenderer.LastGlyphAdvance / 2f;
				float so = rubyRenderer.LastStrikethroughOffset;
				float lastBaselineOriginX = rubyRenderer.LastBaselineOriginX;
				float by = rubyRenderer.LastBaselineOriginY;
				float vertCenter = (rubyRenderer.LastIsVerticalUpright ? 0f : (0f - so));
				vcX = lastBaselineOriginX - vertCenter;
				vcY = by + ha;
				rubyCommandList = (ID2D1CommandList)(deviceContext.Target = deviceContext.CreateCommandList());
				deviceContext.BeginDraw();
				deviceContext.Clear(null);
				Matrix3x2 transform = Matrix3x2.CreateTranslation(0f - vcX, 0f - vcY);
				if (task.RotationZ != 0.0)
				{
					float rotRad = (float)(task.RotationZ * Math.PI / 180.0);
					transform *= Matrix3x2.CreateRotation(rotRad);
				}
				deviceContext.Transform = transform;
				deviceContext.DrawImage(tempList);
				deviceContext.Transform = Matrix3x2.Identity;
				deviceContext.EndDraw();
				deviceContext.Target = null;
				rubyCommandList.Close();
			}
			else
			{
				TextMetrics metrics = task.RubyLayout.Metrics;
				vcX = metrics.Width / 2f;
				vcY = metrics.Height / 2f;
				rubyCommandList = (ID2D1CommandList)(deviceContext.Target = deviceContext.CreateCommandList());
				deviceContext.BeginDraw();
				deviceContext.Clear(null);
				if (task.RotationZ != 0.0)
				{
					float rotRad2 = (float)(task.RotationZ * Math.PI / 180.0);
					deviceContext.Transform = Matrix3x2.CreateRotation(rotRad2);
				}
				task.RubyLayout.Draw(IntPtr.Zero, rubyRenderer, 0f - vcX, 0f - vcY);
				if (task.RotationZ != 0.0)
				{
					deviceContext.Transform = Matrix3x2.Identity;
				}
				deviceContext.EndDraw();
				deviceContext.Target = null;
				rubyCommandList.Close();
			}
			rubyRenderer.ForegroundColor = savedFg;
			rubyRenderer.StyleColor = savedStyle;
			rubyRenderer.PerCharDecorations = savedPerCharDec;
			float centerWorldX = task.WorldX + vcX;
			float centerWorldY = task.WorldY + vcY;
			if (task.RotationZ != 0.0)
			{
				float x = (float)(task.RotationZ * Math.PI / 180.0);
				float cosR = MathF.Cos(x);
				float sinR = MathF.Sin(x);
				float dx = centerWorldX - task.RotCenterX;
				float dy = centerWorldY - task.RotCenterY;
				centerWorldX = task.RotCenterX + dx * cosR - dy * sinR;
				centerWorldY = task.RotCenterY + dx * sinR + dy * cosR;
			}
			centerWorldX += task.ScreenOffsetX;
			centerWorldY += task.ScreenOffsetY;
			ID2D1CommandList image = rubyCommandList;
			DrawingEffect drawingEffect = new DrawingEffect(devices);
			Vector2 drawingOffset = new Vector2(centerWorldX, centerWorldY);
			TimeSpan timeOffset = task.TimeOffset;
			TimeSpan durationOffset = task.DurationOffset;
			SourceOutput rubyOutput = new SourceOutput(image, drawingEffect, drawingOffset, default, timeOffset, durationOffset);
			outputs.Add(rubyOutput);
			disposer.Collect(rubyOutput);
		}
	}

	private static void DisposeBrushes(ref List<ID2D1SolidColorBrush>? brushes)
	{
		if (brushes == null)
		{
			return;
		}
		foreach (ID2D1SolidColorBrush brush in brushes)
		{
			brush.Dispose();
		}
		brushes = null;
	}

	public static void CleanupRubyTasks(List<RubyDrawTask>? rubyDrawTasks, RubyTextRenderer? rubyRenderer)
	{
		if (rubyDrawTasks != null)
		{
			foreach (RubyDrawTask task in rubyDrawTasks)
			{
				task.RubyLayout.Dispose();
				if (task.ForegroundBrushes == null)
				{
					continue;
				}
				foreach (ID2D1SolidColorBrush foregroundBrush in task.ForegroundBrushes)
				{
					foregroundBrush.Dispose();
				}
			}
		}
		rubyRenderer?.Dispose();
	}
}
