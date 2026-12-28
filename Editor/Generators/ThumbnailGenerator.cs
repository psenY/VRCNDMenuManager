using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using Custom.NDMenuManager.Editor.Core;
using Object = UnityEngine.Object;

namespace Custom.NDMenuManager.Editor.Generators
{
    /// <summary>
    /// Isolated 3D thumbnail renderer using PreviewRenderUtility.
    /// Guarantees zero ProjectSettings/TagManager.asset pollution and zero leaked GPU/scene objects
    /// (PreviewRenderUtility, RenderTexture, Texture2D, cloned GameObject).
    /// </summary>
    public static class ThumbnailGenerator
    {
        private const int DefaultResolution = 256;
        private const float CameraFov = 36.0f;

        /// <summary>
        /// Captures an isolated, studio-lit, auto-framed thumbnail Texture2D of <paramref name="target"/>.
        /// Caller owns the returned Texture2D and must destroy it with Object.DestroyImmediate when done.
        /// </summary>
        public static Texture2D CaptureGameObjectThumbnail(GameObject target, int resolution = DefaultResolution)
        {
            if (target == null) return null;
            resolution = Mathf.Clamp(resolution, 32, 1024);

            PreviewRenderUtility preview = null;
            GameObject clone = null;
            RenderTexture rt = null;
            Texture2D texture = null;
            RenderTexture prevActive = RenderTexture.active;
            bool succeeded = false;

            try
            {
                clone = Object.Instantiate(target);
                clone.hideFlags = HideFlags.HideAndDontSave;
                clone.name = "ND_Temp_ThumbnailClone";
                clone.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                clone.SetActive(true);

                var renderers = clone.GetComponentsInChildren<Renderer>(true);
                if (renderers.Length == 0) return null;

                Bounds bounds = new Bounds();
                bool hasBounds = false;
                foreach (var r in renderers)
                {
                    if (r == null) continue;
                    r.enabled = true;
                    if (r is ParticleSystemRenderer) continue;
                    if (!hasBounds)
                    {
                        bounds = r.bounds;
                        hasBounds = true;
                    }
                    else
                    {
                        bounds.Encapsulate(r.bounds);
                    }
                }

                if (!hasBounds || bounds.size.sqrMagnitude < 0.00001f)
                {
                    bounds = new Bounds(clone.transform.position, Vector3.one * 0.2f);
                }

                preview = new PreviewRenderUtility();
                preview.cameraFieldOfView = CameraFov;
                preview.camera.clearFlags = CameraClearFlags.SolidColor;
                preview.camera.backgroundColor = new Color(0f, 0f, 0f, 0f);
                preview.camera.nearClipPlane = 0.01f;
                preview.camera.farClipPlane = 100f;

                if (preview.lights != null && preview.lights.Length > 0 && preview.lights[0] != null)
                {
                    preview.lights[0].intensity = 1.4f;
                    preview.lights[0].color = Color.white;
                    preview.lights[0].transform.rotation = Quaternion.Euler(30f, 35f, 0f);
                }
                if (preview.lights != null && preview.lights.Length > 1 && preview.lights[1] != null)
                {
                    preview.lights[1].intensity = 0.7f;
                    preview.lights[1].color = new Color(0.85f, 0.92f, 1f);
                    preview.lights[1].transform.rotation = Quaternion.Euler(-20f, -140f, 0f);
                }

                preview.AddSingleGO(clone);

                Vector3 center = bounds.center;
                float maxDim = Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z);
                if (maxDim <= 0.001f) maxDim = 0.2f;

                float halfFovRad = CameraFov * 0.5f * Mathf.Deg2Rad;
                float distance = (maxDim * 0.65f) / Mathf.Tan(halfFovRad);
                distance = Mathf.Max(distance, maxDim * 0.5f + preview.camera.nearClipPlane + 0.05f);

                Vector3 viewDir = new Vector3(0.2f, 0.12f, 1f).normalized;
                preview.camera.transform.position = center + viewDir * distance;
                preview.camera.transform.LookAt(center);

                rt = RenderTexture.GetTemporary(resolution, resolution, 24, RenderTextureFormat.ARGB32);
                preview.camera.targetTexture = rt;
                preview.camera.Render();

                RenderTexture.active = rt;
                texture = new Texture2D(resolution, resolution, TextureFormat.ARGB32, false);
                texture.ReadPixels(new Rect(0, 0, resolution, resolution), 0, 0);
                texture.Apply();

                // Second pass: tighten framing around visible pixels
                Rect contentRect = CalculateVisiblePixelsRect(texture);
                if (contentRect.width > 0f && contentRect.height > 0f)
                {
                    Vector2 offset = contentRect.center - new Vector2(0.5f, 0.5f);
                    float contentMax = Mathf.Max(contentRect.width, contentRect.height);
                    const float targetFill = 0.82f;

                    if (contentMax < targetFill * 0.8f || Mathf.Abs(offset.x) > 0.08f || Mathf.Abs(offset.y) > 0.08f)
                    {
                        float visibleH = 2.0f * distance * Mathf.Tan(halfFovRad);
                        float visibleW = visibleH * preview.camera.aspect;
                        Vector3 moveOffset =
                            preview.camera.transform.right * (offset.x * visibleW) +
                            preview.camera.transform.up * (offset.y * visibleH);
                        preview.camera.transform.position += moveOffset;

                        float zoom = Mathf.Max(0.1f, contentMax / targetFill);
                        float newDist = Mathf.Max(0.05f, distance * zoom);
                        preview.camera.transform.position += preview.camera.transform.forward * (distance - newDist);
                        preview.camera.Render();

                        texture.ReadPixels(new Rect(0, 0, resolution, resolution), 0, 0);
                        texture.Apply();
                    }
                }

                succeeded = true;
                return texture;
            }
            catch (Exception ex)
            {
                Debug.LogError($"[ND ThumbnailGenerator] Failed to capture thumbnail for '{target.name}': {ex.Message}");
                return null;
            }
            finally
            {
                RenderTexture.active = prevActive;
                if (preview != null)
                {
                    if (preview.camera != null) preview.camera.targetTexture = null;
                    preview.Cleanup();
                }
                if (rt != null) RenderTexture.ReleaseTemporary(rt);
                if (clone != null) Object.DestroyImmediate(clone);
                if (!succeeded && texture != null) Object.DestroyImmediate(texture);
            }
        }

