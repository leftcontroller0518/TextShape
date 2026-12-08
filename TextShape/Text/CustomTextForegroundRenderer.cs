using System.Drawing;
using System.Linq;
using System.Numerics;
using SharpGen.Runtime;
using Vortice;
using Vortice.DCommon;
using Vortice.Direct2D1;
using Vortice.DirectWrite;
using Vortice.Mathematics;
using YukkuriMovieMaker.Commons;

namespace TextShape.Text;

internal class CustomTextForegroundRenderer : CustomTextRendererBase
{
	public Color4 ForegroundColor { get; set; }

	public CustomTextForegroundRenderer(IGraphicsDevicesAndContext devices)
		: base(devices)
	{
	}

	protected override void DrawGlyphRun(float baselineOriginX, float baselineOriginY, GlyphRun glyphRun, ref Matrix3x2 styleMatrix, IUnknown drawingEffect)
	{
		base.DrawGlyphRun(baselineOriginX, baselineOriginY, glyphRun, ref styleMatrix, drawingEffect);
		MeasuringMode measuringMode = MeasuringMode.Natural;
		if (factory.TranslateColorGlyphRun(new Vector2(baselineOriginX, baselineOriginY), glyphRun, null, (GlyphImageFormats)255, measuringMode, styleMatrix, 0, out var enumerator).Success)
		{
			disposer.Collect(enumerator);
			while ((bool)enumerator.MoveNext())
			{
				ColorGlyphRun1 colorGlyphRun = enumerator.CurrentRun;
				PointF colorBaselineOrigin = new PointF(colorGlyphRun.BaselineOriginX, colorGlyphRun.BaselineOriginY);
				devices.DeviceContext.Transform = styleMatrix * Matrix3x2.CreateTranslation(colorBaselineOrigin.X, colorBaselineOrigin.Y);
				GlyphImageFormats bitmapFormat = colorGlyphRun.GlyphImageFormat & (GlyphImageFormats)0xF0;
				if (bitmapFormat != GlyphImageFormats.None)
				{
					devices.DeviceContext.DrawColorBitmapGlyphRun(bitmapFormat, default, colorGlyphRun.GlyphRun, measuringMode, ColorBitmapGlyphSnapOption.Default);
					continue;
				}
				if (colorGlyphRun.GlyphImageFormat.HasFlag(GlyphImageFormats.Svg))
				{
					devices.DeviceContext.DrawSvgGlyphRun(default, colorGlyphRun.GlyphRun, GetSolidColorBrush(ForegroundColor), null, 0, measuringMode);
					continue;
				}
				Color4 color = ((colorGlyphRun.PaletteIndex == ushort.MaxValue) ? ForegroundColor : colorGlyphRun.RunColor);
				ID2D1SolidColorBrush brush = GetSolidColorBrush(color);
				devices.DeviceContext.DrawGlyphRun(default, colorGlyphRun.GlyphRun, brush, measuringMode);
			}
		}
		else
		{
			bool needDispose = false;
			ID2D1SolidColorBrush brush2;
			if (drawingEffect is ComObject comObject)
			{
				brush2 = comObject.QueryInterface<ID2D1SolidColorBrush>();
				needDispose = true;
			}
			else
			{
				brush2 = GetSolidColorBrush(ForegroundColor);
			}
			devices.DeviceContext.Transform = styleMatrix * Matrix3x2.CreateTranslation(baselineOriginX, baselineOriginY);
			devices.DeviceContext.DrawGlyphRun(default, glyphRun, brush2, measuringMode);
			if (needDispose)
			{
				brush2?.Dispose();
			}
		}
		devices.DeviceContext.Transform = styleMatrix * Matrix3x2.CreateTranslation(baselineOriginX, baselineOriginY);
		if (!IsDevided && glyphRun.Offsets != null && glyphRun.Advances != null)
		{
			int horizontalDirection = ((glyphRun.BidiLevel != 1) ? 1 : (-1));
			float offsets = glyphRun.Offsets.Select((GlyphOffset x) => x.AdvanceOffset).Max();
			float advances = glyphRun.Advances.Sum() * (float)horizontalDirection;
			devices.DeviceContext.FillRectangle(new RawRectF(offsets, 0f, offsets + advances, 0f), GetSolidColorBrush(new Color4(0f, 0f, 0f, 0f)));
		}
		else if (IsDevided)
		{
			devices.DeviceContext.FillRectangle(new RawRectF(0f, 0f, 0f, 0f), GetSolidColorBrush(new Color4(0f, 0f, 0f, 0f)));
		}
		devices.DeviceContext.Transform = Matrix3x2.Identity;
	}

	protected override void DrawStrikethroughLine(float baseX, float baseY, float localX, float localY, float width, float thickness, float fontEmSize, ref Matrix3x2 styleMatrix, IUnknown drawingEffect, int textPosition = 0)
	{
		bool needDispose = false;
		ID2D1SolidColorBrush brush;
		if (drawingEffect is ComObject comObject)
		{
			brush = comObject.QueryInterface<ID2D1SolidColorBrush>();
			needDispose = true;
		}
		else
		{
			brush = GetSolidColorBrush(ForegroundColor);
		}
		devices.DeviceContext.Transform = styleMatrix * Matrix3x2.CreateTranslation(baseX, baseY);
		devices.DeviceContext.FillRectangle(new RawRectF(localX, localY, localX + width, localY + thickness), brush);
		devices.DeviceContext.Transform = Matrix3x2.Identity;
		if (needDispose)
		{
			brush?.Dispose();
		}
	}

	protected override void DrawUnderlineLine(float baseX, float baseY, float localX, float localY, float width, float thickness, float fontEmSize, ref Matrix3x2 styleMatrix, IUnknown drawingEffect, int textPosition = 0)
	{
		bool needDispose = false;
		ID2D1SolidColorBrush brush;
		if (drawingEffect is ComObject comObject)
		{
			brush = comObject.QueryInterface<ID2D1SolidColorBrush>();
			needDispose = true;
		}
		else
		{
			brush = GetSolidColorBrush(ForegroundColor);
		}
		devices.DeviceContext.Transform = styleMatrix * Matrix3x2.CreateTranslation(baseX, baseY);
		devices.DeviceContext.FillRectangle(new RawRectF(localX, localY, localX + width, localY + thickness), brush);
		devices.DeviceContext.Transform = Matrix3x2.Identity;
		if (needDispose)
		{
			brush?.Dispose();
		}
	}
}
