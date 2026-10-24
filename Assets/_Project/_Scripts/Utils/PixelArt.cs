using System;
using UnityEngine;

/// <summary>
/// Small white point-filtered sprites built in code (16 px per unit), tinted by whoever draws them: a single pixel
/// (bars), a 3 px dot (sparks) and a 24 px ring. Built once and shared.
/// </summary>
public static class PixelArt
{
    public const int PixelsPerUnit = 16;

    private static Sprite _pixel, _dot, _ring;

    public static Sprite Pixel => _pixel != null ? _pixel : _pixel = Make(1, (x, y, c) => true);
    public static Sprite Dot => _dot != null ? _dot : _dot = Make(3, (x, y, c) => true);
    public static Sprite Ring => _ring != null ? _ring : _ring = Make(24, (x, y, c) =>
    {
        float d = Vector2.Distance(new Vector2(x, y), new Vector2(c, c));
        return d <= c + 0.5f && d >= c - 1.5f;
    });

    /// <summary>Builds a size x size sprite; the predicate (x, y, centre) chooses the opaque pixels.</summary>
    public static Sprite Make(int size, Func<int, int, float, bool> opaque)
    {
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp,
        };
        float centre = (size - 1) / 2f;
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
                texture.SetPixel(x, y, opaque(x, y, centre) ? Color.white : Color.clear);
        texture.Apply();
        return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), PixelsPerUnit);
    }

    /// <summary>A child sprite renderer under a parent, at a sorting order.</summary>
    public static SpriteRenderer Part(Transform parent, string name, Sprite sprite, int order)
    {
        var part = new GameObject(name).AddComponent<SpriteRenderer>();
        part.transform.SetParent(parent, false);
        part.sprite = sprite;
        part.sortingOrder = order;
        return part;
    }

    /// <summary>
    /// Lays a left-anchored horizontal bar fill: width x height units at a local centre, filled to a 0..1 fraction.
    /// </summary>
    public static void Fill(SpriteRenderer fill, Vector2 centre, float width, float height, float fraction)
    {
        fill.transform.localScale = new Vector3(width * fraction, height, 1f) * PixelsPerUnit;
        fill.transform.localPosition = new Vector3(centre.x + (fraction - 1f) * width / 2f, centre.y, 0f);
    }
}
