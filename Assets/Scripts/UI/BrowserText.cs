using UnityEngine;
using UnityEngine.UI;
#if UNITY_WEBGL && !UNITY_EDITOR
using System;
using System.Runtime.InteropServices;
#endif

namespace Takkyuu
{
    // WebGL 実行時だけブラウザのフォントで描画する Text。日本語フォントアセットを同梱せずに済む
    public class BrowserText : Text
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        private const int MaxTextureSize = 2048;

        [DllImport("__Internal")]
        private static extern void TK_RenderText(string text, int width, int height, float fontPx, float minFontPx,
            int bold, int alignX, int alignY, float lineSpacing, IntPtr output);

        private Texture2D rendered;
        private byte[] pixels;
        private string renderedText;
        private int renderedFontSize;

        public override Texture mainTexture => rendered != null ? rendered : Texture2D.whiteTexture;

        protected override void UpdateGeometry()
        {
            RenderInBrowser();
            base.UpdateGeometry();
            if (rendered != null) canvasRenderer.SetTexture(rendered);
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (rendered == null || string.IsNullOrEmpty(text)) return;
            Rect r = rectTransform.rect;
            Color32 c = color;
            vh.AddVert(new Vector3(r.xMin, r.yMin), c, new Vector2(0f, 0f));
            vh.AddVert(new Vector3(r.xMin, r.yMax), c, new Vector2(0f, 1f));
            vh.AddVert(new Vector3(r.xMax, r.yMax), c, new Vector2(1f, 1f));
            vh.AddVert(new Vector3(r.xMax, r.yMin), c, new Vector2(1f, 0f));
            vh.AddTriangle(0, 1, 2);
            vh.AddTriangle(2, 3, 0);
        }

        protected override void OnDestroy()
        {
            if (rendered != null) Destroy(rendered);
            base.OnDestroy();
        }

        private void RenderInBrowser()
        {
            if (canvas == null || string.IsNullOrEmpty(text)) return;
            Rect r = rectTransform.rect;
            float scale = canvas.scaleFactor;
            int width = Mathf.Clamp(Mathf.CeilToInt(r.width * scale), 1, MaxTextureSize);
            int height = Mathf.Clamp(Mathf.CeilToInt(r.height * scale), 1, MaxTextureSize);
            bool sameSize = rendered != null && rendered.width == width && rendered.height == height;
            if (sameSize && renderedText == text && renderedFontSize == fontSize) return;

            if (!sameSize)
            {
                if (rendered != null) Destroy(rendered);
                rendered = new Texture2D(width, height, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                pixels = new byte[width * height * 4];
            }

            GCHandle handle = GCHandle.Alloc(pixels, GCHandleType.Pinned);
            try
            {
                TK_RenderText(text, width, height, fontSize * scale,
                    (resizeTextForBestFit ? resizeTextMinSize : fontSize) * scale,
                    fontStyle == FontStyle.Bold ? 1 : 0, (int)alignment % 3, (int)alignment / 3, lineSpacing,
                    handle.AddrOfPinnedObject());
            }
            finally
            {
                handle.Free();
            }
            rendered.LoadRawTextureData(pixels);
            rendered.Apply(false);
            renderedText = text;
            renderedFontSize = fontSize;
        }
#endif
    }
}
