using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Game.EditorTools
{
    /// <summary>
    /// 액션 HUD용 픽셀 UI 스프라이트를 재현 가능하게 생성한다
    /// (CardModeDemoAssetBuilder와 같은 팔레트·임포트 설정 관례).
    /// </summary>
    public static class ActionHudAssetBuilder
    {
        private const string Root = "Assets/Art/UI/ActionHud";

        private static readonly Color32 Transparent = new Color32(0, 0, 0, 0);
        private static readonly Color32 Outline = Hex("151A24");
        private static readonly Color32 Panel = Hex("283244");
        private static readonly Color32 PanelLight = Hex("3B4A62");
        private static readonly Color32 PanelShadow = Hex("1C2330");
        private static readonly Color32 Health = Hex("D94A4A");
        private static readonly Color32 HealthLight = Hex("EE7A66");
        private static readonly Color32 HealthDark = Hex("9E3535");
        private static readonly Color32 Gold = Hex("E6B84A");
        private static readonly Color32 GoldLight = Hex("F2D27E");
        private static readonly Color32 GoldDark = Hex("B9903A");
        private static readonly Color32 Danger = Hex("FF6B4A");
        private static readonly Color32 Olive = Hex("7A9E4E");
        private static readonly Color32 OliveLight = Hex("A3C46F");

        [MenuItem("Game/Setup/6. Build Action HUD Assets")]
        public static void Build()
        {
            EnsureFolder(Root);

            CreateHudPanel("ui_actionhud_panel.png");
            CreateBarBackground("ui_actionhud_bar_bg.png");
            CreateHorizontalFill("ui_actionhud_health_fill.png", HealthLight, Health, HealthDark);
            CreateGhostFill("ui_actionhud_ghost_fill.png");
            CreateHorizontalFill("ui_actionhud_reload_fill.png", GoldLight, Gold, GoldDark);
            CreateHeartIcon("icon_actionhud_heart.png");
            CreateBulletIcon("icon_actionhud_bullet_full.png", full: true);
            CreateBulletIcon("icon_actionhud_bullet_empty.png", full: false);
            CreateRifleBulletIcon("icon_actionhud_rifle_full.png", full: true);
            CreateRifleBulletIcon("icon_actionhud_rifle_empty.png", full: false);
            CreateShotgunShellIcon("icon_actionhud_shell_full.png", full: true);
            CreateShotgunShellIcon("icon_actionhud_shell_empty.png", full: false);
            CreateGrenadeIcon("icon_actionhud_grenade_full.png", full: true);
            CreateGrenadeIcon("icon_actionhud_grenade_empty.png", full: false);
            CreateHorizontalFill("ui_actionhud_fuel_fill.png", GoldLight, Danger, HealthDark);
            CreateFlameIcon("icon_actionhud_flame.png");

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            Debug.Log("[ActionHudAssetBuilder] Action HUD sprites are ready.");
        }

        /// <summary>패널 배경: 외곽선 + 상단 하이라이트 + 하단 그림자, 반투명 본체 (9-slice border 6).</summary>
        private static void CreateHudPanel(string fileName)
        {
            const int width = 64;
            const int height = 32;
            var body = new Color32(Panel.r, Panel.g, Panel.b, 235);
            WriteSprite(fileName, width, height, new Vector4(6f, 6f, 6f, 6f), pixels =>
            {
                Fill(pixels, width, height, body);
                FillRect(pixels, width, 2, height - 5, width - 4, 3, PanelLight);
                FillRect(pixels, width, 2, 2, width - 4, 3, PanelShadow);
                DrawBorder(pixels, width, height, 2, Outline);
                CutCorners(pixels, width, height, 3);
            });
        }

        /// <summary>바 배경: 외곽선 + 어두운 홈 (9-slice border 2).</summary>
        private static void CreateBarBackground(string fileName)
        {
            const int width = 48;
            const int height = 12;
            WriteSprite(fileName, width, height, new Vector4(2f, 2f, 2f, 2f), pixels =>
            {
                Fill(pixels, width, height, PanelShadow);
                DrawBorder(pixels, width, height, 2, Outline);
            });
        }

        /// <summary>가로 게이지 채움: 상단 하이라이트 2줄 + 본체 + 하단 셰이드 2줄 (Filled 이미지용, 슬라이스 없음).</summary>
        private static void CreateHorizontalFill(string fileName, Color32 light, Color32 mid, Color32 dark)
        {
            const int width = 48;
            const int height = 12;
            WriteSprite(fileName, width, height, Vector4.zero, pixels =>
            {
                Fill(pixels, width, height, mid);
                FillRect(pixels, width, 0, height - 2, width, 2, light);
                FillRect(pixels, width, 0, 0, width, 2, dark);
            });
        }

        /// <summary>잃은 체력 고스트 바: 반투명 앰버 (Filled 이미지용).</summary>
        private static void CreateGhostFill(string fileName)
        {
            const int width = 48;
            const int height = 12;
            var body = new Color32(Gold.r, Gold.g, Gold.b, 210);
            var shade = new Color32(GoldDark.r, GoldDark.g, GoldDark.b, 210);
            WriteSprite(fileName, width, height, Vector4.zero, pixels =>
            {
                Fill(pixels, width, height, body);
                FillRect(pixels, width, 0, 0, width, 2, shade);
            });
        }

        private static void CreateHeartIcon(string fileName)
        {
            string[] art =
            {
                "................",
                "..####....####..",
                ".#rrrr#..#rrrr#.",
                "#rLLrrr##rrrrrr#",
                "#rLrrrrrrrrrrrr#",
                "#rrrrrrrrrrrrrr#",
                "#rrrrrrrrrrrrrr#",
                "#rrrrrrrrrrrrrr#",
                ".#rrrrrrrrrrrr#.",
                ".#rrrrrrrrrrrr#.",
                "..#rrrrrrrrrr#..",
                "...#rrrrrrrr#...",
                "....#rrrrrr#....",
                ".....#rrrr#.....",
                "......#rr#......",
                ".......##.......",
            };
            var colors = new Dictionary<char, Color32>
            {
                ['#'] = Outline,
                ['r'] = Health,
                ['L'] = HealthLight,
            };
            WriteArtSprite(fileName, art, colors);
        }

        private static void CreateBulletIcon(string fileName, bool full)
        {
            string[] art =
            {
                "........",
                "...##...",
                "..#tt#..",
                ".#tttt#.",
                ".#tttt#.",
                ".#gGgg#.",
                ".#gGgg#.",
                ".#gGgg#.",
                ".#gGgg#.",
                ".#gGgg#.",
                ".#gGgg#.",
                ".#gggg#.",
                "#dddddd#",
                "#dddddd#",
                ".######.",
                "........",
            };
            Dictionary<char, Color32> colors = full
                ? new Dictionary<char, Color32>
                {
                    ['#'] = Outline,
                    ['t'] = Danger,
                    ['g'] = Gold,
                    ['G'] = GoldLight,
                    ['d'] = GoldDark,
                }
                : new Dictionary<char, Color32>
                {
                    ['#'] = Outline,
                    ['t'] = PanelShadow,
                    ['g'] = PanelShadow,
                    ['G'] = Panel,
                    ['d'] = PanelShadow,
                };
            WriteArtSprite(fileName, art, colors);
        }

        /// <summary>소총용 슬림 탄약 핍 (6x12) — 30발 2줄 배치용.</summary>
        private static void CreateRifleBulletIcon(string fileName, bool full)
        {
            string[] art =
            {
                "..##..",
                ".#tt#.",
                ".#tt#.",
                ".#gG#.",
                ".#gG#.",
                ".#gG#.",
                ".#gG#.",
                ".#gG#.",
                ".#gG#.",
                ".#gg#.",
                "#dddd#",
                ".####.",
            };
            Dictionary<char, Color32> colors = full
                ? new Dictionary<char, Color32>
                {
                    ['#'] = Outline,
                    ['t'] = Danger,
                    ['g'] = Gold,
                    ['G'] = GoldLight,
                    ['d'] = GoldDark,
                }
                : new Dictionary<char, Color32>
                {
                    ['#'] = Outline,
                    ['t'] = PanelShadow,
                    ['g'] = PanelShadow,
                    ['G'] = Panel,
                    ['d'] = PanelShadow,
                };
            WriteArtSprite(fileName, art, colors);
        }

        /// <summary>샷건용 셸 핍 (10x16) — 붉은 셸 몸체 + 황동 바닥, 2발 배치용.</summary>
        private static void CreateShotgunShellIcon(string fileName, bool full)
        {
            string[] art =
            {
                "..######..",
                ".#rrrrrr#.",
                ".#rLrrrr#.",
                ".#rLrrrr#.",
                ".#rLrrrr#.",
                ".#rLrrrr#.",
                ".#rLrrrr#.",
                ".#rLrrrr#.",
                ".#rrrrrr#.",
                ".#rrrrrr#.",
                ".#gGgggg#.",
                ".#gGgggg#.",
                "#dddddddd#",
                "#dddddddd#",
                ".########.",
                "..........",
            };
            Dictionary<char, Color32> colors = full
                ? new Dictionary<char, Color32>
                {
                    ['#'] = Outline,
                    ['r'] = Health,
                    ['L'] = HealthLight,
                    ['g'] = Gold,
                    ['G'] = GoldLight,
                    ['d'] = GoldDark,
                }
                : new Dictionary<char, Color32>
                {
                    ['#'] = Outline,
                    ['r'] = PanelShadow,
                    ['L'] = Panel,
                    ['g'] = PanelShadow,
                    ['G'] = Panel,
                    ['d'] = PanelShadow,
                };
            WriteArtSprite(fileName, art, colors);
        }

        /// <summary>유탄발사기용 유탄 핍 (12x14) — 올리브색 탄체 + 금색 신관, 6발 배치용.</summary>
        private static void CreateGrenadeIcon(string fileName, bool full)
        {
            string[] art =
            {
                ".....##.....",
                "....#gg#....",
                "...#gggg#...",
                "..########..",
                ".#vvVVvvvv#.",
                "#vvVVvvvvvv#",
                "#vVVvvvvvvv#",
                "#vvvvvvvvvv#",
                "#vvvvvvvvvv#",
                "#vvvvvvvvvv#",
                ".#vvvvvvvv#.",
                "..#vvvvvv#..",
                "...######...",
                "............",
            };
            Dictionary<char, Color32> colors = full
                ? new Dictionary<char, Color32>
                {
                    ['#'] = Outline,
                    ['g'] = Gold,
                    ['v'] = Olive,
                    ['V'] = OliveLight,
                }
                : new Dictionary<char, Color32>
                {
                    ['#'] = Outline,
                    ['g'] = PanelShadow,
                    ['v'] = PanelShadow,
                    ['V'] = Panel,
                };
            WriteArtSprite(fileName, art, colors);
        }

        /// <summary>화염방사기 연료 게이지 옆 불꽃 아이콘 (16x16).</summary>
        private static void CreateFlameIcon(string fileName)
        {
            string[] art =
            {
                "......##........",
                ".....#rr#.......",
                ".....#rr#.......",
                "....#rrrr#......",
                "...#rrrrrr#.....",
                "...#rrggrr#.....",
                "..#rrgggggrr#...",
                "..#rgggWggggr#..",
                ".#rrggWWWggrr#..",
                ".#rggWWWWWggr#..",
                ".#rggWWWWWggr#..",
                ".#rrgWWWWWgrr#..",
                "..#rggWWWggr#...",
                "..#rrgggggrr#...",
                "...#rrrrrrrr#...",
                "....########....",
            };
            var colors = new Dictionary<char, Color32>
            {
                ['#'] = Outline,
                ['r'] = Danger,
                ['g'] = Gold,
                ['W'] = GoldLight,
            };
            WriteArtSprite(fileName, art, colors);
        }

        /// <summary>문자 아트맵(위→아래 행)을 픽셀로 변환한다. '.'은 투명.</summary>
        private static void WriteArtSprite(string fileName, string[] art, Dictionary<char, Color32> colors)
        {
            int height = art.Length;
            int width = art[0].Length;
            WriteSprite(fileName, width, height, Vector4.zero, pixels =>
            {
                Fill(pixels, width, height, Transparent);
                for (int row = 0; row < height; row++)
                {
                    if (art[row].Length != width)
                    {
                        throw new InvalidOperationException(
                            $"{fileName} art row {row} width mismatch ({art[row].Length} != {width}).");
                    }

                    for (int x = 0; x < width; x++)
                    {
                        char key = art[row][x];
                        if (key != '.' && colors.TryGetValue(key, out Color32 color))
                        {
                            pixels[(height - 1 - row) * width + x] = color;
                        }
                    }
                }
            });
        }

        private static void WriteSprite(string fileName, int width, int height, Vector4 border, Action<Color32[]> draw)
        {
            string path = Root + "/" + fileName;
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            var pixels = new Color32[width * height];
            draw(pixels);
            texture.SetPixels32(pixels);
            texture.Apply(false, false);
            File.WriteAllBytes(Path.GetFullPath(path), texture.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 100f;
            importer.filterMode = FilterMode.Point;
            importer.mipmapEnabled = false;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.alphaIsTransparency = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.spriteBorder = border;
            importer.SaveAndReimport();
        }

        private static void Fill(Color32[] pixels, int width, int height, Color32 color)
        {
            for (int index = 0; index < pixels.Length; index++)
            {
                pixels[index] = color;
            }
        }

        private static void FillRect(Color32[] pixels, int width, int x, int y, int rectWidth, int rectHeight, Color32 color)
        {
            int height = pixels.Length / width;
            for (int py = Mathf.Max(0, y); py < Mathf.Min(height, y + rectHeight); py++)
            for (int px = Mathf.Max(0, x); px < Mathf.Min(width, x + rectWidth); px++)
            {
                pixels[py * width + px] = color;
            }
        }

        private static void DrawBorder(Color32[] pixels, int width, int height, int border, Color32 color)
        {
            FillRect(pixels, width, 0, 0, width, border, color);
            FillRect(pixels, width, 0, height - border, width, border, color);
            FillRect(pixels, width, 0, 0, border, height, color);
            FillRect(pixels, width, width - border, 0, border, height, color);
        }

        private static void CutCorners(Color32[] pixels, int width, int height, int amount)
        {
            for (int y = 0; y < amount; y++)
            for (int x = 0; x < amount - y; x++)
            {
                pixels[y * width + x] = Transparent;
                pixels[y * width + (width - 1 - x)] = Transparent;
                pixels[(height - 1 - y) * width + x] = Transparent;
                pixels[(height - 1 - y) * width + (width - 1 - x)] = Transparent;
            }
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path))
            {
                return;
            }

            int split = path.LastIndexOf('/');
            EnsureFolder(path.Substring(0, split));
            AssetDatabase.CreateFolder(path.Substring(0, split), path.Substring(split + 1));
        }

        private static Color32 Hex(string rgb)
        {
            return new Color32(
                Convert.ToByte(rgb.Substring(0, 2), 16),
                Convert.ToByte(rgb.Substring(2, 2), 16),
                Convert.ToByte(rgb.Substring(4, 2), 16),
                255);
        }
    }
}
