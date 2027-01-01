using System;
using UnityEngine;

namespace RaizEFrasco.View
{
    static class Art
    {
        public const float Ppu = 16f;

        public static Color Rgb(int hex) =>
            new Color32((byte)(hex >> 16), (byte)(hex >> 8), (byte)hex, 255);

        public static Sprite Make(int w, int h, Color color, Func<float, float, bool> inside, float ppu = Ppu, float pivotY = 0.5f)
        {
            var light = Color.Lerp(color, Color.white, 0.3f);
            var dark = Color.Lerp(color, Color.black, 0.35f);
            var pixels = new Color[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float px = x + 0.5f, py = y + 0.5f;
                if (!inside(px, py)) pixels[y * w + x] = Color.clear;
                else if (y == h - 1 || !inside(px, py + 1f)) pixels[y * w + x] = light;
                else if (y == 0 || !inside(px, py - 1f)) pixels[y * w + x] = dark;
                else pixels[y * w + x] = color;
            }
            var texture = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            texture.SetPixels(pixels);
            texture.Apply();
            return Sprite.Create(texture, new Rect(0, 0, w, h), new Vector2(0.5f, pivotY), ppu, 0, SpriteMeshType.FullRect);
        }

        // pixels por unidade dos desenhos: o fundo (1196 x 672) cobre a tela inteira
        public const float ArtPpu = 67.2f;

        // shortcut: PNG guardado como .bytes para nao depender da importacao da Unity, trocar por sprites normais na arte final
        public static Sprite Load(string name, float pivotX = 0.5f, float pivotY = 0.5f)
        {
            // bilinear: a tela não é um múltiplo inteiro do desenho, e o Point deixaria pixels de larguras diferentes
            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            texture.LoadImage(Resources.Load<TextAsset>("Bancada/" + name).bytes);
            return Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(pivotX, pivotY), ArtPpu, 0, SpriteMeshType.FullRect);
        }

        static int Px(float units, float ppu) => Mathf.Max(1, Mathf.RoundToInt(units * ppu));

        static bool InEllipse(float x, float y, float cx, float cy, float rx, float ry)
        {
            float dx = (x - cx) / rx, dy = (y - cy) / ry;
            return dx * dx + dy * dy <= 1f;
        }

        public static Sprite Ellipse(float width, float height, Color color, float ppu = Ppu)
        {
            int w = Px(width, ppu), h = Px(height, ppu);
            return Make(w, h, color, (x, y) => InEllipse(x, y, w / 2f, h / 2f, w / 2f, h / 2f), ppu);
        }

        public static Sprite Ring(float width, float height, Color color, float ppu)
        {
            int w = Px(width, ppu), h = Px(height, ppu);
            return Make(w, h, color, (x, y) => InEllipse(x, y, w / 2f, h / 2f, w / 2f, h / 2f)
                && !InEllipse(x, y, w / 2f, h / 2f, w / 2f - 3f, h / 2f - 3f), ppu);
        }

        public static Sprite Box(float width, float height, Color color, int corner = 3)
        {
            int w = Px(width, Ppu), h = Px(height, Ppu);
            return Make(w, h, color, (x, y) =>
            {
                if (x < 0 || y < 0 || x > w || y > h) return false;
                float dx = Mathf.Max(corner - x, x - (w - corner), 0f);
                float dy = Mathf.Max(corner - y, y - (h - corner), 0f);
                return dx * dx + dy * dy <= corner * corner;
            });
        }

        public static Sprite Star()
        {
            string[] rows = { "....#....", "...###...", "...###...", "#########", ".#######.", "..#####..", "..#####..", ".###.###.", ".#.....#." };
            return Make(9, 9, Color.white, (x, y) => x > 0 && x < 9 && y > 0 && y < 9 && rows[8 - (int)y][(int)x] == '#', 32f);
        }
    }
}
