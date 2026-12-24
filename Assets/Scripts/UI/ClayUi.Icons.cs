using UnityEngine;
using Object = UnityEngine.Object;

namespace CastleArchitect.UI
{
    /// <summary>
    /// Any icon a widget can carry (story 058): a stamp, an authored picture, or a letter stamp in a tint (the fallback
    /// before a unit or reward icon exists, spec "Component Inventory").
    /// </summary>
    public readonly struct ClayGlyph
    {
        private enum Kind { None, Stamp, Picture, Letter }

        private readonly Kind _kind;
        private readonly ClayIcon _icon;
        private readonly Color _color;
        private readonly Texture _texture;
        private readonly char _letter;

        private ClayGlyph(Kind kind, ClayIcon icon, Color color, Texture texture, char letter)
        {
            _kind = kind;
            _icon = icon;
            _color = color;
            _texture = texture;
            _letter = letter;
        }

        /// <summary>A stamp icon filled with <paramref name="fill"/>.</summary>
        public static ClayGlyph Stamp(ClayIcon icon, Color fill) => new ClayGlyph(Kind.Stamp, icon, fill, null, '\0');

        /// <summary>An authored icon texture (art bible 8.1).</summary>
        public static ClayGlyph Picture(Texture texture) => new ClayGlyph(Kind.Picture, default, Color.white, texture, '\0');

        /// <summary>A letter stamp: a circle in <paramref name="tint"/> with <paramref name="letter"/> in Kiln Ink or Chalk.</summary>
        public static ClayGlyph Letter(char letter, Color tint) => new ClayGlyph(Kind.Letter, default, tint, null, letter);

        /// <summary>True when there is nothing to draw.</summary>
        public bool IsNone => _kind == Kind.None;

        /// <summary>Draw it into <paramref name="rect"/>.</summary>
        public void Draw(ClayUi ui, Rect rect)
        {
            switch (_kind)
            {
                case Kind.Stamp: ui.Icon(rect, _icon, _color); break;
                case Kind.Picture: ui.Icon(rect, _texture); break;
                case Kind.Letter: ui.LetterStamp(rect, _letter, _color); break;
            }
        }
    }

    public sealed partial class ClayUi
    {
        private Texture2D _wedgeDown;
        private Texture2D _wedgeRight;

        /// <summary>An authored icon (a PNG from data), fitted inside <paramref name="rect"/> without stretching.</summary>
        public void Icon(Rect rect, Texture texture)
        {
            if (Event.current.type != EventType.Repaint || texture == null) return;
            GUI.DrawTexture(rect, texture, ScaleMode.ScaleToFit, true);
        }

        /// <summary>
        /// A letter stamp: a circle filled with <paramref name="tint"/>, Kiln Ink rim, and <paramref name="letter"/> in
        /// Kiln Ink or Chalk, whichever has the higher contrast on the tint (<see cref="LetterInk"/>).
        /// </summary>
        public void LetterStamp(Rect rect, char letter, Color tint)
        {
            Icon(rect, ClayIcon.Info, tint);
            ClayText kind = rect.height >= S(Tuning.LetterTitleMinSize) ? ClayText.Title : ClayText.Strong;
            Label(rect, letter.ToString(), kind, LetterInk(tint), TextAnchor.MiddleCenter);
        }

        /// <summary>Draw any glyph into <paramref name="rect"/>.</summary>
        public void Glyph(Rect rect, ClayGlyph glyph) => glyph.Draw(this, rect);

        // A wedge pointing toward `side` (the callout pointer, the stepper arrows), tinted by `color`.
        private void Wedge(Rect rect, ClaySide side, Color color)
        {
            if (Event.current.type != EventType.Repaint) return;
            Color previous = GUI.color;
            GUI.color = color;
            switch (side)
            {
                case ClaySide.Bottom: GUI.DrawTexture(rect, _wedgeDown, ScaleMode.StretchToFill, true); break;
                case ClaySide.Top: GUI.DrawTextureWithTexCoords(rect, _wedgeDown, new Rect(0f, 1f, 1f, -1f), true); break;
                case ClaySide.Right: GUI.DrawTexture(rect, _wedgeRight, ScaleMode.StretchToFill, true); break;
                default: GUI.DrawTextureWithTexCoords(rect, _wedgeRight, new Rect(1f, 0f, -1f, 1f), true); break;
            }
            GUI.color = previous;
        }

        private void BakeWedges()
        {
            float h = Tuning.WedgeTextureSize * 0.5f;
            float r = h - 2f;
            _wedgeDown = BakeShape(p => Triangle(p, new Vector2(-r, r * 0.6f), new Vector2(r, r * 0.6f), new Vector2(0f, -r * 0.8f)));
            _wedgeRight = BakeShape(p => Triangle(p, new Vector2(-r * 0.6f, r), new Vector2(-r * 0.6f, -r), new Vector2(r * 0.8f, 0f)));
        }

        private void DisposeWedges()
        {
            Object.Destroy(_wedgeDown);
            Object.Destroy(_wedgeRight);
        }

        private static Texture2D BakeShape(System.Func<Vector2, float> distance)
        {
            int size = Tuning.WedgeTextureSize;
            var texture = NewTexture(size);
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    var p = new Vector2(x + 0.5f - size * 0.5f, y + 0.5f - size * 0.5f);
                    pixels[y * size + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(0.5f - distance(p)));
                }
            texture.SetPixels(pixels);
            texture.Apply();
            return texture;
        }

        // The stamps story 058 adds, in icon texture pixels (64 square, +y up).
        private static float ExtraIconDistance(ClayIcon icon, Vector2 p)
        {
            switch (icon)
            {
                case ClayIcon.Coin:
                    return p.magnitude - 27f;
                case ClayIcon.Boss:
                    // A heavy wedge: a broad downward point under a thick bar.
                    return Mathf.Min(
                        Triangle(p, new Vector2(-24f, 10f), new Vector2(24f, 10f), new Vector2(0f, -25f)) - 4f,
                        RoundBox(p, new Vector2(0f, 17f), new Vector2(28f, 9f), 4f));
                default: // Challenge: a five-point star.
                    return Star(p, 27f, 0.5f) - 2f;
            }
        }

        // The fill layer of the coin leaves an engraved ink ring inside the rim; every other stamp fills solid.
        private static float IconFillMask(ClayIcon icon, Vector2 p)
        {
            if (icon != ClayIcon.Coin) return 1f;
            float ring = Mathf.Abs(p.magnitude - Tuning.CoinRingRadius) - Tuning.CoinRingHalfWidth;
            return Mathf.Clamp01(ring + 0.5f);
        }

        // Signed distance to a five-point star of outer radius r, inner/outer ratio rf, point up (Inigo Quilez's sdStar5).
        private static float Star(Vector2 p, float r, float rf)
        {
            var k1 = new Vector2(0.809016994375f, -0.587785252292f);
            var k2 = new Vector2(-k1.x, k1.y);
            p.x = Mathf.Abs(p.x);
            p -= 2f * Mathf.Max(Vector2.Dot(k1, p), 0f) * k1;
            p -= 2f * Mathf.Max(Vector2.Dot(k2, p), 0f) * k2;
            p.x = Mathf.Abs(p.x);
            p.y -= r;
            Vector2 ba = rf * new Vector2(-k1.y, k1.x) - new Vector2(0f, 1f);
            float h = Mathf.Clamp(Vector2.Dot(p, ba) / Vector2.Dot(ba, ba), 0f, r);
            return (p - ba * h).magnitude * Mathf.Sign(p.y * ba.x - p.x * ba.y);
        }
    }
}
