using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using SharpGen.Runtime;
using SharpGen.Runtime.Diagnostics;
using Vortice;
using Vortice.DCommon;
using Vortice.Direct2D1;
using Vortice.DirectWrite;
using Vortice.Mathematics;
using YukkuriMovieMaker.Commons;
using YukkuriMovieMaker.Player.Video;
using YukkuriMovieMaker.Project.Items;

namespace TextShape.Text;

internal abstract class CustomTextRendererBase : CallbackBase, IDWriteTextRenderer, IDWritePixelSnapping, IUnknown, ICallbackable, IDWriteTextRenderer1
{
	protected DisposeCollector disposer = new DisposeCollector();

	protected IGraphicsDevicesAndContext devices;

	protected IDWriteFactory7 factory;

	private readonly Dictionary<Color4, ID2D1SolidColorBrush> brushes = new Dictionary<Color4, ID2D1SolidColorBrush>();

	private readonly Dictionary<Color4, ID2D1SolidColorBrush> oldBrushes = new Dictionary<Color4, ID2D1SolidColorBrush>();

	private readonly List<ISourceOutput> outputs = new List<ISourceOutput>();

	protected int glyphPosition;

	private float hiddenCharacterAdvance;

	private float hiddenVerticalAdvance;

	private float lastBaselineOriginY = float.NaN;

	private bool currentLineHasVisibleGlyphs;

	private bool currentLineHasPreservedSpace;

	private float textOriginX = float.NaN;

	private float textOriginY = float.NaN;

	private readonly Dictionary<int, double> absoluteOffsetCacheX = new Dictionary<int, double>();

	private readonly Dictionary<int, double> absoluteOffsetCacheY = new Dictionary<int, double>();

	private double lastAbsoluteCachedX;

	private double lastAbsoluteCachedY;

	private bool hasLastAbsoluteCacheX;

	private bool hasLastAbsoluteCacheY;

	private double lastAbsoluteValueX;

	private double lastAbsoluteValueY;

	private int lastPositionGroupId;

	private readonly Dictionary<int, (float startAdvance, float totalAdvance)> rotationRangeDimensions = new Dictionary<int, (float, float)>();

	private readonly Dictionary<int, float> positionStartAdvances = new Dictionary<int, float>();

	private IDWriteTextLayout textLayout;

	private IDWriteTextLayout1? textLayout1;

	private readonly Dictionary<int, (float trailing, float minimumAdvanceWidth)> characterSpacingCache = new Dictionary<int, (float, float)>();

	private int lastGlyphRunLayoutPosition;

	private int[]? lastGlyphRunClusterMap;

	private int[]? lastGlyphRunGlyphToTextOffset;

	protected int[] currentGlyphCleanPositions = Array.Empty<int>();

	protected int currentGlyphSliceOffset;

	private bool isDrawn;

	private float lastFontEmSize;

	private float lastStrikethroughPosition;

	private float lastStrikethroughThickness;

	private GlyphOrientationAngle lastOrientationAngle;

	private float lastUnderlinePosition;

	private float lastUnderlineThickness;

	private int randomSeed;

	private readonly List<int> randomDisplayIndex = new List<int>();

	private readonly List<int> randomHideIndex = new List<int>();

	private Dictionary<int, (float advanceOffset, float ascenderOffset)> appliedPosOffsets = new Dictionary<int, (float, float)>();

	public bool IsDevided { get; set; }

	public double DisplayInterval { get; set; }

	public double HideInterval { get; set; }

	public TypewriterAnimationDirection DisplayDirection { get; set; }

	public TypewriterAnimationDirection HideDirection { get; set; }

	public TimeSpan Time { get; set; }

	public TimeSpan Duration { get; set; }

	public IReadOnlyList<ISourceOutput> Outputs => outputs;

	public float TextOriginXValue => textOriginX;

	public float TextOriginYValue => textOriginY;

	public IReadOnlyDictionary<int, (float startAdvance, float totalAdvance)> RotationRangeDimensions => rotationRangeDimensions;

	public IReadOnlyDictionary<int, float> PositionStartAdvances => positionStartAdvances;

	public IDWriteTextFormat TextFormat { get; set; }

	public IDWriteTextLayout TextLayout
	{
		get
		{
			return textLayout;
		}
		set
		{
			textLayout = value;
			textLayout1?.Dispose();
			textLayout1 = null;
			characterSpacingCache.Clear();
		}
	}

	public int TextLength { get; set; }

	public int[] LayoutToCleanMap { get; set; } = Array.Empty<int>();

	public int[] CleanToDisplayIndexMap { get; set; } = Array.Empty<int>();

	public int[] DisplayIndexToCleanMap { get; set; } = Array.Empty<int>();

	public Dictionary<int, int> DividedOutputIndexByCleanPosition { get; } = new Dictionary<int, int>();

	public int RandomSeed { get; set; }

	public List<(int start, int length, double offsetX, double offsetY, bool isAbsoluteX, bool isAbsoluteY, bool isRelToAbsX, bool isRelToAbsY, int positionGroupId)> PositionOffsets { get; } = new List<(int, int, double, double, bool, bool, bool, bool, int)>();

	public CharacterTimingInfo? CharacterTiming { get; set; }

	public List<(int start, int length, Color4 color)> DecorationColors { get; } = new List<(int, int, Color4)>();

	public List<(int start, int length, Style style)> DecorationStyles { get; } = new List<(int, int, Style)>();

	public List<(int start, int length, double rotationZ)> RotationEntries { get; } = new List<(int, int, double)>();

	public List<(int start, int length)> StrikethroughEntries { get; } = new List<(int, int)>();

	public List<(int start, int length)> UnderlineEntries { get; } = new List<(int, int)>();

	public List<(int start, int length, string rubyText, double fontSizePercent)> RubyEntries { get; } = new List<(int, int, string, double)>();

	public Dictionary<int, (float x, float y, float advance, float strOff)> RubyParentPositions { get; } = new Dictionary<int, (float, float, float, float)>();

	public Dictionary<int, (float x, float y)> RubyParentScreenOffsets { get; } = new Dictionary<int, (float, float)>();

	public List<Vector2> DividedVisualCenters { get; } = new List<Vector2>();

	protected int ToDisplayIndex(int cleanPosition)
	{
		if (CleanToDisplayIndexMap.Length == 0)
		{
			return cleanPosition;
		}
		return CleanToDisplayIndexMap[Math.Clamp(cleanPosition, 0, CleanToDisplayIndexMap.Length - 1)];
	}

	protected int ToCleanPosition(int displayIndex)
	{
		if (DisplayIndexToCleanMap.Length == 0)
		{
			return displayIndex;
		}
		return DisplayIndexToCleanMap[Math.Clamp(displayIndex, 0, DisplayIndexToCleanMap.Length - 1)];
	}

	protected int GetGlyphCleanPosition(int glyphIndex)
	{
		if (glyphIndex >= 0 && glyphIndex < currentGlyphCleanPositions.Length)
		{
			return currentGlyphCleanPositions[glyphIndex];
		}
		return glyphPosition + glyphIndex;
	}

	private (int start, int length) GetSectionDisplayRange(CharacterTimingSection section)
	{
		int start = ToDisplayIndex(section.Start);
		return (start: start, length: ToDisplayIndex(section.Start + section.Length) - start);
	}

	protected Color4? GetDecorationColor(int textPosition)
	{
		foreach (var (start, length, color) in DecorationColors)
		{
			if (textPosition >= start && textPosition < start + length)
			{
				return color;
			}
		}
		return null;
	}

	protected Style? GetDecorationStyle(int textPosition)
	{
		foreach (var (start, length, style) in DecorationStyles)
		{
			if (textPosition >= start && textPosition < start + length)
			{
				return style;
			}
		}
		return null;
	}

	private bool IsStrikethroughAt(int textPosition)
	{
		foreach (var (start, length) in StrikethroughEntries)
		{
			if (textPosition >= start && textPosition < start + length)
			{
				return true;
			}
		}
		return false;
	}

	private bool IsUnderlineAt(int textPosition)
	{
		foreach (var (start, length) in UnderlineEntries)
		{
			if (textPosition >= start && textPosition < start + length)
			{
				return true;
			}
		}
		return false;
	}

	private (double offsetX, double offsetY, bool isAbsoluteX, bool isAbsoluteY, bool isRelToAbsX, bool isRelToAbsY, int rangeStart, int positionGroupId) GetPositionOffset(int textPosition)
	{
		foreach (var (start, length, offsetX, offsetY, isAbsoluteX, isAbsoluteY, isRelToAbsX, isRelToAbsY, posGroupId) in PositionOffsets)
		{
			if (textPosition >= start && textPosition < start + length)
			{
				return (offsetX: offsetX, offsetY: offsetY, isAbsoluteX: isAbsoluteX, isAbsoluteY: isAbsoluteY, isRelToAbsX: isRelToAbsX, isRelToAbsY: isRelToAbsY, rangeStart: start, positionGroupId: posGroupId);
			}
		}
		return (offsetX: 0.0, offsetY: 0.0, isAbsoluteX: false, isAbsoluteY: false, isRelToAbsX: false, isRelToAbsY: false, rangeStart: -1, positionGroupId: 0);
	}

