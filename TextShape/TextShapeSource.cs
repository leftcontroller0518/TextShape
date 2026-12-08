using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Drawing;
using System.Linq;
using System.Windows.Media;
using TextShape.Text;
using TextHelper = TextShape.Text.TextHelper;
using Vortice.Direct2D1;
using Vortice.DirectWrite;
using Vortice.Mathematics;
using YukkuriMovieMaker.Commons;
using YukkuriMovieMaker.Player.Video;
using YukkuriMovieMaker.Plugin;
using YukkuriMovieMaker.Project.Items;
using YukkuriMovieMaker.Settings;

namespace TextShape;

internal sealed class TextShapeSource : IShapeSource, IDrawable, IDisposable
{
	private readonly DisposeCollector disposer = new DisposeCollector();

	private readonly IGraphicsDevicesAndContext devices;

	private readonly TextShapeParameter parameter;

	private TextFormatDescription textFormatDescription;

	private TextLayoutDescription textLayoutDescription;

	private readonly CustomTextForegroundRenderer customTextForegroundRenderer;

	private readonly CustomTextBackgroundRenderer customTextBackgroundRenderer;

	private readonly IDWriteFactory factory;

	private IDWriteTextFormat? textFormat;

	private IDWriteTextLayout? textLayout;

	private PointF textLayoutPosition;

	private TypewriterAnimationDirection displayDirection;

	private double displayInterval;

	private TypewriterAnimationDirection hideDirection;

	private double hideInterval;

	private int start;

	private int end;

	private TimeSpan time;

	private TimeSpan duration;

	private System.Windows.Media.Color textColor;

	private Style style;

	private System.Windows.Media.Color styleColor;

	private bool underline;

	private bool strikethrough;

	private ImmutableList<TextDecoration> decorations = ImmutableList<TextDecoration>.Empty;

	private ImmutableList<RubyInfo> rubyInfos = ImmutableList<RubyInfo>.Empty;

	private readonly Dictionary<System.Windows.Media.Color, ID2D1SolidColorBrush> customTextBrushes = new Dictionary<System.Windows.Media.Color, ID2D1SolidColorBrush>();

	private readonly List<ISourceOutput> outputs = new List<ISourceOutput>();

	private ID2D1CommandList? commandList;

	private bool disposedValue;

	public ID2D1Image Output => commandList ?? throw new InvalidOperationException("commandListがnullです。事前にUpdateを呼び出す必要があります。");

	public TextShapeSource(IGraphicsDevicesAndContext devices, TextShapeParameter parameter)
	{
		this.devices = devices;
		this.parameter = parameter;
		DWrite.DWriteCreateFactory<IDWriteFactory>(out IDWriteFactory? createdFactory);
		factory = createdFactory ?? throw new InvalidOperationException("DirectWrite ファクトリの作成に失敗しました。");
		disposer.Collect(factory);
		customTextBackgroundRenderer = new CustomTextBackgroundRenderer(this.devices);
		disposer.Collect(customTextBackgroundRenderer);
		customTextForegroundRenderer = new CustomTextForegroundRenderer(this.devices);
		disposer.Collect(customTextForegroundRenderer);
	}

