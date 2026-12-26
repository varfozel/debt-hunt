using System.Collections.Generic;
using UnityEngine;

namespace DebtHunt.World
{
    // Who takes the heavy things away: the buyer's van by day, only so many of them, and the collector when the cash is short.
    public sealed partial class CampaignState
    {
        // Kept as day and number, so nothing has to be wiped at dawn.
        const string VanLoad="van",GaveKey="gave";
        int VanTaken => (int)Level(VanLoad)/100==clock.CurrentDay ? (int)Level(VanLoad)%100 : 0;

        // How many more heavy pieces he takes today. Nobody drives out here at night.
        internal int VanRoom => !clock || clock.IsNight ? 0 : Mathf.Max(0,CampaignRules.VanHolds(clock.CurrentDay,crew)-VanTaken);

        internal bool VanFits(string prefab) => VanRoom>=CampaignRules.VanPlaces(prefab);

        // Server or solo: one more goes in. False: he takes none.
        internal bool TakeInVan(string prefab="")
        {
            if(!ownsCampaign || !VanFits(prefab)) return false;
            SetLevel(VanLoad,clock.CurrentDay*100+VanTaken+CampaignRules.VanPlaces(prefab));
            return true;
        }
        // Why he does not take this one.
        internal string VanWhy(string prefab)
        {
            if(VanRoom<=0) return VanShut;
            int all=CampaignRules.VanHolds(clock.CurrentDay,crew),need=CampaignRules.VanPlaces(prefab);
            return (all<need ? $"The van takes {Few(all)} today" : $"The van has room for {Few(VanRoom)} more today")+$". T{Named(prefab).Substring(1)} needs {Few(need)} places.";
        }
        static string Few(int n) => n switch {1 => "one", 2 => "two", 3 => "three", _ => n.ToString()};
        internal string VanShut => clock.IsNight ? "Nobody drives out here at night." : "The van is full. He comes again tomorrow.";

        // --- the collector takes goods ------------------------------------------------------------------------

        struct Pledge { public string word; public Vector3 at; public int price; }

        // What is mended and stands inside the fence: on the floor, on the cart, on the bench.
        List<Pledge> Pledges()
        {
            var all=new List<Pledge>();
            void Add(string word,Vector3 at)
            {
                string prefab=Loaded(word,out int mended);
                CampaignRules.Unpack(mended,out int done,out _,out int cracks);
                if(CampaignRules.CraftOf(prefab)==CampaignRules.Craft.None || done<CampaignRules.Whole || cracks>1) return;
                all.Add(new Pledge {word=word,at=at,price=Price(prefab,mended)});
            }
            foreach(var item in LootItem.All)
                if(item && !item.IsInInventory && Fenced(item.transform.position)) Add(Written(item.Prefab,item.mended),item.transform.position);
            if(CartHome && Word("cart").Length>0) foreach(string word in Word("cart").Split(';')) Add(word,scenery.Cart.position);
            if(Word(OnBench).Length>0 && devices.TryGetValue(Home.Socket("sale"),out var table)) Add(Word(OnBench),table.transform.position);
            return all;
        }

        // The cheapest of them that cover this sum. Empty: they do not.
        List<Pledge> Covering(int missing)
        {
            var all=Pledges();
            var set=new List<Pledge>();
            foreach(int i in CampaignRules.Cover(all.ConvertAll(p=>p.price),missing)) set.Add(all[i]);
            return set;
        }

        static string Words(List<Pledge> set) => string.Join(";",set.ConvertAll(p=>p.word));

        // He takes them at the price of the day. What is over stays in the cash box.
        int TakeMended(int missing)
        {
            int sum=0;
            var given=new List<Pledge>();
            foreach(var one in Covering(missing))
            {
                if(!Remove(one.word,one.at)) continue;
                sum+=one.price;
                given.Add(one);
            }
            if(sum==0) return 0;
            SetWord(GaveKey,Words(given));
            Say($"You were ${missing} short. The collector took {Things(Word(GaveKey))} for ${sum}.",10);
            return sum;
        }

        // For the card of the morning, before he comes and after.
        string Taken()
        {
            if(Word(GaveKey).Length>0) return $"\nThe collector took {Things(Word(GaveKey))} as payment.";
            int missing=DueNow-game.CurrentMoney;
            if(!CollectorHere || missing<=0) return "";
            var set=Covering(missing);
            return set.Count==0 ? "" : $"\nThe cash is short. The collector will take {Things(Words(set))} for it.";
        }
    }
}