	private double ResolveAbsoluteOffsetX(double absX, int rangeStart, float baselineOriginX, float advanceBeforeInRun)
	{
		if (absoluteOffsetCacheX.TryGetValue(rangeStart, out var cached))
		{
			return cached;
		}
		float naturalX = baselineOriginX + advanceBeforeInRun;
		double result = textOriginX + (float)absX - naturalX;
		absoluteOffsetCacheX[rangeStart] = result;
		return result;
	}

	private double ResolveAbsoluteOffsetY(double absY, int rangeStart, float baselineOriginY)
	{
		if (absoluteOffsetCacheY.TryGetValue(rangeStart, out var cached))
		{
			return cached;
		}
		double result = textOriginY + (float)absY - baselineOriginY;
		absoluteOffsetCacheY[rangeStart] = result;
		return result;
	}

	private (double rotZ, int rangeStart) GetRotation(int textPosition)
	{
		foreach (var (start, length, rotZ) in RotationEntries)
		{
			if (textPosition >= start && textPosition < start + length)
			{
				return (rotZ: rotZ, rangeStart: start);
			}
		}
		return (rotZ: 0.0, rangeStart: -1);
	}

	private static Matrix3x2 BuildRotationMatrix(double rotZ)
	{
		return Matrix3x2.CreateRotation((float)(rotZ * Math.PI / 180.0));
	}

	private (float trailing, float minimumAdvanceWidth) GetCharacterSpacing(int layoutPosition)
	{
		if (characterSpacingCache.TryGetValue(layoutPosition, out (float, float) cached))
		{
			return cached;
		}
		(float, float) spacing = (0f, 0f);
		if ((object)textLayout != null)
		{
			if ((object)textLayout1 == null)
			{
				textLayout1 = textLayout.QueryInterfaceOrNull<IDWriteTextLayout1>();
			}
			if ((object)textLayout1 != null)
			{
				textLayout1.GetCharacterSpacing(layoutPosition, out var _, out var trailing, out var minimumAdvanceWidth, out var _);
				spacing = (trailing, minimumAdvanceWidth);
			}
		}
		characterSpacingCache[layoutPosition] = spacing;
		return spacing;
	}

	private static int[]? ReadClusterMap(GlyphRunDescription glyphRunDescription)
	{
		int textLength = glyphRunDescription.Text?.Length ?? 0;
		if (textLength <= 0 || glyphRunDescription.ClusterMap == IntPtr.Zero)
		{
			return null;
		}
		short[] raw = new short[textLength];
		Marshal.Copy(glyphRunDescription.ClusterMap, raw, 0, textLength);
		int[] clusterMap = new int[textLength];
		for (int i = 0; i < textLength; i++)
		{
			clusterMap[i] = (ushort)raw[i];
		}
		return clusterMap;
	}

	private int GetLayoutPosition(int glyphIndex)
	{
		int[] glyphToText = lastGlyphRunGlyphToTextOffset;
		if (glyphToText == null || glyphIndex < 0 || glyphIndex >= glyphToText.Length)
		{
			return lastGlyphRunLayoutPosition + glyphIndex;
		}
		return lastGlyphRunLayoutPosition + glyphToText[glyphIndex];
	}

	private static int[] BuildGlyphToTextOffset(int[] clusterMap, int glyphCount)
	{
		int[] glyphToText = new int[glyphCount];
		Array.Fill(glyphToText, -1);
		for (int textOffset = 0; textOffset < clusterMap.Length; textOffset++)
		{
			int glyphIndex = clusterMap[textOffset];
			if ((uint)glyphIndex < (uint)glyphCount && (glyphToText[glyphIndex] < 0 || textOffset < glyphToText[glyphIndex]))
			{
				glyphToText[glyphIndex] = textOffset;
			}
		}
		int lastResolved = 0;
		for (int i = 0; i < glyphCount; i++)
		{
			if (glyphToText[i] < 0)
			{
				glyphToText[i] = lastResolved;
			}
			else
			{
				lastResolved = glyphToText[i];
			}
		}
		return glyphToText;
	}

	private static float GetStrikethroughTextCenterOffset(GlyphRun glyphRun)
	{
		FontMetrics metrics = glyphRun.FontFace.Metrics;
		return glyphRun.FontEmSize * (float)metrics.StrikethroughPosition / (float)(int)metrics.DesignUnitsPerEm;
	}

	private bool HasRotationInCurrentRun(int glyphCount)
	{
		for (int i = 0; i < glyphCount; i++)
		{
			int cleanPos = GetGlyphCleanPosition(i);
			foreach (var (rStart, rLength, _) in RotationEntries)
			{
				if (cleanPos >= rStart && cleanPos < rStart + rLength)
				{
					return true;
				}
			}
		}
		return false;
	}

	private void RenderSegmentsWithRotation(float baseX, float baseY, GlyphRun glyphRun, Matrix3x2 styleMatrix, IUnknown drawingEffect)
	{
		ushort[] origIndices = glyphRun.Indices;
		float[] origAdvances = glyphRun.Advances;
		GlyphOffset[] origOffsets = glyphRun.Offsets;
		int runLength = origIndices.Length;
		int baseGlyphPosition = glyphPosition;
		int segStart = 0;
		while (segStart < runLength)
		{
			(double rotZ, int rangeStart) rotation = GetRotation(GetGlyphCleanPosition(segStart));
			double r0z = rotation.rotZ;
			int rangeStart = rotation.rangeStart;
			int segEnd;
			for (segEnd = segStart + 1; segEnd < runLength; segEnd++)
			{
				var (r1z, rs1) = GetRotation(GetGlyphCleanPosition(segEnd));
				if (r1z != r0z || rs1 != rangeStart)
				{
					break;
				}
			}
			glyphRun.Indices = origIndices[segStart..segEnd];
			glyphRun.Advances = origAdvances[segStart..segEnd];
			glyphRun.Offsets = origOffsets[segStart..segEnd];
			float advanceBefore = origAdvances[..segStart].Sum();
			Matrix3x2 segStyleMatrix = styleMatrix;
			if (r0z != 0.0)
			{
				Matrix3x2 rotMatrix = BuildRotationMatrix(r0z);
				float pivotX;
				if (rangeStart >= 0 && rotationRangeDimensions.TryGetValue(rangeStart, out (float, float) dim))
				{
					float num = dim.Item1 + dim.Item2 / 2f;
					float segStartAdvance = (positionStartAdvances.TryGetValue(baseGlyphPosition, out var mappedRunStartAdvance) ? mappedRunStartAdvance : 0f) + advanceBefore;
					pivotX = num - segStartAdvance;
				}
				else
				{
					pivotX = origAdvances[segStart..segEnd].Sum() / 2f;
				}
				float pivotY = ((TextFormat.ReadingDirection == ReadingDirection.TopToBottom && lastOrientationAngle == GlyphOrientationAngle.Degrees0) ? 0f : (0f - GetStrikethroughTextCenterOffset(glyphRun)));
				segStyleMatrix = Matrix3x2.CreateTranslation(0f - pivotX, 0f - pivotY) * rotMatrix * Matrix3x2.CreateTranslation(pivotX, pivotY) * styleMatrix;
				Matrix3x2 invRotMatrix = BuildRotationMatrix(0.0 - r0z);
				for (int j = 0; j < segEnd - segStart; j++)
				{
					int gPos = GetGlyphCleanPosition(segStart + j);
					if (appliedPosOffsets.TryGetValue(gPos, out (float, float) posOff))
					{
						Vector2 counterRotated = Vector2.Transform(new Vector2(posOff.Item1, 0f - posOff.Item2), invRotMatrix);
						glyphRun.Offsets[j].AdvanceOffset += counterRotated.X - posOff.Item1;
						glyphRun.Offsets[j].AscenderOffset += 0f - counterRotated.Y - posOff.Item2;
					}
				}
			}
			bool flag = TextFormat.ReadingDirection == ReadingDirection.TopToBottom;
			float drawX = (flag ? baseX : (baseX + advanceBefore));
			float drawY = (flag ? (baseY + advanceBefore) : baseY);
			glyphPosition = GetGlyphCleanPosition(segStart);
			currentGlyphSliceOffset = segStart;
			DrawGlyphRun(drawX, drawY, glyphRun, ref segStyleMatrix, drawingEffect);
			if (RubyEntries.Count > 0)
			{
				_ = TextFormat.ReadingDirection;
				float segAdvAccum = 0f;
				for (int i = 0; i < segEnd - segStart; i++)
				{
					int gPos2 = GetGlyphCleanPosition(segStart + i);
					foreach (var (rStart, rLen, _, _) in RubyEntries)
					{
						if (gPos2 >= rStart && gPos2 < rStart + rLen)
						{
							if (appliedPosOffsets.TryGetValue(gPos2, out (float, float) posOff2))
							{
								Vector2 screenVec = Vector2.Transform(new Vector2(posOff2.Item1, 0f - posOff2.Item2), styleMatrix);
								RubyParentScreenOffsets[gPos2] = (screenVec.X, screenVec.Y);
							}
							break;
						}
					}
					segAdvAccum += glyphRun.Advances[i];
				}
			}
			bool flag2 = TextFormat.ReadingDirection == ReadingDirection.TopToBottom;
			float stX = (flag2 ? baseX : (baseX + advanceBefore));
			float stY = (flag2 ? (baseY + advanceBefore) : baseY);
			DrawStrikethroughForGlyphRange(stX, stY, segStart, segEnd - segStart, glyphRun.Advances, glyphRun.Offsets, ref segStyleMatrix, drawingEffect);
			DrawUnderlineForGlyphRange(stX, stY, segStart, segEnd - segStart, glyphRun.Advances, glyphRun.Offsets, ref segStyleMatrix, drawingEffect);
			segStart = segEnd;
		}
		glyphRun.Indices = origIndices;
		glyphRun.Advances = origAdvances;
		glyphRun.Offsets = origOffsets;
		glyphPosition = baseGlyphPosition;
		currentGlyphSliceOffset = 0;
	}

