using UnityEngine;

namespace GeologyReservoirEngineering.Visuals;

/// <summary>
/// Reads the pixels of a texture the game loaded and builds a new texture from pixels, for
/// <see cref="MachinePainter"/>.
///
/// The game's textures are uploaded to the graphics card and are not readable from code, so a
/// copy is drawn into a temporary render texture (<see cref="Graphics.Blit(Texture, RenderTexture)"/>)
/// and read back from it with <see cref="Texture2D.ReadPixels(Rect, int, int)"/>. The render
/// texture is sRGB, like the source, so the stored colour values come back unchanged whether the
/// game renders in linear or gamma space, and the new texture is sRGB too. Pixels are RGBA floats,
/// rows from the bottom up, as <c>Logic/MachinePaint</c> expects.
///
/// Uses only public Unity API; it must run on Unity's main thread.
/// </summary>
internal static class TexturePixels {

    public static float[] Read(Texture source, out int width, out int height) {
        width = source.width;
        height = source.height;
        RenderTexture target = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        RenderTexture previous = RenderTexture.active;
        var readable = new Texture2D(width, height, TextureFormat.RGBA32, mipChain: false, linear: false);
        try {
            Graphics.Blit(source, target);
            RenderTexture.active = target;
            readable.ReadPixels(new Rect(0, 0, width, height), 0, 0, recalculateMipMaps: false);
            return toFloats(readable.GetPixels());
        }
        finally {
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(target);
            Object.Destroy(readable);
        }
    }

    /// <summary>
    /// A new sRGB texture from <paramref name="rgba"/>, sampled like <paramref name="like"/>, with
    /// mipmaps for a model's texture and without them for a picture shown at its own size in the
    /// interface. It is made unreadable once uploaded, which frees its copy in main memory.
    /// </summary>
    public static Texture2D Write(float[] rgba, int width, int height, Texture like, string name, bool mipmaps = true) {
        var texture = new Texture2D(width, height, TextureFormat.RGBA32, mipChain: mipmaps, linear: false) {
            name = name,
            wrapMode = like.wrapMode,
            filterMode = like.filterMode,
            anisoLevel = like.anisoLevel,
        };
        texture.SetPixels(toColors(rgba));
        texture.Apply(updateMipmaps: mipmaps, makeNoLongerReadable: true);
        return texture;
    }

    private static float[] toFloats(Color[] colors) {
        var rgba = new float[colors.Length * 4];
        for (int i = 0; i < colors.Length; i++) {
            rgba[4 * i] = colors[i].r;
            rgba[4 * i + 1] = colors[i].g;
            rgba[4 * i + 2] = colors[i].b;
            rgba[4 * i + 3] = colors[i].a;
        }
        return rgba;
    }

    private static Color[] toColors(float[] rgba) {
        var colors = new Color[rgba.Length / 4];
        for (int i = 0; i < colors.Length; i++) {
            colors[i] = new Color(rgba[4 * i], rgba[4 * i + 1], rgba[4 * i + 2], rgba[4 * i + 3]);
        }
        return colors;
    }
}
