using System.IO;
using UnityEditor;
using UnityEditor.U2D.Sprites;
using UnityEngine;

namespace DiepMultiplayer.Editor
{
    /// <summary>
    /// Crops transparent margins and applies 9-slice borders to Assets/UI cyber sprites
    /// without changing GUIDs or sprite internal IDs.
    /// </summary>
    public static class CyberSpriteSlicer
    {
        private struct SpriteSpec
        {
            public string AssetPath;
            public Rect TargetRect;
            public Vector4 Border; // (Left, Bottom, Right, Top)
            public int MaxTextureSize;

            public SpriteSpec(string path, Rect rect, Vector4 border, int maxTexSize = 2048)
            {
                AssetPath = path;
                TargetRect = rect;
                Border = border;
                MaxTextureSize = maxTexSize;
            }
        }

        private static readonly SpriteSpec[] Specs =
        {
            new SpriteSpec(
                "Assets/UI/UI-cyber-panjang.png",
                new Rect(52f, 117f, 1730f, 598f),
                new Vector4(560f, 175f, 250f, 195f),
                2048
            ),
            new SpriteSpec(
                "Assets/UI/UI-cyber-kotak.png",
                new Rect(120f, 145f, 655f, 618f),
                new Vector4(220f, 140f, 220f, 200f),
                1024
            ),
            new SpriteSpec(
                "Assets/UI/UI-cyber- gede(ga make glowing.png",
                new Rect(394f, 411f, 3375f, 2028f),
                new Vector4(560f, 560f, 560f, 560f),
                4096
            ),
            new SpriteSpec(
                "Assets/UI/UI-cyber-play.png",
                new Rect(146f, 197f, 653f, 616f),
                Vector4.zero,
                1024
            ),
            new SpriteSpec(
                "Assets/UI/UI-cyber-setting.png",
                new Rect(122f, 118f, 651f, 618f),
                Vector4.zero,
                1024
            ),
            new SpriteSpec(
                "Assets/UI/UI-cyber-exit.png",
                new Rect(72f, 75f, 653f, 618f),
                Vector4.zero,
                1024
            ),
            new SpriteSpec(
                "Assets/UI/UI-cyber-restart.png",
                new Rect(88f, 82f, 653f, 616f),
                Vector4.zero,
                1024
            ),
            new SpriteSpec(
                "Assets/UI/logoNeon RIde.png",
                new Rect(84f, 134f, 1510f, 702f),
                Vector4.zero,
                2048
            )
        };

        [MenuItem("Tron Game/Utilities/Optimize Cyber UI 9-Slice Sprites", false, 50)]
        public static void OptimizeAll()
        {
            SpriteDataProviderFactories factory = new SpriteDataProviderFactories();
            factory.Init();

            bool changedAny = false;

            foreach (SpriteSpec spec in Specs)
            {
                if (!File.Exists(spec.AssetPath)) continue;

                TextureImporter importer = AssetImporter.GetAtPath(spec.AssetPath) as TextureImporter;
                if (importer == null) continue;

                importer.GetSourceTextureWidthAndHeight(out int srcW, out int srcH);
                if (srcW <= 0 || srcH <= 0) continue;

                Rect clampedRect = new Rect(
                    Mathf.Clamp(spec.TargetRect.x, 0f, srcW - 1f),
                    Mathf.Clamp(spec.TargetRect.y, 0f, srcH - 1f),
                    Mathf.Clamp(spec.TargetRect.width, 1f, srcW - spec.TargetRect.x),
                    Mathf.Clamp(spec.TargetRect.height, 1f, srcH - spec.TargetRect.y)
                );

                bool dirty = false;
                if (importer.textureType != TextureImporterType.Sprite)
                {
                    importer.textureType = TextureImporterType.Sprite;
                    dirty = true;
                }

                if (importer.maxTextureSize < spec.MaxTextureSize)
                {
                    importer.maxTextureSize = spec.MaxTextureSize;
                    dirty = true;
                }

                if (!Mathf.Approximately(importer.spritePixelsToUnits, 100f))
                {
                    importer.spritePixelsToUnits = 100f;
                    dirty = true;
                }

                if (importer.spriteImportMode == SpriteImportMode.Multiple)
                {
                    ISpriteEditorDataProvider dataProvider = factory.GetSpriteEditorDataProviderFromObject(importer);
                    if (dataProvider != null)
                    {
                        dataProvider.InitSpriteEditorDataProvider();
                        SpriteRect[] rects = dataProvider.GetSpriteRects();
                        if (rects != null && rects.Length > 0)
                        {
                            SpriteRect r = rects[0];
                            if (!RectApprox(r.rect, clampedRect) || !Vec4Approx(r.border, spec.Border) || r.alignment != SpriteAlignment.Center)
                            {
                                r.rect = clampedRect;
                                r.border = spec.Border;
                                r.alignment = SpriteAlignment.Center;
                                r.pivot = new Vector2(0.5f, 0.5f);
                                dataProvider.SetSpriteRects(rects);
                                dataProvider.Apply();
                                dirty = true;
                            }
                        }
                    }
                }
                else
                {
                    if (!Vec4Approx(importer.spriteBorder, spec.Border))
                    {
                        importer.spriteBorder = spec.Border;
                        dirty = true;
                    }
                }

                if (dirty)
                {
                    importer.SaveAndReimport();
                    changedAny = true;
                }
            }

            if (changedAny)
            {
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
                Debug.Log("[CyberSpriteSlicer] Sprite rect dan 9-slice border Assets/UI berhasil dioptimalkan.");
            }
        }

        private static bool RectApprox(Rect a, Rect b)
        {
            return Mathf.Abs(a.x - b.x) < 1f
                && Mathf.Abs(a.y - b.y) < 1f
                && Mathf.Abs(a.width - b.width) < 1f
                && Mathf.Abs(a.height - b.height) < 1f;
        }

        private static bool Vec4Approx(Vector4 a, Vector4 b)
        {
            return Mathf.Abs(a.x - b.x) < 1f
                && Mathf.Abs(a.y - b.y) < 1f
                && Mathf.Abs(a.z - b.z) < 1f
                && Mathf.Abs(a.w - b.w) < 1f;
        }
    }
}