	private void DrawStrikethroughForGlyphRange(float baseX, float baseY, int glyphOffset, int count, float[] advances, GlyphOffset[] offsets, ref Matrix3x2 styleMatrix, IUnknown drawingEffect)
	{
		if (StrikethroughEntries.Count == 0)
		{
			return;
		}
		float advanceBefore = 0f;
		int i = 0;
		while (i < count)
		{
			if (!IsStrikethroughAt(TextPositionAt(i)))
			{
				advanceBefore += advances[i];
				i++;
				continue;
			}
			while (i < count && IsStrikethroughAt(TextPositionAt(i)))
			{
				float rangeStartAdvance = advanceBefore;
				float rangeOffsetX = ((offsets != null && i < offsets.Length) ? offsets[i].AdvanceOffset : 0f);
				float rangeOffsetY = ((offsets != null && i < offsets.Length) ? offsets[i].AscenderOffset : 0f);
				float rangeWidth = 0f;
				int rangeTextPosition = TextPositionAt(i);
				for (Color4? rangeDecoColor = GetDecorationColor(rangeTextPosition); i < count && IsStrikethroughAt(TextPositionAt(i)) && object.Equals(GetDecorationColor(TextPositionAt(i)), rangeDecoColor); i++)
				{
					float currentAscOff = ((offsets != null && i < offsets.Length) ? offsets[i].AscenderOffset : 0f);
					if (rangeWidth > 0f && currentAscOff != rangeOffsetY)
					{
						break;
					}
					rangeWidth += advances[i];
					advanceBefore += advances[i];
				}
				float localX = rangeStartAdvance + rangeOffsetX;
				float localY = ((TextFormat.ReadingDirection == ReadingDirection.TopToBottom && lastOrientationAngle == GlyphOrientationAngle.Degrees0) ? ((0f - lastStrikethroughThickness) / 2f - rangeOffsetY) : (0f - lastStrikethroughPosition - lastStrikethroughThickness / 2f - rangeOffsetY));
				DrawStrikethroughLine(baseX, baseY, localX, localY, rangeWidth, lastStrikethroughThickness, lastFontEmSize, ref styleMatrix, drawingEffect, rangeTextPosition);
			}
		}
		int TextPositionAt(int glyphIndex)
		{
			return GetGlyphCleanPosition(glyphOffset + glyphIndex);
		}
	}

	private void DrawUnderlineForGlyphRange(float baseX, float baseY, int glyphOffset, int count, float[] advances, GlyphOffset[] offsets, ref Matrix3x2 styleMatrix, IUnknown drawingEffect)
	{
		if (UnderlineEntries.Count == 0)
		{
			return;
		}
		float advanceBefore = 0f;
		int i = 0;
		while (i < count)
		{
			if (!IsUnderlineAt(TextPositionAt(i)))
			{
				advanceBefore += advances[i];
				i++;
				continue;
			}
			while (i < count && IsUnderlineAt(TextPositionAt(i)))
			{
				float rangeStartAdvance = advanceBefore;
				float rangeOffsetX = ((offsets != null && i < offsets.Length) ? offsets[i].AdvanceOffset : 0f);
				float rangeOffsetY = ((offsets != null && i < offsets.Length) ? offsets[i].AscenderOffset : 0f);
				float rangeWidth = 0f;
				int rangeTextPosition = TextPositionAt(i);
				for (Color4? rangeDecoColor = GetDecorationColor(rangeTextPosition); i < count && IsUnderlineAt(TextPositionAt(i)) && object.Equals(GetDecorationColor(TextPositionAt(i)), rangeDecoColor); i++)
				{
					float currentAscOff = ((offsets != null && i < offsets.Length) ? offsets[i].AscenderOffset : 0f);
					if (rangeWidth > 0f && currentAscOff != rangeOffsetY)
					{
						break;
					}
					rangeWidth += advances[i];
					advanceBefore += advances[i];
				}
				float localX = rangeStartAdvance + rangeOffsetX;
				float localY = ((TextFormat.ReadingDirection == ReadingDirection.TopToBottom && lastOrientationAngle == GlyphOrientationAngle.Degrees0) ? (lastFontEmSize / 2f - lastUnderlinePosition - lastUnderlineThickness / 2f - rangeOffsetY) : (0f - lastUnderlinePosition - lastUnderlineThickness / 2f - rangeOffsetY));
				DrawUnderlineLine(baseX, baseY, localX, localY, rangeWidth, lastUnderlineThickness, lastFontEmSize, ref styleMatrix, drawingEffect, rangeTextPosition);
			}
		}
		int TextPositionAt(int glyphIndex)
		{
			return GetGlyphCleanPosition(glyphOffset + glyphIndex);
		}
	}

	public CustomTextRendererBase(IGraphicsDevicesAndContext devices)
	{
		this.devices = devices;
		DWrite.DWriteCreateFactory<IDWriteFactory7>(out IDWriteFactory7 createdFactory);
		factory = createdFactory;
		disposer.Collect(factory);
	}

	protected CustomTextRendererBase()
	{
	}

	public void BeginDraw()
	{
		if (RandomSeed != randomSeed || randomDisplayIndex.Count != TextLength)
		{
			randomSeed = RandomSeed;
			randomDisplayIndex.Clear();
			randomHideIndex.Clear();
			randomDisplayIndex.AddRange(Enumerable.Range(0, TextLength).OrderBy((int num) =>
			{
				InlineArray3<long> buffer = default;
				buffer[0] = RandomSeed;
				buffer[1] = 0L;
				buffer[2] = num;
				return StatelessRandom.GetDouble(buffer);
			}));
			randomHideIndex.AddRange(Enumerable.Range(0, TextLength).OrderBy((int num) =>
			{
				InlineArray3<long> buffer = default;
				buffer[0] = RandomSeed;
				buffer[1] = 1L;
				buffer[2] = num;
				return StatelessRandom.GetDouble(buffer);
			}));
		}
		isDrawn = false;
		foreach (ISourceOutput output in Outputs)
		{
			output.Dispose();
			disposer.Remove(output);
		}
		outputs.Clear();
		foreach (var (color2, brush) in brushes)
		{
			oldBrushes.Add(color2, brush);
		}
		brushes.Clear();
		if (!IsDevided)
		{
			ID2D1CommandList commandList = devices.DeviceContext.CreateCommandList();
			Vector2 center = GetCenter();
			SourceOutput output2 = new SourceOutput(commandList, null, default, center);
			outputs.Add(output2);
			disposer.Collect(output2);
			devices.DeviceContext.Target = commandList;
			devices.DeviceContext.BeginDraw();
		}
		characterSpacingCache.Clear();
		RubyParentPositions.Clear();
		RubyParentScreenOffsets.Clear();
		DividedVisualCenters.Clear();
		DividedOutputIndexByCleanPosition.Clear();
		currentGlyphCleanPositions = Array.Empty<int>();
		currentGlyphSliceOffset = 0;
		glyphPosition = 0;
		hiddenCharacterAdvance = 0f;
		hiddenVerticalAdvance = 0f;
		lastBaselineOriginY = float.NaN;
		currentLineHasVisibleGlyphs = false;
		currentLineHasPreservedSpace = false;
		textOriginX = float.NaN;
		textOriginY = float.NaN;
		absoluteOffsetCacheX.Clear();
		absoluteOffsetCacheY.Clear();
		lastAbsoluteCachedX = 0.0;
		lastAbsoluteCachedY = 0.0;
		lastAbsoluteValueX = 0.0;
		lastAbsoluteValueY = 0.0;
		hasLastAbsoluteCacheX = false;
		hasLastAbsoluteCacheY = false;
		lastPositionGroupId = 0;
		rotationRangeDimensions.Clear();
		positionStartAdvances.Clear();
		if (RotationEntries.Count <= 0 || (object)TextLayout == null)
		{
			return;
		}
		TextLayout.GetClusterMetrics(null, out var clusterCount);
		ClusterMetrics[] clusterMetrics = new ClusterMetrics[clusterCount];
		if (clusterCount > 0)
		{
			TextLayout.GetClusterMetrics(clusterMetrics, out var _);
		}
		int cleanLength = Math.Max((LayoutToCleanMap.Length != 0) ? (LayoutToCleanMap[^1] + 1) : 0, TextLength);
		float[] posWidth = new float[cleanLength];
		float[] posStartAdvance = new float[cleanLength];
		bool[] posWritten = new bool[cleanLength];
		float lineAdvance = 0f;
		int layoutIdx = 0;
		for (int ci = 0; ci < clusterCount; ci++)
		{
			int cleanPos = ((layoutIdx < LayoutToCleanMap.Length) ? LayoutToCleanMap[layoutIdx] : layoutIdx);
			if (cleanPos >= 0 && cleanPos < cleanLength)
			{
				posStartAdvance[cleanPos] = lineAdvance;
				posWidth[cleanPos] = clusterMetrics[ci].Width;
				posWritten[cleanPos] = true;
				positionStartAdvances[cleanPos] = lineAdvance;
			}
			lineAdvance += clusterMetrics[ci].Width;
			layoutIdx += clusterMetrics[ci].Length;
			if (clusterMetrics[ci].IsNewline)
			{
				lineAdvance = 0f;
			}
		}
		foreach (var rotationEntry in RotationEntries)
		{
			int start = rotationEntry.start;
			int length = rotationEntry.length;
			float startAdv = 0f;
			bool hasStartAdv = false;
			float totalAdv = 0f;
			float prevStartAdvance = 0f;
			bool hasPrev = false;
			for (int i = start; i < start + length && i < posWidth.Length; i++)
			{
				if (i >= 0 && posWritten[i])
				{
					if (hasPrev && posStartAdvance[i] < prevStartAdvance)
					{
						break;
					}
					if (!hasStartAdv)
					{
						startAdv = posStartAdvance[i];
						hasStartAdv = true;
					}
					totalAdv += posWidth[i];
					prevStartAdvance = posStartAdvance[i];
					hasPrev = true;
				}
			}
			rotationRangeDimensions[start] = (startAdv, totalAdv);
		}
	}

