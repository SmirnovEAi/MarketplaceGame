using System;
using System.Collections.Generic;
using UnityEngine;

namespace MarketGame
{
    public sealed class ShopFloor : MonoBehaviour
    {
        public enum Workstation { None, Computer, Marking, Packaging, Delivery, Exit }

        private sealed class StationPoint
        {
            public Workstation station;
            public Vector2 point;
            public float radius;
        }

        private Transform actor;
        private Rigidbody2D body;
        private Vector2 direction;
        private Camera view;
        private Sprite square;
        private Texture2D pixel;
        private MarketArt art;
        private readonly List<Texture2D> generatedTextures = new List<Texture2D>();
        private readonly List<Sprite> generatedSprites = new List<Sprite>();
        private readonly StationPoint[] stations =
        {
            new StationPoint { station = Workstation.Computer, point = new Vector2(-5.0f, 1.1f), radius = 1.15f },
            new StationPoint { station = Workstation.Marking, point = new Vector2(-1.7f, 1.1f), radius = 1.15f },
            new StationPoint { station = Workstation.Packaging, point = new Vector2(1.7f, 1.1f), radius = 1.15f },
            new StationPoint { station = Workstation.Delivery, point = new Vector2(5.1f, 1.95f), radius = 1.2f },
            new StationPoint { station = Workstation.Exit, point = new Vector2(0, -3.15f), radius = 1.05f }
        };

        public bool Walking { get; set; }
        public Workstation NearbyStation { get; private set; }
        public bool NearComputer => NearbyStation == Workstation.Computer;
        public bool NearExit => NearbyStation == Workstation.Exit;

        public void SetUp(MarketArt source)
        {
            art = source;
            view = Camera.main;
            if (view == null)
            {
                view = new GameObject("Камера магазина").AddComponent<Camera>();
                view.tag = "MainCamera";
            }
            view.orthographic = true;
            view.orthographicSize = 5.2f;
            view.clearFlags = CameraClearFlags.SolidColor;
            view.backgroundColor = new Color32(27, 38, 44, 255);
            view.transform.position = new Vector3(0, 0, -10);

            pixel = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            pixel.SetPixel(0, 0, Color.white);
            pixel.filterMode = FilterMode.Point;
            pixel.Apply();
            square = Sprite.Create(pixel, new Rect(0, 0, 1, 1), new Vector2(.5f, .5f), 1);
            CreateRoom();

            Sprite player = (art != null && art.player != null ? art.player : CreatePerson());
            actor = Piece("Персонаж", player, new Vector2(0, -2.1f), new Vector2(.92f, 1.42f), Color.white, 6, false);
            body = actor.gameObject.AddComponent<Rigidbody2D>();
            body.gravityScale = 0;
            body.freezeRotation = true;
            body.interpolation = RigidbodyInterpolation2D.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            var capsule = actor.gameObject.AddComponent<CapsuleCollider2D>();
            capsule.size = new Vector2(.62f, .72f);
            capsule.offset = new Vector2(0, .36f);
        }

        private void CreateRoom()
        {
            Sprite floorTile = (art != null && art.floor != null ? art.floor : CreateFloor());
            for (int y = -4; y <= 4; y++)
            for (int x = -7; x <= 7; x++)
                Piece("Плитка пола " + x + " " + y, floorTile,
                    new Vector2(x, y), Vector2.one, Color.white, 0, false);

            Sprite wallTile = (art != null && art.wall != null ? art.wall : CreateWall());
            for (int x = -7; x <= 7; x++)
            {
                Piece("Северная стена " + x, wallTile, new Vector2(x, 4), Vector2.one, Color.white, 2, false);
                if (x != 0)
                    Piece("Южная стена " + x, wallTile, new Vector2(x, -4), Vector2.one, Color.white, 2, false);
            }
            for (int y = -4; y <= 4; y++)
            {
                Piece("Западная стена " + y, wallTile, new Vector2(-7, y), Vector2.one, Color.white, 2, false);
                Piece("Восточная стена " + y, wallTile, new Vector2(7, y), Vector2.one, Color.white, 2, false);
            }

            Piece("Рабочее место компьютера", (art != null && art.terminal != null ? art.terminal : CreateStationSprite(Workstation.Computer)), new Vector2(-5.0f, 2.35f), new Vector2(2.65f, 1.85f), Color.white, 4, true);
            Piece("Стойка маркировки Честного знака", (art != null && art.marking != null ? art.marking : CreateStationSprite(Workstation.Marking)), new Vector2(-1.7f, 2.35f), new Vector2(2.65f, 1.85f), Color.white, 4, true);
            Piece("Стол упаковки заказов", (art != null && art.workbench != null ? art.workbench : CreateStationSprite(Workstation.Packaging)), new Vector2(1.7f, 2.35f), new Vector2(2.65f, 1.85f), Color.white, 4, true);

            Piece("Окно выдачи заказов", (art != null && art.delivery != null ? art.delivery : CreateDeliveryWindow()), new Vector2(5.1f, 3.08f), new Vector2(2.2f, 1.35f), Color.white, 4, true);
            Piece("Дверь выхода", (art != null && art.door != null ? art.door : CreateDoor()), new Vector2(0, -3.55f), new Vector2(1.25f, 1.88f), Color.white, 4, true);
        }