	private bool UpdateResource(TimelineItemSourceDescription desc)
	{
		bool isChanged = false;
		bool isTextFormatChanged = false;
		bool isTextLayoutChanged = false;
		int fps = desc.FPS;
		int length = desc.ItemDuration.Frame;
		TimeSpan time = desc.ItemPosition.Time;
		TimeSpan duration = desc.ItemDuration.Time;
		TypewriterAnimationDirection displayDirection = parameter.DisplayDirection;
		TypewriterAnimationDirection hideDirection = parameter.HideDirection;
		int frame = desc.ItemPosition.Frame;
		string currentText = parameter.Text ?? string.Empty;
		ImmutableList<TextDecoration> currentDecorations = parameter.Decorations ?? ImmutableList<TextDecoration>.Empty;
		(string, ImmutableList<TextDecoration>) tuple = TextHelper.ApplyAsterisk(currentText, currentDecorations);
		currentText = tuple.Item1;
		currentDecorations = tuple.Item2;
		tuple = TextHelper.ApplyNormalize(currentText, currentDecorations, parameter.IsTrimEndSpace);
		currentText = tuple.Item1;
		currentDecorations = tuple.Item2;
		BasePoint currentBasePoint = parameter.BasePoint;
		double currentLetterSpacing = parameter.LetterSpacing2.GetValue(frame, length, fps);
		double currentFontSize = Math.Max(1.0, parameter.FontSize.GetValue(frame, length, fps));
		(string, ImmutableList<TextDecoration>, ImmutableList<TimingTag>, ImmutableList<RubyInfo>) tuple2 = ControlTagParser.Parse(currentText, currentDecorations, currentFontSize, parameter.Font, parameter.Bold, parameter.Italic, currentBasePoint >= BasePoint.VTopRight, currentLetterSpacing);
		currentText = tuple2.Item1;
		currentDecorations = tuple2.Item2;
		ImmutableList<TimingTag> currentTimingTags = tuple2.Item3;
		ImmutableList<RubyInfo> currentRubyInfos = tuple2.Item4;
		CharacterTimingInfo? currentCharacterTiming = ControlTagParser.CalculateCharacterTimings(currentText.Length, currentTimingTags, parameter.DisplayInterval, (int)displayDirection, (int)hideDirection, GetHashCode() + currentText.Length, currentText);
		if ((object)currentCharacterTiming != null)
		{
			(currentText, currentDecorations, currentCharacterTiming, currentRubyInfos) = ControlTagParser.FilterActiveSections(currentText, currentDecorations, currentCharacterTiming, time.TotalMilliseconds, currentRubyInfos);
		}
		TextFormatDescription currentTextFormatDescription = new TextFormatDescription(parameter.Font, parameter.Bold, parameter.Italic, currentFontSize, parameter.BasePoint);
		TextLayoutDescription currentTextLayoutDescription = new TextLayoutDescription(parameter.LineHeight2.GetValue(frame, length, fps), currentLetterSpacing, currentText, parameter.WordWrap, parameter.MaxWidth.GetValue(frame, length, fps));
		if (textFormat == null || !object.Equals(textFormatDescription, currentTextFormatDescription))
		{
			isChanged = true;
			isTextFormatChanged = true;
			ClearInputAndDisposeCommandList();
			textFormatDescription = currentTextFormatDescription;
			if (textFormat != null)
			{
				IDWriteTextFormat oldTextFormat = textFormat;
				disposer.RemoveAndDispose(ref oldTextFormat);
			}
			textFormat = textFormatDescription.CreateTextFormat(factory);
			disposer.Collect(textFormat);
			customTextForegroundRenderer.TextFormat = textFormat;
			customTextBackgroundRenderer.TextFormat = textFormat;
		}
		if (!isChanged && !rubyInfos.SequenceEqual(currentRubyInfos))
		{
			isChanged = true;
			ClearInputAndDisposeCommandList();
		}
		if (((textLayout == null) | isChanged) || !object.Equals(textLayoutDescription, currentTextLayoutDescription))
		{
			isChanged = true;
			isTextLayoutChanged = true;
			ClearInputAndDisposeCommandList();
			textLayoutDescription = currentTextLayoutDescription;
			if (textLayout != null)
			{
				IDWriteTextLayout oldTextLayout = textLayout;
				disposer.RemoveAndDispose(ref oldTextLayout);
			}
			textLayout = textLayoutDescription.CreateTextLayout(factory, textFormat);
			disposer.Collect(textLayout);
			customTextBackgroundRenderer.TextLayout = textLayout;
			customTextForegroundRenderer.TextLayout = textLayout;
			customTextBackgroundRenderer.TextLength = textLayoutDescription.Length;
			customTextForegroundRenderer.TextLength = textLayoutDescription.Length;
			int[] layoutToCleanMap = TextHelper.BuildLayoutToCleanMap(currentText, textLayoutDescription.FixedText);
			customTextBackgroundRenderer.LayoutToCleanMap = layoutToCleanMap;
			customTextForegroundRenderer.LayoutToCleanMap = layoutToCleanMap;
			int[] cleanToDisplayIndexMap = TextDisplayUnits.BuildCleanToDisplayIndexMap(currentText);
			int[] displayIndexToCleanMap = TextDisplayUnits.BuildDisplayIndexToCleanMap(currentText);
			customTextBackgroundRenderer.CleanToDisplayIndexMap = cleanToDisplayIndexMap;
			customTextForegroundRenderer.CleanToDisplayIndexMap = cleanToDisplayIndexMap;
			customTextBackgroundRenderer.DisplayIndexToCleanMap = displayIndexToCleanMap;
			customTextForegroundRenderer.DisplayIndexToCleanMap = displayIndexToCleanMap;
			int seed = GetHashCode() + (textLayoutDescription.Text?.Length ?? 0);
			customTextBackgroundRenderer.RandomSeed = seed;
			customTextForegroundRenderer.RandomSeed = seed;
		}
		if (textColor != parameter.FontColor)
		{
			isChanged = true;
			textColor = parameter.FontColor;
			ClearInputAndDisposeCommandList();
			customTextForegroundRenderer.ForegroundColor = new Color4(textColor.R / 255f, textColor.G / 255f, textColor.B / 255f, textColor.A / 255f);
		}
		if (styleColor != parameter.StyleColor)
		{
			isChanged = true;
			styleColor = parameter.StyleColor;
			ClearInputAndDisposeCommandList();
			customTextBackgroundRenderer.StyleColor = new Color4(styleColor.R / 255f, styleColor.G / 255f, styleColor.B / 255f, styleColor.A / 255f);
		}
		if ((style != parameter.Style) | isTextFormatChanged)
		{
			isChanged = true;
			style = parameter.Style;
			ClearInputAndDisposeCommandList();
			customTextBackgroundRenderer.Style = style;
		}
		if (displayInterval != parameter.DisplayInterval || hideInterval != parameter.HideInterval || this.displayDirection != displayDirection || this.hideDirection != hideDirection)
		{
			isChanged = true;
			displayInterval = parameter.DisplayInterval;
			hideInterval = parameter.HideInterval;
			this.displayDirection = displayDirection;
			this.hideDirection = hideDirection;
			ClearInputAndDisposeCommandList();
			customTextForegroundRenderer.IsDevided = false;
			customTextBackgroundRenderer.IsDevided = false;
			customTextForegroundRenderer.DisplayInterval = displayInterval;
			customTextBackgroundRenderer.DisplayInterval = displayInterval;
			customTextForegroundRenderer.HideInterval = hideInterval;
			customTextBackgroundRenderer.HideInterval = hideInterval;
			customTextForegroundRenderer.DisplayDirection = displayDirection;
			customTextBackgroundRenderer.DisplayDirection = displayDirection;
			customTextForegroundRenderer.HideDirection = hideDirection;
			customTextBackgroundRenderer.HideDirection = hideDirection;
		}
		if (customTextForegroundRenderer.CharacterTiming != currentCharacterTiming)
		{
			isChanged = true;
			ClearInputAndDisposeCommandList();
			customTextForegroundRenderer.CharacterTiming = currentCharacterTiming;
			customTextBackgroundRenderer.CharacterTiming = currentCharacterTiming;
		}
		bool hasTimingAnimation = (object)currentCharacterTiming != null;
		if ((hasTimingAnimation || 0.0 < parameter.DisplayInterval || 0.0 < parameter.HideInterval) && (this.time != time || this.duration != duration))
		{
			this.time = time;
			this.duration = duration;
			customTextForegroundRenderer.Time = time;
			customTextBackgroundRenderer.Time = time;
			customTextForegroundRenderer.Duration = duration;
			customTextBackgroundRenderer.Duration = duration;
			var (start, end) = customTextForegroundRenderer.GetTextRange();
			if (this.start != start || this.end != end)
			{
				this.start = start;
				this.end = end;
				isChanged = true;
				ClearInputAndDisposeCommandList();
			}
		}
		if (isTextLayoutChanged || underline != parameter.Underline || strikethrough != parameter.Strikethrough || decorations.Count != currentDecorations.Count || Enumerable.Range(0, currentDecorations.Count).Any((int i) => decorations[i] != currentDecorations[i]))
		{
			isChanged = true;
			underline = parameter.Underline;
			strikethrough = parameter.Strikethrough;
			foreach (var (_, brush) in customTextBrushes)
			{
				brush.Dispose();
				disposer.Remove(brush);
			}
			customTextBrushes.Clear();
			ClearInputAndDisposeCommandList();
			decorations = currentDecorations;
			YukkuriMovieMaker.Settings.Font font = (from f in SettingsBase<FontSettings>.Default.SystemFonts.Concat(SettingsBase<FontSettings>.Default.CustomFonts)
				where f.FontName == currentTextFormatDescription.FontName
				select f).FirstOrDefault(new YukkuriMovieMaker.Settings.Font());
			List<int> textLineBreakPositions = TextHelper.CollectLineBreakPositions(currentText);
			if (decorations.IsEmpty)
			{
				TextRange range = new TextRange(0, textLayoutDescription.FixedText.Length);
				textLayout.SetFontWeight((Vortice.DirectWrite.FontWeight)((currentTextFormatDescription.IsBold && font.CanonicalFontWeight < YukkuriMovieMaker.Settings.FontWeight.Bold) ? YukkuriMovieMaker.Settings.FontWeight.Bold : font.CanonicalFontWeight), range);
				textLayout.SetFontStyle((Vortice.DirectWrite.FontStyle)(currentTextFormatDescription.IsItalic ? YukkuriMovieMaker.Settings.FontStyle.Italic : font.CanonicalFontStyle), range);
				textLayout.SetFontStretch((Vortice.DirectWrite.FontStretch)font.CanonicalFontStretch, range);
				textLayout.SetFontFamilyName(font.CanonicalFontName, range);
				textLayout.SetFontSize((float)Math.Max(1.0, currentTextFormatDescription.FontSize), range);
				textLayout.SetDrawingEffect(null, range);
				using IDWriteTextLayout1 layout1 = textLayout.QueryInterface<IDWriteTextLayout1>();
				layout1.SetCharacterSpacing(0f, (float)textLayoutDescription.LetterSpacing, 0f, range);
				TextHelper.ApplyZeroTrailingAtLineEnds(layout1, textLayoutDescription.FixedText);
			}
			else
			{
				using IDWriteTextLayout1 layout2 = textLayout.QueryInterface<IDWriteTextLayout1>();
				TextRange fullRange = new TextRange(0, textLayoutDescription.FixedText.Length);
				textLayout.SetFontWeight((Vortice.DirectWrite.FontWeight)((currentTextFormatDescription.IsBold && font.CanonicalFontWeight < YukkuriMovieMaker.Settings.FontWeight.Bold) ? YukkuriMovieMaker.Settings.FontWeight.Bold : font.CanonicalFontWeight), fullRange);
				textLayout.SetFontStyle((Vortice.DirectWrite.FontStyle)(currentTextFormatDescription.IsItalic ? YukkuriMovieMaker.Settings.FontStyle.Italic : font.CanonicalFontStyle), fullRange);
				textLayout.SetFontStretch((Vortice.DirectWrite.FontStretch)font.CanonicalFontStretch, fullRange);
				textLayout.SetFontFamilyName(font.CanonicalFontName, fullRange);
				textLayout.SetFontSize((float)Math.Max(1.0, currentTextFormatDescription.FontSize), fullRange);
				textLayout.SetDrawingEffect(null, fullRange);
				layout2.SetCharacterSpacing(0f, (float)textLayoutDescription.LetterSpacing, 0f, fullRange);
				foreach (TextDecoration decoration in decorations)
				{
					if ((object)decoration == null || decoration.IsLineBreak)
					{
						continue;
					}
					int lineBreaksBefore = textLineBreakPositions.Count((int p) => p < decoration.Start);
					int lineBreaksInRange = textLineBreakPositions.Count((int p) => p >= decoration.Start && p < decoration.Start + decoration.Length);
					bool endsWithNewLine = currentText.Length != 0 && (currentText[^1] == '\n' || currentText[^1] == '\r');
					bool reachesTextEnd = !endsWithNewLine && currentText.Length <= decoration.Start + decoration.Length;
					int rangeStart = decoration.Start + lineBreaksBefore;
					int rangeLength = decoration.Length + lineBreaksInRange + (reachesTextEnd ? 1 : 0);
					TextRange range2 = new TextRange(rangeStart, Math.Max(0, Math.Min(rangeLength, textLayoutDescription.FixedText.Length - rangeStart)));
					YukkuriMovieMaker.Settings.Font decorationFont = (from f in SettingsBase<FontSettings>.Default.SystemFonts.Concat(SettingsBase<FontSettings>.Default.CustomFonts)
						where f.FontName == decoration.Font
						select f).FirstOrDefault(font);
					textLayout.SetFontWeight((Vortice.DirectWrite.FontWeight)(((decoration.IsBold || currentTextFormatDescription.IsBold) && decorationFont.CanonicalFontWeight < YukkuriMovieMaker.Settings.FontWeight.Bold) ? YukkuriMovieMaker.Settings.FontWeight.Bold : decorationFont.CanonicalFontWeight), range2);
					textLayout.SetFontStyle((Vortice.DirectWrite.FontStyle)((decoration.IsItalic || currentTextFormatDescription.IsItalic) ? YukkuriMovieMaker.Settings.FontStyle.Italic : decorationFont.CanonicalFontStyle), range2);
					textLayout.SetFontStretch((Vortice.DirectWrite.FontStretch)decorationFont.CanonicalFontStretch, range2);
					textLayout.SetFontFamilyName(decorationFont.CanonicalFontName, range2);
					textLayout.SetFontSize(Math.Max(1f, textLayout.FontSize * (float)decoration.Scale), range2);
					if (decoration.CharacterSpacing.HasValue)
					{
						layout2.SetCharacterSpacing(0f, (float)decoration.CharacterSpacing.Value, 0f, range2);
					}
					if (decoration.Foreground.HasValue)
					{
						if (!customTextBrushes.TryGetValue(decoration.Foreground.Value, out ID2D1SolidColorBrush? brush2))
						{
							Color4 color2 = new Color4(decoration.Foreground.Value.R / 255f, decoration.Foreground.Value.G / 255f, decoration.Foreground.Value.B / 255f, decoration.Foreground.Value.A / 255f);
							brush2 = devices.DeviceContext.CreateSolidColorBrush(color2);
							disposer.Collect(brush2);
							customTextBrushes.Add(decoration.Foreground.Value, brush2);
						}
						textLayout.SetDrawingEffect(brush2, range2);
					}
					else
					{
						textLayout.SetDrawingEffect(null, range2);
					}
				}
				TextHelper.ApplyZeroTrailingAtLineEnds(layout2, textLayoutDescription.FixedText);
			}
			textLayoutPosition = textLayoutDescription.CalculateDrawingPosition(textLayout, textFormat);
			List<(int, int, double, double, bool, bool, bool, bool, int)> positionOffsets = TextHelper.BuildPositionOffsets(decorations);
			customTextForegroundRenderer.PositionOffsets.Clear();
			customTextBackgroundRenderer.PositionOffsets.Clear();
			customTextForegroundRenderer.PositionOffsets.AddRange(positionOffsets);
			customTextBackgroundRenderer.PositionOffsets.AddRange(positionOffsets);
			customTextBackgroundRenderer.DecorationColors.Clear();
			customTextBackgroundRenderer.DecorationColors.AddRange(TextHelper.BuildDecorationColors(decorations));
			customTextBackgroundRenderer.DecorationStyles.Clear();
			customTextBackgroundRenderer.DecorationStyles.AddRange(TextHelper.BuildDecorationStyles(decorations));
			List<(int, int, double)> rotationEntries = TextHelper.BuildRotationEntries(decorations);
			customTextForegroundRenderer.RotationEntries.Clear();
			customTextBackgroundRenderer.RotationEntries.Clear();
			customTextForegroundRenderer.RotationEntries.AddRange(rotationEntries);
			customTextBackgroundRenderer.RotationEntries.AddRange(rotationEntries);
			List<(int, int)> strikethroughEntries = TextHelper.BuildStrikethroughEntries(decorations);
			customTextForegroundRenderer.StrikethroughEntries.Clear();
			customTextBackgroundRenderer.StrikethroughEntries.Clear();
			if (parameter.Strikethrough)
			{
				customTextForegroundRenderer.StrikethroughEntries.Add((0, textLayoutDescription.FixedText.Length));
				customTextBackgroundRenderer.StrikethroughEntries.Add((0, textLayoutDescription.FixedText.Length));
			}
			customTextForegroundRenderer.StrikethroughEntries.AddRange(strikethroughEntries);
			customTextBackgroundRenderer.StrikethroughEntries.AddRange(strikethroughEntries);
			List<(int, int)> underlineEntries = TextHelper.BuildUnderlineEntries(decorations);
			customTextForegroundRenderer.UnderlineEntries.Clear();
			customTextBackgroundRenderer.UnderlineEntries.Clear();
			if (parameter.Underline)
			{
				customTextForegroundRenderer.UnderlineEntries.Add((0, textLayoutDescription.FixedText.Length));
				customTextBackgroundRenderer.UnderlineEntries.Add((0, textLayoutDescription.FixedText.Length));
			}
			customTextForegroundRenderer.UnderlineEntries.AddRange(underlineEntries);
			customTextBackgroundRenderer.UnderlineEntries.AddRange(underlineEntries);
			rubyInfos = currentRubyInfos;
			customTextForegroundRenderer.RubyEntries.Clear();
			customTextBackgroundRenderer.RubyEntries.Clear();
			foreach (RubyInfo ruby in currentRubyInfos)
			{
				(int, int, string, double) entry = (ruby.Start, ruby.Length, ruby.RubyText, ruby.FontSizePercent);
				customTextForegroundRenderer.RubyEntries.Add(entry);
				customTextBackgroundRenderer.RubyEntries.Add(entry);
			}
		}
		return isChanged;
	}

