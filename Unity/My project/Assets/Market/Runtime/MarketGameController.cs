using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace MarketGame
{
    public sealed class MarketGameController : MonoBehaviour
    {
        private enum ScreenMode { Start, Floor, Computer, Card, Results, Marking, Packaging, Delivery }

        private sealed class GeneratedProduct
        {
            public int sku;
            public string title, category;
            public override string ToString() { return "SKU " + sku + " · " + title; }
        }

        private sealed class ProductGenerator
        {
            private readonly Queue<GeneratedProduct> atComputer = new Queue<GeneratedProduct>();
            private readonly Queue<GeneratedProduct> atPackaging = new Queue<GeneratedProduct>();
            private readonly string[] titles =
            {
                "Полотенце махровое", "Контейнер стеклянный", "Коврик спортивный", "Плед шерстяной"
            };
            private readonly string[] categories = { "Полотенце", "Контейнер", "Коврик", "Плед" };
            private float nextArrival, nextPackaging;
            private int sequence;

            public int ComputerCount => atComputer.Count;
            public int PackagingCount => atPackaging.Count;
            public GeneratedProduct NextAtPackaging => atPackaging.Count == 0 ? null : atPackaging.Peek();

            public void Start(float now)
            {
                nextArrival = now + 8f;
                nextPackaging = now + 2f;
            }

            public void Tick(float now)
            {
                if (now >= nextArrival && atComputer.Count < 9)
                {
                    for (int i = 0; i < 3; i++)
                    {
                        int index = sequence % titles.Length;
                        atComputer.Enqueue(new GeneratedProduct
                        {
                            sku = 100000 + sequence++,
                            title = titles[index],
                            category = categories[index]
                        });
                    }
                    nextArrival = now + 24f;
                }
                if (now >= nextPackaging && atComputer.Count > 0 && atPackaging.Count < 18)
                {
                    atPackaging.Enqueue(atComputer.Dequeue());
                    nextPackaging = now + 2f;
                }
            }

            public GeneratedProduct TakeForPackaging()
            {
                return atPackaging.Count == 0 ? null : atPackaging.Dequeue();
            }
        }
        private ScreenMode page;
        private readonly MarketRules rules = new MarketRules();
        private readonly ProductGenerator productGenerator = new ProductGenerator();
        private readonly CancellationTokenSource lifetime = new CancellationTokenSource();
        private ILocalDatabase postgres;
        private ShopRepository repository;
        private MarketApi api;
        private ShopFloor floor;
        private MarketArt art;
        private ShopState state;
        private Preview preview;
        private History history;
        private string root, draft = "", status = "";
        private int selected;
        private bool busy;
        private Vector2 scroll;
        private string lastDay = "";
        private readonly string[] categories = {"Полотенце","Контейнер","Коврик","Плед"};
        private const float DeliveryInterval = 300f;
        private const float DeliveryWindowDuration = 45f;
        private float nextDeliveryAt;
        private float deliveryClosesAt;
        private bool deliveryWindowOpen;
        private int itemsAwaitingMark = 8;
        private int itemsAwaitingPack;
        private int ordersReady;
        private int ordersDelivered;
        private string markingCode = "—";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Spawn()
        {
            if (!FindAnyObjectByType<MarketGameController>())
                new GameObject("Симулятор магазина").AddComponent<MarketGameController>();
        }

        private void Start()
        {
            root = Path.Combine(Application.persistentDataPath,"Market");
            art = Resources.Load<MarketArt>("MarketArt");
            floor = gameObject.AddComponent<ShopFloor>();
            floor.SetUp(art);
            nextDeliveryAt = Time.time + DeliveryInterval;
            productGenerator.Start(Time.time);
            Launch(OpenStore);
        }

        private async Task OpenStore()
        {
            string assets = Path.Combine(Application.streamingAssetsPath,"Market");
            string overridePath = Path.Combine(root,"settings.json");
            var settings = JsonUtility.FromJson<ApiSettings>(File.ReadAllText(
                File.Exists(overridePath) ? overridePath : Path.Combine(assets,"settings.json")));
            api?.Dispose();
            api = new MarketApi(settings);
            postgres = Application.platform == RuntimePlatform.WindowsPlayer
                ? (ILocalDatabase)new ComposePostgres()
                : new EmbeddedPostgres(assets,root);
            repository = new ShopRepository(postgres,rules);
            await Task.Run(postgres.Start,lifetime.Token);
            await Refresh();
            status = "Магазин готов.";
            if (state.pending > 0) status = "Локальные данные готовы. Отправка ожидает работы за компьютером.";
        }

        private async Task Refresh()
        {
            state = await Task.Run(repository.Load,lifetime.Token);
        }

        private async void Launch(Func<Task> action)
        {
            if (busy) return;
            busy = true;
            status = "Выполняется операция…";
            try { await action(); }
            catch (Exception error)
            {
                if (!lifetime.IsCancellationRequested)
                    status = error is OperationCanceledException ? "Сервис не ответил за отведенное время." : error.Message;
            }
            finally { busy = false; }
        }

        private async Task Sync()
        {
            if (!floor.NearComputer)
            {
                status = "Обмен данными доступен только за компьютером.";
                return;
            }
            int count = 0;
            while (true)
            {
                Pending packet = await Task.Run(repository.OldestPending,lifetime.Token);
                if (packet == null) break;
                DayScore ack = await api.Send(state.shop,packet.body,lifetime.Token);
                if (ack.day != packet.day) throw new IOException("Получено подтверждение другого дня.");
                await Task.Run(() => repository.Acknowledge(ack.day),lifetime.Token);
                count++;
            }
            await Refresh();
            status = "Синхронизация завершена. Отправлено дней: " + count;
        }

        private void Navigate(ScreenMode next)
        {
            if ((next == ScreenMode.Computer || next == ScreenMode.Card || next == ScreenMode.Results) && !floor.NearComputer)
            {
                status = "Карточки и данные доступны только за компьютером.";
                return;
            }
            if (next == ScreenMode.Marking && floor.NearbyStation != ShopFloor.Workstation.Marking) return;
            if (next == ScreenMode.Packaging && floor.NearbyStation != ShopFloor.Workstation.Packaging) return;
            if (next == ScreenMode.Delivery && floor.NearbyStation != ShopFloor.Workstation.Delivery) return;
            page = next;
            floor.Walking = next == ScreenMode.Floor;
            scroll = Vector2.zero;
        }

        private void SelectCard(int index)
        {
            selected = (index + state.cards.Length) % state.cards.Length;
            draft = state.cards[selected].description;
            preview = null;
        }

        private void Interact()
        {
            switch (floor.NearbyStation)
            {
                case ShopFloor.Workstation.Computer:
                    Navigate(ScreenMode.Computer);
                    break;
                case ShopFloor.Workstation.Marking:
                    Navigate(ScreenMode.Marking);
                    break;
                case ShopFloor.Workstation.Packaging:
                    Navigate(ScreenMode.Packaging);
                    break;
                case ShopFloor.Workstation.Delivery:
                    Navigate(ScreenMode.Delivery);
                    break;
                case ShopFloor.Workstation.Exit:
                    Launch(EndDay);
                    break;
            }
        }

        private void Update()
        {
            UpdateDeliverySchedule();
            productGenerator.Tick(Time.time);
            if (busy || state == null) return;
            if (page == ScreenMode.Floor && Input.GetKeyDown(KeyCode.E)) Interact();
            else if (page != ScreenMode.Start && Input.GetKeyDown(KeyCode.Escape))
                Navigate(page == ScreenMode.Floor ? ScreenMode.Start : ScreenMode.Floor);
        }

        private void UpdateDeliverySchedule()
        {
            float now = Time.time;
            if (!deliveryWindowOpen && now >= nextDeliveryAt)
            {
                deliveryWindowOpen = true;
                deliveryClosesAt = now + DeliveryWindowDuration;
                nextDeliveryAt += DeliveryInterval;
                status = "Окно доставки открыто на 45 секунд.";
            }
            else if (deliveryWindowOpen && now >= deliveryClosesAt)
            {
                deliveryWindowOpen = false;
                status = "Окно доставки закрыто. Следующее откроется по расписанию.";
            }
        }

        private void MarkItem()
        {
            if (itemsAwaitingMark <= 0)
            {
                status = "Все товары текущей партии уже промаркированы.";
                return;
            }
            itemsAwaitingMark--;
            itemsAwaitingPack++;
            markingCode = "046" + UnityEngine.Random.Range(100000000, 999999999).ToString();
            status = "Код маркировки добавлен. Товар передан на упаковку.";
        }

        private void PackItem()
        {
            GeneratedProduct generated = productGenerator.TakeForPackaging();
            if (generated != null)
            {
                ordersReady++;
                status = generated + " автоматически сформирован и упакован.";
                return;
            }
            if (itemsAwaitingPack <= 0)
            {
                status = "На стойке нет товаров для упаковки.";
                return;
            }
            itemsAwaitingPack--;
            ordersReady++;
            status = "Товар упакован и ожидает ближайшее окно доставки.";
        }

        private void DeliverOrders()
        {
            if (!deliveryWindowOpen)
            {
                status = "Окно выдачи закрыто. Передача выполняется по расписанию раз в 5 минут.";
                return;
            }
            if (ordersReady <= 0)
            {
                status = "Нет подготовленных заказов для передачи.";
                return;
            }
            ordersDelivered += ordersReady;
            ordersReady = 0;
            status = "Заказы переданы курьеру.";
        }

        private async Task AnalyzeDraft()
        {
            if (!floor.NearComputer || page != ScreenMode.Card)
            {
                status = "Прогноз карточки доступен только за компьютером.";
                return;
            }
            Card card = state.cards[selected];
            int oldMissing = rules.Missing(card.category,card.description).Length;
            int newMissing = rules.Missing(card.category,draft).Length;
            double quality = rules.Quality(state.cards) + (oldMissing-newMissing)/(3d*state.cards.Length);
            var query = new PreviewQuery(card,draft,state.day+1,state.rating,Math.Min(1,Math.Max(0,quality)));
            preview = await api.Analyze(query,lifetime.Token);
            status = "Прогноз для текущего черновика.";
        }

        private async Task SaveCard()
        {
            if (!floor.NearComputer || page != ScreenMode.Card)
            {
                status = "Редактирование карточки доступно только за компьютером.";
                return;
            }
            await Task.Run(() => repository.Edit(state.cards[selected].id,draft),lifetime.Token);
            await Refresh();
            SelectCard(selected);
            status = "Изменение сохранено в журнале текущего дня.";
        }

        private async Task EndDay()
        {
            if (!floor.NearExit)
            {
                status = "Завершить день можно только у двери выхода.";
                return;
            }
            ShopState before = state;
            DayScore result = await Task.Run(() => repository.CloseDay(before),lifetime.Token);
            await Refresh();
            string json = await Task.Run(() => postgres.Sql("SELECT payload::text FROM rating WHERE day=" + result.day),lifetime.Token);
            var report = JsonUtility.FromJson<DayReport>(json);
            lastDay = string.Format("День {0}    Рейтинг {1:F3} → {2:F3}\nПолнота {3:P0}    Отзывы: {4}",
                result.day,before.rating,result.rating,rules.Quality(report.cards),
                report.reviews==0 ? "за день нет отзывов" : report.positive+" положительных из "+report.reviews);
            Navigate(ScreenMode.Floor);
            status = "Рабочий день завершен. Итоги и обмен данными доступны за компьютером.";
        }

        private void OnGUI()
        {
            if (art && art.interfaceSkin) GUI.skin = art.interfaceSkin;
            float scale = Mathf.Min(Screen.width/800f,Screen.height/580f);
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale,scale,1));
            float width = Screen.width/scale, height = Screen.height/scale;
            bool compact = page == ScreenMode.Floor;
            var rect = compact ? new Rect(16,16,280,Mathf.Min(height-32,205)) :
                new Rect((width-680)/2,(height-510)/2,680,510);
            if (!compact && art && art.menuBackground) GUI.DrawTexture(rect,art.menuBackground,ScaleMode.StretchToFill);
            using (new GUILayout.AreaScope(rect, GUIContent.none, GUI.skin.window))
            using (var viewport = new GUILayout.ScrollViewScope(scroll, false, true))
            {
                scroll = viewport.scrollPosition;
                bool enabled = GUI.enabled;
                try
                {
                    GUI.enabled = enabled && !busy;
                    DrawPage();
                }
                finally { GUI.enabled = enabled; }
            }
        }

        private void DrawPage()
        {
            switch(page)
            {
                case ScreenMode.Start:
                    GUILayout.Label("<b>МАГАЗИН   /   Симулятор продавца</b>");
                    GUILayout.Space(14);
                    if (state != null)
                    {
                        GUILayout.Label("Рабочее помещение магазина. Данные каталога доступны на компьютере.");
                        if (GUILayout.Button(state.day==0 ? "Войти в магазин" : "Продолжить игру")) Navigate(ScreenMode.Floor);
                    }
                    else if (GUILayout.Button("Открыть локальное хранилище")) Launch(OpenStore);
                    break;
                case ScreenMode.Floor:
                    GUILayout.Label($"<b>Магазин · день {state.day+1}</b>");
                    GUILayout.Label("WASD/стрелки — ходьба. E — действие.");
                    DrawNearbyAction();
                    if (GUILayout.Button("Главное меню")) Navigate(ScreenMode.Start);
                    break;
                case ScreenMode.Computer: DrawComputer(); break;
                case ScreenMode.Card: DrawCard(); break;
                case ScreenMode.Results: DrawResults(); break;
                case ScreenMode.Marking: DrawMarking(); break;
                case ScreenMode.Packaging: DrawPackaging(); break;
                case ScreenMode.Delivery: DrawDelivery(); break;
            }
            GUILayout.Space(12);
            if (state != null && (page == ScreenMode.Computer || page == ScreenMode.Results))
                GUILayout.Label("В очереди отправки: " + state.pending);
            GUILayout.Label(status);
        }

        private void DrawNearbyAction()
        {
            string action = null;
            switch (floor.NearbyStation)
            {
                case ShopFloor.Workstation.Computer: action = "Компьютер [E]"; break;
                case ShopFloor.Workstation.Marking: action = "Маркировка [E]"; break;
                case ShopFloor.Workstation.Packaging: action = "Упаковка [E]"; break;
                case ShopFloor.Workstation.Delivery: action = "Окно доставки [E]"; break;
                case ShopFloor.Workstation.Exit: action = "Выход: завершить день [E]"; break;
            }
            if (!string.IsNullOrEmpty(action) && GUILayout.Button(action)) Interact();
            else GUILayout.Label("Подойдите к цветной площадке.");
        }

        private void DrawComputer()
        {
            GUILayout.Label("<b>Рабочий компьютер</b>");
            GUILayout.Label("Редактирование товарных карточек, прогнозы и обмен данными выполняются в этой зоне.");
            GUILayout.Label("Новые товары поступают на компьютер автоматически: " + productGenerator.ComputerCount
                + " ожидают обработки; уже на стойке упаковки: " + productGenerator.PackagingCount + ".");
            if (GUILayout.Button("Открыть каталог товаров"))
            {
                SelectCard(selected);
                Navigate(ScreenMode.Card);
            }
            if (GUILayout.Button("Итоги и данные магазина")) Navigate(ScreenMode.Results);
            if (state.pending > 0 && GUILayout.Button("Синхронизировать сохраненные дни")) Launch(Sync);
            if (GUILayout.Button("Вернуться в помещение")) Navigate(ScreenMode.Floor);
        }

        private void DrawMarking()
        {
            GUILayout.Label("<b>Стойка маркировки «Честный знак»</b>");
            GUILayout.Label("Партия без маркировки: " + itemsAwaitingMark + " товаров.");
            GUILayout.Label("Считанный код: " + markingCode);
            if (GUILayout.Button("Добавить маркировку товару")) MarkItem();
            if (GUILayout.Button("Вернуться в помещение")) Navigate(ScreenMode.Floor);
        }

        private void DrawPackaging()
        {
            GUILayout.Label("<b>Упаковочный стол</b>");
            GUILayout.Label("Автоматически сформировано для упаковки: " + productGenerator.PackagingCount + ".");
            if (productGenerator.NextAtPackaging != null)
                GUILayout.Label("Следующий товар: " + productGenerator.NextAtPackaging);
            GUILayout.Label("Промаркировано вручную: " + itemsAwaitingPack + ".");
            GUILayout.Label("Готовых заказов у окна: " + ordersReady + ".");
            if (GUILayout.Button("Упаковать следующий товар")) PackItem();
            if (GUILayout.Button("Вернуться в помещение")) Navigate(ScreenMode.Floor);
        }

        private void DrawDelivery()
        {
            GUILayout.Label("<b>Окно выдачи в доставку</b>");
            GUILayout.Label(deliveryWindowOpen
                ? "Окно открыто. До закрытия: " + FormatSeconds(deliveryClosesAt - Time.time)
                : "Окно закрыто. До следующей выдачи: " + FormatSeconds(nextDeliveryAt - Time.time));
            GUILayout.Label("Готовых заказов: " + ordersReady + "    Передано курьерам: " + ordersDelivered);
            GUI.enabled = deliveryWindowOpen && ordersReady > 0 && !busy;
            if (GUILayout.Button("Передать готовые заказы в доставку")) DeliverOrders();
            GUI.enabled = !busy;
            if (GUILayout.Button("Вернуться в помещение")) Navigate(ScreenMode.Floor);
        }

        private static string FormatSeconds(float seconds)
        {
            int remaining = Mathf.Max(0, Mathf.CeilToInt(seconds));
            return string.Format("{0:00}:{1:00}", remaining / 60, remaining % 60);
        }

        private void DrawCard()
        {
            Card card=state.cards[selected];
            GUILayout.Label($"<b>Карточка {card.id} из {state.cards.Length}   /   {card.category}</b>");
            using (new GUILayout.HorizontalScope())
            {
                if (GUILayout.Button("← Предыдущая")) SelectCard(selected-1);
                if (GUILayout.Button("Следующая →")) SelectCard(selected+1);
            }
            GUILayout.Label("Описание товара");
            string edited=GUILayout.TextArea(draft,600,GUILayout.MinHeight(64));
            if (edited!=draft) { draft=edited; preview=null; }
            string[] missing=rules.Missing(state.cards[selected].category,draft);
            GUILayout.Label("Найдено признаков: "+(3-missing.Length)+" из 3.  Осталось: "+
                            (missing.Length==0?"все заполнено":string.Join(", ",missing)));
            if (GUILayout.Button("Прогноз сервиса ML"))
                Launch(AnalyzeDraft);
            if (preview!=null) GUILayout.Label($"Оценка нейросети: {preview.expected_filled:F2} из 3. Прогноз спроса: {preview.forecast:F1} ед. за день.\nРейтинг по регрессии при отсутствии новых отзывов: {preview.projected_rating:F3}.");
            if (GUILayout.Button("Сохранить описание")) Launch(SaveCard);
            if (GUILayout.Button("Вернуться к компьютеру")) Navigate(ScreenMode.Computer);
        }

        private void DrawResults()
        {
            GUILayout.Label("<b>Итоги магазина</b>");
            GUILayout.Label("Каталог сохранений: "+root);
            GUILayout.Label(lastDay.Length>0 ? lastDay : $"Последний завершенный день: {state.day}. Рейтинг: {state.rating:F3}");
            if (GUILayout.Button("Отправить сохраненные дни")) Launch(Sync);
            if (GUILayout.Button("Получить историю с сервера"))
                Launch(async () => { history=await api.History(state.shop,lifetime.Token); status="История получена."; });
            if (history!=null)
                foreach(var d in history.days.Take(7)) GUILayout.Label($"День {d.day}    {d.rating:F3}");
            if (state.day>0 && state.pending==0 && GUILayout.Button("Измерить задержки чтения (5 серий)"))
                Launch(async () => { string file=await new ReadExperiment(api,repository).Run(state,root,lifetime.Token);
                                     status="Результаты: "+file; });
            if (GUILayout.Button("Вернуться к компьютеру")) Navigate(ScreenMode.Computer);
        }

        private void OnDestroy()
        {
            lifetime.Cancel();
            api?.Dispose();
            postgres?.Dispose();
        }
    }
}
