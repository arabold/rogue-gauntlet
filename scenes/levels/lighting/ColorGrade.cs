using System.Threading.Tasks;
using Godot;

/// <summary>
/// A realm's color grade: the mood laid over its finished picture, as a film's is. The light decides what is bright, the
/// grade decides what dark, middling and bright look like: each takes a tint that keeps its brightness, so a realm can
/// have cold shadows under warm flames, which no light can give it. Black stays black, and saturated colors (spells,
/// warnings, blood, loot) keep most of their own hue, so they read alike in every realm. Interface drawn over the world
/// is untouched. <see cref="WorldLighting"/> applies it through <see cref="Texture"/>, one texture read per pixel
/// however elaborate the grade; edits while the game runs show at once.
/// </summary>
[Tool] // Exported by the tool Realm script: a tool script's exports must be tool types in the editor.
[GlobalClass]
public partial class ColorGrade : ObservableResource
{
	/// <summary>
	/// Entries per axis of the lookup table. Godot samples it without the usual half-entry correction, so everything
	/// darker than half an entry reads the first one; at 64 that is two of 255 steps, below what shows.
	/// </summary>
	private const int TableSize = 64;

	/// <summary>How much of the grade shows, from none (0) to all of it (1).</summary>
	[Export(PropertyHint.Range, "0,1,0.05")] public float Strength { get; set => SetValue(ref field, value); } = 1f;

	[ExportGroup("Tint")]
	/// <summary>The hue dark areas lean to; its brightness does not matter, and grey leaves them alone.</summary>
	[Export(PropertyHint.ColorNoAlpha)] public Color Shadows { get; set => SetValue(ref field, value); } = Colors.White;
	/// <summary>The hue middling areas lean to, most of what the hero's light reaches.</summary>
	[Export(PropertyHint.ColorNoAlpha)] public Color Midtones { get; set => SetValue(ref field, value); } = Colors.White;
	/// <summary>The hue bright areas lean to: flames, glints and brightly lit stone.</summary>
	[Export(PropertyHint.ColorNoAlpha)] public Color Highlights { get; set => SetValue(ref field, value); } = Colors.White;

	[ExportGroup("Tone")]
	/// <summary>Brightens (above 1) or darkens the middle of the range; black and white stay.</summary>
	[Export(PropertyHint.Range, "0.5,1.5,0.01")] public float Gamma { get; set => SetValue(ref field, value); } = 1f;
	/// <summary>Spreads brightness away from <see cref="ContrastPivot"/> (above 1) or gathers it there.</summary>
	[Export(PropertyHint.Range, "0.5,1.5,0.01")] public float Contrast { get; set => SetValue(ref field, value); } = 1f;
	/// <summary>The brightness contrast leaves alone; the dungeon's lit stone lies around a quarter.</summary>
	[Export(PropertyHint.Range, "0.1,0.6,0.01")] public float ContrastPivot { get; set => SetValue(ref field, value); } = .25f;

	[ExportGroup("Color")]
	/// <summary>Strengthens (above 1) or drains the picture's own colors, before the tints.</summary>
	[Export(PropertyHint.Range, "0,2,0.01")] public float Saturation { get; set => SetValue(ref field, value); } = 1f;
	/// <summary>How much of the saturation change and the tints the most saturated colors are spared.</summary>
	[Export(PropertyHint.Range, "0,1,0.05")] public float VividProtection { get; set => SetValue(ref field, value); } = .7f;

	/// <summary>The grade as the lookup table an <see cref="Environment"/> takes, baked when first asked for.</summary>
	public Texture3D Texture
	{
		get
		{
			if (_texture == null)
			{
				_texture = new ImageTexture3D();
				_texture.Create(Image.Format.Rgb8, TableSize, TableSize, TableSize, false, Bake());
			}
			return _texture;
		}
	}

	/// <summary>The hue the grade lends a light: its midtone tint, as strong as the grade is, at the brightness of white.</summary>
	public Color Hue
	{
		get
		{
			Vector3 tint = Vector3.One.Lerp(Curve.Tint(Midtones), Strength);
			return new Color(tint.X, tint.Y, tint.Z);
		}
	}

