using Mirror;
using UnityEngine;
using UseType=DebtHunt.World.WorldDevice.Action;
using Rules=DebtHunt.World.CampaignRules;

namespace DebtHunt.World
{
    // What two hands can do in the night: a lamp in its eyes, the surge, a shoulder against the door, and mending what it broke.
    public sealed partial class CampaignState
    {
        const string DoSurge="surge",DoLine="line",DoDoor="door",DoBench="bench";

        internal WorldDevice HomeDoor => devices.TryGetValue(doorId??=Home.Socket("door"),out var door) ? door : null;
        string doorId;

        // One handle for every gate. It answers only while the gate is torn.
        void BindSiege()
        {
            for(int i=0;i<scenery.Gates.Count;i++)
            {
                var d=Offer(scenery.TornGate(i),Home,GateId(i),UseType.Gate);
                devices.Remove(d.id);
                devices[d.id=GateId(i)]=d;
            }
        }

        // --- a lamp in its eyes --------------------------------------------------------------------------------

        static readonly RaycastHit[] between=new RaycastHit[8];
        bool InItsEyes(WerewolfAI wolf,out Vector3 lit)
        {
            lit=default;
            var eyes=wolf.transform.position+Vector3.up*1.75f;
            foreach(var p in players.Values)
            {
                if(!p || p.GetComponent<PlayerHealth>().IsDead || !p.TryGetComponent<PlayerFlashlight>(out var lamp) || !lamp.IsOn) continue;
                var from=lamp.LightOrigin;
                var way=eyes-from;
                float far=way.magnitude;
                if(far>Rules.LampReach || far<.1f || Vector3.Angle(lamp.LightDirection,way)>Rules.LampAim) continue;
                // Light goes through the meshes of the fence, not through a wall.
                int n=Physics.RaycastNonAlloc(from,way/far,between,far-.4f,~0,QueryTriggerInteraction.Ignore);
                bool free=true;
                for(int i=0;i<n && free;i++)
                {
                    var t=between[i].transform;
                    free=t.IsChildOf(wolf.transform) || t.GetComponentInParent<PlayerHealth>() || t.GetComponentInParent<LootItem>() || scenery.IsFence(t);
                }
                if(free) { lit=from; return true; }
            }
            return false;
        }

        // --- work of the hands: hold E ----------------------------------------------------------------------------

        // For everybody: a wolf is at the wire or already through it.
        internal bool UnderSiege => (int)Level(Act) is >=Wire and <=Inside || (int)Level(Act2) is >=Wire and <=Inside;
        internal bool SurgeReady => Powered && !On(Surged) && UnderSiege && Level(Fuel)>=Rules.SurgeFuel;

        // What the hands would do here now, or null. The can in the hand goes first, or nobody could fill up during an act.
        string TaskAt(WorldDevice device,PlayerInventory inv)
        {
            switch(device.action)
            {
                case UseType.Gate: return On(device.id) ? device.id : null;
                case UseType.Door: return On(device.id+"/broken") ? DoDoor+":"+device.id : null;
                // Without the parts for it he can still sell and take things off: that may be all he has for the collector.
                case UseType.Sale: return On(Wrecked) && (Parts>=Rules.MendBench.parts || Word(OnBench).Length==0 && Offered(inv,false,out _)<=0) ? DoBench : null;
                case UseType.Generator:
                    if(On(Hostage)) return null;
                    if(On(Line)) return DoLine;
                    return SurgeReady && !(inv.SelectedItem is CanisterItem && Level(Fuel)<=Rules.TankSize-10) ? DoSurge : null;
                default: return null;
            }
        }

        static Rules.Repair RepairOf(string what) => what switch
        {
            DoSurge => Rules.Surge, DoLine => LineJob, DoBench => Rules.MendBench,
            _ => what.StartsWith(DoDoor) ? Rules.MendDoor : Rules.MendGate
        };

        // On the machine of the one who presses. True: this press is taken care of.
        bool Labours(WorldDevice device,GameObject actor)
        {
            if(device.action==UseType.Door && device==HomeDoor && DoorUnderAttack && !device.opened && Indoors(actor.transform.position)) { LeanOn(); return true; }
            string what=TaskAt(device,actor.GetComponent<PlayerInventory>());
            if(what==null) return false;
            var job=RepairOf(what);
            if(Parts<job.parts) { CampaignHud.Say(job.parts==1 ? "That takes a spare part. Take something apart at the bench." : $"That takes {job.parts} spare parts.",4); return true; }
            var at=device.TryGetComponent<Collider>(out var box) && box.enabled ? box.bounds.center : device.transform.position+Vector3.up;
            CampaignToil.Begin("hands/"+what,what switch
            {
                DoSurge => "Everything into the wire", DoLine => "Splice the fuel line", DoBench => "Set the bench right",
                _ => what.StartsWith(DoDoor) ? "Hang the door" : "Mend the gate"
            },what==DoSurge ? CampaignSound.Surge : "repair",at,job.seconds,()=>
            {
                if(NetworkClient.active) CmdRepair(what);
                else Repaired(what,actor);
            });
            return true;
        }

        [Command(requiresAuthority=false)]
        void CmdRepair(string what,NetworkConnectionToClient sender=null) { if(sender?.identity) Repaired(what,sender.identity.gameObject); }

