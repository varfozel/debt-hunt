using System;
using System.Collections.Generic;
using System.Linq;
using Mirror;
using UnityEngine;
using Kind=DebtHunt.World.WorldPoi.Kind;
using UseType=DebtHunt.World.WorldDevice.Action;

namespace DebtHunt.World
{
    // What a thing says to the one who looks at it, and small services for the scenery.
    public sealed partial class CampaignState
    {
        internal IEnumerable<string> LevelIds => levels.Keys;
        internal void PathsChanged() => DoorChangedFrame=Time.frameCount;

        // The mast carries the radios until the evening of the day it announced.
        internal bool RadioOnAir => clock && Level(Key(Kind.Radio,"mast"))>=clock.CurrentDay;

        // --- prompts --------------------------------------------------------------------------

        WorldDevice asked;
        float askedAt=-1;
        string answer="";

        // The look at a thing is asked every frame, the text is built eight times a second.
        internal string Prompt(WorldDevice device)
        {
            if(device==asked && Time.unscaledTime<askedAt+.12f) return answer;
            asked=device;
            askedAt=Time.unscaledTime;
            return answer=Describe(device) ?? "";
        }

        string Describe(WorldDevice device)
        {
            var inv=PlayerInventory.LocalInventory;
            if(!inv || !game || !clock) return "";
            var held=inv.SelectedItem;
            string id=device.id;
            int tank=Mathf.CeilToInt(Level(Fuel));
            switch(device.action)
            {
                case UseType.Payment:
                    if(game.IsDebtPaid) return "Борг сплачено";
                    if(PayAmount<=0) return "Каса порожня. Здобич продають на верстаку";
                    return DueNow>0 ? $"[E] Внести {PayAmount} $. До {VisitDay}-го дня треба ще {DueNow} $" :
                        $"[E] Внести наперед {PayAmount} $. Залишок боргу {StillOwed} $";

                case UseType.Sale:
                {
                    int sum=Offered(inv,false,out bool all)+(all ? CartWorth(inv.transform.position) : 0);
                    if(sum<=0) return "Верстак. Тут продають здобич";
                    if(all) return $"[E] Продати все: {sum} $";
                    return $"[E] Продати {Named(Clean(held))}: {sum} ${(Is(held,DoubleToday) ? ", сьогодні вдвічі дорожче" : "")}";
                }

                case UseType.Buyer:
                {
                    int sum=Offered(inv,true,out bool all);
                    return sum<=0 ? "Перекупник. Бере все за пів ціни" : all ? $"[E] Віддати все за {sum} $" : $"[E] Віддати за {sum} $";
                }

                case UseType.Door:
                    if(On(id+"/broken")) return "Двері вибиті. Полагодять на світанку";
                    if(device.opened) return "[E] Зачинити";
                    if(On(id+"/prop")) return "[E] Відчинити. Двері підперті";
                    return Is(held,"Loot_ScrapMetal") ? "[E] Підперти двері металобрухтом" : "[E] Відчинити";

                case UseType.Chest: return device.opened ? "Порожньо" : "[E] Відкрити ящик";

                case UseType.Generator:
                    if(held is CanisterItem) return fuelShown>CampaignRules.TankSize-10 ? $"Бак повний: {tank} %" : $"[E] Залити каністру. У баку {tank} %";
                    if(Is(held,"Loot_CopperCoil") && !On(Coil)) return "[E] Вставити котушку. Їстиме вдвічі менше пального";
                    if(On(Power)) return $"[E] Заглушити генератор. У баку {tank} %";
                    return tank<=0 ? "Бак порожній. Потрібна каністра" : $"[E] Завести генератор. У баку {tank} %";

                case UseType.Shop: return "[E] Рація: замовити припаси";
                case UseType.Map: return "[E] Подивитись на мапу";
                case UseType.Note: return On("note/"+Number(id)) ? "[E] Перечитати записку" : "[E] Прочитати записку";

                case UseType.Stove:
                {
                    int need=CampaignRules.MushroomsPerBrew-(CampaignProfile.Chosen==Perk.Herbalist ? 1 : 0),have=inv.CountUnits("forest_mushroom");
                    if(have<need) return $"Піч. На відвар треба грибів: {need}, у тебе {have}";
                    return Bite(inv)>0 ? "[E] Зварити відвар і загоїти укус" : "[E] Зварити відвар. Повертає серце";
                }

                case UseType.Collector:
                    if(Is(held,"Loot_GoldBar")) return $"[E] Віддати злиток. Зарахує {CampaignRules.GoldCredit} $";
                    if(DueNow<=0) return "Колектор. Сьогодні ти йому нічого не винен";
                    return PayAmount>0 ? $"[E] Заплатити {PayAmount} $. Він чекає {DueNow} $" : $"Він чекає {DueNow} $. Каса порожня";

                case UseType.Saw:
                    if(On(id)) return "Пила працює";
                    if(On(Key(Kind.Sawmill,"done"))) return "На сьогодні все розпиляно";
                    return held is CanisterItem ? $"[E] Залити каністру й запустити. Дадуть {CampaignRules.SawPay} $, почує весь ліс" :
                        "Пилорама. Потрібна каністра";

                case UseType.Fire:
                    if(On(id)) return "Вогнище горить";
                    if(World==WorldCondition.Downpour) return "Дрова мокрі наскрізь";
                    return On(Key(Kind.Camp,"burnt")) ? "Хмизу на сьогодні більше немає" : "[E] Розпалити вогнище. Видно здалеку";

                case UseType.Kitchen:
                    if(On(Key(Kind.Settlement,"cooked"))) return "Пайки на сьогодні закінчились";
                    var health=inv.GetComponent<PlayerHealth>();
                    return health.CurrentHearts<health.MaxHearts ? "[E] Поїсти. Повертає серце" : "Пайки для поранених";

                case UseType.Cart:
                    if(CartTaken) return CartPuller==inv.transform ? "[E] Відпустити візок" : "Візок уже тягнуть";
                    if(held && held.StackCount<2 && CargoCount<CartSize) return $"[E] Покласти на візок {Named(Clean(held))} ({CargoCount} з {CartSize})";
                    if(held) return CargoCount<CartSize ? "Гриби краще нести в кишені" : "Візок повний. Щоб тягнути, звільни руки";
                    return CargoCount>0 ? $"[E] Тягнути візок ({CargoCount} з {CartSize}). R знімає річ" : "[E] Тягнути візок";

                case UseType.Axe: return "[E] Взяти сокиру";

                case UseType.Freight:
                    if(On(id)) return "Контейнер порожній";
                    return Is(held,"Loot_OldTools") ? "[E] Зламати пломбу. Інструменти не вціліють" :
                        held is AxeItem ? "[E] Зламати пломбу. Сокира не вціліє" :
                        "Запечатано. Потрібні інструменти або сокира";

                case UseType.Mast:
                    if((int)Level(id)==clock.CurrentDay+1) return "Щогла працює";
                    return Is(held,"Loot_CopperCoil") ? "[E] Замінити обмотку" : "Обмотка згоріла. Потрібна мідна котушка";

                case UseType.Truck:
                {
                    if(On(id+"/run")) return "Двигун прогрівається. Тримайтесь поруч";
                    string part=PartOf(held);
                    if(part!=null && !On(id+"/"+part)) return $"[E] Поставити {Named(Clean(held))}";
                    string need=Missing(id);
                    return need.Length>0 ? "Вантажівка. Бракує: "+need : "[E] Завести й поїхати. Усі мають бути поруч";
                }

                case UseType.LadderUp: return "[E] Вилізти на вежу";
                case UseType.LadderDown: return "[E] Спуститись";
                case UseType.Lamp: return On(id) ? "[E] Загасити лампу" : "[E] Засвітити лампу. Видно звідусіль";
                default: return "";
            }
        }

