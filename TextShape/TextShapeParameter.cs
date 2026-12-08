using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Windows.Media;
using YukkuriMovieMaker.Commons;
using YukkuriMovieMaker.Controls;
using YukkuriMovieMaker.Exo;
using YukkuriMovieMaker.ItemEditor;
using YukkuriMovieMaker.Player.Video;
using YukkuriMovieMaker.Plugin.Shape;
using YukkuriMovieMaker.Project;
using YukkuriMovieMaker.Project.Items;
using YukkuriMovieMaker.Resources.Localization;

namespace TextShape;

internal class TextShapeParameter(SharedDataStore? sharedData) : ShapeParameterBase(sharedData)
{
	private class SharedData
	{
		private string Text { get; } = string.Empty;

		private ImmutableList<TextDecoration> Decorations { get; } = ImmutableList<TextDecoration>.Empty;

		private string Font { get; } = Texts.DefaultFont;

		private Animation FontSize { get; } = new Animation(34.0, 1.0, 100000.0);

		private Animation LineHeight2 { get; } = new Animation(100.0, 0.0, 100000.0);

		private Animation LetterSpacing2 { get; } = new Animation(0.0, -100000.0, 100000.0);

		private WordWrap WordWrap { get; } = WordWrap.NoWrap;

		private Animation MaxWidth { get; } = new Animation(1920.0, 0.0, 100000.0);

		private BasePoint BasePoint { get; }

		private Color FontColor { get; } = Colors.White;

		private Style Style { get; }

		private Color StyleColor { get; } = Colors.Black;

		private bool Bold { get; }

		private bool Italic { get; }

		private bool Underline { get; }

		private bool Strikethrough { get; }

		private bool IsTrimEndSpace { get; }

		private double DisplayInterval { get; }

		private TypewriterAnimationDirection DisplayDirection { get; }

		private double HideInterval { get; }

		private TypewriterAnimationDirection HideDirection { get; }

		public SharedData(TextShapeParameter param)
		{
			Text = param.Text;
			Decorations = param.Decorations;
			Font = param.Font;
			FontSize.CopyFrom(param.FontSize);
			LineHeight2.CopyFrom(param.LineHeight2);
			LetterSpacing2.CopyFrom(param.LetterSpacing2);
			WordWrap = param.WordWrap;
			MaxWidth.CopyFrom(param.MaxWidth);
			BasePoint = param.BasePoint;
			FontColor = param.FontColor;
			Style = param.Style;
			StyleColor = param.StyleColor;
			Bold = param.Bold;
			Italic = param.Italic;
			Underline = param.Underline;
			Strikethrough = param.Strikethrough;
			IsTrimEndSpace = param.IsTrimEndSpace;
			DisplayInterval = param.DisplayInterval;
			DisplayDirection = param.DisplayDirection;
			HideInterval = param.HideInterval;
			HideDirection = param.HideDirection;
		}

		public void CopyTo(TextShapeParameter param)
		{
			param.Text = Text;
			param.Decorations = Decorations;
			param.Font = Font;
			param.FontSize.CopyFrom(FontSize);
			param.LineHeight2.CopyFrom(LineHeight2);
			param.LetterSpacing2.CopyFrom(LetterSpacing2);
			param.WordWrap = WordWrap;
			param.MaxWidth.CopyFrom(MaxWidth);
			param.BasePoint = BasePoint;
			param.FontColor = FontColor;
			param.Style = Style;
			param.StyleColor = StyleColor;
			param.Bold = Bold;
			param.Italic = Italic;
			param.Underline = Underline;
			param.Strikethrough = Strikethrough;
			param.IsTrimEndSpace = IsTrimEndSpace;
			param.DisplayInterval = DisplayInterval;
			param.DisplayDirection = DisplayDirection;
			param.HideInterval = HideInterval;
			param.HideDirection = HideDirection;
		}
	}

	private string text = string.Empty;

	private ImmutableList<TextDecoration> decorations = ImmutableList<TextDecoration>.Empty;

	private string font = Texts.DefaultFont;

	private WordWrap wordWrap = WordWrap.NoWrap;

	private BasePoint basePoint;

	private Color fontColor = Colors.White;

	private Style style;

	private Color styleColor = Colors.Black;

	private bool bold;

	private bool italic;

	private bool underline;

	private bool strikethrough;

	private bool isTrimEndSpace;

	private double displayInterval;

	private TypewriterAnimationDirection displayDirection;

	private double hideInterval;