        void Repaired(string what,GameObject actor)
        {
            if(!ownsCampaign || !Live || string.IsNullOrEmpty(what) || !actor || !actor.TryGetComponent<PlayerHealth>(out var health) || health.IsDead) return;
            string id=what switch
            {
                DoSurge or DoLine => Home.Socket("generator"), DoBench => Home.Socket("sale"),
                _ => what.StartsWith(DoDoor+":") ? what.Substring(DoDoor.Length+1) : what
            };
            // A friend may have been quicker, and then no part is lost.
            if(!devices.TryGetValue(id,out var device) || !device || !Near(actor,device,4.5f) || TaskAt(device,actor.GetComponent<PlayerInventory>())!=what) return;
            if(what==DoSurge) { FireSurge(); return; }
            if(!Spend(RepairOf(what).parts)) { Tell(actor,"There is no spare part left."); return; }
            var at=device.transform.position+Vector3.up;
            Sound("repair",at,.9f,24);
            NoiseSystem.EmitNoise(at,16,"Repair");
            if(what==DoLine)
            {
                SetLevel(Line,0);
                Tell(actor,"The fuel line is whole again. Now start the generator.",5);
            }
            else if(what==DoBench) SetLevel(Wrecked,0);
            else if(device.action==UseType.Door) SetLevel(id+"/broken",0);
            else
            {
                SetLevel(id,0);
                hunt.Fence();
            }
            dirty=true;
        }

        // Everything into the wire at once. It throws them off, wherever they are, and what one of them holds falls.
        void FireSurge()
        {
            SetLevel(Surged,1);
            answered=true;
            Sound(Cue("surge_blow","zap"),scenery.GeneratorPosition,1,140);
            foreach(var raid in raids)
                if(raid.phase is >Idle and <Hunting)
                {
                    if(raid.wolf) Zapped(raid.wolf.transform.position,0);
                    Finish(raid,true);
                }
            Burn(Rules.SurgeFuel);
        }

        // --- a shoulder against the door ------------------------------------------------------------------------------

        internal bool Leaning { get; private set; }
        float leanTold,leaned;

        void LeanOn()
        {
            var me=PlayerHealth.LocalPlayer;
            if(Leaning || !me || me.GetComponent<PlayerController>().StaminaNormalized<.02f) return;
            Leaning=true;
            leanTold=0;
            CampaignSound.At("door_lean",HomeDoor.transform.position+Vector3.up,.8f,18);
        }

        // Every frame, on every machine. It costs breath as long as it lasts.
        void Lean()
        {
            if(!Leaning) return;
            var me=PlayerHealth.LocalPlayer;
            var door=HomeDoor;
            var legs=me ? me.GetComponent<PlayerController>() : null;
            if(!me || me.IsDead || !legs || CampaignMenu.Open || !Live || !Input.GetKey(KeyCode.E) || !door || door.opened || !DoorUnderAttack ||
                Vector3.ProjectOnPlane(me.transform.position-door.ClosedAt,Vector3.up).sqrMagnitude>2.3f*2.3f || !legs.Strain(Rules.Stamina/Rules.DoorLeaned*Time.deltaTime))
            {
                Leaning=false;
                return;
            }
            if(Time.time<leanTold) return;
            leanTold=Time.time+.4f;
            if(NetworkClient.active) CmdLean();
            else Leans(me.gameObject);
        }

        [Command(requiresAuthority=false)]
        void CmdLean(NetworkConnectionToClient sender=null) { if(sender?.identity) Leans(sender.identity.gameObject); }

        void Leans(GameObject actor)
        {
            if(ownsCampaign && actor.TryGetComponent<PlayerHealth>(out var health) && !health.IsDead && HomeDoor is WorldDevice door && Near(actor,door) && DoorUnderAttack) { leaned=Time.time+.9f; answered=true; }
        }

        // How fast the door gives way.
        internal float Wear(WorldDevice door) => door==HomeDoor && Time.time<leaned ? Rules.DoorHold/Rules.DoorLeaned : 1;

        // --- the words at the crosshair, until the screen has better ones ------------------------------------------------

        string DescribeSiege(WorldDevice device,PlayerInventory inv)
        {
            if(device.action==UseType.Door && device==HomeDoor && DoorUnderAttack && !device.opened && Indoors(inv.transform.position))
                return Leaning ? "Keep holding" : "[E] Hold: lean on the door";
            string what=TaskAt(device,inv);
            if(what==null) return device.action==UseType.Gate ? "" : null;
            if(what==DoSurge) return $"[E] Hold: surge. It throws the wolf off, once a night, for {(int)Rules.SurgeFuel} fuel";
            var job=RepairOf(what);
            string cost=job.parts==1 ? "1 part" : job.parts+" parts";
            string name=what switch { DoLine => "Mend the fuel line", DoBench => "Set the bench right", _ => what.StartsWith(DoDoor) ? "Mend the door" : "Mend the gate" };
            string sale=what==DoBench && Word(OnBench) is {Length: >0} piece && !inv.SelectedItem ? SellsFor(piece) : "";
            return (Parts<job.parts ? $"{name}: takes {cost}, you have {Parts}" : $"[E] Hold: {char.ToLowerInvariant(name[0])+name.Substring(1)}, {cost}")+sale;
        }
    }
}