	public void EndDraw()
	{
		if (!IsDevided)
		{
			if (!isDrawn)
			{
				devices.DeviceContext.FillRectangle(new RawRectF(0f, 0f, 1f, 1f), GetSolidColorBrush(new Color4(0f, 0f, 0f, 0f)));
			}
			devices.DeviceContext.EndDraw();
			devices.DeviceContext.Target = null;
			((ID2D1CommandList)outputs.Single().Output).Close();
		}
		if (outputs.Count == 0)
		{
			ID2D1CommandList commandList = devices.DeviceContext.CreateCommandList();
			SourceOutput output = new SourceOutput(commandList, null);
			outputs.Add(output);
			disposer.Collect(output);
			devices.DeviceContext.Target = commandList;
			devices.DeviceContext.BeginDraw();
			devices.DeviceContext.Clear(null);
			devices.DeviceContext.FillRectangle(new RawRectF(0f, 0f, 1f, 1f), GetSolidColorBrush(new Color4(0f, 0f, 0f, 0f)));
			devices.DeviceContext.EndDraw();
			devices.DeviceContext.Target = null;
			commandList.Close();
		}
		foreach (var (_, brush) in oldBrushes)
		{
			brush.Dispose();
			disposer.Remove(brush);
		}
		oldBrushes.Clear();
	}

	protected ID2D1SolidColorBrush GetSolidColorBrush(Color4 color)
	{
		if (oldBrushes.TryGetValue(color, out ID2D1SolidColorBrush brush))
		{
			oldBrushes.Remove(color);
			brushes.Add(color, brush);
			return brush;
		}
		if (brushes.TryGetValue(color, out brush))
		{
			return brush;
		}
		brush = devices.DeviceContext.CreateSolidColorBrush(color);
		disposer.Collect(brush);
		brushes.Add(color, brush);
		return brush;
	}

	public void DrawGlyphRun(nint clientDrawingContext, float baselineOriginX, float baselineOriginY, MeasuringMode measuringMode, GlyphRun glyphRun, GlyphRunDescription glyphRunDescription, IUnknown clientDrawingEffect)
	{
		try
		{
			lastOrientationAngle = GlyphOrientationAngle.Degrees0;
			int layoutPos = (lastGlyphRunLayoutPosition = glyphRunDescription.TextPosition);
			lastGlyphRunClusterMap = ReadClusterMap(glyphRunDescription);
			glyphPosition = ((layoutPos < LayoutToCleanMap.Length) ? LayoutToCleanMap[layoutPos] : layoutPos);
			DrawOutline(0f, baselineOriginX, baselineOriginY, glyphRun, clientDrawingEffect);
		}
		finally
		{
			DisposeGlyphRunCallbackResources(glyphRun, clientDrawingEffect);
		}
	}

	public void DrawGlyphRun(nint clientDrawingContext, float baselineOriginX, float baselineOriginY, GlyphOrientationAngle orientationAngle, MeasuringMode measuringMode, GlyphRun glyphRun, GlyphRunDescription glyphRunDescription, IUnknown clientDrawingEffect)
	{
		try
		{
			int layoutPos = (lastGlyphRunLayoutPosition = glyphRunDescription.TextPosition);
			lastGlyphRunClusterMap = ReadClusterMap(glyphRunDescription);
			glyphPosition = ((layoutPos < LayoutToCleanMap.Length) ? LayoutToCleanMap[layoutPos] : layoutPos);
			lastOrientationAngle = orientationAngle;
			DrawOutline((TextFormat.ReadingDirection == ReadingDirection.TopToBottom) ? ((float)Math.PI / 2f) : 0f, baselineOriginX, baselineOriginY, glyphRun, clientDrawingEffect);
		}
		finally
		{
			DisposeGlyphRunCallbackResources(glyphRun, clientDrawingEffect);
		}
	}

	internal static void DisposeGlyphRunCallbackResources(GlyphRun glyphRun, IUnknown? clientDrawingEffect)
	{
		glyphRun.Dispose();
		if (clientDrawingEffect is ComObject drawingEffect)
		{
			if (Configuration.EnableObjectTracking)
			{
				ObjectTracker.UnTrack(drawingEffect);
			}
			drawingEffect.NativePointer = IntPtr.Zero;
			drawingEffect.Dispose();
		}
	}

	private void BuildGlyphCleanPositions(int glyphCount)
	{
		lastGlyphRunGlyphToTextOffset = ((lastGlyphRunClusterMap == null) ? null : BuildGlyphToTextOffset(lastGlyphRunClusterMap, glyphCount));
		if (currentGlyphCleanPositions.Length != glyphCount)
		{
			currentGlyphCleanPositions = new int[glyphCount];
		}
		for (int i = 0; i < glyphCount; i++)
		{
			int layoutPos = GetLayoutPosition(i);
			currentGlyphCleanPositions[i] = ((layoutPos < LayoutToCleanMap.Length) ? LayoutToCleanMap[layoutPos] : layoutPos);
		}
	}

