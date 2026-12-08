using YukkuriMovieMaker.Plugin;
using YukkuriMovieMaker.Plugin.Shape;
using YukkuriMovieMaker.Project;

namespace TextShape;

public class TextShapePlugin : IShapePlugin, IPlugin
{
	public string Name => "文字図形";

	public bool IsExoShapeSupported => false;

	public bool IsExoMaskSupported => false;

	public IShapeParameter CreateShapeParameter(SharedDataStore? sharedData)
	{
		return new TextShapeParameter(sharedData);
	}
}
