using System;
using System.Linq;
using System.Numerics;
using SharpGen.Runtime;
using Vortice;
using Vortice.Direct2D1;
using Vortice.DirectWrite;
using Vortice.Mathematics;
using YukkuriMovieMaker.Commons;
using YukkuriMovieMaker.Project.Items;
using YukkuriMovieMaker.Resources.Localization;

namespace TextShape.Text;

internal class CustomTextBackgroundRenderer : CustomTextRendererBase
{
	public Color4 StyleColor { get; set; }

	public Style Style { get; set; }

	public float Opacity { get; set; }

	public CustomTextBackgroundRenderer(IGraphicsDevicesAndContext devices)
		: base(devices)
	{
	}

	protected override void DrawGlyphRun(float baselineOriginX, float baselineOriginY, GlyphRun glyphRun, ref Matrix3x2 styleMatrix, IUnknown drawingEffect)
	{
		int sliceOffset = currentGlyphSliceOffset;
		base.DrawGlyphRun(baselineOriginX, baselineOriginY, glyphRun, ref styleMatrix, drawingEffect);
		int glyphCount = glyphRun.Indices.Length;
		if (glyphCount > 1 && HasVaryingDecorationOverrides(TextPositionAt, glyphCount))
		{
			ushort[] origIndices = glyphRun.Indices;
			float[] origAdvances = glyphRun.Advances;
			GlyphOffset[] origOffsets = glyphRun.Offsets;
			int horizontalDirection = ((glyphRun.BidiLevel % 2 <= 0) ? 1 : (-1));
			int segStart = 0;
			while (segStart < glyphCount)
			{
				Color4? segColor = GetDecorationColor(TextPositionAt(segStart));
				Style segStyle = GetEffectiveStyle(TextPositionAt(segStart));
				int segEnd;
				for (segEnd = segStart + 1; segEnd < glyphCount; segEnd++)
				{
					Color4? nextColor = GetDecorationColor(TextPositionAt(segEnd));
					Style nextStyle = GetEffectiveStyle(TextPositionAt(segEnd));
					if (!object.Equals(segColor, nextColor) || segStyle != nextStyle)
					{
						break;
					}
				}
				glyphRun.Indices = origIndices[segStart..segEnd];
				glyphRun.Advances = origAdvances[segStart..segEnd];
				glyphRun.Offsets = origOffsets[segStart..segEnd];
				float advanceOffset = origAdvances[..segStart].Sum() * (float)horizontalDirection;
				if (segStyle != Style.Normal)
				{
					Color4 effectiveColor = segColor ?? StyleColor;
					DrawGlyphRunOutline(baselineOriginX, baselineOriginY, advanceOffset, glyphRun, ref styleMatrix, effectiveColor, segStyle);
				}
				segStart = segEnd;
			}
			glyphRun.Indices = origIndices;
			glyphRun.Advances = origAdvances;
			glyphRun.Offsets = origOffsets;
		}
		else
		{
			Style effectiveStyle = GetEffectiveStyle(TextPositionAt(0));
			if (effectiveStyle == Style.Normal)
			{
				devices.DeviceContext.Transform = styleMatrix * Matrix3x2.CreateTranslation(baselineOriginX, baselineOriginY);
				devices.DeviceContext.FillRectangle(new RawRectF(0f, 0f, 1f, 1f), GetSolidColorBrush(new Color4(0f, 0f, 0f, 0f)));
				devices.DeviceContext.Transform = Matrix3x2.Identity;
			}
			else
			{
				Color4 effectiveColor2 = GetDecorationColor(TextPositionAt(0)) ?? StyleColor;
				DrawGlyphRunOutline(baselineOriginX, baselineOriginY, 0f, glyphRun, ref styleMatrix, effectiveColor2, effectiveStyle);
			}
		}
		int TextPositionAt(int glyphIndex)
		{
			return GetGlyphCleanPosition(sliceOffset + glyphIndex);
		}
	}

	private Style GetEffectiveStyle(int textPosition)
	{
		return GetDecorationStyle(textPosition) ?? Style;
	}