	private void DrawOutline(float rotation, float baselineOriginX, float baselineOriginY, GlyphRun glyphRun, IUnknown drawingEffect)
	{
		BuildGlyphCleanPositions(glyphRun.Indices?.Length ?? 0);
		currentGlyphSliceOffset = 0;
		lastFontEmSize = glyphRun.FontEmSize;
		FontMetrics fontMetrics = glyphRun.FontFace.Metrics;
		lastStrikethroughPosition = glyphRun.FontEmSize * (float)fontMetrics.StrikethroughPosition / (float)(int)fontMetrics.DesignUnitsPerEm;
		lastStrikethroughThickness = glyphRun.FontEmSize * (float)(int)fontMetrics.StrikethroughThickness / (float)(int)fontMetrics.DesignUnitsPerEm;
		lastUnderlinePosition = glyphRun.FontEmSize * (float)fontMetrics.UnderlinePosition / (float)(int)fontMetrics.DesignUnitsPerEm;
		lastUnderlineThickness = glyphRun.FontEmSize * (float)(int)fontMetrics.UnderlineThickness / (float)(int)fontMetrics.DesignUnitsPerEm;
		if (float.IsNaN(textOriginX))
		{
			textOriginX = baselineOriginX;
			textOriginY = baselineOriginY;
		}
		Matrix3x2 styleMatrix = Matrix3x2.CreateRotation(rotation);
		if (IsDevided)
		{
			if (baselineOriginY != lastBaselineOriginY)
			{
				lastBaselineOriginY = baselineOriginY;
			}
			ushort[] originalIndices = glyphRun.Indices;
			float[] originalGlyphAdvances = glyphRun.Advances;
			GlyphOffset[] originalGlyphOffsets = glyphRun.Offsets;
			int totalLength = originalIndices.Length;
			Dictionary<int, float> rotationCenters = new Dictionary<int, float>();
			int initialGlyphPos = glyphPosition;
			float runStartAdvance = (positionStartAdvances.TryGetValue(initialGlyphPos, out var mappedRunStartAdvance) ? mappedRunStartAdvance : 0f);
			foreach (var (rStart, rLength, _) in RotationEntries)
			{
				if (rotationRangeDimensions.TryGetValue(rStart, out (float, float) dim))
				{
					rotationCenters[rStart] = dim.Item1 + dim.Item2 / 2f - runStartAdvance;
					continue;
				}
				int localStart = Math.Max(rStart - initialGlyphPos, 0);
				int localEnd = Math.Min(rStart + rLength - initialGlyphPos, totalLength);
				if (localEnd > localStart)
				{
					float advBefore = originalGlyphAdvances[..localStart].Sum();
					float rangeAdv = originalGlyphAdvances[localStart..localEnd].Sum();
					rotationCenters[rStart] = advBefore + rangeAdv / 2f;
				}
			}
			for (int i = 0; i < totalLength; i++)
			{
				glyphPosition = GetGlyphCleanPosition(i);
				currentGlyphSliceOffset = i;
				int displayUnitIndex = ToDisplayIndex(glyphPosition);
				ID2D1CommandList commandList = devices.DeviceContext.CreateCommandList();
				devices.DeviceContext.Target = commandList;
				devices.DeviceContext.BeginDraw();
				devices.DeviceContext.Clear(null);
				if (originalIndices.Length <= i)
				{
					throw new IndexOutOfRangeException();
				}
				glyphRun.Indices = originalIndices[i..(i + 1)];
				glyphRun.Advances = originalGlyphAdvances[i..(i + 1)];
				glyphRun.Offsets = originalGlyphOffsets[i..(i + 1)];
				(float trailing, float minimumAdvanceWidth) characterSpacing = GetCharacterSpacing(GetLayoutPosition(i));
				float trailingSpacing = characterSpacing.trailing;
				float minimumAdvanceWidth = characterSpacing.minimumAdvanceWidth;
				float visualAdvance = originalGlyphAdvances[i] - trailingSpacing;
				if (visualAdvance < 0f || originalGlyphAdvances[i] <= minimumAdvanceWidth)
				{
					visualAdvance = originalGlyphAdvances[i];
				}
				(double rotZ, int rangeStart) rotation2 = GetRotation(glyphPosition);
				double rotZ = rotation2.rotZ;
				int rotRangeStart = rotation2.rangeStart;
				Matrix3x2 glyphStyleMatrix = styleMatrix;
				Matrix3x2 rotMatrix = Matrix3x2.Identity;
				bool hasRotation = rotZ != 0.0;
				if (hasRotation)
				{
					rotMatrix = BuildRotationMatrix(rotZ);
					float halfAdv = visualAdvance / 2f;
					float strOff = ((TextFormat.ReadingDirection == ReadingDirection.TopToBottom && lastOrientationAngle == GlyphOrientationAngle.Degrees0) ? 0f : GetStrikethroughTextCenterOffset(glyphRun));
					glyphStyleMatrix = Matrix3x2.CreateTranslation(0f - halfAdv, strOff) * rotMatrix * Matrix3x2.CreateTranslation(halfAdv, 0f - strOff) * styleMatrix;
				}
				DrawGlyphRun((0f - visualAdvance) / 2f, GetStrikethroughTextCenterOffset(glyphRun), glyphRun, ref glyphStyleMatrix, drawingEffect);
				if (IsStrikethroughAt(glyphPosition))
				{
					float halfAdv2 = visualAdvance / 2f;
					float strOff2 = GetStrikethroughTextCenterOffset(glyphRun);
					float localX = 0f;
					float localY = ((TextFormat.ReadingDirection == ReadingDirection.TopToBottom && lastOrientationAngle == GlyphOrientationAngle.Degrees0) ? ((0f - lastStrikethroughThickness) / 2f) : (0f - lastStrikethroughPosition - lastStrikethroughThickness / 2f));
					DrawStrikethroughLine(0f - halfAdv2, strOff2, localX, localY, originalGlyphAdvances[i], lastStrikethroughThickness, glyphRun.FontEmSize, ref glyphStyleMatrix, drawingEffect, glyphPosition);
				}
				if (IsUnderlineAt(glyphPosition))
				{
					float halfAdv3 = visualAdvance / 2f;
					float strOff3 = GetStrikethroughTextCenterOffset(glyphRun);
					float localX2 = 0f;
					float localY2 = ((TextFormat.ReadingDirection == ReadingDirection.TopToBottom && lastOrientationAngle == GlyphOrientationAngle.Degrees0) ? (lastFontEmSize / 2f - lastUnderlinePosition - lastUnderlineThickness / 2f) : (0f - lastUnderlinePosition - lastUnderlineThickness / 2f));
					DrawUnderlineLine(0f - halfAdv3, strOff3, localX2, localY2, originalGlyphAdvances[i], lastUnderlineThickness, glyphRun.FontEmSize, ref glyphStyleMatrix, drawingEffect, glyphPosition);
				}
				devices.DeviceContext.EndDraw();
				devices.DeviceContext.Target = null;
				commandList.Close();
				int horizontalDirection = ((glyphRun.BidiLevel != 1) ? 1 : (-1));
				int effectiveTextLength = TextLength;
				int effectivePosition = displayUnitIndex;
				CharacterTimingSection sec = null;
				(int, int) secDisplay = (0, 0);
				if ((object)CharacterTiming != null)
				{
					sec = GetSectionForCharacter(glyphPosition);
					if ((object)sec != null)
					{
						secDisplay = GetSectionDisplayRange(sec);
						effectiveTextLength = secDisplay.Item2;
						effectivePosition = displayUnitIndex - secDisplay.Item1;
					}
				}
				int displayIndex = DisplayDirection switch
				{
					TypewriterAnimationDirection.Random => ((object)sec != null) ? GetSectionRelativeRank(randomDisplayIndex, displayUnitIndex, secDisplay) : (from x in randomDisplayIndex.Select((int value, int item) => (value: value, i: item))
						where x.value == displayUnitIndex
						select x.i).DefaultIfEmpty().First(), 
					TypewriterAnimationDirection.FromFirst => effectivePosition, 
					TypewriterAnimationDirection.FromLast => effectiveTextLength - 1 - effectivePosition, 
					_ => throw new NotImplementedException(), 
				};
				int hideIndex = HideDirection switch
				{
					TypewriterAnimationDirection.Random => ((object)sec != null) ? GetSectionRelativeRank(randomHideIndex, displayUnitIndex, secDisplay) : (from x in randomHideIndex.Select((int value, int item) => (value: value, i: item))
						where x.value == displayUnitIndex
						select x.i).DefaultIfEmpty().First(), 
					TypewriterAnimationDirection.FromFirst => effectivePosition, 
					TypewriterAnimationDirection.FromLast => effectiveTextLength - 1 - effectivePosition, 
					_ => throw new NotImplementedException(), 
				};
				double timeOffset;
				double durationOffset;
				if ((object)CharacterTiming != null && glyphPosition < CharacterTiming.DisplayTimesMs.Length)
				{
					timeOffset = 0.0 - CharacterTiming.DisplayTimesMs[glyphPosition];
					double hideTimeMs = ((glyphPosition < CharacterTiming.HideTimesMs.Length) ? CharacterTiming.HideTimesMs[glyphPosition] : double.MaxValue);
					double baseDurationOffset = ((hideTimeMs < double.MaxValue) ? (hideTimeMs - Duration.TotalMilliseconds) : 0.0);
					if (HideInterval > 0.0)
					{
						baseDurationOffset += HideDirection switch
						{
							TypewriterAnimationDirection.FromFirst => (double)(-(effectiveTextLength - 1 - effectivePosition)) * HideInterval, 
							TypewriterAnimationDirection.FromLast => (double)(-effectivePosition) * HideInterval, 
							TypewriterAnimationDirection.Random => (double)(-(effectiveTextLength - 1 - (((object)sec != null) ? GetSectionRelativeRank(randomHideIndex, displayUnitIndex, secDisplay) : (from x in randomHideIndex.Select((int value, int idx) => (value: value, idx: idx))
								where x.value == displayUnitIndex
								select x.idx).DefaultIfEmpty().First()))) * HideInterval, 
							_ => 0.0, 
						};
					}
					durationOffset = Math.Min(baseDurationOffset, 0.0);
				}
				else
				{
					timeOffset = Math.Min(0.0, (0.0 - DisplayInterval) * (double)displayIndex);
					durationOffset = Math.Min(0.0, (0.0 - HideInterval) * (double)(effectiveTextLength - 1 - hideIndex));
				}
				float advanceBeforeCurrent = originalGlyphAdvances[..i].Sum();
				Vector2 offset = Vector2.Transform(new Vector2(advanceBeforeCurrent * (float)horizontalDirection, 0f), styleMatrix);
				var (posOffX, posOffY, posAbsX, posAbsY, posRelAbsX, posRelAbsY, posRangeStart, posGrpId) = GetPositionOffset(glyphPosition);
				if (posAbsX)
				{
					double absXValue = posOffX;
					if (absoluteOffsetCacheX.TryGetValue(posRangeStart, out var cachedX))
					{
						posOffX = cachedX;
					}
					else if (hasLastAbsoluteCacheX && absXValue == lastAbsoluteValueX && posGrpId == lastPositionGroupId)
					{
						posOffX = lastAbsoluteCachedX;
						absoluteOffsetCacheX[posRangeStart] = posOffX;
					}
					else
					{
						posOffX = ResolveAbsoluteOffsetX(posOffX, posRangeStart, baselineOriginX, advanceBeforeCurrent);
					}
					lastAbsoluteValueX = absXValue;
					lastAbsoluteCachedX = posOffX;
					hasLastAbsoluteCacheX = true;
					lastPositionGroupId = posGrpId;
				}
				else if (posRelAbsX && hasLastAbsoluteCacheX)
				{
					posOffX = lastAbsoluteCachedX + posOffX;
				}
				if (posAbsY)
				{
					double absYValue = posOffY;
					if (absoluteOffsetCacheY.TryGetValue(posRangeStart, out var cachedY))
					{
						posOffY = cachedY;
					}
					else if (hasLastAbsoluteCacheY && absYValue == lastAbsoluteValueY && posGrpId == lastPositionGroupId)
					{
						posOffY = lastAbsoluteCachedY;
						absoluteOffsetCacheY[posRangeStart] = posOffY;
					}
					else
					{
						posOffY = ResolveAbsoluteOffsetY(posOffY, posRangeStart, baselineOriginY);
					}
					lastAbsoluteValueY = absYValue;
					lastAbsoluteCachedY = posOffY;
					hasLastAbsoluteCacheY = true;
					lastPositionGroupId = posGrpId;
				}
				else if (posRelAbsY && hasLastAbsoluteCacheY)
				{
					posOffY = lastAbsoluteCachedY + posOffY;
				}
				Vector2 rotationPosDelta = Vector2.Zero;
				if (hasRotation && rotationCenters.TryGetValue(rotRangeStart, out var centerAdv))
				{
					Vector2 relScreen = Vector2.Transform(new Vector2((advanceBeforeCurrent + visualAdvance / 2f - centerAdv) * (float)horizontalDirection, 0f), styleMatrix);
					rotationPosDelta = Vector2.Transform(relScreen, rotMatrix) - relScreen;
				}
				if (RubyEntries.Count > 0)
				{
					foreach (var (rStart2, rLen, _, _) in RubyEntries)
					{
						if (glyphPosition >= rStart2 && glyphPosition < rStart2 + rLen)
						{
							RubyParentPositions[glyphPosition] = (baselineOriginX + offset.X, baselineOriginY + offset.Y, originalGlyphAdvances[i], GetStrikethroughTextCenterOffset(glyphRun));
							if (posOffX != 0.0 || posOffY != 0.0)
							{
								RubyParentScreenOffsets[glyphPosition] = ((float)posOffX, 0f - (float)posOffY);
							}
							break;
						}
					}
				}
				if (TextFormat.ReadingDirection == ReadingDirection.TopToBottom)
				{
					float ha = visualAdvance / 2f;
					float so = GetStrikethroughTextCenterOffset(glyphRun);
					float vcX = ((lastOrientationAngle == GlyphOrientationAngle.Degrees0) ? (0f - ha) : (so - ha));
					float vcY = ha + so;
					DividedVisualCenters.Add(new Vector2(vcX, vcY));
				}
				else
				{
					DividedVisualCenters.Add(Vector2.Zero);
				}
				Vector2 drawingOffset = new Vector2(baselineOriginX + visualAdvance / 2f + (float)posOffX, baselineOriginY - GetStrikethroughTextCenterOffset(glyphRun) - (float)posOffY) + offset + rotationPosDelta;
				TimeSpan timeOffset2 = TimeSpan.FromMilliseconds(timeOffset);
				TimeSpan durationOffset2 = TimeSpan.FromMilliseconds(durationOffset);
				SourceOutput output = new SourceOutput(commandList, null, drawingOffset, default, timeOffset2, durationOffset2);
				DividedOutputIndexByCleanPosition[glyphPosition] = outputs.Count;
				outputs.Add(output);
				disposer.Collect(output);
			}
			return;
		}
		if (baselineOriginY != lastBaselineOriginY)
		{
			if ((object)CharacterTiming != null && !float.IsNaN(lastBaselineOriginY) && !currentLineHasVisibleGlyphs && !currentLineHasPreservedSpace)
			{
				hiddenVerticalAdvance += baselineOriginY - lastBaselineOriginY;
			}
			hiddenCharacterAdvance = 0f;
			currentLineHasVisibleGlyphs = false;
			currentLineHasPreservedSpace = false;
			lastBaselineOriginY = baselineOriginY;
		}
		float[] preAnimAdvances = null;
		if (RubyEntries.Count > 0)
		{
			preAnimAdvances = glyphRun.Advances.ToArray();
		}
		int[] preAnimCleanPositions = currentGlyphCleanPositions;
		float hiddenAdvanceBeforeRun = hiddenCharacterAdvance;
		if ((object)CharacterTiming != null || 0.01 < DisplayInterval || 0.01 < HideInterval)
		{
			ApplyDisplayHideAnimation(glyphRun);
		}
		ApplyPositionOffsets(glyphRun, baselineOriginX);
		if (glyphRun.Indices.Length == 0)
		{
			return;
		}
		currentLineHasVisibleGlyphs = true;
		float effectiveBaseX = baselineOriginX - hiddenAdvanceBeforeRun;
		float effectiveBaseY = baselineOriginY - hiddenVerticalAdvance;
		if (RubyEntries.Count > 0 && preAnimAdvances != null)
		{
			bool isVerticalLayout = TextFormat.ReadingDirection == ReadingDirection.TopToBottom;
			float advAccum = 0f;
			for (int ri = 0; ri < preAnimAdvances.Length; ri++)
			{
				int charPos = ((ri < preAnimCleanPositions.Length) ? preAnimCleanPositions[ri] : (glyphPosition + ri));
				foreach (var (rStart3, rLen2, _, _) in RubyEntries)
				{
					if (charPos < rStart3 || charPos >= rStart3 + rLen2)
					{
						continue;
					}
					float glyphX;
					float glyphY;
					if (isVerticalLayout)
					{
						glyphX = baselineOriginX;
						glyphY = baselineOriginY + advAccum;
					}
					else
					{
						glyphX = baselineOriginX + advAccum;
						glyphY = baselineOriginY;
					}
					bool charHasRotation = false;
					foreach (var (rotS, rotL, _) in RotationEntries)
					{
						if (charPos >= rotS && charPos < rotS + rotL)
						{
							charHasRotation = true;
							break;
						}
					}
					if (!charHasRotation)
					{
						var (pox, poy, pAbsX, pAbsY, pRelAbsX, pRelAbsY, pRange, pGrpId) = GetPositionOffset(charPos);
						if (pAbsX)
						{
							double absXVal = pox;
							if (absoluteOffsetCacheX.TryGetValue(pRange, out var cx))
							{
								pox = cx;
							}
							else if (hasLastAbsoluteCacheX && absXVal == lastAbsoluteValueX && pGrpId == lastPositionGroupId)
							{
								pox = lastAbsoluteCachedX;
								absoluteOffsetCacheX[pRange] = pox;
							}
							else
							{
								float advBefore2 = 0f;
								for (int aj = 0; aj < ri; aj++)
								{
									advBefore2 += preAnimAdvances[aj];
								}
								pox = ResolveAbsoluteOffsetX(pox, pRange, baselineOriginX, advBefore2);
							}
							lastAbsoluteValueX = absXVal;
							lastAbsoluteCachedX = pox;
							hasLastAbsoluteCacheX = true;
							lastPositionGroupId = pGrpId;
						}
						else if (pRelAbsX && hasLastAbsoluteCacheX)
						{
							pox = lastAbsoluteCachedX + pox;
						}
						if (pAbsY)
						{
							double absYVal = poy;
							if (absoluteOffsetCacheY.TryGetValue(pRange, out var cy))
							{
								poy = cy;
							}
							else if (hasLastAbsoluteCacheY && absYVal == lastAbsoluteValueY && pGrpId == lastPositionGroupId)
							{
								poy = lastAbsoluteCachedY;
								absoluteOffsetCacheY[pRange] = poy;
							}
							else
							{
								poy = ResolveAbsoluteOffsetY(poy, pRange, baselineOriginY);
							}
							lastAbsoluteValueY = absYVal;
							lastAbsoluteCachedY = poy;
							hasLastAbsoluteCacheY = true;
							lastPositionGroupId = pGrpId;
						}
						else if (pRelAbsY && hasLastAbsoluteCacheY)
						{
							poy = lastAbsoluteCachedY + poy;
						}
						glyphX += (float)pox;
						glyphY -= (float)poy;
					}
					RubyParentPositions[charPos] = (glyphX, glyphY, preAnimAdvances[ri], GetStrikethroughTextCenterOffset(glyphRun));
					break;
				}
				advAccum += preAnimAdvances[ri];
			}
		}
		if (RotationEntries.Count > 0 && HasRotationInCurrentRun(glyphRun.Indices.Length))
		{
			RenderSegmentsWithRotation(effectiveBaseX, effectiveBaseY, glyphRun, styleMatrix, drawingEffect);
			return;
		}
		DrawGlyphRun(effectiveBaseX, effectiveBaseY, glyphRun, ref styleMatrix, drawingEffect);
		DrawStrikethroughForGlyphRange(effectiveBaseX, effectiveBaseY, 0, glyphRun.Indices.Length, glyphRun.Advances, glyphRun.Offsets, ref styleMatrix, drawingEffect);
		DrawUnderlineForGlyphRange(effectiveBaseX, effectiveBaseY, 0, glyphRun.Indices.Length, glyphRun.Advances, glyphRun.Offsets, ref styleMatrix, drawingEffect);
	}

