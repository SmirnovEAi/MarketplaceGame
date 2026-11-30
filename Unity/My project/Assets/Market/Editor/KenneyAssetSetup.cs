using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.U2D.Sprites;
using UnityEngine;

namespace MarketGame.Editor
{
    public sealed class KenneyPixelImportSettings : AssetPostprocessor
    {
        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith("Assets/Art/Kenney/")) return;
            var importer = (TextureImporter)assetImporter;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
        }
    }

    [InitializeOnLoad]
    public static class KenneyAssetSetup
    {
        private const string ArtRoot = "Assets/Art/Kenney";
        private const string IndoorAtlas = ArtRoot + "/kenney_roguelike-indoors/Tilesheets/roguelikeIndoor_transparent.png";
        private const string TinyDungeonAtlas = ArtRoot + "/kenney_tiny-dungeon/Tilemap/tilemap.png";
        private const string SmallUiAtlas = ArtRoot + "/kenney_ui-pack-pixel-adventure/Tilesheets/Small tiles/Thin outline/tilemap.png";
        private const string GeneratedRoot = ArtRoot + "/Generated";

        static KenneyAssetSetup()
        {
            EditorApplication.delayCall += ConfigureIfNeeded;
        }

        [MenuItem("Инструменты/Kenney/Настроить оформление магазина")]
        public static void ConfigureFromMenu()
        {
            Configure();
        }

        private static void ConfigureIfNeeded()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                EditorApplication.delayCall += ConfigureIfNeeded;
                return;
            }
            if (EditorPrefs.GetBool("MarketGame.KenneySetup.v6", false)) return;
            Configure();
            EditorPrefs.SetBool("MarketGame.KenneySetup.v6", true);
        }

        private static void Configure()
        {
            string[] atlases =
            {
                IndoorAtlas,
                TinyDungeonAtlas,
                SmallUiAtlas,
                ArtRoot + "/kenney_ui-pack-pixel-adventure/Tilesheets/Small tiles/Thick outline/tilemap.png",
                ArtRoot + "/kenney_ui-pack-pixel-adventure/Tilesheets/Large tiles/Thin outline/tilemap.png",
                ArtRoot + "/kenney_ui-pack-pixel-adventure/Tilesheets/Large tiles/Thick outline/tilemap.png"
            };
            foreach (string path in atlases)
                if (File.Exists(path)) SliceAtlas(path, path == IndoorAtlas ? 16 : path.Contains("Large tiles") ? 32 : 16);

            AssetDatabase.Refresh();
            MarketArt art = AssetDatabase.LoadAssetAtPath<MarketArt>("Assets/Market/Resources/MarketArt.asset");
            if (art != null)
            {
                art.menuBackground = CreateTexture("MarketPanel", new Color32(47, 40, 38, 242));
                art.interfaceSkin = CreateSkin();
                EditorUtility.SetDirty(art);
                AssetDatabase.SaveAssets();
            }
            Debug.Log("Оформление Kenney импортировано и подключено к сцене магазина.");
        }

        private static void SliceAtlas(string path, int tileSize)
        {
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) return;
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Multiple;
            importer.spritePixelsPerUnit = tileSize;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.SaveAndReimport();

            var factory = new SpriteDataProviderFactories();
            factory.Init();
            var provider = factory.GetSpriteEditorDataProviderFromObject(importer);
            provider.InitSpriteEditorDataProvider();
            Texture2D texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            int columns = (texture.width + 1) / (tileSize + 1);
            int rows = (texture.height + 1) / (tileSize + 1);
            var rects = new SpriteRect[columns * rows];
            int index = 0;
            for (int row = 0; row < rows; row++)
            for (int col = 0; col < columns; col++)
            {
                rects[index++] = new SpriteRect
                {
                    name = $"R{row:00}_C{col:00}",
                    rect = new Rect(col * (tileSize + 1), texture.height - tileSize - row * (tileSize + 1), tileSize, tileSize),
                    alignment = SpriteAlignment.Center,
                    pivot = new Vector2(.5f, .5f),
                    spriteID = GUID.Generate()
                };
            }
            provider.SetSpriteRects(rects);
            provider.Apply();
            importer.SaveAndReimport();
        }

        private static Sprite FindSprite(string path, string name)
        {
            return AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().FirstOrDefault(sprite => sprite.name == name);
        }

        private static Sprite CreateSpriteFromRegion(string sourcePath, string name, int x, int y, int width, int height)
        {
            Directory.CreateDirectory(GeneratedRoot);
            string path = GeneratedRoot + "/" + name + ".png";
            if (!File.Exists(sourcePath)) return null;
            var source = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            if (!source.LoadImage(File.ReadAllBytes(sourcePath)))
            {
                Object.DestroyImmediate(source);
                return null;
            }
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            texture.SetPixels(source.GetPixels(x, y, width, height));
            texture.filterMode = FilterMode.Point;
            texture.Apply(false, false);
            File.WriteAllBytes(path, texture.EncodeToPNG());
            Object.DestroyImmediate(source);
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer != null)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.spritePixelsPerUnit = 16;
                importer.filterMode = FilterMode.Point;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.mipmapEnabled = false;
                importer.alphaIsTransparency = true;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        private static Texture2D CreateTexture(string name, Color32 color)
        {
            Directory.CreateDirectory(GeneratedRoot);
            string path = GeneratedRoot + "/" + name + ".png";
            bool rewrite = !File.Exists(path);
            if (!rewrite)
            {
                var existing = new Texture2D(1, 1, TextureFormat.RGBA32, false);
                existing.LoadImage(File.ReadAllBytes(path));
                Color32 actual = existing.GetPixel(0, 0);
                rewrite = actual.r != color.r || actual.g != color.g || actual.b != color.b || actual.a != color.a;
                Object.DestroyImmediate(existing);
            }
            if (rewrite)
            {
                var texture = new Texture2D(1, 1, TextureFormat.RGBA32, false);
                texture.SetPixel(0, 0, color);
                texture.Apply();
                File.WriteAllBytes(path, texture.EncodeToPNG());
                Object.DestroyImmediate(texture);
            }
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer != null)
            {
                importer.textureType = TextureImporterType.Default;
                importer.filterMode = FilterMode.Point;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.mipmapEnabled = false;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static GUISkin CreateSkin()
        {
            const string path = GeneratedRoot + "/MarketSkin.guiskin";
            GUISkin skin = AssetDatabase.LoadAssetAtPath<GUISkin>(path);
            bool create = skin == null;
            if (create)
            {
                GUISkin builtin = EditorGUIUtility.GetBuiltinSkin(EditorSkin.Game);
                skin = Object.Instantiate(builtin);
                skin.name = "Оформление магазина";
            }
            Texture2D panel = CreateTexture("MarketPanel", new Color32(34, 51, 60, 255));
            Texture2D button = CreateTexture("MarketButton", new Color32(28, 116, 128, 255));
            Texture2D hover = CreateTexture("MarketButtonHover", new Color32(42, 151, 151, 255));
            skin.window = new GUIStyle(skin.window);
            skin.window.normal.background = panel;
            skin.window.onNormal.background = panel;
            skin.window.normal.textColor = new Color32(247, 232, 200, 255);
            skin.box = new GUIStyle(skin.box);
            skin.box.normal.background = panel;
            skin.button = new GUIStyle(skin.button);
            skin.button.normal.background = button;
            skin.button.hover.background = hover;
            skin.button.active.background = hover;
            skin.button.focused.background = hover;
            skin.button.normal.textColor = Color.white;
            skin.label = new GUIStyle(skin.label) { richText = true, wordWrap = true };
            skin.label.normal.textColor = new Color32(242, 239, 225, 255);
            if (create) AssetDatabase.CreateAsset(skin, path);
            else EditorUtility.SetDirty(skin);
            AssetDatabase.SaveAssets();
            return skin;
        }
    }
}
