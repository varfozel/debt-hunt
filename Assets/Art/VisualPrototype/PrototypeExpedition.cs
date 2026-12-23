using Mirror;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DebtHunt.Art
{
    internal static class PrototypeExpedition
    {
        public static GameObject CreateWorld(PrototypeLocalSession session, bool coop)
        {
            var host = new GameObject("Expedition");
            host.SetActive(false);
            host.AddComponent<NetworkIdentity>();
            host.AddComponent<DayNightCycle>().CaptureSceneDay(session.transform.Find("Lighting/Warm_Sun").GetComponent<Light>());
            host.AddComponent<GameManager>();
            if (coop)
            {
                var trade = host.AddComponent<PrototypeTrade>();
                if (NetworkServer.active) trade.weatherSeed = session.weatherSeed;
            }
            host.SetActive(true);
            return host;
        }

        public static void Begin(PrototypeLocalSession session)
        {
            var world = session.transform;
            var room = world.Find("Boreal_Generated/Ranger quarters");
            var bench = room ? room.Find("RepairBench") : null;
            var table = room ? room.Find("TrestleTable") : null;
            if (!bench || !table)
            {
                Debug.LogError("Missing cabin furniture. Rebuild the visual prototype.", session);
                return;
            }
            var manager = GameManager.Instance;
            if (!manager) manager = CreateWorld(session,false).GetComponent<GameManager>();

            var survival = session.gameObject.AddComponent<PrototypeSurvival>();
            survival.Setup(session, manager, room);

            // A small margin makes the full tabletop targetable even on slatted meshes.
            var sale = Counter(bench, "Sell inventory");
            var ledger = Counter(table, "Debt ledger");
            if (manager.TryGetComponent<PrototypeTrade>(out var trade))
            {
                trade.bench = sale.transform;
                trade.ledger = ledger.transform;
                trade.sales = manager.gameObject.AddComponent<LootDropZone>();
                sale.AddComponent<TradeCounter>().world = trade;
                var payment = ledger.AddComponent<TradeCounter>();
                payment.world = trade;
                payment.ledger = true;
            }
            else
            {
                sale.AddComponent<LootDropZone>();
                ledger.SetActive(false);
                ledger.AddComponent<NetworkIdentity>();
                ledger.AddComponent<BaseTerminal>();
                ledger.SetActive(true);
            }
            if (!NetworkClient.active || NetworkServer.active) Populate(session);
            BuildHud(session.transform, session.player, manager, survival);
        }

        static void Populate(PrototypeLocalSession session)
        {
            var terrain = session.terrain;
            var scale = terrain.terrainData.size.x / 100f;
            void Place(LootItem prefab, Vector2 point)
            {
                var p = new Vector3(point.x, 0, point.y) * scale;
                p.y = terrain.SampleHeight(p) + terrain.transform.position.y;
                var rotation = Quaternion.Euler(0, point.y * 31, 0);
                var item = Object.Instantiate(prefab, p, rotation);
                var collider = item.GetComponent<Collider>();
                item.transform.position += Vector3.up * (p.y - collider.bounds.min.y + .008f);
                if (NetworkServer.active) NetworkServer.Spawn(item.gameObject);
            }
            foreach (var pickup in session.pickups)
            {
                if (!pickup.prefab) continue;
                Place(pickup.prefab,pickup.point);
                // Reserve enough value for a four-player debt even if teammates join late.
                if (NetworkServer.active && pickup.prefab.Value >= 300)
                    Place(pickup.prefab,pickup.point + new Vector2(.85f,1.4f));
            }
        }

        static GameObject Counter(Transform furniture, string label)
        {
            var counter = new GameObject(label);
            counter.transform.SetParent(furniture, false);
            var box = counter.AddComponent<BoxCollider>();
            var bounds = furniture.GetComponent<MeshFilter>().sharedMesh.bounds;
            box.center = bounds.center;
            box.size = bounds.size + Vector3.one * .025f;
            box.isTrigger = true;
            return counter;
        }

        internal static void BuildHud(Transform owner, PlayerController player, GameManager manager=null, PrototypeSurvival survival=null)
        {
            var canvas = new GameObject("Expedition HUD", typeof(Canvas), typeof(CanvasScaler));
            canvas.transform.SetParent(owner, false);
            canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1600, 900);
            scaler.matchWidthOrHeight = .5f;
            var font = Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF Dynamic");
            var ink = new Color(.035f,.073f,.082f,.89f);
            var amber = new Color(1,.78f,.46f);

            RectTransform Rect(Transform parent, string name, float x, float y, float w, float h, float anchor=.5f)
            {
                var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
                rect.SetParent(parent, false);
                rect.anchorMin = rect.anchorMax = new Vector2(.5f, anchor);
                rect.sizeDelta = new Vector2(w,h);
                rect.anchoredPosition = new Vector2(x,y);
                return rect;
            }

            Image Panel(RectTransform rect)
            {
                var image = rect.gameObject.AddComponent<Image>();
                image.color = ink;
                image.raycastTarget = false;
                return image;
            }

            TextMeshProUGUI Label(RectTransform rect, string text, int size)
            {
                var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
                if (font) label.font = font;
                label.fontSize = size;
                label.alignment = TextAlignmentOptions.Center;
                label.raycastTarget = false;
                label.text = text;
                return label;
            }

            var root = canvas.transform;
            TextMeshProUGUI balance = null;
            if (manager)
            {
                var top = Rect(root,"Account",0,-47,720,72,1);
                Panel(top);
                balance = Label(Rect(top,"Balance",0,14,700,30),"",22);
                if (survival)
                {
                    var strip = Rect(root,"Survival",0,-105,720,36,1);
                    Panel(strip);
                    survival.status = Label(Rect(strip,"Conditions",0,0,710,34),"",17);
                }
                var hint = Label(Rect(top,"Objective",0,-15,704,28),"",17);
                hint.color = amber;
                void Objective(int cash, int debt)
                {
                    if (!survival && !manager.IsDebtPaid)
                    {
                        hint.text = "E — взаємодія   /   Продаж на верстаку   /   Сплата боргу за столом   /   F10 — меню";
                        return;
                    }
                    hint.text = manager.IsDebtPaid ? "Експедицію завершено. Борг погашено." :
                        cash >= debt ? "Хатина  /  Наведіть приціл на обідній стіл і натисніть E, щоб сплатити борг." :
                        "Зберіть лут уздовж дороги. На розвилці праворуч — хатина. Продаж на верстаку.";
                }
                manager.OnEconomyChanged += Objective;
                Objective(manager.CurrentMoney, manager.TargetDebt);
            }

            var slots = new Image[PlayerInventory.SlotCount];
            var names = new TextMeshProUGUI[slots.Length];
            var values = new TextMeshProUGUI[slots.Length];
            for (int i=0; i<slots.Length; i++)
            {
                var cell = Rect(root,"Slot "+(i+1),(i-(slots.Length-1)*.5f)*206,61,200,65,0);
                slots[i] = Panel(cell);
                Label(Rect(cell,"Key",-86,0,24,30),(i+1).ToString(),16);
                names[i] = Label(Rect(cell,"Item",9,12,177,30),"",17);
                values[i] = Label(Rect(cell,"Value",9,-13,177,23),"",15);
            }
            var hud = canvas.AddComponent<GameHUD>();
            hud.ConfigureEconomyView(balance,slots,names,values);
            if (manager && !survival)
            {
                var strip = Rect(root,"Campaign",0,-105,640,36,1);
                Panel(strip);
                var hearts = new Image[player.GetComponent<PlayerHealth>().MaxHearts];
                for (int i=0;i<hearts.Length;i++)
                    hearts[i] = Panel(Rect(strip,"Health "+i,222+32*i,0,26,12));
                hud.ConfigureCampaignView(Label(Rect(strip,"Phase",-175,0,272,32),"",17),
                    Label(Rect(strip,"Remaining",76,0,218,32),"",17),hearts);
            }
            Panel(Rect(root,"Aim",0,0,5,5)).color = Color.white;
            var prompt = Label(Rect(root,"Interact",0,-62,920,58),"",21);
            prompt.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(1,-2);
            var ui = canvas.AddComponent<InteractionUI>();
            ui.BindPrompt(prompt);
            player.GetComponent<PlayerInteraction>().SetInteractionUI(ui);
        }
    }
}