	private bool HasVaryingDecorationOverrides(Func<int, int> textPositionAt, int count)
	{
		Color4? firstColor = GetDecorationColor(textPositionAt(0));
		Style firstStyle = GetEffectiveStyle(textPositionAt(0));
		for (int i = 1; i < count; i++)
		{
			Color4? color = GetDecorationColor(textPositionAt(i));
			Style style = GetEffectiveStyle(textPositionAt(i));
			if (!object.Equals(firstColor, color) || firstStyle != style)
			{
				return true;
			}
		}
		return false;
	}

	private void DrawGlyphRunOutline(float baselineOriginX, float baselineOriginY, float advanceOffset, GlyphRun glyphRun, ref Matrix3x2 styleMatrix, Color4 effectiveColor, Style effectiveStyle)
	{
		using ID2D1PathGeometry1 path = devices.D2D.Factory.CreatePathGeometry();
		using (ID2D1GeometrySink sink = path.Open())
		{
			glyphRun.FontFace.GetGlyphRunOutline(glyphRun.FontEmSize, glyphRun.Indices, glyphRun.Advances, glyphRun.Offsets, glyphRun.IsSideways, glyphRun.BidiLevel % 2 > 0, sink);
			sink.Close();
		}
		Matrix3x2 preTransform = ((advanceOffset != 0f) ? Matrix3x2.CreateTranslation(advanceOffset, 0f) : Matrix3x2.Identity);
		if ((uint)(effectiveStyle - 3) <= 3u)
		{
			Opacity = 1f;
			ID2D1PathGeometry path2 = path;
			Matrix3x2 styleMatrix2 = preTransform * styleMatrix * Matrix3x2.CreateTranslation(baselineOriginX, baselineOriginY);
			float fontEmSize = glyphRun.FontEmSize;
			bool flag = ((effectiveStyle == Style.Border || effectiveStyle == Style.SharpBorder) ? true : false);
			DrawBorder(path2, styleMatrix2, fontEmSize / (float)(flag ? 7 : 14), effectiveColor, effectiveStyle);
		}
		else if ((uint)(effectiveStyle - 1) <= 1u)
		{
			Opacity = ((effectiveStyle == Style.Shadow) ? 1f : 0.5f);
			devices.DeviceContext.Transform = preTransform * styleMatrix * Matrix3x2.CreateTranslation(baselineOriginX + glyphRun.FontEmSize / 24f, baselineOriginY + glyphRun.FontEmSize / 24f);
			devices.DeviceContext.FillGeometry(path, GetSolidColorBrush(new Color4(effectiveColor.R, effectiveColor.G, effectiveColor.B, effectiveColor.A * Opacity)), null);
			devices.DeviceContext.Transform = Matrix3x2.Identity;
		}
	}

	protected override void DrawStrikethroughLine(float baseX, float baseY, float localX, float localY, float width, float thickness, float fontEmSize, ref Matrix3x2 styleMatrix, IUnknown drawingEffect, int textPosition = 0)
	{
		Style effectiveStyle = GetEffectiveStyle(textPosition);
		if (effectiveStyle == Style.Normal)
		{
			return;
		}
		Color4 effectiveColor = GetDecorationColor(textPosition) ?? StyleColor;
		using ID2D1RectangleGeometry rectGeometry = devices.D2D.Factory.CreateRectangleGeometry(new RawRectF(localX, localY, localX + width, localY + thickness));
		if ((uint)(effectiveStyle - 3) <= 3u)
		{
			Opacity = 1f;
			bool flag = ((effectiveStyle == Style.Border || effectiveStyle == Style.SharpBorder) ? true : false);
			float borderWidth = fontEmSize / (float)(flag ? 7 : 14);
			DrawBorder(rectGeometry, styleMatrix * Matrix3x2.CreateTranslation(baseX, baseY), borderWidth, effectiveColor, effectiveStyle);
		}
		else if ((uint)(effectiveStyle - 1) <= 1u)
		{
			Opacity = ((effectiveStyle == Style.Shadow) ? 1f : 0.5f);
			float shadowOffset = fontEmSize / 24f;
			devices.DeviceContext.Transform = styleMatrix * Matrix3x2.CreateTranslation(baseX + shadowOffset, baseY + shadowOffset);
			devices.DeviceContext.FillGeometry(rectGeometry, GetSolidColorBrush(new Color4(effectiveColor.R, effectiveColor.G, effectiveColor.B, effectiveColor.A * Opacity)), null);
			devices.DeviceContext.Transform = Matrix3x2.Identity;
		}
	}

