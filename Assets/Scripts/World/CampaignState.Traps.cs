using System.Linq;
using Mirror;
using UnityEngine;
using Kind=DebtHunt.World.WorldPoi.Kind;

namespace DebtHunt.World
{
    // Iron in the grass. It does not ask whose foot it is.
    public sealed partial class CampaignState
    {
        internal static readonly string[] TrapIds=Enumerable.Range(0,CampaignRules.Traps+CampaignRules.RustTraps).Select(i=>"trap/"+i).ToArray();
        internal const int Armed=1,Snapped=2,Bent=3;
        readonly float[] settled=new float[CampaignRules.Traps+CampaignRules.RustTraps];
        float trapBeat;

        // --- a pose in the state, shared and saved like everything else ----------------------------------

        void PutAt(string id,Vector3 at,float turn)
        {
            SetLevel(id+"/x",at.x);
            SetLevel(id+"/y",at.y);
            SetLevel(id+"/z",at.z);
            SetLevel(id+"/r",turn);
        }
        internal Pose PoseOf(string id) =>
            new(new Vector3(Level(id+"/x"),Level(id+"/y"),Level(id+"/z")),Quaternion.Euler(0,Level(id+"/r"),0));

        // --- the rusty ones that somebody forgot -------------------------------------------------------------

        void RestoreTraps()
        {
            if(On("trap/laid")) { RustAroundDen(); return; }
            SetLevel("trap/laid",1);
            var rng=new System.Random(data.recipe.Stream(WorldRecipe.Domain.Traps));
            Scatter(rng,SiteOf(Kind.Danger),0,3,9);
            Scatter(rng,SiteOf(Kind.Settlement),3,CampaignRules.WildTraps-3,9);
            RustAroundDen();
        }

        void Scatter(System.Random rng,WorldPoi site,int first,int count,float apart)
        {
            if(!site) return;
            for(int i=first;i<first+count;i++)
            {
                for(int attempt=0;attempt<60;attempt++)
                {
                    float angle=rng.Next(360),r=site.radius+3+(float)rng.NextDouble()*15;
                    var p=site.transform.position+Quaternion.Euler(0,angle,0)*Vector3.forward*r;
                    if(!Ground(p,out var floor) || !Free(floor) || Steep(floor) || TrapNear(floor,apart)) continue;
                    PutAt(TrapIds[i],floor,rng.Next(360));
                    SetLevel(TrapIds[i],Armed);
                    break;
                }
            }
        }

        internal Vector3 TrapAt(int i) => scenery.TrapBodies[i].position;
        bool TrapNear(Vector3 at,float within)
        {
            for(int i=0;i<TrapIds.Length;i++)
                if(On(TrapIds[i]) && (TrapAt(i)-at).sqrMagnitude<within*within) return true;
            return false;
        }

        // --- setting and lifting ---------------------------------------------------------------------------------

        void SetTrap(PlayerInventory inv,int slot,Vector3 eye,Vector3 aim)
        {
            var feet=inv.transform.position;
            var ahead=Vector3.ProjectOnPlane(aim,Vector3.up).normalized;
            if(ahead==Vector3.zero) ahead=inv.transform.forward;
            float reach=1.5f;
            if(Physics.Raycast(eye,aim,out var seen,3.4f,~0,QueryTriggerInteraction.Ignore) && seen.normal.y>.75f)
                reach=Mathf.Clamp(Vector3.ProjectOnPlane(seen.point-feet,Vector3.up).magnitude,1.15f,2.6f);
            if(!Physics.Raycast(feet+ahead*reach+Vector3.up*1.4f,Vector3.down,out var floor,3.2f,~0,QueryTriggerInteraction.Ignore) || floor.normal.y<.75f ||
                floor.collider.GetComponentInParent<LootItem>() || TrapNear(floor.point,.7f))
            {
                Tell(inv.gameObject,"It won't lie flat here.",3);
                return;
            }
            int free=-1;
            for(int i=CampaignRules.WildTraps;i<CampaignRules.Traps && free<0;i++) if(!On(TrapIds[i])) free=i;
            for(int i=CampaignRules.WildTraps;i<CampaignRules.Traps && free<0;i++) if((int)Level(TrapIds[i])==Bent) free=i;
            if(free<0) { Tell(inv.gameObject,"There are enough of them out there.",3); return; }
            inv.ServerConsume(slot);
            SetLevel(TrapIds[free],0);
            PutAt(TrapIds[free],floor.point,inv.transform.eulerAngles.y);
            settled[free]=Time.time+1.2f;
            SetLevel(TrapIds[free],Armed);
            Sound("trap_set",floor.point,.9f,20);
            NoiseSystem.EmitNoise(floor.point,9,"Trap");
        }

