using System;
using System.Linq;
using Vortice.DirectWrite;
using YukkuriMovieMaker.Plugin;
using YukkuriMovieMaker.Project.Items;
using YukkuriMovieMaker.Settings;

namespace TextShape.Text;

internal readonly struct TextFormatDescription(string fontName, bool isBold, bool isItalic, double fontSize, BasePoint basePoint)
{
	public string FontName { get; } = fontName;

	public bool IsBold { get; } = isBold;

	public bool IsItalic { get; } = isItalic;

	public double FontSize { get; } = fontSize;

	public BasePoint BasePoint { get; } = basePoint;

	public bool IsVertical => BasePoint >= BasePoint.VTopRight;

	public IDWriteTextFormat CreateTextFormat(IDWriteFactory factory)
	{
		string fontName = FontName;
		Font font = (from f in SettingsBase<FontSettings>.Default.SystemFonts.Concat(SettingsBase<FontSettings>.Default.CustomFonts)
			where f.FontName == fontName
			select f).DefaultIfEmpty(new Font()).FirstOrDefault();
		IDWriteTextFormat textFormat = factory.CreateTextFormat(font.CanonicalFontName ?? string.Empty, null, (Vortice.DirectWrite.FontWeight)((IsBold && font.CanonicalFontWeight < YukkuriMovieMaker.Settings.FontWeight.Bold) ? YukkuriMovieMaker.Settings.FontWeight.Bold : font.CanonicalFontWeight), (Vortice.DirectWrite.FontStyle)(IsItalic ? YukkuriMovieMaker.Settings.FontStyle.Italic : font.CanonicalFontStyle), (Vortice.DirectWrite.FontStretch)font.CanonicalFontStretch, (float)Math.Max(1.0, FontSize));
		textFormat.WordWrapping = WordWrapping.NoWrap;
		BasePoint basePoint = BasePoint;
		if ((uint)basePoint <= 8u)
		{
			textFormat.ReadingDirection = ReadingDirection.LeftToRight;
			textFormat.FlowDirection = FlowDirection.TopToBottom;
		}
		else
		{
			textFormat.ReadingDirection = ReadingDirection.TopToBottom;
			textFormat.FlowDirection = FlowDirection.RightToLeft;
		}
		switch (BasePoint)
		{
		case BasePoint.LeftTop:
		case BasePoint.LeftCenter:
		case BasePoint.LeftBottom:
		case BasePoint.VTopRight:
		case BasePoint.VTopCenter:
		case BasePoint.VTopLeft:
			textFormat.TextAlignment = TextAlignment.Leading;
			break;
		case BasePoint.CenterTop:
		case BasePoint.CenterCenter:
		case BasePoint.CenterBottom:
		case BasePoint.VCenterRight:
		case BasePoint.VCenterCenter:
		case BasePoint.VCenterLeft:
			textFormat.TextAlignment = TextAlignment.Center;
			break;
		case BasePoint.RightTop:
		case BasePoint.RightCenter:
		case BasePoint.RightBottom:
		case BasePoint.VBottomRight:
		case BasePoint.VBottomCenter:
		case BasePoint.VBottomLeft:
			textFormat.TextAlignment = TextAlignment.Trailing;
			break;
		}
		switch (BasePoint)
		{
		case BasePoint.LeftTop:
		case BasePoint.CenterTop:
		case BasePoint.RightTop:
		case BasePoint.VTopRight:
		case BasePoint.VCenterRight:
		case BasePoint.VBottomRight:
			textFormat.ParagraphAlignment = ParagraphAlignment.Near;
			break;
		case BasePoint.LeftCenter:
		case BasePoint.CenterCenter:
		case BasePoint.RightCenter:
		case BasePoint.VTopCenter:
		case BasePoint.VCenterCenter:
		case BasePoint.VBottomCenter:
			textFormat.ParagraphAlignment = ParagraphAlignment.Center;
			break;
		case BasePoint.LeftBottom:
		case BasePoint.CenterBottom:
		case BasePoint.RightBottom:
		case BasePoint.VTopLeft:
		case BasePoint.VCenterLeft:
		case BasePoint.VBottomLeft:
			textFormat.ParagraphAlignment = ParagraphAlignment.Far;
			break;
		}
		return textFormat;
	}
}