        private void AddBlock(string title, Vector2 position, Vector2 size, Color color, int order)
        {
            Piece(title, square, position, size, color, order, false);
        }

        private Transform Piece(string title, Sprite sprite, Vector2 position, Vector2 size, Color tint, int order, bool obstacle)
        {
            var item = new GameObject(title);
            item.transform.SetParent(transform, false);
            item.transform.position = position;
            var renderer = item.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite != null ? sprite : square;
            renderer.color = tint;
            renderer.sortingOrder = order;
            if (art != null && art.sceneMaterial != null) renderer.sharedMaterial = art.sceneMaterial;
            Vector2 native = renderer.sprite.bounds.size;
            item.transform.localScale = new Vector3(size.x / native.x, size.y / native.y, 1);
            if (obstacle)
            {
                var collider = item.AddComponent<BoxCollider2D>();
                collider.isTrigger = true;
            }
            return item.transform;
        }

        private Sprite CreateFloor()
        {
            return CreateSprite("Текстура плитки пола", 16, 16, texture =>
            {
                Fill(texture, new RectInt(0, 0, 16, 16), new Color32(190, 156, 120, 255));
                Fill(texture, new RectInt(0, 0, 16, 1), new Color32(165, 132, 101, 255));
                Fill(texture, new RectInt(0, 0, 1, 16), new Color32(165, 132, 101, 255));
                Fill(texture, new RectInt(2, 3, 4, 1), new Color32(199, 168, 134, 255));
                Fill(texture, new RectInt(9, 7, 3, 1), new Color32(177, 144, 111, 255));
                Fill(texture, new RectInt(5, 12, 2, 1), new Color32(204, 174, 141, 255));
                Fill(texture, new RectInt(13, 2, 1, 2), new Color32(181, 147, 113, 255));
            });
        }

        private Sprite CreateWall()
        {
            return CreateSprite("Текстура стен магазина", 16, 16, texture =>
            {
                Color mortar = new Color32(67, 54, 48, 255);
                Color brick = new Color32(116, 75, 55, 255);
                Fill(texture, new RectInt(0, 0, 16, 16), mortar);
                Fill(texture, new RectInt(1, 1, 6, 3), brick);
                Fill(texture, new RectInt(9, 1, 6, 3), brick);
                Fill(texture, new RectInt(1, 6, 4, 3), brick);
                Fill(texture, new RectInt(7, 6, 8, 3), brick);
                Fill(texture, new RectInt(1, 11, 6, 4), brick);
                Fill(texture, new RectInt(9, 11, 6, 4), brick);
                Fill(texture, new RectInt(1, 1, 6, 1), new Color32(145, 97, 71, 255));
                Fill(texture, new RectInt(9, 1, 6, 1), new Color32(145, 97, 71, 255));
                Fill(texture, new RectInt(1, 11, 6, 1), new Color32(145, 97, 71, 255));
                Fill(texture, new RectInt(9, 11, 6, 1), new Color32(145, 97, 71, 255));
            });
        }

