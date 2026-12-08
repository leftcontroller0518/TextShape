using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using SharpGen.Runtime;
using Vortice.DCommon;
using Vortice.Direct2D1;
using Vortice.DirectWrite;
using Vortice.Mathematics;
using YukkuriMovieMaker.Commons;
using YukkuriMovieMaker.Project.Items;

namespace TextShape.Text;

internal class RubyTextRenderer : CallbackBase, IDWriteTextRenderer, IDWritePixelSnapping, IUnknown, ICallbackable, IDWriteTextRenderer1
{
	private readonly IGraphicsDevicesAndContext devices;

	public Color4 ForegroundColor { get; set; }

	public Color4 StyleColor { get; set; }

	public Style Style { get; set; }

	public bool IsVertical { get; set; }

	public IReadOnlyList<(int start, int length, Color4 color)>? PerCharDecorations { get; set; }

	public float LastBaselineOriginX { get; private set; }

	public float LastBaselineOriginY { get; private set; }

	public float LastGlyphAdvance { get; private set; }

	public float LastStrikethroughOffset { get; private set; }

	public bool LastIsVerticalUpright { get; private set; }

	public RubyTextRenderer(IGraphicsDevicesAndContext devices)
	{
		this.devices = devices;
	}

	public RawBool IsPixelSnappingDisabled(nint clientDrawingContext)
	{
		return false;
	}

	public Matrix3x2 GetCurrentTransform(nint clientDrawingContext)
	{
		return devices.DeviceContext.Transform;
	}

	public float GetPixelsPerDip(nint clientDrawingContext)
	{
		return 1f;
	}

	public void DrawUnderline(nint clientDrawingContext, float baselineOriginX, float baselineOriginY, ref Underline underline, IUnknown clientDrawingEffect)
	{
	}

	public void DrawStrikethrough(nint clientDrawingContext, float baselineOriginX, float baselineOriginY, ref Strikethrough strikethrough, IUnknown clientDrawingEffect)
	{
	}

	public void DrawInlineObject(nint clientDrawingContext, float originX, float originY, IDWriteInlineObject inlineObject, RawBool isSideways, RawBool isRightToLeft, IUnknown clientDrawingEffect)
	{
	}

	public void DrawUnderline(nint clientDrawingContext, float baselineOriginX, float baselineOriginY, GlyphOrientationAngle orientationAngle, ref Underline underline, IUnknown clientDrawingEffect)
	{
	}

	public void DrawStrikethrough(nint clientDrawingContext, float baselineOriginX, float baselineOriginY, GlyphOrientationAngle orientationAngle, ref Strikethrough strikethrough, IUnknown clientDrawingEffect)
	{
	}

	public void DrawInlineObject(nint clientDrawingContext, float originX, float originY, GlyphOrientationAngle orientationAngle, IDWriteInlineObject inlineObject, RawBool isSideways, RawBool isRightToLeft, IUnknown clientDrawingEffect)
	{
	}

	public void DrawGlyphRun(nint clientDrawingContext, float baselineOriginX, float baselineOriginY, GlyphOrientationAngle orientationAngle, MeasuringMode measuringMode, GlyphRun glyphRun, GlyphRunDescription glyphRunDescription, IUnknown clientDrawingEffect)
	{
		try
		{
			RecordGlyphMetrics(baselineOriginX, baselineOriginY, orientationAngle, glyphRun);
			float orientRad = (IsVertical ? ((float)Math.PI / 2f) : 0f);
			DrawGlyphRunCore(baselineOriginX, baselineOriginY, orientRad, measuringMode, glyphRun, glyphRunDescription, clientDrawingEffect);
		}
		finally
		{
			CustomTextRendererBase.DisposeGlyphRunCallbackResources(glyphRun, clientDrawingEffect);
		}
	}

	public void DrawGlyphRun(nint clientDrawingContext, float baselineOriginX, float baselineOriginY, MeasuringMode measuringMode, GlyphRun glyphRun, GlyphRunDescription glyphRunDescription, IUnknown clientDrawingEffect)
	{
		try
		{
			RecordGlyphMetrics(baselineOriginX, baselineOriginY, GlyphOrientationAngle.Degrees0, glyphRun);
			DrawGlyphRunCore(baselineOriginX, baselineOriginY, 0f, measuringMode, glyphRun, glyphRunDescription, clientDrawingEffect);
		}
		finally
		{
			CustomTextRendererBase.DisposeGlyphRunCallbackResources(glyphRun, clientDrawingEffect);
		}
	}