	private void ClearInputAndDisposeCommandList()
	{
		foreach (ISourceOutput output in outputs)
		{
			output.Dispose();
			disposer.Remove(output);
		}
		outputs.Clear();
		if (commandList != null)
		{
			ID2D1CommandList oldCommandList = commandList;
			disposer.RemoveAndDispose(ref oldCommandList);
			commandList = null;
		}
	}

	public void Update(TimelineItemSourceDescription timelineItemSourceDescription)
	{
		if (!UpdateResource(timelineItemSourceDescription) && commandList != null)
		{
			return;
		}
		ClearInputAndDisposeCommandList();
		ID2D1DeviceContext6 deviceContext = devices.DeviceContext;
		customTextBackgroundRenderer.BeginDraw();
		textLayout!.Draw(IntPtr.Zero, customTextBackgroundRenderer, textLayoutPosition.X, textLayoutPosition.Y);
		customTextBackgroundRenderer.EndDraw();
		customTextForegroundRenderer.BeginDraw();
		textLayout.Draw(IntPtr.Zero, customTextForegroundRenderer, textLayoutPosition.X, textLayoutPosition.Y);
		customTextForegroundRenderer.EndDraw();
		RubyTextRenderer? rubyRenderer = null;
		List<RubyDrawTask>? rubyDrawTasks = null;
		if (!rubyInfos.IsEmpty)
		{
			rubyRenderer = new RubyTextRenderer(devices);
			rubyRenderer.ForegroundColor = customTextForegroundRenderer.ForegroundColor;
			rubyRenderer.StyleColor = customTextBackgroundRenderer.StyleColor;
			rubyRenderer.Style = customTextBackgroundRenderer.Style;
			rubyRenderer.IsVertical = textFormatDescription.IsVertical;
			rubyDrawTasks = RubyHelper.PrepareRubyDrawTasks(rubyInfos, textFormat!, textLayout, factory, textLayoutDescription.Text, textFormatDescription.IsVertical, textFormatDescription.FontSize, textLayoutDescription.LetterSpacing, false, customTextForegroundRenderer.Outputs.Count, customTextForegroundRenderer.RubyParentPositions, customTextForegroundRenderer.RubyParentScreenOffsets, customTextForegroundRenderer.Outputs, customTextForegroundRenderer.RotationEntries, customTextForegroundRenderer.RotationRangeDimensions, customTextForegroundRenderer.PositionStartAdvances, customTextForegroundRenderer.TextOriginXValue, customTextForegroundRenderer.TextOriginYValue, displayInterval, hideInterval, customTextForegroundRenderer.TextLength, customTextForegroundRenderer.CharacterTiming, displayDirection, hideDirection, TextHelper.BuildForegroundColors(decorations), customTextBackgroundRenderer.DecorationColors, devices, customTextForegroundRenderer.DividedOutputIndexByCleanPosition);
		}
		TextHelper.ComposeOutputs(deviceContext, devices, customTextBackgroundRenderer, customTextForegroundRenderer, rubyDrawTasks, rubyRenderer, outputs, disposer, time.TotalMilliseconds, duration.TotalMilliseconds, textFormatDescription.IsVertical);
		RubyHelper.CleanupRubyTasks(rubyDrawTasks, rubyRenderer);

		commandList = deviceContext.CreateCommandList();
		deviceContext.Target = commandList;
		deviceContext.BeginDraw();
		deviceContext.Clear(null);
		foreach (ISourceOutput output in outputs)
		{
			deviceContext.DrawImage(output.Output, output.DrawingOffset);
		}
		deviceContext.EndDraw();
		deviceContext.Target = null;
		commandList.Close();
		disposer.Collect(commandList);
	}

	private void Dispose(bool disposing)
	{
		if (!disposedValue)
		{
			if (disposing)
			{
				disposer.DisposeAndClear();
			}
			disposedValue = true;
		}
	}

	public void Dispose()
	{
		Dispose(disposing: true);
		GC.SuppressFinalize(this);
	}
}