        float fuelShown => ownsCampaign ? fuel : Level(Fuel);
        static string Clean(LootItem item) => item.name.Replace("(Clone)","");

        int CartWorth(Vector3 bench)
        {
            var t=scenery.Cart;
            if(!t || CargoCount==0 || Vector3.Distance(t.position,bench)>13) return 0;
            int sum=0;
            foreach(string name in Word("cart").Split(';'))
                if(prefabs.TryGetValue(name,out var model) && model.CanBeSold) sum+=model.Value*(name==DoubleToday ? 2 : 1);
            return sum;
        }

        // --- services for the scenery -------------------------------------------------------------

        // Without a collider of its own a thing gets a box around what can be seen.
        internal static void Cover(GameObject target)
        {
            var box=target.AddComponent<BoxCollider>();
            box.isTrigger=true;
            var bounds=CampaignScenery.LocalBounds(target.transform);
            box.center=bounds.center;
            box.size=bounds.size+Vector3.one*.08f;
        }

        // What an item looks like, for the boards of the cart.
        internal GameObject Look(string prefab)
        {
            if(!prefabs.TryGetValue(prefab,out var model)) return null;
            var visual=model.transform.Find("Visual");
            return visual ? visual.gameObject : null;
        }

        // The wolf touched the live wire: everyone sees it, the generator pays for it.
        internal void Zapped(Vector3 at)
        {
            Sound("zap",at+Vector3.up,1,90);
            fuel=Mathf.Max(0,fuel-2.5f);
            if(isServer) RpcZap(at);
            else scenery.Zap(at);
        }
        [ClientRpc] void RpcZap(Vector3 at) { if(scenery) scenery.Zap(at); }

        // One piece out of a stack, with a number of its own so that a saved game remembers it.
        internal LootItem Split(LootItem source,Vector3 at)
        {
            var floor=Physics.Raycast(at+Vector3.up*.3f,Vector3.down,out var hit,30,~0,QueryTriggerInteraction.Ignore) ? hit.point : at;
            return Give(Clean(source),floor);
        }
    }
}