	private ImageTexture3D _texture;

	/// <summary>Rebakes a table already in use before telling observers, so an edit shows in the running game.</summary>
	public override void SetValue<T>(ref T field, T value)
	{
		base.SetValue(ref field, value);
		_texture?.Update(Bake());
	}

	/// <summary>The graded form of a color as displayed (sRGB).</summary>
	public Color Apply(Color color) => new Curve(this).Apply(color);

	private Godot.Collections.Array<Image> Bake()
	{
		var curve = new Curve(this);
		var slices = new byte[TableSize][];
		Parallel.For(0, TableSize, blue =>
		{
			var slice = new byte[TableSize * TableSize * 3];
			int at = 0;
			for (int green = 0; green < TableSize; green++)
			for (int red = 0; red < TableSize; red++)
			{
				Color graded = curve.Apply(new Color(Input(red), Input(green), Input(blue)));
				slice[at++] = (byte)graded.R8;
				slice[at++] = (byte)graded.G8;
				slice[at++] = (byte)graded.B8;
			}
			slices[blue] = slice;
		});
		var images = new Godot.Collections.Array<Image>();
		foreach (byte[] slice in slices) images.Add(Image.CreateFromData(TableSize, TableSize, false, Image.Format.Rgb8, slice));
		return images;
	}

	/// <summary>The color value entry <paramref name="index"/> is read at; the outer entries stand for full black and white.</summary>
	private static float Input(int index) => index switch
	{
		0 => 0f,
		TableSize - 1 => 1f,
		_ => (index + .5f) / TableSize
	};

	/// <summary>The grade's settings as plain values, so baking never crosses into the engine per entry.</summary>
	private readonly struct Curve(ColorGrade grade)
	{
		private readonly float _strength = grade.Strength, _gamma = 1f / grade.Gamma, _contrast = grade.Contrast,
			_pivot = grade.ContrastPivot, _saturation = grade.Saturation, _protection = grade.VividProtection;
		private readonly Vector3 _shadows = Tint(grade.Shadows), _midtones = Tint(grade.Midtones), _highlights = Tint(grade.Highlights);

		public Color Apply(Color color)
		{
			var source = new Vector3(color.R, color.G, color.B);
			float peak = Mathf.Max(source.X, Mathf.Max(source.Y, source.Z));
			if (peak <= 0f) return color;
			float chroma = (peak - Mathf.Min(source.X, Mathf.Min(source.Y, source.Z))) / peak;
			// Saturation means little in the near dark, where a step or two of one channel is a vivid hue.
			float vivid = Mathf.SmoothStep(.5f, .95f, chroma) * Mathf.SmoothStep(.15f, .5f, peak);
			float lean = 1f - _protection * vivid;

			float luma = Luma(source);
			// A power curve around the pivot keeps black black, where a straight line would clip it.
			float toned = _pivot * Mathf.Pow(Mathf.Pow(luma, _gamma) / _pivot, _contrast);
			float gain = toned / Mathf.Max(luma, .0001f);

			Vector3 graded = new Vector3(luma, luma, luma).Lerp(source, Mathf.Lerp(1f, _saturation, lean));
			float shadow = 1f - Mathf.SmoothStep(0f, .35f, luma), highlight = Mathf.SmoothStep(.3f, .8f, luma);
			Vector3 tint = _shadows * shadow + _midtones * (1f - shadow) * (1f - highlight) + _highlights * (1f - shadow) * highlight;
			graded *= Vector3.One.Lerp(tint, lean) * gain;
			graded = source.Lerp(graded, _strength).Clamp(Vector3.Zero, Vector3.One);
			return new Color(graded.X, graded.Y, graded.Z, color.A);
		}

		/// <summary>A tint scaled so that it changes the hue of grey and not its brightness.</summary>
		public static Vector3 Tint(Color color)
		{
			var tint = new Vector3(color.R, color.G, color.B);
			float luma = Luma(tint);
			return luma > .001f ? tint / luma : Vector3.One;
		}

		private static float Luma(Vector3 color) => color.X * .2126f + color.Y * .7152f + color.Z * .0722f;
	}
}