	private Vector2 GetCenter()
	{
		TextMetrics metrics = TextLayout.Metrics;
		float x;
		float y;
		if (TextFormat.ReadingDirection == ReadingDirection.LeftToRight)
		{
			x = TextFormat.TextAlignment switch
			{
				TextAlignment.Leading => metrics.Width / 2f, 
				TextAlignment.Center => 0f, 
				TextAlignment.Trailing => (0f - metrics.Width) / 2f, 
				TextAlignment.Justified => 0f, 
				_ => throw new NotImplementedException(), 
			};
			y = TextFormat.ParagraphAlignment switch
			{
				ParagraphAlignment.Near => 0f, 
				ParagraphAlignment.Center => metrics.Height / 2f, 
				ParagraphAlignment.Far => (0f - metrics.Height) / 2f, 
				_ => throw new NotImplementedException(), 
			};
		}
		else
		{
			x = TextFormat.ParagraphAlignment switch
			{
				ParagraphAlignment.Near => (0f - metrics.Width) / 2f, 
				ParagraphAlignment.Center => 0f, 
				ParagraphAlignment.Far => metrics.Width / 2f, 
				_ => throw new NotImplementedException(), 
			};
			y = TextFormat.TextAlignment switch
			{
				TextAlignment.Leading => metrics.Height / 2f, 
				TextAlignment.Center => 0f, 
				TextAlignment.Trailing => (0f - metrics.Height) / 2f, 
				TextAlignment.Justified => 0f, 
				_ => throw new NotImplementedException(), 
			};
		}
		return new Vector2(x, y);
	}