	protected override void DrawUnderlineLine(float baseX, float baseY, float localX, float localY, float width, float thickness, float fontEmSize, ref Matrix3x2 styleMatrix, IUnknown drawingEffect, int textPosition = 0)
	{
		Style effectiveStyle = GetEffectiveStyle(textPosition);
		if (effectiveStyle == Style.Normal)
		{
			return;
		}
		Color4 effectiveColor = GetDecorationColor(textPosition) ?? StyleColor;
		using ID2D1RectangleGeometry rectGeometry = devices.D2D.Factory.CreateRectangleGeometry(new RawRectF(localX, localY, localX + width, localY + thickness));
		if ((uint)(effectiveStyle - 3) <= 3u)
		{
			Opacity = 1f;
			bool flag = ((effectiveStyle == Style.Border || effectiveStyle == Style.SharpBorder) ? true : false);
			float borderWidth = fontEmSize / (float)(flag ? 7 : 14);
			DrawBorder(rectGeometry, styleMatrix * Matrix3x2.CreateTranslation(baseX, baseY), borderWidth, effectiveColor, effectiveStyle);
		}
		else if ((uint)(effectiveStyle - 1) <= 1u)
		{
			Opacity = ((effectiveStyle == Style.Shadow) ? 1f : 0.5f);
			float shadowOffset = fontEmSize / 24f;
			devices.DeviceContext.Transform = styleMatrix * Matrix3x2.CreateTranslation(baseX + shadowOffset, baseY + shadowOffset);
			devices.DeviceContext.FillGeometry(rectGeometry, GetSolidColorBrush(new Color4(effectiveColor.R, effectiveColor.G, effectiveColor.B, effectiveColor.A * Opacity)), null);
			devices.DeviceContext.Transform = Matrix3x2.Identity;
		}
	}

	private void DrawBorder(ID2D1PathGeometry path, Matrix3x2 styleMatrix, float borderWidth, Color4 color, Style effectiveStyle)
	{
		LineJoin lineJoin;
		switch (effectiveStyle)
		{
		case Style.Border:
		case Style.BorderLight:
			lineJoin = LineJoin.Round;
			break;
		case Style.SharpBorder:
		case Style.SharpBorderLight:
			lineJoin = LineJoin.MiterOrBevel;
			break;
		default:
			throw new NotImplementedException(string.Format(Texts.XXXIsNotImplementedExceptionMessage, effectiveStyle));
		}
		LineJoin lineJoin2 = lineJoin;
		using ID2D1TransformedGeometry styleGeometry = devices.D2D.Factory.CreateTransformedGeometry(path, styleMatrix);
		using ID2D1StrokeStyle strokeStyle = devices.D2D.Factory.CreateStrokeStyle(new StrokeStyleProperties
		{
			LineJoin = lineJoin2,
			MiterLimit = 2f
		});
		devices.DeviceContext.DrawGeometry(styleGeometry, GetSolidColorBrush(color), borderWidth, strokeStyle);
	}

	private void DrawBorder(ID2D1Geometry geometry, Matrix3x2 styleMatrix, float borderWidth, Color4 color, Style effectiveStyle)
	{
		LineJoin lineJoin;
		switch (effectiveStyle)
		{
		case Style.Border:
		case Style.BorderLight:
			lineJoin = LineJoin.Round;
			break;
		case Style.SharpBorder:
		case Style.SharpBorderLight:
			lineJoin = LineJoin.MiterOrBevel;
			break;
		default:
			throw new NotImplementedException(string.Format(Texts.XXXIsNotImplementedExceptionMessage, effectiveStyle));
		}
		LineJoin lineJoin2 = lineJoin;
		using ID2D1TransformedGeometry styleGeometry = devices.D2D.Factory.CreateTransformedGeometry(geometry, styleMatrix);
		using ID2D1StrokeStyle strokeStyle = devices.D2D.Factory.CreateStrokeStyle(new StrokeStyleProperties
		{
			LineJoin = lineJoin2,
			MiterLimit = 2f
		});
		devices.DeviceContext.DrawGeometry(styleGeometry, GetSolidColorBrush(color), borderWidth, strokeStyle);
	}
}
