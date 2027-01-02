using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Networking;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        private static readonly string[] GalleryFolders =
            { "Reimagined/Portraits/Dialogue", "Portraits/Dialogue", "Portraits/Book", "Fanart" };
        private static readonly (string En, string Pt)[] GalleryTabs =
        {
            ("Redesigned Portraits", "Retratos redesenhados"), ("Portraits", "Retratos"),
            ("Monster book", "Livro dos monstros"), ("Fanart", "Fanart")
        };
        private string[][] _galleryFiles;
        private int _gallerySelection;
        private bool _galleryDownloading;
        private string _galleryDownloadStatus;

        private void DrawGalleryCollection(Rect area)
        {
            _galleryFiles ??= ReadGalleryFiles();
            // HUD buttons on plain rectangles (was GUILayout toolbar/rows: stretched, blurry text).
            const float rowHeight = 28f, gap = 6f;
            int tab = _galleryTab;
            float tabWidth = (area.width - gap * (GalleryTabs.Length - 1)) / GalleryTabs.Length;
            for (int i = 0; i < GalleryTabs.Length; i++)
                if (DrawInventoryFittedButton(new Rect(area.x + i * (tabWidth + gap), area.y, tabWidth, rowHeight), T(GalleryTabs[i].En, GalleryTabs[i].Pt), i == _galleryTab))
                    tab = i;
            float y = area.y + rowHeight + gap;
            if (tab != _galleryTab)
            {
                _galleryTab = tab;
                _gallerySelection = 0;
                _galleryDownloadStatus = null;
                PlayRetailSound(RetailSfx.Cursor);
            }

            var files = _galleryFiles[tab];
            if (files.Length == 0)
            {
                DrawInventoryText(new Rect(area.x, y, area.width, rowHeight), T("No images in this folder.", "Nenhuma imagem nesta pasta."), _bodyStyle);
                return;
            }

            _gallerySelection = Mathf.Clamp(_gallerySelection, 0, files.Length - 1);
            // Three digits on both sides, so the counter and the arrows never move between pages.
            string position = $"{_gallerySelection + 1:000}/{files.Length:000}";
            float counterWidth = Mathf.Ceil(CachedTextSize(_bodyStyle, "888/888").x) + 4f;
            var previous = new Rect(area.x, y, 40f, rowHeight);
            var counter = new Rect(previous.xMax + 8f, y, counterWidth, rowHeight);
            var next = new Rect(counter.xMax + 8f, y, 40f, rowHeight);
            bool goBack = HudFormButton(previous, string.Empty, confirmSound: false);
            DrawArrowIcon(previous, left: true);
            if (goBack)
            {
                _gallerySelection = (_gallerySelection + files.Length - 1) % files.Length;
                PlayRetailSound(RetailSfx.Cursor);
            }
            _galleryCounterStyle ??= new GUIStyle(_bodyStyle) { alignment = TextAnchor.MiddleCenter, wordWrap = false, padding = new RectOffset() };
            if (Event.current.type == EventType.Repaint)
            {
                DrawHudFill(counter, new Color(0.06f, 0.12f, 0.24f, 0.78f));
                DrawHudBorder(counter, new Color(0.38f, 0.78f, 1f, 0.65f), 1f);
            }
            DrawInventoryText(counter, position, _galleryCounterStyle);
            bool goForward = HudFormButton(next, string.Empty, confirmSound: false);
            DrawArrowIcon(next, left: false);
            if (goForward)
            {
                _gallerySelection = (_gallerySelection + 1) % files.Length;
                PlayRetailSound(RetailSfx.Cursor);
            }
            string path = files[_gallerySelection];
            const float downloadWidth = 120f;
            DrawInventoryText(new Rect(next.xMax + 10f, y, area.xMax - downloadWidth - 8f - next.xMax - 10f, rowHeight), Path.GetFileName(path), _bodyStyle);
            using (new GalleryButtonState(_galleryDownloading))
                if (HudFormButton(new Rect(area.xMax - downloadWidth, y, downloadWidth, rowHeight), _galleryDownloading ? T("Downloading", "Baixando") : T("Download", "Baixar"), confirmSound: true))
                    StartCoroutine(DownloadGalleryFile(path));
            y += rowHeight + gap;
            if (!string.IsNullOrEmpty(_galleryDownloadStatus))
            {
                DrawInventoryText(new Rect(area.x, y, area.width, 24f), _galleryDownloadStatus, _bodyStyle);
                y += 24f + gap;
            }
            var image = StreamImage(path, exactPath: true);
            if (image && Event.current.type == EventType.Repaint)
            {
                var imageBox = new Rect(area.x, y, area.width, Mathf.Max(1f, area.yMax - y));
                DrawHudFill(imageBox, new Color(0.03f, 0.05f, 0.11f, 0.45f));
                GUI.DrawTexture(new Rect(imageBox.x + 2f, imageBox.y + 2f, Mathf.Max(1f, imageBox.width - 4f), Mathf.Max(1f, imageBox.height - 4f)), image, ScaleMode.ScaleToFit);
                DrawHudBorder(imageBox, new Color(HudGold.r, HudGold.g, HudGold.b, 0.55f), 1f);
            }
        }

        private GUIStyle _galleryCounterStyle;

        // Keyboard / gamepad: up-down change the tab, left-right the picture, confirm downloads it.
        private void HandleGalleryInput(int step, bool confirm)
        {
            _galleryFiles ??= ReadGalleryFiles();
            if (step != 0)
            {
                _galleryTab = (_galleryTab + step + GalleryTabs.Length) % GalleryTabs.Length;
                _gallerySelection = 0;
                _galleryDownloadStatus = null;
                PlayRetailSound(RetailSfx.Cursor);
            }
            var files = _galleryFiles[_galleryTab];
            if (files.Length == 0) return;
            int side = (MenuDirectionPressed(4) ? 1 : 0) - (MenuDirectionPressed(3) ? 1 : 0);
            if (side != 0)
            {
                _gallerySelection = (Mathf.Clamp(_gallerySelection, 0, files.Length - 1) + side + files.Length) % files.Length;
                PlayRetailSound(RetailSfx.Cursor);
            }
            if (confirm && !_galleryDownloading)
            {
                PlayRetailSound(RetailSfx.Confirm);
                StartCoroutine(DownloadGalleryFile(files[Mathf.Clamp(_gallerySelection, 0, files.Length - 1)]));
            }
        }

        private static readonly char[] GalleryLineSeparators = { '\r', '\n' };

        private static string[][] ReadGalleryFiles()
        {
            var index = Resources.Load<TextAsset>("GalleryFiles");
            var indexed = (index ? index.text : string.Empty).Split(GalleryLineSeparators, StringSplitOptions.RemoveEmptyEntries);
            var result = new string[GalleryFolders.Length][];
            var buffer = new List<string>();
            for (int f = 0; f < GalleryFolders.Length; f++)
            {
                string folder = GalleryFolders[f];
                buffer.Clear();
                string directory = Path.Combine(Application.streamingAssetsPath, "Media", folder);
                if (Directory.Exists(directory))
                {
                    foreach (string path in Directory.EnumerateFiles(directory))
                    {
                        string ext = Path.GetExtension(path);
                        if (string.Equals(ext, ".png", StringComparison.OrdinalIgnoreCase) ||
                            string.Equals(ext, ".jpg", StringComparison.OrdinalIgnoreCase) ||
                            string.Equals(ext, ".jpeg", StringComparison.OrdinalIgnoreCase))
                            buffer.Add(folder + "/" + Path.GetFileName(path));
                    }
                    buffer.Sort(StringComparer.OrdinalIgnoreCase);
                }
                else
                {
                    string prefix = folder + "/";
                    for (int i = 0; i < indexed.Length; i++)
                        if (indexed[i].StartsWith(prefix, StringComparison.Ordinal))
                            buffer.Add(indexed[i]);
                }
                result[f] = buffer.ToArray();
            }
            return result;
        }

        private IEnumerator DownloadGalleryFile(string path)
        {
            _galleryDownloading = true;
            _galleryDownloadStatus = null;
            byte[] bytes = ReadBaseGamePngBytes(path);
            string failure = null;
            // The redesigned portraits are no longer shipped as PNG files (only 0-byte placeholders keep their
            // names in the index): the original PNG is rebuilt from the streamed DXT5 texture.
            string blobKey = path.StartsWith("Reimagined/Portraits/", StringComparison.Ordinal) &&
                             path.EndsWith(".png", StringComparison.Ordinal) ? "Media/" + path[..^4] : null;
            if (bytes == null && blobKey != null && StreamedTextures.Handles(blobKey))
            {
                Texture2D streamed = null;
                for (float waited = 0f; waited < 20f && !(streamed = StreamedTextures.Get(blobKey)); waited += 0.1f)
                    yield return new WaitForSecondsRealtime(0.1f);
                if (streamed) bytes = CompressedTextureToPng(streamed);
            }
            if (bytes == null)
            {
                string file;
                while (!TryResolvePlainImage(path, out file)) yield return null;
                using var request = UnityWebRequest.Get(StreamedMediaUrl(file));
                request.timeout = 30;
                yield return request.SendWebRequest();
                if (request.result == UnityWebRequest.Result.Success) bytes = request.downloadHandler.data;
                else failure = request.error;
            }
            try
            {
                if (bytes == null || bytes.Length == 0) throw new IOException(failure ?? "empty file");
                string name = Path.GetFileName(path);
#if UNITY_WEBGL && !UNITY_EDITOR
                AzureDownloadGallery(bytes, bytes.Length, name);
#else
                string folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
                Directory.CreateDirectory(folder);
                string output = Path.Combine(folder, name);
                for (int i = 1; File.Exists(output); i++)
                    output = Path.Combine(folder, $"{Path.GetFileNameWithoutExtension(name)} ({i}){Path.GetExtension(name)}");
                File.WriteAllBytes(output, bytes);
#endif
                _galleryDownloadStatus = T($"Downloaded {name}", $"Arquivo baixado: {name}");
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                Debug.LogWarning($"Gallery download failed: {ex.Message}", this);
                _galleryDownloadStatus = T("Download failed.", "Não foi possível baixar o arquivo.");
            }
            finally { _galleryDownloading = false; }
        }

        // Compressed textures cannot be read back directly: let the GPU decode them through a blit.
        private static byte[] CompressedTextureToPng(Texture2D source)
        {
            var target = RenderTexture.GetTemporary(source.width, source.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var previous = RenderTexture.active;
            try
            {
                Graphics.Blit(source, target);
                RenderTexture.active = target;
                var copy = new Texture2D(source.width, source.height, TextureFormat.RGBA32, false);
                copy.ReadPixels(new Rect(0f, 0f, source.width, source.height), 0, 0);
                copy.Apply(false);
                byte[] png = copy.EncodeToPNG();
                UnityEngine.Object.Destroy(copy);
                return png;
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(target);
            }
        }

#if UNITY_WEBGL && !UNITY_EDITOR
        [System.Runtime.InteropServices.DllImport("__Internal")]
        private static extern void AzureDownloadGallery(byte[] bytes, int length, string name);
#endif

        private readonly struct GalleryButtonState : IDisposable
        {
            private readonly bool _previous;
            public GalleryButtonState(bool busy)
            {
                _previous = GUI.enabled;
                GUI.enabled = _previous && !busy;
            }
            public void Dispose() => GUI.enabled = _previous;
        }
    }
}