	private void ApplyDisplayHideAnimation(GlyphRun glyphRun)
	{
		bool[] displayFlags = GetDisplayCharacterFlags();
		List<ushort> displayIndices = new List<ushort>();
		List<float> displayAdvances = new List<float>();
		List<GlyphOffset> displayOffsets = new List<GlyphOffset>();
		List<int> displayCleanPositions = new List<int>();
		float currentOffset = 0f;
		for (int i = 0; i < glyphRun.Indices.Length; i++)
		{
			int cleanPos = GetGlyphCleanPosition(i);
			int displayIndex = ToDisplayIndex(cleanPos);
			if (displayFlags.Length == 0 || ((displayIndex < displayFlags.Length) ? displayFlags[displayIndex] : displayFlags[^1]))
			{
				glyphRun.Offsets[i].AdvanceOffset += currentOffset;
				displayIndices.Add(glyphRun.Indices[i]);
				displayAdvances.Add(glyphRun.Advances[i]);
				displayOffsets.Add(glyphRun.Offsets[i]);
				displayCleanPositions.Add(cleanPos);
			}
			else if ((object)CharacterTiming != null && cleanPos < CharacterTiming.HideTimesMs.Length && CharacterTiming.HideTimesMs[cleanPos] < double.MaxValue && Time.TotalMilliseconds >= CharacterTiming.HideTimesMs[cleanPos])
			{
				hiddenCharacterAdvance += glyphRun.Advances[i];
			}
			else
			{
				currentOffset += glyphRun.Advances[i];
				currentLineHasPreservedSpace = true;
			}
		}
		glyphRun.Indices = displayIndices.ToArray();
		glyphRun.Advances = displayAdvances.ToArray();
		glyphRun.Offsets = displayOffsets.ToArray();
		currentGlyphCleanPositions = displayCleanPositions.ToArray();
	}

	private void ApplyPositionOffsets(GlyphRun glyphRun, float baselineOriginX)
	{
		appliedPosOffsets.Clear();
		if (PositionOffsets.Count == 0)
		{
			return;
		}
		for (int i = 0; i < glyphRun.Offsets.Length; i++)
		{
			int cleanPos = GetGlyphCleanPosition(i);
			var (offsetX, offsetY, isAbsX, isAbsY, isRelAbsX, isRelAbsY, rangeStart, posGroupId) = GetPositionOffset(cleanPos);
			if (isAbsX)
			{
				double absXValue = offsetX;
				if (absoluteOffsetCacheX.TryGetValue(rangeStart, out var cachedX))
				{
					offsetX = cachedX;
				}
				else if (hasLastAbsoluteCacheX && absXValue == lastAbsoluteValueX && posGroupId == lastPositionGroupId)
				{
					offsetX = lastAbsoluteCachedX;
					absoluteOffsetCacheX[rangeStart] = offsetX;
				}
				else
				{
					float advanceBefore = 0f;
					for (int j = 0; j < i; j++)
					{
						advanceBefore += glyphRun.Advances[j];
					}
					offsetX = ResolveAbsoluteOffsetX(offsetX, rangeStart, baselineOriginX, advanceBefore);
				}
				lastAbsoluteValueX = absXValue;
				lastAbsoluteCachedX = offsetX;
				hasLastAbsoluteCacheX = true;
				lastPositionGroupId = posGroupId;
			}
			else if (isRelAbsX && hasLastAbsoluteCacheX)
			{
				offsetX = lastAbsoluteCachedX + offsetX;
			}
			if (isAbsY)
			{
				double absYValue = offsetY;
				if (absoluteOffsetCacheY.TryGetValue(rangeStart, out var cachedY))
				{
					offsetY = cachedY;
				}
				else if (hasLastAbsoluteCacheY && absYValue == lastAbsoluteValueY && posGroupId == lastPositionGroupId)
				{
					offsetY = lastAbsoluteCachedY;
					absoluteOffsetCacheY[rangeStart] = offsetY;
				}
				else
				{
					offsetY = ResolveAbsoluteOffsetY(offsetY, rangeStart, textOriginY);
				}
				lastAbsoluteValueY = absYValue;
				lastAbsoluteCachedY = offsetY;
				hasLastAbsoluteCacheY = true;
				lastPositionGroupId = posGroupId;
			}
			else if (isRelAbsY && hasLastAbsoluteCacheY)
			{
				offsetY = lastAbsoluteCachedY + offsetY;
			}
			if (offsetX != 0.0 || offsetY != 0.0)
			{
				float advDelta;
				float ascDelta;
				if (TextFormat.ReadingDirection == ReadingDirection.TopToBottom)
				{
					advDelta = 0f - (float)offsetY;
					ascDelta = (float)offsetX;
				}
				else
				{
					advDelta = (float)offsetX;
					ascDelta = (float)offsetY;
				}
				glyphRun.Offsets[i].AdvanceOffset += advDelta;
				glyphRun.Offsets[i].AscenderOffset += ascDelta;
				appliedPosOffsets[cleanPos] = (advDelta, ascDelta);
			}
		}
	}

	private bool IsDisplayed(double displayTimeMs)
	{
		if (double.IsNaN(displayTimeMs))
		{
			return false;
		}
		double ticks = displayTimeMs * 10000.0;
		if (ticks >= 9.223372036854776E+18)
		{
			return false;
		}
		if (ticks <= -9.223372036854776E+18)
		{
			return true;
		}
		return Time.Ticks >= (long)ticks;
	}

	private bool IsVisibleAtHideOrder(double sectionEndTimeMs, int hideOrder)
	{
		double durationOffsetMs = Math.Min(sectionEndTimeMs - Duration.TotalMilliseconds - HideInterval * (double)hideOrder, 0.0);
		if (double.IsNaN(durationOffsetMs))
		{
			return false;
		}
		double ticks = durationOffsetMs * 10000.0;
		if (ticks <= -9.223372036854776E+18)
		{
			return false;
		}
		return Time < Duration + new TimeSpan((long)ticks);
	}

	private static int CountWhile(Func<int, bool> holds, int estimatedCount, int maxCount)
	{
		int count = Math.Clamp(estimatedCount, 0, maxCount);
		while (count > 0 && !holds(count - 1))
		{
			count--;
		}
		for (; count < maxCount && holds(count); count++)
		{
		}
		return count;
	}

	private int GetDisplayedCount()
	{
		if (DisplayInterval <= 0.0)
		{
			return TextLength;
		}
		int estimated = (int)(Time.TotalMilliseconds / DisplayInterval) + 1;
		return CountWhile((int order) => IsDisplayed(DisplayInterval * (double)order), estimated, TextLength);
	}

	private int GetNotHiddenCount()
	{
		if (HideInterval <= 0.0)
		{
			return TextLength;
		}
		int estimated = (int)((Duration.TotalMilliseconds - Time.TotalMilliseconds) / HideInterval) + 1;
		return CountWhile((int order) => IsVisibleAtHideOrder(Duration.TotalMilliseconds, order), estimated, TextLength);
	}

	private bool[] GetDisplayCharacterFlags()
	{
		bool[] result = new bool[TextLength];
		for (int i = 0; i < TextLength; i++)
		{
			result[i] = true;
		}
		if ((object)CharacterTiming != null)
		{
			double timeMs = Time.TotalMilliseconds;
			double[] displayTimesMs = CharacterTiming.DisplayTimesMs;
			double[] hideTimesMs = CharacterTiming.HideTimesMs;
			for (int j = 0; j < TextLength; j++)
			{
				int cleanPos = ToCleanPosition(j);
				if (cleanPos < displayTimesMs.Length && cleanPos < hideTimesMs.Length)
				{
					result[j] = IsDisplayed(displayTimesMs[cleanPos]) && timeMs < hideTimesMs[cleanPos];
				}
				else if (cleanPos < displayTimesMs.Length)
				{
					result[j] = IsDisplayed(displayTimesMs[cleanPos]);
				}
			}
			if (HideInterval > 0.0)
			{
				ApplySectionBasedAnimation(result, timeMs);
			}
		}
		else if (DisplayInterval > 0.0)
		{
			if (DisplayDirection == TypewriterAnimationDirection.Random)
			{
				int displayedCount = GetDisplayedCount();
				int k;
				for (k = 0; k < TextLength; k++)
				{
					int virtualIndex = (from x in randomDisplayIndex.Select((int value, int item) => (value: value, i: item))
						where x.value == k
						select x.i).DefaultIfEmpty().First();
					result[k] = result[k] && virtualIndex < displayedCount;
				}
			}
			else
			{
				(int start, int end) displayTextRange = GetDisplayTextRange();
				int start = displayTextRange.start;
				int end = displayTextRange.end;
				for (int i2 = 0; i2 < start; i2++)
				{
					result[i2] = false;
				}
				for (int i3 = end; i3 < TextLength; i3++)
				{
					result[i3] = false;
				}
			}
		}
		if (HideInterval > 0.0 && (object)CharacterTiming == null)
		{
			if (HideDirection == TypewriterAnimationDirection.Random)
			{
				int notHiddenCount = GetNotHiddenCount();
				int i4;
				for (i4 = 0; i4 < TextLength; i4++)
				{
					int virtualIndex2 = (from x in randomHideIndex.Select((int value, int item) => (value: value, i: item))
						where x.value == i4
						select x.i).DefaultIfEmpty().First();
					result[i4] = result[i4] && virtualIndex2 >= TextLength - notHiddenCount;
				}
			}
			else
			{
				(int start, int end) hideTextRange = GetHideTextRange();
				int start2 = hideTextRange.start;
				int end2 = hideTextRange.end;
				for (int i5 = 0; i5 < start2; i5++)
				{
					result[i5] = false;
				}
				for (int i6 = end2; i6 < TextLength; i6++)
				{
					result[i6] = false;
				}
			}
		}
		return result;
	}