	private void RecordGlyphMetrics(float baselineOriginX, float baselineOriginY, GlyphOrientationAngle orientationAngle, GlyphRun glyphRun)
	{
		LastBaselineOriginX = baselineOriginX;
		LastBaselineOriginY = baselineOriginY;
		LastGlyphAdvance = ((glyphRun.Advances.Length != 0) ? glyphRun.Advances.Sum() : 0f);
		FontMetrics metrics = glyphRun.FontFace.Metrics;
		LastStrikethroughOffset = glyphRun.FontEmSize * (float)metrics.StrikethroughPosition / (float)(int)metrics.DesignUnitsPerEm;
		LastIsVerticalUpright = orientationAngle == GlyphOrientationAngle.Degrees0;
	}

	private void DrawGlyphRunCore(float baselineOriginX, float baselineOriginY, float orientRad, MeasuringMode measuringMode, GlyphRun glyphRun, GlyphRunDescription glyphRunDescription, IUnknown clientDrawingEffect)
	{
		Matrix3x2 parentTransform = devices.DeviceContext.Transform;
		Matrix3x2 orientMatrix = ((orientRad != 0f) ? Matrix3x2.CreateRotation(orientRad) : Matrix3x2.Identity);
		Matrix3x2 glyphTranslation = Matrix3x2.CreateTranslation(baselineOriginX, baselineOriginY);
		Matrix3x2 transform = orientMatrix * glyphTranslation * parentTransform;
		Color4 fgColor = ForegroundColor;
		Color4 styleColor = StyleColor;
		if (clientDrawingEffect is ComObject comObject)
		{
			using ID2D1SolidColorBrush brush = comObject.QueryInterface<ID2D1SolidColorBrush>();
			if ((object)brush != null)
			{
				fgColor = brush.Color;
			}
		}
		int textPos = glyphRunDescription.TextPosition;
		if (PerCharDecorations != null)
		{
			foreach (var (start, length, color) in PerCharDecorations)
			{
				if (textPos >= start && textPos < start + length)
				{
					styleColor = color;
					break;
				}
			}
		}
		if (Style != Style.Normal)
		{
			using ID2D1PathGeometry1 path = devices.D2D.Factory.CreatePathGeometry();
			using (ID2D1GeometrySink sink = path.Open())
			{
				glyphRun.FontFace.GetGlyphRunOutline(glyphRun.FontEmSize, glyphRun.Indices, glyphRun.Advances, glyphRun.Offsets, glyphRun.IsSideways, glyphRun.BidiLevel % 2 > 0, sink);
				sink.Close();
			}
			Style style = Style;
			if ((uint)(style - 3) <= 3u)
			{
				style = Style;
				bool flag = (uint)(style - 3) <= 1u;
				LineJoin lineJoin = (flag ? LineJoin.Round : LineJoin.MiterOrBevel);
				float fontEmSize = glyphRun.FontEmSize;
				style = Style;
				flag = ((style == Style.Border || style == Style.SharpBorder) ? true : false);
				float borderWidth = fontEmSize / (float)(flag ? 7 : 14);
				using ID2D1TransformedGeometry styleGeometry = devices.D2D.Factory.CreateTransformedGeometry(path, transform);
				using ID2D1StrokeStyle strokeStyle = devices.D2D.Factory.CreateStrokeStyle(new StrokeStyleProperties
				{
					LineJoin = lineJoin,
					MiterLimit = 2f
				});
				using ID2D1SolidColorBrush brush2 = devices.DeviceContext.CreateSolidColorBrush(styleColor);
				devices.DeviceContext.Transform = Matrix3x2.Identity;
				devices.DeviceContext.DrawGeometry(styleGeometry, brush2, borderWidth, strokeStyle);
			}
			else
			{
				style = Style;
				if ((uint)(style - 1) <= 1u)
				{
					float opacity = ((Style == Style.Shadow) ? 1f : 0.5f);
					float num = glyphRun.FontEmSize / 24f;
					Vector2 shadowOffsetVec = Vector2.Transform(new Vector2(num, num), orientMatrix);
					Matrix3x2 shadowTranslation = Matrix3x2.CreateTranslation(baselineOriginX + shadowOffsetVec.X, baselineOriginY + shadowOffsetVec.Y);
					Matrix3x2 shadowTransform = orientMatrix * shadowTranslation * parentTransform;
					using ID2D1TransformedGeometry shadowGeometry = devices.D2D.Factory.CreateTransformedGeometry(path, shadowTransform);
					using ID2D1SolidColorBrush brush3 = devices.DeviceContext.CreateSolidColorBrush(new Color4(styleColor.R, styleColor.G, styleColor.B, styleColor.A * opacity));
					devices.DeviceContext.Transform = Matrix3x2.Identity;
					devices.DeviceContext.FillGeometry(shadowGeometry, brush3, null);
				}
			}
		}
		devices.DeviceContext.Transform = transform;
		using ID2D1SolidColorBrush brush4 = devices.DeviceContext.CreateSolidColorBrush(fgColor);
		devices.DeviceContext.DrawGlyphRun(default, glyphRun, brush4, measuringMode);
		devices.DeviceContext.Transform = parentTransform;
	}
}