        private Sprite CreatePerson()
        {
            return CreateSprite("Персонаж магазина", 24, 36, texture =>
            {
                Color outline = new Color32(42, 39, 38, 255);
                Color skin = new Color32(232, 181, 143, 255);
                Color hair = new Color32(91, 57, 42, 255);
                Color shirt = new Color32(41, 117, 132, 255);
                Color shirtLight = new Color32(75, 157, 165, 255);
                Color pants = new Color32(48, 60, 76, 255);
                Color shoes = new Color32(45, 42, 41, 255);
                Fill(texture, new RectInt(7, 1, 10, 3), outline);
                Fill(texture, new RectInt(8, 2, 8, 2), shoes);
                Fill(texture, new RectInt(7, 4, 10, 11), outline);
                Fill(texture, new RectInt(8, 5, 8, 10), pants);
                Fill(texture, new RectInt(11, 5, 2, 9), new Color32(69, 79, 91, 255));
                Fill(texture, new RectInt(5, 14, 14, 13), outline);
                Fill(texture, new RectInt(6, 15, 12, 11), shirt);
                Fill(texture, new RectInt(11, 16, 2, 8), shirtLight);
                Fill(texture, new RectInt(3, 15, 3, 10), outline);
                Fill(texture, new RectInt(4, 16, 2, 8), shirt);
                Fill(texture, new RectInt(2, 17, 2, 6), skin);
                Fill(texture, new RectInt(18, 15, 3, 10), outline);
                Fill(texture, new RectInt(18, 16, 2, 8), shirt);
                Fill(texture, new RectInt(20, 17, 2, 6), skin);
                Fill(texture, new RectInt(8, 25, 8, 9), outline);
                Fill(texture, new RectInt(9, 26, 6, 7), skin);
                Fill(texture, new RectInt(8, 31, 8, 4), outline);
                Fill(texture, new RectInt(9, 32, 6, 2), hair);
                Fill(texture, new RectInt(8, 33, 2, 2), hair);
                Fill(texture, new RectInt(14, 33, 2, 2), hair);
                Fill(texture, new RectInt(10, 29, 1, 1), outline);
                Fill(texture, new RectInt(13, 29, 1, 1), outline);
                Fill(texture, new RectInt(15, 20, 2, 3), new Color32(235, 205, 129, 255));
            });
        }

        private Sprite CreateStationSprite(Workstation station)
        {
            return CreateSprite("Рабочее место " + station, 48, 36, texture =>
            {
                Color outline = new Color32(54, 43, 39, 255);
                Color wood = new Color32(122, 75, 47, 255);
                Color top = new Color32(211, 164, 105, 255);
                Fill(texture, new RectInt(5, 2, 38, 14), outline);
                Fill(texture, new RectInt(6, 3, 36, 12), wood);
                Fill(texture, new RectInt(4, 15, 40, 5), outline);
                Fill(texture, new RectInt(5, 16, 38, 3), top);
                Fill(texture, new RectInt(9, 1, 4, 2), outline);
                Fill(texture, new RectInt(35, 1, 4, 2), outline);

                if (station == Workstation.Computer)
                {
                    Fill(texture, new RectInt(16, 21, 16, 12), outline);
                    Fill(texture, new RectInt(17, 22, 14, 10), new Color32(58, 135, 151, 255));
                    Fill(texture, new RectInt(19, 24, 10, 1), new Color32(166, 223, 219, 255));
                    Fill(texture, new RectInt(19, 27, 7, 1), new Color32(166, 223, 219, 255));
                    Fill(texture, new RectInt(22, 20, 4, 2), outline);
                    Fill(texture, new RectInt(17, 19, 14, 1), new Color32(63, 71, 76, 255));
                }
                else if (station == Workstation.Marking)
                {
                    Fill(texture, new RectInt(8, 21, 11, 10), outline);
                    Fill(texture, new RectInt(9, 22, 9, 8), new Color32(92, 151, 103, 255));
                    Fill(texture, new RectInt(10, 26, 7, 3), new Color32(232, 203, 148, 255));
                    Fill(texture, new RectInt(27, 21, 11, 8), outline);
                    Fill(texture, new RectInt(28, 22, 9, 6), new Color32(57, 100, 108, 255));
                    Fill(texture, new RectInt(30, 28, 5, 2), new Color32(219, 193, 93, 255));
                    Fill(texture, new RectInt(21, 23, 4, 7), new Color32(60, 69, 75, 255));
                }
                else
                {
                    Fill(texture, new RectInt(9, 21, 12, 11), outline);
                    Fill(texture, new RectInt(10, 22, 10, 9), new Color32(192, 146, 85, 255));
                    Fill(texture, new RectInt(13, 22, 2, 9), new Color32(226, 190, 128, 255));
                    Fill(texture, new RectInt(27, 22, 12, 10), outline);
                    Fill(texture, new RectInt(28, 23, 10, 8), new Color32(213, 168, 103, 255));
                    Fill(texture, new RectInt(32, 23, 2, 8), new Color32(239, 216, 166, 255));
                    Fill(texture, new RectInt(30, 26, 6, 2), new Color32(179, 70, 55, 255));
                }
            });
        }