	private void ApplySectionBasedAnimation(bool[] result, double timeMs)
	{
		if ((object)CharacterTiming == null)
		{
			return;
		}
		IReadOnlyList<CharacterTimingSection> sections = CharacterTiming.Sections;
		if (sections.Count == 0)
		{
			return;
		}
		foreach (CharacterTimingSection section in sections)
		{
			if (section.Length == 0)
			{
				continue;
			}
			double sectionEndTime = section.HideTimeMs;
			if (HideInterval > 0.0 && sectionEndTime < double.MaxValue)
			{
				(int, int) secDisplay = GetSectionDisplayRange(section);
				int estimated = (int)((sectionEndTime - timeMs) / HideInterval) + 1;
				int visibleCount = CountWhile((int order) => IsVisibleAtHideOrder(sectionEndTime, order), estimated, secDisplay.Item2);
				ApplySectionHideAnimation(result, secDisplay, visibleCount);
			}
		}
		if (!(HideInterval > 0.0))
		{
			return;
		}
		CharacterTimingSection lastSection = sections[sections.Count - 1];
		if (lastSection.HideTimeMs >= double.MaxValue)
		{
			(int, int) secDisplay2 = GetSectionDisplayRange(lastSection);
			double sectionEndTime2 = Duration.TotalMilliseconds;
			int visibleCount2 = CountWhile(estimatedCount: (int)((sectionEndTime2 - timeMs) / HideInterval) + 1, holds: (int order) => IsVisibleAtHideOrder(sectionEndTime2, order), maxCount: secDisplay2.Item2);
			ApplySectionHideAnimation(result, secDisplay2, visibleCount2);
		}
	}

	private void ApplySectionHideAnimation(bool[] result, (int start, int length) sectionRange, int visibleCount)
	{
		if (visibleCount >= sectionRange.length)
		{
			return;
		}
		switch (HideDirection)
		{
		case TypewriterAnimationDirection.FromFirst:
		{
			for (int j = 0; j < sectionRange.length - visibleCount; j++)
			{
				result[sectionRange.start + j] = false;
			}
			break;
		}
		case TypewriterAnimationDirection.FromLast:
		{
			for (int k = visibleCount; k < sectionRange.length; k++)
			{
				result[sectionRange.start + k] = false;
			}
			break;
		}
		case TypewriterAnimationDirection.Random:
		{
			for (int i = 0; i < sectionRange.length; i++)
			{
				int globalIdx = sectionRange.start + i;
				if (GetSectionRelativeRank(randomHideIndex, globalIdx, sectionRange) < sectionRange.length - visibleCount)
				{
					result[globalIdx] = false;
				}
			}
			break;
		}
		}
	}

	public (int start, int end) GetTextRange()
	{
		int start = 0;
		int end = TextLength;
		if ((object)CharacterTiming != null)
		{
			bool[] flags = GetDisplayCharacterFlags();
			int first = TextLength;
			int last = -1;
			for (int i = 0; i < TextLength; i++)
			{
				if (flags[i])
				{
					if (i < first)
					{
						first = i;
					}
					if (i > last)
					{
						last = i;
					}
				}
			}
			start = first;
			end = ((last >= 0) ? (last + 1) : 0);
		}
		else if (DisplayInterval > 0.0)
		{
			(start, end) = GetDisplayTextRange();
		}
		if (HideInterval > 0.0 && (object)CharacterTiming == null)
		{
			(int, int) hideRange = GetHideTextRange();
			start = Math.Max(start, hideRange.Item1);
			end = Math.Min(end, hideRange.Item2);
		}
		if (end < start)
		{
			start = end;
		}
		start = Math.Max(0, start);
		end = Math.Min(TextLength, end);
		return (start: start, end: end);
	}

	private (int start, int end) GetDisplayTextRange()
	{
		int start = 0;
		int end = TextLength;
		if (DisplayInterval > 0.0)
		{
			int visibleCount = GetDisplayedCount();
			if (DisplayDirection == TypewriterAnimationDirection.FromFirst)
			{
				end = visibleCount;
			}
			else
			{
				start = TextLength - visibleCount;
			}
		}
		if (end < start)
		{
			start = end;
		}
		start = Math.Max(0, start);
		end = Math.Min(TextLength, end);
		return (start: start, end: end);
	}

	private (int start, int end) GetHideTextRange()
	{
		int start = 0;
		int end = TextLength;
		if (HideInterval > 0.0)
		{
			int visibleCount = GetNotHiddenCount();
			if (HideDirection == TypewriterAnimationDirection.FromFirst)
			{
				start = TextLength - visibleCount;
			}
			else
			{
				end = visibleCount;
			}
		}
		if (end < start)
		{
			start = end;
		}
		start = Math.Max(0, start);
		end = Math.Min(TextLength, end);
		return (start: start, end: end);
	}

	private CharacterTimingSection? GetSectionForCharacter(int charIndex)
	{
		if ((object)CharacterTiming == null)
		{
			return null;
		}
		foreach (CharacterTimingSection section in CharacterTiming.Sections)
		{
			if (charIndex >= section.Start && charIndex < section.Start + section.Length)
			{
				return section;
			}
		}
		return null;
	}

	private static int GetSectionRelativeRank(List<int> globalRandomIndex, int displayIndex, (int start, int length) sectionRange)
	{
		int rank = 0;
		for (int idx = 0; idx < globalRandomIndex.Count; idx++)
		{
			int charIdx = globalRandomIndex[idx];
			if (charIdx == displayIndex)
			{
				return rank;
			}
			if (charIdx >= sectionRange.start && charIdx < sectionRange.start + sectionRange.length)
			{
				rank++;
			}
		}
		return 0;
	}

	protected virtual void DrawGlyphRun(float baselineOriginX, float baselineOriginY, GlyphRun glyphRun, ref Matrix3x2 styleMatrix, IUnknown drawingEffect)
	{
		isDrawn = true;
	}

	protected virtual void DrawStrikethroughLine(float baseX, float baseY, float localX, float localY, float width, float thickness, float fontEmSize, ref Matrix3x2 styleMatrix, IUnknown drawingEffect, int textPosition = 0)
	{
	}

	protected virtual void DrawUnderlineLine(float baseX, float baseY, float localX, float localY, float width, float thickness, float fontEmSize, ref Matrix3x2 styleMatrix, IUnknown drawingEffect, int textPosition = 0)
	{
	}

	public void DrawInlineObject(nint clientDrawingContext, float originX, float originY, IDWriteInlineObject inlineObject, RawBool isSideways, RawBool isRightToLeft, IUnknown clientDrawingEffect)
	{
	}

	public void DrawInlineObject(nint clientDrawingContext, float originX, float originY, GlyphOrientationAngle orientationAngle, IDWriteInlineObject inlineObject, RawBool isSideways, RawBool isRightToLeft, IUnknown clientDrawingEffect)
	{
	}

	public void DrawStrikethrough(nint clientDrawingContext, float baselineOriginX, float baselineOriginY, GlyphOrientationAngle orientationAngle, ref Strikethrough strikethrough, IUnknown clientDrawingEffect)
	{
	}

	public void DrawUnderline(nint clientDrawingContext, float baselineOriginX, float baselineOriginY, GlyphOrientationAngle orientationAngle, ref Underline underline, IUnknown clientDrawingEffect)
	{
	}

	public void DrawStrikethrough(nint clientDrawingContext, float baselineOriginX, float baselineOriginY, ref Strikethrough strikethrough, IUnknown clientDrawingEffect)
	{
	}

	public void DrawUnderline(nint clientDrawingContext, float baselineOriginX, float baselineOriginY, ref Underline underline, IUnknown clientDrawingEffect)
	{
	}

	public Matrix3x2 GetCurrentTransform(nint clientDrawingContext)
	{
		return Matrix3x2.Identity;
	}

	public float GetPixelsPerDip(nint clientDrawingContext)
	{
		return 1f;
	}

	public RawBool IsPixelSnappingDisabled(nint clientDrawingContext)
	{
		return false;
	}

	protected override void DisposeCore(bool disposing)
	{
		base.DisposeCore(disposing);
		if (disposing)
		{
			textLayout1?.Dispose();
			textLayout1 = null;
			disposer?.DisposeAndClear();
		}
	}
}