        string DescribeTrap(string id) => (int)Level(id) switch
        {
            Armed => prefabs.ContainsKey("Trap") ? "[E] Take the bear trap. Mind your feet" : "[E] Spring the bear trap",
            Snapped => prefabs.ContainsKey("Trap") ? "[E] Take the bear trap" : "A bear trap. It has snapped shut",
            Bent => "A bear trap. The wolf bent it",
            _ => ""
        };

        void UseTrap(WorldDevice device,GameObject actor)
        {
            int state=(int)Level(device.id);
            if(state is not (Armed or Snapped)) return;
            var at=PoseOf(device.id).position;
            if(!prefabs.ContainsKey("Trap"))
            {
                if(state==Armed) Spring(device.id,at,Snapped);
                return;
            }
            var inv=actor.GetComponent<PlayerInventory>();
            var trap=Give("Trap",at);
            if(!inv.ServerTryAddItem(trap,inv.SelectedSlotIndex,out _)) { trap.OnSold(); Tell(actor,"Your pockets are full."); return; }
            SetLevel(device.id,0);
            Sound("trap_set",at,.6f,12);
        }

        // --- who steps into it ---------------------------------------------------------------------------------------

        void Spring(string id,Vector3 at,int state)
        {
            SetLevel(id,state);
            Sound("trap_snap",at+Vector3.up*.2f,1,80);
            NoiseSystem.EmitNoise(at,45,"Trap");
        }

        void Catches(int trap,WerewolfAI wolf)
        {
            var at=TrapAt(trap);
            Spring(TrapIds[trap],at,Bent);
            Sound("trap_rattle",at+Vector3.up*.2f,1,45);
            wolf.ApplyFlareBlind(CampaignRules.TrapWolf,CampaignRules.TrapWolf);
            Near(at,60,"The trap has the wolf. Now is the time.",5);
        }

        void TickTraps(float dt)
        {
            if((trapBeat-=dt)>0) return;
            trapBeat=.08f;
            for(int i=0;i<TrapIds.Length;i++)
            {
                string id=TrapIds[i];
                if((int)Level(id)!=Armed || Time.time<settled[i]) continue;
                var at=TrapAt(i);
                // Whoever has seen it can jump over it.
                bool On(Vector3 foot,float reach,float high)
                {
                    foot-=at;
                    return Mathf.Abs(foot.y)<high && foot.x*foot.x+foot.z*foot.z<reach*reach;
                }
                WerewolfAI caught=null;
                foreach(var wolf in hunt.Out) if(On(wolf.transform.position,.95f,1.2f)) caught=wolf;
                if(caught) { Catches(i,caught); continue; }
                foreach(var p in players.Values)
                {
                    if(!p || p.GetComponent<PlayerHealth>().IsDead || !On(p.transform.position,.38f,.35f)) continue;
                    Spring(id,at,Snapped);
                    Sound("trap_rattle",at+Vector3.up*.2f,.8f,25);
                    Catch(p);
                    Tell(p.gameObject,"The whole forest heard that.",5);
                    break;
                }
            }
        }

        // --- held fast ----------------------------------------------------------------------------------------------------

        internal double HeldUntil { get; private set; }

        void Catch(PlayerController who)
        {
            var to=who.GetComponent<NetworkIdentity>().connectionToClient;
            if(isServer && to!=null) TargetHeld(to,CampaignRules.TrapPlayer);
            else if(!Networked) StartCoroutine(Stuck(who,CampaignRules.TrapPlayer));
        }
        [TargetRpc] void TargetHeld(NetworkConnectionToClient client,float seconds)
        {
            if(NetworkClient.localPlayer && NetworkClient.localPlayer.TryGetComponent<PlayerController>(out var me)) StartCoroutine(Stuck(me,seconds));
        }

        System.Collections.IEnumerator Stuck(PlayerController who,float seconds)
        {
            HeldUntil=Time.timeAsDouble+seconds;
            var health=who.GetComponent<PlayerHealth>();
            who.Held=true;
            CampaignHud.Hurt();
            while(who && !health.IsDead && Time.timeAsDouble<HeldUntil) yield return null;
            HeldUntil=0;
            if(who) who.Held=false;
        }
    }
}
