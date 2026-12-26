using System;
using System.Collections.Generic;
using System.Linq;
using Mirror;
using UnityEngine;

namespace DebtHunt.World
{
    // Names, what everyone did, and the card at the end.
    public sealed partial class CampaignState
    {
        public readonly SyncDictionary<string,string> said=new();
        readonly Dictionary<string,string> words=new();
        internal string Word(string id) => (isServer || !Networked ? words : (IDictionary<string,string>)said).TryGetValue(id,out var v) && v!=null ? v : "";

        void SetWord(string id,string text)
        {
            if(Word(id)==text) return;
            words[id]=text;
            if(isServer) said[id]=text;
            dirty=true;
        }

        [Serializable] public sealed class Deeds
        {
            public string key="",name="";
            public float noise,walked;
            public int gold,bites,deaths;
        }

        readonly Dictionary<PlayerController,Vector3> trail=new();

        Deeds DeedsOf(PlayerController p)
        {
            string key=players.FirstOrDefault(x=>x.Value==p).Key;
            if(key==null) return null;
            var d=data.deeds.Find(x=>x.key==key);
            if(d==null) data.deeds.Add(d=new Deeds {key=key});
            d.name=NameOf(p.gameObject);
            return d;
        }

        void Track(GameObject actor,float noise=0,int gold=0,int bites=0,int deaths=0)
        {
            var d=actor && actor.TryGetComponent<PlayerController>(out var p) ? DeedsOf(p) : null;
            if(d==null) return;
            d.noise+=noise;
            d.gold+=gold;
            d.bites+=bites;
            d.deaths+=deaths;
        }

        // The word stays when he leaves the game, so his bag keeps its name.
        internal string NameOf(uint netId) => Word("name/"+netId);

        internal string NameOf(GameObject actor)
        {
            if(!actor || !actor.TryGetComponent<NetworkIdentity>(out var id)) return "Debtor";
            string name=Word("name/"+id.netId);
            return name.Length>0 ? name : "Debtor";
        }

        void Introduce(PlayerController p,string name)
        {
            name=new string((name??"").Where(c=>!char.IsControl(c) && c!='<' && c!='>').Take(16).ToArray()).Trim();
            if(name.Length==0) name=players.Count<2 ? "Debtor" : "Debtor "+players.Count;
            // The game itself marks things under these names, see CampaignHud.Pin.
            else if(name is HudWords.Beast or HudWords.Crate or HudWords.Crows) name+=" "+Mathf.Max(1,players.Count);
            SetWord("name/"+p.netId,name);
        }

        float walkCheck;
        void Follow(float dt)
        {
            if((walkCheck-=dt)>0) return;
            walkCheck=1;
            foreach(var p in players.Values)
            {
                if(!p) continue;
                if(trail.TryGetValue(p,out var last) && DeedsOf(p) is Deeds d)
                {
                    float step=Vector3.Distance(last,p.transform.position);
                    if(step<14) d.walked+=step;
                    if(step>.4f) d.noise+=step>5 ? 14 : step>2.4f ? 6 : 1;
                }
                trail[p]=p.transform.position;
            }
        }

        void Fell(PlayerHealth victim)
        {
            data.deaths++;
            Track(victim.gameObject,deaths:1);
            // After the last morning there is no dawn that brings anybody back. In the last hunt the rangers come by themselves.
            bool dawn=game.CurrentRunState==GameManager.RunState.Playing && clock.CurrentDay<CampaignRules.LastMorning,
                hunt=game.CurrentRunState==GameManager.RunState.EndlessHunt;
            Say(players.Count>1 ? NameOf(victim.gameObject)+(dawn ? " is dead. The rangers will carry them to the cabin at dawn." :
                hunt ? " is dead. The rangers will carry them to the cabin in about a minute. Stay alive until then." :
                " is dead. Only a defibrillator can bring them back.") : dawn ? "You are dead. The rangers will find you at dawn." : "You are dead.",7);
        }

        [Serializable] public sealed class Card
        {
            public int state,day,earned,balance,hits,deaths,cured;
            public Deeds[] crew=Array.Empty<Deeds>();
            public string why="";
        }

        internal Card Summary => Word("card").Length>0 ? JsonUtility.FromJson<Card>(Word("card")) : null;

        void Finish(GameManager.RunState end)
        {
            Recall(end);
            hunt.Calm();
            game.Finish(end);
            SaveNow();
        }

        // The file knows everything that is on the card, so a finished game shows it again after loading.
        void Recall(GameManager.RunState end)
        {
            var card=new Card
            {
                state=(int)end,day=Mathf.Min(clock.CurrentDay,CampaignRules.Nights),earned=data.earned,balance=game.CurrentMoney,
                hits=data.hits,deaths=data.deaths,cured=data.cured,
                // Profile keys stay with the owner of the campaign.
                crew=data.deeds.Select(d=>new Deeds {name=d.name,noise=d.noise,walked=d.walked,gold=d.gold,bites=d.bites,deaths=d.deaths}).ToArray(),
                why=clock.IsPermanentNight ? "hunt" : ""
            };
            SetWord("card",JsonUtility.ToJson(card));
        }

        void TellAchievement(GameObject actor,Perk perk)
        {
            var to=actor.GetComponent<NetworkIdentity>().connectionToClient;
            if(isServer && to!=null) TargetUnlock(to,(int)perk);
            else if(!Networked) CampaignProfile.Unlock(perk);
        }
        [TargetRpc] void TargetUnlock(NetworkConnectionToClient client,int perk) => CampaignProfile.Unlock((Perk)perk);
    }
}