        private Sprite CreateDeliveryWindow()
        {
            return CreateSprite("Окно доставки", 48, 32, texture =>
            {
                Color outline = new Color32(49, 51, 59, 255);
                Fill(texture, new RectInt(2, 2, 44, 28), outline);
                Fill(texture, new RectInt(4, 15, 40, 13), new Color32(74, 130, 143, 255));
                Fill(texture, new RectInt(6, 17, 36, 9), new Color32(110, 177, 179, 255));
                Fill(texture, new RectInt(4, 12, 40, 4), new Color32(207, 160, 99, 255));
                Fill(texture, new RectInt(7, 4, 34, 7), new Color32(127, 79, 52, 255));
                Fill(texture, new RectInt(10, 6, 10, 4), new Color32(214, 174, 113, 255));
                Fill(texture, new RectInt(28, 6, 10, 4), new Color32(214, 174, 113, 255));
                Fill(texture, new RectInt(23, 17, 2, 9), outline);
            });
        }

        private Sprite CreateDoor()
        {
            return CreateSprite("Дверь выхода", 32, 48, texture =>
            {
                Color outline = new Color32(49, 43, 41, 255);
                Fill(texture, new RectInt(4, 1, 24, 44), outline);
                Fill(texture, new RectInt(6, 2, 20, 42), new Color32(121, 77, 52, 255));
                Fill(texture, new RectInt(9, 5, 14, 33), new Color32(152, 99, 62, 255));
                Fill(texture, new RectInt(11, 7, 10, 15), new Color32(174, 119, 75, 255));
                Fill(texture, new RectInt(19, 20, 2, 2), new Color32(239, 203, 112, 255));
                Fill(texture, new RectInt(6, 43, 20, 2), new Color32(221, 185, 133, 255));
            });
        }

        private Sprite CreateSprite(string title, int width, int height, Action<Texture2D> draw)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            texture.name = title;
            texture.filterMode = FilterMode.Point;
            texture.wrapMode = TextureWrapMode.Clamp;
            var clear = new Color32[width * height];
            texture.SetPixels32(clear);
            draw(texture);
            texture.Apply(false, false);
            var sprite = Sprite.Create(texture, new Rect(0, 0, width, height), new Vector2(.5f, .5f), 16, 0, SpriteMeshType.FullRect);
            sprite.name = title;
            generatedTextures.Add(texture);
            generatedSprites.Add(sprite);
            return sprite;
        }

        private static void Fill(Texture2D texture, RectInt rect, Color color)
        {
            Draw(texture, rect, color);
        }

        private static void Draw(Texture2D texture, RectInt rect, Color color)
        {
            int xMin = Mathf.Clamp(rect.xMin, 0, texture.width);
            int yMin = Mathf.Clamp(rect.yMin, 0, texture.height);
            int xMax = Mathf.Clamp(rect.xMax, 0, texture.width);
            int yMax = Mathf.Clamp(rect.yMax, 0, texture.height);
            for (int y = yMin; y < yMax; y++)
                for (int x = xMin; x < xMax; x++)
                    texture.SetPixel(x, y, color);
        }

        private void Update()
        {
            if (actor == null) return;
            direction = Walking ? Vector2.ClampMagnitude(new Vector2(
                Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical")), 1) : Vector2.zero;
            NearbyStation = Workstation.None;
            float nearest = float.MaxValue;
            foreach (StationPoint station in stations)
            {
                float distance = Vector2.Distance(actor.position, station.point);
                if (distance <= station.radius && distance < nearest)
                {
                    nearest = distance;
                    NearbyStation = station.station;
                }
            }
        }

        private void FixedUpdate()
        {
            if (body == null) return;
            Vector2 target = body.position + (Walking ? direction : Vector2.zero) * (3.5f * Time.fixedDeltaTime);
            body.MovePosition(new Vector2(Mathf.Clamp(target.x, -6.45f, 6.45f), Mathf.Clamp(target.y, -3.35f, 3.35f)));
        }

        private void LateUpdate()
        {
            if (actor == null) return;
            view.transform.position = Vector3.Lerp(view.transform.position,
                new Vector3(actor.position.x * .2f, actor.position.y * .16f, -10), 1 - Mathf.Exp(-4 * Time.deltaTime));
        }

        private void OnDestroy()
        {
            if (square != null) Destroy(square);
            if (pixel != null) Destroy(pixel);
            foreach (Sprite sprite in generatedSprites)
                if (sprite != null) Destroy(sprite);
            foreach (Texture2D texture in generatedTextures)
                if (texture != null) Destroy(texture);
        }
    }
}