	private TypewriterAnimationDirection hideDirection;

	[Display(GroupName = "TextGroupName", Name = "TextItemTextName", Description = "TextItemTextDesc", Order = 200, ResourceType = typeof(Texts))]
	[RichTextEditor(DecorationPropertyName = nameof(Decorations), FontPropertyName = nameof(Font), ForegroundPropertyName = nameof(FontColor))]
	[DefaultFocus]
	public string Text
	{
		get => text;
		set => Set(ref text, value);
	}

	public ImmutableList<TextDecoration> Decorations
	{
		get => decorations;
		set => Set(ref decorations, value);
	}

	[Display(GroupName = "TextGroupName", Name = "TextItemFontName", Description = "TextItemFontDesc", Order = 200, ResourceType = typeof(Texts))]
	[FontComboBox]
	public string Font
	{
		get => font;
		set => Set(ref font, value);
	}

	[Display(GroupName = "TextGroupName", Name = "TextItemFontSizeName", Description = "TextItemFontSizeDesc", Order = 200, ResourceType = typeof(Texts))]
	[AnimationSlider("F1", "px", 1.0, 50.0)]
	public Animation FontSize { get; } = new Animation(34.0, 1.0, 100000.0);

	[Display(GroupName = "TextGroupName", Name = "TextItemLineHeight2Name", Description = "TextItemLineHeight2Desc", Order = 200, ResourceType = typeof(Texts))]
	[AnimationSlider("F1", "％", 0.0, 200.0)]
	public Animation LineHeight2 { get; } = new Animation(100.0, 0.0, 100000.0);

	[Display(GroupName = "TextGroupName", Name = "TextItemLetterSpacing2Name", Description = "TextItemLetterSpacing2Desc", Order = 200, ResourceType = typeof(Texts))]
	[AnimationSlider("F1", "px", -100.0, 100.0)]
	public Animation LetterSpacing2 { get; } = new Animation(0.0, -100000.0, 100000.0);

	[Display(GroupName = "TextGroupName", Name = "TextItemWordWrapName", Description = "TextItemWordWrapDesc", Order = 200, ResourceType = typeof(Texts))]
	[EnumComboBox]
	public WordWrap WordWrap
	{
		get => wordWrap;
		set => Set(ref wordWrap, value);
	}

	[Display(GroupName = "TextGroupName", Name = "TextItemMaxWidthName", Description = "TextItemMaxWidthDesc", Order = 200, ResourceType = typeof(Texts))]
	[AnimationSlider("F1", "px", 0.0, 2000.0)]
	public Animation MaxWidth { get; } = new Animation(1920.0, 0.0, 100000.0);

	[Display(GroupName = "TextGroupName", Name = "TextItemBasePointName", Description = "TextItemBasePointDesc", Order = 200, ResourceType = typeof(Texts))]
	[EnumComboBox]
	public BasePoint BasePoint
	{
		get => basePoint;
		set => Set(ref basePoint, value);
	}

	[Display(GroupName = "TextGroupName", Name = "TextItemFontColorName", Description = "TextItemFontColorDesc", Order = 200, ResourceType = typeof(Texts))]
	[ColorPicker]
	public Color FontColor
	{
		get => fontColor;
		set => Set(ref fontColor, value);
	}

	[Display(GroupName = "TextGroupName", Name = "TextItemStyleName", Description = "TextItemStyleDesc", Order = 200, ResourceType = typeof(Texts))]
	[EnumComboBox]
	public Style Style
	{
		get => style;
		set => Set(ref style, value);
	}

	[Display(GroupName = "TextGroupName", Name = "TextItemStyleColorName", Description = "TextItemStyleColorDesc", Order = 200, ResourceType = typeof(Texts))]
	[ColorPicker]
	public Color StyleColor
	{
		get => styleColor;
		set => Set(ref styleColor, value);
	}

	[Display(GroupName = "TextGroupName", Name = "TextItemBoldName", Description = "TextItemBoldDesc", Order = 200, ResourceType = typeof(Texts))]
	[ToggleSlider]
	public bool Bold
	{
		get => bold;
		set => Set(ref bold, value);
	}

	[Display(GroupName = "TextGroupName", Name = "TextItemItalicName", Description = "TextItemItalicDesc", Order = 200, ResourceType = typeof(Texts))]
	[ToggleSlider]
	public bool Italic
	{
		get => italic;
		set => Set(ref italic, value);
	}