        /// <summary>
        /// Saves a thumbnail PNG under Assets/NDMenuManager/Thumbnails/&lt;avatarName&gt;/ and optionally
        /// destroys the temporary source Texture2D.
        /// </summary>
        public static Texture2D SaveThumbnailAsset(
            Texture2D texture,
            string avatarName,
            string itemName,
            bool destroySourceTexture = false)
        {
            if (texture == null) return null;

            try
            {
                string safeAvatar = MenuPersistence.SanitizeFileName(avatarName, "Avatar");
                string safeItem = MenuPersistence.SanitizeFileName(itemName, "Item");

                string baseRel = "Assets/NDMenuManager/Thumbnails";
                string avatarRel = $"{baseRel}/{safeAvatar}";
                string baseDisk = Path.GetFullPath(baseRel);
                string avatarDisk = Path.GetFullPath(avatarRel);

                // Defense-in-depth: ensure target directory stays inside base folder.
                if (!avatarDisk.StartsWith(baseDisk + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) &&
                    !string.Equals(avatarDisk, baseDisk, StringComparison.OrdinalIgnoreCase))
                {
                    Debug.LogError($"[ND ThumbnailGenerator] Rejected unsafe thumbnail path for avatar '{avatarName}'.");
                    return null;
                }

                if (!Directory.Exists(avatarDisk))
                    Directory.CreateDirectory(avatarDisk);

                string fileName = $"Icon_{safeItem}.png";
                string diskPath = Path.Combine(avatarDisk, fileName);
                string assetPath = $"{avatarRel}/{fileName}";

                byte[] pngData = texture.EncodeToPNG();
                File.WriteAllBytes(diskPath, pngData);
                AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);

                if (AssetImporter.GetAtPath(assetPath) is TextureImporter importer)
                {
                    importer.textureType = TextureImporterType.Default;
                    importer.alphaIsTransparency = true;
                    importer.mipmapEnabled = false;
                    importer.maxTextureSize = 256;
                    importer.isReadable = false;
                    importer.SaveAndReimport();
                }

                return AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
            }
            finally
            {
                if (destroySourceTexture)
                    Object.DestroyImmediate(texture);
            }
        }

        private static Rect CalculateVisiblePixelsRect(Texture2D tex)
        {
            int w = tex.width;
            int h = tex.height;
            Color32[] pixels = tex.GetPixels32();
            int minX = w, maxX = 0, minY = h, maxY = 0;
            bool found = false;

            for (int y = 0; y < h; y++)
            {
                int rowOffset = y * w;
                for (int x = 0; x < w; x++)
                {
                    if (pixels[rowOffset + x].a > 5)
                    {
                        if (x < minX) minX = x;
                        if (x > maxX) maxX = x;
                        if (y < minY) minY = y;
                        if (y > maxY) maxY = y;
                        found = true;
                    }
                }
            }

            if (!found) return Rect.zero;

            return new Rect(
                (float)minX / w,
                (float)minY / h,
                (float)(maxX - minX + 1) / w,
                (float)(maxY - minY + 1) / h);
        }
    }
}