	[Display(GroupName = "TextGroupName", Name = "TextItemUnderlineName", Description = "TextItemUnderlineDesc", Order = 200, ResourceType = typeof(Texts))]
	[ToggleSlider]
	public bool Underline
	{
		get => underline;
		set => Set(ref underline, value);
	}

	[Display(GroupName = "TextGroupName", Name = "TextItemStrikethroughName", Description = "TextItemStrikethroughDesc", Order = 200, ResourceType = typeof(Texts))]
	[ToggleSlider]
	public bool Strikethrough
	{
		get => strikethrough;
		set => Set(ref strikethrough, value);
	}

	[Display(GroupName = "TextGroupName", Name = "TextItemIsTrimEndSpaceName", Description = "TextItemIsTrimEndSpaceDesc", Order = 200, ResourceType = typeof(Texts))]
	[ToggleSlider]
	public bool IsTrimEndSpace
	{
		get => isTrimEndSpace;
		set => Set(ref isTrimEndSpace, value);
	}

	[Display(GroupName = "TextAnimationGroupName", Name = "TextItemDisplayIntervalName", Description = "TextItemDisplayIntervalDesc", Order = 200, ResourceType = typeof(Texts))]
	[TextBoxSlider("F1", "MilliSecUnit", 0.0, 100.0, ResourceType = typeof(Texts))]
	[Range(0.0, 100000.0)]
	[DefaultValue(0.0)]
	public double DisplayInterval
	{
		get => displayInterval;
		set => Set(ref displayInterval, value);
	}

	[Display(GroupName = "TextAnimationGroupName", Name = "DisplayDirectionName", Description = "DisplayDirectionDesc", Order = 200, ResourceType = typeof(Texts))]
	[EnumComboBox]
	public TypewriterAnimationDirection DisplayDirection
	{
		get => displayDirection;
		set => Set(ref displayDirection, value);
	}

	[Display(GroupName = "TextAnimationGroupName", Name = "HideIntervalName", Description = "HideIntervalDesc", Order = 200, ResourceType = typeof(Texts))]
	[TextBoxSlider("F1", "MilliSecUnit", 0.0, 100.0, ResourceType = typeof(Texts))]
	[Range(0.0, 100000.0)]
	[DefaultValue(0.0)]
	public double HideInterval
	{
		get => hideInterval;
		set => Set(ref hideInterval, value);
	}

	[Display(GroupName = "TextAnimationGroupName", Name = "HideDirectionName", Description = "HideDirectionDesc", Order = 200, ResourceType = typeof(Texts))]
	[EnumComboBox]
	public TypewriterAnimationDirection HideDirection
	{
		get => hideDirection;
		set => Set(ref hideDirection, value);
	}

	public TextShapeParameter()
		: this(null)
	{
	}

	public override IEnumerable<string> CreateMaskExoFilter(int keyFrameIndex, ExoOutputDescription desc, ShapeMaskExoOutputDescription shapeMaskDesc)
	{
		int fps = desc.VideoInfo.FPS;
		return
		[
			$"_name=マスク\r\n_disable={(shapeMaskDesc.IsEnabled ? 0 : 1)}\r\nX={shapeMaskDesc.X.ToExoString(keyFrameIndex, "F1", fps)}\r\nY={shapeMaskDesc.Y.ToExoString(keyFrameIndex, "F1", fps)}\r\n回転={shapeMaskDesc.Rotation.ToExoString(keyFrameIndex, "F2", fps)}\r\nサイズ=100\r\n縦横比=0\r\nぼかし={shapeMaskDesc.Blur.ToExoString(keyFrameIndex, "F0", fps)}\r\nマスクの反転={(shapeMaskDesc.IsInverted ? 1 : 0):F0}\r\n元のサイズに合わせる=0\r\ntype=0\r\nname=\r\nmode=0\r\n"
		];
	}

	public override IEnumerable<string> CreateShapeItemExoFilter(int keyFrameIndex, ExoOutputDescription desc)
	{
		return Array.Empty<string>();
	}

	public override IShapeSource CreateShapeSource(IGraphicsDevicesAndContext devices)
	{
		return new TextShapeSource(devices, this);
	}

	protected override IEnumerable<IAnimatable> GetAnimatables()
	{
		return [FontSize, LetterSpacing2, LineHeight2, MaxWidth];
	}

	protected override void LoadSharedData(SharedDataStore store)
	{
		store.Load<SharedData>()?.CopyTo(this);
	}

	protected override void SaveSharedData(SharedDataStore store)
	{
		store.Save(new SharedData(this));
	}
}
